// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Network;

namespace Content.Server.Database;

/// <summary>
/// Claw Command - personal bank balances. One balance per player account, shared by all of its characters,
/// kept in the server-only <see cref="Player.BankBalance"/> column so the client can never write it.
/// </summary>
public abstract partial class ServerDbBase
{
    /// <summary>
    /// The player's balance. <c>Found</c> is false when the player has no record yet;
    /// a null balance means the account was never opened.
    /// </summary>
    public async Task<(bool Found, int? Balance)> GetBankBalanceAsync(NetUserId userId)
    {
        await using var db = await GetDb();

        var row = await db.DbContext.Player
            .Where(p => p.UserId == userId.UserId)
            .Select(p => new { p.BankBalance })
            .SingleOrDefaultAsync();

        return row == null ? (false, null) : (true, row.BankBalance);
    }

    /// <summary>
    /// Stores the player's balance. Returns false when the player has no record.
    /// </summary>
    public async Task<bool> SetBankBalanceAsync(NetUserId userId, int balance)
    {
        await using var db = await GetDb();

        var player = await db.DbContext.Player
            .Where(p => p.UserId == userId.UserId)
            .SingleOrDefaultAsync();

        if (player == null)
            return false;

        player.BankBalance = balance;
        await db.DbContext.SaveChangesAsync();
        return true;
    }
}
