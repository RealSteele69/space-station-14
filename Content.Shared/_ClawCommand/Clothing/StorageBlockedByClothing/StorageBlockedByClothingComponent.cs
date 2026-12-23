// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Inventory;
using Content.Shared.Tag;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Clothing.StorageBlockedByClothing;

/// <summary>
/// Claw Command - a body storage (like a slime person's) that others can't reach while clothing covers it: anything
/// worn in <see cref="Slots"/>, unless it has one of <see cref="AllowedTags"/>, or anything worn over those slots.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StorageBlockedByClothingComponent : Component
{
    /// <summary>
    /// Slots whose clothing covers the storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public SlotFlags Slots = SlotFlags.NONE;

    /// <summary>
    /// The wearer can always reach their own storage.
    /// </summary>
    [DataField, AutoNetworkedField]
    public bool SelfCanAccess = true;

    /// <summary>
    /// Clothing with any of these tags doesn't cover the storage (e.g. shirtless outfits).
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<ProtoId<TagPrototype>> AllowedTags = new();
}
