// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._ClawCommand.Bank;
using Content.Server.GameTicking;
using Content.Shared._ClawCommand.Bank;
using Content.Shared.Cargo.Components;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Stacks;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Administration;

/// <summary>
/// Admins creating or changing spesos is sent to staff's Discord, the same channel as the ATM deposit requests:
/// <list type="bullet">
/// <item>spawning cash (the spawn menu and the spawn command), batched per admin so painting a floor of it
/// is one message. That includes anything holding cash: a briefcase with a bribe in it, a locker, a crate, a bag;</item>
/// <item>editing a cash stack with view variables, with the amount before and after.</item>
/// </list>
/// Everything is also written to the admin log, whether or not a webhook is set.
/// </summary>
public sealed partial class CriticalPlayerAlertSystem
{
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// How long one admin's cash spawns are collected before being sent as one message.
    /// </summary>
    private static readonly TimeSpan CashBatchDelay = TimeSpan.FromSeconds(5);

    private readonly Dictionary<NetUserId, PendingCashSpawn> _pendingCash = new();
    private readonly List<PendingCashEdit> _pendingCashEdits = new();
    private readonly List<NetUserId> _cashToFlush = new();

    /// <summary>
    /// The entity each VV window the server opened shows, to tell when it is cash being edited.
    /// </summary>
    private readonly Dictionary<uint, EntityUid> _vvEntities = new();

    private int CashValue(EntityUid uid)
    {
        return TryComp<StackComponent>(uid, out var stack) ? stack.Count : 1;
    }

    private string CharacterOf(ICommonSession session)
    {
        return session.AttachedEntity is { } body && !TerminatingOrDeleted(body) ? Name(body) : "-";
    }

    /// <summary>
    /// An admin placed or spawned an entity: if it is cash, or holds cash anywhere inside it (a briefcase, a locker,
    /// a bag in a crate), it is reported.
    /// </summary>
    private void TrackCashSpawn(ICommonSession session, EntityUid spawned)
    {
        var bills = new Dictionary<string, int>();
        var total = CollectCash(spawned, bills, 0);
        if (total <= 0 && bills.Count == 0)
            return;

        // What it was spawned as, when the cash isn't the thing itself: "1x BriefcaseSyndieLobbyingBundleFilled".
        var holders = new Dictionary<string, int>();
        if (!HasComp<CashComponent>(spawned))
            holders[MetaData(spawned).EntityPrototype?.ID ?? Name(spawned)] = 1;

        AddCashReport(session, spawned, total, bills, holders);
    }

    /// <summary>
    /// Adds spesos a staff member brought into the world to their batched report (admin chat, admin log, Discord).
    /// </summary>
    private void AddCashReport(ICommonSession session, EntityUid near, int total, Dictionary<string, int> bills, Dictionary<string, int> holders)
    {
        if (!_pendingCash.TryGetValue(session.UserId, out var pending))
        {
            var where = _transform.GetMapCoordinates(near);
            var place = Transform(near).GridUid is { } grid ? $"{Name(grid)} ({where.Position.X:0}, {where.Position.Y:0})" : $"({where.Position.X:0}, {where.Position.Y:0})";
            pending = new PendingCashSpawn(session.Name, CharacterOf(session), place, _timing.CurTime + CashBatchDelay);
            _pendingCash.Add(session.UserId, pending);
        }

        pending.Total += total;
        foreach (var (proto, count) in bills)
        {
            pending.Bills[proto] = pending.Bills.GetValueOrDefault(proto) + count;
        }

        foreach (var (holder, count) in holders)
        {
            pending.Holders[holder] = pending.Holders.GetValueOrDefault(holder) + count;
        }
    }

    /// <summary>
    /// The spesos in an entity and everything inside it, and the bills they are in.
    /// </summary>
    private int CollectCash(EntityUid uid, Dictionary<string, int> bills, int depth)
    {
        if (depth > 8 || TerminatingOrDeleted(uid))
            return 0;

        var total = 0;
        if (HasComp<CashComponent>(uid))
        {
            var proto = MetaData(uid).EntityPrototype?.ID ?? "SpaceCash";
            total += CashValue(uid);
            bills[proto] = bills.GetValueOrDefault(proto) + 1;
        }

        if (TryComp<Robust.Shared.Containers.ContainerManagerComponent>(uid, out var manager))
        {
            foreach (var container in manager.Containers.Values)
            {
                foreach (var contained in container.ContainedEntities)
                {
                    total += CollectCash(contained, bills, depth + 1);
                }
            }
        }

        return total;
    }

    /// <summary>
    /// An admin is about to edit something through view variables: if it is cash, the change is reported
    /// next tick, once it has been applied.
    /// </summary>
    private void TrackCashEdit(ICommonSession session, EntityUid target, string describe, string edit)
    {
        if (!HasComp<CashComponent>(target))
            return;

        _pendingCashEdits.Add(new PendingCashEdit(session.Name, CharacterOf(session), target, ToPrettyString(target).ToString(), describe, edit, CashValue(target)));
    }

    /// <summary>
    /// A VV path (vvwrite and friends) that goes through a cash entity.
    /// </summary>
    private void TrackCashPath(ICommonSession session, string path, string edit)
    {
        foreach (var part in path.Split(['/', ' ', ':', '.'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (NetEntity.TryParse(part, out var net) && TryGetEntity(net, out var entity) && HasComp<CashComponent>(entity))
            {
                TrackCashEdit(session, entity.Value, path, edit);
                return;
            }
        }
    }

    private void UpdateCashReports()
    {
        foreach (var edit in _pendingCashEdits)
        {
            var after = TerminatingOrDeleted(edit.Entity) ? Loc.GetString("generic-unknown") : SharedBankSystem.ToSpesoString(CashValue(edit.Entity));
            var before = SharedBankSystem.ToSpesoString(edit.Before);

            _adminLog.Add(LogType.Bank, LogImpact.High,
                $"{edit.Admin} edited spesos with view variables: {edit.Entity} {edit.Edit}, {before} to {after}");

            _chat.SendAdminAlert(Loc.GetString("bank-admin-cash-vv-alert",
                ("admin", Robust.Shared.Utility.FormattedMessage.EscapeText(edit.Admin)),
                ("character", Robust.Shared.Utility.FormattedMessage.EscapeText(edit.Character)),
                ("entity", Robust.Shared.Utility.FormattedMessage.EscapeText(edit.EntityName)),
                ("edit", Robust.Shared.Utility.FormattedMessage.EscapeText($"({edit.Describe} = {edit.Edit})")),
                ("before", before),
                ("after", after)));

            _bank.PostStaffDiscord(Loc.GetString("bank-admin-cash-vv-title"),
                DiscordSafe(Loc.GetString("bank-admin-cash-vv-body",
                    ("admin", edit.Admin),
                    ("character", edit.Character),
                    ("entity", edit.EntityName),
                    ("edit", $"{edit.Describe} = {edit.Edit}"),
                    ("before", before),
                    ("after", after),
                    ("round", _ticker.RoundId))),
                0xE74C3C);
        }

        _pendingCashEdits.Clear();

        if (_pendingCash.Count == 0)
            return;

        var now = _timing.CurTime;
        foreach (var (user, pending) in _pendingCash)
        {
            if (now >= pending.FlushAt)
                _cashToFlush.Add(user);
        }

        foreach (var user in _cashToFlush)
        {
            FlushCash(_pendingCash[user]);
            _pendingCash.Remove(user);
        }

        _cashToFlush.Clear();
    }

    private void FlushCash(PendingCashSpawn pending)
    {
        var bills = string.Join(", ", pending.Bills.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value}x {kv.Key}"));

        // Cash held inside something says what: "...; inside 1x BriefcaseSyndieLobbyingBundleFilled".
        if (pending.Holders.Count > 0)
        {
            var holders = string.Join(", ", pending.Holders.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Value}x {kv.Key}"));
            bills = $"{bills}; inside {holders}";
        }

        var amount = SharedBankSystem.ToSpesoString(pending.Total);

        _adminLog.Add(LogType.Bank, LogImpact.High, $"{pending.Admin} spawned {amount} in cash ({bills}) at {pending.Where}");

        _chat.SendAdminAlert(Loc.GetString("bank-admin-cash-spawn-alert",
            ("admin", Robust.Shared.Utility.FormattedMessage.EscapeText(pending.Admin)),
            ("character", Robust.Shared.Utility.FormattedMessage.EscapeText(pending.Character)),
            ("amount", amount),
            ("bills", bills),
            ("where", Robust.Shared.Utility.FormattedMessage.EscapeText(pending.Where))));

        _bank.PostStaffDiscord(Loc.GetString("bank-admin-cash-spawn-title"),
            DiscordSafe(Loc.GetString("bank-admin-cash-spawn-body",
                ("admin", pending.Admin),
                ("character", pending.Character),
                ("amount", amount),
                ("bills", bills),
                ("where", pending.Where),
                ("round", _ticker.RoundId))),
            0xE67E22);
    }

    private void FlushAllCash()
    {
        UpdateCashReports();
        foreach (var pending in _pendingCash.Values)
        {
            FlushCash(pending);
        }

        _pendingCash.Clear();
        _vvEntities.Clear();
    }

    private sealed class PendingCashSpawn(string admin, string character, string where, TimeSpan flushAt)
    {
        public readonly string Admin = admin;
        public readonly string Character = character;
        public readonly string Where = where;
        public readonly TimeSpan FlushAt = flushAt;
        public readonly Dictionary<string, int> Bills = new();
        public readonly Dictionary<string, int> Holders = new();
        public int Total;
    }

    private sealed record PendingCashEdit(string Admin, string Character, EntityUid Entity, string EntityName, string Describe, string Edit, int Before);
}
