using System.Net;
using Content.Server.Administration.Logs;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Content.Server.Database;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Info;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Network;

namespace Content.Server.Info;

public sealed partial class RulesManager
{
    [Dependency] private IServerDbManager _dbManager = default!;
    [Dependency] private INetManager _netManager = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IAdminManager _admin = default!; // Claw Command

    // Claw Command - fuckrules is staff-only. Denied attempts are logged, throttled so one player can't flood admin chat.
    private static readonly TimeSpan FuckRulesDeniedLogCooldown = TimeSpan.FromSeconds(10);
    private readonly Dictionary<NetUserId, DateTime> _lastFuckRulesDenied = new();

    private static DateTime LastValidReadTime => DateTime.UtcNow - TimeSpan.FromDays(60);

    public void Initialize()
    {
        _netManager.Connected += OnConnected;
        _netManager.RegisterNetMessage<SendRulesInformationMessage>();
        _netManager.RegisterNetMessage<RulesAcceptedMessage>(OnRulesAccepted);
    }

    private async void OnConnected(object? sender, NetChannelArgs e)
    {
        var isLocalhost = IPAddress.IsLoopback(e.Channel.RemoteEndPoint.Address) &&
                            _cfg.GetCVar(CCVars.RulesExemptLocal);

        var lastRead = await _dbManager.GetLastReadRules(e.Channel.UserId);
        var hasCooldown = lastRead > LastValidReadTime;

        var showRulesMessage = new SendRulesInformationMessage
        {
            PopupTime = _cfg.GetCVar(CCVars.RulesWaitTime),
            CoreRules = _cfg.GetCVar(CCVars.RulesFile),
            ShouldShowRules = !isLocalhost && !hasCooldown,
        };
        _netManager.ServerSendMessage(showRulesMessage, e.Channel);
    }

    private async void OnRulesAccepted(RulesAcceptedMessage message)
    {
        // Claw Command - only moderators and admins (also while de-adminned) may skip the rules countdown.
        if (message.FuckRules && !CanSkipRules(message.MsgChannel))
        {
            DenyFuckRules(message.MsgChannel);
            return;
        }

        var date = DateTime.UtcNow;
        await _dbManager.SetLastReadRules(message.MsgChannel.UserId, date);
        if (message.FuckRules && _player.TryGetSessionById(message.MsgChannel.UserId, out var session))
            _adminLog.Add(LogType.Connection, LogImpact.Extreme, $"Player {session} used the fuckrules command.");
    }

    // Claw Command start
    private bool CanSkipRules(INetChannel channel)
    {
        if (!_player.TryGetSessionById(channel.UserId, out var session))
            return false;

        var data = _admin.GetAdminData(session, includeDeAdmin: true);
        return data != null
               && (data.HasFlag(AdminFlags.Admin, includeDeAdmin: true)
                   || data.HasFlag(AdminFlags.Moderator, includeDeAdmin: true));
    }

    private void DenyFuckRules(INetChannel channel)
    {
        var now = DateTime.UtcNow;
        if (_lastFuckRulesDenied.TryGetValue(channel.UserId, out var last) && now - last < FuckRulesDeniedLogCooldown)
            return;

        _lastFuckRulesDenied[channel.UserId] = now;

        // Claw Command - one entry per distinct user, never removed: drop the stale ones now and then.
        if (_lastFuckRulesDenied.Count > 256)
        {
            foreach (var (user, time) in _lastFuckRulesDenied)
            {
                if (now - time >= FuckRulesDeniedLogCooldown)
                    _lastFuckRulesDenied.Remove(user);
            }
        }

        var who = _player.TryGetSessionById(channel.UserId, out var session)
            ? session.ToString()
            : channel.UserName;

        // Extreme impact: always relayed to admin chat.
        _adminLog.Add(LogType.Connection, LogImpact.Extreme,
            $"Player {who} tried to use the fuckrules command without permission (needs Moderator or Admin).");

        // The client already closed its rules window; reopen it with the full countdown. Nothing is marked as read.
        _netManager.ServerSendMessage(new SendRulesInformationMessage
        {
            PopupTime = _cfg.GetCVar(CCVars.RulesWaitTime),
            CoreRules = _cfg.GetCVar(CCVars.RulesFile),
            ShouldShowRules = true,
        }, channel);
    }
    // Claw Command end
}
