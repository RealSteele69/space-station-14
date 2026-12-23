// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Text;
using Content.Shared.Inventory;
using Content.Shared.Whitelist;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Clothing.SlotBlocker;

/// <summary>
/// Claw Command - clothing that can block, or be blocked by, clothing in other slots.
/// Underwear uses it: it can't be put on or taken off while a jumpsuit or suit is worn over it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SlotBlockerComponent : Component
{
    /// <summary>
    /// Slots this clothing blocks while worn.
    /// </summary>
    [DataField, AutoNetworkedField, AlwaysPushInheritance]
    public BlockerDefinition Blocks = new();

    /// <summary>
    /// Slots whose clothing blocks this one.
    /// </summary>
    [DataField, AutoNetworkedField, AlwaysPushInheritance]
    public BlockerDefinition BlockedBy = new();

    /// <summary>
    /// If true, nothing worn blocks this clothing.
    /// </summary>
    [DataField]
    public bool IgnoreOtherBlockers;
}

/// <remarks>
/// A class on purpose: a struct with field initialisers can come out of deserialisation all zeroes,
/// which would quietly turn every blocker off.
/// </remarks>
[DataDefinition, Serializable, NetSerializable]
public sealed partial class BlockerDefinition
{
    /// <summary>
    /// Slots that block this clothing, or get blocked by it.
    /// </summary>
    [DataField]
    public SlotFlags Slots = SlotFlags.NONE;

    [DataField]
    public EntityWhitelist? Whitelist;

    /// <summary>
    /// Clothing matching this never blocks (e.g. a jumpsuit tagged as bottomless doesn't cover underwear).
    /// </summary>
    [DataField]
    public EntityWhitelist? Blacklist;

    [DataField]
    public bool PreventsEquip = true;

    [DataField]
    public bool PreventsUnequip = true;

    /// <summary>
    /// The blocker only works while it is worn in one of these slots. Pockets never block.
    /// </summary>
    [DataField]
    public SlotFlags EnableInSlots = SlotFlags.WITHOUT_POCKET;

    public string SlotsToString()
    {
        var sb = new StringBuilder();
        foreach (var slot in Enum.GetValues<SlotFlags>())
        {
            if (slot == SlotFlags.NONE
                || !Slots.HasFlag(slot)
                || !Loc.TryGetString("slot-name-" + Enum.GetName(slot), out var locName))
            {
                continue;
            }

            if (sb.Length > 0)
                sb.Append(", ");

            sb.Append(locName);
        }

        return sb.ToString();
    }
}
