using Content.Server._ClawCommand.ShipWeapons.FireControl;
using Content.Shared._ClawCommand.ShipWeapons.Radar;
using Content.Shared.Weapons.Hitscan.Events;
using Content.Shared.Weapons.Ranged.Events;
using Robust.Server.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Timing;
using Content.Shared.Weapons.Ranged;
using System.Numerics;

namespace Content.Server._ClawCommand.ShipWeapons.Radar;

/// <summary>
/// Tracks transient hitscan radar signatures and shares them with clients.
/// </summary>
public sealed partial class HitscanRadarSystem : EntitySystem
{
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private IGameTiming _timing = default!;

    private readonly Dictionary<HitscanNetData, TimeSpan> _activeHitscans = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<HitscanRadarSignatureComponent, HitscanRaycastFiredEvent>(OnSignatureHitscanFired);
    }

    /// <summary>
    /// A beam with a radar signature was fired: draw it on radars for a moment, from the gun to what it hit.
    /// Ship guns can set their own colour, thickness and lifetime with <see cref="HitscanRadarComponent"/>.
    /// </summary>
    private void OnSignatureHitscanFired(Entity<HitscanRadarSignatureComponent> ent, ref HitscanRaycastFiredEvent args)
    {
        var gun = args.Data.Gun;
        if (!TryComp(gun, out TransformComponent? gunXform) || !gunXform.MapUid.HasValue)
            return;

        var startPos = _transform.GetMapCoordinates(gun).Position;

        Vector2 endPos;
        if (args.Data.HitEntity is { } hit && Exists(hit))
        {
            endPos = _transform.GetMapCoordinates(hit).Position;
        }
        else
        {
            const float maxLength = 300f;
            var direction = args.Data.ShotDirection.LengthSquared() > 0f
                ? Vector2.Normalize(args.Data.ShotDirection)
                : _transform.GetWorldRotation(gun).ToWorldVec();
            endPos = startPos + direction * maxLength;
        }

        var color = ent.Comp.RadarColor ?? Color.Red;
        var thickness = 2f;
        var lifeTime = ent.Comp.LifeTime > 0f ? ent.Comp.LifeTime : 0.5f;

        if (TryComp<HitscanRadarComponent>(gun, out var gunRadar))
        {
            color = gunRadar.RadarColor;
            thickness = gunRadar.LineThickness;
            lifeTime = gunRadar.LifeTime;
        }

        if (!TryCreateHitscanData(startPos, endPos, gunXform.GridUid, thickness, color, out var hitscan))
            return;

        QueueHitscan(hitscan, TimeSpan.FromSeconds(lifeTime));
    }

    public void CopyVisibleHitscans(List<Vector2> sourcePositions, float radarRange, List<HitscanNetData> destination)
    {
        var radarRangeSq = radarRange * radarRange;

        foreach (var hitscan in _activeHitscans.Keys)
        {
            if (IsHitscanVisible(hitscan, sourcePositions, radarRangeSq))
                destination.Add(hitscan);
        }
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_activeHitscans.Count == 0)
            return;

        var currentTime = _timing.CurTime;
        List<HitscanNetData>? expiredHitscans = null;

        foreach (var (hitscan, deleteTime) in _activeHitscans)
        {
            if (currentTime < deleteTime)
                continue;

            expiredHitscans ??= new List<HitscanNetData>();
            expiredHitscans.Add(hitscan);
        }

        if (expiredHitscans == null)
            return;

        foreach (var hitscan in expiredHitscans)
        {
            _activeHitscans.Remove(hitscan);
        }
    }

    private void QueueHitscan(HitscanNetData hitscan, TimeSpan lifeTime)
    {
        _activeHitscans[hitscan] = _timing.CurTime + lifeTime;
    }

    private bool IsHitscanVisible(HitscanNetData hitscan, List<Vector2> sourcePositions, float radarRangeSq)
    {
        if (hitscan.Grid == null)
        {
            return IsSegmentNearAnySource(hitscan.Start, hitscan.End, sourcePositions, radarRangeSq);
        }

        if (!TryGetEntity(hitscan.Grid, out var gridEntity))
            return false;

        var worldPos = _transform.GetWorldPosition(gridEntity.Value);
        var gridRot = _transform.GetWorldRotation(gridEntity.Value);
        var worldStart = worldPos + gridRot.RotateVec(hitscan.Start);
        var worldEnd = worldPos + gridRot.RotateVec(hitscan.End);

        return IsSegmentNearAnySource(worldStart, worldEnd, sourcePositions, radarRangeSq);
    }

    // Check the full line segment, not just endpoints, so crossing beams stay visible.
    private static bool IsSegmentNearAnySource(Vector2 start, Vector2 end, List<Vector2> sourcePositions, float radarRangeSq)
    {
        foreach (var sourcePosition in sourcePositions)
        {
            if (DistanceSquaredToSegment(sourcePosition, start, end) <= radarRangeSq)
                return true;
        }

        return false;
    }

    private static float DistanceSquaredToSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared();

        if (lengthSquared <= float.Epsilon)
            return Vector2.DistanceSquared(point, start);

        var t = Vector2.Dot(point - start, segment) / lengthSquared;
        t = Math.Clamp(t, 0f, 1f);
        var closestPoint = start + segment * t;
        return Vector2.DistanceSquared(point, closestPoint);
    }

    private bool TryCreateHitscanData(Vector2 startPos, Vector2 endPos, EntityUid? originGrid, float thickness, Color color, out HitscanNetData hitscan)
    {
        if (originGrid != null && originGrid.Value.IsValid())
        {
            var gridMatrix = _transform.GetWorldMatrix(originGrid.Value);
            Matrix3x2.Invert(gridMatrix, out var invGridMatrix);

            var localStart = Vector2.Transform(startPos, invGridMatrix);
            var localEnd = Vector2.Transform(endPos, invGridMatrix);
            hitscan = new HitscanNetData(GetNetEntity(originGrid.Value), localStart, localEnd, thickness, color);
            return true;
        }

        hitscan = new HitscanNetData(null, startPos, endPos, thickness, color);
        return true;
    }
}
