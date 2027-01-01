// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Economy.Components;
using Robust.Shared.Containers;
using Robust.Shared.Placement;

namespace Content.Server._ClawCommand.Economy;

/// <summary>
/// Things spawned in by hand (the spawn menu, the spawn command) are worth nothing to cargo, like round-start stock:
/// no earned material, no sale value, no bounty credit. So spawning ore, materials or goods is never money.
/// </summary>
public sealed partial class MaterialProvenanceSystem
{
    private void InitializeAdminSpawns()
    {
        SubscribeLocalEvent<PlacementEntityEvent>(OnPlacement);
    }

    private void OnPlacement(PlacementEntityEvent ev)
    {
        if (ev.PlacementEventAction != PlacementEventAction.Create || TerminatingOrDeleted(ev.EditedEntity))
            return;

        MarkAdminSpawned(ev.EditedEntity);
    }

    /// <summary>
    /// Marks an entity and everything packed inside it as spawned by hand, and takes away any earned status it got
    /// when it appeared (ore spawned on a lavaland grid counts as found there otherwise).
    /// </summary>
    public void MarkAdminSpawned(EntityUid uid)
    {
        EnsureComp<AdminSpawnedComponent>(uid);
        RemComp<EarnedMaterialComponent>(uid);
        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                MarkAdminSpawned(contained);
            }
        }
    }

    /// <summary>
    /// Whether this was spawned in by hand.
    /// </summary>
    public bool IsAdminSpawned(EntityUid uid)
    {
        return HasComp<AdminSpawnedComponent>(uid);
    }
}
