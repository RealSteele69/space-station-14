// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.Intimacy;

namespace Content.Client._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - client half of the intimacy panel. The heart button comes from the shared system. Each partner
///     the player opens the panel on is its own <see cref="IntimacyBoundUserInterface"/>; this keeps one
///     <see cref="IntimacyWindow"/> for all of them, so a group is one window with a portrait per partner.
/// </summary>
public sealed partial class IntimacySystem : SharedIntimacySystem
{
    private IntimacyWindow? _window;
    private readonly Dictionary<EntityUid, IntimacyBoundUserInterface> _panels = new();

    public override void Shutdown()
    {
        base.Shutdown();
        CloseWindow();
        _panels.Clear();
    }

    internal void Attach(IntimacyBoundUserInterface panel)
    {
        _panels[panel.Owner] = panel;
        EnsureWindow().AddPartner(panel.Owner);
    }

    internal void Detach(IntimacyBoundUserInterface panel)
    {
        if (!_panels.TryGetValue(panel.Owner, out var current) || current != panel)
            return;

        _panels.Remove(panel.Owner);
        _window?.RemovePartner(panel.Owner);

        if (_panels.Count == 0)
            CloseWindow();
    }

    internal void ReceiveState(EntityUid partner, IntimacyUiState state)
    {
        _window?.UpdateState(partner, state);
    }

    internal void ReceiveLog(string text)
    {
        _window?.AddLog(text);
    }

    private IntimacyWindow EnsureWindow()
    {
        if (_window != null)
            return _window;

        var window = new IntimacyWindow();
        window.OnSend += Send;
        window.OnSendGroup += SendGroup;
        window.OnClosePartner += ClosePartner;
        window.OnClose += OnWindowClosed;
        _window = window;
        window.OpenCentered();
        return window;
    }

    private void CloseWindow()
    {
        if (_window is not { } window)
            return;

        _window = null;
        window.OnClose -= OnWindowClosed;
        window.Close();
    }

    /// <summary>
    ///     The player closed the window: that ends things with everyone in it.
    /// </summary>
    private void OnWindowClosed()
    {
        _window = null;
        foreach (var panel in _panels.Values.ToArray())
        {
            panel.Close();
        }
    }

    private void Send(EntityUid partner, BoundUserInterfaceMessage message)
    {
        if (_panels.TryGetValue(partner, out var panel))
            panel.SendMessage(message);
    }

    /// <summary>
    ///     Group messages go through any of the panels: the server works out the group from the player.
    /// </summary>
    private void SendGroup(BoundUserInterfaceMessage message)
    {
        foreach (var panel in _panels.Values)
        {
            panel.SendMessage(message);
            return;
        }
    }

    private void ClosePartner(EntityUid partner)
    {
        if (_panels.TryGetValue(partner, out var panel))
            panel.Close();
    }
}
