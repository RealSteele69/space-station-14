// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Text;
using Content.Server.Chat.Managers;
using Content.Server.Discord;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Robust.Shared.Network;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// The cap on cash deposits. Cash lying around the world (loot, antagonist money, gifts) can be banked only up
/// to a per-round allowance per account; more needs a staff member to approve a request made at the ATM.
/// What a player withdrew themselves this round can always go back in.
/// </summary>
public sealed partial class BankSystem
{
    [Dependency] private DiscordWebhook _discord = default!;

    private readonly Dictionary<NetUserId, int> _depositedThisRound = new();
    private readonly Dictionary<NetUserId, int> _withdrawnThisRound = new();
    private readonly Dictionary<NetUserId, int> _approvedThisRound = new();
    private readonly Dictionary<NetUserId, TimeSpan> _nextRequest = new();
    private readonly Dictionary<int, DepositRequest> _requests = new();
    private int _nextRequestId = 1;

    private string _approvalWebhookUrl = string.Empty;
    private WebhookIdentifier? _approvalWebhook;

    /// <summary>
    /// A request to deposit more cash than the allowance, waiting for staff.
    /// </summary>
    public sealed record DepositRequest(
        int Id,
        NetUserId User,
        string UserName,
        string CharacterName,
        int Amount,
        int DepositedSoFar,
        string Where);

    private void InitializeDeposits()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _nextPayCheck = TimeSpan.Zero;
            ResetDepositLimits();
        });
        Subs.CVar(_cfg, ClawCCVars.BankDepositApprovalWebhook, url =>
        {
            _approvalWebhookUrl = url;
            _approvalWebhook = null;
        }, true);
    }

    private void ResetDepositLimits()
    {
        _depositedThisRound.Clear();
        _withdrawnThisRound.Clear();
        _approvedThisRound.Clear();
        _nextRequest.Clear();
        _requests.Clear();
    }

    /// <summary>
    /// How much cash this player may still deposit this round without approval.
    /// </summary>
    public int GetDepositAllowance(NetUserId user)
    {
        long allowance = _cfg.GetCVar(ClawCCVars.BankDepositCapPerRound);
        allowance += _withdrawnThisRound.GetValueOrDefault(user);
        allowance += _approvedThisRound.GetValueOrDefault(user);
        allowance -= _depositedThisRound.GetValueOrDefault(user);
        return (int) Math.Clamp(allowance, 0, int.MaxValue);
    }

    public int GetDepositedThisRound(NetUserId user)
    {
        return _depositedThisRound.GetValueOrDefault(user);
    }

    public bool HasPendingDepositRequest(NetUserId user)
    {
        foreach (var request in _requests.Values)
        {
            if (request.User == user)
                return true;
        }

        return false;
    }

    public IReadOnlyCollection<DepositRequest> PendingDepositRequests => _requests.Values;

    private void RecordDeposit(NetUserId user, int amount)
    {
        _depositedThisRound[user] = SaturatingAdd(_depositedThisRound.GetValueOrDefault(user), amount);
    }

    private void RecordWithdrawal(NetUserId user, int amount)
    {
        _withdrawnThisRound[user] = SaturatingAdd(_withdrawnThisRound.GetValueOrDefault(user), amount);
    }

    /// <summary>
    /// Files a request to deposit <paramref name="amount"/> above the allowance and tells staff about it.
    /// </summary>
    private bool TryRequestDepositApproval(EntityUid player, EntityUid atm, int amount, out string? denyReason)
    {
        denyReason = null;
        if (!TryGetKey(player, out var key) || !_players.TryGetSessionById(key.Value, out var session))
        {
            denyReason = "bank-atm-menu-no-bank";
            return false;
        }

        var user = key.Value;
        if (HasPendingDepositRequest(user))
        {
            denyReason = "bank-atm-request-already-pending";
            return false;
        }

        var now = _timing.CurTime;
        if (_nextRequest.TryGetValue(user, out var next) && now < next)
        {
            denyReason = "bank-atm-request-too-soon";
            return false;
        }

        _nextRequest[user] = now + TimeSpan.FromSeconds(Math.Max(0, _cfg.GetCVar(ClawCCVars.BankDepositRequestCooldown)));

        var where = Name(atm);
        if (Transform(atm).GridUid is { } grid)
            where = $"{where} on {Name(grid)}";

        var request = new DepositRequest(
            _nextRequestId++,
            user,
            session.Name,
            Name(player),
            amount,
            GetDepositedThisRound(user),
            where);
        _requests[request.Id] = request;

        _adminLog.Add(LogType.Bank, LogImpact.Medium,
            $"{ToPrettyString(player):actor} requested approval to deposit {amount} cash at {ToPrettyString(atm)} (request {request.Id}, deposited {request.DepositedSoFar} this round)");

        _chat.SendAdminAlert(Loc.GetString("bank-deposit-request-admin-alert",
            ("id", request.Id),
            ("player", request.UserName),
            ("character", request.CharacterName),
            ("amount", ToSpesoString(amount)),
            ("deposited", ToSpesoString(request.DepositedSoFar)),
            ("where", where)));

        PostToDiscord(Loc.GetString("bank-deposit-request-discord-title", ("id", request.Id)),
            Loc.GetString("bank-deposit-request-discord-body",
                ("player", request.UserName),
                ("character", request.CharacterName),
                ("amount", ToSpesoString(amount)),
                ("deposited", ToSpesoString(request.DepositedSoFar)),
                ("where", where),
                ("id", request.Id)),
            0xF1C40F);

        return true;
    }

    /// <summary>
    /// Staff decision on a request. Approving adds its amount to the player's allowance for this round.
    /// </summary>
    public bool TryResolveDepositRequest(int id, bool approve, string staffName, string? note, out DepositRequest? request)
    {
        if (!_requests.Remove(id, out request))
            return false;

        if (approve)
            _approvedThisRound[request.User] = SaturatingAdd(_approvedThisRound.GetValueOrDefault(request.User), request.Amount);

        _adminLog.Add(LogType.Bank, LogImpact.Medium,
            $"{staffName} {(approve ? "approved" : "denied")} deposit request {id}: {request.UserName} ({request.CharacterName}), {request.Amount}{(string.IsNullOrWhiteSpace(note) ? "" : $", note: {note}")}");

        var noteText = string.IsNullOrWhiteSpace(note) ? string.Empty : note.Trim();
        if (_players.TryGetSessionById(request.User, out var session))
        {
            var message = Loc.GetString(approve ? "bank-deposit-request-approved" : "bank-deposit-request-denied",
                ("amount", ToSpesoString(request.Amount)),
                ("note", noteText));
            _chat.DispatchServerMessage(session, message);

            if (session.AttachedEntity is { } body)
                _popup.PopupEntity(message, body, body);
        }

        PostToDiscord(Loc.GetString(approve ? "bank-deposit-request-discord-approved" : "bank-deposit-request-discord-denied",
                ("id", id)),
            Loc.GetString("bank-deposit-request-discord-decision",
                ("player", request.UserName),
                ("amount", ToSpesoString(request.Amount)),
                ("staff", staffName),
                ("note", noteText)),
            approve ? 0x2ECC71 : 0xE74C3C);

        return true;
    }

    private async void PostToDiscord(string title, string body, int color)
    {
        if (string.IsNullOrWhiteSpace(_approvalWebhookUrl))
            return;

        try
        {
            if (_approvalWebhook is not { } identifier)
            {
                var data = await _discord.GetWebhook(_approvalWebhookUrl);
                if (data == null)
                {
                    Log.Warning("Could not reach the bank deposit approval webhook. Is the URL right?");
                    return;
                }

                identifier = data.Value.ToIdentifier();
                _approvalWebhook = identifier;
            }

            var payload = new WebhookPayload
            {
                Embeds = new List<WebhookEmbed>
                {
                    new()
                    {
                        Title = title,
                        Description = Truncate(body, 4000),
                        Color = color,
                    },
                },
                AllowedMentions = new WebhookMentions(),
            };

            var response = await _discord.CreateMessage(identifier, payload);
            if (!response.IsSuccessStatusCode)
                Log.Warning($"Bank deposit approval webhook answered {response.StatusCode}.");
        }
        catch (Exception e)
        {
            Log.Error($"Could not post to the bank deposit approval webhook: {e}");
        }
    }

    private static string Truncate(string text, int max)
    {
        if (text.Length <= max)
            return text;

        var builder = new StringBuilder(text, 0, max - 3, max);
        builder.Append("...");
        return builder.ToString();
    }
}
