// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.Database;
using Content.Shared.Popups;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Positions and activities. Both need the partner's yes: one side proposes, the other accepts or declines.
///     A running activity never says or plays anything by itself: on their turn either of them keeps it going (a line
///     and a short burst of its rhythm), holds still, or stops it.
/// </summary>
public sealed partial class IntimacySystem
{
    private static readonly TimeSpan ProposalCooldown = TimeSpan.FromSeconds(2);

    /// <summary>
    ///     How often a running activity checks it can still go on (clothes back on, a body changed).
    /// </summary>
    private static readonly TimeSpan ActivityCheckInterval = TimeSpan.FromSeconds(2);

    /// <summary>
    ///     Beats in the burst played when someone keeps it going, by pace (slow, steady, fast, frantic).
    /// </summary>
    private static readonly int[] BeatBursts = { 3, 4, 6, 8 };

    private void OnProposePosition(EntityUid target, IntimacyPanelComponent comp, IntimacyProposePositionMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session)
            || !Enum.IsDefined(msg.Role)
            || !_proto.TryIndex(msg.Position, out var position)
            || !CanPropose(session, actor))
        {
            return;
        }

        var role = position.Symmetric ? IntimacyRoleSlot.A : msg.Role;
        if (position.GroupOnly || position.ID == session.Position && (position.Symmetric || session.RoleOf(actor) == role))
            return;

        if ((ArrangementLock(session) ?? PostureConflict(session, position, role, actor)
             ?? PositionBlocked(position, role, actor, target)) is { } blocked)
        {
            PopupTo(blocked, actor, actor, PopupType.SmallCaution);
            return;
        }

        session.Pending = new Proposal
        {
            Kind = IntimacyProposalKind.Position,
            Id = position.ID,
            From = actor,
            FromRole = role,
            Expires = _timing.CurTime + ProposalLifetime,
        };
        TurnActed();

        if (AutoAccepts(target))
        {
            TellAutoAccepted(target, Loc.GetString(position.Name));
            AcceptPending(session, target);
            return;
        }

        PopupTo(Loc.GetString("intimacy-proposal-popup", ("user", Ident(actor)), ("what", Loc.GetString(position.Name))),
            target, target, PopupType.Medium);

        RefreshBoth(session);
    }

    private void OnProposeActivity(EntityUid target, IntimacyPanelComponent comp, IntimacyProposeActivityMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session)
            || !_proto.TryIndex(msg.Activity, out var activity)
            || !CanPropose(session, actor))
        {
            return;
        }

        var link = ActivityLink(session, activity);
        if (link == null)
            return;

        // A version for particular bodies has to be one these two can do.
        var variant = msg.Variant;
        if (variant != null && !ActivityVariants(activity, actor, target).Any(v => v.Key == variant))
            return;

        if ((ActivityGroupBlocked(session) ?? ActivityBlocked(session, link, actor, GetView(actor, target, session))) is { } blocked)
        {
            PopupTo(blocked, actor, actor, PopupType.SmallCaution);
            return;
        }

        session.Pending = new Proposal
        {
            Kind = IntimacyProposalKind.Activity,
            Id = activity.ID,
            From = actor,
            Variant = variant,
            Expires = _timing.CurTime + ProposalLifetime,
        };
        TurnActed();

        if (AutoAccepts(target))
        {
            TellAutoAccepted(target, Loc.GetString(activity.Name));
            AcceptPending(session, target);
            return;
        }

        PopupTo(Loc.GetString("intimacy-proposal-popup", ("user", Ident(actor)), ("what", Loc.GetString(activity.Name))),
            target, target, PopupType.Medium);

        RefreshBoth(session);
    }

    /// <summary>
    ///     One proposal at a time. (How often comes from the turns: one suggestion is a whole turn.) A click that
    ///     can't do anything says why instead of doing nothing.
    /// </summary>
    private bool CanPropose(Session session, EntityUid actor)
    {
        if (session.Pending is { } pending && pending.From != actor)
        {
            PopupTo(Loc.GetString("intimacy-proposal-answer-first"), actor, actor, PopupType.SmallCaution);
            return false;
        }

        return true;
    }

    private void OnRespond(EntityUid target, IntimacyPanelComponent comp, IntimacyRespondMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session) || session.Pending is not { } pending)
            return;

        // The proposer can only take it back.
        if (pending.From == actor)
        {
            if (!msg.Accept)
            {
                session.Pending = null;
                RefreshBoth(session);
            }

            return;
        }

        if (!msg.Accept)
        {
            session.Pending = null;
            PopupTo(Loc.GetString("intimacy-proposal-declined", ("target", Ident(actor))),
                pending.From, pending.From, PopupType.Medium);
            RefreshBoth(session);
            return;
        }

        AcceptPending(session, actor, msg.Finish);
    }

    /// <summary>
    ///     <paramref name="actor"/> says yes to what their partner suggested (by answering, or ahead of time with
    ///     auto-accept on). Saying yes to coming together can pick how they finish (<paramref name="finish"/>).
    /// </summary>
    private void AcceptPending(Session session, EntityUid actor, ProtoId<IntimacyFinishPrototype>? finish = null)
    {
        if (session.Pending is not { } pending || pending.From == actor)
            return;

        session.Pending = null;

        switch (pending.Kind)
        {
            case IntimacyProposalKind.Position when _proto.TryIndex<IntimacyPositionPrototype>(pending.Id, out var position):
                // Things may have changed while the proposal waited (someone stood up from their chair).
                if ((ArrangementLock(session) ?? PostureConflict(session, position, pending.FromRole, pending.From)
                     ?? PositionBlocked(position, pending.FromRole, pending.From, actor)) is { } blocked)
                {
                    PopupTo(blocked, actor, actor, PopupType.SmallCaution);
                    PopupTo(blocked, pending.From, pending.From, PopupType.SmallCaution);
                    break;
                }

                var roleA = pending.FromRole == IntimacyRoleSlot.A ? pending.From : actor;
                ApplyPosition(session, position, roleA);
                break;

            case IntimacyProposalKind.Activity when _proto.TryIndex<IntimacyActivityPrototype>(pending.Id, out var activity):
                var link = ActivityLink(session, activity);
                if (link == null)
                    break;

                // Things may have changed while the proposal waited (clothes went back on).
                if ((ActivityGroupBlocked(session)
                     ?? ActivityBlocked(session, link, pending.From, GetView(pending.From, actor, session))) is { } activityBlocked)
                {
                    PopupTo(activityBlocked, pending.From, pending.From, PopupType.SmallCaution);
                    break;
                }

                StartActivity(session, activity, pending.From, pending.Variant);
                break;

            case IntimacyProposalKind.ClimaxTogether:
                ClimaxTogether(session, pending.From, actor, pending.Id, finish);
                break;
        }

        RefreshBoth(session);
    }

    private void OnLeavePosition(EntityUid target, IntimacyPanelComponent comp, IntimacyLeavePositionMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session))
            return;

        // In a group arrangement, easing out means the whole group does.
        if (ArrangementLock(session) != null)
        {
            LeaveArrangement(actor);
            return;
        }

        if (session.Position == DefaultPosition())
            return;

        var me = EnsureComp<IntimacyParticipantComponent>(actor);
        var now = _timing.CurTime;
        if (now < me.NextProposal)
            return;

        me.NextProposal = now + ProposalCooldown;

        // Easing out of a position needs nobody's permission.
        ApplyPosition(session, _proto.Index(DefaultPosition()), actor);
        RefreshBoth(session);
    }

    private void ApplyPosition(Session session, IntimacyPositionPrototype position, EntityUid roleA)
    {
        var roleB = session.Other(roleA);
        session.Position = position.ID;
        session.RoleA = roleA;

        var posA = XformSystem.GetWorldPosition(roleA);
        var posB = XformSystem.GetWorldPosition(roleB);
        var aToB = posB - posA;
        if (aToB.LengthSquared() > 0.0001f)
        {
            switch (position.Facing)
            {
                case IntimacyFacing.FaceEachOther:
                    _rotate.TryFaceAngle(roleA, Angle.FromWorldVec(aToB));
                    _rotate.TryFaceAngle(roleB, Angle.FromWorldVec(-aToB));
                    break;
                case IntimacyFacing.ABehindB:
                    _rotate.TryFaceAngle(roleA, Angle.FromWorldVec(aToB));
                    _rotate.TryFaceAngle(roleB, Angle.FromWorldVec(aToB));
                    break;
            }
        }

        SetPosture(session, roleA, position.GetRole(IntimacyRoleSlot.A).Posture);
        SetPosture(session, roleB, position.GetRole(IntimacyRoleSlot.B).Posture);

        // How side A compares to side B decides how it plays out: scooped up or climbed into, pinned or perched.
        var posKey = $"intimacy-pos-{Key(position.ID)}";
        var keys = new List<string>(8);
        var sizeWords = SizeWords(roleA, roleB, position.SizeBy, BothStanding(session));
        if (RollSize(sizeWords, SizePositionChance))
            keys.AddRange(SizeKeys(posKey, sizeWords));

        keys.Add(posKey);
        var line = PickLine(keys, PositionArgs(roleA, roleB));
        session.PositionLine = line;
        Narrate(session, roleA, line);

        // What they were doing carries on if it still works here (oral wherever a mouth still reaches); otherwise it
        // ends, and says so.
        if (session.Activity is { Group: null } running && !ActivityStillFits(session, running))
            StopActivity(session, null);

        ApplyEffects(position.Effects, roleA, roleB);
        var changedA = new IntimacyPositionChangedEvent(roleB, position.ID, IntimacyRoleSlot.A);
        RaiseLocalEvent(roleA, ref changedA);
        var changedB = new IntimacyPositionChangedEvent(roleA, position.ID, IntimacyRoleSlot.B);
        RaiseLocalEvent(roleB, ref changedB);

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"{ToPrettyString(roleA):player} and {ToPrettyString(roleB):player} moved into {position.ID}");
    }

    /// <summary>
    ///     Whether a running activity can go on in the session's current position: the position offers it, or it goes
    ///     wherever the reach is right and the lead still has that reach.
    /// </summary>
    private bool ActivityStillFits(Session session, RunningActivity running)
    {
        if (!_proto.TryIndex(running.Id, out var activity))
            return false;

        if (_proto.Index(session.Position).Activities.Any(l => l.Activity == running.Id))
            return true;

        return activity.AnyPosition is { } need && ReachesForActivity(session, running.Lead, session.Other(running.Lead), need);
    }

    /// <summary>
    ///     Lies a partner down for lying positions, and stands them back up afterwards if this session laid them
    ///     down. Anyone knocked down for another reason stays down.
    /// </summary>
    private void SetPosture(Session session, EntityUid uid, IntimacyPosture posture)
    {
        if (posture == IntimacyPosture.Lying)
        {
            if (_standing.IsDown(uid))
                return;

            if (_standing.Down(uid, playSound: false, dropHeldItems: false))
                session.LaidDown.Add(uid);

            return;
        }

        if (session.LaidDown.Remove(uid))
            _standing.Stand(uid);
    }

    private void StartActivity(
        Session session,
        IntimacyActivityPrototype activity,
        EntityUid lead,
        string? variant = null,
        GroupRunning? group = null)
    {
        var now = _timing.CurTime;
        var running = new RunningActivity
        {
            Id = activity.ID,
            Lead = lead,
            Pace = activity.Paces.Count > 0 ? activity.Paces[0] : IntimacyPace.Slow,
            NextCheck = now + ActivityCheckInterval,
            NextBeat = now + TimeSpan.FromSeconds(0.5),
            Variant = variant,
            Group = group,
        };

        if (group != null)
            running.Pace = FitPace(activity, group.Pace);

        session.Activity = running;

        var partner = session.Other(lead);

        // A group activity narrates its own start, for everyone at once.
        if (group == null)
        {
            var startKey = $"intimacy-activity-{Key(activity.ID)}-start";
            var keys = new List<string>(8);

            // Lines for these two bodies first ("intimacy-activity-oral-penis-start").
            if (AnatomyFor(session, running) is { } anatomy)
                keys.Add($"intimacy-activity-{Key(activity.ID)}-{anatomy.Key}-start");

            var sizeWords = SizeWords(lead, partner, activity.SizeBy, BothStanding(session));
            if (RollSize(sizeWords, SizeActivityStartChance))
                keys.AddRange(SizeKeys(startKey, sizeWords));

            keys.Add(startKey);
            var line = PickLine(keys, ActivityArgs(lead, partner));
            session.ActivityLine = line;
            Narrate(session, lead, line);

            // It starts with a first few beats.
            running.BeatsLeft = BeatBursts[0];
        }

        var startedLead = new IntimacyActivityStartedEvent(partner, activity.ID, true);
        RaiseLocalEvent(lead, ref startedLead);
        var startedPartner = new IntimacyActivityStartedEvent(lead, activity.ID, false);
        RaiseLocalEvent(partner, ref startedPartner);

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"{ToPrettyString(lead):player} started {activity.ID} with {ToPrettyString(partner):player}");
    }

    private void StopActivity(Session session, EntityUid? by, bool silent = false)
    {
        if (session.Activity is not { } running)
            return;

        session.Activity = null;
        session.ActivityLine = null;

        // One link of a group activity dropping out: the group decides whether the rest goes on.
        if (running.Group is { } group)
            OnGroupLinkStopped(group, session);

        foreach (var uid in new[] { session.First, session.Second })
        {
            if (TerminatingOrDeleted(uid))
                continue;

            var stopped = new IntimacyActivityStoppedEvent(session.Other(uid), running.Id);
            RaiseLocalEvent(uid, ref stopped);
        }

        if (silent)
            return;

        var user = by ?? running.Lead;
        var stopKeys = new List<string>(3);
        if (AnatomyFor(session, running) is { } anatomy)
        {
            stopKeys.Add($"intimacy-activity-{Key(running.Id.Id)}-{anatomy.Key}-stop");
        }

        stopKeys.Add($"intimacy-activity-{Key(running.Id.Id)}-stop");
        stopKeys.Add("intimacy-activity-stop");
        Narrate(session, user, PickLine(stopKeys, ActivityArgs(user, session.Other(user))));
    }

    private void OnStopActivity(EntityUid target, IntimacyPanelComponent comp, IntimacyStopActivityMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session) || session.Activity is not { } running)
            return;

        // Part of something the whole group does: stopping it stops it for everyone.
        if (running.Group is { } group && _groupOf.TryGetValue(actor, out var actorGroup))
        {
            StopGroupActivity(actorGroup, actor, group);
            return;
        }

        StopActivity(session, actor);
        RefreshBoth(session);
    }

    /// <summary>
    ///     Keeping it going on one's turn: at a new pace or depth, or holding still. Either of the two can; the pace goes
    ///     for both, the depth is the decider's (the other one asks for it).
    /// </summary>
    private void OnMove(EntityUid target, IntimacyPanelComponent comp, IntimacyMoveMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session)
            || session.Activity is not { } running
            || !_proto.TryIndex(running.Id, out var activity)
            || msg.Pace is { } wanted && !activity.Paces.Contains(wanted)
            || msg.Pace is { } defined && !Enum.IsDefined(defined)
            || msg.Depth is { } depth && !Enum.IsDefined(depth))
        {
            return;
        }

        TurnActed();
        var lead = running.Lead;

        // Part of something the whole group does: the group's pace, and now and then a line about all of them.
        if (running.Group is { } groupRunning)
        {
            if (!msg.Hold && msg.Pace is { } groupPace && groupPace != running.Pace)
                SetGroupPace(actor, groupPace);

            if (msg.Depth is { } groupDepth)
                ChangeDepth(session, running, actor, groupDepth);

            if (msg.Hold)
            {
                Hold(session, running, actor);
                return;
            }

            running.Held = false;
            if (_groupOf.TryGetValue(actor, out var group)
                && group.Arrangement is { } arrangement
                && _proto.TryIndex(groupRunning.Id, out var groupProto)
                && _random.Prob(groupProto.GroupLineChance))
            {
                NarrateGroup(group, actor,
                    PickLine(GroupLineKeys(groupRunning, arrangement, Key(running.Pace)), CastArgs(arrangement.Cast, actor)));
                Beat(session, running, activity);

                // The whole group got its line this round.
                foreach (var link in groupRunning.Links)
                    _roundNarrated?.Add(link);

                return;
            }

            ActivityLine(session, running, activity, actor);
            return;
        }

        if (msg.Depth is { } newDepth)
            ChangeDepth(session, running, actor, newDepth);

        if (msg.Hold)
        {
            Hold(session, running, actor);
            return;
        }

        // Picking up again after holding still, or at a new pace.
        var resumed = running.Held;
        running.Held = false;
        if (msg.Pace is { } pace && pace != running.Pace)
        {
            var faster = pace > running.Pace;
            running.Pace = pace;
            Narrate(session, actor, PickLine(new[] { $"intimacy-pace-{Key(pace)}", faster ? "intimacy-pace-faster" : "intimacy-pace-slower" },
                PairArgs(actor, session.Other(actor))));
        }
        else if (resumed)
        {
            Narrate(session, actor, PickLine(new[] { "intimacy-held-resume" }, PairArgs(actor, session.Other(actor))));
        }

        ActivityLine(session, running, activity, actor);
        RefreshBoth(session);
    }

    /// <summary>
    ///     Sets or asks for a depth as part of keeping it going (see IntimacySystem.Depth).
    /// </summary>
    private void ChangeDepth(Session session, RunningActivity running, EntityUid actor, IntimacyDepth depth)
    {
        if (!TryGetDepthInfo(session, running, out var info) || !AvailableDepths(info).Contains(depth))
            return;

        var current = DepthOf(running, info);
        if (depth == current)
            return;

        var decider = DepthDecider(session, running, out _, out _);
        if (actor != decider)
        {
            AskDepth(session, info, actor, decider, current, depth);

            // Asked of someone who says yes to everything: they give it.
            if (AutoAccepts(decider))
                SetDepth(session, running, info, decider, current, depth);

            return;
        }

        SetDepth(session, running, info, actor, current, depth);
    }

    /// <summary>
    ///     Holding still and staying inside: no rhythm, one line about being so close and so still.
    /// </summary>
    private void Hold(Session session, RunningActivity running, EntityUid actor)
    {
        _roundNarrated?.Add(session);
        running.Held = true;
        running.BeatsLeft = 0;
        var line = PickLine(HeldKeys(session, running, actor, after: false), PairArgs(actor, session.Other(actor)));
        session.ActivityLine = line ?? session.ActivityLine;
        Narrate(session, actor, line);
        RefreshBoth(session);
    }

    /// <summary>
    ///     Lines about holding still: while inside (by who's inside whom, body or mouth), else for the lead or partner.
    ///     <paramref name="after"/>: right after finishing inside, staying there.
    /// </summary>
    private List<string> HeldKeys(Session session, RunningActivity running, EntityUid actor, bool after)
    {
        var keys = new List<string>(4);
        var prefix = after ? "intimacy-held-after" : "intimacy-held";
        if (TryGetDepthInfo(session, running, out var info))
        {
            if (DepthOf(running, info) == IntimacyDepth.Knot)
                keys.Add($"{prefix}-knot-{DepthRole(info, actor)}");

            keys.Add($"{prefix}-{KindKey(info.Into)}-{DepthRole(info, actor)}");
        }

        keys.Add($"{prefix}-{(actor == running.Lead ? "lead" : "partner")}");
        keys.Add(prefix);
        return keys;
    }

    /// <summary>
    ///     How much softer the rhythm keeps time between rounds than in the burst right after a line, in dB.
    /// </summary>
    private const float AmbientBeatQuieter = 4f;

    /// <summary>
    ///     Keeps the rhythm going at its pace (a burst after each line, softer in between), and checks every couple of
    ///     seconds that it can still go on. Lines come from rounds.
    /// </summary>
    private void TickActivity(Session session, RunningActivity running, TimeSpan now)
    {
        if (!_proto.TryIndex(running.Id, out var activity))
        {
            session.Activity = null;
            return;
        }

        var lead = running.Lead;
        var partner = session.Other(lead);

        // The rhythm never stops while it runs (only the lines wait for the rounds): right after a line a short burst
        // at full strength, in between it keeps time a little softer. Several at once in a group would drown each
        // other out: they play a little quieter.
        if (!running.Held && activity.BeatSound != null && now >= running.NextBeat)
        {
            var burst = running.BeatsLeft > 0;
            if (burst)
                running.BeatsLeft--;

            var volume = activity.Pick(activity.BeatVolumes, running.Pace, -8f)
                         - (running.Group != null ? 3f : 0f)
                         - (burst ? 0f : AmbientBeatQuieter);
            PlayIntimate(activity.BeatSound, partner,
                AudioParams.Default.WithVolume(volume).WithMaxDistance(9f).WithVariation(0.06f));

            var interval = activity.Pick(activity.BeatIntervals, running.Pace, 1f);
            running.NextBeat = now + TimeSpan.FromSeconds(interval * _random.NextFloat(0.9f, 1.1f));
        }

        if (now < running.NextCheck)
            return;

        running.NextCheck = now + ActivityCheckInterval;

        // Clothes went back on, or a body changed: it can't go on like this.
        if (ActivityRequirementsBlocked(activity, lead, partner, lead) is { } gone)
        {
            PopupTo(gone, lead, lead, PopupType.SmallCaution);
            PopupTo(ActivityRequirementsBlocked(activity, lead, partner, partner) ?? gone, partner, partner, PopupType.SmallCaution);
            StopActivity(session, null);
            RefreshBoth(session);
        }
    }

    /// <summary>
    ///     Starts a burst of rhythm for someone keeping it going.
    /// </summary>
    private void Beat(Session session, RunningActivity running, IntimacyActivityPrototype activity)
    {
        if (activity.BeatSound == null || running.Held)
            return;

        running.BeatsLeft = BeatBursts[Math.Clamp((int) running.Pace, 0, BeatBursts.Length - 1)];
        running.NextBeat = _timing.CurTime;
    }

    /// <summary>
    ///     <paramref name="speaker"/> keeps it going: a line from the lead's side or the partner's (how it feels at this
    ///     depth, the bodies doing it, their stance), its sound and a burst of its rhythm, and its tick effects.
    /// </summary>
    private void ActivityLine(Session session, RunningActivity running, IntimacyActivityPrototype activity, EntityUid speaker)
    {
        // It got its line this round: it doesn't also carry on by itself at the end of it.
        _roundNarrated?.Add(session);
        var lead = running.Lead;
        var partner = session.Other(lead);
        var id = Key(activity.ID);
        var anatomy = AnatomyFor(session, running);
        var anatomyId = anatomy != null ? $"{id}-{anatomy.Key}" : null;
        var keys = new List<string>(12);
        var other = session.Other(speaker);

        // The partner's side when it's their turn (and there are lines for it); the lead's otherwise.
        var partnerLine = speaker != lead
                          && (anatomyId != null && HasLines($"intimacy-activity-{anatomyId}-partner") || HasLines($"intimacy-activity-{id}-partner"));
        if (!partnerLine)
        {
            speaker = lead;
            other = partner;
        }

        var roll = _random.NextFloat();
        if (!partnerLine && roll < 0.22f && StanceKey(lead) is { } stance
            && (anatomyId != null && HasLines($"intimacy-activity-{anatomyId}-{stance}") || HasLines($"intimacy-activity-{id}-{stance}")))
        {
            if (anatomyId != null)
                keys.Add($"intimacy-activity-{anatomyId}-{stance}");

            keys.Add($"intimacy-activity-{id}-{stance}");
        }
        else if (!partnerLine && anatomy != null && _random.Prob(GenitalActivityLineChance))
        {
            // The genitals it's all about: a knot, a sheath, how big.
            foreach (var featureKey in AnatomyFeatureKeys($"intimacy-activity-{anatomyId}", anatomy, lead, partner))
            {
                if (HasLines(featureKey))
                    keys.Add(featureKey);
            }
        }
        else if (!partnerLine && _random.Prob(SpeciesActivityChance))
        {
            // The body it's all about: the partner's footpaws for a foot rub, the lead's own for footplay.
            var body = activity.AnatomyOf == IntimacyActivitySide.Lead ? lead : partner;
            foreach (var tagKey in TagKeys($"intimacy-activity-{id}", AnatomyTags(body)))
            {
                if (HasLines(tagKey))
                    keys.Add(tagKey);
            }
        }

        // How the one the line is about compares to the other.
        if (keys.Count == 0)
        {
            var sizeWords = SizeWords(speaker, other, activity.SizeBy, BothStanding(session));
            if (RollSize(sizeWords, SizeActivityChance, cap: 0.85f))
                keys.AddRange(SizeKeys(partnerLine ? $"intimacy-activity-{id}-partner" : $"intimacy-activity-{id}", sizeWords));
        }

        if (partnerLine)
        {
            if (anatomyId != null)
            {
                // How it feels at this depth, now and then ("intimacy-activity-ride-vaginal-hilt-partner").
                keys.AddRange(DepthLineKeys(session, running, anatomyId, partnerLine: true));
                keys.Add($"intimacy-activity-{anatomyId}-partner");
            }

            keys.Add($"intimacy-activity-{id}-partner");
        }
        else
        {
            if (anatomyId != null)
            {
                // About half the time it's about how deep it goes ("intimacy-activity-anal-penis-hilt").
                if (keys.Count == 0)
                    keys.AddRange(DepthLineKeys(session, running, anatomyId, partnerLine: false));

                keys.Add($"intimacy-activity-{anatomyId}-{Key(running.Pace)}");
                keys.Add($"intimacy-activity-{anatomyId}");
            }

            keys.Add($"intimacy-activity-{id}-{Key(running.Pace)}");
            keys.Add($"intimacy-activity-{id}");
        }

        var line = PickLine(keys, ActivityArgs(speaker, other));
        session.ActivityLine = line ?? session.ActivityLine;
        Narrate(session, speaker, line);

        if (activity.LineSound != null)
            PlayIntimate(activity.LineSound, partner, ActionSoundParams);

        Beat(session, running, activity);

        ApplyEffects(activity.TickEffects, lead, partner);
        var tickLead = new IntimacyActivityTickEvent(partner, activity.ID, running.Pace, true);
        RaiseLocalEvent(lead, ref tickLead);
        var tickPartner = new IntimacyActivityTickEvent(lead, activity.ID, running.Pace, false);
        RaiseLocalEvent(partner, ref tickPartner);
    }
}
