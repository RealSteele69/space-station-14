using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.Prototypes;

// ReSharper disable once CheckNamespace
namespace Content.Shared.Singularity.EntitySystems;

/// <summary>
/// Claw Command - lets other systems (diode discs) change the projectile an emitter fires,
/// since <see cref="NetworkPoweredAmmoProviderComponent"/> is access-restricted.
/// </summary>
public abstract partial class SharedEmitterSystem
{
    public void SetBoltPrototype(Entity<NetworkPoweredAmmoProviderComponent> ent, EntProtoId prototype)
    {
        ent.Comp.Prototype = prototype;
        Dirty(ent);
    }
}
