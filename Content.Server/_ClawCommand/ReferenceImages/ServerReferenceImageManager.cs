// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Content.Server.Administration.Logs;
using Content.Server.Database;
using Content.Server.Players.PlayTimeTracking;
using Content.Server.Preferences.Managers;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.ReferenceImages;
using Content.Shared.Database;
using Content.Shared.DetailExaminable;
using Content.Shared.Players.PlayTimeTracking;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - server side of character reference images: uploads, deletes, and handing images to
/// players who examine a character.
/// </summary>
/// <remarks>
/// Nothing a client sends is trusted:
/// <list type="bullet">
///   <item>Uploads need the feature on, enough overall playtime, a saved character in that slot, a valid
///   image slot, a payload under the size limit, and must fit the per-player quotas (checked in the same
///   database transaction as the write).</item>
///   <item>Uploads are sanitized by <see cref="ReferenceImageProcessor"/> off the main thread, one at a
///   time per player, with a cooldown and an hourly cap.</item>
///   <item>Images are only handed out if they are attached to a character currently in the game (NSFW ones
///   only while sexual interests are enabled), or if they belong to the player asking. Requests are
///   rate-limited per player.</item>
/// </list>
/// </remarks>
public sealed partial class ServerReferenceImageManager
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IServerDbManager _db = default!;
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private ILogManager _logManager = default!;
    [Dependency] private INetManager _net = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private PlayTimeTrackingManager _playTime = default!;
    [Dependency] private IServerPreferencesManager _prefs = default!;

    private ISawmill _sawmill = default!;

    // Upload limits (cooldown, per 10 minutes, per hour, server-wide) are CVars: ic.reference_images_upload_*.
    private static readonly TimeSpan ShortUploadWindow = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan LongUploadWindow = TimeSpan.FromHours(1);
    private static readonly TimeSpan ServerUploadWindow = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan ProcessingTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Per-account upload history. Kept across disconnects on purpose: reconnecting must not reset the limits.
    /// Entries with nothing in the last hour are dropped.
    /// </summary>
    private readonly Dictionary<NetUserId, UploadHistory> _uploadHistory = new();

    /// <summary>
    /// Server-wide: uploads accepted in the last minute, and how many are being processed right now.
    /// </summary>
    private readonly Queue<TimeSpan> _serverUploads = new();
    private int _processingNow;

    // Image fetches: token bucket per player.
    private const float RequestBucketSize = 24f;
    private const float RequestRefillPerSecond = 2f;
    private const int MaxPendingFetches = 4;

    // Claw Command - bytes of image data served per player. Requests alone allowed up to 2 MB each at 2 a second,
    // so a modified client could pull ~4 MB/s per connection. Real use is a handful of ~100 KB pictures.
    private const float ByteBucketSize = 24f * 1024 * 1024;
    private const float ByteRefillPerSecond = 512f * 1024;

    // Small slot-state/delete requests.
    private const float SmallRequestBucketSize = 10f;
    private const float SmallRequestRefillPerSecond = 2f;

    /// <summary>
    /// Hard ceiling for one stored image. Re-encoded WebP is normally a fraction of this (~100 KB for a
    /// 1024px picture); the cap only guards against pathological input.
    /// </summary>
    private const int MaxStoredImageBytes = 2 * 1024 * 1024;

    private readonly Dictionary<NetUserId, UserState> _users = new();
    private readonly ReferenceImageCache _cache = new(64 * 1024 * 1024);

    public void Initialize()
    {
        _sawmill = _logManager.GetSawmill("refimages");

        _net.RegisterNetMessage<MsgReferenceImageUpload>(OnUpload);
        _net.RegisterNetMessage<MsgReferenceImageDelete>(OnDelete);
        _net.RegisterNetMessage<MsgReferenceImageSlotRequest>(OnSlotRequest);
        _net.RegisterNetMessage<MsgReferenceImageSlotState>();
        _net.RegisterNetMessage<MsgReferenceImageRequest>(OnImageRequest);
        _net.RegisterNetMessage<MsgReferenceImageData>();

        _players.PlayerStatusChanged += OnPlayerStatusChanged;

        PurgeInactiveAccounts();
    }

    /// <summary>
    /// Once per server start: drop the images of accounts that have not connected for
    /// ic.reference_images_purge_inactive_days. Only images are removed; the characters stay.
    /// </summary>
    private async void PurgeInactiveAccounts()
    {
        var days = _cfg.GetCVar(ClawCCVars.ReferenceImagesPurgeInactiveDays);
        if (days <= 0)
            return;

        var cutoff = DateTime.UtcNow - TimeSpan.FromDays(days);
        try
        {
            var removed = await _db.PurgeInactiveReferenceImagesAsync(cutoff);
            if (removed.Images == 0)
                return;

            ForgetImages(removed.OrphanedHashes);
            _sawmill.Info($"Removed {removed.Images} reference image(s) ({removed.Bytes / 1024} KB) of "
                          + $"{removed.Users} account(s) not seen in {days} days.");
        }
        catch (Exception e)
        {
            _sawmill.Error($"Failed to remove reference images of inactive accounts: {e}");
        }
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
            _users.Remove(e.Session.UserId);
    }

    #region Upload / delete

    private async void OnUpload(MsgReferenceImageUpload msg)
    {
        if (!_players.TryGetSessionByChannel(msg.MsgChannel, out var session))
            return;

        var slot = msg.CharacterSlot;
        var index = (int) msg.ImageIndex;
        var state = GetState(session.UserId);

        var error = CheckCanUpload(session, slot, index, msg.Data.Length, state);
        if (error != ReferenceImageError.None)
        {
            await SendSlotState(session, slot, index, error);
            return;
        }

        state.Busy = true;
        RecordUpload(session.UserId);
        _processingNow++;

        try
        {
            var maxDimension = _cfg.GetCVar(ClawCCVars.ReferenceImageMaxDimension);
            var data = msg.Data;

            using var timeout = new CancellationTokenSource(ProcessingTimeout);
            var result = await Task.Run(
                () => ReferenceImageProcessor.ProcessAsync(data, maxDimension, MaxStoredImageBytes, timeout.Token),
                timeout.Token);

            if (result.Error != ReferenceImageError.None)
            {
                await SendSlotState(session, slot, index, result.Error);
                return;
            }

            var (oldHashes, _) = await _db.GetReferenceImageHashesAsync(session.UserId, slot);

            error = await _db.SetReferenceImageAsync(
                session.UserId,
                slot,
                index,
                result.Data,
                result.Hash,
                result.Width,
                result.Height,
                Math.Max(0, _cfg.GetCVar(ClawCCVars.ReferenceImagesMaxPerPlayer)),
                Math.Max(0L, _cfg.GetCVar(ClawCCVars.ReferenceImagesMaxStoredKbPerPlayer)) * 1024L);

            if (error == ReferenceImageError.None)
            {
                _cache.Remove(oldHashes[index]);

                _adminLog.Add(LogType.CharacterReferenceImage,
                    LogImpact.Low,
                    $"{session:player} uploaded reference image {index} ({(CharacterReferenceImages.IsNsfwSlot(index) ? "NSFW" : "Detail")}) for character slot {slot}: {result.Width}x{result.Height}, {result.Data.Length} bytes, hash {result.Hash}");
            }

            await SendSlotState(session, slot, index, error);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Reference image upload from {session.Name} failed: {e}");
            await SendSlotState(session, slot, index, ReferenceImageError.ServerError);
        }
        finally
        {
            state.Busy = false;
            _processingNow--;
        }
    }

    private ReferenceImageError CheckCanUpload(ICommonSession session, int slot, int index, int length, UserState state)
    {
        if (!_cfg.GetCVar(ClawCCVars.ReferenceImagesEnabled))
            return ReferenceImageError.Disabled;

        if (!CharacterReferenceImages.IsValidSlot(index))
            return ReferenceImageError.InvalidSlot;

        if (CharacterReferenceImages.IsNsfwSlot(index) && !_cfg.GetCVar(ClawCCVars.SexualInterestsEnabled))
            return ReferenceImageError.Disabled;

        if (!HasEnoughPlaytime(session))
            return ReferenceImageError.NotEnoughPlaytime;

        if (!IsSavedCharacterSlot(session.UserId, slot))
            return ReferenceImageError.CharacterNotSaved;

        if (length <= 0 || length > Math.Max(1, _cfg.GetCVar(ClawCCVars.ReferenceImageMaxUploadKb)) * 1024)
            return ReferenceImageError.TooLarge;

        if (state.Busy)
            return ReferenceImageError.Busy;

        var now = _timing.RealTime;

        // Per account (survives reconnects).
        if (_uploadHistory.TryGetValue(session.UserId, out var history))
        {
            history.Prune(now, LongUploadWindow);

            var cooldown = TimeSpan.FromSeconds(Math.Max(0, _cfg.GetCVar(ClawCCVars.ReferenceImagesUploadCooldownSeconds)));
            if (history.Uploads.Count > 0 && now - history.Uploads.Last() < cooldown)
                return ReferenceImageError.RateLimited;

            if (history.CountSince(now - ShortUploadWindow) >= Math.Max(1, _cfg.GetCVar(ClawCCVars.ReferenceImagesUploadsPer10Minutes))
                || history.Uploads.Count >= Math.Max(1, _cfg.GetCVar(ClawCCVars.ReferenceImagesUploadsPerHour)))
            {
                return ReferenceImageError.RateLimited;
            }
        }

        // Server-wide, so many players at once can't pile up decoding work.
        while (_serverUploads.TryPeek(out var time) && now - time > ServerUploadWindow)
        {
            _serverUploads.Dequeue();
        }

        if (_processingNow >= Math.Max(1, _cfg.GetCVar(ClawCCVars.ReferenceImagesMaxConcurrentProcessing))
            || _serverUploads.Count >= Math.Max(1, _cfg.GetCVar(ClawCCVars.ReferenceImagesServerUploadsPerMinute)))
        {
            return ReferenceImageError.ServerBusy;
        }

        return ReferenceImageError.None;
    }

    /// <summary>
    /// Counts an upload attempt against the account and the server, whether or not the image turns out valid:
    /// a stream of broken files costs decoding time too.
    /// </summary>
    private void RecordUpload(NetUserId userId)
    {
        var now = _timing.RealTime;

        if (!_uploadHistory.TryGetValue(userId, out var history))
        {
            // Keep the table small: forget accounts with nothing in the last hour.
            if (_uploadHistory.Count >= 256)
            {
                foreach (var (id, old) in _uploadHistory.ToArray())
                {
                    old.Prune(now, LongUploadWindow);
                    if (old.Uploads.Count == 0)
                        _uploadHistory.Remove(id);
                }
            }

            history = new UploadHistory();
            _uploadHistory[userId] = history;
        }

        history.Uploads.Enqueue(now);
        _serverUploads.Enqueue(now);
    }

    private async void OnDelete(MsgReferenceImageDelete msg)
    {
        if (!_players.TryGetSessionByChannel(msg.MsgChannel, out var session))
            return;

        var slot = msg.CharacterSlot;
        var index = (int) msg.ImageIndex;
        var state = GetState(session.UserId);

        if (!state.SmallRequests.TryTake(_timing.RealTime))
        {
            await SendSlotState(session, slot, index, ReferenceImageError.RateLimited);
            return;
        }

        if (!CharacterReferenceImages.IsValidSlot(index))
        {
            await SendSlotState(session, slot, index, ReferenceImageError.InvalidSlot);
            return;
        }

        if (!IsSavedCharacterSlot(session.UserId, slot))
        {
            await SendSlotState(session, slot, index, ReferenceImageError.CharacterNotSaved);
            return;
        }

        try
        {
            var (oldHashes, _) = await _db.GetReferenceImageHashesAsync(session.UserId, slot);
            if (await _db.DeleteReferenceImageAsync(session.UserId, slot, index))
            {
                _cache.Remove(oldHashes[index]);
                _adminLog.Add(LogType.CharacterReferenceImage,
                    LogImpact.Low,
                    $"{session:player} removed reference image {index} from character slot {slot}");
            }

            await SendSlotState(session, slot, index, ReferenceImageError.None);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Reference image delete from {session.Name} failed: {e}");
            await SendSlotState(session, slot, index, ReferenceImageError.ServerError);
        }
    }

    private async void OnSlotRequest(MsgReferenceImageSlotRequest msg)
    {
        if (!_players.TryGetSessionByChannel(msg.MsgChannel, out var session))
            return;

        if (!GetState(session.UserId).SmallRequests.TryTake(_timing.RealTime))
            return;

        try
        {
            await SendSlotState(session, msg.CharacterSlot, -1, ReferenceImageError.None);
        }
        catch (Exception e)
        {
            _sawmill.Error($"Reference image slot request from {session.Name} failed: {e}");
        }
    }

    private async Task SendSlotState(ICommonSession session, int slot, int resultIndex, ReferenceImageError error)
    {
        var hashes = new string[CharacterReferenceImages.SlotCount];
        Array.Fill(hashes, string.Empty);
        var used = 0;

        if (IsSavedCharacterSlot(session.UserId, slot))
            (hashes, used) = await _db.GetReferenceImageHashesAsync(session.UserId, slot);

        if (session.Status == SessionStatus.Disconnected)
            return;

        _net.ServerSendMessage(new MsgReferenceImageSlotState
        {
            CharacterSlot = slot,
            Hashes = hashes,
            ResultIndex = resultIndex,
            Error = error,
            UsedCount = used,
        }, session.Channel);
    }

    #endregion

    #region Serving images

    private async void OnImageRequest(MsgReferenceImageRequest msg)
    {
        if (!_players.TryGetSessionByChannel(msg.MsgChannel, out var session))
            return;

        var hash = msg.Hash;
        if (!CharacterReferenceImages.IsValidHash(hash))
            return;

        var state = GetState(session.UserId);
        if (!state.Requests.TryTake(_timing.RealTime) || state.PendingFetches >= MaxPendingFetches)
        {
            // Tell the client so it can retry later instead of waiting forever.
            SendImage(session, hash, Array.Empty<byte>());
            return;
        }

        state.PendingFetches++;
        try
        {
            var data = await GetServableImage(session, hash);
            if (data is { Length: > 0 } && !state.Bytes.TryTake(_timing.RealTime, data.Length))
                data = null; // over the byte budget: the client retries later, as with the request limit
            SendImage(session, hash, data ?? Array.Empty<byte>());
        }
        catch (Exception e)
        {
            _sawmill.Error($"Reference image request from {session.Name} failed: {e}");
            SendImage(session, hash, Array.Empty<byte>());
        }
        finally
        {
            state.PendingFetches--;
        }
    }

    private async Task<byte[]?> GetServableImage(ICommonSession session, string hash)
    {
        if (!_cfg.GetCVar(ClawCCVars.ReferenceImagesEnabled))
            return null;

        // Anyone may see images attached to a character that is in the game right now.
        if (IsAttachedToAnyCharacter(hash))
        {
            if (_cache.TryGet(hash, out var cached))
                return cached;

            var data = await _db.GetReferenceImageDataAsync(hash, owner: null);
            if (data != null)
                _cache.Add(hash, data);

            return data;
        }

        // Otherwise only the owner (character editor previews).
        return await _db.GetReferenceImageDataAsync(hash, session.UserId);
    }

    private bool IsAttachedToAnyCharacter(string hash)
    {
        var nsfwAllowed = _cfg.GetCVar(ClawCCVars.SexualInterestsEnabled);
        var query = _entMan.EntityQueryEnumerator<DetailExaminableComponent>();
        while (query.MoveNext(out var comp))
        {
            if (comp.DetailImages.Contains(hash))
                return true;

            if (nsfwAllowed && comp.NsfwImages.Contains(hash))
                return true;
        }

        return false;
    }

    private void SendImage(ICommonSession session, string hash, byte[] data)
    {
        if (session.Status == SessionStatus.Disconnected)
            return;

        _net.ServerSendMessage(new MsgReferenceImageData { Hash = hash, Data = data }, session.Channel);
    }

    #endregion

    #region Helpers used by systems and commands

    /// <summary>
    /// Hashes for a character slot, or null if images are disabled.
    /// </summary>
    public async Task<string[]?> GetHashesForSlot(NetUserId userId, int slot)
    {
        if (!_cfg.GetCVar(ClawCCVars.ReferenceImagesEnabled))
            return null;

        var (hashes, _) = await _db.GetReferenceImageHashesAsync(userId, slot);
        return hashes;
    }

    /// <summary>
    /// Admin moderation: deletes a player's images (all, or one character slot's) and takes them off any
    /// character currently in the game.
    /// </summary>
    public async Task<int> ClearImages(NetUserId userId, int? slot)
    {
        var removed = await _db.ClearReferenceImagesAsync(userId, slot);
        ForgetImages(removed.OrphanedHashes);
        return removed.Images;
    }

    /// <summary>
    /// Drops images that no longer exist in the database from the cache and from every character in the round.
    /// Only pass hashes no remaining image uses: another player may have uploaded the exact same picture.
    /// </summary>
    private void ForgetImages(List<string> orphanedHashes)
    {
        if (orphanedHashes.Count == 0)
            return;

        var set = new HashSet<string>(orphanedHashes);
        foreach (var hash in set)
        {
            _cache.Remove(hash);
        }

        var query = _entMan.EntityQueryEnumerator<DetailExaminableComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            var changed = comp.DetailImages.RemoveAll(set.Contains) > 0;
            changed |= comp.NsfwImages.RemoveAll(set.Contains) > 0;
            if (changed)
                _entMan.Dirty(uid, comp);
        }
    }

    private bool HasEnoughPlaytime(ICommonSession session)
    {
        if (!_playTime.TryGetTrackerTimes(session, out var times))
            return false;

        times.TryGetValue(PlayTimeTrackingShared.TrackerOverall, out var overall);
        return overall >= TimeSpan.FromMinutes(Math.Max(0, _cfg.GetCVar(ClawCCVars.ReferenceImagesMinPlaytimeMinutes)));
    }

    private bool IsSavedCharacterSlot(NetUserId userId, int slot)
    {
        return _prefs.TryGetCachedPreferences(userId, out var prefs) && prefs.Characters.ContainsKey(slot);
    }

    private UserState GetState(NetUserId userId)
    {
        if (!_users.TryGetValue(userId, out var state))
        {
            var now = _timing.RealTime;
            state = new UserState
            {
                Requests = new TokenBucket(RequestBucketSize, RequestRefillPerSecond, now),
                SmallRequests = new TokenBucket(SmallRequestBucketSize, SmallRequestRefillPerSecond, now),
                Bytes = new TokenBucket(ByteBucketSize, ByteRefillPerSecond, now),
            };
            _users[userId] = state;
        }

        return state;
    }

    #endregion

    private sealed class UploadHistory
    {
        public readonly Queue<TimeSpan> Uploads = new();

        public void Prune(TimeSpan now, TimeSpan window)
        {
            while (Uploads.TryPeek(out var time) && now - time > window)
            {
                Uploads.Dequeue();
            }
        }

        public int CountSince(TimeSpan since)
        {
            var count = 0;
            foreach (var time in Uploads)
            {
                if (time >= since)
                    count++;
            }

            return count;
        }
    }

    private sealed class UserState
    {
        public bool Busy;
        public int PendingFetches;
        public TokenBucket Requests = default!;
        public TokenBucket SmallRequests = default!;
        public TokenBucket Bytes = default!; // Claw Command - image bytes served
    }

    private sealed class TokenBucket
    {
        private readonly float _capacity;
        private readonly float _refillPerSecond;
        private float _tokens;
        private TimeSpan _last;

        public TokenBucket(float capacity, float refillPerSecond, TimeSpan now)
        {
            _capacity = capacity;
            _refillPerSecond = refillPerSecond;
            _tokens = capacity;
            _last = now;
        }

        public bool TryTake(TimeSpan time, float amount = 1f)
        {
            _tokens = Math.Min(_capacity, _tokens + (float) (time - _last).TotalSeconds * _refillPerSecond);
            _last = time;

            if (_tokens < amount)
                return false;

            _tokens -= amount;
            return true;
        }
    }
}

/// <summary>
/// Claw Command - size-bounded least-recently-used cache of image bytes by hash.
/// </summary>
internal sealed class ReferenceImageCache(long maxBytes)
{
    private readonly Dictionary<string, LinkedListNode<(string Hash, byte[] Data)>> _map = new();
    private readonly LinkedList<(string Hash, byte[] Data)> _order = new();
    private long _bytes;

    public bool TryGet(string hash, out byte[] data)
    {
        if (_map.TryGetValue(hash, out var node))
        {
            _order.Remove(node);
            _order.AddFirst(node);
            data = node.Value.Data;
            return true;
        }

        data = Array.Empty<byte>();
        return false;
    }

    public void Add(string hash, byte[] data)
    {
        if (data.Length > maxBytes)
            return;

        Remove(hash);
        _map[hash] = _order.AddFirst((hash, data));
        _bytes += data.Length;

        while (_bytes > maxBytes && _order.Last is { } last)
        {
            Remove(last.Value.Hash);
        }
    }

    public void Remove(string? hash)
    {
        if (string.IsNullOrEmpty(hash) || !_map.Remove(hash, out var node))
            return;

        _order.Remove(node);
        _bytes -= node.Value.Data.Length;
    }
}
