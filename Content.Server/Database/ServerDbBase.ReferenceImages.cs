// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Content.Shared._ClawCommand.ReferenceImages;
using Microsoft.EntityFrameworkCore;
using Robust.Shared.Network;

namespace Content.Server.Database;

/// <summary>
/// Claw Command - storage for character reference images. Images hang off their profile row and are
/// deleted with it. Per-player quotas are checked inside the same serializable transaction as the write.
/// </summary>
public abstract partial class ServerDbBase
{
    /// <summary>
    /// Hashes of a character's images, one per image slot (empty string = no image), plus how many images
    /// the player has stored across all of their characters.
    /// </summary>
    public async Task<(string[] Hashes, int UsedCount)> GetReferenceImageHashesAsync(NetUserId userId, int slot)
    {
        await using var db = await GetDb();

        var hashes = new string[CharacterReferenceImages.SlotCount];
        Array.Fill(hashes, string.Empty);

        var rows = await db.DbContext.ProfileReferenceImage
            .Where(i => i.Profile.Slot == slot && i.Profile.Preference.UserId == userId.UserId)
            .Select(i => new { i.ImageIndex, i.Hash })
            .ToListAsync();

        foreach (var row in rows)
        {
            if (CharacterReferenceImages.IsValidSlot(row.ImageIndex))
                hashes[row.ImageIndex] = row.Hash;
        }

        var used = await db.DbContext.ProfileReferenceImage
            .CountAsync(i => i.Profile.Preference.UserId == userId.UserId);

        return (hashes, used);
    }

    /// <summary>
    /// Image data for a hash. With <paramref name="owner"/> set, only that player's images are considered.
    /// </summary>
    public async Task<byte[]?> GetReferenceImageDataAsync(string hash, NetUserId? owner)
    {
        await using var db = await GetDb();

        var query = db.DbContext.ProfileReferenceImage.Where(i => i.Hash == hash);
        if (owner is { } user)
            query = query.Where(i => i.Profile.Preference.UserId == user.UserId);

        return await query.Select(i => i.Data).FirstOrDefaultAsync();
    }

    /// <summary>
    /// Stores (or replaces) an image in a saved character's slot, enforcing the per-player quotas.
    /// </summary>
    public async Task<ReferenceImageError> SetReferenceImageAsync(
        NetUserId userId,
        int slot,
        int imageIndex,
        byte[] data,
        string hash,
        int width,
        int height,
        int maxImagesPerPlayer,
        long maxBytesPerPlayer)
    {
        if (!CharacterReferenceImages.IsValidSlot(imageIndex))
            return ReferenceImageError.InvalidSlot;

        await using var db = await GetDb();
        await using var transaction = await db.DbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var profileId = await db.DbContext.Profile
            .Where(p => p.Slot == slot && p.Preference.UserId == userId.UserId)
            .Select(p => (int?) p.Id)
            .SingleOrDefaultAsync();

        if (profileId is not { } id)
            return ReferenceImageError.CharacterNotSaved;

        // Everything this player has stored except the image being replaced.
        var others = db.DbContext.ProfileReferenceImage
            .Where(i => i.Profile.Preference.UserId == userId.UserId
                        && !(i.ProfileId == id && i.ImageIndex == imageIndex));

        var otherCount = await others.CountAsync();
        var otherBytes = await others.SumAsync(i => (long) i.Size);

        if (otherCount + 1 > maxImagesPerPlayer || otherBytes + data.Length > maxBytesPerPlayer)
            return ReferenceImageError.QuotaExceeded;

        var existing = await db.DbContext.ProfileReferenceImage
            .SingleOrDefaultAsync(i => i.ProfileId == id && i.ImageIndex == imageIndex);

        if (existing == null)
        {
            existing = new ProfileReferenceImage
            {
                ProfileId = id,
                ImageIndex = imageIndex,
            };
            db.DbContext.ProfileReferenceImage.Add(existing);
        }

        existing.Data = data;
        existing.Size = data.Length;
        existing.Hash = hash;
        existing.Width = width;
        existing.Height = height;
        existing.UploadedAt = DateTime.UtcNow;

        await db.DbContext.SaveChangesAsync();
        await transaction.CommitAsync();
        return ReferenceImageError.None;
    }

    /// <summary>
    /// Removes the image in one slot of a character.
    /// </summary>
    /// <returns>Whether there was an image to remove.</returns>
    public async Task<bool> DeleteReferenceImageAsync(NetUserId userId, int slot, int imageIndex)
    {
        await using var db = await GetDb();

        var deleted = await db.DbContext.ProfileReferenceImage
            .Where(i => i.ImageIndex == imageIndex
                        && i.Profile.Slot == slot
                        && i.Profile.Preference.UserId == userId.UserId)
            .ExecuteDeleteAsync();

        return deleted > 0;
    }

    /// <summary>
    /// Admin moderation: removes all of a player's images, or only those of one character slot.
    /// </summary>
    public async Task<ReferenceImageRemoval> ClearReferenceImagesAsync(NetUserId userId, int? slot)
    {
        await using var db = await GetDb();

        var query = db.DbContext.ProfileReferenceImage
            .Where(i => i.Profile.Preference.UserId == userId.UserId);

        if (slot is { } s)
            query = query.Where(i => i.Profile.Slot == s);

        return await RemoveReferenceImagesAsync(db.DbContext, query);
    }

    /// <summary>
    /// Removes every reference image of accounts that have not connected since <paramref name="lastSeenBefore"/>.
    /// Only the images go; characters, descriptions and everything else stay. Accounts without a player record
    /// are never touched.
    /// </summary>
    public async Task<ReferenceImageRemoval> PurgeInactiveReferenceImagesAsync(DateTime lastSeenBefore)
    {
        await using var db = await GetDb();

        var inactive = db.DbContext.Player
            .Where(p => p.LastSeenTime < lastSeenBefore)
            .Select(p => p.UserId);

        var query = db.DbContext.ProfileReferenceImage
            .Where(i => inactive.Contains(i.Profile.Preference.UserId));

        return await RemoveReferenceImagesAsync(db.DbContext, query);
    }

    /// <summary>
    /// Deletes the images matched by <paramref name="query"/> in one statement and reports what went. Hashes are
    /// content addresses, so two players can share one: only hashes no remaining row uses are reported as orphaned,
    /// which is what callers may drop from caches and from characters in the round.
    /// </summary>
    private static async Task<ReferenceImageRemoval> RemoveReferenceImagesAsync(
        ServerDbContext context,
        IQueryable<ProfileReferenceImage> query)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var rows = await query
            .Select(i => new { i.Hash, i.Size, i.Profile.Preference.UserId })
            .ToListAsync();

        if (rows.Count == 0)
            return new ReferenceImageRemoval(Images: 0, Users: 0, Bytes: 0, OrphanedHashes: new List<string>());

        await query.ExecuteDeleteAsync();

        var hashes = rows.Select(r => r.Hash).Distinct().ToList();
        var stillUsed = await context.ProfileReferenceImage
            .Where(i => hashes.Contains(i.Hash))
            .Select(i => i.Hash)
            .Distinct()
            .ToListAsync();

        await transaction.CommitAsync();

        return new ReferenceImageRemoval(
            Images: rows.Count,
            Users: rows.Select(r => r.UserId).Distinct().Count(),
            Bytes: rows.Sum(r => (long) r.Size),
            OrphanedHashes: hashes.Except(stillUsed).ToList());
    }
}

/// <summary>
/// Claw Command - what a reference image removal deleted.
/// </summary>
/// <param name="Images">Image rows deleted.</param>
/// <param name="Users">Distinct accounts they belonged to.</param>
/// <param name="Bytes">Stored bytes freed.</param>
/// <param name="OrphanedHashes">Removed hashes that no remaining image uses.</param>
public sealed record ReferenceImageRemoval(int Images, int Users, long Bytes, List<string> OrphanedHashes);
