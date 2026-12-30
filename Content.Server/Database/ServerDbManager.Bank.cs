// SPDX-License-Identifier: AGPL-3.0-or-later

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
}

public sealed partial class ServerDbManager
{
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
}
