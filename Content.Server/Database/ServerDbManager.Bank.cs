// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Robust.Shared.Network;

namespace Content.Server.Database;

// Claw Command - personal bank balances. See ServerDbBase.Bank.cs.
public partial interface IServerDbManager
{
    /// <summary>
    /// The player's balance: Found is false without a player record, a null balance means never opened.
    /// </summary>
    Task<(bool Found, int? Balance)> GetBankBalanceAsync(NetUserId userId);

    /// <summary>
    /// Stores the player's balance. False when the player has no record.
    /// </summary>
    Task<bool> SetBankBalanceAsync(NetUserId userId, int balance);

    /// <summary>
    /// Every player with a bank account, plus those in <paramref name="alsoInclude"/>: id, last seen name, balance
    /// (null without an account) and when they were last seen. For the staff Economy panel.
    /// </summary>
    Task<List<(Guid UserId, string Name, int? Balance, DateTime LastSeen)>> GetBankOverviewAsync(IReadOnlyCollection<Guid> alsoInclude);

    /// <summary>
    /// Stores a new ATM deposit approval request and returns its id.
    /// </summary>
    Task<int> AddBankDepositRequestAsync(BankDepositRequest request);

    /// <summary>
    /// Requests waiting for staff, and approved ones with cash still left to deposit.
    /// </summary>
    Task<List<BankDepositRequest>> GetOpenBankDepositRequestsAsync();

    /// <summary>
    /// Approves or denies a pending request. False if it is no longer pending.
    /// </summary>
    Task<bool> ResolveBankDepositRequestAsync(int id, bool approve, string resolvedBy, string? note, DateTime when, bool notified, int? remaining = null);

    /// <summary>
    /// Decisions on this player's requests that they haven't been told about yet.
    /// </summary>
    Task<List<BankDepositRequest>> GetUnnotifiedBankDepositRequestsAsync(NetUserId userId);

    /// <summary>
    /// Marks decisions as delivered to the player.
    /// </summary>
    Task MarkBankDepositRequestsNotifiedAsync(List<int> ids);

    /// <summary>
    /// Stores how much of an approval is still unspent.
    /// </summary>
    Task SetBankDepositRemainingAsync(int id, int remaining);
}

public sealed partial class ServerDbManager
{
    public Task<List<(Guid UserId, string Name, int? Balance, DateTime LastSeen)>> GetBankOverviewAsync(IReadOnlyCollection<Guid> alsoInclude)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetBankOverviewAsync(alsoInclude));
    }

    public Task<(bool Found, int? Balance)> GetBankBalanceAsync(NetUserId userId)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetBankBalanceAsync(userId));
    }

    public Task<bool> SetBankBalanceAsync(NetUserId userId, int balance)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetBankBalanceAsync(userId, balance));
    }

    public Task<int> AddBankDepositRequestAsync(BankDepositRequest request)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.AddBankDepositRequestAsync(request));
    }

    public Task<List<BankDepositRequest>> GetOpenBankDepositRequestsAsync()
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetOpenBankDepositRequestsAsync());
    }

    public Task<bool> ResolveBankDepositRequestAsync(int id, bool approve, string resolvedBy, string? note, DateTime when, bool notified, int? remaining = null)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.ResolveBankDepositRequestAsync(id, approve, resolvedBy, note, when, notified, remaining));
    }

    public Task<List<BankDepositRequest>> GetUnnotifiedBankDepositRequestsAsync(NetUserId userId)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetUnnotifiedBankDepositRequestsAsync(userId));
    }

    public Task MarkBankDepositRequestsNotifiedAsync(List<int> ids)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.MarkBankDepositRequestsNotifiedAsync(ids));
    }

    public Task SetBankDepositRemainingAsync(int id, int remaining)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetBankDepositRemainingAsync(id, remaining));
    }
}
