#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Bank;
using Content.Server._ClawCommand.Shipyard;
using Content.Server._ClawCommand.ShipSaves;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Robust.Server.Player;
using Robust.Shared.GameObjects;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - buy a ship with bank money at a shipyard console, save it to storage,
/// bring it back, and check the bank balance reached the database.
/// </summary>
[TestFixture]
public sealed class ShipyardFlowTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, DummyTicker = false, Connected = true };

    [TestPrototypes]
    private const string Prototypes = @"
- type: vessel
  id: ClawTestVessel
  name: Probe
  description: probe
  price: 500
  category: Small
  group: Shipyard
  shuttlePath: /Maps/Shuttles/cargo.yml
";

    [Test]
    public async Task BuySaveLoad()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var playerMan = server.ResolveDependency<IPlayerManager>();
        var prefs = server.ResolveDependency<IServerPreferencesManager>();
        var db = server.ResolveDependency<IServerDbManager>();
        var session = playerMan.Sessions.Single();
        var bank = entMan.System<BankSystem>();
        var shipyard = entMan.System<ShipyardSystem>();
        var storage = entMan.System<ShipStorageSystem>();
        var shipSave = entMan.System<ShipSaveSystem>();
        var slots = entMan.System<ItemSlotsSystem>();
        var mindSys = entMan.System<SharedMindSystem>();

        EntityUid mob = default, console = default, id = default;
        await server.WaitPost(() =>
        {
            // The test player has no playtime.
            server.ResolveDependency<Robust.Shared.Configuration.IConfigurationManager>()
                .SetCVar(Content.Shared._ClawCommand.CCVar.ClawCCVars.ShipyardMinPlaytimeHours, 0f);
            mob = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var mind = mindSys.CreateMind(session.UserId, "Probe");
            mindSys.SetUserId(mind, session.UserId);
            mindSys.TransferTo(mind, mob);

            var profile = prefs.GetPreferences(session.UserId).SelectedCharacter;
            entMan.EventBus.RaiseEvent(EventSource.Local,
                new PlayerSpawnCompleteEvent(mob, session, null, false, true, 0, EntityUid.Invalid, profile));

            console = entMan.SpawnEntity("ComputerShipyard", map.GridCoords);
            id = entMan.SpawnEntity("PassengerIDCard", map.GridCoords);
        });

        // The account loads from the database asynchronously.
        await PoolManager.WaitUntil(server, () => bank.TryGetBalance(mob, out _), maxTicks: 300);
        int start = 0;
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.TryGetBalance(mob, out start), Is.True, "account never loaded");
            TestContext.Out.WriteLine($"starting balance {start}");
        });

        await server.WaitPost(() =>
        {
            Assert.That(slots.TryInsert(console, ShipyardConsoleComponent.TargetIdCardSlotId, id, null), Is.True);
            var msg = new ShipyardConsolePurchaseMessage("ClawTestVessel") { Actor = mob, UiKey = ShipyardConsoleUiKey.Shipyard };
            entMan.EventBus.RaiseLocalEvent(console, msg);
        });
        await pair.RunTicksSync(30);

        EntityUid ship = default;
        int tiles = 0;
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.TryGetBalance(mob, out var after), Is.True);
            Assert.That(after, Is.EqualTo(start - 500), "price not charged");
            Assert.That(entMan.TryGetComponent<ShuttleDeedComponent>(id, out var deed), Is.True, "no deed on ID");
            Assert.That(shipyard.TryGetDeedShip(deed!, out var s), Is.True, "deed ship missing");
            ship = s!.Value;
            Assert.That(entMan.GetComponent<TransformComponent>(ship).MapID, Is.EqualTo(map.MapId), "ship not delivered to the station map");

            // The buyer gets a pinpointer locked onto the new ship.
            var pinpointers = entMan.AllEntities<Content.Shared.Pinpointer.PinpointerComponent>()
                .Where(p => entMan.GetComponent<MetaDataComponent>(p).EntityPrototype?.ID == "ShipPinpointer")
                .ToList();
            Assert.That(pinpointers, Has.Count.EqualTo(1), "no ship pinpointer was handed out");
            Assert.That(pinpointers[0].Comp.Target, Is.EqualTo(ship), "the pinpointer doesn't point at the ship");

            // With no free dock it parks in open space next to the console, clear of the station.
            var xformSys = entMan.System<SharedTransformSystem>();
            var shipBox = xformSys.GetWorldMatrix(ship).TransformBox(entMan.GetComponent<MapGridComponent>(ship).LocalAABB);
            var stationBox = xformSys.GetWorldMatrix(map.Grid.Owner).TransformBox(map.Grid.Comp.LocalAABB);
            Assert.That(shipBox.Intersects(stationBox), Is.False, "the ship was parked on top of the station");
            var consolePos = xformSys.GetWorldPosition(console);
            Assert.That((shipBox.Center - consolePos).Length(), Is.LessThan(100f), "the ship was parked far from the console");
            tiles = entMan.System<SharedMapSystem>().GetAllTiles(ship, entMan.GetComponent<MapGridComponent>(ship)).Count();
            TestContext.Out.WriteLine($"ship {entMan.ToPrettyString(ship)} tiles {tiles}");
        });

        // The new balance reaches the database.
        await PoolManager.WaitUntil(server, async () =>
        {
            var row = await db.GetBankBalanceAsync(session.UserId);
            return row.Found && row.Balance == start - 500;
        }, maxTicks: 300);
        var dbRow = await db.GetBankBalanceAsync(session.UserId);
        Assert.That(dbRow.Balance, Is.EqualTo(start - 500), "balance not written to the database");

        // Selling pays half of what was paid into the owner's account; less once part of the ship is gone.
        await server.WaitAssertion(() =>
        {
            var deed = entMan.GetComponent<ShuttleDeedComponent>(id);
            var shipyardConsole = (console, entMan.GetComponent<ShipyardConsoleComponent>(console));
            Assert.That(deed.PurchasePrice, Is.EqualTo(500));
            Assert.That(shipyard.GetSalePayout(shipyardConsole, deed, ship), Is.EqualTo(250), "a whole ship sells for half its price");

            var anchored = new List<EntityUid>();
            var query = entMan.EntityQueryEnumerator<TransformComponent>();
            while (query.MoveNext(out var uid, out var xform))
            {
                if (xform.GridUid == ship && xform.Anchored && uid != ship)
                    anchored.Add(uid);
            }

            Assert.That(anchored, Is.Not.Empty);
            var before = shipyard.AppraiseHull(ship);
            foreach (var part in anchored.Take(anchored.Count / 2))
            {
                entMan.DeleteEntity(part);
            }

            var damaged = shipyard.GetSalePayout(shipyardConsole, deed, ship);
            TestContext.Out.WriteLine($"hull value {before} -> {shipyard.AppraiseHull(ship)}, payout {damaged}");
            Assert.That(damaged, Is.LessThan(250), "a stripped ship must sell for less");
        });

        SavedShipRecord? record = null;
        await server.WaitPost(() =>
        {
            Assert.That(shipyard.TrySaveShip(ship, session.UserId, "Probe KD-101", out record), Is.True, "save failed");
            Assert.That(record!.PurchasePrice, Is.EqualTo(500), "the save must remember what was paid");
            entMan.DeleteEntity(ship);
        });
        await pair.RunTicksSync(5);

        await server.WaitAssertion(() =>
        {
            Assert.That(entMan.HasComponent<ShuttleDeedComponent>(id), Is.False, "deed should be void once the ship is gone");
            var list = storage.List(session.UserId);
            Assert.That(list, Has.Count.EqualTo(1));
            TestContext.Out.WriteLine($"stored {list[0].Name} {list[0].Bytes} bytes value {list[0].Value} cost {list[0].LoadCost}");
            Assert.That(storage.TryRead(session.UserId, record!.Id, out _, out var yaml), Is.True);
            Assert.That(shipSave.TryPrepareForLoad(yaml!, out var node), Is.True);
            Assert.That(shipyard.TryAddShuttle(node!, "probe", out var loaded), Is.True, "load failed");
            var loadedTiles = entMan.System<SharedMapSystem>().GetAllTiles(loaded!.Value, entMan.GetComponent<MapGridComponent>(loaded.Value)).Count();
            TestContext.Out.WriteLine($"loaded tiles {loadedTiles}");
            Assert.That(loadedTiles, Is.EqualTo(tiles));
        });
    }

    [Test]
    public async Task DriftingMapsLoad()
    {
        var pair = Pair;
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var loader = entMan.System<Robust.Shared.EntitySerialization.Systems.MapLoaderSystem>();
        var maps = entMan.System<SharedMapSystem>();
        var res = server.ResolveDependency<Robust.Shared.ContentPack.IResourceManager>();
        var files = res.ContentFindFiles(new Robust.Shared.Utility.ResPath("/Maps/_ClawCommand/Drifting/")).Where(p => p.Extension == "yml").ToList();
        Assert.That(files, Is.Not.Empty);
        await server.WaitAssertion(() =>
        {
            foreach (var file in files)
            {
                maps.CreateMap(out var mapId);
                Assert.That(loader.TryLoadGrid(mapId, file, out var grid), Is.True, file.ToString());
                TestContext.Out.WriteLine($"{file}: {entMan.ToPrettyString(grid!.Value)}");
                maps.DeleteMap(mapId);
            }
        });
    }
}
