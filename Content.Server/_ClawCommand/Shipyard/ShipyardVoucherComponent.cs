// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Shipyard;
using Content.Shared.Access;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// A card that buys a ship for free at one kind of shipyard console. Ships bought with it sell for nothing.
/// </summary>
[RegisterComponent]
public sealed partial class ShipyardVoucherComponent : Component
{
    /// <summary>
    /// Ships still redeemable. Lowered on purchase.
    /// </summary>
    [DataField]
    public uint RedemptionsLeft = 1;

    /// <summary>
    /// Destroy the card once it is used up.
    /// </summary>
    [DataField]
    public bool DestroyOnEmpty;

    /// <summary>
    /// Access the voucher counts as having when picking which vessels it can buy.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> Access = new();

    [DataField]
    public List<ProtoId<AccessGroupPrototype>> AccessGroups = new();

    /// <summary>
    /// The kind of console that takes this voucher.
    /// </summary>
    [DataField(required: true)]
    public ShipyardConsoleUiKey ConsoleType;
}
