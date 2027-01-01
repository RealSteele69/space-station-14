// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Text.Json;
using Content.Server._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Robust.Shared.ContentPack;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;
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
    [Dependency] private IPrototypeManager _proto = default!;

    private static readonly ResPath Root = new("/ship_saves");

    /// <summary>
    /// Written once the legacy price restore has run; its presence is what makes it happen only once, ever.
    /// </summary>
    private static readonly ResPath PriceRestoreMarker = Root / "price_restore_done.json";
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Dictionary<NetUserId, List<SavedShipRecord>> _indexCache = new();

    private IWritableDirProvider Data => _resources.UserData;

    public override void Initialize()
    {
        base.Initialize();
        RestoreLegacyPricesOnce();
    }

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

    /// <summary>
    /// One line of what the restore did, kept in the marker file so staff can check it afterwards.
    /// </summary>
    public sealed record RestoredPrice(Guid User, string ShipId, string Name, string Vessel, int Price);

    /// <summary>
    /// Ships saved before the purchase price was kept (2026-12-30) have a price of 0 in storage, so they never sold
    /// for anything. The first time the server starts with this in place, those get their price back, once, and the
    /// marker file says it's done: later starts don't touch storage again. Anything that fails leaves no marker, and
    /// the next start picks up where it stopped (restored ships no longer qualify).
    /// </summary>
    private void RestoreLegacyPricesOnce()
    {
        try
        {
            if (Data.Exists(PriceRestoreMarker))
                return;

            var audit = new List<RestoredPrice>();
            var restored = RestoreLegacyPrices(audit);

            Data.CreateDir(Root);
            Data.WriteAllText(PriceRestoreMarker,
                JsonSerializer.Serialize(new { Done = DateTime.UtcNow, Count = restored, Ships = audit }, JsonOptions));

            Log.Info($"Restored the purchase price of {restored} saved ships (one time). The list is in {PriceRestoreMarker}.");
        }
        catch (Exception e)
        {
            Log.Error($"Could not restore the prices of old saved ships; it will be tried again at the next start: {e}");
        }
    }

    /// <summary>
    /// Gives saved ships that have no price and no recorded model the listed price of the model their name says
    /// they are, and records that model. Only ships with nothing recorded qualify: ships saved as custom builds or
    /// free ones carry a model of their own, and bought ones a price, so none of those is touched. A name two
    /// models share at different prices is skipped. Returns how many ships were restored.
    /// </summary>
    public int RestoreLegacyPrices(List<RestoredPrice>? audit = null)
    {
        var byName = new Dictionary<string, (string Id, int Price)>(StringComparer.OrdinalIgnoreCase);
        var ambiguous = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var vessel in _proto.EnumeratePrototypes<VesselPrototype>())
        {
            if (vessel.Abstract || vessel.Price <= 0 || string.IsNullOrWhiteSpace(vessel.Name))
                continue;

            if (byName.TryGetValue(vessel.Name, out var known))
            {
                if (known.Price != vessel.Price)
                    ambiguous.Add(vessel.Name);

                continue;
            }

            byName[vessel.Name] = (vessel.ID, vessel.Price);
        }

        var restored = 0;
        foreach (var user in UsersWithSaves())
        {
            var index = new List<SavedShipRecord>(LoadIndex(user));
            var changed = false;
            for (var i = 0; i < index.Count; i++)
            {
                var record = index[i];
                if (record.PurchasePrice > 0 || record.VesselId != null)
                    continue;

                var model = ShipyardSystem.SplitName(record.Name).Name;
                if (ambiguous.Contains(model) || !byName.TryGetValue(model, out var vessel))
                    continue;

                index[i] = record with { PurchasePrice = vessel.Price, VesselId = vessel.Id };
                changed = true;
                restored++;
                audit?.Add(new RestoredPrice(user.UserId, record.Id, record.Name, vessel.Id, vessel.Price));
                Log.Info($"Restored the price of {record.Name} ({record.Id}) of {user}: {vessel.Id} at {vessel.Price}.");
            }

            if (changed)
                SaveIndex(user, index);
        }

        return restored;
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
