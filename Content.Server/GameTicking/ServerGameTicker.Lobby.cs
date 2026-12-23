using System.Linq;
using Content.Shared.GameTicking;
using Robust.Shared.Network;
using Robust.Shared.Player;
using System.Text;
using Content.Shared.Station.Components;
using Content.Shared.AlertLevel;
using Robust.Shared.Utility;

namespace Content.Server.GameTicking;

public sealed partial class ServerGameTicker
{
    [ViewVariables]
    private readonly Dictionary<NetUserId, PlayerGameStatus> _playerGameStatuses = new();

    [ViewVariables]
    private TimeSpan _roundStartTime;

    /// <summary>
    /// How long before RoundStartTime do we load maps.
    /// </summary>
    [ViewVariables]
    public TimeSpan RoundPreloadTime { get; } = TimeSpan.FromSeconds(15);

    [ViewVariables]
    private TimeSpan _pauseTime;

    [ViewVariables]
    public new bool Paused { get; set; }

    [ViewVariables]
    private bool _roundStartCountdownHasNotStartedYetDueToNoPlayers;

    /// <summary>
    /// The game status of a players user Id. May contain disconnected players
    /// </summary>
    public IReadOnlyDictionary<NetUserId, PlayerGameStatus> PlayerGameStatuses => _playerGameStatuses;

    // Claw Command - the station alert level is part of the lobby's server info
    [Dependency] private AlertLevelSystem _alertLevel = default!;

    /// <summary>
    /// Alert colours darker than this are lightened, so every level reads on the dark lobby background.
    /// </summary>
    private const float LobbyAlertMinLightness = 0.5f;

    private void InitializeLobbyAlertLevel()
    {
        SubscribeLocalEvent<AlertLevelChangedEvent>(OnAlertLevelChanged);
    }

    private void OnAlertLevelChanged(ref AlertLevelChangedEvent args)
    {
        UpdateInfoText();
    }

    /// <summary>
    /// The alert level of every station, coloured like the level itself; plain "None" when there is no station.
    /// </summary>
    private string GetLobbyAlertLevelText(List<EntityUid> stations)
    {
        var text = new StringBuilder();
        foreach (var station in stations)
        {
            if (!_alertLevel.TryGetLevel(station, out var levelId)
                || !ProtoMan.TryIndex(levelId.Value, out AlertLevelPrototype? level))
            {
                continue;
            }

            var hsl = Color.ToHsl(level.Color);
            var color = hsl.Z < LobbyAlertMinLightness
                ? Color.FromHsl(hsl with { Z = LobbyAlertMinLightness })
                : level.Color;

            if (text.Length > 0)
                text.Append(", ");

            text.Append($"[color={color.ToHex()}]{FormattedMessage.EscapeText(level.LocalizedName)}[/color]");
        }

        return text.Length > 0 ? text.ToString() : Loc.GetString("game-ticker-alert-level-none");
    }
    // Claw Command end

    public void UpdateInfoText()
    {
        RaiseNetworkEvent(GetInfoMsg(), Filter.Empty().AddPlayers(_playerManager.NetworkedSessions));
    }

    // TODO: You can move this to shared.
    // TODO: You *should* move this to shared >:)
    // TODO: If you are reading this, move this to shared!
    private string GetInfoText()
    {
        var preset = CurrentPreset ?? Preset;
        if (preset == null)
        {
            return string.Empty;
        }

        var playerCount = $"{_playerManager.PlayerCount}";
        var readyCount = _playerGameStatuses.Values.Count(x => x == PlayerGameStatus.ReadyToPlay);

        var stationNames = new StringBuilder();
        var query =
            EntityQueryEnumerator<StationJobsComponent, StationSpawningComponent, MetaDataComponent>();

        var foundOne = false;
        var stations = new List<EntityUid>(); // Claw Command

        while (query.MoveNext(out var stationUid, out _, out _, out var meta))
        {
            foundOne = true;
            stations.Add(stationUid); // Claw Command
            if (stationNames.Length > 0)
                stationNames.Append('\n');

            stationNames.Append(meta.EntityName);
        }

        if (!foundOne)
        {
            stationNames.Append(_gameMapManager.GetSelectedMap()?.MapName ??
                                Loc.GetString("game-ticker-no-map-selected"));
        }

        var gmTitle = (Decoy == null) ? Loc.GetString(preset.ModeTitle) : Loc.GetString(Decoy.ModeTitle);
        var desc = (Decoy == null) ? Loc.GetString(preset.Description) : Loc.GetString(Decoy.Description);
        return Loc.GetString(
            RunLevel == GameRunLevel.PreRoundLobby
                ? "game-ticker-get-info-preround-text"
                : "game-ticker-get-info-text",
            ("roundId", RoundId),
            ("playerCount", playerCount),
            ("readyCount", readyCount),
            ("mapName", stationNames.ToString()),
            ("gmTitle", gmTitle),
            ("desc", desc),
            ("alertLevel", RunLevel == GameRunLevel.PreRoundLobby // Claw Command - no alert level before the round starts
                ? Loc.GetString("game-ticker-alert-level-none")
                : GetLobbyAlertLevelText(stations)));
    }

    private TickerConnectionStatusEvent GetConnectionStatusMsg()
    {
        return new TickerConnectionStatusEvent(RoundStartTimeSpan);
    }

    private TickerLobbyStatusEvent GetStatusMsg(ICommonSession session)
    {
        _playerGameStatuses.TryGetValue(session.UserId, out var status);
        return new TickerLobbyStatusEvent(RunLevel != GameRunLevel.PreRoundLobby, LobbyBackground, status == PlayerGameStatus.ReadyToPlay, _roundStartTime, RoundPreloadTime, RoundStartTimeSpan, Paused);
    }

    private void SendStatusToAll()
    {
        foreach (var player in _playerManager.Sessions)
        {
            RaiseNetworkEvent(GetStatusMsg(player), player.Channel);
        }
    }

    private TickerLobbyInfoEvent GetInfoMsg()
    {
        return new(GetInfoText());
    }

    private void UpdateLateJoinStatus()
    {
        RaiseNetworkEvent(new TickerLateJoinStatusEvent(DisallowLateJoin));
    }

    public bool PauseStart(bool pause = true)
    {
        if (Paused == pause)
        {
            return false;
        }

        Paused = pause;

        if (pause)
        {
            _pauseTime = Timing.CurTime;
        }
        else if (_pauseTime != default)
        {
            _roundStartTime += Timing.CurTime - _pauseTime;
        }

        RaiseNetworkEvent(new TickerLobbyCountdownEvent(_roundStartTime, Paused));

        _chatManager.DispatchServerAnnouncement(Loc.GetString(Paused
            ? "game-ticker-pause-start"
            : "game-ticker-pause-start-resumed"));

        return true;
    }

    public bool TogglePause()
    {
        PauseStart(!Paused);
        return Paused;
    }

    public void ToggleReadyAll(bool ready)
    {
        var status = ready ? PlayerGameStatus.ReadyToPlay : PlayerGameStatus.NotReadyToPlay;
        foreach (var playerUserId in _playerGameStatuses.Keys)
        {
            _playerGameStatuses[playerUserId] = status;
            if (!_playerManager.TryGetSessionById(playerUserId, out var playerSession))
                continue;
            RaiseNetworkEvent(GetStatusMsg(playerSession), playerSession.Channel);
        }
    }

    public void ToggleReady(ICommonSession player, bool ready)
    {
        if (!_playerGameStatuses.ContainsKey(player.UserId))
            return;

        if (!_userDb.IsLoadComplete(player))
            return;

        if (RunLevel != GameRunLevel.PreRoundLobby)
        {
            return;
        }

        _playerGameStatuses[player.UserId] = ready ? PlayerGameStatus.ReadyToPlay : PlayerGameStatus.NotReadyToPlay;
        RaiseNetworkEvent(GetStatusMsg(player), player.Channel);
        // update server info to reflect new ready count
        UpdateInfoText();
    }

    public override bool UserHasJoinedGame(NetUserId userId)
        => PlayerGameStatuses.TryGetValue(userId, out var status) && status == PlayerGameStatus.JoinedGame;
}
