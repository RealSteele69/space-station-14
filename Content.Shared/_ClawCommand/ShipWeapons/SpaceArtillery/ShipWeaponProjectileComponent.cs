// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.ShipWeapons.SpaceArtillery;

/// <summary>
/// A shell fired by a ship gun. It passes through its own ship, can be stopped by ship shields, and is
/// raycast ahead every tick so it can't fly through a hull at high speed.
/// </summary>
[RegisterComponent]
public sealed partial class ShipWeaponProjectileComponent : Component
{
    /// <summary>
    /// When the look-ahead raycast finds a hit, slow the shell down as it is snapped to the impact point,
    /// so the normal collision catches it instead of it skipping straight through.
    /// </summary>
    [DataField]
    public bool ResetVelocityOnRaycastHit = true;
}
