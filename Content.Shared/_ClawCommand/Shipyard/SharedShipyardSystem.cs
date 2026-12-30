// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Examine;

namespace Content.Shared._ClawCommand.Shipyard;

/// <summary>
/// Player ships: shipyard consoles and deeds. The server does the buying, selling, saving and loading.
/// </summary>
public abstract partial class SharedShipyardSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<ShipyardConsoleComponent, ComponentInit>(OnComponentInit);
        SubscribeLocalEvent<ShipyardConsoleComponent, ComponentRemove>(OnComponentRemove);
        SubscribeLocalEvent<ShuttleDeedComponent, ExaminedEvent>(OnDeedExamined);
    }

    private void OnComponentInit(Entity<ShipyardConsoleComponent> ent, ref ComponentInit args)
    {
        _itemSlots.AddItemSlot(ent.Owner, ShipyardConsoleComponent.TargetIdCardSlotId, ent.Comp.TargetIdSlot);
    }

    private void OnComponentRemove(Entity<ShipyardConsoleComponent> ent, ref ComponentRemove args)
    {
        _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.TargetIdSlot);
    }

    private void OnDeedExamined(Entity<ShuttleDeedComponent> ent, ref ExaminedEvent args)
    {
        // Only ID cards carry deeds you can look at; the ship grid's own copy is not examinable.
        if (!args.IsInDetailsRange)
            return;

        args.PushMarkup(Loc.GetString("shuttle-deed-examine", ("name", GetFullName(ent.Comp))));
    }

    /// <summary>
    /// The ship's full name: name and suffix.
    /// </summary>
    public static string GetFullName(ShuttleDeedComponent deed)
    {
        return deed.ShuttleNameSuffix is { Length: > 0 } suffix
            ? $"{deed.ShuttleName} {suffix}"
            : deed.ShuttleName ?? string.Empty;
    }
}
