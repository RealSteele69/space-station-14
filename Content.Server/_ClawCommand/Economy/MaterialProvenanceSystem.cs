// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Economy.Components;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Lavaland.Salvage;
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
/// <item>Earned material: ore dug out of rock, and ore and materials found away from the station (lavaland, asteroids,
/// salvage wrecks, expeditions), including what spawned there at round start. Refining and moving it keeps it
/// earned. Station stock, deconstructed station parts, player-ship stock and cargo orders are not earned.
/// Earned units are conserved: splitting, merging, machines and lathes never give out more than went in.</item>
/// <item>Station purchases: goods bought with station money, and stacks split from or merged with them. They can't be
/// used for cargo bounties, so the seller's commission can't be farmed by buying bounty items.</item>
/// <item>Things spawned in by hand (see MaterialProvenanceSystem.AdminSpawns): worth nothing, no bounty credit.</item>
/// </list>
/// </summary>
public sealed partial class MaterialProvenanceSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private Content.Server.Station.Systems.ServerStationSystem _station = default!;
    [Dependency] private Robust.Shared.Timing.IGameTiming _timing = default!;

    /// <summary>
    /// When each grid came into the world. Material counts as found out there only if it appeared while its grid
    /// was being loaded or generated, not if someone made it there later.
    /// </summary>
    private readonly Dictionary<EntityUid, TimeSpan> _gridBorn = new();

    private EntityQuery<EarnedMaterialComponent> _earnedQuery;
    private EntityQuery<StackComponent> _stackQuery;
    private EntityQuery<StationPropertyComponent> _propertyQuery;

    /// <summary>
    /// Earned units the last shrink of each stack took off this tick, so a split right after can hand them to the
    /// new stack. Per stack: the new stack's own count change happens in between.
    /// </summary>
    private readonly Dictionary<EntityUid, int> _lastShrink = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);
        _lastShrink.Clear();
    }

    public override void Initialize()
    {
        base.Initialize();

        _earnedQuery = GetEntityQuery<EarnedMaterialComponent>();
        _stackQuery = GetEntityQuery<StackComponent>();
        _propertyQuery = GetEntityQuery<StationPropertyComponent>();

        SubscribeLocalEvent<GridInitializeEvent>(OnGridInitialized);
        SubscribeLocalEvent<Robust.Shared.Map.Components.MapGridComponent, MapInitEvent>(OnGridMapInit);
        SubscribeLocalEvent<Content.Shared.GameTicking.RoundRestartCleanupEvent>(_ => _gridBorn.Clear());
        SubscribeLocalEvent<MaterialComponent, MapInitEvent>(OnMaterialMapInit);
        SubscribeLocalEvent<EarnedMaterialComponent, StackCountChangedEvent>(OnEarnedCountChanged);
        SubscribeLocalEvent<StackComponent, StackSplitEvent>(OnStackSplit);
        SubscribeLocalEvent<StackMergeEvent>(OnStackMerge);

        SubscribeLocalEvent<LatheComponent, MiningPointsAttemptEvent>(OnMiningPointsAttempt);
        InitializeAdminSpawns();
    }

    #region Found off-station

    /// <summary>
    /// Material that comes into being away from the station and away from player ships was found out there: it's
    /// earned. Machines, splits and cargo orders set their own status right after, so this never launders anything.
    /// </summary>
    private void OnGridInitialized(GridInitializeEvent ev)
    {
        _gridBorn[ev.EntityUid] = _timing.CurTime;
    }

    /// <summary>
    /// A grid loaded in advance (a planet waiting for the round to start) only fills up when its map initialises.
    /// </summary>
    private void OnGridMapInit(Entity<Robust.Shared.Map.Components.MapGridComponent> ent, ref MapInitEvent args)
    {
        _gridBorn[ent.Owner] = _timing.CurTime;
    }

    private void OnMaterialMapInit(Entity<MaterialComponent> ent, ref MapInitEvent args)
    {
        if (!IsOffStation(ent.Owner) || !AppearedWithItsGrid(ent.Owner))
            return;

        // Fully earned whatever the stack's count ends up being once the spawner sets it.
        EnsureComp<EarnedMaterialComponent>(ent).Earned = int.MaxValue;
    }

    /// <summary>
    /// Whether this appeared while its grid was being loaded or generated: part of a wreck, a planet, an expedition.
    /// Something built or broken down there later doesn't count, so station materials can't be laundered that way.
    /// </summary>
    /// <summary>
    /// How long ago a grid came into the world, if it is known.
    /// </summary>
    public TimeSpan? GridAge(EntityUid grid)
    {
        return _gridBorn.TryGetValue(grid, out var born) ? _timing.CurTime - born : null;
    }

    private bool AppearedWithItsGrid(EntityUid uid)
    {
        if (Transform(uid).GridUid is not { } grid || !_gridBorn.TryGetValue(grid, out var born))
            return false;

        var window = TimeSpan.FromSeconds(Math.Max(0, _cfg.GetCVar(ClawCCVars.CargoFoundMaterialWindowSeconds)));
        return _timing.CurTime - born <= window;
    }

    /// <summary>
    /// Whether this is away from the station: not on a station's grid and not on a player's ship.
    /// </summary>
    public bool IsOffStation(EntityUid uid)
    {
        var xform = Transform(uid);
        if (_station.GetOwningStation(uid, xform) != null)
            return false;

        if (xform.GridUid is { } grid
            && (HasComp<Content.Shared._ClawCommand.Shipyard.Components.ShuttleDeedComponent>(grid)
                || _station.GetOwningStation(grid) != null))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Takes away any earned status from everything on a grid: for a ship fresh from the shipyard.
    /// </summary>
    public void ClearEarned(EntityUid grid)
    {
        var query = EntityQueryEnumerator<EarnedMaterialComponent, TransformComponent>();
        var clear = new List<EntityUid>();
        while (query.MoveNext(out var uid, out _, out var xform))
        {
            if (xform.GridUid == grid)
                clear.Add(uid);
        }

        foreach (var uid in clear)
        {
            RemComp<EarnedMaterialComponent>(uid);
        }
    }

    #endregion

    #region Station purchases

    /// <summary>
    /// Whether this was bought with station money, or is a stack split from or merged with something that was.
    /// Things found around the station are not: fetching them is what bounties are for.
    /// </summary>
    public bool IsStationProperty(EntityUid uid)
    {
        return _propertyQuery.HasComp(uid);
    }

    /// <summary>
    /// Marks goods bought with station money, and everything packed inside them, as station property.
    /// </summary>
    public void MarkStationPurchase(EntityUid uid)
    {
        EnsureComp<StationPropertyComponent>(uid);
        RemComp<EarnedMaterialComponent>(uid);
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
            if (_earnedQuery.TryComp(uid, out var none))
                none.Earned = 0;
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
            _lastShrink.Remove(uid);
            return;
        }

        var lost = comp.Earned - Math.Max(0, args.NewCount);
        comp.Earned = Math.Max(0, args.NewCount);
        _lastShrink[uid] = lost;
    }

    private void OnStackSplit(Entity<StackComponent> ent, ref StackSplitEvent args)
    {
        // The split already took its units off the original: what earned units that took go to the new stack, and
        // nothing else (the new stack may have been marked as found if it was split off away from the station).
        _lastShrink.Remove(ent.Owner, out var moved);
        SetEarned(args.NewId, moved);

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
        var credit = CompOrNull<MaterialCreditComponent>(machine);
        var available = credit?.Credit.GetValueOrDefault(material) ?? 0;

        foreach (var stack in spawned)
        {
            // Machines only give out what earned credit they have, wherever they stand.
            SetEarned(stack, 0);
            if (!TryComp<PhysicalCompositionComponent>(stack, out var composition)
                || !composition.MaterialComposition.TryGetValue(material, out var perUnit)
                || perUnit <= 0)
            {
                continue;
            }

            var count = _stackQuery.TryComp(stack, out var stackComp) ? stackComp.Count : 1;
            var earned = Math.Min(count, available / perUnit);
            if (earned <= 0)
                continue;

            available -= earned * perUnit;
            SetEarned(stack, earned);
        }

        if (credit != null)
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
        {
            SetEarned(result, 0);
            return;
        }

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
