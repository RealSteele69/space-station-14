using Content.Shared._ClawCommand.Info;
using Robust.Shared.Network;


namespace Content.Client._ClawCommand.Info;


public sealed partial class NsfwDisclaimerSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;

    private NsfwDisclaimerWindow? _window;

    public override void Initialize()
    {
        SubscribeNetworkEvent<ShowNsfwPopupDisclaimerMessage>(OnShowPopup);
        _net.Disconnect += OnDisconnect;
    }

    // Claw Command - a named handler removed on shutdown: client systems are rebuilt on every connect, and the
    // lambda kept every old system (and its window) alive on the net manager.
    public override void Shutdown()
    {
        base.Shutdown();
        _net.Disconnect -= OnDisconnect;
    }

    private void OnDisconnect(object? sender, NetDisconnectedArgs args)
    {
        _window?.Close();
    }

    private void OnShowPopup(ShowNsfwPopupDisclaimerMessage message)
    {
        _window?.Close();

        _window = new();
        _window.OpenCentered();
        _window.OnClose += () => _window = null;
    }
}
