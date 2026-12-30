// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._ClawCommand.ShipSaves;
using Content.Server.Administration;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Content.Shared.Administration;
using Robust.Shared.Console;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// Spawns a catalogue ship next to the admin's grid, with no owner.
/// </summary>
[AdminCommand(AdminFlags.Spawn)]
public sealed partial class ShipyardSpawnCommand : LocalizedEntityCommands
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private ShipyardSystem _shipyard = default!;

    public override string Command => "shipyard_spawn";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1 || !_proto.TryIndex<VesselPrototype>(args[0], out var vessel))
        {
            shell.WriteError(Loc.GetString("cmd-shipyard_spawn-bad-vessel"));
            return;
        }

        if (shell.Player?.AttachedEntity is not { } admin || EntityManager.GetComponent<TransformComponent>(admin).GridUid is not { } grid)
        {
            shell.WriteError(Loc.GetString("cmd-shipyard-not-on-grid"));
            return;
        }

        if (!_shipyard.TryAddShuttle(vessel.ShuttlePath, out var ship))
        {
            shell.WriteError(Loc.GetString("cmd-shipyard_spawn-failed"));
            return;
        }

        _shipyard.TryDeliverShip(ship.Value, grid, "DockShipyard");
        shell.WriteLine(Loc.GetString("cmd-shipyard_spawn-done", ("vessel", vessel.Name), ("ship", EntityManager.ToPrettyString(ship.Value))));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length == 1
            ? CompletionResult.FromHintOptions(CompletionHelper.PrototypeIDs<VesselPrototype>(), Loc.GetString("cmd-shipyard_spawn-hint"))
            : CompletionResult.Empty;
    }
}

/// <summary>
/// Lists a player's saved ships (works while they are offline).
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class ShipSavesCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private ShipStorageSystem _storage = default!;

    public override string Command => "shipsaves";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null)
        {
            shell.WriteError(Loc.GetString("cmd-bankbalance-no-player", ("name", args[0])));
            return;
        }

        var saves = _storage.List(located.UserId);
        if (saves.Count == 0)
        {
            shell.WriteLine(Loc.GetString("cmd-shipsaves-none", ("name", located.Username)));
            return;
        }

        foreach (var save in saves)
        {
            shell.WriteLine(Loc.GetString("cmd-shipsaves-line",
                ("id", save.Id),
                ("name", save.Name),
                ("date", save.SavedAt.ToString("yyyy-MM-dd HH:mm")),
                ("value", save.Value),
                ("bytes", save.Bytes)));
        }
    }
}

/// <summary>
/// Deletes one of a player's saved ships.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class ShipSaveDeleteCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private ShipStorageSystem _storage = default!;

    public override string Command => "shipsave_delete";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null || !_storage.Remove(located.UserId, args[1]))
        {
            shell.WriteError(Loc.GetString("cmd-shipsave-not-found"));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-shipsave_delete-done", ("id", args[1])));
    }
}

/// <summary>
/// Brings one of a player's saved ships out next to the admin's grid without taking it out of storage
/// and without an owner. For checking a reported save or rescuing a ship by hand.
/// </summary>
[AdminCommand(AdminFlags.Spawn)]
public sealed partial class ShipSaveInspectCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private ShipStorageSystem _storage = default!;
    [Dependency] private ShipSaveSystem _shipSave = default!;
    [Dependency] private ShipyardSystem _shipyard = default!;

    public override string Command => "shipsave_spawn";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null || !_storage.TryRead(located.UserId, args[1], out var record, out var yaml))
        {
            shell.WriteError(Loc.GetString("cmd-shipsave-not-found"));
            return;
        }

        if (shell.Player?.AttachedEntity is not { } admin || EntityManager.GetComponent<TransformComponent>(admin).GridUid is not { } grid)
        {
            shell.WriteError(Loc.GetString("cmd-shipyard-not-on-grid"));
            return;
        }

        if (!_shipSave.TryPrepareForLoad(yaml, out var node) || !_shipyard.TryAddShuttle(node, $"saved ship {record.Id}", out var ship))
        {
            shell.WriteError(Loc.GetString("cmd-shipyard_spawn-failed"));
            return;
        }

        _shipyard.TryDeliverShip(ship.Value, grid, "DockShipyard");
        shell.WriteLine(Loc.GetString("cmd-shipyard_spawn-done", ("vessel", record.Name), ("ship", EntityManager.ToPrettyString(ship.Value))));
    }
}

/// <summary>
/// Saves an owned ship into its owner's storage and removes it from the round, wherever it is.
/// Anyone still aboard is NOT protected: move them off first.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class SaveShipCommand : LocalizedEntityCommands
{
    [Dependency] private ShipyardSystem _shipyard = default!;

    public override string Command => "saveship";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1 || !NetEntity.TryParse(args[0], out var net) || !EntityManager.TryGetEntity(net, out var ship))
        {
            shell.WriteError(Loc.GetString("cmd-saveship-bad-grid"));
            return;
        }

        if (!EntityManager.TryGetComponent<ShuttleDeedComponent>(ship, out var deed)
            || deed.OwnerUserId is not { } owner
            || deed.ShuttleUid != net)
        {
            shell.WriteError(Loc.GetString("cmd-saveship-no-owner"));
            return;
        }

        var name = ShipyardSystem.GetFullName(deed);
        if (!_shipyard.TrySaveShip(ship.Value, new NetUserId(owner), name, out var record))
        {
            shell.WriteError(Loc.GetString("cmd-saveship-failed"));
            return;
        }

        EntityManager.QueueDeleteEntity(ship.Value);
        shell.WriteLine(Loc.GetString("cmd-saveship-done", ("name", name), ("id", record.Id)));
    }
}
