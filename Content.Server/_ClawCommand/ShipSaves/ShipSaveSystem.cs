// SPDX-License-Identifier: AGPL-3.0-or-later
// Ship saving. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using System.Diagnostics.CodeAnalysis;
using System.IO;
using Content.Server.Construction.Components;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Components.SolutionManager;
using Content.Shared.DeviceLinking.Components;
using Content.Shared.DeviceLinking.Systems;
using Content.Shared.Doors.Components;
using Content.Shared.Implants.Components;
using Content.Shared.Light.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Storage.Components;
using Content.Shared.Store.Components;
using Content.Shared.Wall;
using Robust.Shared.Containers;
using Robust.Shared.GameStates;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map.Components;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace Content.Server._ClawCommand.ShipSaves;

/// <summary>
/// Turns a player ship into a saved-ship YAML document, and cleans saved documents before they are loaded.
/// </summary>
/// <remarks>
/// A saved ship keeps its structure, machines, anchored furniture and wall fixtures, the contents of
/// machines, doors, lights and secret stashes, and anything marked to persist. Loose items and the
/// contents of other containers are deleted from the ship before it is written: ships don't carry
/// loot between rounds. Saving changes the live ship, so it is only done to a ship that is about to
/// leave the round.
/// </remarks>
public sealed partial class ShipSaveSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private DeviceLinkSystem _deviceLink = default!;
    [Dependency] private Shipyard.ShipRestrictionSystem _restrictions = default!;

    /// <summary>
    /// Currencies that never persist: uplink currencies would otherwise be banked between rounds.
    /// </summary>
    private static readonly HashSet<string> NonPersistentCurrencies = new(StringComparer.Ordinal)
    {
        "Telecrystal",
    };

    private EntityQuery<SecretStashComponent> _stashQuery;
    private EntityQuery<PersistOnShipSaveComponent> _persistQuery;
    private EntityQuery<TransformComponent> _xformQuery;
    private EntityQuery<MapGridComponent> _gridQuery;

    public override void Initialize()
    {
        base.Initialize();
        _stashQuery = GetEntityQuery<SecretStashComponent>();
        _persistQuery = GetEntityQuery<PersistOnShipSaveComponent>();
        _xformQuery = GetEntityQuery<TransformComponent>();
        _gridQuery = GetEntityQuery<MapGridComponent>();
    }

    /// <summary>
    /// Strips the ship down to what persists and writes it as YAML. The live ship is changed (loose items
    /// deleted), so call this only on a ship that is leaving the round.
    /// </summary>
    public bool TrySerializeShip(EntityUid grid, [NotNullWhen(true)] out string? yaml)
    {
        yaml = null;
        if (!_gridQuery.HasComp(grid))
            return false;

        try
        {
            _restrictions.EnforceStructures(grid);

            // Machines keep no more stored material than they're built with (generators their starting fuel).
            _restrictions.CapStoredMaterials(grid);
            PurgeTransientEntities(grid);
            CleanupBrokenDeviceLinks(grid);
            RemoveMindContainers(grid);
            RemoveExcludedEntities(grid);

            var options = SerializationOptions.Default with
            {
                // Never pull in entities from off the ship (players, observers, the station).
                MissingEntityBehaviour = MissingEntityBehaviour.Ignore,
                ErrorOnOrphan = false,
                LogAutoInclude = null,
            };

            // The grid's decal chunks are separate nullspace entities: save them along with it.
            var roots = new HashSet<EntityUid> { grid };
            if (TryComp<ChunkContainerComponent>(grid, out var chunks))
                roots.UnionWith(chunks.ChunkEntities);

            var (node, _) = _mapLoader.SerializeEntitiesRecursive(roots, options);
            ShipSaveYamlSanitizer.SanitizeShipSaveNode(node, _proto);
            yaml = ShipSaveYamlSanitizer.SanitizedMarkerComment + "\n" + WriteYaml(node);
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Saving ship {ToPrettyString(grid)} failed: {e}");
            return false;
        }
    }

    /// <summary>
    /// Parses a saved ship and makes it safe to load with today's content.
    /// </summary>
    public bool TryPrepareForLoad(string yaml, [NotNullWhen(true)] out MappingDataNode? node)
    {
        node = null;
        try
        {
            using var reader = new StringReader(yaml);
            var stream = new YamlStream();
            stream.Load(reader);
            if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode)
                return false;

            node = (MappingDataNode) stream.Documents[0].RootNode.ToDataNode();
            var dropped = ShipSaveYamlSanitizer.CleanForLoad(node, _proto, _factory);
            if (dropped > 0)
                Log.Info($"Dropped {dropped} saved entities whose prototypes no longer exist.");

            // Saved ships are always cleaned again, so rule changes apply to old saves too.
            ShipSaveYamlSanitizer.SanitizeShipSaveNode(node, _proto);
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Saved ship could not be read: {e}");
            node = null;
            return false;
        }
    }

    private static string WriteYaml(MappingDataNode node)
    {
        var document = new YamlDocument(node.ToYaml());
        using var writer = new StringWriter();
        var stream = new YamlStream { document };
        stream.Save(new YamlMappingFix(new Emitter(writer)), false);
        return writer.ToString();
    }

    #region Purge

    /// <summary>
    /// Deletes what doesn't persist: loose items and the contents of ordinary containers.
    /// </summary>
    private void PurgeTransientEntities(EntityUid grid)
    {
        var deletes = new List<EntityUid>();
        var processed = new HashSet<EntityUid>();

        // Stash roots and what they hide are kept.
        var stashQuery = EntityQueryEnumerator<SecretStashComponent, TransformComponent>();
        while (stashQuery.MoveNext(out var stash, out var stashComp, out var xform))
        {
            if (xform.GridUid != grid)
                continue;

            processed.Add(stash);
            if (stashComp.ItemContainer?.ContainedEntity is { } hidden && !IsNonPersistent(hidden))
                processed.Add(hidden);
        }

        var onGrid = new List<EntityUid>();
        var all = EntityQueryEnumerator<TransformComponent>();
        while (all.MoveNext(out var uid, out var xform))
        {
            if (uid != grid && xform.GridUid == grid)
                onGrid.Add(uid);
        }

        foreach (var uid in onGrid)
        {
            if (_stashQuery.HasComp(uid) || _persistQuery.HasComp(uid))
                processed.Add(uid);

            if (processed.Add(uid) && ShouldDelete(uid))
                deletes.Add(uid);
        }

        foreach (var uid in onGrid)
        {
            if (_stashQuery.HasComp(uid) || _persistQuery.HasComp(uid))
                continue;

            if (!TryComp<ContainerManagerComponent>(uid, out var manager))
                continue;

            foreach (var container in manager.Containers.Values)
            {
                CollectContainerContents(container.ContainedEntities, deletes, processed);
            }
        }

        foreach (var uid in deletes)
        {
            if (!Exists(uid))
                continue;

            try
            {
                Del(uid);
            }
            catch (Exception e)
            {
                Log.Warning($"Could not delete {uid} while saving a ship: {e.Message}");
            }
        }
    }

    private void CollectContainerContents(IReadOnlyList<EntityUid> contents, List<EntityUid> deletes, HashSet<EntityUid> processed)
    {
        for (var i = 0; i < contents.Count; i++)
        {
            var uid = contents[i];
            if (!Exists(uid) || !processed.Add(uid) || !ShouldDelete(uid))
                continue;

            var anchored = _xformQuery.TryComp(uid, out var xform) && xform.Anchored;
            if (!anchored && !HasComp<WallMountComponent>(uid))
                deletes.Add(uid);

            if (TryComp<ContainerManagerComponent>(uid, out var manager))
            {
                foreach (var container in manager.Containers.Values)
                {
                    CollectContainerContents(container.ContainedEntities, deletes, processed);
                }
            }
        }
    }

    /// <summary>
    /// Whether an entity is something that doesn't persist with the ship.
    /// </summary>
    private bool ShouldDelete(EntityUid uid)
    {
        if (!Exists(uid) || MetaData(uid).EntityLifeStage >= EntityLifeStage.Terminating)
            return false;

        if (IsNonPersistent(uid))
            return true;

        if (_stashQuery.HasComp(uid) || _persistQuery.HasComp(uid) || _gridQuery.HasComp(uid))
            return false;

        // Fixtures stay: wall mounts, levers, static things like sinks and drains, and solutions.
        if (HasComp<WallMountComponent>(uid)
            || HasComp<TwoWayLeverComponent>(uid)
            || HasComp<ContainedSolutionComponent>(uid)
            || HasComp<SolutionComponent>(uid))
        {
            return false;
        }

        if (TryComp<PhysicsComponent>(uid, out var physics) && physics.BodyType == BodyType.Static)
            return false;

        if (_xformQuery.TryComp(uid, out var xform) && xform.Anchored)
            return false;

        if (_container.IsEntityInContainer(uid) && IsInsideKeptContainer(uid))
            return false;

        return true;
    }

    /// <summary>
    /// Cash, restricted items, uplink currencies, used-up implanters and anything marked to never persist.
    /// </summary>
    private bool IsNonPersistent(EntityUid uid)
    {
        if (HasComp<ExcludeFromShipSaveComponent>(uid))
            return true;

        // Cash never carries over between rounds, not even hidden in a stash: it would skip the ATM deposit limit.
        if (HasComp<Content.Shared.Cargo.Components.CashComponent>(uid))
            return true;

        // Weapons, contraband, IDs, PDAs, headsets, objective items and the like never stay aboard.
        if (_restrictions.GetRestriction(uid) is not (Shipyard.ShipRestriction.None or Shipyard.ShipRestriction.StrongWall))
            return true;

        if (TryComp<CurrencyComponent>(uid, out var currency))
        {
            foreach (var id in currency.Price.Keys)
            {
                if (NonPersistentCurrencies.Contains(id))
                    return true;
            }
        }

        return TryComp<ImplanterComponent>(uid, out var implanter)
               && implanter.ImplantOnly
               && implanter.ImplanterSlot.ContainerSlot?.ContainedEntity is not { Valid: true };
    }

    /// <summary>
    /// Inside a stash, a persisting entity, a machine (its parts), a door (its electronics) or a light (its bulb).
    /// </summary>
    private bool IsInsideKeptContainer(EntityUid uid)
    {
        var current = uid;
        for (var depth = 0; depth < 64 && _container.TryGetContainingContainer(current, out var container); depth++)
        {
            var owner = container.Owner;
            if (!Exists(owner))
                return false;

            if (_stashQuery.HasComp(owner)
                || _persistQuery.HasComp(owner)
                || HasComp<MachineComponent>(owner)
                || HasComp<DoorComponent>(owner)
                || HasComp<PoweredLightComponent>(owner))
            {
                return true;
            }

            current = owner;
        }

        return false;
    }

    /// <summary>
    /// Links to entities that were just deleted would serialize as "invalid" keys and break the save.
    /// </summary>
    private void CleanupBrokenDeviceLinks(EntityUid grid)
    {
        var query = EntityQueryEnumerator<DeviceLinkSourceComponent, TransformComponent>();
        while (query.MoveNext(out var source, out var sourceComp, out var xform))
        {
            if (xform.GridUid != grid)
                continue;

            var broken = new List<EntityUid>();
            foreach (var sink in sourceComp.LinkedPorts.Keys)
            {
                if (!Exists(sink) || EntityManager.IsQueuedForDeletion(sink))
                    broken.Add(sink);
            }

            foreach (var sink in broken)
            {
                _deviceLink.RemoveSinkFromSource((source, (DeviceLinkSourceComponent?) sourceComp), (sink, null));
            }
        }
    }

    private void RemoveMindContainers(EntityUid grid)
    {
        var remove = new List<EntityUid>();
        var query = EntityQueryEnumerator<MindContainerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                remove.Add(uid);
        }

        foreach (var uid in remove)
        {
            RemComp<MindContainerComponent>(uid);
        }
    }

    private void RemoveExcludedEntities(EntityUid grid)
    {
        var remove = new List<EntityUid>();
        var query = EntityQueryEnumerator<ExcludeFromShipSaveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                remove.Add(uid);
        }

        foreach (var uid in remove)
        {
            Del(uid);
        }
    }

    #endregion
}
