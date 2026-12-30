// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Shipyard.Components;

/// <summary>
/// Changes what happens to this entity when its ship is sold.
/// </summary>
[RegisterComponent]
public sealed partial class ShipyardSellConditionComponent : Component
{
    /// <summary>
    /// The item is moved onto the console instead of being sold with the ship.
    /// </summary>
    [DataField]
    public bool PreserveOnSale;

    /// <summary>
    /// The ship can't be sold while this is aboard.
    /// </summary>
    [DataField]
    public bool BlockSale;

    /// <summary>
    /// Why the sale was blocked.
    /// </summary>
    [DataField]
    public LocId? Reason;

    /// <summary>
    /// Consoles that may sell the ship anyway.
    /// </summary>
    [DataField]
    public List<ShipyardConsoleUiKey> AllowedShipyardTypes = new();
}
