// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._ClawCommand.Economy;
using Content.Shared.Cargo.Components;
using Content.Shared.EntityTable;
using Robust.Shared.Network;
using Robust.Shared.Network.Messages;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.Markdown;
using Robust.Shared.Serialization.Markdown.Mapping;
using Robust.Shared.Serialization.Markdown.Sequence;
using Robust.Shared.Serialization.Markdown.Value;

namespace Content.Server._ClawCommand.Administration;

/// <summary>
/// Everything a staff member brings into the world is staff-made, however they did it: the spawn menu (see
/// OnPlacement), the spawn command, toolshed, loading grids or maps, giving outfits, or invoking code through view
/// variables. While such a command runs, every entity it creates is collected; afterwards they are all marked as
/// spawned by hand (worth nothing at cargo, no bounty credit, never earned material, and ore mined from them isn't
/// earned either), any spesos among them go to staff's Discord like spawn-menu cash, and anything that can produce
/// spesos later (a cash present, a wallet fill, a spawner) is reported as such when it is spawned.
/// </summary>
public sealed partial class CriticalPlayerAlertSystem
{
    [Dependency] private MaterialProvenanceSystem _provenance = default!;

    /// <summary>
    /// Console commands that bring things into the world at a staff member's request. Toolshed pipelines (which
    /// aren't console commands) count too. Round-flow commands (starting, restarting, joining) don't, so the station
    /// and players' own gear are never marked.
    /// </summary>
    private static readonly HashSet<string> StaffSpawnCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        "spawn",
        "loadgrid",
        "loadmap",
        "mapping",
        "setoutfit",
        "boxstack",
        "ftldisk",
        "polymorph",
    };

    private List<EntityUid>? _staffCreated;
    private int _captureDepth;

    /// <summary>
    /// For each entity prototype: whether spawning it can put spesos into the world, now or later.
    /// </summary>
    private readonly Dictionary<string, bool> _cashSource = new();
    private HashSet<string>? _cashPrototypes;

    private bool IsCapturing => _captureDepth > 0;

    /// <summary>
    /// Prototypes changed: what can produce cash is worked out again (called from the one reload handler).
    /// </summary>
    private void ClearCashSources()
    {
        _cashSource.Clear();
        _cashPrototypes = null;
    }

    private bool IsStaffAction(ICommonSession session, NetMessage msg)
    {
        return _adminManager.IsAdmin(session);
    }

    private bool IsStaffSpawningCommand(ICommonSession session, NetMessage msg)
    {
        if (msg is not MsgConCmd { Text: { } text } || !_adminManager.IsAdmin(session))
            return false;

        var first = text.TrimStart().Split(' ', 2)[0];
        if (StaffSpawnCommands.Contains(first))
            return true;

        // Toolshed: anything that isn't a console command, and pipelines that spawn, polymorph or replace.
        return !_console.AvailableCommands.ContainsKey(first)
               || text.Contains("spawn", StringComparison.OrdinalIgnoreCase)
               || text.Contains("polymorph", StringComparison.OrdinalIgnoreCase)
               || text.Contains("replace", StringComparison.OrdinalIgnoreCase);
    }

    private void BeginStaffCapture()
    {
        if (_captureDepth++ > 0)
            return;

        _staffCreated = new List<EntityUid>();
        EntityManager.EntityInitialized += OnStaffEntityInitialized;
    }

    private List<EntityUid> EndStaffCapture()
    {
        if (--_captureDepth > 0)
            return new List<EntityUid>();

        EntityManager.EntityInitialized -= OnStaffEntityInitialized;
        var created = _staffCreated ?? new List<EntityUid>();
        _staffCreated = null;
        return created;
    }

    private void OnStaffEntityInitialized(Entity<MetaDataComponent> ent)
    {
        _staffCreated?.Add(ent.Owner);
    }

    /// <summary>
    /// What one staff command created: all of it is marked as spawned by hand, spesos in it are reported, and so is
    /// anything that can produce spesos later.
    /// </summary>
    private void OnStaffCreated(ICommonSession session, List<EntityUid> created)
    {
        var set = new HashSet<EntityUid>(created);
        var cash = 0;
        var bills = new Dictionary<string, int>();
        var holders = new Dictionary<string, int>();
        var sources = new Dictionary<string, int>();

        foreach (var uid in created)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            _provenance.MarkAdminSpawned(uid);

            if (HasComp<CashComponent>(uid))
            {
                cash += CashValue(uid);
                var bill = MetaData(uid).EntityPrototype?.ID ?? "SpaceCash";
                bills[bill] = bills.GetValueOrDefault(bill) + 1;

                // What it came in, if the command made that too: "1x BriefcaseSyndieLobbyingBundleFilled".
                if (TopCreated(uid, set) is { } top && top != uid)
                {
                    var holder = MetaData(top).EntityPrototype?.ID ?? Name(top);
                    holders[holder] = holders.GetValueOrDefault(holder) + 1;
                }

                continue;
            }

            // Only the outermost things made, so a crate of presents is one report, not one per present.
            if (set.Contains(Transform(uid).ParentUid))
                continue;

            if (MetaData(uid).EntityPrototype?.ID is { } proto && CollectCash(uid, new Dictionary<string, int>(), 0) == 0 && CanProduceCash(proto))
                sources[proto] = sources.GetValueOrDefault(proto) + 1;
        }

        if (cash > 0)
            AddCashReport(session, created.First(e => !TerminatingOrDeleted(e)), cash, bills, holders);

        foreach (var (proto, count) in sources)
        {
            ReportMoney(session, Loc.GetString("bank-admin-money-cash-source", ("count", count), ("what", proto)));
        }
    }

    /// <summary>
    /// The outermost entity above this one that the same command created.
    /// </summary>
    private EntityUid? TopCreated(EntityUid uid, HashSet<EntityUid> set)
    {
        var top = uid;
        for (var i = 0; i < 16; i++)
        {
            var parent = Transform(top).ParentUid;
            if (!parent.IsValid() || !set.Contains(parent))
                break;

            top = parent;
        }

        return top;
    }

    /// <summary>
    /// A spawn-menu spawn that holds no spesos yet but can produce them later (a cash present, a wallet fill...).
    /// </summary>
    private void ReportCashSource(ICommonSession session, EntityUid spawned)
    {
        if (MetaData(spawned).EntityPrototype?.ID is not { } proto
            || CollectCash(spawned, new Dictionary<string, int>(), 0) > 0
            || !CanProduceCash(proto))
        {
            return;
        }

        ReportMoney(session, Loc.GetString("bank-admin-money-cash-source", ("count", 1), ("what", proto)));
    }

    /// <summary>
    /// Whether spawning this entity prototype can put spesos into the world, at once or later: it is cash, or its
    /// data names cash, an entity table with cash in it, or another entity that can (fills, presents, spawners,
    /// what it drops when broken...). Worked out from the prototypes once and remembered.
    /// </summary>
    private bool CanProduceCash(string proto, int depth = 0)
    {
        if (_cashSource.TryGetValue(proto, out var known))
            return known;

        _cashPrototypes ??= _proto.EnumeratePrototypes<EntityPrototype>()
            .Where(p => p.Components.ContainsKey("Cash"))
            .Select(p => p.ID)
            .ToHashSet();

        if (_cashPrototypes.Contains(proto))
            return _cashSource[proto] = true;

        if (depth > 5 || !_proto.TryGetMapping(typeof(EntityPrototype), proto, out var mapping))
            return false;

        // Cycles: an entity that leads back to itself produces nothing new.
        _cashSource[proto] = false;
        var result = NodeProducesCash(mapping, proto, depth);
        _cashSource[proto] = result;
        return result;
    }

    private bool TableProducesCash(string table, int depth)
    {
        var key = "table:" + table;
        if (_cashSource.TryGetValue(key, out var known))
            return known;

        if (depth > 5 || !_proto.TryGetMapping(typeof(EntityTablePrototype), table, out var mapping))
            return false;

        _cashSource[key] = false;
        var result = NodeProducesCash(mapping, table, depth);
        _cashSource[key] = result;
        return result;
    }

    private bool NodeProducesCash(DataNode node, string self, int depth)
    {
        switch (node)
        {
            case ValueDataNode value:
                return ValueProducesCash(value.Value, self, depth);
            case SequenceDataNode sequence:
                foreach (var child in sequence)
                {
                    if (NodeProducesCash(child, self, depth))
                        return true;
                }

                return false;
            case MappingDataNode map:
                foreach (var (key, child) in map)
                {
                    // Skip what it inherits from and its name: parents are already merged in.
                    if (key is "parent" or "id" or "name" or "description" or "suffix")
                        continue;

                    if (ValueProducesCash(key, self, depth) || NodeProducesCash(child, self, depth))
                        return true;
                }

                return false;
            default:
                return false;
        }
    }

    private bool ValueProducesCash(string value, string self, int depth)
    {
        if (value.Length == 0 || value == self)
            return false;

        if (_cashPrototypes!.Contains(value))
            return true;

        if (_proto.HasIndex<EntityTablePrototype>(value))
            return TableProducesCash(value, depth + 1);

        return _proto.HasIndex<EntityPrototype>(value) && CanProduceCash(value, depth + 1);
    }
}
