// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Clothing.Components;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;

namespace Content.Shared._ClawCommand.Clothing.ClothingLimit;

/// <summary>
/// Claw Command - enforces <see cref="ClothingLimitComponent"/>.
/// </summary>
public sealed partial class ClothingLimitSystem : EntitySystem
{
    [Dependency] private InventorySystem _inventory = default!;

    private EntityQuery<ClothingLimitComponent> _limitQuery;

    public override void Initialize()
    {
        base.Initialize();

        _limitQuery = GetEntityQuery<ClothingLimitComponent>();
        SubscribeLocalEvent<ClothingLimitComponent, BeingEquippedAttemptEvent>(OnBeingEquipped);
    }

    private void OnBeingEquipped(Entity<ClothingLimitComponent> ent, ref BeingEquippedAttemptEvent args)
    {
        if (args.Cancelled
            || ent.Comp.LimitGroups.Count == 0
            || !TryComp<ClothingComponent>(ent, out var clothing)
            || !ent.Comp.CheckNonEquipped && (clothing.Slots & args.SlotFlags) == 0)
        {
            return;
        }

        var counts = new Dictionary<string, int>();
        var enumerator = _inventory.GetSlotEnumerator(args.EquipTarget);
        while (enumerator.MoveNext(out var container))
        {
            if (container.ContainedEntity is not { } worn
                || worn == ent.Owner
                || !_limitQuery.TryComp(worn, out var wornLimit))
            {
                continue;
            }

            foreach (var group in wornLimit.LimitGroups)
            {
                if (!ent.Comp.LimitGroups.Contains(group))
                    continue;

                var count = counts.GetValueOrDefault(group) + 1;
                counts[group] = count;

                if (count < ent.Comp.MaxCount)
                    continue;

                args.Reason = "clothing-limit-exceeded";
                args.Cancel();
                return;
            }
        }
    }
}
