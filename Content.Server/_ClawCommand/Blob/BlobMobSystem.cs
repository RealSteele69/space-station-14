using Content.Shared._ClawCommand.Blob;
using Content.Shared._ClawCommand.Blob.Components;
using Content.Shared.Damage.Systems;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Blob;

public sealed partial class BlobMobSystem : SharedBlobMobSystem
{
    [Dependency] private DamageableSystem _damageableSystem = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<BlobMobComponent, BlobMobGetPulseEvent>(OnPulsed);
    }

    private static readonly EntProtoId HealEffect = "EffectHealPlusTripleYellow";

    private void OnPulsed(EntityUid uid, BlobMobComponent component, BlobMobGetPulseEvent args)
    {
        _damageableSystem.TryChangeDamage(uid, component.HealthOfPulse);

        // Claw Command - the heal sparkle is spawned here, once per real pulse. It used to come from a network
        // handler that any client could trigger in a loop to make the server spawn effects without limit.
        SpawnAttachedTo(HealEffect, new EntityCoordinates(uid, System.Numerics.Vector2.Zero));
    }
}
