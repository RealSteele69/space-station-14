using Content.Shared.Medical.SuitSensors;
using Content.Shared.Station.Components;

namespace Content.Shared._ClawCommand.Medical;

/// <summary>
/// Decides whether two wireless devices talk over the long-range crew sensor link, and which station each
/// of them belongs to while away from the station. See <see cref="LongRangeSensorLinkComponent"/>.
/// </summary>
public sealed partial class LongRangeSensorLinkSystem : EntitySystem
{
    [Dependency] private EntityQuery<LongRangeSensorLinkComponent> _linkQuery = default!;
    [Dependency] private EntityQuery<StationTrackerComponent> _trackerQuery = default!;
    [Dependency] private EntityQuery<SuitSensorComponent> _sensorQuery = default!;

    /// <summary>
    /// True when both devices are on the long-range link, so the wireless map and range limits don't apply.
    /// </summary>
    public bool IsLinked(EntityUid receiver, EntityUid sender)
    {
        return _linkQuery.HasComp(receiver) && _linkQuery.HasComp(sender);
    }

    /// <summary>
    /// For two linked devices, gives the station each one belongs to: the station it is on, or else the
    /// last station it was on. A suit sensor or tracking implant falls back to the station it was assigned.
    /// Returns false when either device is not on the link.
    /// </summary>
    public bool TryGetLinkedStations(EntityUid receiver, EntityUid sender, out EntityUid? receiverStation, out EntityUid? senderStation)
    {
        receiverStation = null;
        senderStation = null;

        if (!_linkQuery.TryComp(receiver, out var receiverLink) || !_linkQuery.TryComp(sender, out var senderLink))
            return false;

        receiverStation = GetStation((receiver, receiverLink));
        senderStation = GetStation((sender, senderLink));
        return true;
    }

    private EntityUid? GetStation(Entity<LongRangeSensorLinkComponent> ent)
    {
        if (_trackerQuery.TryComp(ent, out var tracker) && tracker.Station != null)
        {
            ent.Comp.HomeStation = tracker.Station;
            return tracker.Station;
        }

        if (ent.Comp.HomeStation != null && !TerminatingOrDeleted(ent.Comp.HomeStation.Value))
            return ent.Comp.HomeStation;

        if (_sensorQuery.TryComp(ent, out var sensor))
            return sensor.StationId;

        return null;
    }
}
