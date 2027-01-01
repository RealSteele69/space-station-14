// SPDX-License-Identifier: AGPL-3.0-or-later

using System.IO;
using System.Linq;
using Content.Shared._ClawCommand.Bank;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.Mind;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Upload;
using YamlDotNet.RepresentationModel;

namespace Content.Server._ClawCommand.Administration;

/// <summary>
/// Staff can't make money appear. Everything that decides how much money there is, is locked, and every attempt to
/// change it is refused and reported (admin chat, admin log, staff's Discord):
/// <list type="bullet">
/// <item>Components: cash and its stack count, prices (static, stack, mob, random), the ATM, bank accounts and their
/// payday, the station bank account, cargo order/bounty/sale consoles, pallets, bounty labels and databases, the
/// trade station, sell blacklists, the shipyard console, deeds, listings and vouchers, earned-material marks. View
/// variables edits, path writes and invokes, and adding or removing them by command are refused.</item>
/// <item>Prototypes: job pay, ships, material and stack prices, bounties, cargo products, accounts and markets,
/// lathe recipes, reagents, store listings and currencies, and any entity prototype carrying one of the components
/// above. View variables edits are refused, and so is a runtime prototype upload (loadprototype) that defines or
/// overrides any of them.</item>
/// <item>Settings: changing a bank., cargo. or shipyard. setting by command is refused (reading is fine).</item>
/// <item>Systems: view variables writes and invokes into the bank, cargo, pricing, shipyard and store systems and
/// the configuration manager are refused.</item>
/// </list>
/// Uplink stores (telecrystals) stay editable, but edits are reported. Toolshed bank commands are reported.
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
        "CargoBountyConsole",
        "CargoBountyLabel",
        "CargoOrderConsole",
        "CargoPallet",
        "CargoPalletConsole",
        "CargoSellBlacklist",
        "CargoShuttle",
        "CargoTelepad",
        "Cash",
        "Currency",
        "EarnedMaterial",
        "FundingAllocationConsole",
        "MaterialCredit",
        "MobPrice",
        "OverrideSell",
        "RandomPrice",
        "ShipyardConsole",
        "ShipyardListing",
        "ShipyardSellCondition",
        "ShipyardVoucher",
        "ShuttleDeed",
        "StackPrice",
        "StaticPrice",
        "StationBankAccount",
        "StationCargoBountyDatabase",
        "StationCargoOrderDatabase",
        "StationProperty",
        "TradeStation",
    ];

    /// <summary>
    /// Components that have to do with money but stay editable: changing them is always reported.
    /// Uplink stores are here so staff can still hand out telecrystals.
    /// </summary>
    private static readonly HashSet<string> MoneyComponents =
    [
        "Store",
    ];

    /// <summary>
    /// Things that make other things. Filled with or turned into spesos they would print money later, so adding,
    /// removing or editing them is reported (not refused: staff use them for events). They don't make a prototype
    /// count as money, or nearly every entity would.
    /// </summary>
    private static readonly HashSet<string> SpawnerComponents =
    [
        "ContainerFill",
        "EntityTableContainerFill",
        "StorageFill",
        "SpawnItemsOnUse",
        "EntityTableSpawner",
        "RandomSpawner",
        "ConditionalSpawner",
        "TimedSpawner",
        "SpawnOnDespawn",
        "Destructible",
        "Butcherable",
        "Gatherable",
        "OreVein",
    ];

    /// <summary>
    /// Prototype kinds whose values are money: material prices, stack prices, ships, bounties, cargo products, store
    /// listings and currencies. Editing these through view variables is refused.
    /// </summary>
    private static readonly HashSet<string> MoneyPrototypeKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "cargoAccount",
        "cargoBounty",
        "cargoBountyGroup",
        "cargoMarket",
        "cargoProduct",
        "currency",
        "jobPay",
        "latheRecipe",
        "listing",
        "material",
        "reagent",
        "stack",
        "vessel",
    };

    /// <summary>
    /// Systems (and services) that hold money or decide it. Writing to them or invoking them through view variables
    /// is refused.
    /// </summary>
    private static readonly string[] MoneySystems =
    [
        // Every setting, the money ones included, can be changed through the configuration manager.
        "ConfigurationManager",
        "IConfigurationManager",
        "INetConfigurationManager",
        "IServerNetConfigurationManager",
        "ServerNetConfigurationManager",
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

    /// <summary>
    /// Money components and spawners: edits to them are reported.
    /// </summary>
    private static bool IsReportedComponent(string name)
    {
        return IsMoneyComponent(name) || SpawnerComponents.Contains(ComponentName(name));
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
                locked = IsLockedComponent(parts[2])
                         // A stack of spesos: its count is money.
                         || ComponentName(parts[2]) == "Stack"
                         && NetEntity.TryParse(parts[1], out var net)
                         && TryGetEntity(net, out var uid)
                         && HasComp<CashComponent>(uid);
                money = locked || IsReportedComponent(parts[2]);
                break;
            case "prototype":
                locked = MoneyPrototypeKinds.Contains(parts[1])
                         || parts[1] == "entity" && parts.Length >= 3 && EntityPrototypeHasMoney(parts[2]);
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

        if (IsLockedComponent(component) || ComponentName(component) == "Stack" && HasComp<CashComponent>(uid))
            _lockedVvSessions.Add(session);

        if (IsReportedComponent(component))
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
            // Reading a money setting is fine; giving it a value is not.
            "cvar" => args.Length >= 3 && IsMoneyCVar(args[1]),
            _ => false,
        };

        if (!refuse)
            return false;

        Refuse(session, text);
        return true;
    }

    /// <summary>
    /// Single settings that decide where money goes: the host account receives the Claw tax.
    /// </summary>
    private static readonly string[] MoneyCVars = ["console.login_host_user"];

    private static bool IsMoneyCVar(string name)
    {
        return MoneyCVarPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase))
               || MoneyCVars.Any(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Price tags. A new entity may carry one: whatever staff spawn is worth nothing anyway (see AdminSpawned).
    /// </summary>
    private static readonly HashSet<string> PriceComponents = ["StaticPrice", "StackPrice", "MobPrice", "RandomPrice"];

    /// <summary>
    /// Whether an entity prototype has a money component, itself or through its parents. With
    /// <paramref name="ignorePrices"/>, plain price tags don't count.
    /// </summary>
    private bool EntityPrototypeHasMoney(string id, bool ignorePrices = false)
    {
        if (!_proto.TryIndex<EntityPrototype>(id, out var proto))
            return false;

        foreach (var name in proto.Components.Keys)
        {
            if (IsMoneyComponent(name) && !(ignorePrices && PriceComponents.Contains(ComponentName(name))))
                return true;
        }

        return false;
    }

    /// <summary>
    /// A runtime prototype upload (loadprototype) that would define or change anything money-related: refused
    /// before the engine loads it, for everyone.
    /// </summary>
    private bool VetoPrototypeUpload(ICommonSession session, NetMessage msg)
    {
        if (msg is not GamePrototypeLoadMessage upload || !UploadTouchesMoney(upload.PrototypeData, out var what))
            return false;

        Refuse(session, Loc.GetString("bank-admin-money-upload", ("what", what)));
        return true;
    }

    /// <summary>
    /// Looks through uploaded prototype YAML for money prototypes and money entities. Overriding an existing entity
    /// is refused if it has, or would get, any money component (its price would change for every copy in the round).
    /// A new entity is refused if it is money or a money machine (cash, currency, cargo consoles, the ATM, the trade
    /// station...) itself or through a parent; a plain price tag on a new entity is fine, since staff-spawned things
    /// are worth nothing. YAML that can't be read is refused too, so nothing slips past by being odd.
    /// </summary>
    private bool UploadTouchesMoney(string data, out string what)
    {
        what = string.Empty;
        var stream = new YamlStream();
        try
        {
            stream.Load(new StringReader(data));
        }
        catch (Exception)
        {
            what = "unreadable prototype YAML";
            return true;
        }

        foreach (var document in stream.Documents)
        {
            if (document.RootNode is not YamlSequenceNode sequence)
                continue;

            foreach (var node in sequence.Children.OfType<YamlMappingNode>())
            {
                var kind = ScalarOf(node, "type");
                var id = ScalarOf(node, "id") ?? "?";
                if (kind == null)
                    continue;

                if (MoneyPrototypeKinds.Contains(kind))
                {
                    what = $"{kind} {id}";
                    return true;
                }

                if (kind != "entity")
                    continue;

                var overrides = _proto.HasIndex<EntityPrototype>(id);
                if (overrides && EntityPrototypeHasMoney(id))
                {
                    what = $"entity {id} (overrides one with a money component)";
                    return true;
                }

                if (node.Children.TryGetValue(new YamlScalarNode("parent"), out var parents))
                {
                    var parentIds = parents switch
                    {
                        YamlScalarNode one => new[] { one.Value ?? string.Empty },
                        YamlSequenceNode many => many.Children.OfType<YamlScalarNode>().Select(p => p.Value ?? string.Empty).ToArray(),
                        _ => Array.Empty<string>(),
                    };

                    foreach (var parent in parentIds)
                    {
                        if (EntityPrototypeHasMoney(parent, ignorePrices: !overrides))
                        {
                            what = $"entity {id} (inherits money from {parent})";
                            return true;
                        }
                    }
                }

                if (node.Children.TryGetValue(new YamlScalarNode("components"), out var comps) && comps is YamlSequenceNode compList)
                {
                    foreach (var comp in compList.Children.OfType<YamlMappingNode>())
                    {
                        if (ScalarOf(comp, "type") is { } compType
                            && IsMoneyComponent(compType)
                            && (overrides || !PriceComponents.Contains(ComponentName(compType))))
                        {
                            what = $"entity {id} ({compType})";
                            return true;
                        }
                    }
                }
            }
        }

        return false;
    }

    private static string? ScalarOf(YamlMappingNode node, string key)
    {
        return node.Children.TryGetValue(new YamlScalarNode(key), out var value) && value is YamlScalarNode scalar
            ? scalar.Value
            : null;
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
            case "addcomp" or "rmcomp" when args.Length >= 2 && IsReportedComponent(args[1]):
                ReportMoney(session, Loc.GetString("bank-admin-money-command", ("what", $"{command} {string.Join(' ', args)}")));
                break;
            case "cvar" when args.Length >= 2 && IsMoneyCVar(args[0]):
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
            DiscordSafe(Loc.GetString("bank-admin-money-body",
                ("admin", pending.Admin),
                ("character", pending.Character),
                ("actions", actions),
                ("round", _ticker.RoundId))),
            0xC0392B);
    }

    /// <summary>
    /// Staff's Discord names accounts, never characters: any character name of a player in the round (a body's name,
    /// or the character their mind was) is swapped for their account name. The admin log keeps the full text.
    /// </summary>
    private string DiscordSafe(string text)
    {
        var names = new Dictionary<string, string>();
        foreach (var session in _player.Sessions)
        {
            if (session.AttachedEntity is { } body && !TerminatingOrDeleted(body))
                names.TryAdd(Name(body), session.Name);
        }

        var minds = EntityQueryEnumerator<MindComponent>();
        while (minds.MoveNext(out var mind))
        {
            if (mind.CharacterName is not { } character || mind.UserId is not { } user)
                continue;

            var account = _player.TryGetSessionById(user, out var owner) ? owner.Name : Loc.GetString("bank-discord-unknown-account");
            names.TryAdd(character, account);
        }

        // Longest first, so "Ann Lee" goes before a player simply called "Ann".
        foreach (var (character, account) in names.OrderByDescending(p => p.Key.Length))
        {
            if (character.Length < 3 || string.Equals(character, account, StringComparison.Ordinal))
                continue;

            text = text.Replace(character, Loc.GetString("bank-discord-account", ("account", account)), StringComparison.Ordinal);
        }

        return text;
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
