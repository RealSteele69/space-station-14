// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration.Logs;
using Content.Server.Chat.Managers;
using Content.Server.Chat.Systems;
using Content.Server._ClawCommand.Lewd;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.ActionBlocker;
using Content.Shared.Bed.Sleep;
using Content.Shared.Body;
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mobs.Systems;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.SSDIndicator;
using Content.Shared.Standing;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - runs the intimacy panel. See <see cref="SharedIntimacySystem"/>.
/// </summary>
/// <remarks>
///     A panel is a bound interface on the partner, opened by the one looking at them. Once both partners have it
///     open on each other they share a <see cref="Session"/>, which holds the position they agreed on, a proposal
///     waiting for an answer and the activity running. Everything a client asks for is checked again here.
/// </remarks>
public sealed partial class IntimacySystem : SharedIntimacySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ILocalizationManager _loc = default!;
    [Dependency] private INetConfigurationManager _netCfg = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IChatManager _chatManager = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private MobStateSystem _mobStateSystem = default!;
    [Dependency] private ActionBlockerSystem _actionBlocker = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private IngestionSystem _ingestion = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private StandingStateSystem _standing = default!;
    [Dependency] private RotateToFaceSystem _rotate = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedHideableHumanoidLayersSystem _hideable = default!;
    [Dependency] private LewdReservoirSystem _reservoir = default!;
    [Dependency] private SharedVisualBodySystem _visualBody = default!;

    // Claw Command - once a second: every open panel rebuilds its whole state on each poll. Anything a player does
    // already refreshes both panels at once, so this only catches changes like distance and clothing.
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ProposalLifetime = TimeSpan.FromSeconds(45);

    /// <summary>
    ///     Who has the panel open on whom.
    /// </summary>
    private readonly Dictionary<EntityUid, EntityUid> _openOn = new();

    /// <summary>
    ///     Both partners of a session point at the same session.
    /// </summary>
    private readonly Dictionary<EntityUid, Session> _sessions = new();

    private readonly List<Session> _sessionList = new();
    private readonly Dictionary<EntityUid, string> _lastSignature = new();
    private readonly Dictionary<(EntityUid From, EntityUid To), TimeSpan> _lastInvite = new();
    private TimeSpan _nextRefresh;

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<IntimacyPanelComponent>(IntimacyUiKey.Key, subs =>
        {
            subs.Event<BoundUIOpenedEvent>(OnPanelOpened);
            subs.Event<BoundUIClosedEvent>(OnPanelClosed);
            subs.Event<IntimacyActMessage>(OnAct);
            subs.Event<IntimacyProposePositionMessage>(OnProposePosition);
            subs.Event<IntimacyProposeActivityMessage>(OnProposeActivity);
            subs.Event<IntimacyRespondMessage>(OnRespond);
            subs.Event<IntimacySetPaceMessage>(OnSetPace);
            subs.Event<IntimacyStopActivityMessage>(OnStopActivity);
            subs.Event<IntimacyLeavePositionMessage>(OnLeavePosition);
            subs.Event<IntimacySetStatusMessage>(OnSetStatus);
            subs.Event<IntimacyVoiceMessage>(OnVoice);
            subs.Event<IntimacyTurnPartnerMessage>(OnTurnPartner);
            subs.Event<IntimacyClimaxMessage>(OnClimax);
        });

        SubscribeLocalEvent<IntimacyParticipantComponent, EntityTerminatingEvent>(OnParticipantTerminating);

        _proto.PrototypesReloaded += OnPrototypesReloaded;
        ValidatePrototypes();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _proto.PrototypesReloaded -= OnPrototypesReloaded;
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<IntimacyPositionPrototype>() || args.WasModified<IntimacyActionPrototype>()
            || args.WasModified<IntimacyZonePrototype>() || args.WasModified<IntimacyActivityPrototype>()
            || args.WasModified<IntimacyVoicePrototype>() || args.WasModified<IntimacyMoodPrototype>()
            || args.WasModified<IntimacyAnatomyPrototype>() || args.WasModified<IntimacyGenitalPrototype>()
            || args.WasModified<IntimacyGarmentPrototype>() || args.WasModified<IntimacyClothingWordPrototype>())
        {
            ClearCaches();
            ValidatePrototypes();
        }
    }

    #region Sessions

    private sealed class Session
    {
        public EntityUid First;
        public EntityUid Second;

        public ProtoId<IntimacyPositionPrototype> Position;

        /// <summary>
        ///     Who has side A of the position.
        /// </summary>
        public EntityUid RoleA;

        public Proposal? Pending;
        public RunningActivity? Activity;

        /// <summary>
        ///     Partners this session laid down, to stand back up when it ends.
        /// </summary>
        public readonly HashSet<EntityUid> LaidDown = new();

        public bool Ended;

        public EntityUid Other(EntityUid uid) => uid == First ? Second : First;

        public IntimacyRoleSlot RoleOf(EntityUid uid) => uid == RoleA ? IntimacyRoleSlot.A : IntimacyRoleSlot.B;

        public EntityUid InRole(IntimacyRoleSlot slot) => slot == IntimacyRoleSlot.A ? RoleA : Other(RoleA);
    }

    private sealed class Proposal
    {
        public IntimacyProposalKind Kind;
        public string Id = string.Empty;
        public EntityUid From;

        /// <summary>
        ///     The side the proposer would take (positions).
        /// </summary>
        public IntimacyRoleSlot FromRole;

        public TimeSpan Expires;
    }

    private sealed class RunningActivity
    {
        public ProtoId<IntimacyActivityPrototype> Id;
        public EntityUid Lead;
        public IntimacyPace Pace;
        public TimeSpan NextLine;
        public TimeSpan NextBeat;
    }

    protected override void OpenPanel(EntityUid user, EntityUid target)
    {
        if (!CanPair(user, target, out var reason))
        {
            _popup.PopupEntity(reason, user, user, PopupType.SmallCaution);
            return;
        }

        EnsureComp<IntimacyPanelComponent>(target);
        if (!_ui.HasUi(target, IntimacyUiKey.Key))
        {
            // Slightly more than the pairing range, so standing right at the edge doesn't flicker it shut.
            _ui.SetUi(target, IntimacyUiKey.Key,
                new InterfaceData("IntimacyBoundUserInterface", Range + 0.3f, requireInputValidation: false));
        }

        // One panel at a time.
        if (_openOn.TryGetValue(user, out var previous) && previous != target)
            _ui.CloseUi(previous, IntimacyUiKey.Key, user);

        _ui.OpenUi(target, IntimacyUiKey.Key, user);
    }

    private void OnPanelOpened(EntityUid target, IntimacyPanelComponent comp, BoundUIOpenedEvent args)
    {
        var actor = args.Actor;
        if (!CanPair(actor, target, out var reason))
        {
            _popup.PopupEntity(reason, actor, actor, PopupType.SmallCaution);
            _ui.CloseUi(target, IntimacyUiKey.Key, actor);
            return;
        }

        _openOn[actor] = target;
        _lastSignature.Remove(actor);
        EnsureComp<IntimacyParticipantComponent>(actor);

        if (_openOn.TryGetValue(target, out var back) && back == actor)
            StartSession(target, actor);
        else
            Invite(actor, target);

        RefreshPanel(actor, force: true);
    }

    private void OnPanelClosed(EntityUid target, IntimacyPanelComponent comp, BoundUIClosedEvent args)
    {
        var actor = args.Actor;
        if (_openOn.TryGetValue(actor, out var openOn) && openOn == target)
            _openOn.Remove(actor);

        _lastSignature.Remove(actor);

        if (_sessions.TryGetValue(actor, out var session) && session.Other(actor) == target)
            EndSession(session, actor);
        else if (_openOn.TryGetValue(target, out var theirs) && theirs == actor)
            RefreshPanel(target, force: true);
    }

    private void OnParticipantTerminating(Entity<IntimacyParticipantComponent> ent, ref EntityTerminatingEvent args)
    {
        if (_sessions.TryGetValue(ent, out var session))
            EndSession(session, null);

        if (_openOn.Remove(ent, out var target) && !TerminatingOrDeleted(target))
            _ui.CloseUi(target, IntimacyUiKey.Key, ent.Owner);

        foreach (var (actor, on) in _openOn.ToArray())
        {
            if (on == ent.Owner)
                _openOn.Remove(actor);
        }
    }

    private void StartSession(EntityUid first, EntityUid second)
    {
        if (_sessions.ContainsKey(first) || _sessions.ContainsKey(second))
            return;

        var session = new Session
        {
            First = first,
            Second = second,
            Position = DefaultPosition(),
            RoleA = first,
        };

        _sessions[first] = session;
        _sessions[second] = session;
        _sessionList.Add(session);

        EnsureComp<IntimacyParticipantComponent>(first);
        EnsureComp<IntimacyParticipantComponent>(second);

        foreach (var uid in new[] { first, second })
        {
            var partner = session.Other(uid);
            var started = new IntimacySessionStartedEvent(partner);
            RaiseLocalEvent(uid, ref started);
            _popup.PopupEntity(Loc.GetString("intimacy-connected", ("partner", Identity.Entity(partner, EntityManager))),
                uid, uid, PopupType.Medium);
            RefreshPanel(uid, force: true);
        }

        NarrateMeeting(session);

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"{ToPrettyString(first):player} and {ToPrettyString(second):player} opened the intimacy panel on each other");
    }

    /// <summary>
    ///     Ends a session. <paramref name="closedBy"/> is the partner who closed their panel, if that's why.
    /// </summary>
    private void EndSession(Session session, EntityUid? closedBy)
    {
        if (session.Ended)
            return;

        session.Ended = true;
        if (session.Activity != null)
            StopActivity(session, null, silent: true);

        _sessions.Remove(session.First);
        _sessions.Remove(session.Second);
        _sessionList.Remove(session);

        foreach (var uid in session.LaidDown)
        {
            if (!TerminatingOrDeleted(uid))
                _standing.Stand(uid);
        }

        foreach (var uid in new[] { session.First, session.Second })
        {
            if (TerminatingOrDeleted(uid))
                continue;

            var ended = new IntimacySessionEndedEvent(session.Other(uid));
            RaiseLocalEvent(uid, ref ended);

            if (closedBy != null && uid != closedBy)
            {
                _popup.PopupEntity(Loc.GetString("intimacy-ended-by-partner",
                    ("partner", Identity.Entity(closedBy.Value, EntityManager))), uid, uid, PopupType.Medium);
            }

            _lastSignature.Remove(uid);
            RefreshPanel(uid, force: true);
        }

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"Intimate session between {ToPrettyString(session.First):player} and {ToPrettyString(session.Second):player} ended");
    }

    /// <summary>
    ///     Tells <paramref name="target"/> that <paramref name="actor"/> opened the panel on them, unless they turned
    ///     invitations off or were told recently.
    /// </summary>
    private void Invite(EntityUid actor, EntityUid target)
    {
        if (!TryComp<ActorComponent>(target, out var targetActor) || !InvitesEnabled(target))
            return;

        var now = _timing.CurTime;
        var key = (actor, target);
        var cooldown = TimeSpan.FromSeconds(Math.Max(0f, Cfg.GetCVar(ClawCCVars.IntimacyInviteCooldown)));
        if (_lastInvite.TryGetValue(key, out var last) && now - last < cooldown)
            return;

        _lastInvite[key] = now;

        var who = Identity.Entity(actor, EntityManager);
        _popup.PopupEntity(Loc.GetString("intimacy-invite-popup", ("user", who)), target, target, PopupType.Medium);

        var message = Loc.GetString("intimacy-invite-chat", ("user", who));
        var wrapped = Loc.GetString("intimacy-narration-wrap", ("message", FormattedMessage.EscapeText(message)));
        _chatManager.ChatMessageToOne(ChatChannel.Subtle, message, wrapped, EntityUid.Invalid, false,
            targetActor.PlayerSession.Channel);
    }

    private bool InvitesEnabled(EntityUid uid)
    {
        return !TryComp<ActorComponent>(uid, out var actor)
               || _netCfg.GetClientCVar(actor.PlayerSession.Channel, ClawCCVars.IntimacyInvites);
    }

    private bool AutoReacts(EntityUid uid)
    {
        return TryComp<ActorComponent>(uid, out var actor)
               && _netCfg.GetClientCVar(actor.PlayerSession.Channel, ClawCCVars.IntimacyAutoReact);
    }

    /// <summary>
    ///     Whether <paramref name="uid"/> can take part at all: an adult player character, awake and conscious.
    /// </summary>
    private bool CanTakePart(EntityUid uid, out string reason)
    {
        reason = string.Empty;
        var who = Identity.Entity(uid, EntityManager);

        if (!Cfg.GetCVar(ClawCCVars.IntimacyEnabled))
        {
            reason = Loc.GetString("intimacy-disabled");
            return false;
        }

        if (!TryComp<HumanoidProfileComponent>(uid, out var profile) || !IsOldEnough(profile))
        {
            reason = Loc.GetString("intimacy-not-eligible", ("target", who));
            return false;
        }

        if (!HasComp<ActorComponent>(uid) || TryComp<SSDIndicatorComponent>(uid, out var ssd) && ssd.IsSSD)
        {
            reason = Loc.GetString("intimacy-not-present", ("target", who));
            return false;
        }

        if (!_mobStateSystem.IsAlive(uid) || HasComp<SleepingComponent>(uid))
        {
            reason = Loc.GetString("intimacy-not-awake", ("target", who));
            return false;
        }

        if (_container.IsEntityInContainer(uid))
        {
            reason = Loc.GetString("intimacy-inside-something", ("target", who));
            return false;
        }

        var eligibility = new IntimacyEligibilityEvent();
        RaiseLocalEvent(uid, ref eligibility);
        if (eligibility.DenyReason is { } denied)
        {
            reason = denied;
            return false;
        }

        return true;
    }

    private bool CanPair(EntityUid user, EntityUid target, out string reason)
    {
        if (user == target)
        {
            reason = Loc.GetString("intimacy-not-eligible", ("target", Identity.Entity(target, EntityManager)));
            return false;
        }

        if (!CanTakePart(user, out reason) || !CanTakePart(target, out reason))
            return false;

        if (!InIntimacyRange(user, target))
        {
            reason = Loc.GetString("intimacy-verb-too-far");
            return false;
        }

        if (_sessions.TryGetValue(target, out var theirs) && theirs.Other(target) != user)
        {
            reason = Loc.GetString("intimacy-busy", ("target", Identity.Entity(target, EntityManager)));
            return false;
        }

        if (_sessions.TryGetValue(user, out var mine) && mine.Other(user) != target)
        {
            reason = Loc.GetString("intimacy-already-busy", ("partner", Identity.Entity(mine.Other(user), EntityManager)));
            return false;
        }

        return true;
    }

    private bool SessionStillValid(Session session)
    {
        var (a, b) = (session.First, session.Second);
        if (TerminatingOrDeleted(a) || TerminatingOrDeleted(b))
            return false;

        if (!_openOn.TryGetValue(a, out var aOn) || aOn != b || !_openOn.TryGetValue(b, out var bOn) || bOn != a)
            return false;

        return CanTakePart(a, out _) && CanTakePart(b, out _) && InIntimacyRange(a, b);
    }

    /// <summary>
    ///     The session <paramref name="actor"/> is in with <paramref name="target"/>, if both have the panel open
    ///     on each other.
    /// </summary>
    private bool TryGetSession(EntityUid actor, EntityUid target, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Session? session)
    {
        return _sessions.TryGetValue(actor, out session) && !session.Ended && session.Other(actor) == target;
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        foreach (var session in _sessionList.ToArray())
        {
            if (session.Ended)
                continue;

            if (session.Pending is { } pending && now > pending.Expires)
            {
                session.Pending = null;
                RefreshBoth(session);
            }

            if (session.Activity is { } activity)
                TickActivity(session, activity, now);
        }

        if (now < _nextRefresh)
            return;

        _nextRefresh = now + RefreshInterval;

        // Claw Command - invite cooldowns only matter for a while; drop old ones so the table doesn't grow forever.
        if (_lastInvite.Count > 0)
        {
            var keep = TimeSpan.FromSeconds(Math.Max(0f, Cfg.GetCVar(ClawCCVars.IntimacyInviteCooldown)));
            foreach (var (key, time) in _lastInvite)
            {
                if (now - time >= keep)
                    _lastInvite.Remove(key);
            }
        }

        foreach (var session in _sessionList.ToArray())
        {
            if (!session.Ended && !SessionStillValid(session))
                EndSession(session, null);
        }

        foreach (var actor in _openOn.Keys.ToArray())
        {
            RefreshPanel(actor);
        }
    }

    private void RefreshBoth(Session session)
    {
        RefreshPanel(session.First, force: true);
        RefreshPanel(session.Second, force: true);
    }

    /// <summary>
    ///     Sends <paramref name="actor"/> their panel state if anything in it changed.
    /// </summary>
    private void RefreshPanel(EntityUid actor, bool force = false)
    {
        if (!_openOn.TryGetValue(actor, out var target) || TerminatingOrDeleted(target))
            return;

        var state = BuildState(actor, target);
        var signature = state.Signature();
        if (!force && _lastSignature.TryGetValue(actor, out var last) && last == signature)
            return;

        _lastSignature[actor] = signature;
        _ui.ServerSendUiMessage(target, IntimacyUiKey.Key, new IntimacyStateMessage(state), actor);
    }
}
