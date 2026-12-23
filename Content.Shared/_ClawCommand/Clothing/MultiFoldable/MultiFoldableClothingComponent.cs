// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Clothing.MultiFoldable;

/// <summary>
/// Claw Command - clothing with one or more ways to wear it differently ("Roll Sleeves", "Remove Top"), each a verb
/// that switches the worn sprite to states with that prefix (e.g. rolled-equipped-INNERCLOTHING). One at a time.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(MultiFoldableClothingSystem))]
public sealed partial class MultiFoldableClothingComponent : Component
{
    /// <summary>
    /// Prefix of the fold currently applied, null when worn normally.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string? ActivatedPrefix;

    [DataField(required: true)]
    public List<FoldableClothingType> Types = new();
}

[DataDefinition, Serializable, NetSerializable]
public sealed partial class FoldableClothingType
{
    /// <summary>
    /// Equipped-state prefix while this fold is applied.
    /// </summary>
    [DataField(required: true)]
    public string Prefix = string.Empty;

    /// <summary>
    /// Verb text.
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public int Priority;

    /// <summary>
    /// This fold can't be applied while this other one is.
    /// </summary>
    [DataField]
    public string? BlacklistedPrefix;

    [DataField]
    public LocId? BlacklistPopup;
}
