// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Content.Server._ClawCommand.ShipSaves;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Access.Components;
using Content.Server.Shuttles.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Timing.Components;
using Content.Shared.Timing.Systems;
using Robust.Shared.EntitySerialization;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Physics.Components;
using Robust.Shared.Serialization.Markdown.Mapping;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// Saved ships: a ship docked at a shipyard console can be put into its owner's storage on the server,
/// and brought back out at any shipyard console in a later round. There is only ever one copy: saving takes
/// the ship out of the round, loading takes it out of storage. Ships still in the round at round end are
/// saved for their owners automatically.
/// </summary>
public sealed partial class ShipyardSystem
{
    [Dependency] private ShipSaveSystem _shipSave = default!;
    [Dependency] private ShipStorageSystem _storage = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;

    /// <summary>
    /// Ships saved automatically at round end may go past the normal storage limit, up to this many.
    /// </summary>
    private const int HardSavedShipLimit = 20;

    private int MaxSavedShips => Math.Max(1, _cfg.GetCVar(ClawCCVars.ShipyardMaxSavedShips));

    private void InitializeSaves()
    {
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsoleSaveMessage>(OnSaveMessage);
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsoleLoadMessage>(OnLoadMessage);
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsoleDeleteSaveMessage>(OnDeleteSaveMessage);
    }

    private List<SavedShipInfo> ListSavedShips(EntityUid actor)
    {
        var (user, _) = GetOwner(actor);
        if (user is not { } owner)
            return new List<SavedShipInfo>();

        return _storage.List(owner)
            .Select(r => new SavedShipInfo(r.Id, r.Name, r.SavedAt, r.Value, r.LoadCost))
            .ToList();
    }

    #region Saving

    private void OnSaveMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsoleSaveMessage args)
    {
        var player = args.Actor;
        if (!_enabled || !console.Comp.AllowSaving || !TryConsumeActionDelay(player))
            return;

        if (!CheckPlaytime(console, player))
            return;

        if (console.Comp.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId
            || !TryComp<ShuttleDeedComponent>(targetId, out var deed))
        {
            Deny(console, player, "shipyard-console-no-deed");
            return;
        }

        if (!TryGetDeedShip(deed, out var shipUid))
        {
            RemComp<ShuttleDeedComponent>(targetId);
            Deny(console, player, "shipyard-console-no-ship-found");
            RefreshState(console, player);
            return;
        }

        var ship = shipUid.Value;
        var (user, _) = GetOwner(player);
        if (user is not { } owner || deed.OwnerUserId != owner.UserId)
        {
            Deny(console, player, "shipyard-console-save-not-owner");
            return;
        }

        if (!IsDockedToConsoleGrid(ship, console))
        {
            Deny(console, player, "shipyard-console-save-not-docked");
            return;
        }

        if (FindSomeoneAboard(ship) is { } someone)
        {
            Deny(console, player, "shipyard-console-save-someone-aboard", ("name", someone));
            return;
        }

        // Cash never carries over between rounds; the owner should bank it rather than lose it.
        if (HasCashAboard(ship))
        {
            Deny(console, player, "shipyard-console-save-cash-aboard");
            return;
        }

        if (_storage.List(owner).Count >= MaxSavedShips)
        {
            Deny(console, player, "shipyard-console-save-storage-full", ("max", MaxSavedShips));
            return;
        }

        if (!TryStartShipOperation(console, player))
            return;

        var fullName = GetFullName(deed);
        if (!TrySaveShip(ship, owner, fullName, out var record))
        {
            Deny(console, player, "shipyard-console-save-failed");
            return;
        }

        QueueDel(ship);
        RemComp<ShuttleDeedComponent>(targetId);

        _popup.PopupEntity(Loc.GetString("shipyard-console-save-success", ("ship", fullName)), player, player);
        _audio.PlayEntity(console.Comp.ConfirmSound, player, console);
        Announce(console, "shipyard-console-leaving", ("owner", deed.ShuttleOwner ?? string.Empty), ("vessel", fullName), ("player", Name(player)));
        LogShipyard(player, $"saved {fullName} ({ToPrettyString(ship)}) to storage as {record.Id} ({record.Bytes} bytes, worth {record.Value}) at {ToPrettyString(console)}");

        RefreshState(console, player);
    }

    /// <summary>
    /// Saves a ship into its owner's storage. The live ship is stripped in the process: delete it afterwards.
    /// </summary>
    public bool TrySaveShip(EntityUid ship, NetUserId owner, string name, [NotNullWhen(true)] out SavedShipRecord? record)
    {
        record = null;

        // What was paid goes with the save (the deed itself isn't saved), so the ship can still be sold later.
        var price = 0;
        var hull = 0;
        string? vesselId = null;
        if (TryComp<ShuttleDeedComponent>(ship, out var deed))
        {
            vesselId = deed.VesselId;
            if (!deed.PurchasedWithVoucher)
            {
                price = Math.Max(0, deed.PurchasePrice);
                hull = Math.Max(0, deed.PurchaseHullValue);
            }
        }

        if (!_shipSave.TrySerializeShip(ship, out var yaml))
            return false;

        if (yaml.Length > _cfg.GetCVar(ClawCCVars.ShipyardMaxSaveBytes))
        {
            Log.Warning($"Saved ship {name} of {owner} is {yaml.Length} bytes, over the limit; not stored.");
            return false;
        }

        // Appraised after the purge, so loose loot that was deleted doesn't count.
        var value = AppraiseShip(ship, forSale: false);
        var loadCost = (int) (value * Math.Clamp(_cfg.GetCVar(ClawCCVars.ShipyardLoadCostFraction), 0f, 10f));
        return _storage.TryStore(owner, name, value, loadCost, yaml, out record, price, hull, vesselId);
    }

    /// <summary>
    /// Round end: every owned ship still in the round goes into its owner's storage.
    /// </summary>
    private void AutoSaveOwnedShips()
    {
        if (!_enabled || !_cfg.GetCVar(ClawCCVars.ShipyardAutoSaveRoundEnd))
            return;

        var ships = new List<(EntityUid Ship, NetUserId Owner, string Name)>();
        var query = EntityQueryEnumerator<ShuttleDeedComponent, MapGridComponent>();
        while (query.MoveNext(out var uid, out var deed, out _))
        {
            if (deed.OwnerUserId is not { } owner || deed.ShuttleUid != GetNetEntity(uid))
                continue;

            // Ships still on the staging map never made it into the round.
            if (ShipyardMap is { } staging && Transform(uid).MapID == staging)
                continue;

            ships.Add((uid, new NetUserId(owner), GetFullName(deed)));
        }

        foreach (var (ship, owner, name) in ships)
        {
            if (_storage.List(owner).Count >= HardSavedShipLimit)
            {
                Log.Info($"Not auto-saving {name}: {owner} already has {HardSavedShipLimit} saved ships.");
                continue;
            }

            if (TrySaveShip(ship, owner, name, out var record))
                Log.Info($"Auto-saved {name} for {owner} at round end as {record.Id}.");
            else
                Log.Warning($"Could not auto-save {name} for {owner} at round end.");
        }
    }

    #endregion

    #region Loading

    private void OnLoadMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsoleLoadMessage args)
    {
        var player = args.Actor;
        if (!_enabled || !console.Comp.AllowSaving || !TryConsumeActionDelay(player))
            return;

        if (!CheckPlaytime(console, player))
            return;

        if (console.Comp.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId
            || !HasComp<IdCardComponent>(targetId))
        {
            Deny(console, player, "shipyard-console-no-idcard");
            return;
        }

        if (HasComp<ShuttleDeedComponent>(targetId))
        {
            Deny(console, player, "shipyard-console-already-deeded");
            return;
        }

        if (!_accessReader.IsAllowed(player, console))
        {
            Deny(console, player, "shipyard-console-permission-denied");
            return;
        }

        var (user, _) = GetOwner(player);
        if (user is not { } owner || !_storage.TryRead(owner, args.SaveId, out var record, out var yaml))
        {
            Deny(console, player, "shipyard-console-load-missing");
            RefreshState(console, player);
            return;
        }

        if (!_bank.TryGetBalance(player, out var balance) || balance < record.LoadCost)
        {
            Deny(console, player, "shipyard-console-insufficient-funds", ("cost", ToSpeso(record.LoadCost)));
            return;
        }

        if (Transform(console).GridUid is not { } consoleGrid)
            return;

        if (!TryStartShipOperation(console, player))
            return;

        if (!_shipSave.TryPrepareForLoad(yaml, out var node) || !TryAddShuttle(node, $"saved ship {record.Id}", out var shipUid))
        {
            Log.Error($"Saved ship {record.Id} ({record.Name}) of {owner} failed to load.");
            Deny(console, player, "shipyard-console-load-failed");
            return;
        }

        var ship = shipUid.Value;
        if (record.LoadCost > 0 && !_bank.TryBankWithdraw(player, record.LoadCost))
        {
            QueueDel(ship);
            Deny(console, player, "shipyard-console-insufficient-funds", ("cost", ToSpeso(record.LoadCost)));
            return;
        }

        FinishLoadedShip(ship);
        if (!TryDeliverShip(ship, consoleGrid, console.Comp.DockTag, Transform(console).Coordinates))
        {
            // Nowhere to put it: refund, and the save stays in storage.
            QueueDel(ship);
            if (record.LoadCost > 0)
                _bank.TryBankDeposit(player, record.LoadCost);

            Deny(console, player, "shipyard-console-load-failed");
            return;
        }

        // Out of storage: the ship is in the round now.
        _storage.Remove(owner, record.Id);

        // A ship that was bought keeps its resale value through storage: the save record carries what was paid
        // (records live on the server, so nobody can edit them). Free and registered ships stay unsellable.
        var price = Math.Max(0, record.PurchasePrice);

        // Ships whose price was restored later have no structure value from the day they were bought: what they
        // have now is the baseline, so stripping one down still lowers what it sells for.
        var hull = record.PurchaseHullValue > 0 ? record.PurchaseHullValue : price > 0 ? AppraiseHull(ship) : 0;

        var (name, suffix) = SplitName(record.Name);
        PrepareShipGrid(ship, record.Name);
        var ownerName = Name(player).Trim();
        var (_, ownerSlot) = GetOwner(player);
        var noResale = price <= 0;
        AssignDeed(targetId, ship, name, suffix, ownerName, owner, ownerSlot, noResale, price, hull, record.VesselId);
        AssignDeed(ship, ship, name, suffix, ownerName, owner, ownerSlot, noResale, price, hull, record.VesselId);
        SnapshotForRepair(ship);
        GiveShipPinpointer(player, ship, record.Name);

        Announce(console, "shipyard-console-docking", ("owner", ownerName), ("vessel", record.Name));
        _audio.PlayEntity(console.Comp.ConfirmSound, player, console);
        LogShipyard(player, $"loaded saved ship {record.Name} ({record.Id}) as {ToPrettyString(ship)} for {record.LoadCost} at {ToPrettyString(console)}");

        RefreshState(console, player);
    }

    private void OnDeleteSaveMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsoleDeleteSaveMessage args)
    {
        var player = args.Actor;
        if (!_enabled || !console.Comp.AllowSaving || !TryConsumeActionDelay(player))
            return;

        var (user, _) = GetOwner(player);
        if (user is not { } owner || !_storage.TryGet(owner, args.SaveId, out var record))
            return;

        _storage.Remove(owner, record.Id);
        _popup.PopupEntity(Loc.GetString("shipyard-console-delete-success", ("ship", record.Name)), player, player);
        LogShipyard(player, $"deleted saved ship {record.Name} ({record.Id}) from storage");
        RefreshState(console, player);
    }

    /// <summary>
    /// Loads a cleaned saved-ship document onto the staging map.
    /// </summary>
    public bool TryAddShuttle(MappingDataNode node, string source, [NotNullWhen(true)] out EntityUid? shuttle)
    {
        shuttle = null;
        SetupShipyardIfNeeded();
        if (ShipyardMap is not { } map)
            return false;

        var options = new MapLoadOptions
        {
            MergeMap = map,
            Offset = NextStagingOffset(),
            ExpectedCategory = FileCategory.Grid,
        };

        if (!_mapLoader.TryLoadGeneric(node, source, out var result, options))
            return false;

        if (result.Grids.Count != 1)
        {
            _mapLoader.Delete(result);
            return false;
        }

        var grid = result.Grids.First();
        _shuttleIndex += grid.Comp.LocalAABB.Width + ShuttleSpawnBuffer;
        shuttle = grid.Owner;
        return true;
    }

    /// <summary>
    /// Saved ships keep the tile variants they were saved with. A tile that has fewer variants today than it had then
    /// would draw as an error square, so those variants are brought back into range.
    /// </summary>
    public void RepairTileVariants(EntityUid ship)
    {
        if (!TryComp<MapGridComponent>(ship, out var grid))
            return;

        var fixes = new List<(Vector2i, Robust.Shared.Map.Tile)>();
        foreach (var tileRef in _map.GetAllTiles(ship, grid))
        {
            var tile = tileRef.Tile;
            if (tile.IsEmpty || _tileDefs[tile.TypeId] is not Content.Shared.Maps.ContentTileDefinition def)
                continue;

            var variants = Math.Max((int) def.Variants, 1);
            if (tile.Variant < variants)
                continue;

            fixes.Add((tileRef.GridIndices, new Robust.Shared.Map.Tile(tile.TypeId, tile.Flags, (byte) (tile.Variant % variants), tile.RotationMirroring)));
        }

        if (fixes.Count > 0)
            _map.SetTiles(ship, grid, fixes);
    }

    /// <summary>
    /// Clears state a saved ship can't sensibly carry: old joints and dock links, and use-delay cooldowns.
    /// </summary>
    private void FinishLoadedShip(EntityUid ship)
    {
        EnsureComp<PhysicsComponent>(ship);

        // Saves made under older rules may still hold things a player ship can't have.
        _restrictions.EnforceAll(ship);
        _provenance.ClearEarned(ship);
        RepairTileVariants(ship);

        var stack = new Stack<EntityUid>();
        stack.Push(ship);
        while (stack.TryPop(out var uid))
        {
            RemComp<Robust.Shared.Physics.JointComponent>(uid);

            if (TryComp<DockingComponent>(uid, out var dock))
            {
                dock.DockJoint = null;
                dock.DockJointId = null;
                if (dock.DockedWith is { } other && !Exists(other))
                    dock.DockedWith = null;
            }

            if (TryComp<UseDelayComponent>(uid, out var useDelay))
                _useDelay.ResetAllDelays((uid, useDelay));

            var children = Transform(uid).ChildEnumerator;
            while (children.MoveNext(out var child))
            {
                stack.Push(child);
            }
        }
    }

    /// <summary>
    /// "Pioneer KD-428" -> ("Pioneer", "KD-428"); names without a registration suffix stay whole.
    /// </summary>
    public static (string Name, string? Suffix) SplitName(string fullName)
    {
        var parts = fullName.Split(' ');
        if (parts.Length > 1
            && parts[^1].Contains('-')
            && parts[^1].Length <= ShuttleDeedComponent.MaxSuffixLength)
        {
            return (string.Join(' ', parts[..^1]), parts[^1]);
        }

        return (fullName, null);
    }

    #endregion
}
