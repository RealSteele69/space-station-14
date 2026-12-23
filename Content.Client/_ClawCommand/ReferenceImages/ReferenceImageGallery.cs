// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Client.UserInterface;

namespace Content.Client._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - lays reference images out side by side like a photo strip: all at one height, each exactly as
/// wide as its own aspect ratio needs, centred. No frame is wider than its picture, so there are no letterbox bars.
/// </summary>
/// <remarks>
/// The row is never taller than <see cref="MaxRowHeight"/> and shrinks (keeping every picture's shape) when the
/// pictures wouldn't fit next to each other at that height. Pictures that are still loading count as portraits
/// (<see cref="ReferenceImageFrame.DefaultAspectRatio"/>) and the row re-flows once they arrive.
/// </remarks>
public sealed class ReferenceImageGallery : Control
{
    private float _maxRowHeight = 260f;

    /// <summary>
    /// Tallest the row may get, in UI units.
    /// </summary>
    public float MaxRowHeight
    {
        get => _maxRowHeight;
        set
        {
            if (MathF.Abs(_maxRowHeight - value) < 0.5f)
                return;

            _maxRowHeight = value;
            InvalidateMeasure();
        }
    }

    /// <summary>
    /// Gap between pictures.
    /// </summary>
    public float Spacing { get; set; } = 10f;

    protected override void ChildAdded(Control newChild)
    {
        base.ChildAdded(newChild);
        if (newChild is ReferenceImageFrame frame)
            frame.TextureChanged += InvalidateMeasure;
    }

    protected override void ChildRemoved(Control child)
    {
        base.ChildRemoved(child);
        if (child is ReferenceImageFrame frame)
            frame.TextureChanged -= InvalidateMeasure;
    }

    private static float AspectOf(Control child)
    {
        return child is ReferenceImageFrame frame ? frame.AspectRatio : ReferenceImageFrame.DefaultAspectRatio;
    }

    /// <summary>
    /// The row height that fits every visible picture next to each other within <paramref name="width"/>.
    /// </summary>
    private float RowHeight(float width)
    {
        var totalAspect = 0f;
        var count = 0;
        foreach (var child in Children)
        {
            if (!child.Visible)
                continue;

            totalAspect += AspectOf(child);
            count++;
        }

        if (count == 0)
            return 0f;

        var height = _maxRowHeight;
        if (float.IsFinite(width) && totalAspect > 0f)
        {
            var room = MathF.Max(0f, width - Spacing * (count - 1));
            height = MathF.Min(height, room / totalAspect);
        }

        return MathF.Max(0f, height);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        var height = RowHeight(availableSize.X);
        var width = 0f;
        var count = 0;

        foreach (var child in Children)
        {
            if (!child.Visible)
                continue;

            var childWidth = height * AspectOf(child);
            child.Measure(new Vector2(childWidth, height));
            width += childWidth;
            count++;
        }

        if (count > 1)
            width += Spacing * (count - 1);

        return new Vector2(width, height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        var height = RowHeight(finalSize.X);

        var total = 0f;
        var count = 0;
        foreach (var child in Children)
        {
            if (!child.Visible)
                continue;

            total += height * AspectOf(child);
            count++;
        }

        if (count > 1)
            total += Spacing * (count - 1);

        var x = MathF.Max(0f, (finalSize.X - total) / 2f);
        foreach (var child in Children)
        {
            if (!child.Visible)
                continue;

            var childWidth = height * AspectOf(child);
            child.Arrange(UIBox2.FromDimensions(new Vector2(x, 0f), new Vector2(childWidth, height)));
            x += childWidth + Spacing;
        }

        return finalSize;
    }
}
