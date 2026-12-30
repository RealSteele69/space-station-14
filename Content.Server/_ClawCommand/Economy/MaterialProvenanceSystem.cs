// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Economy.Components;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Lavaland.Salvage;
using Content.Shared.GameTicking;
using Content.Shared.Lathe;
using Content.Shared.Materials;
using Content.Shared.Research.Prototypes;
using Content.Shared.Stacks;
using Robust.Shared.Configuration;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Economy;

/// <summary>
/// Where things came from, for the economy.
/// <list type="bullet">
/// <item>Earned material: ore dug out of rock is earned; refining and moving it keeps it earned. Nothing else is,
/// so round-start stock, loot, deconstructed station parts and cargo orders have no material sale value.
/// Earned units are conserved: splitting, merging, machines and lathes never give out more than went in.</item>
/// <item>Station property: everything that existed when the round started, goods bought with station money, and
/// stacks split from or merged with either. It can't be used for cargo bounties.</item>
/// </list>
/// </summary>
public sealed partial class MaterialProvenanceSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    private EntityQuery<EarnedMaterialComponent> _earnedQuery;
    private EntityQuery<StackComponent> _stackQuery;
    private EntityQuery<StationPropertyComponent> _propertyQuery;

    /// <summary>
    /// Every entity whose id is at most this existed at round start: ids only ever grow. -1 before a round starts.
    /// </summary>
    private int _roundstartMaxId = -1;

    /// <summary>
    /// Earned units the last shrink of a stack took off, so a split right after can hand them to the new stack.
    /// </summary>
    private (EntityUid Stack, int Earned)? _lastShrink;

    public override void Initialize()
    {
        base.Initialize();

        _earnedQuery = GetEntityQuery<EarnedMaterialComponent>();
        _stackQuery = GetEntityQuery<StackComponent>();
        _propertyQuery = GetEntityQuery<StationPropertyComponent>();

        SubscribeLocalEvent<GameRunLevelChangedEvent>(OnRunLevelChanged);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _roundstartMaxId = -1);

        SubscribeLocalEvent<EarnedMaterialComponent, StackCountChangedEvent>(OnEarnedCountChanged);
        SubscribeLocalEvent<StackComponent, StackSplitEvent>(OnStackSplit);
        SubscribeLocalEvent<StackMergeEvent>(OnStackMerge);

        SubscribeLocalEvent<LatheComponent, MiningPointsAttemptEvent>(OnMiningPointsAttempt);
    }

    #region Round start

    /// <summary>
    /// The round counts as started once the station is initialised and the first crew have spawned.
    /// </summary>
    private void OnRunLevelChanged(GameRunLevelChangedEvent ev)
    {
        if (ev.New != GameRunLevel.InRound)
            return;

        var max = -1;
        var query = AllEntityQuery<MetaDataComponent>();
        while (query.MoveNext(out var uid, out _))
        {
            if (uid.Id > max)
                max = uid.Id;
        }

        _roundstartMaxId = max;
    }

    /// <summary>
    /// Whether this is station property: it existed at round start, was bought with station money, or is a stack
    /// made from such.
    /// </summary>
    public bool IsStationProperty(EntityUid uid)
    {
        return uid.Id <= _roundstartMaxId || _propertyQuery.HasComp(uid);
    }

    /// <summary>
    /// Marks goods bought with station money, and everything packed inside them, as station property.
    /// </summary>
    public void MarkStationPurchase(EntityUid uid)
    {
        EnsureComp<StationPropertyComponent>(uid);
        if (!TryComp<Robust.Shared.Containers.ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                MarkStationPurchase(contained);
            }
        }
    }

    /// <summary>
    /// Whether cargo bounties refuse station property.
    /// </summary>
    public bool BountiesExcludeStationProperty => _cfg.GetCVar(ClawCCVars.CargoBountyExcludeStationProperty);

    #endregion

    #region Earned stacks

    /// <summary>
    /// Earned units of an entity: for a stack at most its count, for anything else 0 or 1.
    /// </summary>
    public int GetEarned(EntityUid uid)
    {
        if (!_earnedQuery.TryComp(uid, out var earned))
            return 0;

        var count = _stackQuery.TryComp(uid, out var stack) ? stack.Count : 1;
        return Math.Clamp(earned.Earned, 0, count);
    }

    /// <summary>
    /// Marks freshly mined ore as earned, all of it.
    /// </summary>
    public void MarkMined(EntityUid uid)
    {
        var count = _stackQuery.TryComp(uid, out var stack) ? stack.Count : 1;
        SetEarned(uid, count);
    }

    private void SetEarned(EntityUid uid, int earned)
    {
        if (earned <= 0)
        {
            RemCompDeferred<EarnedMaterialComponent>(uid);
            return;
        }

        var count = _stackQuery.TryComp(uid, out var stack) ? stack.Count : 1;
        EnsureComp<EarnedMaterialComponent>(uid).Earned = Math.Min(earned, count);
    }

    /// <summary>
    /// A stack shrinking loses unearned units first, so earned units are only lost when nothing else is left.
    /// </summary>
    private void OnEarnedCountChanged(EntityUid uid, EarnedMaterialComponent comp, StackCountChangedEvent args)
    {
        if (args.NewCount >= comp.Earned)
        {
            _lastShrink = null;
            return;
        }

        var lost = comp.Earned - Math.Max(0, args.NewCount);
        comp.Earned = Math.Max(0, args.NewCount);
        _lastShrink = (uid, lost);
    }

    private void OnStackSplit(Entity<StackComponent> ent, ref StackSplitEvent args)
    {
        // The split already took its units off the original: what earned units that took go to the new stack.
        if (_lastShrink is { } shrink && shrink.Stack == ent.Owner)
            SetEarned(args.NewId, shrink.Earned);

        _lastShrink = null;

        if (IsStationProperty(ent.Owner))
            EnsureComp<StationPropertyComponent>(args.NewId);
    }

    /// <summary>
    /// Raised before either count changes. The donor gives its unearned units first.
    /// </summary>
    private void OnStackMerge(ref StackMergeEvent args)
    {
        if (IsStationProperty(args.Donor))
            EnsureComp<StationPropertyComponent>(args.Recipient);

        if (!_earnedQuery.TryComp(args.Donor, out var donorEarned)
            || !_stackQuery.TryComp(args.Donor, out var donorStack))
        {
            return;
        }

        var unearned = Math.Max(0, donorStack.Count - donorEarned.Earned);
        var moved = Math.Clamp(args.Amount - unearned, 0, donorEarned.Earned);
        if (moved <= 0)
            return;

        // The recipient's count rises right after this, so the clamp in SetEarned must not cut it yet.
        var recipient = EnsureComp<EarnedMaterialComponent>(args.Recipient);
        recipient.Earned = (int) Math.Min((long) recipient.Earned + moved, int.MaxValue);
    }

    #endregion

    #region Machines

    /// <summary>
    /// A machine took in a material entity: its earned material becomes the machine's credit.
    /// </summary>
    public void OnMaterialInserted(EntityUid machine, EntityUid inserted, PhysicalCompositionComponent composition)
    {
        var earned = GetEarned(inserted);
        if (earned <= 0)
            return;

        var credit = EnsureComp<MaterialCreditComponent>(machine);
        foreach (var (material, volume) in composition.MaterialComposition)
        {
            var add = (long) volume * earned;
            var total = credit.Credit.GetValueOrDefault(material) + add;
            credit.Credit[material] = (int) Math.Min(total, int.MaxValue);
        }
    }

    /// <summary>
    /// A machine spat out sheets of a material: as many as its credit covers are earned.
    /// Call before the sheets merge with anything.
    /// </summary>
    public void OnMaterialEjected(EntityUid machine, ProtoId<MaterialPrototype> material, IEnumerable<EntityUid> spawned)
    {
        if (!TryComp<MaterialCreditComponent>(machine, out var credit)
            || !credit.Credit.TryGetValue(material, out var available)
            || available <= 0)
        {
            return;
        }

        foreach (var stack in spawned)
        {
            if (!TryComp<PhysicalCompositionComponent>(stack, out var composition)
                || !composition.MaterialComposition.TryGetValue(material, out var perUnit)
                || perUnit <= 0)
            {
                continue;
            }

            var count = _stackQuery.TryComp(stack, out var stackComp) ? stackComp.Count : 1;
            var earned = Math.Min(count, available / perUnit);
            if (earned <= 0)
                break;

            available -= earned * perUnit;
            SetEarned(stack, earned);
        }

        SetCredit(credit, material, available);
    }

    /// <summary>
    /// A lathe finished a recipe. If its credit covers every material the recipe used, the result is earned.
    /// Call before the result merges with anything.
    /// </summary>
    public void OnLatheProduced(EntityUid lathe, LatheRecipePrototype recipe, EntityUid result)
    {
        // Only material stacks carry earned units; other products don't use up the credit.
        if (!HasComp<PhysicalCompositionComponent>(result) || !HasComp<MaterialComponent>(result))
            return;

        if (!TryComp<MaterialCreditComponent>(lathe, out var credit) || !CreditCovers(lathe, credit, recipe))
            return;

        foreach (var (material, amount) in RecipeCost(lathe, recipe))
        {
            SetCredit(credit, material, credit.Credit.GetValueOrDefault(material) - amount);
        }

        MarkMined(result);
    }

    private void OnMiningPointsAttempt(Entity<LatheComponent> ent, ref MiningPointsAttemptEvent args)
    {
        if (!TryComp<MaterialCreditComponent>(ent, out var credit) || !CreditCovers(ent, credit, args.Recipe))
            args.Cancelled = true;
    }

    private bool CreditCovers(EntityUid lathe, MaterialCreditComponent credit, LatheRecipePrototype recipe)
    {
        var any = false;
        foreach (var (material, amount) in RecipeCost(lathe, recipe))
        {
            if (amount <= 0)
                continue;

            any = true;
            if (credit.Credit.GetValueOrDefault(material) < amount)
                return false;
        }

        return any;
    }

    private IEnumerable<(ProtoId<MaterialPrototype> Material, int Amount)> RecipeCost(EntityUid lathe, LatheRecipePrototype recipe)
    {
        var multiplier = TryComp<LatheComponent>(lathe, out var latheComp) ? latheComp.MaterialUseMultiplier : 1f;
        foreach (var (material, amount) in recipe.Materials)
        {
            yield return (material, recipe.ApplyMaterialDiscount ? (int) (amount * multiplier) : amount);
        }
    }

    private static void SetCredit(MaterialCreditComponent credit, ProtoId<MaterialPrototype> material, int amount)
    {
        if (amount <= 0)
            credit.Credit.Remove(material);
        else
            credit.Credit[material] = amount;
    }

    #endregion
}
