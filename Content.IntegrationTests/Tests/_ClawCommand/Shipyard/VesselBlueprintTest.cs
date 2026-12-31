#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Robust.Shared.Containers;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand.Shipyard;

/// <summary>
/// Claw Command - the ships a shipyard sells are civilian blueprints: nothing in them, or in what their lockers
/// and crates fill with, may be armament, a wall stronger than reinforced, or anything a player ship can't keep.
/// </summary>
[TestFixture]
public sealed class VesselBlueprintTest : GameTest
{
    public override PoolSettings PoolSettings => PsDisconnected;

    /// <summary>
    /// Every shop blueprint at once, on one server: loading 130-odd ships one test each takes far longer.
    /// </summary>
    [Test]
    public async Task BlueprintsAreCivilian()
    {
        var server = Pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var entMan = server.ResolveDependency<IEntityManager>();
        var mapLoader = entMan.System<MapLoaderSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();
        var restrictions = entMan.System<ShipRestrictionSystem>();

        var problems = new List<string>();
        await server.WaitPost(() =>
        {
            foreach (var vessel in protoMan.EnumeratePrototypes<VesselPrototype>())
            {
                if (vessel.Abstract)
                    continue;

                // Not initialised: exactly what the blueprint holds, before any locker fills itself.
                mapSystem.CreateMap(out var mapId, runMapInit: false);
                if (!mapLoader.TryLoadGrid(mapId, vessel.ShuttlePath, out var grid))
                {
                    problems.Add($"{vessel.ID}: {vessel.ShuttlePath} did not load");
                    mapSystem.DeleteMap(mapId);
                    continue;
                }

                var found = new SortedSet<string>();
                foreach (var (_, proto) in BlueprintEntities(entMan, grid.Value.Owner))
                {
                    if (restrictions.BlueprintReplacement(proto) is not { } replacement || replacement.Id != proto.ID)
                        found.Add($"{proto.ID} ({restrictions.GetRestriction(proto)}, fill: {restrictions.FirstRestrictedContent(proto) ?? "-"})");
                }

                if (found.Count > 0)
                    problems.Add($"{vessel.ID} ({vessel.ShuttlePath}): {string.Join("; ", found)}");

                mapSystem.DeleteMap(mapId);
            }
        });

        foreach (var problem in problems)
        {
            TestContext.Out.WriteLine($"BLUEPRINTPROBLEM {problem}");
        }

        Assert.That(problems, Is.Empty, $"{problems.Count} shop blueprints hold restricted things; see BLUEPRINTPROBLEM lines");
    }

    /// <summary>
    /// Every tile of every shop ship is drawn: its variant exists in its definition and it has a texture. Anything
    /// else shows up in game as the magenta and black error square.
    /// </summary>
    [Test]
    public async Task ShipTilesAreDrawable()
    {
        var server = Pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var entMan = server.ResolveDependency<IEntityManager>();
        var tileMan = server.ResolveDependency<Robust.Shared.Map.ITileDefinitionManager>();
        var mapLoader = entMan.System<MapLoaderSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();

        var problems = new List<string>();
        await server.WaitPost(() =>
        {
            foreach (var vessel in protoMan.EnumeratePrototypes<VesselPrototype>())
            {
                if (vessel.Abstract)
                    continue;

                mapSystem.CreateMap(out var mapId, runMapInit: false);
                if (!mapLoader.TryLoadGrid(mapId, vessel.ShuttlePath, out var grid))
                {
                    problems.Add($"{vessel.ID}: {vessel.ShuttlePath} did not load");
                    mapSystem.DeleteMap(mapId);
                    continue;
                }

                var bad = new SortedSet<string>();
                foreach (var tileRef in mapSystem.GetAllTiles(grid.Value.Owner, grid.Value.Comp))
                {
                    if (tileRef.Tile.IsEmpty)
                        continue;

                    var def = (Content.Shared.Maps.ContentTileDefinition) tileMan[tileRef.Tile.TypeId];
                    if (tileRef.Tile.Variant >= def.Variants)
                        bad.Add($"{def.ID} variant {tileRef.Tile.Variant} of {def.Variants}");
                    else if (def.Sprite == null)
                        bad.Add($"{def.ID} has no sprite");
                }

                if (bad.Count > 0)
                    problems.Add($"{vessel.ID} ({vessel.ShuttlePath}): {string.Join("; ", bad)}");

                mapSystem.DeleteMap(mapId);
            }
        });

        foreach (var problem in problems)
        {
            TestContext.Out.WriteLine($"TILEPROBLEM {problem}");
        }

        Assert.That(problems, Is.Empty, $"{problems.Count} ships have tiles that would draw as error squares; see TILEPROBLEM lines");
    }

    /// <summary>
    /// Not a check: rewrites the blueprints so <see cref="BlueprintsAreCivilian"/> passes. Restricted things are
    /// removed, stronger walls become reinforced walls, and lockers or crates that could fill with restricted
    /// things become their plain parent. Run by hand with CLAW_BLUEPRINT_OUT set to the folder to write into
    /// (the Resources folder of the checkout); only blueprints that change are written.
    /// </summary>
    [Test]
    [Explicit]
    public async Task CleanBlueprints()
    {
        var outRoot = System.Environment.GetEnvironmentVariable("CLAW_BLUEPRINT_OUT");
        if (string.IsNullOrEmpty(outRoot))
            Assert.Ignore("CLAW_BLUEPRINT_OUT not set");

        var server = Pair.Server;
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var entMan = server.ResolveDependency<IEntityManager>();
        var mapLoader = entMan.System<MapLoaderSystem>();
        var mapSystem = entMan.System<SharedMapSystem>();
        var xformSys = entMan.System<SharedTransformSystem>();
        var containers = entMan.System<SharedContainerSystem>();
        var restrictions = entMan.System<ShipRestrictionSystem>();

        var paths = protoMan.EnumeratePrototypes<VesselPrototype>()
            .Where(v => !v.Abstract)
            .Select(v => v.ShuttlePath)
            .Distinct()
            .ToList();

        await server.WaitPost(() =>
        {
            foreach (var path in paths)
            {
                mapSystem.CreateMap(out var mapId, runMapInit: false);
                if (!mapLoader.TryLoadGrid(mapId, path, out var loaded))
                {
                    TestContext.Out.WriteLine($"BLUEPRINT {path}: did not load");
                    continue;
                }

                var grid = loaded.Value.Owner;
                var removed = 0;
                var replaced = 0;
                foreach (var (uid, proto) in BlueprintEntities(entMan, grid).ToList())
                {
                    if (!entMan.EntityExists(uid))
                        continue;

                    var replacement = restrictions.BlueprintReplacement(proto);
                    if (replacement?.Id == proto.ID)
                        continue;

                    if (replacement == null)
                    {
                        entMan.DeleteEntity(uid);
                        removed++;
                        continue;
                    }

                    var xform = entMan.GetComponent<TransformComponent>(uid);
                    var rotation = xform.LocalRotation;
                    EntityUid swapped;
                    if (containers.TryGetContainingContainer((uid, null, null), out var container))
                    {
                        containers.Remove(uid, container, force: true);
                        swapped = entMan.SpawnEntity(replacement, MapCoordinates.Nullspace);
                        containers.Insert(swapped, container, force: true);
                    }
                    else
                    {
                        var coords = xform.Coordinates;
                        swapped = entMan.SpawnEntity(replacement, coords);
                        xformSys.SetLocalRotation(swapped, rotation);
                    }

                    // Keep the name a mapper gave it.
                    var oldMeta = entMan.GetComponent<MetaDataComponent>(uid);
                    if (oldMeta.EntityName != proto.Name)
                        entMan.System<MetaDataSystem>().SetEntityName(swapped, oldMeta.EntityName);

                    entMan.DeleteEntity(uid);
                    replaced++;
                }

                if (removed + replaced > 0)
                {
                    var target = Path.Combine(outRoot, path.ToRelativePath().ToString());
                    Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                    using (var writer = new StreamWriter(target))
                    {
                        Assert.That(mapLoader.TrySaveGrid(grid, writer), $"{path} did not save");
                    }

                    TestContext.Out.WriteLine($"BLUEPRINT {path}: removed {removed}, replaced {replaced}");
                }

                mapSystem.DeleteMap(mapId);
            }
        });
    }

    /// <summary>
    /// Everything on a blueprint's grid with its prototype, contained things included.
    /// </summary>
    private static IEnumerable<(EntityUid Uid, EntityPrototype Proto)> BlueprintEntities(IEntityManager entMan, EntityUid grid)
    {
        var query = entMan.AllEntityQueryEnumerator<MetaDataComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var meta, out var xform))
        {
            if (uid == grid || xform.GridUid != grid || meta.EntityPrototype is not { } proto)
                continue;

            yield return (uid, proto);
        }
    }
}
