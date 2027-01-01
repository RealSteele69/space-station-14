// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.Bank;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Administration;

/// <summary>
/// Staff can't make money appear. What decides how much money there is (what the shipyard pays for a ship, what a
/// deed says was paid and who owns it, what an ATM takes as cash, which material counts as earned, what is marked
/// worth nothing) is locked: view variables edits, path writes and adding or removing those components are refused,
/// and the attempt is reported. Everything else staff do that can touch money goes to admin chat, the admin log and
/// staff's Discord (the ATM deposit channel): view variables edits of anything money-related (cash, the cargo bank,
/// bounties, prices, stores), edits of money prototypes (material prices, ship listings, bounties, cargo
/// products), adding or removing money components, changing the bank, cargo and shipyard settings, and toolshed
/// bank commands.
/// </summary>
public sealed partial class CriticalPlayerAlertSystem
{
    /// <summary>
    /// How long one admin's money-related actions are collected before they go out as one message.
    /// </summary>
    private static readonly TimeSpan MoneyBatchDelay = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Components nobody may change through view variables or add/remove by command: they decide how much money
    /// something is worth, or whose it is.
    /// </summary>
    private static readonly HashSet<string> LockedMoneyComponents =
    [
        "AdminSpawned",
        "BankATM",
        "BankAccount",
        "EarnedMaterial",
        "MaterialCredit",
        "ShipyardConsole",
        "ShuttleDeed",
        "StationProperty",
    ];

    /// <summary>
    /// Components that have to do with money: changing them is allowed but always reported.
    /// </summary>
    private static readonly HashSet<string> MoneyComponents =
    [
        "Cash",
        "CargoBountyLabel",
        "CargoOrderConsole",
        "CargoPalletConsole",
        "Currency",
        "ShipyardListing",
        "ShipyardVoucher",
        "StackPrice",
        "StaticPrice",
        "StationBankAccount",
        "StationCargoBountyDatabase",
        "Store",
    ];

    /// <summary>
    /// Prototype kinds whose values are money: material prices, stack prices, ships, bounties, cargo products, store
    /// listings and currencies. Editing these through view variables is refused.
    /// </summary>
    private static readonly HashSet<string> MoneyPrototypeKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "cargoBounty",
        "cargoProduct",
        "currency",
        "listing",
        "material",
        "stack",
        "vessel",
    };

    /// <summary>
    /// Systems (and services) that hold money or decide it. Writing to them or invoking them through view variables
    /// is refused.
    /// </summary>
    private static readonly string[] MoneySystems =
    [
        "BankSystem",
        "CargoSaleValueSystem",
        "CargoSystem",
        "MaterialProvenanceSystem",
        "PricingSystem",
        "ShipStorageSystem",
        "ShipyardSystem",
        "StoreSystem",
    ];

    /// <summary>
    /// Settings that change how much money comes in or goes out.
    /// </summary>
    private static readonly string[] MoneyCVarPrefixes = ["bank.", "cargo.", "shipyard."];

    /// <summary>
    /// VV windows showing something locked, and those showing something money-related (with what it is).
    /// </summary>
    private readonly HashSet<uint> _lockedVvSessions = new();

    private readonly Dictionary<uint, string> _moneyVvSessions = new();

    private readonly Dictionary<NetUserId, PendingMoney> _pendingMoney = new();
    private readonly List<NetUserId> _moneyToFlush = new();

    #region Classifying

    private static string ComponentName(string name)
    {
        var last = name[(name.LastIndexOf('.') + 1)..];
        return last.EndsWith("Component", StringComparison.Ordinal) ? last[..^"Component".Length] : last;
    }

    private static bool IsLockedComponent(string name)
    {
        return LockedMoneyComponents.Contains(ComponentName(name));
    }

    private static bool IsMoneyComponent(string name)
    {
        var comp = ComponentName(name);
        return LockedMoneyComponents.Contains(comp) || MoneyComponents.Contains(comp);
    }

    private static bool IsMoneySystem(string name)
    {
        var last = name[(name.LastIndexOf('.') + 1)..];
        return MoneySystems.Any(s => string.Equals(s, last, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether a VV path leads into something locked (it may not be written or invoked), or something
    /// money-related (it is reported).
    /// </summary>
    private bool ClassifyPath(string path, out bool locked, out bool money)
    {
        locked = false;
        money = false;

        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            return false;

        switch (parts[0])
        {
            case "entity" when parts.Length >= 3:
                locked = IsLockedComponent(parts[2]);
                money = locked || IsMoneyComponent(parts[2])
                        // A stack of spesos: its count is money.
                        || ComponentName(parts[2]) == "Stack"
                        && NetEntity.TryParse(parts[1], out var net)
                        && TryGetEntity(net, out var uid)
                        && HasComp<CashComponent>(uid);
                break;
            case "prototype":
                locked = MoneyPrototypeKinds.Contains(parts[1]);
                money = locked;
                break;
            case "system":
            case "ioc":
                locked = IsMoneySystem(parts[1]);
                money = locked;
                break;
        }

        return locked || money;
    }

    /// <summary>
    /// Remembers what a freshly opened VV window shows, so edits through it (or windows opened from it) are
    /// recognised.
    /// </summary>
    private void ClassifyVvSession(uint session, EntityUid? entity, string? component, string? path, uint? parent)
    {
        if (parent is { } from)
        {
            if (_lockedVvSessions.Contains(from))
                _lockedVvSessions.Add(session);

            if (_moneyVvSessions.TryGetValue(from, out var label))
                _moneyVvSessions[session] = label;

            return;
        }

        if (path != null)
        {
            if (!ClassifyPath(path, out var locked, out var money))
                return;

            if (locked)
                _lockedVvSessions.Add(session);

            if (money)
                _moneyVvSessions[session] = path;

            return;
        }

        if (entity is not { } uid || component == null)
            return;

        if (IsLockedComponent(component))
            _lockedVvSessions.Add(session);

        if (IsMoneyComponent(component))
            _moneyVvSessions[session] = $"{ToPrettyString(uid)} {ComponentName(component)}";
    }

    #endregion

    #region Refusing

    /// <summary>
    /// A VV window edit of something locked: refused (the engine's window doesn't enforce read-only on the server).
    /// </summary>
    private bool VetoModifyRemote(ICommonSession session, NetMessage msg)
    {
        if (msg is not MsgViewVariablesModifyRemote modify || !_lockedVvSessions.Contains(modify.SessionId))
            return false;

        var target = _vvSessions.GetValueOrDefault(modify.SessionId) ?? $"VV session {modify.SessionId}";
        Refuse(session, $"{target} = {modify.Value}");
        return true;
    }

    /// <summary>
    /// A VV path write or invoke into something locked: refused.
    /// </summary>
    private bool VetoPath(ICommonSession session, NetMessage msg)
    {
        if (GetPath(msg) is not { } path || !ClassifyPath(path, out var locked, out _) || !locked)
            return false;

        Refuse(session, $"{path} {GetValue(msg)}".Trim());
        return true;
    }

    /// <summary>
    /// A console command that would change something locked: vvwrite or vvinvoke into it, or adding or removing a
    /// locked component. Refused before it runs.
    /// </summary>
    private bool VetoConCmd(ICommonSession session, NetMessage msg)
    {
        if (msg is not MsgConCmd { Text: { } text })
            return false;

        var args = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (args.Length < 2 || !_conGroup.CanCommand(session, args[0]))
            return false;

        var refuse = args[0] switch
        {
            "vvwrite" or "vvinvoke" => ClassifyPath(args[1], out var locked, out _) && locked,
            "addcomp" or "rmcomp" => args.Length >= 3 && IsLockedComponent(args[2]),
            _ => false,
        };

        if (!refuse)
            return false;

        Refuse(session, text);
        return true;
    }

    private void Refuse(ICommonSession session, string what)
    {
        _chat.DispatchServerMessage(session, Loc.GetString("bank-admin-money-refused-self"));
        ReportMoney(session, Loc.GetString("bank-admin-money-refused", ("what", what)));
    }

    #endregion

    #region Reporting

    /// <summary>
    /// Reports something a staff member did that touches money: admin log at once, admin chat and Discord batched
    /// per admin.
    /// </summary>
    private void ReportMoney(ICommonSession session, string what)
    {
        _adminLog.Add(LogType.Bank, LogImpact.High, $"{session.Name} ({CharacterOf(session)}): {what}");

        if (!_pendingMoney.TryGetValue(session.UserId, out var pending))
        {
            pending = new PendingMoney(session.Name, CharacterOf(session), _timing.CurTime + MoneyBatchDelay);
            _pendingMoney.Add(session.UserId, pending);
        }

        pending.Actions.Add(what);
    }

    /// <summary>
    /// A VV window edit of something money-related (cash has its own report, with the amount before and after).
    /// </summary>
    private void ReportMoneyModify(ICommonSession session, uint vvSession, string value)
    {
        if (!_moneyVvSessions.TryGetValue(vvSession, out var label)
            || _vvEntities.TryGetValue(vvSession, out var entity) && HasComp<CashComponent>(entity))
        {
            return;
        }

        var target = _vvSessions.GetValueOrDefault(vvSession) ?? label;
        ReportMoney(session, Loc.GetString("bank-admin-money-vv", ("what", $"{target} = {value}")));
    }

    private void ReportMoneyPath(ICommonSession session, string path, string value)
    {
        if (!ClassifyPath(path, out _, out var money) || !money)
            return;

        // Cash stacks are reported with their amount before and after.
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length >= 2 && parts[0] == "entity" && NetEntity.TryParse(parts[1], out var net)
            && TryGetEntity(net, out var uid) && HasComp<CashComponent>(uid))
        {
            return;
        }

        ReportMoney(session, Loc.GetString("bank-admin-money-vv", ("what", $"{path} {value}".Trim())));
    }

    /// <summary>
    /// Console commands that touch money: adding or removing money components, and the bank, cargo and shipyard
    /// settings.
    /// </summary>
    private void ReportMoneyCommand(ICommonSession session, string command, string[] args)
    {
        switch (command)
        {
            case "addcomp" or "rmcomp" when args.Length >= 2 && IsMoneyComponent(args[1]):
                ReportMoney(session, Loc.GetString("bank-admin-money-command", ("what", $"{command} {string.Join(' ', args)}")));
                break;
            case "cvar" when args.Length >= 2 && MoneyCVarPrefixes.Any(p => args[0].StartsWith(p, StringComparison.OrdinalIgnoreCase)):
                ReportMoney(session, Loc.GetString("bank-admin-money-cvar", ("cvar", args[0]), ("value", string.Join(' ', args[1..]))));
                break;
        }
    }

    /// <summary>
    /// Toolshed never reaches the console's command event: raw input using the bank commands is reported.
    /// </summary>
    private void ReportMoneyToolshed(ICommonSession session, string text)
    {
        if (!text.Contains("bank:", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("cash", StringComparison.OrdinalIgnoreCase)
            && !text.Contains("spesos", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        ReportMoney(session, Loc.GetString("bank-admin-money-command", ("what", text)));
    }

    private void UpdateMoneyReports()
    {
        if (_pendingMoney.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (user, pending) in _pendingMoney)
        {
            if (now >= pending.FlushAt)
                _moneyToFlush.Add(user);
        }

        foreach (var user in _moneyToFlush)
        {
            FlushMoney(_pendingMoney[user]);
            _pendingMoney.Remove(user);
        }

        _moneyToFlush.Clear();
    }

    private void FlushAllMoney()
    {
        foreach (var pending in _pendingMoney.Values)
        {
            FlushMoney(pending);
        }

        _pendingMoney.Clear();
        _lockedVvSessions.Clear();
        _moneyVvSessions.Clear();
    }

    private void FlushMoney(PendingMoney pending)
    {
        if (pending.Actions.Count == 0)
            return;

        var actions = string.Join("\n", pending.Actions.Distinct().Take(10).Select(a => $"- {a}"));
        if (pending.Actions.Distinct().Count() > 10)
            actions += $"\n- (+{pending.Actions.Distinct().Count() - 10} more)";

        _chat.SendAdminAlert(Loc.GetString("bank-admin-money-alert",
            ("admin", Robust.Shared.Utility.FormattedMessage.EscapeText(pending.Admin)),
            ("character", Robust.Shared.Utility.FormattedMessage.EscapeText(pending.Character)),
            ("actions", Robust.Shared.Utility.FormattedMessage.EscapeText(string.Join("; ", pending.Actions.Distinct().Take(5))))));

        _bank.PostStaffDiscord(Loc.GetString("bank-admin-money-title"),
            Loc.GetString("bank-admin-money-body",
                ("admin", pending.Admin),
                ("character", pending.Character),
                ("actions", actions),
                ("round", _ticker.RoundId)),
            0xC0392B);
    }

    private sealed class PendingMoney(string admin, string character, TimeSpan flushAt)
    {
        public readonly string Admin = admin;
        public readonly string Character = character;
        public readonly TimeSpan FlushAt = flushAt;
        public readonly List<string> Actions = new();
    }

    #endregion
}
