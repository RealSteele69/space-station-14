// SPDX-License-Identifier: AGPL-3.0-or-later

using System;
using System.Collections.Generic;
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
    /// Every player with a bank account, plus the ones asked for, for the staff Economy panel.
    /// </summary>
    public async Task<List<(Guid UserId, string Name, int? Balance, DateTime LastSeen)>> GetBankOverviewAsync(IReadOnlyCollection<Guid> alsoInclude)
    {
        await using var db = await GetDb();

        var ids = alsoInclude.ToList();
        var rows = await db.DbContext.Player
            .Where(p => p.BankBalance != null || ids.Contains(p.UserId))
            .Select(p => new { p.UserId, p.LastSeenUserName, p.BankBalance, p.LastSeenTime })
            .ToListAsync();

        return rows.Select(r => (r.UserId, r.LastSeenUserName, r.BankBalance, r.LastSeenTime)).ToList();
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

    #region Deposit approval requests

    /// <summary>
    /// Stores a new request and returns its id.
    /// </summary>
    public async Task<int> AddBankDepositRequestAsync(BankDepositRequest request)
    {
        await using var db = await GetDb();

        db.DbContext.BankDepositRequest.Add(request);
        await db.DbContext.SaveChangesAsync();
        return request.Id;
    }

    /// <summary>
    /// Requests still open: waiting for staff, or approved with cash left to deposit.
    /// </summary>
    public async Task<List<BankDepositRequest>> GetOpenBankDepositRequestsAsync()
    {
        await using var db = await GetDb();

        return await db.DbContext.BankDepositRequest
            .AsNoTracking()
            .Where(r => r.Status == 0 || (r.Status == 1 && r.Remaining > 0))
            .OrderBy(r => r.Id)
            .ToListAsync();
    }

    /// <summary>
    /// Approves or denies a request that is still pending. Returns false if it isn't (anymore).
    /// An approval makes the whole requested amount available to deposit, unless <paramref name="remaining"/> says
    /// otherwise (0 when the bank held the cash and has already paid it in or handed it back).
    /// </summary>
    public async Task<bool> ResolveBankDepositRequestAsync(int id, bool approve, string resolvedBy, string? note, DateTime when, bool notified, int? remaining = null)
    {
        await using var db = await GetDb();

        var request = await db.DbContext.BankDepositRequest.SingleOrDefaultAsync(r => r.Id == id && r.Status == 0);
        if (request == null)
            return false;

        request.Status = approve ? 1 : 2;
        request.Remaining = remaining ?? (approve ? request.Amount : 0);
        request.ResolvedAt = when;
        request.ResolvedBy = resolvedBy.Length > 64 ? resolvedBy[..64] : resolvedBy;
        request.ResolutionNote = note;
        request.Notified = notified;
        await db.DbContext.SaveChangesAsync();
        return true;
    }

    /// <summary>
    /// Decisions on this player's requests that they haven't been told about yet.
    /// </summary>
    public async Task<List<BankDepositRequest>> GetUnnotifiedBankDepositRequestsAsync(NetUserId userId)
    {
        await using var db = await GetDb();

        return await db.DbContext.BankDepositRequest
            .AsNoTracking()
            .Where(r => r.UserId == userId.UserId && r.Status != 0 && !r.Notified)
            .OrderBy(r => r.Id)
            .Take(20)
            .ToListAsync();
    }

    /// <summary>
    /// Marks decisions as delivered to the player.
    /// </summary>
    public async Task MarkBankDepositRequestsNotifiedAsync(List<int> ids)
    {
        await using var db = await GetDb();

        var rows = await db.DbContext.BankDepositRequest.Where(r => ids.Contains(r.Id)).ToListAsync();
        foreach (var row in rows)
        {
            row.Notified = true;
        }

        await db.DbContext.SaveChangesAsync();
    }

    /// <summary>
    /// Stores how much of an approval is still unspent.
    /// </summary>
    public async Task SetBankDepositRemainingAsync(int id, int remaining)
    {
        await using var db = await GetDb();

        var request = await db.DbContext.BankDepositRequest.SingleOrDefaultAsync(r => r.Id == id);
        if (request == null)
            return;

        request.Remaining = Math.Max(0, remaining);
        await db.DbContext.SaveChangesAsync();
    }

    #endregion
}

