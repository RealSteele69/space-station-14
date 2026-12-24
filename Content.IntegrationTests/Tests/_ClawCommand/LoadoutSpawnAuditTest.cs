// Claw Command - spawns player characters exactly like the game does and checks that every item a selected loadout
// gives actually reaches them: worn, in hand, in their bags, or (when the backpack is full) at their feet on the
// spawn point - never nowhere. Covers every loadout
// picked on its own, every job's defaults on every round-start species, and (reported only) a player who picks as
// much as every group allows.

#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Preferences.Loadouts;
using Content.Shared.Roles;
using Content.Shared.Station.Systems;
using Content.Shared.Clothing;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand;

[TestFixture]
public sealed class LoadoutSpawnAuditTest
{
    private sealed record Expected(string Proto, string? Slot, string Source);

    [Test]
    public async Task Audit()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var map = await pair.CreateTestMap();
        var report = new List<string>();
        var failures = new SortedDictionary<string, int>();

        await server.WaitAssertion(() =>
        {
            var spawning = entMan.System<StationSpawningSystem>();
            var inventory = entMan.System<InventorySystem>();
            var lookup = entMan.System<EntityLookupSystem>();
            var xformSys = entMan.System<SharedTransformSystem>();

            List<Expected> ExpectedOf(LoadoutPrototype loadout)
            {
                var list = new List<Expected>();
                void Add(IEquipmentLoadout? gear)
                {
                    if (gear == null)
                        return;
                    foreach (var (slot, proto) in gear.Equipment)
                        list.Add(new Expected(proto, slot, loadout.ID));
                    foreach (var (_, protos) in gear.Storage)
                        list.AddRange(protos.Select(p => new Expected(p, null, loadout.ID)));
                    list.AddRange(gear.Inhand.Select(p => new Expected(p, null, loadout.ID)));
                }

                if (loadout.StartingGear is { } sg && protoMan.TryIndex(sg, out var sgProto))
                    Add(sgProto);
                Add(loadout);
                return list;
            }

            var spot = 0;
            // Spawns the character, checks every expected item, cleans up. Returns problems found.
            List<string> Check(string species, JobPrototype job, RoleLoadout loadout, List<Expected> expected)
            {
                var coords = new EntityCoordinates(map.Grid, 0.5f + (spot++ % 40) * 3, 0.5f);
                var profile = HumanoidCharacterProfile.DefaultWithSpecies(species).WithLoadout(loadout);
                var mob = spawning.SpawnPlayerMob(coords, job.ID, profile, null);

                var problems = new List<string>();
                var near = lookup.GetEntitiesInRange(coords, 1.5f, LookupFlags.Uncontained | LookupFlags.Dynamic | LookupFlags.Sundries)
                    .Where(e => e != mob).ToList();
                var owned = new List<EntityUid>();
                // Collect everything the mob owns.
                var stack = new Stack<EntityUid>();
                stack.Push(mob);
                while (stack.Count > 0)
                {
                    var e = stack.Pop();
                    var children = entMan.GetComponent<TransformComponent>(e).ChildEnumerator;
                    while (children.MoveNext(out var child))
                    {
                        owned.Add(child);
                        stack.Push(child);
                    }
                }

                var ownedByProto = owned.GroupBy(e => entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID ?? "")
                    .ToDictionary(g => g.Key, g => g.Count());
                var floorByProto = near.GroupBy(e => entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID ?? "")
                    .ToDictionary(g => g.Key, g => g.Count());

                foreach (var group in expected.GroupBy(x => x.Proto))
                {
                    var want = group.Count();
                    var have = ownedByProto.GetValueOrDefault(group.Key);
                    if (have >= want)
                    {
                        // Worn where it should be?
                        foreach (var e in group.Where(x => x.Slot != null))
                        {
                            if (!inventory.TryGetSlotEntity(mob, e.Slot!, out var worn)
                                || entMan.GetComponent<MetaDataComponent>(worn.Value).EntityPrototype?.ID != e.Proto)
                            {
                                problems.Add($"not worn in {e.Slot} (carried instead): {e.Proto} [{e.Source}]");
                            }
                        }

                        continue;
                    }

                    var onFloor = floorByProto.GetValueOrDefault(group.Key);
                    var slot = group.First().Slot;
                    var slotExists = slot == null || inventory.TryGetSlot(mob, slot, out _);
                    var why = onFloor > 0 ? "left on the floor"
                        : !slotExists ? $"never spawned (no {slot} slot)"
                        : "never spawned / deleted";
                    problems.Add($"{why}: {group.Key} [{group.First().Source}]{(slot != null ? $" slot {slot}" : "")}");
                }

                entMan.DeleteEntity(mob);
                foreach (var e in near)
                {
                    if (!entMan.Deleted(e))
                        entMan.DeleteEntity(e);
                }

                return problems;
            }

            void Fail(string mode, string species, string job, IEnumerable<string> problems)
            {
                foreach (var p in problems)
                {
                    var key = $"{mode} | {p}";
                    failures[key] = failures.GetValueOrDefault(key) + 1;
                }
            }

            var jobs = protoMan.EnumeratePrototypes<JobPrototype>()
                .Where(j => j.JobEntity == null && protoMan.HasIndex<RoleLoadoutPrototype>(LoadoutSystem.GetJobPrototype(j.ID)))
                .OrderBy(j => j.ID).ToList();
            var species = protoMan.EnumeratePrototypes<SpeciesPrototype>().Where(s => s.RoundStart).Select(s => s.ID).OrderBy(s => s).ToList();
            report.Add($"{jobs.Count} jobs with loadouts, {species.Count} round-start species");

            RoleLoadout Defaults(string roleId, string sp)
            {
                var rl = new RoleLoadout(roleId);
                rl.SetDefault(HumanoidCharacterProfile.DefaultWithSpecies(sp), null, protoMan, force: true);
                return rl;
            }

            // 1. Every loadout picked on its own (on top of the job's defaults), on a human. Each loadout once.
            var seen = new HashSet<string>();
            var singles = 0;
            foreach (var job in jobs)
            {
                var roleId = LoadoutSystem.GetJobPrototype(job.ID);
                var role = protoMan.Index<RoleLoadoutPrototype>(roleId);
                foreach (var groupId in role.Groups)
                {
                    if (!protoMan.TryIndex(groupId, out var group))
                        continue;
                    foreach (var lid in group.Loadouts)
                    {
                        if (!seen.Add(lid) || !protoMan.TryIndex(lid, out var lp))
                            continue;
                        var rl = Defaults(roleId, "Human");
                        rl.SelectedLoadouts[groupId] = new List<Loadout> { new() { Prototype = lid } };
                        singles++;
                        Fail("single pick", "Human", job.ID, Check("Human", job, rl, ExpectedOf(lp)));
                    }
                }
            }
            report.Add($"single picks spawned: {singles}");

            // 2. Every job's defaults on every round-start species.
            foreach (var sp in species)
            foreach (var job in jobs)
            {
                var roleId = LoadoutSystem.GetJobPrototype(job.ID);
                var rl = Defaults(roleId, sp);
                var expected = rl.SelectedLoadouts.Values.SelectMany(l => l)
                    .SelectMany(l => protoMan.TryIndex(l.Prototype, out var lp) ? ExpectedOf(lp) : new List<Expected>()).ToList();
                Fail($"defaults {sp}", sp, job.ID, Check(sp, job, rl, expected));
            }

            // 3. A player who picks as much as every group allows (first loadouts of each group), per job, human.
            foreach (var job in jobs)
            {
                var roleId = LoadoutSystem.GetJobPrototype(job.ID);
                var role = protoMan.Index<RoleLoadoutPrototype>(roleId);
                var rl = Defaults(roleId, "Human");
                foreach (var groupId in role.Groups)
                {
                    if (!protoMan.TryIndex(groupId, out var group) || group.Loadouts.Count == 0)
                        continue;
                    var take = Math.Max(1, Math.Min(group.MaxLimit, group.Loadouts.Count));
                    rl.SelectedLoadouts[groupId] = group.Loadouts.Take(take).Select(l => new Loadout { Prototype = l }).ToList();
                }

                var expected = rl.SelectedLoadouts.Values.SelectMany(l => l)
                    .SelectMany(l => protoMan.TryIndex(l.Prototype, out var lp) ? ExpectedOf(lp) : new List<Expected>()).ToList();
                var problems = Check("Human", job, rl, expected);
                report.Add($"everything-picked {job.ID}: {expected.Count} items, {problems.Count} problems");
                Fail("everything picked", "Human", job.ID, problems);
            }
        });

        foreach (var line in report)
            TestContext.Out.WriteLine(line);
        TestContext.Out.WriteLine($"=== {failures.Count} distinct problems ===");
        foreach (var (k, n) in failures)
            TestContext.Out.WriteLine($"{n,4}x {k}");

        // Carrying an item because its slot is taken (two picks for one slot) or missing (shoes on a diona) is fine,
        // and so is overflow from a full backpack landing at the player's feet; an item that never arrives is not.
        var lost = failures.Keys.Where(k => k.Contains("never spawned")).ToList();
        Assert.That(lost, Is.Empty, "Selected loadout gear not ending up on the player:\n" + string.Join("\n", lost));

        await pair.CleanReturnAsync();
    }
}
