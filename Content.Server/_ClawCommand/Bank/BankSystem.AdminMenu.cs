// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration.Managers;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared.Administration;
using Robust.Shared.Enums;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// The bank approvals tab of the admin menu: staff see the ATM deposit requests waiting for them (the same ones
/// the bankrequests, bankapprove and bankdeny commands work on) and decide on them from there.
/// </summary>
public sealed partial class BankSystem
{
    [Dependency] private IAdminManager _admins = default!;

    /// <summary>
    /// Admins who opened the tab, kept up to date as requests come and go.
    /// </summary>
    private readonly HashSet<ICommonSession> _requestWatchers = new();

    private void InitializeAdminMenu()
    {
        SubscribeNetworkEvent<BankRequestsRefreshEvent>(OnRequestsRefresh);
        SubscribeNetworkEvent<BankRequestDecisionEvent>(OnRequestDecision);
    }

    private bool IsStaff(ICommonSession session)
    {
        return _admins.HasAdminFlag(session, AdminFlags.Admin);
    }

    private void OnRequestsRefresh(BankRequestsRefreshEvent ev, EntitySessionEventArgs args)
    {
        if (!IsStaff(args.SenderSession))
            return;

        _requestWatchers.Add(args.SenderSession);
        SendRequests(args.SenderSession);
    }

    private void OnRequestDecision(BankRequestDecisionEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!IsStaff(session))
            return;

        var note = CleanReason(ev.Note);
        if (!TryResolveDepositRequest(ev.Id, ev.Approve, session.Name, note.Length == 0 ? null : note, out _))
        {
            // Somebody else got there first: just show the current list.
            SendRequests(session);
        }
    }

    /// <summary>
    /// Sends the current list to every admin who has the tab open. Called whenever it changes.
    /// </summary>
    public void SendRequestsToWatchers()
    {
        _requestWatchers.RemoveWhere(s => s.Status == SessionStatus.Disconnected || !IsStaff(s));
        foreach (var session in _requestWatchers)
        {
            SendRequests(session);
        }
    }

    private void SendRequests(ICommonSession session)
    {
        var now = DateTime.UtcNow;
        var pending = _requests.Values
            .OrderBy(r => r.Id)
            .Select(r => new BankRequestInfo(
                r.Id, r.UserName, r.CharacterName, r.Amount, r.DepositedSoFar, r.Where, r.Reason, r.RoundId,
                (int) Math.Clamp((now - r.RequestedAt).TotalSeconds, 0, int.MaxValue)))
            .ToList();

        var unspent = UnspentDepositApprovals
            .OrderBy(r => r.Id)
            .Select(r => new BankApprovalInfo(r.Id, r.UserName, r.CharacterName, r.Remaining, r.Amount, r.Reason, r.RoundId))
            .ToList();

        RaiseNetworkEvent(new BankRequestsEvent(pending, unspent), session.Channel);
    }
}
