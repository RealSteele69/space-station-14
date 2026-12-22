using Content.Shared.GameTicking;
using Content.Shared.Station.Components;
using Robust.Shared.Map.Components;

namespace Content.Shared._ClawCommand.Mapping;

/// <summary>
/// Claw Command - keeps live-round systems (random events, evac/arrivals docking, FTL, station grid spawns)
/// out of maps that have not been map-initialized while a round is running.
/// </summary>
/// <remarks>
/// Mid-round, the only maps that are still uninitialized are ones an admin is building with the <c>mapping</c>
/// command (or loaded onto with <c>loadgamemap</c>). Anything an event spawns there, or any shuttle that docks or
/// FTLs there, would be saved into the exported map file and could unpause the map.
/// Before the round starts (lobby and round setup) the real station maps are legitimately uninitialized, so the
/// guard is off until the round is running.
/// </remarks>
public sealed partial class MappingMapGuardSystem : EntitySystem
{
    [Dependency] private GameTicker _ticker = default!;

    [Dependency] private EntityQuery<MapComponent> _mapQuery = default!;
    [Dependency] private EntityQuery<MapGridComponent> _gridQuery = default!;
    [Dependency] private EntityQuery<StationDataComponent> _stationQuery = default!;
    [Dependency] private EntityQuery<TransformComponent> _xformQuery = default!;

    /// <summary>
    /// True while the round is running and <paramref name="mapUid"/> is a map that has not been map-initialized.
    /// </summary>
    public bool IsProtectedMap(EntityUid? mapUid)
    {
        if (mapUid == null || _ticker.RunLevel == GameRunLevel.PreRoundLobby)
            return false;

        return _mapQuery.TryComp(mapUid, out var map) && !map.MapInitialized;
    }

    /// <summary>
    /// True while the round is running and <paramref name="uid"/> is on a map that has not been map-initialized.
    /// </summary>
    public bool IsOnProtectedMap(EntityUid uid, TransformComponent? xform = null)
    {
        if (_ticker.RunLevel == GameRunLevel.PreRoundLobby)
            return false;

        if (xform == null && !_xformQuery.TryComp(uid, out xform))
            return false;

        return IsProtectedMap(xform.MapUid);
    }

    /// <summary>
    /// True while the round is running and the station's largest grid (the one events and shuttles target)
    /// is on a map that has not been map-initialized.
    /// </summary>
    public bool IsStationOnProtectedMap(EntityUid station)
    {
        if (_ticker.RunLevel == GameRunLevel.PreRoundLobby)
            return false;

        if (!_stationQuery.TryComp(station, out var data))
            return false;

        EntityUid? largestGrid = null;
        var largestArea = 0f;
        foreach (var gridUid in data.Grids)
        {
            if (!_gridQuery.TryComp(gridUid, out var grid))
                continue;

            var area = Box2.Area(grid.LocalAABB);
            if (area < largestArea)
                continue;

            largestArea = area;
            largestGrid = gridUid;
        }

        return largestGrid != null && IsOnProtectedMap(largestGrid.Value);
    }
}
