using Content.Shared._ClawCommand.ForceParent;
using Content.Shared._ClawCommand.ShipRepair.Components;
using Content.Shared.Charges.Systems;
using Content.Shared.DoAfter;
using Content.Shared.Popups;
using Content.Shared.Whitelist;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using System.Diagnostics.CodeAnalysis;

namespace Content.Shared._ClawCommand.ShipRepair;

public abstract partial class SharedShipRepairSystem : EntitySystem
{
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;
    [Dependency] private ForceParentSystem _parent = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private INetManager _net = default!; // .IsServer is kind of a crime but needed to not dupe code
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedChargesSystem _charges = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    public override void Initialize()
    {
        base.Initialize();

        InitTool();
    }

    /// <summary>
    /// Generate snapshot of grid repair data and store on grid.
    /// </summary>
    public void GenerateRepairData(EntityUid gridUid)
    {
        if (!TryComp<MapGridComponent>(gridUid, out var grid))
            return;

        var repairData = EnsureComp<ShipRepairDataComponent>(gridUid);
        repairData.Chunks.Clear();
        repairData.EntityPalette.Clear();

        var chunkSize = repairData.ChunkSize;

        // tile snapshot
        var tiles = _map.GetAllTilesEnumerator(gridUid, grid);
        while (tiles.MoveNext(out var mTileRef))
        {
            if (mTileRef == null)
                continue;
            var tileRef = mTileRef.Value;

            var gridIndices = tileRef.GridIndices;
            var chunk = GetCreateChunk(repairData, gridIndices);

            var rel = GetRelativeIndices(gridIndices, chunkSize);
            chunk.Tiles[rel.X + rel.Y * chunkSize] = tileRef.Tile.TypeId;
        }

        // entities snapshot: everything anchored directly on the grid that the repair tool knows how to rebuild
        var children = Transform(gridUid).ChildEnumerator;
        while (children.MoveNext(out var child))
        {
            if (TerminatingOrDeleted(child))
                continue;

            var childXform = Transform(child);
            if (!childXform.Anchored)
                continue;

            var query = new ShipRepairStoreQueryEvent(true);
            RaiseLocalEvent(child, ref query);
            if (!query.Repairable)
                continue;

            EntProtoId? maybeProtoId = null;
            if (TryComp<ShipRepairableComponent>(child, out var repairable))
                maybeProtoId = repairable.RepairTo;

            if (maybeProtoId == null)
            {
                var meta = MetaData(child);
                if (meta.EntityPrototype == null)
                    continue;

                maybeProtoId = new EntProtoId(meta.EntityPrototype.ID);
            }

            var protoId = maybeProtoId.Value;
            if (!_proto.TryIndex(protoId, out var proto) || !TryGetRepairInfo(proto, out _, out _))
                continue;

            var paletteIndex = repairData.EntityPalette.IndexOf(protoId);
            if (paletteIndex == -1)
            {
                repairData.EntityPalette.Add(protoId);
                paletteIndex = repairData.EntityPalette.Count - 1;
            }

            var localPos = childXform.LocalPosition;
            var gridIndices = _map.LocalToTile(gridUid, grid, childXform.Coordinates);
            var chunk = GetCreateChunk(repairData, gridIndices);
            chunk.Entities[chunk.NextUid++] = new ShipRepairEntitySpecifier
            {
                ProtoIndex = paletteIndex,
                OriginalEntity = GetNetEntity(child),
                Rotation = childXform.LocalRotation,
                LocalPosition = localPos
            };
        }

        Dirty(gridUid, repairData);
    }

    /// <summary>
    /// Ship structure the repair tool rebuilds even without a ShipRepairable component: component name,
    /// repair time in seconds and charge cost. Machines and consoles are deliberately absent: those have to
    /// be rebuilt by hand.
    /// </summary>
    private static readonly (string Component, float Time, int Cost)[] DefaultRepairables =
    {
        ("Door", 4f, 6),
        ("Firelock", 3f, 4),
        ("Airtight", 3f, 4), // walls and windows
        ("Grille", 1.5f, 2),
        ("PoweredLight", 1f, 1),
        ("Strap", 2f, 2), // chairs and beds
        ("Climbable", 2f, 2), // tables, railings
    };

    /// <summary>
    /// Whether the tool can rebuild this prototype, and how long and how many charges it takes.
    /// </summary>
    public bool TryGetRepairInfo(EntityPrototype proto, out float time, out int cost)
    {
        if (proto.TryGetComponent<ShipRepairableComponent>(out var repairable, Factory))
        {
            time = repairable.RepairTime;
            cost = repairable.RepairCost;
            return true;
        }

        foreach (var (component, defaultTime, defaultCost) in DefaultRepairables)
        {
            if (!proto.Components.ContainsKey(component))
                continue;

            time = defaultTime;
            cost = defaultCost;
            return true;
        }

        time = 0f;
        cost = 0;
        return false;
    }

    public bool TryRepairTileTile(Entity<ShipRepairDataComponent> grid, Vector2i indices)
    {
        if (!TryGetChunk(grid.Comp, indices, out var chunk) || !TryComp<MapGridComponent>(grid, out var gridComp))
            return false;

        var relative = GetRelativeIndices(indices, grid.Comp.ChunkSize);
        var idx = relative.X + relative.Y * grid.Comp.ChunkSize;

        var tileToPlace = chunk.Tiles[idx];
        if (tileToPlace != Tile.Empty.TypeId)
            _map.SetTile(grid, gridComp, indices, new Tile(tileToPlace));
        return true;
    }

    protected Vector2i GetRepairChunkIndices(Vector2i gridIndices, int chunkSize)
    {
        var xCoord = gridIndices.X < 0 ? 1 - chunkSize + gridIndices.X : gridIndices.X;
        var yCoord = gridIndices.Y < 0 ? 1 - chunkSize + gridIndices.Y : gridIndices.Y;
        var x = xCoord / chunkSize;
        var y = yCoord / chunkSize;
        return new Vector2i(x, y);
    }

    protected Vector2i GetRelativeIndices(Vector2i gridIndices, int chunkSize)
    {
        var x = MathHelper.Mod(gridIndices.X, chunkSize);
        var y = MathHelper.Mod(gridIndices.Y, chunkSize);
        return new Vector2i(x, y);
    }

    protected ShipRepairChunk GetCreateChunk(ShipRepairDataComponent data, Vector2i gridIndices)
    {
        var chunkSize = data.ChunkSize;
        var chunkIndices = GetRepairChunkIndices(gridIndices, chunkSize);

        if (!data.Chunks.TryGetValue(chunkIndices, out var chunk))
        {
            chunk = new ShipRepairChunk
            {
                Tiles = new int[chunkSize * chunkSize]
            };
            Array.Fill<int>(chunk.Tiles, Tile.Empty.TypeId);
            data.Chunks[chunkIndices] = chunk;
        }

        return chunk;
    }

    protected bool TryGetChunk(ShipRepairDataComponent data, Vector2i gridIndices, [NotNullWhen(true)] out ShipRepairChunk? chunk)
    {
        var chunkSize = data.ChunkSize;
        var chunkIndices = GetRepairChunkIndices(gridIndices, chunkSize);
        return data.Chunks.TryGetValue(chunkIndices, out chunk);
    }
}
