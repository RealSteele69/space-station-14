// SPDX-License-Identifier: AGPL-3.0-or-later
// Ship deeds. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using Robust.Shared.GameStates;

using Robust.Shared.ViewVariables;
namespace Content.Shared._ClawCommand.Shipyard.Components;

/// <summary>
/// Proof of owning a ship. Sits on the owner's ID card and on the ship's grid itself. One ship per ID.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ShuttleDeedComponent : Component
{
    public const int MaxNameLength = 30;
    public const int MaxSuffixLength = 3 + 1 + 4; // 3 digits, dash, up to 4 letters

    [DataField, AutoNetworkedField]
    public NetEntity? ShuttleUid;

    [DataField, AutoNetworkedField]
    public string? ShuttleName = "Unknown";

    [DataField("shuttleSuffix"), AutoNetworkedField]
    public string? ShuttleNameSuffix;

    [DataField, AutoNetworkedField]
    public string? ShuttleOwner = "Unknown";

    /// <summary>
    /// The player who owns the ship: their saved ships go to their storage.
    /// Not a data field: map saves never carry ownership (and the serializer has no Guid support).
    /// </summary>
    [AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public Guid? OwnerUserId;

    /// <summary>
    /// The owner's character slot, for paying them.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public int OwnerSlot = -1;

    /// <summary>
    /// Ships that were free (voucher) or loaded from a save sell for nothing.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public bool PurchasedWithVoucher;

    /// <summary>
    /// What was paid for the ship. A sale never pays out more than this times the sell rate, so cargo
    /// stashed aboard can't be laundered into personal money by selling the ship.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public int PurchasePrice;

    /// <summary>
    /// What the ship's bolted-down structure was worth when it was bought. A sale pays less if the ship has lost
    /// part of it (wrecked, stripped); adding things never pays more.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public int PurchaseHullValue;

    /// <summary>
    /// The shipyard model the ship was bought as (a vessel prototype id), <see cref="CustomBuildVessel"/> for a
    /// registered player-built ship, null for ships from before models were recorded.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public string? VesselId;

    /// <summary>
    /// <see cref="VesselId"/> of a ship that was registered, not bought.
    /// </summary>
    public const string CustomBuildVessel = "custom";
}
