// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Voting;
using Content.Server.Voting.Managers;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.IdentityManagement;
using Robust.Server.Player;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._ClawCommand.Ert;

/// <summary>
/// Claw Command - community-driven ERTs. A request from a communications console starts a 30 second vote for
/// every player; if "yes" wins outright, a standard team (leader + 3, no admiral) is dispatched exactly like the
/// <c>ert</c> command does, and Discord is pinged. Moderators and admins can cancel a running vote (<c>cancelert</c>).
/// </summary>
/// <remarks>
/// Requests are globally rate limited: 10 minutes after any request, 30 minutes after one that dispatched a team.
/// Both reset at round restart.
/// </remarks>
public sealed partial class ErtVoteSystem : EntitySystem
{
    [Dependency] private IVoteManager _votes = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private ErtSystem _ert = default!;

    public static readonly TimeSpan VoteDuration = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan RequestCooldown = TimeSpan.FromMinutes(10);
    public static readonly TimeSpan DispatchCooldown = TimeSpan.FromMinutes(30);

    /// <summary>
    /// Team size including the leader: the <c>ert</c> command's standard team (1 leader, 1 medic, 2 security).
    /// </summary>
    public const int StandardTeamSize = 4;

    private IVoteHandle? _activeVote;
    private TimeSpan _nextRequestAllowed = TimeSpan.Zero;

    public bool VoteRunning => _activeVote is { Finished: false };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        if (VoteRunning)
            _activeVote!.Cancel();

        _activeVote = null;
        _nextRequestAllowed = TimeSpan.Zero;
    }

    /// <summary>
    /// Starts the crew vote for an ERT requested by <paramref name="user"/> at <paramref name="console"/>.
    /// </summary>
    /// <param name="message">What to tell the requester (localised).</param>
    /// <returns>Whether a vote was started.</returns>
    public bool TryRequestErt(EntityUid user, EntityUid console, out string message)
    {
        if (VoteRunning)
        {
            message = Loc.GetString("ert-vote-already-running");
            return false;
        }

        var now = _timing.CurTime;
        if (now < _nextRequestAllowed)
        {
            var minutes = (int) Math.Ceiling((_nextRequestAllowed - now).TotalMinutes);
            message = Loc.GetString("comms-console-ert-request-cooldown", ("minutes", Math.Max(1, minutes)));
            return false;
        }

        _nextRequestAllowed = now + RequestCooldown;

        var requester = Identity.Name(user, EntityManager);
        _players.TryGetSessionByEntity(user, out var session);

        var vote = _votes.CreateVote(new VoteOptions
        {
            Title = Loc.GetString("ert-vote-title"),
            InitiatorText = Loc.GetString("ert-vote-initiator", ("requester", requester)),
            Duration = VoteDuration,
            Options =
            [
                (Loc.GetString("ert-vote-option-yes"), true),
                (Loc.GetString("ert-vote-option-no"), false),
            ],
            DisplayVotes = true,
        });

        _activeVote = vote;
        vote.OnFinished += (_, args) => OnVoteFinished(vote, args);
        vote.OnCancelled += _ =>
        {
            if (_activeVote == vote)
                _activeVote = null;
        };

        // Asking for help counts as a yes.
        if (session != null && vote.IsEligible(session))
            vote.CastVote(session, 0);

        _adminLog.Add(LogType.Action, LogImpact.High,
            $"{ToPrettyString(user):player} requested an ERT from {ToPrettyString(console)}; a crew vote started.");
        _chatManager.SendAdminAlert(Loc.GetString("ert-vote-admin-alert", ("sender", requester)));

        message = Loc.GetString("comms-console-ert-request-sent");
        return true;
    }

    /// <summary>
    /// Cancels a running ERT vote. Staff only: callers check permissions.
    /// </summary>
    /// <returns>False if no vote was running.</returns>
    public bool TryCancelVote(ICommonSession? by)
    {
        if (!VoteRunning)
            return false;

        var vote = _activeVote!;
        _activeVote = null;
        vote.Cancel();

        _adminLog.Add(LogType.Action, LogImpact.Medium, $"{by?.Name ?? "The server"} cancelled the ERT request vote.");
        _chatManager.DispatchServerAnnouncement(Loc.GetString("ert-vote-cancelled"), Color.Orange);
        return true;
    }

    private void OnVoteFinished(IVoteHandle vote, VoteFinishedEventArgs args)
    {
        if (_activeVote != vote)
            return; // cancelled, or a new round started

        _activeVote = null;

        var yes = args.Votes.Count > 0 ? args.Votes[0] : 0;
        var no = args.Votes.Count > 1 ? args.Votes[1] : 0;

        // "Yes" has to win outright; a tie (including nobody voting) is a no.
        if (args.Winner is not true)
        {
            _adminLog.Add(LogType.Action, LogImpact.Low, $"The ERT request vote failed ({yes} yes, {no} no).");
            _chatManager.DispatchServerAnnouncement(Loc.GetString("ert-vote-failed", ("yes", yes), ("no", no)), Color.Orange);
            return;
        }

        if (!_ert.DispatchSecurityErt(StandardTeamSize, discordNotify: true, admiral: false, admiralAs: null,
                info: line => Log.Info(line),
                error: line => Log.Error(line)))
        {
            _chatManager.DispatchServerAnnouncement(Loc.GetString("ert-vote-dispatch-failed"), Color.Orange);
            return;
        }

        _nextRequestAllowed = _timing.CurTime + DispatchCooldown;

        _adminLog.Add(LogType.Action, LogImpact.High, $"The ERT request vote passed ({yes} yes, {no} no); a team was dispatched.");
        _chatManager.DispatchServerAnnouncement(Loc.GetString("ert-vote-passed", ("yes", yes), ("no", no)), Color.LightGreen);
    }
}
