using Content.Shared._Shitcode.Heretic.Components;
using Content.Shared._Shitcode.Heretic.Systems;
using Content.Shared.Heretic;
using Robust.Client.Graphics;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Shared.Map;

namespace Content.Client._Shitcode.Heretic;

public sealed partial class StarGazerSystem : SharedStarGazerSystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private IInputManager _input = default!;

    // Claw Command - the cursor used to be sent every rendered frame (144+ messages a second at high FPS).
    private static readonly TimeSpan SendInterval = TimeSpan.FromSeconds(1.0 / 30);
    private TimeSpan _nextSend;
    private MapCoordinates _lastSent = MapCoordinates.Nullspace;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (!Timing.IsFirstTimePredicted)
            return;

        if (!HasComp<StarGazeComponent>(_player.LocalEntity))
            return;

        var player = _player.LocalEntity.Value;

        MapCoordinates? mousePos = _eye.PixelToMap(_input.MouseScreenPosition);

        if (mousePos.Value.MapId == MapId.Nullspace)
            return;

        var now = Timing.RealTime;
        if (now < _nextSend
            || mousePos.Value.MapId == _lastSent.MapId
            && (mousePos.Value.Position - _lastSent.Position).LengthSquared() < 0.01f)
            return;

        _nextSend = now + SendInterval;
        _lastSent = mousePos.Value;
        RaisePredictiveEvent(new LaserBeamEndpointPositionEvent(GetNetEntity(player), mousePos.Value));
    }
}
