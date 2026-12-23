// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - one reference image slot in the character editor: a preview, "Upload..." and "Remove".
/// </summary>
public sealed class ReferenceImageSlotTile : BoxContainer
{
    private readonly ReferenceImageFrame _frame;
    private readonly Button _upload;
    private readonly Button _remove;
    private readonly Label _caption;

    private readonly string _name;
    private readonly List<ReferenceImageViewerWindow> _viewers = new();

    public event Action? UploadPressed;
    public event Action? RemovePressed;

    public ReferenceImageSlotTile(string name)
    {
        _name = name;
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        SeparationOverride = 4;

        _frame = new ReferenceImageFrame
        {
            MinSize = new Vector2(120, 160),
            SetHeight = 160,
            HorizontalExpand = true,
            EmptyText = Loc.GetString("reference-image-empty"),
            ToolTip = Loc.GetString("character-details-image-tooltip"),
        };
        _frame.RefreshStatus();
        _frame.OnPressed += _ => OpenViewer();

        _upload = new Button
        {
            Text = Loc.GetString("reference-image-upload"),
            HorizontalExpand = true,
            StyleClasses = { StyleClass.ButtonOpenRight },
        };
        _upload.OnPressed += _ => UploadPressed?.Invoke();

        _remove = new Button
        {
            Text = Loc.GetString("reference-image-remove"),
            StyleClasses = { StyleClass.ButtonOpenLeft, StyleClass.Negative },
        };
        _remove.OnPressed += _ => RemovePressed?.Invoke();

        var buttons = new BoxContainer { Orientation = LayoutOrientation.Horizontal };
        buttons.AddChild(_upload);
        buttons.AddChild(_remove);

        _caption = new Label
        {
            Text = name,
            StyleClasses = { StyleClass.LabelSubText },
            HorizontalAlignment = HAlignment.Center,
        };

        AddChild(_frame);
        AddChild(buttons);
        AddChild(_caption);
    }

    /// <param name="hash">The stored image, or null for an empty slot.</param>
    /// <param name="busy">An upload/removal for this slot is in progress.</param>
    /// <param name="canUpload">The player may upload here right now.</param>
    public void SetState(string? hash, bool busy, bool canUpload)
    {
        _frame.SetHash(hash);
        _frame.EmptyText = Loc.GetString(busy ? "reference-image-uploading" : "reference-image-empty");
        _frame.RefreshStatus();

        _upload.Disabled = busy || !canUpload;
        _upload.Text = Loc.GetString(hash == null ? "reference-image-upload" : "reference-image-replace");
        _remove.Disabled = busy || string.IsNullOrEmpty(hash);
        _caption.Text = busy ? Loc.GetString("reference-image-working") : _name;
    }

    private void OpenViewer()
    {
        if (_frame.Texture is not { } texture || _frame.Hash is not { } hash)
            return;

        var clyde = IoCManager.Resolve<IClyde>();
        var ui = IoCManager.Resolve<IUserInterfaceManager>();
        var viewer = new ReferenceImageViewerWindow(hash, texture, _name, clyde.ScreenSize / ui.DefaultUIScale);
        viewer.OnClose += () => _viewers.Remove(viewer);
        _viewers.Add(viewer);
        viewer.OpenCentered();
    }

    // The editor closing (or this tile being replaced) takes the viewers opened from it along.
    protected override void ExitedTree()
    {
        base.ExitedTree();

        foreach (var viewer in _viewers.ToArray())
        {
            viewer.Close();
        }
    }
}
