// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared._ClawCommand.ShipWeapons.Radar;
using Robust.Client.Graphics;

namespace Content.Client._ClawCommand.ShipWeapons.Radar;

/// <summary>
/// Draws ship-weapon shells, missiles and laser beams on the ordinary shuttle console radar,
/// so pilots see incoming fire, not just gunners.
/// </summary>
public static class ShipRadarBlips
{
    public static void Draw(
        DrawingHandleScreen handle,
        IEntityManager entMan,
        EntityUid? console,
        Matrix3x2 worldToView,
        Vector2 viewSize,
        float uiScale)
    {
        if (console is not { } radar || !entMan.EntityExists(radar))
            return;

        var blips = entMan.System<RadarBlipsSystem>();
        var transform = entMan.System<SharedTransformSystem>();
        blips.RequestBlips(radar);

        var bounds = new Box2(-8f, -8f, viewSize.X * uiScale + 8f, viewSize.Y * uiScale + 8f);

        foreach (var blip in blips.GetCurrentBlips())
        {
            var mapPosition = transform.ToMapCoordinates(blip.Position).Position;
            var view = Vector2.Transform(mapPosition, worldToView);
            if (!bounds.Contains(view))
                continue;

            var size = Math.Clamp((blip.Config.Bounds.Width + blip.Config.Bounds.Height) / 2f, 1.5f, 6f);
            var color = blip.Config.Color.WithAlpha(0.85f);
            switch (blip.Config.Shape)
            {
                case RadarBlipShape.Ring:
                    handle.DrawCircle(view, size, color, false);
                    break;
                case RadarBlipShape.Square:
                case RadarBlipShape.GridAlignedBox:
                    handle.DrawRect(new UIBox2(view - new Vector2(size, size), view + new Vector2(size, size)), color);
                    break;
                default:
                    handle.DrawCircle(view, size, color);
                    break;
            }
        }

        foreach (var line in blips.GetRawHitscanLines())
        {
            var start = line.Start;
            var end = line.End;
            if (line.Grid is { } netGrid && entMan.TryGetEntity(netGrid, out var grid) && entMan.EntityExists(grid))
            {
                var gridToWorld = transform.GetWorldMatrix(grid.Value);
                start = Vector2.Transform(start, gridToWorld);
                end = Vector2.Transform(end, gridToWorld);
            }

            handle.DrawLine(Vector2.Transform(start, worldToView), Vector2.Transform(end, worldToView), line.Color.WithAlpha(0.8f));
        }
    }
}
