namespace Content.Shared._ClawCommand.ShipShields;

[RegisterComponent]
public sealed partial class ShipShieldedComponent : Component
{
    public EntityUid Shield;
    public EntityUid? Source;
}
