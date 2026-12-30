// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.ShipRepair.Components;
using Content.Shared.Charges.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.Examine;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Robust.Shared.GameStates;
using Robust.Shared.Timing;

namespace Content.Shared._ClawCommand.ShipRepair;

/// <summary>
/// A cartridge of repair matter: use it on a ship repair device to refill its charges.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ShipRepairAmmoComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Charges = 100;
}

public sealed partial class ShipRepairAmmoSystem : EntitySystem
{
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ShipRepairAmmoComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<ShipRepairAmmoComponent, AfterInteractEvent>(OnAfterInteract);
    }

    private void OnExamine(Entity<ShipRepairAmmoComponent> ent, ref ExaminedEvent args)
    {
        if (args.IsInDetailsRange)
            args.PushText(Loc.GetString("ship-repair-ammo-examine", ("charges", ent.Comp.Charges)));
    }

    private void OnAfterInteract(Entity<ShipRepairAmmoComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || !_timing.IsFirstTimePredicted)
            return;

        if (args.Target is not { Valid: true } target
            || !HasComp<ShipRepairToolComponent>(target)
            || !TryComp<LimitedChargesComponent>(target, out var charges))
        {
            return;
        }

        args.Handled = true;
        var current = _charges.GetCurrentCharges((target, charges));
        var count = Math.Min(charges.MaxCharges - current, ent.Comp.Charges);
        if (count <= 0)
        {
            _popup.PopupClient(Loc.GetString("ship-repair-ammo-full"), target, args.User);
            return;
        }

        _popup.PopupClient(Loc.GetString("ship-repair-ammo-refilled"), target, args.User);
        _charges.AddCharges(target, count);
        ent.Comp.Charges -= count;
        Dirty(ent);

        if (ent.Comp.Charges <= 0)
            PredictedQueueDel(ent.Owner);
    }
}
