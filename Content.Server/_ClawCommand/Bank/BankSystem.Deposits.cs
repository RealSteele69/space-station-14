// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Content.Server.Chat.Managers;
using Content.Server.Database;
using Content.Server.Discord;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.GameTicking.Events;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Stacks;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// The cap on cash deposits. Cash lying around the world (loot, antagonist money, gifts) can be banked only up
/// to a per-round allowance per account; more needs a staff member to approve a request made at the ATM, with an
/// explanation of how the cash was obtained.
/// </summary>
/// <remarks>
/// Requests and approvals are kept in the database and outlast rounds and restarts: a request waits for staff for
/// as long as it takes.
/// The bank keeps the cash while a request waits: the part inside the allowance goes into the account at once, the
/// rest is held with the request. Approval pays the held cash into the account, even if the player is offline or
/// the round has ended. Denial hands it back, but only in the round it was found in and only to a player who is
/// still in it; after that it is gone, like any cash at the end of a round.
/// Requests filed before the bank held cash became approved credit the player had to bring back themselves; those
/// still work that way.
/// What a player withdrew themselves this round can always go back in.
/// </remarks>
public sealed partial class BankSystem
{
    [Dependency] private DiscordWebhook _discord = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    private readonly Dictionary<NetUserId, int> _depositedThisRound = new();

    /// <summary>
    /// The part of this round's deposits that came out of the per-round limit. Whatever staff-approved credit
    /// paid for is not in here, so it never leaves the limit in debt.
    /// </summary>
    private readonly Dictionary<NetUserId, int> _limitUsedThisRound = new();
    private readonly Dictionary<NetUserId, int> _withdrawnThisRound = new();
    private readonly Dictionary<NetUserId, TimeSpan> _nextRequest = new();

    /// <summary>
    /// Requests waiting for staff, by id.
    /// </summary>
    private readonly Dictionary<int, DepositRequest> _requests = new();

    /// <summary>
    /// Approved requests with cash left to deposit, per player, oldest first.
    /// </summary>
    private readonly Dictionary<NetUserId, List<DepositRequest>> _credits = new();

    /// <summary>
    /// Players whose new request is still being written to the database.
    /// </summary>
    private readonly HashSet<NetUserId> _filing = new();

    /// <summary>
    /// Writes about requests, one after another.
    /// </summary>
    private Task _requestDbQueue = Task.CompletedTask;

    private string _approvalWebhookUrl = string.Empty;
    private WebhookIdentifier? _approvalWebhook;

    /// <summary>
    /// A request to deposit more cash than the allowance: waiting for staff, or approved with some cash left to use.
    /// </summary>
    public sealed class DepositRequest
    {
        public int Id;
        public required NetUserId User;
        public required string UserName;
        public required string CharacterName;
        public required int Amount;
        public required string Reason;
        public required string Where;
        public required int DepositedSoFar;
        public int? RoundId;
        public DateTime RequestedAt;

        /// <summary>
        /// Approved and not yet deposited. Only for older requests, whose cash the bank did not hold.
        /// </summary>
        public int Remaining;

        /// <summary>
        /// Cash the bank took from the ATM and holds while the request waits for staff.
        /// Stored in the database's Remaining column while the request is pending.
        /// </summary>
        public int Held;
    }

    private void InitializeDeposits()
    {
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ =>
        {
            _nextPayCheck = TimeSpan.Zero;
            ResetDepositLimits();
        });
        SubscribeLocalEvent<RoundStartingEvent>(_ => RemindStaffOfRequests());
        Subs.CVar(_cfg, ClawCCVars.BankDepositApprovalWebhook, url =>
        {
            _approvalWebhookUrl = url;
            _approvalWebhook = null;
        }, true);

        LoadDepositRequests();
    }

    /// <summary>
    /// Only what is counted per round resets. Requests and approvals do not.
    /// </summary>
    private void ResetDepositLimits()
    {
        _depositedThisRound.Clear();
        _limitUsedThisRound.Clear();
        _withdrawnThisRound.Clear();
        _nextRequest.Clear();
    }

    private async void LoadDepositRequests()
    {
        try
        {
            var rows = await _db.GetOpenBankDepositRequestsAsync();
            foreach (var row in rows)
            {
                var request = FromRow(row);
                if (row.Status == 0)
                {
                    _requests[request.Id] = request;
                }
                else if (row.Remaining > 0)
                {
                    AddCredit(request);
                }
            }

            Log.Info($"Loaded {_requests.Count} waiting and {_credits.Values.Sum(l => l.Count)} unspent bank deposit approvals.");
        }
        catch (Exception e)
        {
            Log.Error($"Could not load the bank deposit requests: {e}");
        }
    }

    private static DepositRequest FromRow(BankDepositRequest row)
    {
        return new DepositRequest
        {
            Id = row.Id,
            User = new NetUserId(row.UserId),
            UserName = row.UserName,
            CharacterName = row.CharacterName,
            Amount = row.Amount,
            Reason = row.Reason,
            Where = row.Location,
            DepositedSoFar = row.DepositedSoFar,
            RoundId = row.RoundId,
            RequestedAt = row.RequestedAt,
            // While pending, the Remaining column is the cash the bank holds for the request.
            Remaining = row.Status == 0 ? 0 : row.Remaining,
            Held = row.Status == 0 ? row.Remaining : 0,
        };
    }

    private void AddCredit(DepositRequest request)
    {
        if (!_credits.TryGetValue(request.User, out var list))
            _credits[request.User] = list = new List<DepositRequest>();

        list.Add(request);
    }

    /// <summary>
    /// Approved cash the player may still deposit above the per-round limit. Kept from round to round.
    /// </summary>
    public int GetApprovedCredit(NetUserId user)
    {
        if (!_credits.TryGetValue(user, out var list))
            return 0;

        long total = 0;
        foreach (var request in list)
        {
            total += request.Remaining;
        }

        return (int) Math.Clamp(total, 0, int.MaxValue);
    }

    /// <summary>
    /// How much cash this player may still deposit now: what is left of this round's limit, plus approved credit.
    /// </summary>
    public int GetDepositAllowance(NetUserId user)
    {
        long allowance = GetRoundAllowance(user);
        allowance += GetApprovedCredit(user);
        return (int) Math.Clamp(allowance, 0, int.MaxValue);
    }

    private int GetRoundAllowance(NetUserId user)
    {
        long allowance = _cfg.GetCVar(ClawCCVars.BankDepositCapPerRound);
        allowance += _withdrawnThisRound.GetValueOrDefault(user);
        allowance -= _limitUsedThisRound.GetValueOrDefault(user);
        return (int) Math.Clamp(allowance, 0, int.MaxValue);
    }

    public int GetDepositedThisRound(NetUserId user)
    {
        return _depositedThisRound.GetValueOrDefault(user);
    }

    public bool HasPendingDepositRequest(NetUserId user)
    {
        if (_filing.Contains(user))
            return true;

        foreach (var request in _requests.Values)
        {
            if (request.User == user)
                return true;
        }

        return false;
    }

    public IReadOnlyCollection<DepositRequest> PendingDepositRequests => _requests.Values;

    /// <summary>
    /// Approvals that still have cash left to deposit.
    /// </summary>
    public IEnumerable<DepositRequest> UnspentDepositApprovals => _credits.Values.SelectMany(l => l);

    private void RecordDeposit(NetUserId user, int amount)
    {
        // The per-round limit is used first; only what goes beyond it draws on approvals.
        var roundLeft = GetRoundAllowance(user);
        _depositedThisRound[user] = SaturatingAdd(_depositedThisRound.GetValueOrDefault(user), amount);

        var fromLimit = Math.Min(amount, roundLeft);
        _limitUsedThisRound[user] = SaturatingAdd(_limitUsedThisRound.GetValueOrDefault(user), fromLimit);

        var fromApproval = amount - fromLimit;
        if (fromApproval > 0)
            SpendApprovals(user, fromApproval);
    }

    /// <summary>
    /// Cash the player was handed as their own earnings (a sale commission) may go into their account without
    /// counting against the per-round limit, like cash they withdrew themselves.
    /// </summary>
    public void GrantDepositAllowance(EntityUid player, int amount)
    {
        if (amount > 0 && TryGetKey(player, out var key))
            RecordWithdrawal(key.Value, amount);
    }

    private void RecordWithdrawal(NetUserId user, int amount)
    {
        _withdrawnThisRound[user] = SaturatingAdd(_withdrawnThisRound.GetValueOrDefault(user), amount);
    }

    private void SpendApprovals(NetUserId user, int amount)
    {
        if (!_credits.TryGetValue(user, out var list))
            return;

        var left = amount;
        foreach (var request in list.ToArray())
        {
            if (left <= 0)
                break;

            var used = Math.Min(left, request.Remaining);
            request.Remaining -= used;
            left -= used;

            var id = request.Id;
            var remaining = request.Remaining;
            _adminLog.Add(LogType.Bank, LogImpact.Low,
                $"{request.UserName} deposited {used} of approved request {id} ({remaining} of it left)");
            EnqueueRequestDb(() => _db.SetBankDepositRemainingAsync(id, remaining));

            if (request.Remaining <= 0)
                list.Remove(request);
        }

        if (list.Count == 0)
            _credits.Remove(user);

        SendRequestsToWatchers();
    }

    private void EnqueueRequestDb(Func<Task> op)
    {
        _requestDbQueue = RunAfter(_requestDbQueue, op);
    }

    /// <summary>
    /// Tidies the explanation a player typed: one line, plain text, within the length limit.
    /// </summary>
    public static string CleanReason(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            return string.Empty;

        var builder = new StringBuilder();
        var space = false;
        foreach (var c in reason)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                space = builder.Length > 0;
                continue;
            }

            if (space)
            {
                builder.Append(' ');
                space = false;
            }

            builder.Append(c == '`' ? '\'' : c);
        }

        var text = builder.ToString();
        return text.Length > BankDepositReason.MaxLength ? text[..BankDepositReason.MaxLength] : text;
    }

    /// <summary>
    /// Files a request to deposit <paramref name="amount"/> above the allowance and tells staff about it.
    /// The caller takes that cash out of the ATM when this returns true: the request holds it from then on.
    /// </summary>
    private bool TryRequestDepositApproval(EntityUid player, EntityUid atm, int amount, string? rawReason, out string? denyReason)
    {
        denyReason = null;
        if (!TryGetKey(player, out var key) || !_players.TryGetSessionById(key.Value, out var session))
        {
            denyReason = "bank-atm-menu-no-bank";
            return false;
        }

        var user = key.Value;
        var reason = CleanReason(rawReason);
        if (reason.Length < BankDepositReason.MinLength)
        {
            denyReason = "bank-atm-request-reason-short";
            return false;
        }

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

        var request = new DepositRequest
        {
            User = user,
            UserName = Truncate(session.Name, 64),
            CharacterName = Truncate(Name(player), 64),
            Amount = amount,
            Reason = reason,
            Where = Truncate(where, 200),
            DepositedSoFar = GetDepositedThisRound(user),
            RoundId = _ticker.RoundId > 0 ? _ticker.RoundId : null,
            RequestedAt = DateTime.UtcNow,
            Held = amount,
        };

        _filing.Add(user);
        FileRequest(request, player, atm);
        return true;
    }

    private async void FileRequest(DepositRequest request, EntityUid player, EntityUid atm)
    {
        int id;
        try
        {
            id = await _db.AddBankDepositRequestAsync(new BankDepositRequest
            {
                UserId = request.User.UserId,
                UserName = request.UserName,
                CharacterName = request.CharacterName,
                Amount = request.Amount,
                Reason = request.Reason,
                Location = request.Where,
                DepositedSoFar = request.DepositedSoFar,
                RoundId = request.RoundId,
                RequestedAt = request.RequestedAt,
                Remaining = request.Held,
            });
        }
        catch (Exception e)
        {
            Log.Error($"Could not store the bank deposit request of {request.UserName}: {e}");
            _filing.Remove(request.User);
            if (_players.TryGetSessionById(request.User, out var failed))
                _chat.DispatchServerMessage(failed, Loc.GetString("bank-atm-request-failed"));

            // The cash was taken out of the ATM for the request: give it back where it came from.
            if (request.Held > 0)
            {
                var back = Exists(atm) ? Transform(atm).Coordinates : Exists(player) ? Transform(player).Coordinates : default;
                if (back.IsValid(EntityManager))
                    _stack.SpawnMultipleAtPosition(HeldCashType, request.Held, back);
                else
                    Log.Error($"Could not give back {request.Held} held cash of {request.UserName}: the ATM and the player are gone.");
            }

            return;
        }

        request.Id = id;
        _requests[id] = request;
        _filing.Remove(request.User);
        SendRequestsToWatchers();

        _adminLog.Add(LogType.Bank, LogImpact.Medium,
            $"{request.UserName} ({request.CharacterName}) requested approval to deposit {request.Amount} cash at {request.Where} (request {id}, deposited {request.DepositedSoFar} this round, {request.Held} held by the bank). Reason: {request.Reason}");

        _chat.SendAdminAlert(Loc.GetString("bank-deposit-request-admin-alert",
            ("id", id),
            ("player", request.UserName),
            ("character", request.CharacterName),
            ("amount", ToSpesoString(request.Amount)),
            ("deposited", ToSpesoString(request.DepositedSoFar)),
            ("where", request.Where),
            ("reason", FormattedMessage.EscapeText(request.Reason))));

        PostToDiscord(Loc.GetString("bank-deposit-request-discord-title", ("id", id)),
            Loc.GetString("bank-deposit-request-discord-body",
                ("player", request.UserName),
                ("character", request.CharacterName),
                ("amount", ToSpesoString(request.Amount)),
                ("deposited", ToSpesoString(request.DepositedSoFar)),
                ("where", request.Where),
                ("reason", request.Reason),
                ("id", id)),
            0xF1C40F);

        // Let the ATM show it as waiting.
        if (Exists(atm) && TryComp<Content.Shared._ClawCommand.Bank.Components.BankATMComponent>(atm, out var comp)
            && TryComp<Content.Shared.UserInterface.ActivatableUIComponent>(atm, out var ui) && ui.Key is { } uiKey)
        {
            var deposit = GetInsertedCashAmount((atm, comp));
            foreach (var actor in _ui.GetActors(atm, uiKey))
            {
                var known = TryGetBalance(actor, out var balance);
                SetATMState((atm, comp), uiKey, balance, known, deposit, actor);
            }
        }

        _popup.PopupEntity(Loc.GetString("bank-atm-request-sent"), player, player);
    }

    /// <summary>
    /// Staff decision on a request. Approving lets the player deposit that much more, whenever they get to it.
    /// </summary>
    public bool TryResolveDepositRequest(int id, bool approve, string staffName, string? note, out DepositRequest? request)
    {
        if (!_requests.Remove(id, out request))
            return false;

        var noteText = string.IsNullOrWhiteSpace(note) ? string.Empty : Truncate(note.Trim(), 450);
        var online = _players.TryGetSessionById(request.User, out var session);

        // What happens to the cash: held cash goes into the account or back to the player; older requests become
        // credit the player still has to deposit.
        var held = request.Held;
        var outcome = "credit";
        var tax = 0;
        if (approve && held > 0)
        {
            // Approved held cash is a deposit like any other: the Claw tax comes off it.
            tax = DepositTax(request.User, held);
            CreditAccount(request.User, held - tax);
            PayDepositTax(request.UserName, held, tax);
            outcome = "paid";
        }
        else if (approve)
        {
            request.Remaining = request.Amount;
            AddCredit(request);
        }
        else if (held > 0)
        {
            outcome = TryHandBackHeldCash(request, session) ? "returned" : "lost";
        }
        else
        {
            outcome = "denied";
        }

        request.Held = 0;
        SendRequestsToWatchers();

        var when = DateTime.UtcNow;
        var decided = request;
        int? remainingAfter = held > 0 ? 0 : null;
        EnqueueRequestDb(async () =>
        {
            if (!await _db.ResolveBankDepositRequestAsync(id, approve, staffName, string.IsNullOrEmpty(noteText) ? null : noteText, when, online, remainingAfter))
                Log.Warning($"Bank deposit request {id} was no longer waiting in the database when it was {(approve ? "approved" : "denied")}.");
        });

        _adminLog.Add(LogType.Bank, LogImpact.Medium,
            $"{staffName} {(approve ? "approved" : "denied")} deposit request {id}: {decided.UserName} ({decided.CharacterName}), {decided.Amount}, held cash {held} {outcome}, reason: {decided.Reason}{(noteText.Length == 0 ? "" : $", note: {noteText}")}");

        if (online && session != null)
        {
            var messageId = outcome switch
            {
                "paid" => tax > 0 ? "bank-deposit-request-approved-paid-taxed" : "bank-deposit-request-approved-paid",
                "returned" => "bank-deposit-request-denied-returned",
                "lost" => "bank-deposit-request-denied-lost",
                _ => approve ? "bank-deposit-request-approved" : "bank-deposit-request-denied",
            };
            var message = Loc.GetString(messageId,
                ("amount", ToSpesoString(request.Amount)),
                ("paid", ToSpesoString(held - tax)),
                ("tax", ToSpesoString(tax)),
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
                ("reason", request.Reason),
                ("staff", staffName),
                ("note", noteText)),
            approve ? 0x2ECC71 : 0xE74C3C);

        return true;
    }

    /// <summary>
    /// The stack type held cash is paid back in, when it has to go back to the player as cash.
    /// </summary>
    private static readonly ProtoId<StackPrototype> HeldCashType = "Credit";

    /// <summary>
    /// Pays money into a player's account whether or not they are online. Runs in the player's database queue,
    /// so it lands before or after their next load, never in between.
    /// </summary>
    private void CreditAccount(NetUserId user, int amount)
    {
        if (amount <= 0)
            return;

        Enqueue(user, async () =>
        {
            if (_balances.TryGetValue(user, out var balance))
            {
                SetBalance(user, SaturatingAdd(balance, amount));
                return;
            }

            var (found, stored) = await _db.GetBankBalanceAsync(user);
            if (!found)
            {
                Log.Error($"Could not pay {amount} of approved deposits to {user}: they have no player record.");
                return;
            }

            // An account that was never opened still gets its one starting grant, as on first load.
            var start = stored ?? _cfg.GetCVar(ClawCCVars.BankStartingBalance);
            if (!await _db.SetBankBalanceAsync(user, SaturatingAdd(start, amount)))
                Log.Error($"Could not pay {amount} of approved deposits to {user}: the balance was not saved.");
        });
    }

    /// <summary>
    /// A denied request's held cash goes back to the player as cash, but only in the round it was found in and
    /// only if they are still in that round with a body. Otherwise it is gone, like any cash at the end of a round.
    /// </summary>
    private bool TryHandBackHeldCash(DepositRequest request, ICommonSession? session)
    {
        // Same round, counted the way the request stored it (no round number yet counts as none).
        int? currentRound = _ticker.RoundId > 0 ? _ticker.RoundId : null;
        if (request.Held <= 0 || request.RoundId != currentRound)
            return false;

        if (session?.AttachedEntity is not { } body || !TryGetKey(body, out var key) || key.Value != request.User)
            return false;

        var cash = _stack.SpawnMultipleAtPosition(HeldCashType, request.Held, Transform(body).Coordinates);
        foreach (var stack in cash)
        {
            _hands.PickupOrDrop(body, stack, dropNear: true);
        }

        return true;
    }

    /// <summary>
    /// A new round starts with staff reminded of requests that are still waiting from before.
    /// </summary>
    private void RemindStaffOfRequests()
    {
        if (_requests.Count == 0)
            return;

        var oldest = _requests.Values.MinBy(r => r.Id)!;
        _chat.SendAdminAlert(Loc.GetString("bank-deposit-request-waiting",
            ("count", _requests.Count),
            ("id", oldest.Id),
            ("player", oldest.UserName)));
    }

    /// <summary>
    /// When a player spawns in: tells them how staff decided on requests made while they were away, and what is
    /// still waiting or unspent.
    /// </summary>
    private async void TellPlayerAboutRequests(NetUserId user)
    {
        try
        {
            var rows = await _db.GetUnnotifiedBankDepositRequestsAsync(user);
            if (rows.Count > 0)
            {
                if (_players.TryGetSessionById(user, out var session))
                {
                    foreach (var row in rows)
                    {
                        var approved = row.Status == 1;
                        // An approval that left nothing to deposit was held cash, paid straight into the account.
                        var lateId = approved
                            ? row.Remaining > 0 ? "bank-deposit-request-late-approved" : "bank-deposit-request-late-approved-paid"
                            : "bank-deposit-request-late-denied";
                        _chat.DispatchServerMessage(session, Loc.GetString(lateId,
                            ("id", row.Id),
                            ("amount", ToSpesoString(row.Amount)),
                            ("staff", row.ResolvedBy ?? "staff"),
                            ("note", row.ResolutionNote ?? string.Empty)));
                    }
                }

                await _db.MarkBankDepositRequestsNotifiedAsync(rows.Select(r => r.Id).ToList());
            }
        }
        catch (Exception e)
        {
            Log.Error($"Could not tell {user} about their bank deposit requests: {e}");
        }

        if (!_players.TryGetSessionById(user, out var again))
            return;

        foreach (var request in _requests.Values)
        {
            if (request.User == user)
            {
                _chat.DispatchServerMessage(again, Loc.GetString(
                    request.Held > 0 ? "bank-deposit-request-still-waiting-held" : "bank-deposit-request-still-waiting",
                    ("id", request.Id),
                    ("amount", ToSpesoString(request.Amount))));
            }
        }

        var credit = GetApprovedCredit(user);
        if (credit > 0)
            _chat.DispatchServerMessage(again, Loc.GetString("bank-deposit-request-credit", ("amount", ToSpesoString(credit))));
    }

    /// <summary>
    /// A notice for staff in the same Discord channel as the ATM deposit requests (the approval webhook CVar).
    /// Does nothing if no webhook is set.
    /// </summary>
    public void PostStaffDiscord(string title, string body, int color = 0x3498DB)
    {
        PostToDiscord(title, body, color);
    }

    /// <summary>
    /// An admin gave or took money with the bankadjust command: logged, and sent to staff's Discord.
    /// </summary>
    public void ReportAdminBalanceAdjustment(string admin, string player, int delta, int balance)
    {
        _adminLog.Add(LogType.Bank, LogImpact.High,
            $"{admin} adjusted the bank balance of {player} by {delta}; it is now {balance}");

        _chat.SendAdminAlert(Loc.GetString("bank-admin-adjust-alert",
            ("admin", Robust.Shared.Utility.FormattedMessage.EscapeText(admin)),
            ("player", Robust.Shared.Utility.FormattedMessage.EscapeText(player)),
            ("delta", delta >= 0 ? $"+{ToSpesoString(delta)}" : $"-{ToSpesoString(-delta)}"),
            ("balance", ToSpesoString(balance))));

        PostToDiscord(Loc.GetString("bank-admin-adjust-title"),
            Loc.GetString("bank-admin-adjust-body",
                ("admin", admin),
                ("player", player),
                ("delta", delta >= 0 ? $"+{ToSpesoString(delta)}" : $"-{ToSpesoString(-delta)}"),
                ("balance", ToSpesoString(balance)),
                ("round", _ticker.RoundId)),
            0xE67E22);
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
