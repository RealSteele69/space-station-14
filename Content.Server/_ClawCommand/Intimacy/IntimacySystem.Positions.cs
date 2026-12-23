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
///     While an activity runs it narrates itself at its pace and plays its rhythm.
/// </summary>
public sealed partial class IntimacySystem
{
    private static readonly TimeSpan ProposalCooldown = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FirstActivityLine = TimeSpan.FromSeconds(3.5);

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
        if (position.ID == session.Position && (position.Symmetric || session.RoleOf(actor) == role))
            return;

        if (PositionBlocked(position, role, actor, target) is { } blocked)
        {
            _popup.PopupEntity(blocked, actor, actor, PopupType.SmallCaution);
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

        _popup.PopupEntity(Loc.GetString("intimacy-proposal-popup", ("user", Ident(actor)), ("what", Loc.GetString(position.Name))),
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

        var link = _proto.Index(session.Position).Activities.FirstOrDefault(l => l.Activity == activity.ID);
        if (link == null)
            return;

        if (ActivityBlocked(session, link, actor, GetView(actor, target, session)) is { } blocked)
        {
            _popup.PopupEntity(blocked, actor, actor, PopupType.SmallCaution);
            return;
        }

        session.Pending = new Proposal
        {
            Kind = IntimacyProposalKind.Activity,
            Id = activity.ID,
            From = actor,
            Expires = _timing.CurTime + ProposalLifetime,
        };

        _popup.PopupEntity(Loc.GetString("intimacy-proposal-popup", ("user", Ident(actor)), ("what", Loc.GetString(activity.Name))),
            target, target, PopupType.Medium);

        RefreshBoth(session);
    }

    /// <summary>
    ///     One proposal at a time, and not too many in a row.
    /// </summary>
    private bool CanPropose(Session session, EntityUid actor)
    {
        if (session.Pending is { } pending && pending.From != actor)
        {
            _popup.PopupEntity(Loc.GetString("intimacy-proposal-answer-first"), actor, actor, PopupType.SmallCaution);
            return false;
        }

        var me = EnsureComp<IntimacyParticipantComponent>(actor);
        var now = _timing.CurTime;
        if (now < me.NextProposal)
            return false;

        me.NextProposal = now + ProposalCooldown;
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

        session.Pending = null;

        if (!msg.Accept)
        {
            _popup.PopupEntity(Loc.GetString("intimacy-proposal-declined", ("target", Ident(actor))),
                pending.From, pending.From, PopupType.Medium);
            RefreshBoth(session);
            return;
        }

        switch (pending.Kind)
        {
            case IntimacyProposalKind.Position when _proto.TryIndex<IntimacyPositionPrototype>(pending.Id, out var position):
                // Things may have changed while the proposal waited (someone stood up from their chair).
                if (PositionBlocked(position, pending.FromRole, pending.From, actor) is { } blocked)
                {
                    _popup.PopupEntity(blocked, actor, actor, PopupType.SmallCaution);
                    _popup.PopupEntity(blocked, pending.From, pending.From, PopupType.SmallCaution);
                    break;
                }

                var roleA = pending.FromRole == IntimacyRoleSlot.A ? pending.From : actor;
                ApplyPosition(session, position, roleA);
                break;

            case IntimacyProposalKind.Activity when _proto.TryIndex<IntimacyActivityPrototype>(pending.Id, out var activity):
                var link = _proto.Index(session.Position).Activities.FirstOrDefault(l => l.Activity == activity.ID);
                if (link == null
                    || ActivityBlocked(session, link, pending.From, GetView(pending.From, actor, session)) is not null)
                {
                    break;
                }

                StartActivity(session, activity, pending.From);
                break;
        }

        RefreshBoth(session);
    }

    private void OnLeavePosition(EntityUid target, IntimacyPanelComponent comp, IntimacyLeavePositionMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session) || session.Position == DefaultPosition())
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

        if (session.Activity is { } running && position.Activities.All(l => l.Activity != running.Id))
            StopActivity(session, null, silent: true);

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

        Narrate(session, roleA, PickLine(new[] { $"intimacy-pos-{Key(position.ID)}" },
            ("a", Ident(roleA)), ("b", Ident(roleB))));

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"{ToPrettyString(roleA):player} and {ToPrettyString(roleB):player} moved into {position.ID}");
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

    private void StartActivity(Session session, IntimacyActivityPrototype activity, EntityUid lead)
    {
        var now = _timing.CurTime;
        session.Activity = new RunningActivity
        {
            Id = activity.ID,
            Lead = lead,
            Pace = activity.Paces.Count > 0 ? activity.Paces[0] : IntimacyPace.Slow,
            NextLine = now + FirstActivityLine,
            NextBeat = now + TimeSpan.FromSeconds(0.8),
        };

        var partner = session.Other(lead);
        Narrate(session, lead, PickLine(new[] { $"intimacy-activity-{Key(activity.ID)}-start" },
            ("user", Ident(lead)), ("target", Ident(partner))));

        _adminLog.Add(LogType.Intimacy, LogImpact.Low,
            $"{ToPrettyString(lead):player} started {activity.ID} with {ToPrettyString(partner):player}");
    }

    private void StopActivity(Session session, EntityUid? by, bool silent = false)
    {
        if (session.Activity is not { } running)
            return;

        session.Activity = null;
        if (silent)
            return;

        var user = by ?? running.Lead;
        Narrate(session, user, PickLine(new[] { $"intimacy-activity-{Key(running.Id.Id)}-stop", "intimacy-activity-stop" },
            ("user", Ident(user)), ("target", Ident(session.Other(user)))));
    }

    private void OnStopActivity(EntityUid target, IntimacyPanelComponent comp, IntimacyStopActivityMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session) || session.Activity == null)
            return;

        StopActivity(session, actor);
        RefreshBoth(session);
    }

    private void OnSetPace(EntityUid target, IntimacyPanelComponent comp, IntimacySetPaceMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session)
            || session.Activity is not { } running
            || running.Pace == msg.Pace
            || !_proto.TryIndex(running.Id, out var activity)
            || !activity.Paces.Contains(msg.Pace))
        {
            return;
        }

        var me = EnsureComp<IntimacyParticipantComponent>(actor);
        var now = _timing.CurTime;
        if (now < me.NextProposal)
            return;

        me.NextProposal = now + TimeSpan.FromSeconds(1);

        var faster = msg.Pace > running.Pace;
        running.Pace = msg.Pace;
        running.NextLine = now + TimeSpan.FromSeconds(3);

        Narrate(session, actor, PickLine(new[] { $"intimacy-pace-{Key(msg.Pace)}", faster ? "intimacy-pace-faster" : "intimacy-pace-slower" },
            ("user", Ident(actor)), ("target", Ident(target))));

        RefreshBoth(session);
    }

    private void TickActivity(Session session, RunningActivity running, TimeSpan now)
    {
        if (!_proto.TryIndex(running.Id, out var activity))
        {
            session.Activity = null;
            return;
        }

        var lead = running.Lead;
        var partner = session.Other(lead);

        if (activity.BeatSound != null && now >= running.NextBeat)
        {
            var volume = activity.Pick(activity.BeatVolumes, running.Pace, -8f);
            _audio.PlayPvs(activity.BeatSound, partner,
                AudioParams.Default.WithVolume(volume).WithMaxDistance(6f).WithVariation(0.06f));

            var interval = activity.Pick(activity.BeatIntervals, running.Pace, 1f);
            running.NextBeat = now + TimeSpan.FromSeconds(interval * _random.NextFloat(0.9f, 1.1f));
        }

        if (now < running.NextLine)
            return;

        var lineInterval = activity.Pick(activity.LineIntervals, running.Pace, 8f);
        running.NextLine = now + TimeSpan.FromSeconds(lineInterval * _random.NextFloat(0.85f, 1.2f));

        var id = Key(activity.ID);
        var keys = new List<string>(4);
        var speaker = lead;
        var other = partner;

        var roll = _random.NextFloat();
        if (roll < 0.25f && StanceKey(lead) is { } stance && HasLines($"intimacy-activity-{id}-{stance}"))
        {
            keys.Add($"intimacy-activity-{id}-{stance}");
        }
        else if (roll < 0.5f && HasLines($"intimacy-activity-{id}-partner"))
        {
            keys.Add($"intimacy-activity-{id}-partner");
            speaker = partner;
            other = lead;
        }

        keys.Add($"intimacy-activity-{id}-{Key(running.Pace)}");
        keys.Add($"intimacy-activity-{id}");

        Narrate(session, speaker, PickLine(keys, ("user", Ident(speaker)), ("target", Ident(other))));

        if (activity.LineSound != null && _random.Prob(activity.LineSoundChance))
            _audio.PlayPvs(activity.LineSound, partner, ActionSoundParams);

        var chance = activity.Pick(activity.ReactionChances, running.Pace, 0.4f);
        var heat = 0.3f + 0.15f * (int) running.Pace;

        if (_random.Prob(chance))
        {
            React(session, partner, lead, PickFeeling(partner, null, IntimacyFirmness.Firm, activity.Feeling), heat,
                null, _random.Prob(0.3f));
        }

        if (_random.Prob(chance * (activity.Mutual ? 1f : 0.55f)))
        {
            React(session, lead, partner, PickFeeling(lead, null, IntimacyFirmness.Firm, activity.Feeling), heat,
                null, _random.Prob(0.2f));
        }
    }
}
