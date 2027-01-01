// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Afk;
using Content.Server.Chat.Managers;
using Content.Server.GameTicking;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Chat;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Roles;
using Content.Shared.Roles.Jobs;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// Job pay: every pay interval, crew still working their job get their job's pay in their personal account.
/// Only time actually spent in the body counts: a body nobody is playing is not paid, and the clock waits.
/// </summary>
public sealed partial class BankSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IChatManager _chat = default!;
    [Dependency] private GameTicker _ticker = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedJobSystem _jobs = default!;
    [Dependency] private IAfkManager _afk = default!;

    private readonly Dictionary<ProtoId<JobPrototype>, int> _jobPay = new();
    private readonly HashSet<EntityUid> _payDue = new();
    private TimeSpan _nextPayCheck;
    private static readonly TimeSpan PayCheckInterval = TimeSpan.FromSeconds(5);

    private TimeSpan PayInterval => TimeSpan.FromMinutes(Math.Max(1, _cfg.GetCVar(ClawCCVars.BankPayIntervalMinutes)));

    private void InitializePay()
    {
        SubscribeLocalEvent<PrototypesReloadedEventArgs>(OnPrototypesReloaded);
        LoadJobPay();
    }

    private void OnPrototypesReloaded(PrototypesReloadedEventArgs args)
    {
        if (args.WasModified<JobPayPrototype>())
            LoadJobPay();
    }

    private void LoadJobPay()
    {
        _jobPay.Clear();
        foreach (var proto in _proto.EnumeratePrototypes<JobPayPrototype>())
        {
            _jobPay[proto.Job] = proto.Pay;
        }
    }

    private TimeSpan PayClock() => _ticker.RoundDuration();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        if (_ticker.RunLevel != GameRunLevel.InRound || !_cfg.GetCVar(ClawCCVars.BankPayEnabled))
            return;

        var now = PayClock();
        if (now < _nextPayCheck)
            return;

        _nextPayCheck = now + PayCheckInterval;

        var interval = PayInterval;
        var query = EntityQueryEnumerator<BankAccountComponent>();
        while (query.MoveNext(out var uid, out var account))
        {
            if (account.UserId is not { } user)
                continue;

            // Only while the owner is in the game playing this body, and not AFK.
            if (!_players.TryGetSessionById(user, out var session)
                || session.Status != SessionStatus.InGame
                || session.AttachedEntity != uid
                || _afk.IsAfk(session))
            {
                // Paused: push the payday back by the time missed.
                if (account.NextPay < now + interval)
                    account.NextPay += PayCheckInterval;
                continue;
            }

            if (now < account.NextPay)
                continue;

            account.NextPay = now + interval;
            PayFor((uid, account), interval);
        }
    }

    private void PayFor(Entity<BankAccountComponent> ent, TimeSpan worked)
    {
        if (!_mind.TryGetMind(ent, out var mindId, out _)
            || !_jobs.MindTryGetJobId(mindId, out var jobId)
            || jobId is not { } job
            || !_proto.Resolve(job, out var jobProto))
        {
            return;
        }

        var pay = _jobPay.GetValueOrDefault(job, _cfg.GetCVar(ClawCCVars.BankPayDefault));
        if (pay <= 0)
            return;

        // The Claw tax comes off the wage: the worker gets the rest, the host gets the tax.
        var tax = ent.Comp.UserId is { } worker ? WageTax(worker, pay) : 0;
        var net = pay - tax;
        if (net > 0 && !TryBankDeposit(ent, net))
            return;

        PayWageTax($"{ToPrettyString(ent.Owner)}", pay, tax);
        LogMoney(ent, tax > 0
            ? $"was paid {net} for {(int) worked.TotalMinutes} minutes as {job} ({pay} less {tax} Claw tax)"
            : $"was paid {pay} for {(int) worked.TotalMinutes} minutes as {job}");

        if (!_players.TryGetSessionByEntity(ent, out var session))
            return;

        TryGetBalance(ent, out var balance);
        var message = Loc.GetString(tax > 0 ? "bank-pay-notify-taxed" : "bank-pay-notify",
            ("pay", ToSpesoString(net)),
            ("tax", ToSpesoString(tax)),
            ("minutes", (int) worked.TotalMinutes),
            ("job", jobProto.LocalizedName),
            ("balance", ToSpesoString(balance)));
        var wrapped = Loc.GetString("pda-notification-message",
            ("header", Loc.GetString("bank-pay-notify-header")),
            ("message", message));

        _chat.ChatMessageToOne(ChatChannel.Notifications, message, wrapped, EntityUid.Invalid, false, session.Channel);
    }
}
