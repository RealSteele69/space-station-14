// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Clothing.SlotBlocker;
using Content.Shared.Clothing;
using Content.Shared.Inventory;
using Content.Shared.Storage;
using Content.Shared.Tag;

namespace Content.Shared._ClawCommand.Clothing.StorageBlockedByClothing;

/// <summary>
/// Claw Command - enforces <see cref="StorageBlockedByClothingComponent"/>: refuses others' storage access while the
/// storage is covered, and closes it on anyone else who has it open when it gets covered.
/// </summary>
public sealed partial class StorageBlockedByClothingSystem : EntitySystem
{
    [Dependency] private SharedUserInterfaceSystem _ui = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SlotBlockerSystem _slotBlocker = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StorageBlockedByClothingComponent, ClothingDidEquippedEvent>(OnClothingEquipped);
        SubscribeLocalEvent<StorageBlockedByClothingComponent, StorageInteractAttemptEvent>(OnStorageInteractAttempt);
    }

    private void OnClothingEquipped(Entity<StorageBlockedByClothingComponent> ent, ref ClothingDidEquippedEvent args)
    {
        if (!TryComp<InventoryComponent>(ent, out var inventory)
            || !TryComp<UserInterfaceComponent>(ent, out var ui)
            || !IsBlocked((ent, inventory), ent.Comp))
        {
            return;
        }

        foreach (var actor in _ui.GetActors((ent, ui), StorageComponent.StorageUiKey.Key))
        {
            if (ent.Comp.SelfCanAccess && actor == ent.Owner)
                continue;

            _ui.CloseUi((ent, ui), StorageComponent.StorageUiKey.Key, actor);
        }
    }

    private void OnStorageInteractAttempt(Entity<StorageBlockedByClothingComponent> ent, ref StorageInteractAttemptEvent args)
    {
        if (ent.Comp.SelfCanAccess && args.User == ent.Owner)
            return;

        if (TryComp<InventoryComponent>(ent, out var inventory) && IsBlocked((ent, inventory), ent.Comp))
            args.Cancelled = true;
    }

    private bool IsBlocked(Entity<InventoryComponent> ent, StorageBlockedByClothingComponent comp)
    {
        // Something worn over the slots covers them too (a suit over the jumpsuit).
        if (_slotBlocker.IsSlotObstructed(ent, null, SlotBlockerSystem.CheckType.Any, comp.Slots, out _))
            return true;

        // Or the slots hold clothing that isn't allowed.
        for (var i = 0; i < ent.Comp.Slots.Length; i++)
        {
            if ((ent.Comp.Slots[i].SlotFlags & comp.Slots) != 0
                && ent.Comp.Containers[i].ContainedEntity is { Valid: true } item
                && !_tag.HasAnyTag(item, comp.AllowedTags))
            {
                return true;
            }
        }

        return false;
    }
}
