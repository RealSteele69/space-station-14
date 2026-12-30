// SPDX-License-Identifier: AGPL-3.0-or-later
// Temporary space grids. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using System.Linq;
using System.Numerics;
using Content.Server._ClawCommand.StationEvents.Components;
using Content.Server.Shuttles.Systems;
using Content.Server.StationEvents.Components;
using Content.Server.StationEvents.Events;
using Content.Shared.GameTicking.Components;
using Content.Shared.Mind.Components;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Random;

namespace Content.Server._ClawCommand.StationEvents.Events;

/// <summary>
/// Drops temporary grids near the station for salvagers and ship crews to strip before they destabilise.
/// </summary>
public sealed partial class DriftingGridRule : StationEventSystem<DriftingGridRuleComponent>
{
    [Dependency] private MapLoaderSystem _loader = default!;
    [Dependency] private SharedMapSystem _maps = default!;
    [Dependency] private MetaDataSystem _metadata = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;

    protected override void Started(EntityUid uid, DriftingGridRuleComponent component, GameRuleComponent gameRule, GameRuleStartedEvent args)
    {
        base.Started(uid, component, gameRule, args);

        if (!Station.TryGetRandomStation(out var station) || Station.GetLargestGrid(station.Value.Owner) is not { } stationGrid)
            return;

        if (component.Paths.Count == 0)
            return;

        var staging = _maps.CreateMap(out var stagingId);
        var pool = new List<Robust.Shared.Utility.ResPath>(component.Paths);
        var count = RobustRandom.Next(component.MinCount, component.MaxCount + 1);
        var center = _transform.GetWorldPosition(stationGrid);
        var mapUid = Transform(stationGrid).MapUid;

        for (var i = 0; i < count && mapUid != null; i++)
        {
            if (pool.Count == 0)
                pool.AddRange(component.Paths);

            var path = RobustRandom.PickAndTake(pool);
            if (!_loader.TryLoadGrid(stagingId, path, out var grid))
            {
                Log.Error($"Drifting grid {path} failed to load.");
                continue;
            }

            var distance = RobustRandom.NextFloat(component.MinDistance, component.MaxDistance);
            var target = center + RobustRandom.NextAngle().ToVec() * distance;
            if (!_shuttle.TryFTLProximity((grid.Value.Owner, null), new EntityCoordinates(mapUid.Value, target)))
            {
                Del(grid.Value);
                continue;
            }

            if (component.Names.Count > 0)
                _metadata.SetEntityName(grid.Value, Loc.GetString(RobustRandom.Pick(component.Names)));

            EntityManager.AddComponents(grid.Value, component.AddComponents);
            component.Grids.Add(grid.Value);
        }

        Del(staging);
    }

    protected override void ActiveTick(EntityUid uid, DriftingGridRuleComponent component, GameRuleComponent gameRule, float frameTime)
    {
        base.ActiveTick(uid, component, gameRule, frameTime);

        if (component.Warned
            || component.WarningAnnouncement is not { } warning
            || !TryComp<StationEventComponent>(uid, out var stationEvent)
            || stationEvent.EndTime is not { } end
            || Timing.CurTime < end - component.WarningBeforeEnd)
        {
            return;
        }

        component.Warned = true;
        if (component.Grids.Any(Exists))
        {
            ChatSystem.DispatchFilteredAnnouncement(Filter.Empty().AddWhere(GameTicker.UserHasJoinedGame),
                Loc.GetString(warning), playSound: true, colorOverride: Color.Gold);
        }
    }

    protected override void Ended(Entity<DriftingGridRuleComponent> rule, ref GameRuleEndedEvent args)
    {
        base.Ended(rule, ref args);

        foreach (var grid in rule.Comp.Grids)
        {
            if (TerminatingOrDeleted(grid))
                continue;

            // People aboard are not deleted with the grid: leave them where they are, in open space.
            var people = new List<EntityUid>();
            var query = EntityQueryEnumerator<MindContainerComponent, TransformComponent>();
            while (query.MoveNext(out var mob, out var mind, out var xform))
            {
                if (mind.HasMind && xform.GridUid == grid)
                    people.Add(mob);
            }

            foreach (var mob in people)
            {
                _transform.AttachToGridOrMap(mob);
                if (Transform(mob).GridUid == grid)
                    _transform.SetParent(mob, Transform(grid).ParentUid);
            }

            Del(grid);
        }

        rule.Comp.Grids.Clear();
    }
}
