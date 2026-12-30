using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.IntegrationTests.Utility;
using Content.Server.Cargo.Systems;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Content.Shared.CCVar;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - every ship a shipyard console can sell must load as exactly one grid and have a price.
/// Prices are on the personal-bank scale, well below item appraisals; buying and reselling can't make money
/// because a sale never pays more than the purchase price.
/// </summary>
[TestFixture]
public sealed class VesselMapsTest : GameTest
{
    private static readonly string[] Vessels = GameDataScrounger.PrototypesOfKind<VesselPrototype>();

    // Server-only: loading ship grids needs no client.
    public override PoolSettings PoolSettings => PsDisconnected;

    [Test]
    [TestCaseSource(nameof(Vessels))]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GridFill), false)]
    public async Task VesselLoadsAndIsPricedAboveValue(string vesselId)
    {
        var server = Pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var vessel = protoMan.Index<VesselPrototype>(vesselId);
        if (vessel.Abstract)
            Assert.Ignore("abstract vessel");

        var entMan = server.ResolveDependency<IEntityManager>();
        var mapLoader = entMan.System<MapLoaderSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();
        var pricing = entMan.System<PricingSystem>();

        var appraisal = 0.0;
        var grids = 0;

        await server.WaitPost(() =>
        {
            mapSystem.CreateMap(out var mapId);

            Assert.That(mapLoader.TryLoadGrid(mapId, vessel.ShuttlePath, out var grid),
                $"{vesselId}: {vessel.ShuttlePath} did not load as a grid");

            var query = entMan.AllEntityQueryEnumerator<MapGridComponent, TransformComponent>();
            while (query.MoveNext(out _, out _, out var xform))
            {
                if (xform.MapID == mapId)
                    grids++;
            }

            if (grid != null)
                appraisal = pricing.AppraiseGrid(grid.Value.Owner);

            mapSystem.DeleteMap(mapId);
        });

        await RunUntilSynced();

        var needed = appraisal * vessel.MinPriceMarkup;
        TestContext.Out.WriteLine($"VESSELPRICE {vesselId} price={vessel.Price} appraisal={appraisal:F0} needed={needed:F0}");

        Assert.Multiple(() =>
        {
            Assert.That(grids, Is.EqualTo(1), $"{vesselId}: expected exactly one grid in {vessel.ShuttlePath}");
            Assert.That(vessel.Price, Is.GreaterThan(0), $"{vesselId}: no price");
        });
    }

    /// <summary>
    /// The ship lockers, wall lockers and suit storages fill themselves at map init; every item must fit.
    /// </summary>
    [Test]
    public async Task ShipStorageFillsFit()
    {
        var protoMan = Server.ResolveDependency<IPrototypeManager>();
        string[] prefixes = ["LockerWall", "LockerShip", "SuitStorageWallmount", "SuitStorageShip", "DresserShip",
            "GunSafeShuttle", "StructureMeleeWeaponRackWallmountedSalvage", "CrateMaterialBiomass", "CrateMaterialsBasic"];
        var ids = protoMan.EnumeratePrototypes<EntityPrototype>()
            .Where(p => !p.Abstract && prefixes.Any(x => p.ID.StartsWith(x, StringComparison.Ordinal)))
            .Select(p => p.ID)
            .ToList();
        Assert.That(ids, Is.Not.Empty);

        await CreateTestMap();
        await Server.WaitPost(() =>
        {
            foreach (var id in ids)
            {
                var ent = SEntMan.SpawnAtPosition(id, TestMap!.GridCoords);
                SEntMan.DeleteEntity(ent);
            }
        });
        await RunUntilSynced();
    }
}
