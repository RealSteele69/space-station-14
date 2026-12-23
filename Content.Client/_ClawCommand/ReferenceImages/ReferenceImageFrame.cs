// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - shows one reference image inside a dark frame, letterboxed so any aspect ratio fits
/// without stretching. Fetches the image by hash and releases it again when it changes or is disposed.
/// Clickable when it has an image.
/// </summary>
/// <remarks>
/// <see cref="Plain"/> frames drop the dark fill and draw just the picture, for layouts that size the frame to the
/// picture's own shape (<see cref="ReferenceImageGallery"/>), so there are no letterbox bars.
/// </remarks>
public sealed class ReferenceImageFrame : ContainerButton
{
    private static readonly Color Background = Color.FromHex("#141418");
    private static readonly Color Border = Color.FromHex("#3b3d47");
    private static readonly Color BorderHover = Color.FromHex("#7c8296");

    private readonly ClientReferenceImageManager _images;
    private readonly StyleBoxFlat _style;
    private readonly TextureRect _picture;
    private readonly Label _status;

    private string? _hash;
    private bool _holding;
    private bool _loading;
    private bool _plain;
    private bool _hovered;

    /// <summary>
    /// Width over height of a picture that hasn't loaded yet (a typical portrait reference).
    /// </summary>
    public const float DefaultAspectRatio = 0.75f;

    /// <summary>
    /// Bumped whenever the current request becomes stale (hash changed, left the UI tree), so a late answer to an
    /// old request is released instead of shown.
    /// </summary>
    private int _generation;

    /// <summary>
    /// The texture currently shown, if any.
    /// </summary>
    public Texture? Texture => _picture.Texture;

    public string? Hash => _hash;

    /// <summary>
    /// Width over height of the picture, or <see cref="DefaultAspectRatio"/> until it has loaded.
    /// </summary>
    public float AspectRatio => _picture.Texture is { Height: > 0 } texture
        ? (float) texture.Width / texture.Height
        : DefaultAspectRatio;

    /// <summary>
    /// Raised when the picture appears or goes away, so a layout sized by it can update.
    /// </summary>
    public event Action? TextureChanged;

    /// <summary>
    /// Just the picture, edge to edge: no dark fill behind it and a border only on hover. Use where the frame is
    /// sized to the picture's own shape; elsewhere the picture would float in empty space.
    /// </summary>
    public bool Plain
    {
        get => _plain;
        set
        {
            _plain = value;
            _picture.Margin = value ? new Thickness(0) : new Thickness(4);
            ApplyStyle();
        }
    }

    /// <summary>
    /// Text shown when there is no image at all.
    /// </summary>
    public string EmptyText { get; set; } = string.Empty;

    public ReferenceImageFrame()
    {
        _images = IoCManager.Resolve<ClientReferenceImageManager>();

        _style = new StyleBoxFlat
        {
            BackgroundColor = Background,
            BorderColor = Border,
            BorderThickness = new Thickness(1),
        };

        var panel = new PanelContainer
        {
            PanelOverride = _style,
            HorizontalExpand = true,
            VerticalExpand = true,
        };

        _picture = new TextureRect
        {
            Stretch = TextureRect.StretchMode.KeepAspectCentered,
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(4),
            // Smooth scaling: these are photos/artwork, not pixel art.
            TextureScale = Vector2.One,
            // Never let the picture's own pixel size drive the layout: the frame decides the size and the
            // picture letterboxes inside it. Without this a 1024px image forces the frame to 1024px wide.
            CanShrink = true,
        };

        _status = new Label
        {
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = Color.FromHex("#8b8f9a"),
        };

        panel.AddChild(_picture);
        panel.AddChild(_status);
        AddChild(panel);

        UpdateStatus();
    }

    /// <summary>
    /// Shows the image with this hash, or nothing for null/empty.
    /// </summary>
    public void SetHash(string? hash)
    {
        hash = string.IsNullOrEmpty(hash) ? null : hash;
        if (hash == _hash)
            return;

        ReleaseCurrent();
        _hash = hash;

        // Only hold textures while actually shown; EnteredTree loads it otherwise.
        if (IsInsideTree)
            Load();
        else
            UpdateStatus();
    }

    private void Load()
    {
        if (_hash == null || _holding || _loading)
        {
            UpdateStatus();
            return;
        }

        var requested = _hash;
        var generation = ++_generation;
        _loading = true;
        UpdateStatus();
        _images.Acquire(requested, texture =>
        {
            // The frame moved on (other image, or closed) while the image was on its way.
            if (generation != _generation)
            {
                if (texture != null)
                    _images.Release(requested);
                return;
            }

            _holding = texture != null;
            _loading = false;
            _picture.Texture = texture;
            UpdateStatus();
            ApplyStyle();
            TextureChanged?.Invoke();
        });
    }

    protected override void EnteredTree()
    {
        base.EnteredTree();
        Load();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();
        ReleaseCurrent();
        UpdateStatus();
    }

    protected override void MouseEntered()
    {
        base.MouseEntered();
        _hovered = true;
        ApplyStyle();
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hovered = false;
        ApplyStyle();
    }

    private void ApplyStyle()
    {
        var hasPicture = _picture.Texture != null;

        // Plain frames keep the dark box only while there's no picture yet, so "loading" still has a place.
        _style.BackgroundColor = _plain && hasPicture ? Color.Transparent : Background;

        if (_hovered && hasPicture)
            _style.BorderColor = BorderHover;
        else
            _style.BorderColor = _plain && hasPicture ? Color.Transparent : Border;
    }

    private void UpdateStatus()
    {
        if (_hash == null)
            _status.Text = EmptyText;
        else if (_loading)
            _status.Text = Loc.GetString("reference-image-loading");
        else if (_picture.Texture == null)
            _status.Text = Loc.GetString("reference-image-unavailable");
        else
            _status.Text = string.Empty;

        _status.Visible = _status.Text != string.Empty;
        _picture.Visible = _picture.Texture != null;
        Disabled = _picture.Texture == null;
        DefaultCursorShape = _picture.Texture != null ? CursorShape.Hand : CursorShape.Arrow;
    }

    /// <summary>
    /// Re-reads <see cref="EmptyText"/> after it changes.
    /// </summary>
    public void RefreshStatus()
    {
        UpdateStatus();
    }

    private void ReleaseCurrent()
    {
        if (_hash != null && _holding)
            _images.Release(_hash);

        var had = _picture.Texture != null;
        _generation++;
        _holding = false;
        _loading = false;
        _picture.Texture = null;
        ApplyStyle();
        if (had)
            TextureChanged?.Invoke();
    }
}
