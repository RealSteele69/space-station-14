// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Clothing.Components;
using Content.Shared.Examine;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Whitelist;

namespace Content.Shared._ClawCommand.Clothing.SlotBlocker;

/// <summary>
/// Claw Command - enforces <see cref="SlotBlockerComponent"/>: clothing that blocks, or is blocked by, clothing worn
/// in other slots (underwear under a jumpsuit).
/// </summary>
public sealed partial class SlotBlockerSystem : EntitySystem
{
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    private const SlotFlags IgnoredSlots = SlotFlags.POCKET;

    private EntityQuery<SlotBlockerComponent> _blockerQuery;

    public override void Initialize()
    {
        base.Initialize();

        _blockerQuery = GetEntityQuery<SlotBlockerComponent>();

        SubscribeLocalEvent<SlotBlockerComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SlotBlockerComponent, ExaminedEvent>(OnExamine);
        SubscribeLocalEvent<InventorySlotBlockingComponent, IsEquippingAttemptEvent>(OnInventoryEquip);
        SubscribeLocalEvent<InventorySlotBlockingComponent, IsUnequippingAttemptEvent>(OnInventoryUnequip);
        SubscribeLocalEvent<SlotBlockerComponent, BeingEquippedAttemptEvent>(OnBeingEquipped);
        SubscribeLocalEvent<SlotBlockerComponent, BeingUnequippedAttemptEvent>(OnBeingUnequipped);
    }

    private void OnMapInit(Entity<SlotBlockerComponent> ent, ref MapInitEvent args)
    {
        if (!HasComp<ClothingComponent>(ent))
            Log.Warning($"{nameof(SlotBlockerComponent)} on an entity without {nameof(ClothingComponent)}: {ToPrettyString(ent)}");
    }

    private void OnExamine(Entity<SlotBlockerComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(SlotBlockerComponent)))
        {
            if (ent.Comp.Blocks.Slots != SlotFlags.NONE)
                args.PushMarkup(Loc.GetString("slot-blocker-examine-blocks", ("slots", ent.Comp.Blocks.SlotsToString())));

            if (ent.Comp.BlockedBy.Slots != SlotFlags.NONE)
                args.PushMarkup(Loc.GetString("slot-blocker-examine-blocked-by", ("slots", ent.Comp.BlockedBy.SlotsToString())));
        }
    }

    // Items without a blocker of their own: only worn blockers can stop them.
    private void OnInventoryEquip(Entity<InventorySlotBlockingComponent> ent, ref IsEquippingAttemptEvent args)
    {
        if (args.Cancelled
            || _blockerQuery.HasComp(args.Equipment)
            || !TryComp<InventoryComponent>(args.EquipTarget, out var inventory)
            || !IsSlotObstructed((args.EquipTarget, inventory), args.Equipment, CheckType.Equip, args.SlotFlags, out var reason))
        {
            return;
        }

        args.Reason = reason;
        args.Cancel();
    }

    private void OnInventoryUnequip(Entity<InventorySlotBlockingComponent> ent, ref IsUnequippingAttemptEvent args)
    {
        if (args.Cancelled
            || _blockerQuery.HasComp(args.Equipment)
            || !TryComp<InventoryComponent>(args.UnEquipTarget, out var inventory)
            || !IsSlotObstructed((args.UnEquipTarget, inventory), args.Equipment, CheckType.Unequip, args.SlotFlags, out var reason))
        {
            return;
        }

        args.Reason = reason;
        args.Cancel();
    }

    private void OnBeingEquipped(Entity<SlotBlockerComponent> ent, ref BeingEquippedAttemptEvent args)
    {
        if (args.Cancelled
            || !TryComp<InventoryComponent>(args.EquipTarget, out var inventory)
            || !IsSlotObstructed((args.EquipTarget, inventory), ent.Owner, CheckType.Equip, args.SlotFlags, out var reason))
        {
            return;
        }

        args.Reason = reason;
        args.Cancel();
    }

    private void OnBeingUnequipped(Entity<SlotBlockerComponent> ent, ref BeingUnequippedAttemptEvent args)
    {
        if (args.Cancelled
            || !TryComp<InventoryComponent>(args.UnEquipTarget, out var inventory)
            || !IsSlotObstructed((args.UnEquipTarget, inventory), ent.Owner, CheckType.Unequip, args.SlotFlags, out var reason))
        {
            return;
        }

        args.Reason = reason;
        args.Cancel();
    }

    /// <summary>
    /// Whether anything worn keeps <paramref name="equipment"/> from being equipped into / removed from a
    /// <paramref name="targetSlot"/> slot. Does not check whether the slot itself is occupied.
    /// </summary>
    /// <param name="reason">A loc id explaining the refusal (inventory popups localise it).</param>
    public bool IsSlotObstructed(
        Entity<InventoryComponent> ent,
        EntityUid? equipment,
        CheckType check,
        SlotFlags targetSlot,
        out string? reason)
    {
        reason = null;

        SlotBlockerComponent? equipmentBlocker = null;
        if (equipment is { } equipmentUid)
            _blockerQuery.TryComp(equipmentUid, out equipmentBlocker);

        if (equipmentBlocker?.IgnoreOtherBlockers == true)
            return false;

        var slots = ent.Comp.Slots;
        for (var i = 0; i < slots.Length; i++)
        {
            var slot = slots[i];
            if ((slot.SlotFlags & IgnoredSlots) != 0
                || ent.Comp.Containers[i].ContainedEntity is not { Valid: true } other
                || other == equipment) // an item never blocks itself
            {
                continue;
            }

            // Is the equipment blocked by what is worn in this slot?
            if (equipmentBlocker != null
                && equipmentBlocker.BlockedBy.Slots != SlotFlags.NONE
                && Obstructs(other, equipmentBlocker.BlockedBy, check, slot.SlotFlags, slot.SlotFlags, out reason))
            {
                return true;
            }

            // Does what is worn in this slot block the equipment's slot?
            if (_blockerQuery.TryComp(other, out var otherBlocker)
                && otherBlocker.Blocks.Slots != SlotFlags.NONE
                && Obstructs(equipment, otherBlocker.Blocks, check, slot.SlotFlags, targetSlot, out reason))
            {
                return true;
            }
        }

        return false;
    }

    /// <param name="filterTarget">What the definition's whitelist/blacklist is checked against.</param>
    /// <param name="blockerInSlot">Slot the blocking item is worn in.</param>
    /// <param name="checkedSlot">Slot being checked against the definition.</param>
    private bool Obstructs(
        EntityUid? filterTarget,
        BlockerDefinition blocks,
        CheckType check,
        SlotFlags blockerInSlot,
        SlotFlags checkedSlot,
        out string? reason)
    {
        reason = null;

        if ((blocks.Slots & checkedSlot) == 0
            || (blocks.EnableInSlots & blockerInSlot) == 0
            // A whitelist needs something to check against...
            || blocks.Whitelist != null && (filterTarget == null || _whitelist.IsWhitelistFail(blocks.Whitelist, filterTarget.Value))
            // ...a blacklist only applies when there is something.
            || blocks.Blacklist != null && filterTarget != null && _whitelist.IsWhitelistPass(blocks.Blacklist, filterTarget.Value))
        {
            return false;
        }

        var blocked = check switch
        {
            CheckType.Equip => blocks.PreventsEquip,
            CheckType.Unequip => blocks.PreventsUnequip,
            _ => true, // CheckType.Any: covered at all, whatever is being attempted
        };

        if (blocked)
        {
            reason = check switch
            {
                CheckType.Equip => "slot-blocker-blocked-equipped",
                CheckType.Unequip => "slot-blocker-blocked-unequipped",
                _ => "slot-blocker-blocked-generic",
            };
        }

        return blocked;
    }

    public enum CheckType : byte
    {
        Equip,
        Unequip,

        /// <summary>
        /// Is the slot covered at all (e.g. can anyone reach a body storage under it)?
        /// </summary>
        Any,
    }
}
