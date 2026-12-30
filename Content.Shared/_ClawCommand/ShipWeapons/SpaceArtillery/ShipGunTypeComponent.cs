// Disabled duplicate; use Content.Shared._ClawCommand.ShipWeapons.ShipGuns.ShipGunTypeComponent instead.
#if false
namespace Content.Shared._ClawCommand.ShipWeapons.SpaceArtillery;

[RegisterComponent]
public sealed partial class ShipGunTypeComponent : Component
{
    [DataField("shipType")] public ShipWeaponType Type = ShipWeaponType.Ballistic;
}

public enum ShipWeaponType
{
    Ballistic,
    Energy,
    Missile,
}
#endif
