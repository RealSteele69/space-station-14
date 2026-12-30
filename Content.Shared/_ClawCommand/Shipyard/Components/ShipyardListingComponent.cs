// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Shipyard.Components;

/// <summary>
/// Adds specific vessels to a shipyard console's catalogue, on top of its group.
/// </summary>
[RegisterComponent]
public sealed partial class ShipyardListingComponent : Component
{
    [DataField]
    public List<ProtoId<VesselPrototype>> Shuttles = new();
}
