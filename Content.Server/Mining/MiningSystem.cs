using Content.Shared.Destructible;
using Content.Shared.Mining;
using Content.Shared.Mining.Components;
using Content.Shared.Random;
using Content.Shared.Random.Helpers;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.Mining;

/// <summary>
/// This handles creating ores when the entity is destroyed.
/// </summary>
public sealed partial class MiningSystem : EntitySystem
{
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private Content.Server._ClawCommand.Economy.MaterialProvenanceSystem _clawProvenance = default!; // Claw Command

    /// <inheritdoc/>
    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<OreVeinComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<OreVeinComponent, DestructionEventArgs>(OnDestruction);
    }

    private void OnDestruction(EntityUid uid, OreVeinComponent component, DestructionEventArgs args)
    {
        if (component.CurrentOre == null)
            return;

        var proto = ProtoMan.Index<OrePrototype>(component.CurrentOre);

        if (proto.OreEntity == null)
            return;

        var coords = Transform(uid).Coordinates;
        var toSpawn = _random.Next(proto.MinOreYield, proto.MaxOreYield+1);
        var staffMade = _clawProvenance.IsAdminSpawned(uid); // Claw Command - rock a staff member spawned
        for (var i = 0; i < toSpawn; i++)
        {
            var ore = Spawn(proto.OreEntity, coords.Offset(_random.NextVector2(0.2f)));
            // Claw Command - mined ore is the only earned material, unless the rock itself was spawned by staff
            if (staffMade)
                _clawProvenance.MarkAdminSpawned(ore);
            else
                _clawProvenance.MarkMined(ore);
        }
    }

    private void OnMapInit(EntityUid uid, OreVeinComponent component, MapInitEvent args)
    {
        if (component.CurrentOre != null || component.OreRarityPrototypeId == null || !_random.Prob(component.OreChance))
            return;

        component.CurrentOre = ProtoMan.Index<WeightedRandomOrePrototype>(component.OreRarityPrototypeId).Pick(_random);
    }
}
