// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.ShipSaves;

/// <summary>
/// One saved ship in a player's storage.
/// </summary>
/// <param name="PurchasePrice">What the owner paid for the ship; 0 if it was free or registered (it can't be sold).</param>
/// <param name="PurchaseHullValue">What its bolted-down structure was worth when bought, for the sale price.</param>
public sealed record SavedShipRecord(string Id, string Name, DateTime SavedAt, int Value, int LoadCost, long Bytes, int PurchasePrice = 0, int PurchaseHullValue = 0, string? VesselId = null);

/// <summary>
/// Players' saved ships, kept by the server in its user data folder: <c>ship_saves/&lt;player id&gt;/</c>,
/// one YAML file per ship plus an index. Clients never send or receive ship files, so nothing a client
/// does can change what a saved ship contains.
/// </summary>
public sealed partial class ShipStorageSystem : EntitySystem
{
    [Dependency] private IResourceManager _resources = default!;

    private static readonly ResPath Root = new("/ship_saves");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Dictionary<NetUserId, List<SavedShipRecord>> _indexCache = new();

    private IWritableDirProvider Data => _resources.UserData;

    private static ResPath UserDir(NetUserId user) => Root / user.UserId.ToString("N");
    private static ResPath IndexPath(NetUserId user) => UserDir(user) / "index.json";
    private static ResPath ShipPath(NetUserId user, string id) => UserDir(user) / $"{id}.yml";

    /// <summary>
    /// Everyone who has saved ships (for the staff Economy panel).
    /// </summary>
    public List<NetUserId> UsersWithSaves()
    {
        var users = new List<NetUserId>();
        if (!Data.IsDir(Root))
            return users;

        foreach (var entry in Data.DirectoryEntries(Root))
        {
            if (Guid.TryParseExact(entry.TrimEnd('/'), "N", out var id))
                users.Add(new NetUserId(id));
        }

        return users;
    }

    /// <summary>
    /// The player's saved ships, newest first.
    /// </summary>
    public IReadOnlyList<SavedShipRecord> List(NetUserId user)
    {
        return LoadIndex(user);
    }

    public bool TryGet(NetUserId user, string id, [NotNullWhen(true)] out SavedShipRecord? record)
    {
        record = LoadIndex(user).FirstOrDefault(r => r.Id == id);
        return record != null;
    }

    /// <summary>
    /// Stores a ship. The id is made here, never taken from a client.
    /// </summary>
    public bool TryStore(NetUserId user, string name, int value, int loadCost, string yaml, [NotNullWhen(true)] out SavedShipRecord? record, int purchasePrice = 0, int purchaseHullValue = 0, string? vesselId = null)
    {
        record = null;
        try
        {
            Data.CreateDir(UserDir(user));
            var id = Guid.NewGuid().ToString("N");
            Data.WriteAllText(ShipPath(user, id), yaml);

            record = new SavedShipRecord(id, name, DateTime.UtcNow, value, loadCost, yaml.Length, purchasePrice, purchaseHullValue, vesselId);
            var index = new List<SavedShipRecord>(LoadIndex(user));
            index.Insert(0, record);
            SaveIndex(user, index);
            return true;
        }
        catch (Exception e)
        {
            Log.Error($"Could not store ship {name} for {user}: {e}");
            return false;
        }
    }

    /// <summary>
    /// Reads a stored ship's YAML. Only ids in the player's own index resolve, so a client-supplied id can
    /// never reach another file.
    /// </summary>
    public bool TryRead(NetUserId user, string id, [NotNullWhen(true)] out SavedShipRecord? record, [NotNullWhen(true)] out string? yaml)
    {
        yaml = null;
        if (!TryGet(user, id, out record))
            return false;

        if (Data.Exists(ShipPath(user, id)) && Data.TryReadAllText(ShipPath(user, id), out yaml))
            return true;

        Log.Warning($"Saved ship {id} of {user} is in the index but its file is missing; dropping it.");
        Remove(user, id);
        return false;
    }

    public bool Remove(NetUserId user, string id)
    {
        var index = new List<SavedShipRecord>(LoadIndex(user));
        var removed = index.RemoveAll(r => r.Id == id) > 0;
        if (!removed)
            return false;

        try
        {
            var path = ShipPath(user, id);
            if (Data.Exists(path))
                Data.Delete(path);
        }
        catch (Exception e)
        {
            Log.Error($"Could not delete saved ship file {id} of {user}: {e}");
        }

        SaveIndex(user, index);
        return true;
    }

    private List<SavedShipRecord> LoadIndex(NetUserId user)
    {
        if (_indexCache.TryGetValue(user, out var cached))
            return cached;

        var list = new List<SavedShipRecord>();
        try
        {
            if (Data.Exists(IndexPath(user)) && Data.TryReadAllText(IndexPath(user), out var json))
                list = JsonSerializer.Deserialize<List<SavedShipRecord>>(json, JsonOptions) ?? list;
        }
        catch (Exception e)
        {
            Log.Error($"Could not read the saved ship index of {user}: {e}");
        }

        list.Sort((a, b) => b.SavedAt.CompareTo(a.SavedAt));
        _indexCache[user] = list;
        return list;
    }

    private void SaveIndex(NetUserId user, List<SavedShipRecord> index)
    {
        _indexCache[user] = index;
        try
        {
            Data.CreateDir(UserDir(user));
            Data.WriteAllText(IndexPath(user), JsonSerializer.Serialize(index, JsonOptions));
        }
        catch (Exception e)
        {
            Log.Error($"Could not write the saved ship index of {user}: {e}");
        }
    }
}
