#nullable enable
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
            var recipe = protoMan.Index<LatheRecipePrototype>("SheetGlass1");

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
