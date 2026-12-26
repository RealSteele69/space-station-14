// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.Components;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._ClawCommand.Lewd;

/// <summary>
///     Claw Command - what's left on a character after someone finished on them: where it landed, shown when they're
///     examined, until it dries off.
/// </summary>
[RegisterComponent, Access(typeof(LewdMessSystem))]
public sealed partial class LewdMessComponent : Component
{
    public readonly List<LewdMessEntry> Entries = new();
}

public sealed class LewdMessEntry
{
    /// <summary>
    ///     Already named for narration: "face", "black leather jacket".
    /// </summary>
    public string Part = string.Empty;

    /// <summary>
    ///     "cum" or "slick".
    /// </summary>
    public string Fluid = "cum";

    public float Amount;
    public TimeSpan Expires;
}

/// <summary>
///     Claw Command - someone finished inside this character. It stays a while and slowly leaks out onto the floor.
/// </summary>
[RegisterComponent, Access(typeof(LewdMessSystem))]
public sealed partial class LewdFilledComponent : Component
{
    public Solution Contents = new();
    public TimeSpan NextLeak;
}

/// <summary>
///     Runs <see cref="LewdMessComponent"/> and <see cref="LewdFilledComponent"/>.
/// </summary>
public sealed partial class LewdMessSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private InventorySystem _inventory = default!;
    [Dependency] private LewdReservoirSystem _reservoir = default!;

    /// <summary>
    ///     How much one body holds before the rest runs straight back out.
    /// </summary>
    public static readonly FixedPoint2 FilledCapacity = FixedPoint2.New(40);

    private static readonly TimeSpan MessLifetime = TimeSpan.FromMinutes(15);
    private const int MaxEntries = 8;

    private TimeSpan _nextUpdate;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LewdMessComponent, ExaminedEvent>(OnMessExamined);
        SubscribeLocalEvent<LewdFilledComponent, ExaminedEvent>(OnFilledExamined);
    }

    /// <summary>
    ///     Marks <paramref name="uid"/>'s <paramref name="part"/> (already named) with <paramref name="amount"/> units.
    /// </summary>
    public void AddMess(EntityUid uid, string part, string fluid, float amount)
    {
        var comp = EnsureComp<LewdMessComponent>(uid);
        var expires = _timing.CurTime + MessLifetime;
        foreach (var entry in comp.Entries)
        {
            if (entry.Part != part || entry.Fluid != fluid)
                continue;

            entry.Amount += amount;
            entry.Expires = expires;
            return;
        }

        if (comp.Entries.Count >= MaxEntries)
            comp.Entries.RemoveAt(0);

        comp.Entries.Add(new LewdMessEntry { Part = part, Fluid = fluid, Amount = amount, Expires = expires });
    }

    /// <summary>
    ///     Puts <paramref name="solution"/> inside <paramref name="uid"/>. Returns what didn't fit (empty if it all did).
    /// </summary>
    public Solution Fill(EntityUid uid, Solution solution)
    {
        var comp = EnsureComp<LewdFilledComponent>(uid);
        if (comp.NextLeak == TimeSpan.Zero)
            comp.NextLeak = _timing.CurTime + TimeSpan.FromSeconds(_random.NextFloat(15f, 25f));

        var room = FilledCapacity - comp.Contents.Volume;
        if (room <= FixedPoint2.Zero)
            return solution;

        var fits = solution.SplitSolution(FixedPoint2.Min(room, solution.Volume));
        comp.Contents.AddSolution(fits, null);
        return solution;
    }

    public float FilledAmount(EntityUid uid)
    {
        return TryComp<LewdFilledComponent>(uid, out var comp) ? comp.Contents.Volume.Float() : 0f;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + TimeSpan.FromSeconds(1);

        var filled = EntityQueryEnumerator<LewdFilledComponent>();
        while (filled.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextLeak)
                continue;

            comp.NextLeak = now + TimeSpan.FromSeconds(_random.NextFloat(15f, 25f));

            // A little at a time, more while there's a lot.
            var amount = FixedPoint2.Min(comp.Contents.Volume, FixedPoint2.New(MathF.Max(0.6f, comp.Contents.Volume.Float() * 0.18f)));
            var leaked = comp.Contents.SplitSolution(amount);
            _reservoir.Spill(uid, leaked);

            if (comp.Contents.Volume <= FixedPoint2.Epsilon)
                RemCompDeferred<LewdFilledComponent>(uid);
        }

        var messes = EntityQueryEnumerator<LewdMessComponent>();
        while (messes.MoveNext(out var uid, out var comp))
        {
            comp.Entries.RemoveAll(e => e.Expires <= now);
            if (comp.Entries.Count == 0)
                RemCompDeferred<LewdMessComponent>(uid);
        }
    }

    private void OnMessExamined(Entity<LewdMessComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Entries.Count == 0)
            return;

        using (args.PushGroup(nameof(LewdMessComponent)))
        {
            foreach (var fluid in new[] { "cum", "slick" })
            {
                var parts = new List<string>();
                var total = 0f;
                foreach (var entry in ent.Comp.Entries)
                {
                    if (entry.Fluid != fluid)
                        continue;

                    parts.Add(entry.Part);
                    total += entry.Amount;
                }

                if (parts.Count == 0)
                    continue;

                var amount = total >= 12f ? "lots" : total >= 4f ? "some" : "little";
                args.PushMarkup(Loc.GetString($"lewd-mess-examine-{fluid}-{amount}",
                    ("target", ent.Owner), ("parts", ListParts(parts))));
            }
        }
    }

    private void OnFilledExamined(Entity<LewdFilledComponent> ent, ref ExaminedEvent args)
    {
        var volume = ent.Comp.Contents.Volume.Float();
        if (volume < 2f || !args.IsInDetailsRange)
            return;

        // Only shows where nothing covers it.
        if (_inventory.TryGetSlotEntity(ent, "jumpsuit", out _) || _inventory.TryGetSlotEntity(ent, "outerClothing", out _))
            return;

        var amount = volume >= 20f ? "lots" : volume >= 8f ? "some" : "little";
        args.PushMarkup(Loc.GetString($"lewd-filled-examine-{amount}", ("target", ent.Owner)));
    }

    private string ListParts(List<string> parts)
    {
        return parts.Count switch
        {
            1 => parts[0],
            2 => Loc.GetString("lewd-mess-list-two", ("a", parts[0]), ("b", parts[1])),
            _ => Loc.GetString("lewd-mess-list-more", ("rest", string.Join(", ", parts.GetRange(0, parts.Count - 1))), ("last", parts[^1])),
        };
    }
}
