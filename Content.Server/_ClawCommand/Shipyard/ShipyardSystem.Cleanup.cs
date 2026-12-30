// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Shipyard.Components;
using Robust.Shared.Map.Components;

namespace Content.Server._ClawCommand.Shipyard;

public sealed partial class ShipyardSystem
{
    private void InitializeCleanup()
    {
        SubscribeLocalEvent<ShuttleDeedComponent, EntityTerminatingEvent>(OnDeedHolderTerminating);
    }

    /// <summary>
    /// When a ship is destroyed, sold or saved, the deeds on ID cards that point at it are void.
    /// </summary>
    private void OnDeedHolderTerminating(Entity<ShuttleDeedComponent> ent, ref EntityTerminatingEvent args)
    {
        if (!HasComp<MapGridComponent>(ent))
            return;

        RemoveDeedsFor(ent.Owner);
    }

    private void RemoveDeedsFor(EntityUid ship)
    {
        var net = GetNetEntity(ship);
        var stale = new List<EntityUid>();
        var query = EntityQueryEnumerator<ShuttleDeedComponent>();
        while (query.MoveNext(out var uid, out var deed))
        {
            if (uid != ship && deed.ShuttleUid == net)
                stale.Add(uid);
        }

        foreach (var uid in stale)
        {
            RemComp<ShuttleDeedComponent>(uid);
        }
    }
}
