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
    /// <returns>The hashes of the removed images.</returns>
    public async Task<List<string>> ClearReferenceImagesAsync(NetUserId userId, int? slot)
    {
        await using var db = await GetDb();

        var query = db.DbContext.ProfileReferenceImage
            .Where(i => i.Profile.Preference.UserId == userId.UserId);

        if (slot is { } s)
            query = query.Where(i => i.Profile.Slot == s);

        var hashes = await query.Select(i => i.Hash).ToListAsync();
        await query.ExecuteDeleteAsync();
        return hashes;
    }
}
