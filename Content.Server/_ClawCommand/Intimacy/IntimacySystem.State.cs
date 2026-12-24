// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.Intimacy;
using Content.Server.Atmos.Components;
using Content.Shared.Body;
using Content.Shared.Buckle.Components;
using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Intimacy;

public sealed partial class IntimacySystem
{
    private static readonly HumanoidVisualLayers[] TailLayers =
    {
        HumanoidVisualLayers.Tail,
        HumanoidVisualLayers.TailBehind,
        HumanoidVisualLayers.TailOversuit,
    };

    private static readonly TimeSpan LayerCacheLifetime = TimeSpan.FromSeconds(5);

    private List<IntimacyZonePrototype>? _zones;
    private List<IntimacyActionPrototype>? _actions;
    private List<IntimacyPositionPrototype>? _positions;
    private List<IntimacyVoicePrototype>? _voices;
    private HashSet<HumanoidVisualLayers>? _layersOfInterest;

    /// <summary>
    ///     Which marking layers each character has, cached briefly: gathering markings isn't cheap and panels
    ///     refresh several times a second.
    /// </summary>
    private readonly Dictionary<EntityUid, (TimeSpan Expires, HashSet<HumanoidVisualLayers> Layers)> _layerCache = new();

    private void ClearCaches()
    {
        _zones = null;
        _actions = null;
        _positions = null;
        _voices = null;
        _layersOfInterest = null;
        _moods = null;
        _anatomies = null;
        _layerCache.Clear();
        _variantCounts.Clear();
    }

    private List<IntimacyZonePrototype> Zones =>
        _zones ??= _proto.EnumeratePrototypes<IntimacyZonePrototype>().OrderBy(z => z.Order).ThenBy(z => z.ID).ToList();

    private List<IntimacyActionPrototype> Actions =>
        _actions ??= _proto.EnumeratePrototypes<IntimacyActionPrototype>().OrderBy(a => a.Order).ThenBy(a => a.ID).ToList();

    private List<IntimacyPositionPrototype> Positions =>
        _positions ??= _proto.EnumeratePrototypes<IntimacyPositionPrototype>().OrderBy(p => p.Order).ThenBy(p => p.ID).ToList();

    private List<IntimacyVoicePrototype> Voices =>
        _voices ??= _proto.EnumeratePrototypes<IntimacyVoicePrototype>().OrderBy(v => v.Order).ThenBy(v => v.ID).ToList();

    private ProtoId<IntimacyPositionPrototype> DefaultPosition()
    {
        foreach (var position in Positions)
        {
            if (position.Default)
                return position.ID;
        }

        return Positions[0].ID;
    }

    private HashSet<HumanoidVisualLayers> LayersOfInterest()
    {
        if (_layersOfInterest != null)
            return _layersOfInterest;

        var set = new HashSet<HumanoidVisualLayers>(TailLayers);
        foreach (var zone in Zones)
        {
            set.UnionWith(zone.RequiresAnyLayer);
            foreach (var variant in zone.NameVariants)
                set.Add(variant.Layer);
        }

        return _layersOfInterest = set;
    }

    /// <summary>
    ///     The marking layers (of those any zone cares about) this character has something on.
    /// </summary>
    private HashSet<HumanoidVisualLayers> MarkedLayers(EntityUid uid)
    {
        var now = _timing.CurTime;
        if (_layerCache.TryGetValue(uid, out var cached) && cached.Expires > now)
            return cached.Layers;

        var layers = new HashSet<HumanoidVisualLayers>();
        if (_visualBody.TryGatherMarkingsData(uid, LayersOfInterest(), out _, out _, out var applied))
        {
            foreach (var perOrgan in applied.Values)
            {
                foreach (var (layer, markings) in perOrgan)
                {
                    if (markings.Count > 0)
                        layers.Add(layer);
                }
            }
        }

        _layerCache[uid] = (now + LayerCacheLifetime, layers);

        // Keep the cache from growing with characters long gone.
        if (_layerCache.Count > 256)
        {
            foreach (var (key, value) in _layerCache.ToArray())
            {
                if (value.Expires <= now)
                    _layerCache.Remove(key);
            }
        }

        return layers;
    }

    private bool HasTail(EntityUid uid)
    {
        var layers = MarkedLayers(uid);
        return TailLayers.Any(layers.Contains);
    }

    private bool ZonePresent(IntimacyZonePrototype zone, EntityUid uid)
    {
        if (zone.RequiresAnyLayer.Count == 0)
            return true;

        var layers = MarkedLayers(uid);
        return zone.RequiresAnyLayer.Any(layers.Contains);
    }

    /// <summary>
    ///     The clothing covering a zone on <paramref name="uid"/>, if any.
    /// </summary>
    private string? CoveredBy(IntimacyZonePrototype zone, EntityUid uid)
    {
        if (zone.Mouth && !_ingestion.HasMouthAvailable(uid))
        {
            foreach (var slot in new[] { "mask", "head" })
            {
                if (_inventory.TryGetSlotEntity(uid, slot, out var item))
                    return Name(item.Value);
            }

            return Loc.GetString("intimacy-covering-generic");
        }

        foreach (var slot in zone.CoveredBy)
        {
            if (_inventory.TryGetSlotEntity(uid, slot, out var item))
                return Name(item.Value);
        }

        return null;
    }

    /// <summary>
    ///     What stops <paramref name="actor"/> from using their hands, mouth, tail or feet at all, worked out once
    ///     per state.
    /// </summary>
    private readonly record struct Abilities(string? Hands, string? Mouth, string? Tail, string? Feet);

    private Abilities GetAbilities(EntityUid actor)
    {
        string? hands = null;
        if (!_actionBlocker.CanInteract(actor, null))
            hands = Loc.GetString("intimacy-blocked-hands-bound");
        else if (_hands.CountFreeHands(actor) <= 0)
            hands = Loc.GetString("intimacy-blocked-hands-full");

        var mouth = _ingestion.HasMouthAvailable(actor) ? null : Loc.GetString("intimacy-blocked-own-mouth");
        var tail = HasTail(actor) ? null : Loc.GetString("intimacy-blocked-no-tail");

        // Feet need to be bare for footplay; socks and stockings are part of the fun.
        var feet = _inventory.TryGetSlotEntity(actor, "shoes", out var shoes)
            ? Loc.GetString("intimacy-blocked-own-shoes", ("shoes", Name(shoes.Value)))
            : null;

        return new Abilities(hands, mouth, tail, feet);
    }

    private IntimacyRole GetRole(Session session, EntityUid uid)
    {
        return _proto.Index(session.Position).GetRole(session.RoleOf(uid));
    }

    /// <summary>
    ///     How <paramref name="viewer"/> sees their partner: fixed by the position, or going by where they actually
    ///     stand and face.
    /// </summary>
    private IntimacyView GetView(EntityUid viewer, EntityUid partner, Session? session)
    {
        if (session != null && GetRole(session, viewer).View is { } fixedView)
            return fixedView;

        return GetLiveView(viewer, partner);
    }

    private static IntimacyReach? GetReach(IntimacyRole role, IntimacyView view)
    {
        if (role.Reach.TryGetValue(GetAngle(view), out var reach))
            return reach;

        // Fixed views only define their own angle.
        return role.View != null ? role.Reach.Values.FirstOrDefault() : null;
    }

    /// <summary>
    ///     Why <paramref name="actor"/> can't do <paramref name="action"/> to <paramref name="zone"/> right now, or
    ///     null if they can.
    /// </summary>
    private string? ActionBlocked(
        EntityUid actor,
        IntimacyActionPrototype action,
        IntimacyZonePrototype zone,
        IntimacyReach? reach,
        string? covered,
        Abilities abilities,
        EntityUid partner,
        int standingHeightTier)
    {
        if (reach == null || !Reaches(reach, action.Means, zone, standingHeightTier))
            return Loc.GetString($"intimacy-blocked-reach-{action.Means.ToString().ToLowerInvariant()}");

        switch (action.Means)
        {
            case IntimacyMeans.Hands when abilities.Hands != null:
                return abilities.Hands;
            case IntimacyMeans.Mouth when abilities.Mouth != null && !action.IgnoresMouthCover:
                return abilities.Mouth;
            case IntimacyMeans.Tail when abilities.Tail != null:
                return abilities.Tail;
            case IntimacyMeans.Feet when abilities.Feet != null:
                return abilities.Feet;
        }

        if (covered == null)
            return null;

        if (zone.Mouth && action.Means == IntimacyMeans.Mouth && !action.IgnoresMouthCover)
        {
            return Loc.GetString("intimacy-blocked-partner-mouth",
                ("target", Identity.Entity(partner, EntityManager)), ("clothing", covered));
        }

        if (action.RequiresBare)
            return Loc.GetString("intimacy-blocked-covered", ("clothing", covered));

        return null;
    }

    /// <summary>
    ///     Whether <paramref name="means"/> reaches <paramref name="zone"/> in a position. Standing face to face,
    ///     height changes what a mouth gets to: someone much shorter is right at the partner's chest and shoulders,
    ///     someone much taller can kiss the top of their head. Only zones their hands already reach.
    /// </summary>
    private static bool Reaches(IntimacyReach reach, IntimacyMeans means, IntimacyZonePrototype zone, int standingHeightTier)
    {
        if (reach.Get(means).Contains(zone.ID))
            return true;

        if (means != IntimacyMeans.Mouth || !reach.Hands.Contains(zone.ID))
            return false;

        return standingHeightTier <= -2 && zone.Level == IntimacyZoneLevel.Upper
               || standingHeightTier >= 2 && zone.Level == IntimacyZoneLevel.High;
    }

    /// <summary>
    ///     The actor's height tier against the partner while both stand (see <see cref="Reaches"/>), else 0.
    /// </summary>
    private int StandingHeightTier(Session session, EntityUid actor, EntityUid partner)
    {
        return BothStanding(session) ? IntimacySize.Tier(CompareSize(actor, partner), IntimacySizeAxis.Height) : 0;
    }

    /// <summary>
    ///     Lets other systems block an action (<see cref="IntimacyActionAttemptEvent"/>), after the built-in checks.
    /// </summary>
    private string? ActionDenied(EntityUid actor, EntityUid partner, IntimacyActionPrototype action, IntimacyZonePrototype zone)
    {
        var attempt = new IntimacyActionAttemptEvent(actor, partner, action.ID, zone.ID);
        RaiseLocalEvent(actor, ref attempt);
        if (attempt.DenyReason == null)
            RaiseLocalEvent(partner, ref attempt);

        return attempt.DenyReason;
    }

    private IntimacyUiState BuildState(EntityUid actor, EntityUid partner)
    {
        var state = new IntimacyUiState
        {
            PartnerName = Identity.Name(partner, EntityManager, actor),
            PartnerSize = DescribeSize(actor, partner),
        };

        if (TryComp<IntimacyParticipantComponent>(actor, out var mine))
        {
            state.MyStance = mine.Stance;
            state.MyMood = MoodOf(actor).ID;
        }

        if (TryComp<IntimacyParticipantComponent>(partner, out var theirs))
        {
            state.PartnerStance = theirs.Stance;
            state.PartnerMood = MoodOf(partner).ID;
        }

        TryGetSession(actor, partner, out var session);
        state.Connected = session != null;
        state.View = GetView(actor, partner, session);

        if (session == null)
        {
            state.Waiting = WaitingReason(actor, partner);
            foreach (var zone in Zones)
            {
                if (!ZonePresent(zone, partner))
                    continue;

                state.Zones.Add(new IntimacyZoneState
                {
                    Zone = zone.ID,
                    Name = ZoneName(zone, partner),
                    Visible = zone.Shapes.ContainsKey(GetAngle(state.View)),
                });
            }

            foreach (var voice in AvailableVoices(actor))
                state.Voices.Add(new IntimacyVoiceOption { Voice = voice.ID });

            return state;
        }

        var position = _proto.Index(session.Position);
        var role = position.GetRole(session.RoleOf(actor));
        state.Position = position.ID;
        state.MyRole = session.RoleOf(actor);
        state.CanTurnPartner = position.CanTurnPartner;

        var reach = GetReach(role, state.View);
        var abilities = GetAbilities(actor);
        var heightTier = StandingHeightTier(session, actor, partner);

        foreach (var zone in Zones)
        {
            if (!ZonePresent(zone, partner))
                continue;

            var covered = CoveredBy(zone, partner);
            var entry = new IntimacyZoneState
            {
                Zone = zone.ID,
                Name = ZoneName(zone, partner),
                Visible = zone.Shapes.ContainsKey(GetAngle(state.View)),
                Covered = covered,
            };

            foreach (var action in Actions)
            {
                if (!action.Zones.Contains(zone.ID))
                    continue;

                var blocked = ActionBlocked(actor, action, zone, reach, covered, abilities, partner, heightTier)
                              ?? ActionDenied(actor, partner, action, zone);
                entry.Actions.Add(new IntimacyActionOption { Action = action.ID, Blocked = blocked });
                entry.Reachable |= blocked == null;
            }

            state.Zones.Add(entry);
        }

        foreach (var option in Positions)
        {
            if (option.ID == position.ID && option.Symmetric)
                continue;

            state.Positions.Add(new IntimacyPositionOption
            {
                Position = option.ID,
                BlockedA = PositionBlocked(option, IntimacyRoleSlot.A, actor, partner),
                BlockedB = option.Symmetric ? null : PositionBlocked(option, IntimacyRoleSlot.B, actor, partner),
                SizePlay = option.DependsOnSize,
            });
        }

        foreach (var link in position.Activities)
        {
            state.Activities.Add(new IntimacyActivityOption
            {
                Activity = link.Activity,
                Blocked = ActivityBlocked(session, link, actor, state.View),
            });
        }

        if (session.Activity is { } running && _proto.TryIndex(running.Id, out var runningProto))
        {
            state.Running = new IntimacyRunningActivity
            {
                Activity = running.Id,
                Pace = running.Pace,
                Paces = runningProto.Paces,
                ILead = running.Lead == actor,
            };
        }

        if (session.Pending is { } pending)
            state.Proposal = DescribeProposal(session, pending, actor);

        foreach (var voice in AvailableVoices(actor))
            state.Voices.Add(new IntimacyVoiceOption { Voice = voice.ID });

        state.ClimaxBlocked = ClimaxBlocked(session, actor);
        state.CanClimax = state.ClimaxBlocked == null;
        return state;
    }

    private string WaitingReason(EntityUid actor, EntityUid partner)
    {
        var who = Identity.Entity(partner, EntityManager);

        if (_openOn.TryGetValue(partner, out var theirs) && theirs != actor)
            return Loc.GetString("intimacy-waiting-elsewhere", ("target", who));

        if (!InvitesEnabled(partner))
            return Loc.GetString("intimacy-waiting-no-invites", ("target", who));

        return Loc.GetString("intimacy-waiting", ("target", who));
    }

    /// <summary>
    ///     Why the viewer can't propose taking side <paramref name="slot"/> of <paramref name="position"/>.
    /// </summary>
    private string? PositionBlocked(IntimacyPositionPrototype position, IntimacyRoleSlot slot, EntityUid viewer, EntityUid partner)
    {
        var mine = position.GetRole(slot);
        var theirs = position.GetRole(slot == IntimacyRoleSlot.A ? IntimacyRoleSlot.B : IntimacyRoleSlot.A);
        var who = Identity.Entity(partner, EntityManager);

        // Size first: no chair or wall fixes that. Whether the viewer's side suits them next to the partner, and the
        // partner's side suits the partner.
        if ((SizeBlocked(mine, viewer, partner, viewerHolds: true, viewerPartner: partner)
             ?? SizeBlocked(theirs, partner, viewer, viewerHolds: false, viewerPartner: partner)) is { } size)
        {
            return size;
        }

        if (mine.RequiresSeat && !IsSeated(viewer))
            return Loc.GetString("intimacy-blocked-seat-self");

        if (theirs.RequiresSeat && !IsSeated(partner))
            return Loc.GetString("intimacy-blocked-seat-partner", ("target", who));

        if (mine.RequiresWall && !NextToWall(viewer))
            return Loc.GetString("intimacy-blocked-wall-self");

        if (theirs.RequiresWall && !NextToWall(partner))
            return Loc.GetString("intimacy-blocked-wall-partner", ("target", who));

        return null;
    }

    private bool IsSeated(EntityUid uid)
    {
        return TryComp<BuckleComponent>(uid, out var buckle) && buckle.Buckled;
    }

    /// <summary>
    ///     Something solid to be pressed against right next to them: a wall, window or closed door.
    /// </summary>
    private bool NextToWall(EntityUid uid)
    {
        var coords = Transform(uid).Coordinates;
        foreach (var ent in _lookup.GetEntitiesInRange<AirtightComponent>(coords, 1.1f, LookupFlags.Static))
        {
            if (ent.Comp.AirBlocked)
                return true;
        }

        return false;
    }

    private string? ActivityBlocked(Session session, IntimacyPositionActivity link, EntityUid viewer, IntimacyView view)
    {
        if (!link.Leads.Contains(session.RoleOf(viewer)))
        {
            var position = _proto.Index(session.Position);
            var leader = position.GetRole(link.Leads.FirstOrDefault());
            return Loc.GetString("intimacy-blocked-activity-lead", ("role", Loc.GetString(leader.Name)));
        }

        if (link.RequiresAngle is { } angle && GetAngle(view) != angle)
            return Loc.GetString($"intimacy-blocked-activity-angle-{angle.ToString().ToLowerInvariant()}");

        if (session.Activity?.Id == link.Activity)
            return Loc.GetString("intimacy-blocked-activity-running");

        return null;
    }

    private IntimacyProposalState DescribeProposal(Session session, Proposal pending, EntityUid viewer)
    {
        var fromMe = pending.From == viewer;
        var proposer = Identity.Entity(pending.From, EntityManager);
        var state = new IntimacyProposalState
        {
            Kind = pending.Kind,
            Id = pending.Id,
            FromMe = fromMe,
        };

        if (pending.Kind == IntimacyProposalKind.Position && _proto.TryIndex<IntimacyPositionPrototype>(pending.Id, out var position))
        {
            var myRole = fromMe ? pending.FromRole : Opposite(pending.FromRole);
            state.MyRole = myRole;
            var name = Loc.GetString(position.Name);
            var roleName = Loc.GetString(position.GetRole(myRole).Name);
            state.Text = position.Symmetric
                ? Loc.GetString(fromMe ? "intimacy-proposal-position-mine-symmetric" : "intimacy-proposal-position-theirs-symmetric",
                    ("user", proposer), ("position", name))
                : Loc.GetString(fromMe ? "intimacy-proposal-position-mine" : "intimacy-proposal-position-theirs",
                    ("user", proposer), ("position", name), ("role", roleName));
        }
        else if (_proto.TryIndex<IntimacyActivityPrototype>(pending.Id, out var activity))
        {
            state.Text = Loc.GetString(fromMe ? "intimacy-proposal-activity-mine" : "intimacy-proposal-activity-theirs",
                ("user", proposer), ("activity", Loc.GetString(activity.Name)));
        }

        return state;
    }

    private static IntimacyRoleSlot Opposite(IntimacyRoleSlot slot)
    {
        return slot == IntimacyRoleSlot.A ? IntimacyRoleSlot.B : IntimacyRoleSlot.A;
    }

    /// <summary>
    ///     The voices <paramref name="uid"/> can use: their own emote sounds, plus the sets every character has.
    /// </summary>
    private IEnumerable<IntimacyVoicePrototype> AvailableVoices(EntityUid uid)
    {
        EmoteSoundsPrototype? sounds = null;
        if (TryComp<VocalComponent>(uid, out var vocal) && vocal.EmoteSounds is { } soundsId)
            _proto.TryIndex(soundsId, out sounds);

        foreach (var voice in Voices)
        {
            if (voice.Emote is { } emote)
            {
                if (sounds != null && sounds.Sounds.ContainsKey(emote))
                    yield return voice;

                continue;
            }

            if (voice.Feminine != null || voice.Masculine != null)
                yield return voice;
        }
    }

    private string? ClimaxBlocked(Session session, EntityUid uid)
    {
        if (session.Activity is not { } running
            || !_proto.TryIndex(running.Id, out var activity)
            || !activity.Climax)
        {
            return Loc.GetString("intimacy-blocked-climax-activity");
        }

        if (TryComp<IntimacyParticipantComponent>(uid, out var participant) && participant.NextClimax > _timing.CurTime)
            return Loc.GetString("intimacy-blocked-climax-recovering");

        return null;
    }
}
