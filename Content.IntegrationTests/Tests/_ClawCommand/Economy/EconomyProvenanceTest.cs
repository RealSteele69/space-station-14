#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Economy;
using Content.Server.Lathe;
using Content.Server.Materials;
using Content.Server.Power.Components;
using Content.Server.Stack;
using Content.Shared._ClawCommand.Lavaland.Salvage;
using Content.Shared.Cargo.Prototypes;
using Content.Shared.Research.Prototypes;
using Content.Shared.Stacks;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand.Economy;

/// <summary>
/// Claw Command - only mined material earns money at the pallets, and machines never give out more earned
/// material than they were given: no loop returns more than it costs.
/// </summary>
[TestFixture]
public sealed class EconomyProvenanceTest : GameTest
{
    [Test]
    public void SaturationHalvesEachQuota()
    {
        const double quota = 1000;
        Assert.That(CargoSaleValueSystem.Saturated(0, 0, quota), Is.EqualTo(0));
        // The first quota sells for quota/ln2 * (1 - 1/2), the second for half of that.
        var first = CargoSaleValueSystem.Saturated(0, quota, quota);
        var second = CargoSaleValueSystem.Saturated(quota, quota, quota);
        Assert.That(first, Is.EqualTo(quota / Math.Log(2) * 0.5).Within(1e-6));
        Assert.That(second, Is.EqualTo(first / 2).Within(1e-6));
        // Selling in pieces pays the same as selling at once.
        var pieces = CargoSaleValueSystem.Saturated(0, 300, quota) + CargoSaleValueSystem.Saturated(300, 700, quota);
        Assert.That(pieces, Is.EqualTo(first).Within(1e-6));
        // No quota: no saturation.
        Assert.That(CargoSaleValueSystem.Saturated(5000, 100, 0), Is.EqualTo(100));
    }

    [Test]
    public async Task EarnedMaterialIsConserved()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var provenance = entMan.System<MaterialProvenanceSystem>();
        var sale = entMan.System<CargoSaleValueSystem>();
        var stacks = entMan.System<StackSystem>();
        var storage = entMan.System<MaterialStorageSystem>();
        var lathe = entMan.System<LatheSystem>();

        await server.WaitAssertion(() =>
        {
            // The test grid counts as "away from the station": switch off the found-out-there rule here.
            server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
                .SetCVar(Content.Shared._ClawCommand.CCVar.ClawCCVars.CargoFoundMaterialWindowSeconds, 0f);

            // Split and merge: unearned units leave first, earned ones are never created.
            var mined = entMan.SpawnEntity("SpaceQuartz1", map.GridCoords);
            stacks.SetCount((mined, null), 5);
            provenance.MarkMined(mined);
            var found = entMan.SpawnEntity("SpaceQuartz1", map.GridCoords);
            stacks.SetCount((found, null), 5);

            Assert.That(stacks.TryMergeStacks(found, mined, out var moved), Is.True);
            Assert.That(moved, Is.EqualTo(5));
            Assert.That(provenance.GetEarned(mined), Is.EqualTo(5), "merging unearned ore must not make it earned");

            var junk = stacks.Split((mined, null), 3, map.GridCoords)!.Value;
            Assert.That(provenance.GetEarned(junk), Is.EqualTo(0), "a split takes the unearned units first");
            Assert.That(provenance.GetEarned(mined), Is.EqualTo(5));

            var earned = stacks.Split((mined, null), 6, map.GridCoords)!.Value;
            Assert.That(provenance.GetEarned(earned) + provenance.GetEarned(mined), Is.EqualTo(5), "earned units must be conserved");
            Assert.That(provenance.GetEarned(earned), Is.EqualTo(4));

            // A processor: earned ore in, earned sheets out; other ore in, worthless sheets out.
            var processor = entMan.SpawnEntity("OreProcessor", map.GridCoords);
            entMan.RemoveComponent<ApcPowerReceiverComponent>(processor);
            var user = entMan.SpawnEntity(null, map.GridCoords);
            var recipe = protoMan.Index(new ProtoId<LatheRecipePrototype>("SheetGlass1"));

            Assert.That(storage.TryInsertMaterialEntity(user, earned, processor), Is.True);
            Assert.That(lathe.TryAddToQueue(processor, recipe, 4), Is.True);
            lathe.TryStartProducing(processor);

            Assert.That(storage.TryInsertMaterialEntity(user, junk, processor), Is.True);
            Assert.That(lathe.TryAddToQueue(processor, recipe, 3), Is.True);
            lathe.TryStartProducing(processor);

            // Loose sheets only: the processor's own machine parts include a glass sheet.
            var containers = entMan.System<SharedContainerSystem>();
            var sheets = entMan.AllEntities<StackComponent>()
                .Where(s => s.Comp.StackTypeId == "Glass" && s.Comp.Count > 0 && !containers.IsEntityInContainer(s))
                .ToList();
            foreach (var sheet in sheets)
            {
                TestContext.Out.WriteLine($"{entMan.ToPrettyString(sheet)} count {sheet.Comp.Count} earned {provenance.GetEarned(sheet)}");
            }
            Assert.That(sheets.Sum(s => s.Comp.Count), Is.EqualTo(7), "the processor should have made 7 sheets");
            Assert.That(sheets.Sum(s => provenance.GetEarned(s)), Is.EqualTo(4), "only the 4 sheets from mined ore are earned");

            // Points only for the mined ore.
            var points = entMan.GetComponent<MiningPointsComponent>(processor).Points;
            Assert.That(points, Is.EqualTo(4u), "mining points must only come from mined ore");

            // Only earned sheets sell.
            var appraisal = sale.BeginAppraisal(map.Grid);
            var value = sheets.Sum(s => sale.GetSaleValue(s, appraisal));
            Assert.That(value, Is.GreaterThan(0));

            var worthless = entMan.SpawnEntity("SheetGlass", map.GridCoords);
            Assert.That(sale.GetSaleValue(worthless, sale.BeginAppraisal(map.Grid)), Is.EqualTo(0),
                "material that wasn't mined must not sell");
        });
    }

    [Test]
    public async Task StationPropertySpreadsToStacks()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var provenance = entMan.System<MaterialProvenanceSystem>();
        var stacks = entMan.System<StackSystem>();

        await server.WaitAssertion(() =>
        {
            var bought = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            provenance.MarkStationPurchase(bought);
            Assert.That(provenance.IsStationProperty(bought), Is.True);

            var split = stacks.Split((bought, null), 5, map.GridCoords)!.Value;
            Assert.That(provenance.IsStationProperty(split), Is.True, "a split of station property is station property");

            var own = entMan.SpawnEntity("SheetSteel1", map.GridCoords);
            Assert.That(provenance.IsStationProperty(own), Is.False);
            Assert.That(stacks.TryMergeStacks(split, own, out _), Is.True);
            Assert.That(provenance.IsStationProperty(own), Is.True, "merging station property in taints the stack");
        });
    }

    /// <summary>
    /// Ore and materials that come with a wreck or planet sell like mined ore; bought ones and what machines make from
    /// unearned material don't.
    /// </summary>
    [Test]
    public async Task FoundOffStationMaterialSells()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var provenance = entMan.System<MaterialProvenanceSystem>();
        var sale = entMan.System<CargoSaleValueSystem>();
        var stacks = entMan.System<StackSystem>();
        var storage = entMan.System<MaterialStorageSystem>();

        await server.WaitAssertion(() =>
        {
            server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
                .SetCVar(Content.Shared._ClawCommand.CCVar.ClawCCVars.CargoFoundMaterialWindowSeconds, 180f);

            // The test grid was just loaded and isn't a station: like a fresh wreck.
            var found = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            Assert.That(provenance.GetEarned(found), Is.EqualTo(30), "material lying on a wreck counts as found");
            Assert.That(sale.GetSaleValue(found, sale.BeginAppraisal(map.Grid)), Is.GreaterThan(0));

            var half = stacks.Split((found, null), 10, map.GridCoords)!.Value;
            Assert.That(provenance.GetEarned(half) + provenance.GetEarned(found), Is.EqualTo(30), "splitting keeps it found");

            var bought = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            provenance.MarkStationPurchase(bought);
            Assert.That(provenance.GetEarned(bought), Is.EqualTo(0), "cargo orders are never found material");

            // A machine with no earned credit gives out nothing earned, even out on a wreck.
            var lathe = entMan.SpawnEntity("Autolathe", map.GridCoords);
            entMan.RemoveComponent<Content.Server.Power.Components.ApcPowerReceiverComponent>(lathe);
            var user = entMan.SpawnEntity(null, map.GridCoords);
            Assert.That(storage.TryInsertMaterialEntity(user, bought, lathe), Is.True);
            var ejected = storage.EjectMaterial(lathe, "Steel");
            Assert.That(ejected, Is.Not.Empty);
            Assert.That(ejected.Sum(e => provenance.GetEarned(e)), Is.EqualTo(0), "laundering through a lathe out there");
        });

        // Things built or broken down there later don't count: the grid is long loaded by then.
        await server.WaitPost(() => server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
            .SetCVar(Content.Shared._ClawCommand.CCVar.ClawCCVars.CargoFoundMaterialWindowSeconds, 0f));
        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            var later = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            Assert.That(provenance.GetEarned(later), Is.EqualTo(0), "made on a grid long after it loaded");
        });
    }

    /// <summary>
    /// Things found around the station fill bounties (prison uniforms from the prison lockers); things bought
    /// through cargo don't, so the seller's commission can't be bought with station money.
    /// </summary>
    [Test]
    public async Task BountiesTakeFoundItemsNotPurchases()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var provenance = entMan.System<MaterialProvenanceSystem>();
        var cargo = entMan.System<Content.Server.Cargo.Systems.CargoSystem>();

        await server.WaitAssertion(() =>
        {
            var bounty = protoMan.Index(new ProtoId<Content.Shared.Cargo.Prototypes.CargoBountyPrototype>("BountyPrisonUniform"));

            var found = new HashSet<EntityUid>();
            for (var i = 0; i < 4; i++)
            {
                found.Add(entMan.SpawnEntity("ClothingUniformJumpsuitPrisoner", map.GridCoords));
            }

            Assert.That(cargo.IsBountyComplete(found, bounty.Entries, out _), Is.True,
                "uniforms found on the station should fill the bounty");

            var bought = new HashSet<EntityUid>();
            for (var i = 0; i < 4; i++)
            {
                var uniform = entMan.SpawnEntity("ClothingUniformJumpsuitPrisoner", map.GridCoords);
                provenance.MarkStationPurchase(uniform);
                bought.Add(uniform);
            }

            Assert.That(cargo.IsBountyComplete(bought, bounty.Entries, out _), Is.False,
                "uniforms bought through cargo must not fill the bounty");
        });
    }

    /// <summary>
    /// Anything spawned in by hand (spawn menu, spawn command) is worth nothing and fills no bounty, like round-start
    /// stock, even material that would count as found where it was put.
    /// </summary>
    [Test]
    public async Task SpawnedByHandIsWorthNothing()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var sale = entMan.System<CargoSaleValueSystem>();
        var cargo = entMan.System<Content.Server.Cargo.Systems.CargoSystem>();

        await server.WaitAssertion(() =>
        {
            server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
                .SetCVar(Content.Shared._ClawCommand.CCVar.ClawCCVars.CargoFoundMaterialWindowSeconds, 180f);

            // Steel on a fresh wreck is found, so it sells...
            var found = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            Assert.That(sale.GetSaleValue(found, sale.BeginAppraisal(map.Grid)), Is.GreaterThan(0));

            // ...but the same steel put there by hand does not.
            var spawned = entMan.SpawnEntity("SheetSteel", map.GridCoords);
            entMan.EventBus.RaiseEvent(Robust.Shared.GameObjects.EventSource.Local,
                new Robust.Shared.Placement.PlacementEntityEvent(spawned, map.GridCoords,
                    Robust.Shared.Placement.PlacementEventAction.Create, null));
            Assert.That(sale.GetSaleValue(spawned, sale.BeginAppraisal(map.Grid)), Is.EqualTo(0));

            // Nor does it fill a bounty.
            var bounty = protoMan.Index(new ProtoId<Content.Shared.Cargo.Prototypes.CargoBountyPrototype>("BountyPrisonUniform"));
            var uniforms = new HashSet<EntityUid>();
            for (var i = 0; i < 4; i++)
            {
                var uniform = entMan.SpawnEntity("ClothingUniformJumpsuitPrisoner", map.GridCoords);
                entMan.EventBus.RaiseEvent(Robust.Shared.GameObjects.EventSource.Local,
                    new Robust.Shared.Placement.PlacementEntityEvent(uniform, map.GridCoords,
                        Robust.Shared.Placement.PlacementEventAction.Create, null));
                uniforms.Add(uniform);
            }

            Assert.That(cargo.IsBountyComplete(uniforms, bounty.Entries, out _), Is.False,
                "uniforms spawned by hand must not fill the bounty");
        });
    }

    /// <summary>
    /// Nothing cargo sells can be sold back for money: buying with station money never pays.
    /// </summary>
    [Test]
    public async Task CargoOrdersSellForNothing()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var provenance = entMan.System<MaterialProvenanceSystem>();
        var sale = entMan.System<CargoSaleValueSystem>();

        await server.WaitAssertion(() =>
        {
            foreach (var product in protoMan.EnumeratePrototypes<CargoProductPrototype>())
            {
                if (product.Abstract)
                    continue;

                var item = entMan.SpawnEntity(product.Product, map.GridCoords);
                provenance.MarkStationPurchase(item);
                var value = sale.GetSaleValue(item, sale.BeginAppraisal(map.Grid));
                Assert.That(value, Is.EqualTo(0), $"cargo product {product.ID} sells for {value}");
                entMan.DeleteEntity(item);
            }
        });
    }
}
