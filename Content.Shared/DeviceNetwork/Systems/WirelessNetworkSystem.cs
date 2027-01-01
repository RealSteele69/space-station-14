using Content.Shared.DeviceNetwork.Components;
using Content.Shared.DeviceNetwork.Events;
using Content.Shared._ClawCommand.Medical; // Claw Command

namespace Content.Shared.DeviceNetwork.Systems;

public sealed partial class WirelessNetworkSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transformSystem = default!;
    [Dependency] private LongRangeSensorLinkSystem _longRangeLink = default!; // Claw Command

    [Dependency] private EntityQuery<WirelessNetworkComponent> _wirelessQuery;

    [SubscribeLocalEvent]
    private void OnBeforePacketSent(Entity<WirelessNetworkComponent> ent, ref BeforePacketSentEvent args)
    {
        var ownPosition = args.SenderPosition;
        var xform = Transform(ent);

        // not a wireless to wireless connection, just let it happen
        if (!_wirelessQuery.TryComp(args.Sender, out var sendingComponent))
            return;

        // Claw Command: crew sensors, their server and crew monitors reach across maps and any distance
        if (_longRangeLink.IsLinked(ent, args.Sender))
            return;

        if (xform.MapID != args.SenderTransform.MapID
            || sendingComponent.Range != null
            && (ownPosition - _transformSystem.GetWorldPosition(xform)).Length() > sendingComponent.Range)
        {
            args.Cancelled = true;
        }
    }
}
