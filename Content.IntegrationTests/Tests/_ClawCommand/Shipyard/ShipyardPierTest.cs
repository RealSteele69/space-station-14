#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Shipyard;
using Content.Server.GameTicking;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.CCVar;
using Content.Shared.Maps;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - the low-population maps have a shipyard pier: ships bought or brought out of storage dock along
/// it, several at once and of every size, each at its own dock, and with them all there the arrivals shuttle and the
/// map's evac shuttle still have their docks free.
/// </summary>
[TestFixture]
public sealed class ShipyardPierTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private static readonly string[] Maps =
    {
        "Box", "Elkridge", "Packed", "Snowball", "Saltern", "Edge", "Shoukou", "Pebble", "Asterisk", "Glacier",
    };

    /// <summary>
    /// Maps whose atmosphere trips a debug-only assertion (AtmosphereSystem.ShuntTileVolume) on any tick after they
    /// load (see ShipDeliveryPlacementTest).
    /// </summary>
    private static readonly string[] AtmosAssertMaps = { "Saltern", "Shoukou" };

    /// <summary>
    /// A busy shift's worth of ships, small to very big. The first <see cref="PierShips"/> (the very big Empress
    /// among them) must all fit on the pier; the ones after may take another free dock or park beside the station.
    /// </summary>
    private static readonly string[] Ships =
    {
        "/Maps/_ClawCommand/Ships/Civilian/kestrel.yml",
        "/Maps/_ClawCommand/Ships/Civilian/stellaris.yml",
        "/Maps/_ClawCommand/Ships/Security/empress.yml",
        "/Maps/_ClawCommand/Ships/Civilian/phoenix.yml",
        "/Maps/_ClawCommand/Ships/Medical/apollo.yml",
        "/Maps/_ClawCommand/Ships/Civilian/lyrae.yml",
        "/Maps/_ClawCommand/Ships/Security/broadhead.yml",
        "/Maps/_ClawCommand/Ships/Civilian/kestrel.yml",
        "/Maps/_ClawCommand/Ships/Medical/druid.yml",
        "/Maps/_ClawCommand/Ships/Expedition/pathfinder.yml",
    };

    private const int PierShips = 7;

    [TestCaseSource(nameof(Maps))]
    public async Task ShipsDockAlongThePier(string mapProto)
    {
        if (AtmosAssertMaps.Contains(mapProto))
            Assert.Ignore($"{mapProto} trips an unrelated debug-only atmos assertion on every tick.");

        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protos = server.ResolveDependency<IPrototypeManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();

        await server.WaitPost(() => cfg.SetCVar(CCVars.GridFill, false));

        await server.WaitPost(() =>
        {
            var ticker = entMan.System<ServerGameTicker>();
            var loader = entMan.System<MapLoaderSystem>();
            var maps = entMan.System<SharedMapSystem>();
            var docking = entMan.System<DockingSystem>();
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
            var consoleXform = entMan.GetComponent<TransformComponent>(console);
            var stationGrid = consoleXform.GridUid!.Value;

            var pierDocks = docking.GetDocks(stationGrid)
                .Where(d => entMan.TryGetComponent<PriorityDockComponent>(d, out var p) && p.Tag == "DockShipyard")
                .Select(d => d.Owner)
                .ToHashSet();
            Assert.That(pierDocks, Has.Count.GreaterThanOrEqualTo(6), $"{mapProto}: the pier should have at least six docks");

            // The first ships each dock at a pier dock of their own; the rest are still delivered somewhere.
            maps.CreateMap(out var staging, runMapInit: true);
            var used = new HashSet<EntityUid>();
            for (var i = 0; i < Ships.Length; i++)
            {
                var path = Ships[i];
                Assert.That(loader.TryLoadGrid(staging, new ResPath(path), out var loaded), $"{path} did not load");
                var ship = loaded!.Value.Owner;
                entMan.EnsureComponent<ShuttleComponent>(ship);

                Assert.That(shipyard.TryDeliverShip(ship, stationGrid, "DockShipyard", consoleXform.Coordinates), Is.True, $"{mapProto}: {path} not delivered");
                var dock = shipyard.LastDeliveryDock;
                if (dock != null)
                    Assert.That(used.Add(dock.Value), Is.True, $"{mapProto}: {path} was sent to a dock already taken");

                if (i >= PierShips)
                    continue;

                Assert.That(dock, Is.Not.Null, $"{mapProto}: {path} (ship {i + 1}) found no free dock and parked instead");
                Assert.That(pierDocks, Does.Contain(dock!.Value), $"{mapProto}: {path} (ship {i + 1}) docked somewhere other than the pier");
            }

            // With them all docked, arrivals and evac still dock where they belong.
            void CanStillDock(string shuttlePath, string tag)
            {
                Assert.That(loader.TryLoadGrid(staging, new ResPath(shuttlePath), out var loaded), $"{shuttlePath} did not load");
                var shuttle = loaded!.Value.Owner;
                entMan.EnsureComponent<ShuttleComponent>(shuttle);
                var config = docking.GetDockingConfig(shuttle, stationGrid, tag);
                Assert.That(config != null && docking.IsConfigPriority(config, tag), Is.True,
                    $"{mapProto}: with the pier full, {shuttlePath} can no longer dock at its {tag} docks");
                entMan.DeleteEntity(shuttle);
            }

            CanStillDock("/Maps/Shuttles/arrivals.yml", "DockArrivals");
            var evac = new ResPath("/Maps/Shuttles/emergency.yml");
            var stations = entMan.EntityQueryEnumerator<StationEmergencyShuttleComponent>();
            while (stations.MoveNext(out _, out var emergency))
            {
                evac = emergency.EmergencyShuttlePath;
            }

            CanStillDock(evac.ToString(), "DockEmergency");
        });
    }
}
