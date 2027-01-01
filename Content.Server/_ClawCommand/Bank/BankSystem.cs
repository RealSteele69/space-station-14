// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// Personal bank accounts: one balance per player account, shared by all of their characters, stored in the database.
/// </summary>
/// <remarks>
/// The balances held here are the authority while the server runs. Every change is written through to the
/// database in order, one queue per player, so a later write can never be overtaken by an earlier one.
/// All of this runs on the game thread: awaits resume there.
/// </remarks>
public sealed partial class BankSystem : SharedBankSystem
{
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private Robust.Shared.Timing.IGameTiming _timing = default!;

    private readonly Dictionary<NetUserId, int> _balances = new();
    private readonly Dictionary<NetUserId, Task> _dbQueues = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawn);
        SubscribeLocalEvent<BankAccountComponent, ComponentShutdown>(OnAccountShutdown);

        _players.PlayerStatusChanged += OnPlayerStatusChanged;

        InitializeATM();
        InitializeAdminMenu();
        InitializeDeposits();
        InitializePay();
        InitializeTax();
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        switch (e.NewStatus)
        {
            case SessionStatus.Connected:
                QueueLoad(e.Session.UserId);
                CheckTaxRecipient(e.Session);
                break;
            case SessionStatus.Disconnected:
                // Once everything queued for them is written, forget their balances; they are reloaded on return.
                var user = e.Session.UserId;
                Enqueue(user, () =>
                {
                    if (_players.TryGetSessionById(user, out var again) && again.Status != SessionStatus.Disconnected)
                        return Task.CompletedTask;

                    ForgetUser(user);
                    return Task.CompletedTask;
                });
                break;
        }
    }

    private void OnPlayerSpawn(PlayerSpawnCompleteEvent ev)
    {
        if (!_prefs.TryGetCachedPreferences(ev.Player.UserId, out var prefs))
            return;

        if (!prefs.TryIndexOfCharacter(ev.Profile, out var slot))
        {
            // Profiles can arrive as copies; fall back to the selected character if it is the same one.
            if (!prefs.SelectedCharacter.MemberwiseEquals(ev.Profile))
                return;

            slot = prefs.SelectedCharacterIndex;
        }

        var account = EnsureComp<BankAccountComponent>(ev.Mob);
        account.UserId = ev.Player.UserId;
        account.Slot = slot;
        account.NextPay = PayClock() + PayInterval;

        if (_balances.TryGetValue(ev.Player.UserId, out var balance))
            SetShownBalance((ev.Mob, account), balance);

        // Read it fresh anyway, after anything still queued for this player.
        QueueLoad(ev.Player.UserId);

        // What staff decided about their ATM deposit requests, even while they were away.
        TellPlayerAboutRequests(ev.Player.UserId);
    }

    private void OnAccountShutdown(Entity<BankAccountComponent> ent, ref ComponentShutdown args)
    {
        _payDue.Remove(ent.Owner);
    }

    #region Public API

    /// <summary>
    /// Whether this entity has a personal account whose balance is known right now.
    /// </summary>
    public bool TryGetBalance(EntityUid uid, out int balance)
    {
        balance = 0;
        return TryGetKey(uid, out var key) && _balances.TryGetValue(key.Value, out balance);
    }

    /// <summary>
    /// Takes money from the entity's account. Fails without changing anything if there is not enough.
    /// </summary>
    public bool TryBankWithdraw(EntityUid uid, int amount)
    {
        if (amount <= 0 || !TryGetKey(uid, out var key) || !_balances.TryGetValue(key.Value, out var balance))
            return false;

        if (balance < amount)
            return false;

        SetBalance(key.Value, balance - amount);
        return true;
    }

    /// <summary>
    /// Takes money from the entity's account even if that puts it in debt.
    /// </summary>
    public bool TryBankWithdrawAllowDebt(EntityUid uid, int amount)
    {
        if (amount <= 0 || !TryGetKey(uid, out var key) || !_balances.TryGetValue(key.Value, out var balance))
            return false;

        SetBalance(key.Value, balance - amount);
        return true;
    }

    /// <summary>
    /// Puts money into the entity's account.
    /// </summary>
    public bool TryBankDeposit(EntityUid uid, int amount)
    {
        if (amount <= 0 || !TryGetKey(uid, out var key) || !_balances.TryGetValue(key.Value, out var balance))
            return false;

        SetBalance(key.Value, SaturatingAdd(balance, amount));
        return true;
    }

    /// <summary>
    /// A player's balance, if it is loaded (the player is online).
    /// </summary>
    public bool TryGetBalance(NetUserId user, out int balance)
    {
        return _balances.TryGetValue(user, out balance);
    }

    /// <summary>
    /// Changes a loaded player's balance by <paramref name="delta"/> (may go negative). For admin tools.
    /// </summary>
    public bool TryAdjustBalance(NetUserId user, int delta)
    {
        if (!_balances.TryGetValue(user, out var balance))
            return false;

        SetBalance(user, SaturatingAdd(balance, delta));
        return true;
    }

    #endregion

    /// <summary>
    /// The player whose account an entity uses. Only bodies spawned as a saved character have one.
    /// </summary>
    public bool TryGetKey(EntityUid uid, [NotNullWhen(true)] out NetUserId? key)
    {
        key = null;
        if (!TryComp<BankAccountComponent>(uid, out var account) || account.UserId is not { } user || account.Slot < 0)
            return false;

        key = user;
        return true;
    }

    private static int SaturatingAdd(int a, int b)
    {
        return (int) Math.Clamp((long) a + b, int.MinValue, int.MaxValue);
    }

    private void SetBalance(NetUserId key, int balance)
    {
        _balances[key] = balance;
        RefreshShownBalances(key);
        QueueWrite(key, balance);
    }

    private void RefreshShownBalances(NetUserId key)
    {
        if (!_balances.TryGetValue(key, out var balance))
            return;

        // The lobby shows it too, before the player has a body.
        if (_players.TryGetSessionById(key, out var session))
            RaiseNetworkEvent(new Shared._ClawCommand.Bank.Events.BankBalanceUpdatedEvent(balance), session.Channel);

        var query = EntityQueryEnumerator<BankAccountComponent>();
        while (query.MoveNext(out var uid, out var account))
        {
            if (account.UserId == key && account.Slot >= 0)
                SetShownBalance((uid, account), balance);
        }
    }

    private void SetShownBalance(Entity<BankAccountComponent> ent, int balance)
    {
        if (ent.Comp.Balance == balance)
            return;

        ent.Comp.Balance = balance;
        Dirty(ent);
    }

    private void ForgetUser(NetUserId user)
    {
        _balances.Remove(user);

        // Drop the finished queue so it does not hold the last task forever.
        if (_dbQueues.TryGetValue(user, out var queue) && queue.IsCompleted)
            _dbQueues.Remove(user);
    }

    #region Database queue

    private void QueueLoad(NetUserId user)
    {
        Enqueue(user, async () =>
        {
            var (found, stored) = await _db.GetBankBalanceAsync(user);
            if (!found)
            {
                Log.Warning($"No player record for {user}: their bank account stays closed.");
                return;
            }

            if (stored is { } balance)
            {
                _balances[user] = balance;
            }
            else
            {
                // First time this player's account is opened: the one starting grant an account ever gets.
                var start = _cfg.GetCVar(ClawCCVars.BankStartingBalance);
                _balances[user] = start;
                await _db.SetBankBalanceAsync(user, start);
            }

            RefreshShownBalances(user);
        });
    }

    private void QueueWrite(NetUserId user, int balance)
    {
        Enqueue(user, async () =>
        {
            if (!await _db.SetBankBalanceAsync(user, balance))
                Log.Warning($"Bank balance of {user} was not saved: they have no player record.");
        });
    }

    private void Enqueue(NetUserId user, Func<Task> op)
    {
        var previous = _dbQueues.GetValueOrDefault(user) ?? Task.CompletedTask;
        _dbQueues[user] = RunAfter(previous, op);
    }

    private async Task RunAfter(Task previous, Func<Task> op)
    {
        try
        {
            await previous;
        }
        catch
        {
            // Already logged by the operation that failed.
        }

        try
        {
            await op();
        }
        catch (Exception e)
        {
            Log.Error($"Bank database operation failed: {e}");
        }
    }

    #endregion

    private void LogMoney(EntityUid user, string message)
    {
        _adminLog.Add(LogType.Bank, LogImpact.Low, $"{ToPrettyString(user):actor} {message}");
    }
}
