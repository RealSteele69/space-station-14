// SPDX-License-Identifier: AGPL-3.0-or-later
// Player shipyards. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Numerics;
using Content.Server.Administration.Logs;
using Content.Server.Cargo.Systems;
using Content.Server.Shuttles.Components;
using Content.Server.Shuttles.Systems;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.GameTicking;
using Content.Shared.Shuttles.BUIStates;
using Content.Shared.Shuttles.Components;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Random;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// Player ships: buying them at shipyard consoles, selling them back, and the deeds that prove who owns them.
/// Ships are built on a staging map, then flown in to the console's grid.
/// </summary>
public sealed partial class ShipyardSystem : SharedShipyardSystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private DockingSystem _docking = default!;
    [Dependency] private ShuttleSystem _shuttle = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private Robust.Shared.Map.ITileDefinitionManager _tileDefs = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ShipRepair.ShipRepairSystem _repair = default!;
    [Dependency] private ShipRestrictionSystem _restrictions = default!;
    [Dependency] private Economy.MaterialProvenanceSystem _provenance = default!;
    [Dependency] private Content.Shared.Pinpointer.SharedPinpointerSystem _pinpointer = default!;
    [Dependency] private Content.Shared.Hands.EntitySystems.SharedHandsSystem _hands = default!;
    [Dependency] private Content.Server.Players.PlayTimeTracking.PlayTimeTrackingManager _playTime = default!;

    /// <summary>
    /// Where ships are loaded before they fly in. Made on first use each round.
    /// </summary>
    public MapId? ShipyardMap { get; private set; }

    private float _shuttleIndex;
    private const float ShuttleSpawnBuffer = 4f;

    /// <summary>
    /// One shipyard action per player per this long, so a spammed button can't double-buy.
    /// </summary>
    private static readonly TimeSpan ActionDelay = TimeSpan.FromSeconds(1);
    private readonly Dictionary<EntityUid, TimeSpan> _actionDelayUntil = new();

    /// <summary>
    /// When each account may next buy, load, store or sell a ship, and when anyone may.
    /// </summary>
    private readonly Dictionary<NetUserId, TimeSpan> _shipOperationUntil = new();
    private TimeSpan _shipOperationGlobalUntil;

    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        Subs.CVar(_cfg, ClawCCVars.ShipyardEnabled, v => _enabled = v, true);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundRestart);

        InitializeConsoles();
        InitializeSaves();
        InitializeRegister();
        InitializeCleanup();
    }

    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        // Ships still in the round go to their owners' storage before everything is wiped.
        AutoSaveOwnedShips();

        _actionDelayUntil.Clear();
        _shipOperationUntil.Clear();
        _shipOperationGlobalUntil = TimeSpan.Zero;
        ShipyardMap = null;
        _shuttleIndex = 0f;
    }

    private bool TryConsumeActionDelay(EntityUid actor)
    {
        var now = _timing.CurTime;
        if (_actionDelayUntil.TryGetValue(actor, out var next) && now < next)
            return false;

        _actionDelayUntil[actor] = now + ActionDelay;
        return true;
    }

    /// <summary>
    /// Starts a ship operation that spawns or despawns a ship, or tells the player why not yet. The account waits
    /// <see cref="ClawCCVars.ShipyardOperationCooldown"/> before its next one, and the server
    /// <see cref="ClawCCVars.ShipyardGlobalOperationGap"/> before anyone's. Asked for right before the heavy work,
    /// so a request that was refused for another reason costs nothing.
    /// </summary>
    public bool TryStartShipOperation(EntityUid console, EntityUid player)
    {
        var now = _timing.CurTime;
        var account = _cfg.GetCVar(ClawCCVars.ShipyardOperationCooldown);
        var global = _cfg.GetCVar(ClawCCVars.ShipyardGlobalOperationGap);

        NetUserId? user = _players.TryGetSessionByEntity(player, out var session) ? session.UserId : null;

        if (user is { } id && account > 0f && _shipOperationUntil.TryGetValue(id, out var accountNext) && now < accountNext)
        {
            Deny(console, player, "shipyard-console-cooldown", ("seconds", (int) Math.Ceiling((accountNext - now).TotalSeconds)));
            return false;
        }

        if (global > 0f && now < _shipOperationGlobalUntil)
        {
            Deny(console, player, "shipyard-console-busy", ("seconds", (int) Math.Ceiling((_shipOperationGlobalUntil - now).TotalSeconds)));
            return false;
        }

        if (user is { } started && account > 0f)
            _shipOperationUntil[started] = now + TimeSpan.FromSeconds(account);

        if (global > 0f)
            _shipOperationGlobalUntil = now + TimeSpan.FromSeconds(global);

        return true;
    }

    #region Staging and docking

    private void SetupShipyardIfNeeded()
    {
        if (ShipyardMap is { } existing && _map.MapExists(existing))
            return;

        var mapUid = _map.CreateMap(out var mapId);
        _metaData.SetEntityName(mapUid, "Shipyard");
        ShipyardMap = mapId;
        _shuttleIndex = 0f;
    }

    /// <summary>
    /// Loads a ship grid file onto the staging map.
    /// </summary>
    public bool TryAddShuttle(ResPath path, [NotNullWhen(true)] out EntityUid? shuttle)
    {
        shuttle = null;
        SetupShipyardIfNeeded();
        if (ShipyardMap is not { } map)
            return false;

        if (!_mapLoader.TryLoadGrid(map, path, out var grid, offset: NextStagingOffset()))
            return false;

        _shuttleIndex += grid.Value.Comp.LocalAABB.Width + ShuttleSpawnBuffer;
        shuttle = grid.Value.Owner;
        return true;
    }

    /// <summary>
    /// Loads a saved ship from YAML text onto the staging map.
    /// </summary>
    public bool TryAddShuttle(string yaml, string source, [NotNullWhen(true)] out EntityUid? shuttle)
    {
        shuttle = null;
        SetupShipyardIfNeeded();
        if (ShipyardMap is not { } map)
            return false;

        using var reader = new StringReader(yaml);
        if (!_mapLoader.TryLoadGrid(map, reader, source, out var grid, offset: NextStagingOffset()))
            return false;

        _shuttleIndex += grid.Value.Comp.LocalAABB.Width + ShuttleSpawnBuffer;
        shuttle = grid.Value.Owner;
        return true;
    }

    private Vector2 NextStagingOffset() => new(500f + _shuttleIndex, 1f);

    /// <summary>
    /// The station dock the last delivered ship was sent to, or null if it was parked in open space instead.
    /// Kept so the choice can be checked.
    /// </summary>
    public EntityUid? LastDeliveryDock { get; private set; }

    /// <summary>
    /// How close a plain dock may be to an arrivals, evac, cargo or other special dock and still be used.
    /// </summary>
    private const float SpecialDockClearance = 8f;

    /// <summary>
    /// Space kept between a ship parked in the open and any other grid.
    /// </summary>
    private const float ParkingMargin = 4f;

    /// <summary>
    /// A parked ship, or one at a plain dock, keeps its hull this far (metres) from the docks of arrivals, evac and
    /// cargo, so it can't block the shuttles that use them.
    /// </summary>
    private const float ParkingDockClearance = 14f;

    private static float DistanceTo(Box2 box, Vector2 point)
        => (point - Vector2.Clamp(point, box.BottomLeft, box.TopRight)).Length();

    /// <summary>
    /// Brings a ship from the staging map to the console's grid. In order of preference: a free dock with the
    /// console's dock tag; any free plain dock nearest the console (never arrivals, evac, cargo or any other
    /// special dock, nor a plain dock right next to one or whose docked ship would lie near one). With no free dock, it parks in open space just outside
    /// the station next to the dock it would have liked, clear of every other grid.
    /// </summary>
    public bool TryDeliverShip(EntityUid ship, EntityUid targetGrid, string dockTag, EntityCoordinates? near = null)
    {
        LastDeliveryDock = null;
        if (!TryComp(ship, out TransformComponent? shipXform))
            return false;

        var nearPos = near is { } nearCoords ? _transform.ToMapCoordinates(nearCoords).Position : (Vector2?) null;

        // Docks a ship may use, and the special ones whose surroundings it must keep clear of.
        var tagged = new List<Entity<DockingComponent>>();
        var plain = new List<Entity<DockingComponent>>();
        var special = new List<Vector2>();

        // Cargo bays aren't always marked as such on a map: docks beside cargo equipment count as cargo docks too.
        var cargoGear = FindCargoEquipment(targetGrid);
        var cargoClearance = Math.Max(0f, _cfg.GetCVar(ClawCCVars.ShipyardCargoDockClearance));
        var avoid = new List<Vector2>();
        foreach (var gridDock in _docking.GetDocks(targetGrid))
        {
            if (TryComp<PriorityDockComponent>(gridDock, out var priority))
            {
                if (priority.Tag == dockTag)
                    tagged.Add(gridDock);
                else
                    special.Add(_transform.GetWorldPosition(gridDock));
            }
            else if (gridDock.Comp.DockLegendCategory == LegendCategory.General)
            {
                plain.Add(gridDock);
            }
            else
            {
                special.Add(_transform.GetWorldPosition(gridDock));
            }
        }

        avoid.AddRange(special);
        plain.RemoveAll(dock =>
        {
            var pos = _transform.GetWorldPosition(dock);
            var excluded = special.Any(s => (s - pos).Length() < SpecialDockClearance)
                           || cargoGear.Any(g => (g - pos).Length() < cargoClearance);
            if (excluded)
                avoid.Add(pos);

            return excluded;
        });

        // Nearest the console first, the shipyard piers' docks as well as the plain ones: the ship arrives where its
        // owner is standing, and the far end of a pier fills up last.
        if (nearPos is { } sortFrom)
        {
            int Nearest(Entity<DockingComponent> a, Entity<DockingComponent> b)
                => (_transform.GetWorldPosition(a) - sortFrom).LengthSquared()
                    .CompareTo((_transform.GetWorldPosition(b) - sortFrom).LengthSquared());

            tagged.Sort(Nearest);
            plain.Sort(Nearest);
        }

        // The special docks in the station's own frame, where a docking config's area is given.
        var toStation = _transform.GetInvWorldMatrix(targetGrid);
        var specialLocal = special.Select(s => Vector2.Transform(s, toStation)).ToList();

        if (HasComp<ShuttleComponent>(ship))
        {
            var shipDocks = _docking.GetDocks(ship);
            foreach (var candidates in new[] { tagged, plain })
            {
                foreach (var gridDock in candidates)
                {
                    if (gridDock.Comp.Docked)
                        continue;

                    foreach (var shipDock in shipDocks)
                    {
                        var config = _docking.GetDockingConfig(ship, targetGrid, shipDock, shipDock.Comp, gridDock, gridDock.Comp);
                        if (config == null)
                            continue;

                        // A plain dock far enough from evac can still leave a big hull lying across evac's berth.
                        if (candidates == plain && specialLocal.Any(s => DistanceTo(config.Area, s) < ParkingDockClearance))
                            continue;

                        _shuttle.FTLDock((ship, shipXform), config);
                        LastDeliveryDock = gridDock.Owner;
                        return true;
                    }
                }
            }
        }

        // No free dock: park next to the first choice, the shipyard dock or nearest usable dock, else the console.
        Vector2? anchor = tagged.Count > 0 ? _transform.GetWorldPosition(tagged[0])
            : plain.Count > 0 ? _transform.GetWorldPosition(plain[0])
            : nearPos;

        if (anchor is { } anchorPos && TryParkNear(ship, shipXform, targetGrid, anchorPos, avoid))
            return true;

        return _shuttle.TryFTLProximity(ship, targetGrid);
    }

    /// <summary>
    /// Where the cargo equipment on a grid stands: pallets and their console, the order consoles, the telepad, the
    /// cargo shuttle console and the salvage console.
    /// </summary>
    private List<Vector2> FindCargoEquipment(EntityUid grid)
    {
        var found = new List<Vector2>();

        void Collect<T>() where T : IComponent
        {
            var query = EntityQueryEnumerator<T, TransformComponent>();
            while (query.MoveNext(out var uid, out _, out var xform))
            {
                if (xform.GridUid == grid)
                    found.Add(_transform.GetWorldPosition(uid));
            }
        }

        Collect<Content.Server.Cargo.Components.CargoPalletComponent>();
        Collect<Content.Server.Cargo.Components.CargoPalletConsoleComponent>();
        Collect<Content.Shared.Cargo.Components.CargoOrderConsoleComponent>();
        Collect<Content.Shared.Cargo.Components.CargoTelepadComponent>();
        Collect<Content.Server.Shuttles.DroneConsoleComponent>();
        Collect<Content.Shared.Salvage.Expeditions.SalvageExpeditionConsoleComponent>();
        return found;
    }

    /// <summary>
    /// Puts a ship in open space outside <paramref name="targetGrid"/>, as close as it can to
    /// <paramref name="anchor"/>, with its whole footprint (plus a margin) clear of every other grid.
    /// </summary>
    private bool TryParkNear(EntityUid ship, TransformComponent shipXform, EntityUid targetGrid, Vector2 anchor, List<Vector2> avoid)
    {
        if (!TryComp<MapGridComponent>(ship, out var shipGrid)
            || !TryComp<MapGridComponent>(targetGrid, out var stationGrid)
            || Transform(targetGrid).MapUid is not { } mapUid)
        {
            return false;
        }

        var mapId = Transform(targetGrid).MapID;
        var shipBounds = shipGrid.LocalAABB;
        var halfSize = shipBounds.Size / 2f + new Vector2(ParkingMargin, ParkingMargin);

        // Outward from the station's middle through the anchor; then fanning out to either side.
        var stationCenter = _transform.GetWorldMatrix(targetGrid).TransformBox(stationGrid.LocalAABB).Center;
        var outward = anchor - stationCenter;
        outward = outward.LengthSquared() < 0.01f ? new Vector2(1f, 0f) : Vector2.Normalize(outward);

        var grids = new List<Entity<MapGridComponent>>();
        for (var turn = 0; turn <= 12; turn++)
        {
            // 0, +15, -15, +30, -30 ... up to 90 degrees each way.
            var degrees = (turn + 1) / 2 * 15f * (turn % 2 == 0 ? -1f : 1f);
            var direction = new Angle(MathHelper.DegreesToRadians(degrees)).RotateVec(outward);

            for (var distance = 0f; distance <= 250f; distance += 2f)
            {
                var center = anchor + direction * distance;
                var box = new Box2(center - halfSize, center + halfSize);

                // Not in front of the docks other shuttles use.
                var wide = box.Enlarged(ParkingDockClearance);
                if (avoid.Any(point => wide.Contains(point)))
                    continue;

                grids.Clear();
                _map.FindGridsIntersecting(mapId, box, ref grids, approx: false, includeMap: false);
                if (grids.Any(g => g.Owner != ship))
                    continue;

                if (TryComp<Robust.Shared.Physics.Components.PhysicsComponent>(ship, out var body))
                {
                    var physics = EntityManager.System<Robust.Shared.Physics.Systems.SharedPhysicsSystem>();
                    physics.SetLinearVelocity(ship, Vector2.Zero, body: body);
                    physics.SetAngularVelocity(ship, 0f, body: body);
                }

                _transform.SetCoordinates(ship, shipXform, new EntityCoordinates(mapUid, center - shipBounds.Center), rotation: Angle.Zero);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Hands the player a pinpointer locked onto their ship, so they can find it wherever it was delivered.
    /// </summary>
    private void GiveShipPinpointer(EntityUid player, EntityUid ship, string shipName)
    {
        var pinpointer = Spawn("ShipPinpointer", Transform(player).Coordinates);
        _metaData.SetEntityName(pinpointer, Loc.GetString("shipyard-pinpointer-name", ("ship", shipName)));
        _pinpointer.SetTarget(pinpointer, ship);
        _pinpointer.TogglePinpointer(pinpointer);
        _hands.PickupOrDrop(player, pinpointer);
    }

    /// <summary>
    /// Readies a freshly loaded ship grid to fly: it must be a shuttle with IFF and its own name.
    /// </summary>
    private void PrepareShipGrid(EntityUid ship, string fullName)
    {
        EnsureComp<ShuttleComponent>(ship);
        EnsureComp<IFFComponent>(ship);
        _metaData.SetEntityName(ship, fullName);
    }

    /// <summary>
    /// Remembers what the ship looks like now, so a ship repair device can rebuild it later.
    /// </summary>
    /// <summary>
    /// Whether the player has played long enough in total to own ships; tells them how long is left if not.
    /// </summary>
    private bool CheckPlaytime(EntityUid console, EntityUid player)
    {
        var hours = _cfg.GetCVar(ClawCCVars.ShipyardMinPlaytimeHours);
        if (hours <= 0)
            return true;

        if (!_players.TryGetSessionByEntity(player, out var session))
            return false;

        var required = TimeSpan.FromHours(hours);
        var played = _playTime.GetOverallPlaytime(session);
        if (played >= required)
            return true;

        var left = required - played;
        Deny(console, player, "shipyard-console-playtime-required",
            ("required", (int) Math.Ceiling(hours)),
            ("hours", (int) left.TotalHours),
            ("minutes", left.Minutes));
        return false;
    }

    private void SnapshotForRepair(EntityUid ship)
    {
        _repair.GenerateRepairData(ship);
    }

    #endregion

    #region Deeds

    /// <summary>
    /// A registration suffix like "KD-428".
    /// </summary>
    private string MakeSuffix()
    {
        const string letters = "ABCDEFGHJKLMNPRSTUVWXYZ";
        var a = letters[_random.Next(letters.Length)].ToString();
        var b = letters[_random.Next(letters.Length)].ToString();
        return string.Concat(a, b, "-", _random.Next(100, 1000).ToString());
    }

    private void AssignDeed(
        EntityUid holder,
        EntityUid ship,
        string name,
        string? suffix,
        string ownerName,
        NetUserId? owner,
        int ownerSlot,
        bool noResale,
        int purchasePrice = 0,
        int purchaseHullValue = 0,
        string? vesselId = null)
    {
        var deed = EnsureComp<ShuttleDeedComponent>(holder);
        deed.ShuttleUid = GetNetEntity(ship);
        deed.ShuttleName = name.Length > ShuttleDeedComponent.MaxNameLength
            ? name[..ShuttleDeedComponent.MaxNameLength]
            : name;
        deed.ShuttleNameSuffix = suffix;
        deed.ShuttleOwner = ownerName;
        deed.OwnerUserId = owner?.UserId;
        deed.OwnerSlot = ownerSlot;
        deed.PurchasedWithVoucher = noResale;
        deed.PurchasePrice = purchasePrice;
        deed.PurchaseHullValue = purchaseHullValue;
        deed.VesselId = vesselId;
        Dirty(holder, deed);
    }

    /// <summary>
    /// The ship a deed points at, if it still exists.
    /// </summary>
    public bool TryGetDeedShip(ShuttleDeedComponent deed, [NotNullWhen(true)] out EntityUid? ship)
    {
        ship = null;
        if (deed.ShuttleUid is not { } net || !TryGetEntity(net, out var uid) || TerminatingOrDeleted(uid.Value))
            return false;

        ship = uid.Value;
        return true;
    }

    #endregion

    #region Appraisal

    /// <summary>
    /// What the ship and everything on it is worth, leaving out items kept on sale.
    /// </summary>
    /// <summary>
    /// What a ship's bolted-down structure is worth: walls, fixtures, machines, thrusters. Loose cargo doesn't count.
    /// </summary>
    public int AppraiseHull(EntityUid ship)
    {
        var price = _pricing.AppraiseGrid(ship, uid => Transform(uid).Anchored);
        return (int) Math.Clamp(price, 0, int.MaxValue);
    }

    public int AppraiseShip(EntityUid ship, bool forSale)
    {
        var price = _pricing.AppraiseGrid(ship, uid =>
            !forSale || !TryComp<ShipyardSellConditionComponent>(uid, out var cond) || !cond.PreserveOnSale);

        return (int) Math.Clamp(price, 0, int.MaxValue);
    }

    #endregion

    private void LogShipyard(EntityUid actor, string message)
    {
        _adminLog.Add(Shared.Database.LogType.Shipyard, Shared.Database.LogImpact.Low, $"{ToPrettyString(actor):actor} {message}");
    }
}
