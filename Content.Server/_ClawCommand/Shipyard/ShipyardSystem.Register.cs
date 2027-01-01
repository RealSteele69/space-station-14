// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._ClawCommand.Shuttles;
using Content.Server.GameTicking.Rules.Components;
using Content.Server.Nuke;
using Content.Server.Salvage.Expeditions;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Lavaland.Shuttles.Components;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Access.Components;
using Content.Shared.Cargo.Components;
using Content.Shared.Shuttles.Components;
using Content.Shared.Station.Components;
using Robust.Shared.Map.Components;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// Registering ships nobody owns: a ship the crew built from scratch, or a wreck they salvaged and towed in.
/// Once docked at a shipyard console it can be registered onto an ID for a fee, which makes it an owned ship
/// like a bought one: it can be saved, brought back next round, and sold for nothing (it was never bought).
/// </summary>
public sealed partial class ShipyardSystem
{
    private void InitializeRegister()
    {
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsoleRegisterMessage>(OnRegisterMessage);
    }

    /// <summary>
    /// Grids docked to the console's grid that a player may register.
    /// </summary>
    private List<RegistrableShipInfo> ListRegistrableShips(EntityUid console)
    {
        var list = new List<RegistrableShipInfo>();
        if (Transform(console).GridUid is not { } consoleGrid)
            return list;

        foreach (var grid in GetDockedGrids(consoleGrid))
        {
            if (CanRegister(grid))
                list.Add(new RegistrableShipInfo(GetNetEntity(grid), Name(grid), RegisterFee(grid)));
        }

        return list;
    }

    private HashSet<EntityUid> GetDockedGrids(EntityUid consoleGrid)
    {
        var grids = new HashSet<EntityUid>();
        foreach (var dock in _docking.GetDocks(consoleGrid))
        {
            if (dock.Comp.DockedWith is not { } other || Transform(other).GridUid is not { } otherGrid)
                continue;

            if (otherGrid != consoleGrid)
                grids.Add(otherGrid);
        }

        return grids;
    }

    /// <summary>
    /// Only free-floating player-scale ships: never station grids, station shuttles, evac, arrivals,
    /// pods, cargo/salvage/mining shuttles, or anything already owned.
    /// </summary>
    private bool CanRegister(EntityUid grid)
    {
        if (!TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        if (HasComp<ShuttleDeedComponent>(grid)
            || HasComp<StationMemberComponent>(grid)
            || HasComp<StationDataComponent>(grid)
            || HasComp<ArrivalsShuttleComponent>(grid)
            || HasComp<EmergencyShuttleComponent>(grid)
            || HasComp<EscapePodComponent>(grid)
            || HasComp<PooledEvacShuttleComponent>(grid)
            || HasComp<CargoShuttleComponent>(grid)
            || HasComp<SalvageShuttleComponent>(grid)
            || HasComp<MiningShuttleComponent>(grid)
            || HasComp<DockingShuttleComponent>(grid)
            || HasComp<NukeOpsShuttleComponent>(grid)
            || HasComp<MapComponent>(grid))
        {
            return false;
        }

        // A grid with its own shipyard console is an outpost, not a ship; one carrying a nuke is an antagonist's.
        var consoles = EntityQueryEnumerator<ShipyardConsoleComponent, TransformComponent>();
        while (consoles.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid == grid)
                return false;
        }

        var nukes = EntityQueryEnumerator<NukeComponent, TransformComponent>();
        while (nukes.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid == grid)
                return false;
        }

        var tiles = _map.GetAllTiles(grid, gridComp).Count();
        return tiles > 0 && tiles <= _cfg.GetCVar(ClawCCVars.ShipyardRegisterMaxTiles);
    }

    private int RegisterFee(EntityUid grid)
    {
        var fraction = Math.Clamp(_cfg.GetCVar(ClawCCVars.ShipyardRegisterCostFraction), 0f, 10f);
        return Math.Max(_cfg.GetCVar(ClawCCVars.ShipyardRegisterMinCost), (int) (AppraiseShip(grid, forSale: false) * fraction));
    }

    private void OnRegisterMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsoleRegisterMessage args)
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

        if (!TryGetEntity(args.Grid, out var gridUid)
            || Transform(console).GridUid is not { } consoleGrid
            || !GetDockedGrids(consoleGrid).Contains(gridUid.Value)
            || !CanRegister(gridUid.Value))
        {
            Deny(console, player, "shipyard-console-register-invalid");
            RefreshState(console, player);
            return;
        }

        var grid = gridUid.Value;

        // Nobody else may be aboard: no registering (and then saving away) a ship someone else is flying.
        if (FindSomeoneAboard(grid, except: player) is { } someone)
        {
            Deny(console, player, "shipyard-console-register-occupied", ("name", someone));
            return;
        }

        var fee = RegisterFee(grid);
        if (!_bank.TryBankWithdraw(player, fee))
        {
            Deny(console, player, "shipyard-console-insufficient-funds", ("cost", ToSpeso(fee)));
            return;
        }

        var (owner, ownerSlot) = GetOwner(player);
        var ownerName = Name(player).Trim();
        var name = Name(grid);
        if (string.IsNullOrWhiteSpace(name))
            name = Loc.GetString("shipyard-console-register-default-name");

        var suffix = MakeSuffix();
        var fullName = $"{name} {suffix}";
        PrepareShipGrid(grid, fullName);

        // A registered ship becomes civilian: armament goes and stronger walls become reinforced walls.
        // What people carry aboard, and lathes, stay for the round; they just won't be kept when the ship is saved.
        _restrictions.EnforceStructures(grid, keepMidRound: true);

        // Registered ships were never bought: selling one pays nothing.
        AssignDeed(targetId, grid, name, suffix, ownerName, owner, ownerSlot, noResale: true, vesselId: ShuttleDeedComponent.CustomBuildVessel);
        AssignDeed(grid, grid, name, suffix, ownerName, owner, ownerSlot, noResale: true, vesselId: ShuttleDeedComponent.CustomBuildVessel);
        SnapshotForRepair(grid);

        _popup.PopupEntity(Loc.GetString("shipyard-console-register-success", ("ship", fullName)), player, player);
        _audio.PlayEntity(console.Comp.ConfirmSound, player, console);
        LogShipyard(player, $"registered {fullName} ({ToPrettyString(grid)}) for {fee} at {ToPrettyString(console)}");

        RefreshState(console, player);
    }
}
