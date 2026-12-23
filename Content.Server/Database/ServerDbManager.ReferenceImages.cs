// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Threading.Tasks;
using Content.Shared._ClawCommand.ReferenceImages;
using Robust.Shared.Network;

namespace Content.Server.Database;

// Claw Command - character reference images. See ServerDbBase.ReferenceImages.cs.
public partial interface IServerDbManager
{
    Task<(string[] Hashes, int UsedCount)> GetReferenceImageHashesAsync(NetUserId userId, int slot);

    Task<byte[]?> GetReferenceImageDataAsync(string hash, NetUserId? owner);

    Task<ReferenceImageError> SetReferenceImageAsync(
        NetUserId userId,
        int slot,
        int imageIndex,
        byte[] data,
        string hash,
        int width,
        int height,
        int maxImagesPerPlayer,
        long maxBytesPerPlayer);

    Task<bool> DeleteReferenceImageAsync(NetUserId userId, int slot, int imageIndex);

    Task<ReferenceImageRemoval> ClearReferenceImagesAsync(NetUserId userId, int? slot);

    /// <summary>
    /// Removes the reference images of every account not seen since <paramref name="lastSeenBefore"/>.
    /// </summary>
    Task<ReferenceImageRemoval> PurgeInactiveReferenceImagesAsync(DateTime lastSeenBefore);
}

public sealed partial class ServerDbManager
{
    public Task<(string[] Hashes, int UsedCount)> GetReferenceImageHashesAsync(NetUserId userId, int slot)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetReferenceImageHashesAsync(userId, slot));
    }

    public Task<byte[]?> GetReferenceImageDataAsync(string hash, NetUserId? owner)
    {
        DbReadOpsMetric.Inc();
        return RunDbCommand(() => _db.GetReferenceImageDataAsync(hash, owner));
    }

    public Task<ReferenceImageError> SetReferenceImageAsync(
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
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.SetReferenceImageAsync(
            userId, slot, imageIndex, data, hash, width, height, maxImagesPerPlayer, maxBytesPerPlayer));
    }

    public Task<bool> DeleteReferenceImageAsync(NetUserId userId, int slot, int imageIndex)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.DeleteReferenceImageAsync(userId, slot, imageIndex));
    }

    public Task<ReferenceImageRemoval> ClearReferenceImagesAsync(NetUserId userId, int? slot)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.ClearReferenceImagesAsync(userId, slot));
    }

    public Task<ReferenceImageRemoval> PurgeInactiveReferenceImagesAsync(DateTime lastSeenBefore)
    {
        DbWriteOpsMetric.Inc();
        return RunDbCommand(() => _db.PurgeInactiveReferenceImagesAsync(lastSeenBefore));
    }
}
