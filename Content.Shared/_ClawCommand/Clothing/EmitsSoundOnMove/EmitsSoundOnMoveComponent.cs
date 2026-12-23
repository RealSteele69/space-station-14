// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Map;

namespace Content.Shared._ClawCommand.Clothing.EmitsSoundOnMove;

/// <summary>
/// Claw Command - clothing that makes a sound as its wearer moves (bells, jingles), separate from footsteps.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class EmitsSoundOnMoveComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public SoundSpecifier SoundCollection = default!;

    [DataField, AutoNetworkedField]
    public bool RequiresGravity = true;

    [ViewVariables]
    public EntityCoordinates LastPosition = EntityCoordinates.Invalid;

    /// <summary>
    /// Distance moved since the last sound.
    /// </summary>
    [ViewVariables]
    public float SoundDistance;

    /// <summary>
    /// False while carried in a pocket.
    /// </summary>
    [ViewVariables]
    public bool IsSlotValid = true;
}
