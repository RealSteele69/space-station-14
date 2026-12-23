// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Network;

namespace Content.Shared._ClawCommand.Paint;

/// <summary>
/// Claw Command - applies and removes <see cref="ColorPaintedComponent"/> tints.
/// </summary>
public sealed partial class ColorPaintSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PaintOnInitComponent, MapInitEvent>(OnPaintOnInit);
    }

    private void OnPaintOnInit(Entity<PaintOnInitComponent> ent, ref MapInitEvent args)
    {
        // Server-authoritative: the client gets the component state.
        if (_net.IsClient)
            return;

        Paint(ent.Owner, ent.Comp.Color);
    }

    /// <summary>
    /// Tints <paramref name="target"/> with <paramref name="color"/>.
    /// </summary>
    public void Paint(EntityUid target, Color color)
    {
        var hadPaint = TryComp<ColorPaintedComponent>(target, out var paint);
        Color? oldColor = hadPaint ? paint!.Color : null;

        paint = EnsureComp<ColorPaintedComponent>(target);
        paint.Color = color;
        Dirty(target, paint);

        EnsureComp<AppearanceComponent>(target);
        _appearance.SetData(target, ColorPaintVisuals.Painted, true);

        var ev = new ColorPaintChangedEvent(oldColor, color);
        RaiseLocalEvent(target, ref ev);
    }

    /// <summary>
    /// Removes the tint, if any.
    /// </summary>
    public void ClearPaint(EntityUid target)
    {
        if (!TryComp<ColorPaintedComponent>(target, out var paint))
            return;

        var ev = new ColorPaintChangedEvent(paint.Color, null);
        _appearance.RemoveData(target, ColorPaintVisuals.Painted);
        RemComp<ColorPaintedComponent>(target);
        RaiseLocalEvent(target, ref ev);
    }

    public Color? GetColor(EntityUid target)
    {
        return TryComp<ColorPaintedComponent>(target, out var paint) ? paint.Color : null;
    }
}
