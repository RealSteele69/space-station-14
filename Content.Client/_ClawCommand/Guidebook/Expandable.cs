// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using Content.Client.Guidebook.Richtext;
using JetBrains.Annotations;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ClawCommand.Guidebook;

/// <summary>
/// A guidebook section that starts folded: a heading button that shows or hides everything inside it.
/// <code>
/// &lt;Expandable Title="Weapons"&gt; ...contents... &lt;/Expandable&gt;
/// </code>
/// Add <c>Expanded="true"</c> to start it open.
/// </summary>
[UsedImplicitly]
public sealed class Expandable : BoxContainer, IDocumentTag
{
    private readonly Button _header = new();
    private string _title = string.Empty;
    private bool _expanded;

    public bool TryParseTag(Dictionary<string, string> args, [NotNullWhen(true)] out Control? control)
    {
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        Margin = new Thickness(0, 2);

        _title = args.TryGetValue("Title", out var title) ? title : string.Empty;
        _expanded = args.TryGetValue("Expanded", out var expanded) && bool.TryParse(expanded, out var open) && open;

        _header.HorizontalExpand = true;
        _header.ClipText = false;
        _header.Label.HorizontalAlignment = HAlignment.Left;
        _header.OnPressed += _ => SetExpanded(!_expanded);
        AddChild(_header);
        UpdateHeader();

        control = this;
        return true;
    }

    protected override void ChildAdded(Control newChild)
    {
        base.ChildAdded(newChild);

        if (newChild == _header)
            return;

        newChild.Visible = _expanded;
        newChild.Margin = new Thickness(12, newChild.Margin.Top, newChild.Margin.Right, newChild.Margin.Bottom);
    }

    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        foreach (var child in Children)
        {
            if (child != _header)
                child.Visible = expanded;
        }

        UpdateHeader();
    }

    private void UpdateHeader()
    {
        _header.Text = _expanded ? $"[-]  {_title}" : $"[+]  {_title}";
    }
}
