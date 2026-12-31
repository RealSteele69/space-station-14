#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Shipyard;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - a ship delivered by a shipyard console never docks at (or parks in front of) the docks of
/// arrivals, evac or cargo, on any real map. Cargo bays are often plain, unmarked docks, so they are found by the
/// cargo equipment beside them.
/// </summary>
[TestFixture]
public sealed class ShipDeliveryPlacementTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private static readonly string[] Maps =
    {
        "Bagel", "Box", "Elkridge", "Fland", "Marathon", "Oasis", "Packed", "Plasma", "Reach", "Exo", "Snowball",
        "Saltern", "Meta", "Edge", "Shoukou", "Pebble", "Asterisk", "Glacier", "TalonStride",
    };

    /// <summary>
    /// Maps whose atmosphere trips a debug-only assertion (AtmosphereSystem.ShuntTileVolume) on any tick after they
    /// load, with or without a ship, which would fail the test during teardown. Their delivery was checked by hand.
    /// </summary>
    private static readonly string[] AtmosAssertMaps = { "Plasma", "Saltern", "Shoukou" };

    [TestCaseSource(nameof(Maps))]
    public async Task DeliveryAvoidsCargoAndSpecialDocks(string mapProto)
    {
        if (AtmosAssertMaps.Contains(mapProto))
            Assert.Ignore($"{mapProto} trips an unrelated debug-only atmos assertion on every tick.");

        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();

        await server.WaitPost(() =>
        {
            cfg.SetCVar(CCVars.GridFill, false);
        });

        var clearance = cfg.GetCVar(ClawCCVars.ShipyardCargoDockClearance);
        var avoided = new List<(Vector2 Pos, string Why)>();

        await server.WaitPost(() =>
        {
            var ticker = entMan.System<ServerGameTicker>();
            var loader = entMan.System<MapLoaderSystem>();
            var maps = entMan.System<SharedMapSystem>();
            var dock = entMan.System<DockingSystem>();
            var xforms = entMan.System<SharedTransformSystem>();
            var shipyard = entMan.System<ShipyardSystem>();

            ticker.LoadGameMap(protos.Index<GameMapPrototype>(mapProto), out _, DeserializationOptions.Default with { InitializeMaps = true });

            EntityUid console = default;
            var consoles = entMan.EntityQueryEnumerator<ShipyardConsoleComponent, TransformComponent>();
            while (consoles.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.GridUid != null)
                {
                    console = uid;
                    break;
                }
            }

            Assert.That(console.IsValid(), $"{mapProto} has no shipyard console");
            var stationGrid = entMan.GetComponent<TransformComponent>(console).GridUid!.Value;

            // Everything a delivered ship must stay away from: special docks, and docks beside cargo equipment.
            var gear = new List<Vector2>();
            void Collect<T>() where T : IComponent
            {
                var query = entMan.EntityQueryEnumerator<T, TransformComponent>();
                while (query.MoveNext(out var uid, out _, out var xform))
                {
                    if (xform.GridUid == stationGrid)
                        gear.Add(xforms.GetWorldPosition(uid));
                }
            }

            Collect<Content.Server.Cargo.Components.CargoPalletComponent>();
            Collect<Content.Server.Cargo.Components.CargoPalletConsoleComponent>();
            Collect<Content.Shared.Cargo.Components.CargoOrderConsoleComponent>();
            Collect<Content.Shared.Cargo.Components.CargoTelepadComponent>();
            Collect<Content.Server.Shuttles.DroneConsoleComponent>();
            Collect<Content.Shared.Salvage.Expeditions.SalvageExpeditionConsoleComponent>();

            foreach (var stationDock in dock.GetDocks(stationGrid))
            {
                var pos = xforms.GetWorldPosition(stationDock);
                if (entMan.TryGetComponent<PriorityDockComponent>(stationDock, out var priority) && priority.Tag != "DockShipyard")
                    avoided.Add((pos, $"tag {priority.Tag}"));
                else if (stationDock.Comp.DockLegendCategory != LegendCategory.General)
                    avoided.Add((pos, $"category {stationDock.Comp.DockLegendCategory}"));
                else if (gear.Any(g => (g - pos).Length() < clearance))
                    avoided.Add((pos, "beside cargo equipment"));
            }

            maps.CreateMap(out var staging, runMapInit: true);
            Assert.That(loader.TryLoadGrid(staging, new ResPath("/Maps/_ClawCommand/Ships/Civilian/kestrel.yml"), out var loaded), "ship did not load");
            var ship = loaded!.Value.Owner;
            entMan.EnsureComponent<ShuttleComponent>(ship);

            Assert.That(shipyard.TryDeliverShip(ship, stationGrid, "DockShipyard", entMan.GetComponent<TransformComponent>(console).Coordinates), Is.True, "delivery failed");

            if (shipyard.LastDeliveryDock is { } chosen)
            {
                // Sent to a dock: it must not be one that was kept clear.
                var pos = xforms.GetWorldPosition(chosen);
                var bad = avoided.Where(a => (a.Pos - pos).Length() < 1f).ToList();
                var proto = entMan.GetComponent<MetaDataComponent>(chosen).EntityPrototype?.ID;
                Assert.That(bad, Is.Empty, $"{mapProto}: the ship was sent to {proto}, a dock marked '{bad.FirstOrDefault().Why}'");
                TestContext.Out.WriteLine($"{mapProto}: docks at {proto}, {avoided.Count} docks kept clear");
                return;
            }

            // Parked in open space: in the same place as the station, and not in front of a dock that was kept clear.
            Assert.That(entMan.GetComponent<TransformComponent>(ship).MapID, Is.EqualTo(entMan.GetComponent<TransformComponent>(stationGrid).MapID),
                $"{mapProto}: no dock and no room to park; it fell back to a long jump");
            var box = xforms.GetWorldMatrix(ship).TransformBox(entMan.GetComponent<MapGridComponent>(ship).LocalAABB).Enlarged(8f);
            var blocked = avoided.Where(a => box.Contains(a.Pos)).ToList();
            Assert.That(blocked, Is.Empty, $"{mapProto}: the ship parked in front of a {blocked.FirstOrDefault().Why} dock");
            TestContext.Out.WriteLine($"{mapProto}: parked, {avoided.Count} docks kept clear");
        });
    }
}
