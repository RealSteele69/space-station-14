// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Fluids.EntitySystems;
using Content.Shared._ClawCommand.Lewd;
using Content.Shared._ClawCommand.SizeManipulation;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Content.Shared.GameTicking;
using Content.Shared.Humanoid;
using Content.Shared.Mobs.Systems;
using Content.Shared.Popups;
using Robust.Shared.Timing;

namespace Content.Server._ClawCommand.Lewd;

/// <summary>
///     Runs <see cref="LewdReservoirComponent"/>: a solution on the character that slowly refills with their fluid,
///     and gives up part of its contents (<see cref="LewdReservoirComponent.ReleaseFraction"/>) each time they climax.
/// </summary>
/// <remarks>
///     Storage, transfer and spilling all go through the normal solution container and puddle systems. Refilling
///     works like <c>SolutionRegenerationSystem</c>, but with a rate that follows the character's size, fertility
///     traits and chemicals, which that system's fixed per-tick amount can't do.
///     The owner (and only the owner) gets a small popup whenever their fullness changes level.
/// </remarks>
public sealed partial class LewdReservoirSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PuddleSystem _puddle = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;
    [Dependency] private SizeManipulationSystem _size = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PlayerSpawnCompleteEvent>(OnPlayerSpawnComplete);
        SubscribeLocalEvent<LewdReservoirComponent, MapInitEvent>(OnMapInit);
    }

    private void OnPlayerSpawnComplete(PlayerSpawnCompleteEvent ev)
    {
        EnsureReservoir(ev.Mob);
    }

    private void OnMapInit(Entity<LewdReservoirComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.NextUpdate = _timing.CurTime + ent.Comp.UpdateInterval;
    }

    #region Public API

    /// <summary>
    ///     Gives a humanoid character a full reservoir if they don't have one yet. Anyone with a penis marking fills
    ///     with cum, everyone else with natural lubricant.
    /// </summary>
    /// <returns>False if this isn't a humanoid character.</returns>
    public bool EnsureReservoir(EntityUid uid)
    {
        if (HasComp<LewdReservoirComponent>(uid))
            return true;

        if (LewdAnatomy.HasPenis(EntityManager, uid) is not { } hasPenis || !HasComp<HumanoidProfileComponent>(uid))
            return false;

        var comp = AddComp<LewdReservoirComponent>(uid);
        comp.Reagent = hasPenis ? "Cum" : "NaturalLubricant";
        comp.NextUpdate = _timing.CurTime + comp.UpdateInterval;

        var capacity = GetCapacity((uid, comp));
        _solution.EnsureSolution(uid, LewdReservoirComponent.SolutionName, out var solution);
        _solution.SetCapacity(solution, capacity);

        // Characters spawn rested.
        _solution.TryAddReagent(solution, comp.Reagent, capacity, out _, data: GetReagentData(uid));
        comp.LastFullness = LewdFullness.PentUp;
        return true;
    }

    /// <summary>
    ///     How full the reservoir is, 0 to 1. Zero for anyone without one.
    /// </summary>
    public float GetFillFraction(EntityUid uid)
    {
        if (!TryComp<LewdReservoirComponent>(uid, out var comp) || !TryGetSolution(uid, out var solution))
            return 0f;

        var capacity = GetCapacity((uid, comp));
        return capacity <= FixedPoint2.Zero ? 0f : Math.Clamp(solution.Value.Comp.Solution.Volume.Float() / capacity.Float(), 0f, 1f);
    }

    /// <summary>
    ///     Whether there's anything left to release.
    /// </summary>
    public bool HasAnythingLeft(EntityUid uid)
    {
        return TryGetSolution(uid, out var solution) && solution.Value.Comp.Solution.Volume > FixedPoint2.Zero;
    }

    /// <summary>
    ///     Releases part of the contents onto the floor under the character and tells them how full they now feel.
    /// </summary>
    /// <returns>False if there was nothing to release.</returns>
    public bool Release(EntityUid uid)
    {
        if (!TryTake(uid, out var released))
            return false;

        Spill(uid, released, CompOrNull<LewdReservoirComponent>(uid)?.MinVisibleRelease);
        return true;
    }

    /// <summary>
    ///     Takes what one climax gives up out of the reservoir (a fraction of what's there, never everything), for the
    ///     caller to put somewhere: on the floor, on or in a partner. Tells the owner how full they now feel.
    /// </summary>
    /// <returns>False if there was nothing to release.</returns>
    public bool TryTake(EntityUid uid, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Solution? released)
    {
        released = null;
        if (!EnsureReservoir(uid)
            || !TryComp<LewdReservoirComponent>(uid, out var comp)
            || !TryGetSolution(uid, out var solution))
        {
            return false;
        }

        var contents = solution.Value.Comp.Solution.Volume;
        if (contents <= FixedPoint2.Zero)
            return false;

        // Never everything at once: a fraction of whatever is there, so back-to-back attempts give less and less.
        var amount = FixedPoint2.Max(FixedPoint2.Epsilon, contents * comp.ReleaseFraction);
        released = _solution.SplitSolution(solution.Value, amount);

        ReportFullness((uid, comp), force: true);
        return true;
    }

    /// <summary>
    ///     Spills bodily fluid at <paramref name="at"/> as a lewd splatter. Tiny amounts don't leave anything you'd
    ///     notice on the floor.
    /// </summary>
    public void Spill(EntityUid at, Solution solution, FixedPoint2? minVisible = null)
    {
        if (solution.Volume < (minVisible ?? FixedPoint2.New(1)))
            return;

        // Lets the client draw it as a varied splatter and examine describe how much is there.
        if (_puddle.TrySpillAt(at, solution, out var puddle, sound: false))
            EnsureComp<LewdSplatterComponent>(puddle);
    }

    /// <summary>
    ///     "cum" or "slick": what the character's reservoir holds, for text keys.
    /// </summary>
    public string FluidKey(EntityUid uid)
    {
        return TryComp<LewdReservoirComponent>(uid, out var comp) && comp.Reagent != "Cum" ? "slick" : "cum";
    }

    /// <summary>
    ///     Shows the owner how full they feel. Used after releasing, and whenever refilling crosses a level.
    /// </summary>
    public void ReportFullness(Entity<LewdReservoirComponent> ent, bool force)
    {
        var fullness = GetFullness(GetFillFraction(ent));
        if (!force && fullness <= ent.Comp.LastFullness)
        {
            // Only report rising levels while refilling; drops only happen by releasing, which reports itself.
            ent.Comp.LastFullness = fullness;
            return;
        }

        ent.Comp.LastFullness = fullness;
        _popup.PopupEntity(Loc.GetString(GetFullnessLoc(fullness, ent.Comp.Reagent)), ent, ent, PopupType.Small);
    }

    #endregion

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<LewdReservoirComponent>();
        while (query.MoveNext(out var uid, out var comp))
        {
            if (now < comp.NextUpdate)
                continue;

            var elapsed = comp.UpdateInterval;
            comp.NextUpdate = now + comp.UpdateInterval;

            // The dead don't produce anything.
            if (_mobState.IsDead(uid) || !TryGetSolution(uid, out var solution))
                continue;

            var capacity = GetCapacity((uid, comp));
            UpdateCapacity(solution.Value, capacity);

            var soln = solution.Value.Comp.Solution;
            if (soln.Volume >= capacity)
            {
                comp.PendingRegen = 0f;
                ReportFullness((uid, comp), force: false);
                continue;
            }

            // Capacity / full refill time = the size-scaled base rate; traits and chemicals multiply it.
            var rate = capacity.Float() / (float) comp.FullRegenTime.TotalSeconds * GetRegenMultiplier(uid, now);
            comp.PendingRegen += rate * (float) elapsed.TotalSeconds;

            // Solutions work in 0.01u steps; keep the remainder for next time so slow rates still add up exactly.
            var whole = FixedPoint2.New(MathF.Floor(comp.PendingRegen * 100f) / 100f);
            if (whole > FixedPoint2.Zero)
            {
                comp.PendingRegen -= whole.Float();
                var add = FixedPoint2.Min(whole, capacity - soln.Volume);
                _solution.TryAddReagent(solution.Value, comp.Reagent, add, out _, data: GetReagentData(uid));
            }

            ReportFullness((uid, comp), force: false);
        }

        var boosts = EntityQueryEnumerator<LewdRegenBoostComponent>();
        while (boosts.MoveNext(out var uid, out var boost))
        {
            if (now >= boost.ExpiresAt)
                RemCompDeferred<LewdRegenBoostComponent>(uid);
        }
    }

    #region Helpers

    /// <summary>
    ///     Capacity follows how big the character is: their chosen height and width, and any growth or shrinking.
    /// </summary>
    private FixedPoint2 GetCapacity(Entity<LewdReservoirComponent> ent)
    {
        var size = 1f;
        if (TryComp<HumanoidProfileComponent>(ent, out var profile))
            size = (profile.Height + profile.Width) / 2f;

        size *= _size.GetMultiplier(ent);
        return ent.Comp.BaseCapacity * Math.Clamp(size, 0.25f, 4f);
    }

    /// <summary>
    ///     Fertility traits and chemical boosts multiply with each other.
    /// </summary>
    private float GetRegenMultiplier(EntityUid uid, TimeSpan now)
    {
        var multiplier = 1f;

        if (TryComp<LewdFertilityComponent>(uid, out var fertility))
            multiplier *= fertility.RegenMultiplier;

        if (TryComp<LewdRegenBoostComponent>(uid, out var boost) && now < boost.ExpiresAt)
            multiplier *= boost.Multiplier;

        return multiplier;
    }

    private void UpdateCapacity(Entity<SolutionComponent> solution, FixedPoint2 capacity)
    {
        var soln = solution.Comp.Solution;
        if (soln.MaxVolume == capacity)
            return;

        // Shrunk below what's stored: the excess is simply lost.
        if (soln.Volume > capacity)
            _solution.SplitSolution(solution, soln.Volume - capacity);

        _solution.SetCapacity(solution, capacity);
    }

    private bool TryGetSolution(EntityUid uid, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out Entity<SolutionComponent>? solution)
    {
        return _solution.TryGetSolution(uid, LewdReservoirComponent.SolutionName, out solution);
    }

    /// <summary>
    ///     Bodily fluids carry the owner's DNA, like blood does.
    /// </summary>
    private List<ReagentData>? GetReagentData(EntityUid uid)
    {
        return TryComp<DnaComponent>(uid, out var dna) && dna.DNA is { } sequence
            ? new List<ReagentData> { new DnaData { DNA = sequence } }
            : null;
    }

    public static LewdFullness GetFullness(float fraction)
    {
        return fraction switch
        {
            < 0.05f => LewdFullness.Drained,
            < 0.3f => LewdFullness.AlmostDrained,
            < 0.65f => LewdFullness.HalfEmpty,
            < 0.95f => LewdFullness.MostlyFull,
            _ => LewdFullness.PentUp,
        };
    }

    private static string GetFullnessLoc(LewdFullness fullness, string reagent)
    {
        var kind = reagent == "Cum" ? "penis" : "vagina";
        return fullness switch
        {
            LewdFullness.Drained => $"lewd-fullness-{kind}-drained",
            LewdFullness.AlmostDrained => $"lewd-fullness-{kind}-almost-drained",
            LewdFullness.HalfEmpty => $"lewd-fullness-{kind}-half-empty",
            LewdFullness.MostlyFull => $"lewd-fullness-{kind}-mostly-full",
            _ => $"lewd-fullness-{kind}-pent-up",
        };
    }

    #endregion
}
