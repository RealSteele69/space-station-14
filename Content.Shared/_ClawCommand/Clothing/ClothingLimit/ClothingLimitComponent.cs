// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Clothing.ClothingLimit;

/// <summary>
/// Claw Command - limits how many items of a group can be worn at once, for clothing that fits several slots but
/// should only be worn in one of them (harnesses).
/// </summary>
[RegisterComponent]
public sealed partial class ClothingLimitComponent : Component
{
    /// <summary>
    /// Groups this clothing belongs to.
    /// </summary>
    [DataField(required: true)]
    public HashSet<string> LimitGroups = new();

    /// <summary>
    /// How many items of a shared group may be worn at once.
    /// </summary>
    [DataField(required: true)]
    public int MaxCount = 1;

    /// <summary>
    /// Also count items that are only carried in an inventory slot they don't normally go in (e.g. a pocket).
    /// </summary>
    [DataField]
    public bool CheckNonEquipped;
}
