// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     Present while an entity has been grown or shrunk by growth/shrinking serum or a size ray.
///     A real size change: characters count as that much taller and wider (weight, mass and hitbox follow, see
///     BodyWeightSystem), and other mobs get their collision circle and mass scaled the same way.
///     The multiplier stacks on top of the entity's own scale (a character's chosen height and
///     width), and is removed again once it returns to normal size.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SizeManipulationSystem))]
public sealed partial class SizeManipulatedComponent : Component
{
    /// <summary>
    ///     Current size relative to normal. 1 is normal size.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Multiplier = 1f;

    /// <summary>
    ///     Smallest size it may be resized to, as a scale of normal size (not of its own build). Can only narrow the hard limit
    ///     (<see cref="SizeManipulationSystem.AbsoluteMinMultiplier"/>, 0.5 of normal size), never widen it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MinMultiplier = SizeManipulationSystem.DefaultMinMultiplier;

    /// <summary>
    ///     Largest size it may be resized to, as a scale of normal size (not of its own build). Can only narrow the hard limit
    ///     (<see cref="SizeManipulationSystem.AbsoluteMaxMultiplier"/>, 1.5 of normal size), never widen it.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float MaxMultiplier = SizeManipulationSystem.DefaultMaxMultiplier;

    /// <summary>
    ///     Sprite scale the entity had before it was resized. Only used for entities without a
    ///     humanoid profile; humanoids always use their profile's height and width instead, so
    ///     re-applying a profile can't lose or double the size change.
    /// </summary>
    [DataField, AutoNetworkedField]
    public Vector2 BaseScale = Vector2.One;

    /// <summary>
    ///     Collision radius and density before resizing (mobs without a humanoid profile only), restored on reset.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float BaseRadius;

    [DataField, AutoNetworkedField]
    public float BaseDensity;

    [DataField, AutoNetworkedField]
    public bool PhysicsCaptured;
}
