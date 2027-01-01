// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Text.RegularExpressions;
using Content.Server.Destructible;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Access.Components;
using Content.Shared.Armor;
using Content.Shared.Clothing;
using Content.Shared.Construction.Components;
using Content.Shared.Contraband;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Destructible.Thresholds.Triggers;
using Content.Shared.Item;
using Content.Shared.Objectives.Components;
using Content.Shared.PDA;
using Content.Shared.Popups;
using Content.Shared.Radio.Components;
using Content.Shared.Tag;
using Content.Shared.Tools.Components;
using Content.Shared.Wall;
using Content.Shared.Weapons.Ranged.Components;
using Robust.Shared.ContentPack;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.Shipyard;

/// <summary>
/// Player ships are civilian. They can't be built into or bought as warships, and they keep nothing between rounds
/// that a station or an antagonist would guard:
/// <list type="bullet">
/// <item>no ship guns, fire control or shield generators, and no walls stronger than reinforced walls
/// (those are swapped for reinforced walls);</item>
/// <item>kept aboard between rounds: no weapons (guns, ammunition, real melee weapons, grenades), contraband
/// (syndicate, security, command and other restricted gear), ID cards, PDAs, headsets, encryption keys, or
/// objective items.</item>
/// </list>
/// </summary>
public sealed partial class ShipRestrictionSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IResourceManager _res = default!;
    [Dependency] private IComponentFactory _factory = default!;
    [Dependency] private TagSystem _tag = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private Robust.Shared.Timing.IGameTiming _timing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private Robust.Shared.Containers.SharedContainerSystem _container = default!;
    [Dependency] private Content.Shared.Chemistry.EntitySystems.SharedSolutionContainerSystem _solutions = default!;
    [Dependency] private Content.Shared.EntityTable.EntityTableSystem _entityTable = default!;
    [Dependency] private Content.Shared.Materials.SharedMaterialStorageSystem _materials = default!;

    private static readonly ProtoId<ShipRestrictionsPrototype> RulesId = "Default";

    private static readonly Regex TypeLineRegex = new(@"^-\s+type:\s*(\S+)");
    private static readonly Regex IdLineRegex = new(@"^(?:-\s+|  )id:\s*([A-Za-z0-9_\-]+)");

    /// <summary>
    /// Entity prototypes defined in weapon, antagonist, engine hazard and admin folders.
    /// </summary>
    private readonly HashSet<string> _weaponFolderIds = new();
    private readonly HashSet<string> _antagFolderIds = new();
    private readonly HashSet<string> _hazardFolderIds = new();
    private readonly HashSet<string> _adminFolderIds = new();
    private readonly HashSet<string> _scienceFolderIds = new();
    private readonly HashSet<string> _medicalFolderIds = new();
    private readonly HashSet<string> _botanyFolderIds = new();
    private readonly HashSet<string> _mechFolderIds = new();

    /// <summary>
    /// What lathes can only make after high-tier research.
    /// </summary>
    private readonly HashSet<string> _researchedIds = new();

    /// <summary>
    /// Steal groups that real objectives target.
    /// </summary>
    private readonly HashSet<string> _objectiveGroups = new();

    private readonly Dictionary<string, ShipRestriction> _protoCache = new();
    private readonly Dictionary<string, bool> _fillCache = new();
    private readonly Dictionary<EntityUid, TimeSpan> _nextPopup = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<PrototypesReloadedEventArgs>(_ => Reload());
        Reload();

        SubscribeLocalEvent<AnchorableComponent, AnchorAttemptEvent>(OnAnchorAttempt);
    }

    private ShipRestrictionsPrototype Rules => _proto.Index(RulesId);

    private void Reload()
    {
        _protoCache.Clear();
        _fillCache.Clear();
        _weaponFolderIds.Clear();
        _antagFolderIds.Clear();
        _hazardFolderIds.Clear();
        _adminFolderIds.Clear();
        _scienceFolderIds.Clear();
        _medicalFolderIds.Clear();
        _botanyFolderIds.Clear();
        _mechFolderIds.Clear();
        _researchedIds.Clear();
        _objectiveGroups.Clear();

        var rules = Rules;
        CollectResearched(rules.ResearchTierLimit);
        CollectObjectiveGroups(rules);
        var sets = new (List<string> Folders, HashSet<string> Ids)[]
        {
            (rules.WeaponFolders, _weaponFolderIds),
            (rules.AntagFolders, _antagFolderIds),
            (rules.HazardFolders, _hazardFolderIds),
            (rules.AdminFolders, _adminFolderIds),
            (rules.ScienceFolders, _scienceFolderIds),
            (rules.MedicalFolders, _medicalFolderIds),
            (rules.BotanyFolders, _botanyFolderIds),
            (rules.MechFolders, _mechFolderIds),
        };

        foreach (var path in _res.ContentFindFiles(new ResPath("/Prototypes")))
        {
            if (path.Extension != "yml")
                continue;

            var text = path.ToString();
            List<HashSet<string>>? targets = null;
            foreach (var (folders, ids) in sets)
            {
                if (folders.Any(f => text.Contains(f, StringComparison.OrdinalIgnoreCase)))
                    (targets ??= new()).Add(ids);
            }

            if (targets == null)
                continue;

            using var reader = _res.ContentFileReadText(path);
            foreach (var id in EntityIdsIn(reader))
            {
                foreach (var ids in targets)
                {
                    ids.Add(id);
                }
            }
        }
    }

    /// <summary>
    /// Fills <see cref="_researchedIds"/>: results of lathe recipes that only technologies of at least
    /// <paramref name="tierLimit"/> unlock, and that no lathe can make from the start.
    /// </summary>
    private void CollectResearched(int tierLimit)
    {
        if (tierLimit <= 0)
            return;

        var available = new HashSet<string>();
        foreach (var entity in _proto.EnumeratePrototypes<EntityPrototype>())
        {
            if (!entity.TryGetComponent<Content.Shared.Lathe.LatheComponent>(out var lathe, _factory))
                continue;

            foreach (var packId in lathe.StaticPacks)
            {
                if (!_proto.TryIndex(packId, out var pack))
                    continue;

                foreach (var recipe in pack.Recipes)
                {
                    available.Add(recipe.Id);
                }
            }
        }

        var researched = new HashSet<string>();
        foreach (var tech in _proto.EnumeratePrototypes<Content.Shared.Research.Prototypes.TechnologyPrototype>())
        {
            foreach (var recipe in tech.RecipeUnlocks)
            {
                if (tech.Tier >= tierLimit)
                    researched.Add(recipe.Id);
                else
                    available.Add(recipe.Id);
            }
        }

        researched.ExceptWith(available);
        foreach (var recipeId in researched)
        {
            if (_proto.TryIndex<Content.Shared.Research.Prototypes.LatheRecipePrototype>(recipeId, out var recipe)
                && recipe.Result is { } result)
            {
                _researchedIds.Add(result.Id);
            }
        }
    }

    private void CollectObjectiveGroups(ShipRestrictionsPrototype rules)
    {
        foreach (var objective in _proto.EnumeratePrototypes<EntityPrototype>())
        {
            if (!objective.TryGetComponent<Content.Server.Objectives.Components.StealConditionComponent>(out var steal, _factory))
                continue;

            if (InheritsAny(objective, rules.IgnoredObjectiveParents))
                continue;

            _objectiveGroups.Add(steal.StealGroup.Id);
        }
    }

    private bool IsObjectiveTarget(StealTargetComponent target)
    {
        foreach (var group in target.StealGroup)
        {
            if (_objectiveGroups.Contains(group.Id))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The ids of the entity prototypes defined in a prototype file (not other prototype kinds, not nested ids).
    /// </summary>
    private IEnumerable<string> EntityIdsIn(System.IO.TextReader reader)
    {
        string? type = null;
        string? id = null;
        var found = new List<string>();

        void Flush()
        {
            if (type == "entity" && id != null && _proto.HasIndex<EntityPrototype>(id))
                found.Add(id);
            type = null;
            id = null;
        }

        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith('-'))
            {
                Flush();
                var typeMatch = TypeLineRegex.Match(line);
                if (typeMatch.Success)
                    type = typeMatch.Groups[1].Value;
            }
            else if (line.StartsWith("  type:", StringComparison.Ordinal))
            {
                type = line["  type:".Length..].Trim();
            }

            var idMatch = IdLineRegex.Match(line);
            if (idMatch.Success)
                id ??= idMatch.Groups[1].Value;
        }

        Flush();
        return found;
    }

    #region Classification

    /// <summary>
    /// Why an entity can't be on (or stay on) a player ship, or <see cref="ShipRestriction.None"/>.
    /// </summary>
    public ShipRestriction GetRestriction(EntityUid uid)
    {
        var proto = MetaData(uid).EntityPrototype;
        var restriction = proto != null ? GetRestriction(proto) : ShipRestriction.None;

        // A structure's own parts (machine boards, radio keys in an intercom) belong to it, not stored.
        if (restriction != ShipRestriction.None && !IsStructural(restriction) && IsBuiltInPart(uid))
            return ShipRestriction.None;

        // Gas containers count for what they hold now, not what they were filled with.
        if (restriction == ShipRestriction.Valuable
            && (TryComp<Content.Shared.Atmos.Components.GasTankComponent>(uid, out var heldTank) && !HasReactiveGas(heldTank.Air)
                || TryComp<Content.Shared.Atmos.Piping.Unary.Components.GasCanisterComponent>(uid, out var heldCanister) && !HasReactiveGas(heldCanister.Air)))
        {
            restriction = ShipRestriction.None;
        }

        if (restriction != ShipRestriction.None)
            return restriction;

        // Gas tanks and canisters filled with reactive gas since.
        if (TryComp<Content.Shared.Atmos.Components.GasTankComponent>(uid, out var tank) && HasReactiveGas(tank.Air)
            || TryComp<Content.Shared.Atmos.Piping.Unary.Components.GasCanisterComponent>(uid, out var canister) && HasReactiveGas(canister.Air))
        {
            return ShipRestriction.Valuable;
        }

        // Plants, seeds and produce with grown (mutated or otherwise altered) genetics.
        if (HasCustomGenetics(uid))
            return ShipRestriction.CustomPlant;

        // Things given these at runtime, or with no prototype.
        if (!HasComp<ItemComponent>(uid))
            return ShipRestriction.None;

        if (HoldsChemicals(uid))
            return ShipRestriction.Chemical;

        if (TryComp<StealTargetComponent>(uid, out var target) && IsObjectiveTarget(target))
            return ShipRestriction.Objective;
        if (HasComp<ContrabandComponent>(uid))
            return ShipRestriction.Contraband;

        return ShipRestriction.None;
    }

    /// <summary>
    /// Whether a chemical container (beaker, bottle, syringe...) holds anything that isn't food or drink.
    /// </summary>
    private bool HoldsChemicals(EntityUid uid)
    {
        var rules = Rules;
        if (!rules.ChemicalContainerComponents.Any(name => _factory.TryGetRegistration(name, out var reg) && HasComp(uid, reg.Type)))
            return false;

        foreach (var (name, solution) in _solutions.EnumerateSolutions((uid, null)))
        {
            if (name != null && rules.IgnoredSolutions.Contains(name))
                continue;

            if (HasDisallowedReagent(solution.Comp.Solution, rules))
                return true;
        }

        return false;
    }

    private bool HasDisallowedReagent(Content.Shared.Chemistry.Components.Solution solution, ShipRestrictionsPrototype rules)
    {
        foreach (var quantity in solution.Contents)
        {
            if (quantity.Quantity <= 0)
                continue;

            if (!_proto.TryIndex<Content.Shared.Chemistry.Reagent.ReagentPrototype>(quantity.Reagent.Prototype, out var reagent)
                || !rules.AllowedReagentGroups.Contains(reagent.Group))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether a plant, or the genetics a seed or produce carries, differs from that plant's defaults: mutations,
    /// changed stats or chemicals. Seeds straight from a packet carry no genetics and are never custom.
    /// </summary>
    private bool HasCustomGenetics(EntityUid uid)
    {
        if (TryComp<Content.Shared.Botany.Items.Components.SeedComponent>(uid, out var seed))
            return seed.PlantData is { } seedData && IsCustomPlant(seedData, seed.PlantProtoId.Id);

        if (TryComp<Content.Shared.Botany.Items.Components.ProduceComponent>(uid, out var produce))
            return produce.PlantData is { } produceData && produce.PlantProtoId is { } produceProto && IsCustomPlant(produceData, produceProto.Id);

        if (HasComp<Content.Shared.Botany.Components.PlantComponent>(uid) && MetaData(uid).EntityPrototype is { } plantProto)
            return IsCustomPlant(uid, plantProto.ID);

        return false;
    }

    private bool IsCustomPlant(EntityUid data, string plantProtoId)
    {
        if (!TryComp<Content.Shared.Botany.Components.PlantComponent>(data, out var plant))
            return false;

        if (plant.Mutations.Count > 0)
            return true;

        if (!_proto.TryIndex<EntityPrototype>(plantProtoId, out var proto)
            || !proto.TryGetComponent<Content.Shared.Botany.Components.PlantComponent>(out var defaults, _factory))
        {
            return true;
        }

        static bool Differs(float a, float b) => MathF.Abs(a - b) > 0.001f;

        if (Differs(plant.Endurance, defaults.Endurance)
            || plant.Yield != defaults.Yield
            || Differs(plant.Lifespan, defaults.Lifespan)
            || Differs(plant.OldAgeDamage, defaults.OldAgeDamage)
            || Differs(plant.Maturation, defaults.Maturation)
            || Differs(plant.Production, defaults.Production)
            || plant.GrowthStages != defaults.GrowthStages
            || Differs(plant.Potency, defaults.Potency))
        {
            return true;
        }

        TryComp<Content.Shared.Botany.Components.PlantChemicalsComponent>(data, out var chemicals);
        proto.TryGetComponent<Content.Shared.Botany.Components.PlantChemicalsComponent>(out var defaultChemicals, _factory);
        var current = chemicals?.Chemicals;
        var original = defaultChemicals?.Chemicals;
        if ((current?.Count ?? 0) != (original?.Count ?? 0))
            return true;

        if (current != null)
        {
            foreach (var (reagent, quantity) in current)
            {
                if (original == null || !original.TryGetValue(reagent, out var other))
                    return true;

                if (quantity.Min != other.Min || quantity.Max != other.Max || Differs(quantity.PotencyDivisor, other.PotencyDivisor))
                    return true;
            }
        }

        return false;
    }

    private bool HasReactiveGas(Content.Shared.Atmos.GasMixture? air)
    {
        if (air == null)
            return false;

        foreach (var name in Rules.ReactiveGases)
        {
            if (Enum.TryParse<Content.Shared.Atmos.Gas>(name, out var gas) && air.GetMoles(gas) > 0.01f)
                return true;
        }

        return false;
    }

    private bool IsBuiltInPart(EntityUid uid)
    {
        return _container.TryGetContainingContainer((uid, null, null), out var container)
               && !HasComp<ItemComponent>(container.Owner)
               && Rules.BuiltInContainers.Contains(container.ID);
    }

    public ShipRestriction GetRestriction(EntityPrototype proto)
    {
        if (_protoCache.TryGetValue(proto.ID, out var cached))
            return cached;

        // A machine and its board refer to each other: answer None while this one is being worked out.
        _protoCache[proto.ID] = ShipRestriction.None;
        var result = Classify(proto);
        _protoCache[proto.ID] = result;
        return result;
    }

    /// <summary>
    /// Whether this is armament or armour: ship guns, fire control, shields, turrets, walls stronger than reinforced.
    /// </summary>
    public static bool IsStructural(ShipRestriction restriction)
    {
        return restriction is ShipRestriction.Armament or ShipRestriction.StrongWall or ShipRestriction.BannedFixture;
    }

    private ShipRestriction Classify(EntityPrototype proto)
    {
        var rules = Rules;

        if (InheritsAny(proto, rules.AlwaysAllowed))
            return ShipRestriction.None;

        foreach (var name in rules.ArmamentComponents)
        {
            if (proto.Components.ContainsKey(name))
                return ShipRestriction.Armament;
        }

        // Banned structures; a handheld version of one (a crew monitor) just may not be kept.
        if (rules.BannedFixtureComponents.Any(name => proto.Components.ContainsKey(name)) || InheritsAny(proto, rules.BannedFixtures))
            return proto.HasComp<ItemComponent>(_factory) ? ShipRestriction.Listed : ShipRestriction.BannedFixture;

        if (IsAdminOnly(proto, rules))
            return ShipRestriction.Admin;

        // Valuable and reactive resources: material stacks of rare materials, and gas containers filled with reactive gas.
        if (proto.HasComp<Content.Shared.Materials.MaterialComponent>(_factory)
            && proto.TryGetComponent<Content.Shared.Materials.PhysicalCompositionComponent>(out var composition, _factory)
            && composition.MaterialComposition.Keys.Any(m => rules.ValuableMaterials.Contains(m.Id)))
        {
            return ShipRestriction.Valuable;
        }

        if (proto.TryGetComponent<Content.Shared.Atmos.Components.GasTankComponent>(out var protoTank, _factory) && HasReactiveGas(protoTank.Air)
            || proto.TryGetComponent<Content.Shared.Atmos.Piping.Unary.Components.GasCanisterComponent>(out var protoCanister, _factory) && HasReactiveGas(protoCanister.Air))
        {
            return ShipRestriction.Valuable;
        }

        if (FromFolder(proto, _hazardFolderIds)
            || rules.HazardComponents.Any(name => proto.Components.ContainsKey(name))
            || InheritsAny(proto, rules.HazardEntities))
        {
            return ShipRestriction.Hazard;
        }

        if (FromFolder(proto, _antagFolderIds) || UsesAntagCurrency(proto, rules))
            return ShipRestriction.Antag;

        if (FromFolder(proto, _scienceFolderIds)
            || rules.ScienceComponents.Any(name => proto.Components.ContainsKey(name))
            || FromFolder(proto, _researchedIds))
        {
            return ShipRestriction.Science;
        }

        if (FromFolder(proto, _medicalFolderIds)
            || rules.MedicalComponents.Any(name => proto.Components.ContainsKey(name)))
        {
            return ShipRestriction.Medical;
        }

        if (FromFolder(proto, _botanyFolderIds))
            return ShipRestriction.Botany;

        if (FromFolder(proto, _mechFolderIds))
            return ShipRestriction.Mech;

        if (InheritsAny(proto, rules.ForbiddenItems)
            || rules.ForbiddenComponents.Any(name => proto.Components.ContainsKey(name)))
        {
            return ShipRestriction.Listed;
        }

        if (proto.HasComp<Content.Shared.LandMines.LandMineComponent>(_factory))
            return ShipRestriction.Weapon;

        var isItem = proto.HasComp<ItemComponent>(_factory);

        // Turrets: guns fixed in place.
        if (!isItem && proto.HasComp<GunComponent>(_factory))
            return ShipRestriction.Armament;

        if (!isItem)
            return IsStrongWall(proto) ? ShipRestriction.StrongWall : ShipRestriction.None;

        var utility = ClassifyUtility(proto, rules);
        if (utility != ShipRestriction.None)
            return utility;

        var allowedWeapon = InheritsAny(proto, rules.AllowedWeapons);
        if (!allowedWeapon && proto.HasComp<GunComponent>(_factory))
            return ShipRestriction.Weapon;

        if (!allowedWeapon
            && (proto.HasComp<CartridgeAmmoComponent>(_factory) || proto.HasComp<BallisticAmmoProviderComponent>(_factory)))
        {
            return ShipRestriction.Weapon;
        }

        if (IsWeaponFolderItem(proto, rules))
            return ShipRestriction.Weapon;

        if (rules.ChemicalContainerComponents.Any(name => proto.Components.ContainsKey(name))
            && (_solutions.EnumerateSolutions(proto).Any(s => !rules.IgnoredSolutions.Contains(s.Id) && HasDisallowedReagent(s.Solution, rules))
                || proto.TryGetComponent<Content.Shared.Chemistry.Components.SolutionComponent>(out var ownSolution, _factory)
                && HasDisallowedReagent(ownSolution.Solution, rules)))
        {
            return ShipRestriction.Chemical;
        }

        if (rules.SecurityComponents.Any(name => proto.Components.ContainsKey(name))
            || InheritsAny(proto, rules.SecurityEntities))
        {
            return ShipRestriction.Security;
        }

        if (proto.HasComp<ContrabandComponent>(_factory))
            return ShipRestriction.Contraband;

        if (proto.HasComp<IdCardComponent>(_factory) || proto.HasComp<PdaComponent>(_factory))
            return ShipRestriction.Identity;

        if (proto.HasComp<HeadsetComponent>(_factory) || proto.HasComp<EncryptionKeyComponent>(_factory))
            return ShipRestriction.Comms;

        if (proto.TryGetComponent<StealTargetComponent>(out var stealTarget, _factory) && IsObjectiveTarget(stealTarget))
            return ShipRestriction.Objective;

        // A board or flatpack for something restricted is restricted the same way.
        if (proto.TryGetComponent<MachineBoardComponent>(out var board, _factory)
            && _proto.TryIndex(board.Prototype, out var boardProto)
            && GetRestriction(boardProto) is not ShipRestriction.None and var boardRestriction)
        {
            return boardRestriction == ShipRestriction.StrongWall ? ShipRestriction.None : boardRestriction;
        }

        if (proto.TryGetComponent<ComputerBoardComponent>(out var computerBoard, _factory)
            && computerBoard.Prototype is { } computer
            && _proto.TryIndex(computer, out var computerProto)
            && GetRestriction(computerProto) is not ShipRestriction.None and var computerRestriction)
        {
            return computerRestriction == ShipRestriction.StrongWall ? ShipRestriction.None : computerRestriction;
        }

        if (proto.TryGetComponent<FlatpackComponent>(out var flatpack, _factory)
            && flatpack.Entity is { } packed
            && _proto.TryIndex(packed, out var packedProto)
            && GetRestriction(packedProto) is not ShipRestriction.None and var packedRestriction)
        {
            return packedRestriction == ShipRestriction.StrongWall ? ShipRestriction.None : packedRestriction;
        }

        return ShipRestriction.None;
    }

    /// <summary>
    /// Items that do a job: armour, hand tools, and working gear. Decoration and everyday clothes pass.
    /// </summary>
    private ShipRestriction ClassifyUtility(EntityPrototype proto, ShipRestrictionsPrototype rules)
    {
        if (InheritsAny(proto, rules.AllowedGear))
            return ShipRestriction.None;

        if (proto.TryGetComponent<ArmorComponent>(out var armor, _factory) && armor.Modifiers is { } modifiers
            && (modifiers.Coefficients.Any(c => c.Value <= (rules.ArmorCombatTypes.Contains(c.Key.Id)
                    ? rules.ArmorMaxCoefficient
                    : rules.ArmorSpecialMaxCoefficient))
                || modifiers.FlatReductions.Values.Any(f => f > 0)))
        {
            return ShipRestriction.Armor;
        }

        if (proto.TryGetComponent<ToolComponent>(out var tool, _factory)
            && tool.Qualities.Any(q => rules.ToolQualities.Contains(q.Id)))
        {
            return ShipRestriction.Tool;
        }

        if (proto.TryGetComponent<TagComponent>(out var tags, _factory) && _tag.HasAnyTag(tags, rules.ToolTags))
            return ShipRestriction.Tool;

        if (rules.GearComponents.Any(name => proto.Components.ContainsKey(name)))
            return ShipRestriction.Gear;

        if (rules.BanSpeedClothing
            && proto.TryGetComponent<ClothingSpeedModifierComponent>(out var speed, _factory)
            && (speed.WalkModifier > 1f || speed.SprintModifier > 1f))
        {
            return ShipRestriction.Gear;
        }

        return ShipRestriction.None;
    }

    private bool FromFolder(EntityPrototype proto, HashSet<string> ids)
    {
        if (ids.Count == 0)
            return false;

        if (ids.Contains(proto.ID))
            return true;

        foreach (var (parent, _) in _proto.EnumerateAllParents<EntityPrototype>(proto.ID))
        {
            if (ids.Contains(parent))
                return true;
        }

        return false;
    }

    private bool IsAdminOnly(EntityPrototype proto, ShipRestrictionsPrototype rules)
    {
        if (_adminFolderIds.Contains(proto.ID))
            return true;

        foreach (var category in proto.Categories)
        {
            if (category.ID == "Debug")
                return true;
        }

        var suffix = proto.EditorSuffix;
        return suffix != null && rules.AdminSuffixes.Any(s => suffix.Contains(s, StringComparison.Ordinal));
    }

    private bool UsesAntagCurrency(EntityPrototype proto, ShipRestrictionsPrototype rules)
    {
        if (proto.TryGetComponent<Content.Shared.Store.Components.StoreComponent>(out var store, _factory)
            && store.CurrencyWhitelist.Any(c => rules.AntagCurrencies.Contains(c.Id)))
        {
            return true;
        }

        return proto.TryGetComponent<Content.Shared.Store.Components.CurrencyComponent>(out var currency, _factory)
               && currency.Price.Keys.Any(c => rules.AntagCurrencies.Contains(c.Id));
    }

    private bool IsWeaponFolderItem(EntityPrototype proto, ShipRestrictionsPrototype rules)
    {
        if (!FromFolder(proto, _weaponFolderIds))
            return false;

        if (InheritsAny(proto, rules.AllowedWeapons))
            return false;

        if (proto.TryGetComponent<TagComponent>(out var tags, _factory)
            && _tag.HasAnyTag(tags, rules.AllowedWeaponTags))
        {
            return false;
        }

        return true;
    }

    private bool InheritsAny(EntityPrototype proto, List<EntProtoId> ids)
    {
        if (ids.Count == 0)
            return false;

        foreach (var id in ids)
        {
            if (proto.ID == id.Id)
                return true;
        }

        foreach (var (parent, _) in _proto.EnumerateAllParents<EntityPrototype>(proto.ID))
        {
            foreach (var id in ids)
            {
                if (parent == id.Id)
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A wall that can't be destroyed, takes more damage to destroy than the reference wall, or resists every
    /// damage type at least as well as it and one better.
    /// </summary>
    private bool IsStrongWall(EntityPrototype proto)
    {
        // Rock is mined, not armour.
        if (!proto.HasComp<WallComponent>(_factory)
            || proto.HasComp<Content.Shared.Mining.Components.OreVeinComponent>(_factory)
            || proto.Components.ContainsKey("Gatherable"))
            return false;

        var rules = Rules;
        if (proto.ID == rules.ReferenceWall.Id || proto.ID == rules.ReferenceDiagonalWall.Id)
            return false;

        if (!_proto.TryIndex(rules.ReferenceWall, out var reference))
            return false;

        var threshold = DestructionThreshold(proto);
        var refThreshold = DestructionThreshold(reference);
        if (refThreshold == null)
            return false;

        if (threshold == null)
            return true;

        if (threshold > refThreshold)
            return true;

        if (threshold < refThreshold)
            return false;

        return ResistsBetter(ModifierSet(proto), ModifierSet(reference));
    }

    private float? DestructionThreshold(EntityPrototype proto)
    {
        if (!proto.TryGetComponent<DestructibleComponent>(out var destructible, _factory))
            return null;

        float? max = null;
        foreach (var threshold in destructible.Thresholds)
        {
            if (threshold.Trigger is DamageTrigger trigger)
                max = Math.Max(max ?? 0, trigger.Damage.Float());
        }

        return max;
    }

    private DamageModifierSetPrototype? ModifierSet(EntityPrototype proto)
    {
        return proto.TryGetComponent<DamageableComponent>(out var damageable, _factory)
               && damageable.DamageModifierSetId is { } id
               && _proto.TryIndex(id, out var set)
            ? set
            : null;
    }

    private static bool ResistsBetter(DamageModifierSetPrototype? set, DamageModifierSetPrototype? reference)
    {
        if (set == null)
            return false;

        var types = new HashSet<string>();
        foreach (var key in set.Coefficients.Keys) types.Add(key.Id);
        foreach (var key in set.FlatReductions.Keys) types.Add(key.Id);
        if (reference != null)
        {
            foreach (var key in reference.Coefficients.Keys) types.Add(key.Id);
            foreach (var key in reference.FlatReductions.Keys) types.Add(key.Id);
        }

        var better = false;
        foreach (var type in types)
        {
            var coef = set.Coefficients.GetValueOrDefault(type, 1f);
            var refCoef = reference?.Coefficients.GetValueOrDefault(type, 1f) ?? 1f;
            var flat = set.FlatReductions.GetValueOrDefault(type, 0f);
            var refFlat = reference?.FlatReductions.GetValueOrDefault(type, 0f) ?? 0f;

            if (coef > refCoef || flat < refFlat)
                return false;

            if (coef < refCoef || flat > refFlat)
                better = true;
        }

        return better;
    }

    #endregion

    #region Fills

    /// <summary>
    /// Whether something this spawns inside itself (a locker's fill, a box's contents) can be restricted.
    /// </summary>
    public bool FillMayHoldRestricted(EntityPrototype proto)
    {
        if (_fillCache.TryGetValue(proto.ID, out var cached))
            return cached;

        // Guards against fills that contain themselves.
        _fillCache[proto.ID] = false;
        var result = FirstRestrictedContent(proto) != null;
        _fillCache[proto.ID] = result;
        return result;
    }

    /// <summary>
    /// Something restricted this can fill itself with, for reports; null if nothing.
    /// </summary>
    public string? FirstRestrictedContent(EntityPrototype proto)
    {
        var isStructure = !proto.HasComp<ItemComponent>(_factory);
        var builtIn = Rules.BuiltInContainers;
        foreach (var (container, id) in PossibleContents(proto))
        {
            if (!_proto.TryIndex(id, out var content))
                continue;

            var restriction = GetRestriction(content);

            // A structure's own parts (keys in an intercom or telecom server) belong to it.
            if (isStructure && container != null && builtIn.Contains(container) && !IsStructural(restriction))
                restriction = ShipRestriction.None;

            if (restriction != ShipRestriction.None && restriction != ShipRestriction.StrongWall)
                return $"{id} ({restriction})";

            if (FillMayHoldRestricted(content))
                return $"{id} > {FirstRestrictedContent(content)}";
        }

        return null;
    }

    private IEnumerable<(string? Container, EntProtoId Id)> PossibleContents(EntityPrototype proto)
    {
        if (proto.TryGetComponent<Content.Shared.Storage.Components.StorageFillComponent>(out var storageFill, _factory))
        {
            foreach (var entry in storageFill.Contents)
            {
                if (entry.PrototypeId is { } id)
                    yield return (null, id);
            }
        }

        if (proto.TryGetComponent<Content.Shared.Containers.ContainerFillComponent>(out var containerFill, _factory))
        {
            foreach (var (container, list) in containerFill.Containers)
            {
                foreach (var id in list)
                {
                    yield return (container, id);
                }
            }
        }

        if (proto.TryGetComponent<Content.Shared.Containers.EntityTableContainerFillComponent>(out var tableFill, _factory))
        {
            foreach (var (container, table) in tableFill.Containers)
            {
                foreach (var (id, _) in _entityTable.ListSpawns(table))
                {
                    yield return (container, id);
                }
            }
        }
    }

    /// <summary>
    /// What a ship blueprint should have instead of this: the nearest ancestor that is allowed and whose fill
    /// can't hold anything restricted, or null to leave it out. The reference walls for stronger walls.
    /// </summary>
    public EntProtoId? BlueprintReplacement(EntityPrototype proto)
    {
        var restriction = GetRestriction(proto);
        if (restriction == ShipRestriction.StrongWall)
        {
            var rules = Rules;
            return proto.ID.Contains("Diagonal", StringComparison.Ordinal) ? rules.ReferenceDiagonalWall : rules.ReferenceWall;
        }

        if (restriction != ShipRestriction.None)
            return null;

        if (!FillMayHoldRestricted(proto))
            return proto.ID;

        foreach (var (parentId, parent) in _proto.EnumerateAllParents<EntityPrototype>(proto.ID))
        {
            if (parent == null || parent.Abstract)
                continue;

            if (GetRestriction(parent) == ShipRestriction.None && !FillMayHoldRestricted(parent))
                return parentId;
        }

        return null;
    }

    #endregion

    #region Enforcement

    /// <summary>
    /// Whether a grid is a player's ship.
    /// </summary>
    public bool IsPlayerShip(EntityUid? grid)
    {
        return grid != null && HasComp<ShuttleDeedComponent>(grid.Value);
    }

    /// <summary>
    /// Machines a player ship may have during the round (built, fitted and used aboard) but never keeps: lathes and
    /// fabricators. They're removed with everything in them when the ship is saved or comes out of storage.
    /// </summary>
    public bool AllowedMidRound(EntityPrototype proto)
    {
        return proto.HasComp<Content.Shared.Lathe.LatheComponent>(_factory);
    }

    /// <summary>
    /// Removes armament and swaps stronger walls for reinforced ones. Returns how many things changed. With
    /// <paramref name="keepMidRound"/> (a ship registered mid-round), what's allowed until the round ends stays.
    /// </summary>
    public int EnforceStructures(EntityUid grid, bool keepMidRound = false)
    {
        var rules = Rules;
        var changes = new List<(EntityUid Uid, ShipRestriction Restriction)>();
        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var xform))
        {
            if (uid == grid || xform.GridUid != grid)
                continue;

            var restriction = GetRestriction(uid);
            if (!IsStructural(restriction))
                continue;

            if (keepMidRound && MetaData(uid).EntityPrototype is { } proto && AllowedMidRound(proto))
                continue;

            changes.Add((uid, restriction));
        }

        foreach (var (uid, restriction) in changes)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            if (restriction == ShipRestriction.StrongWall)
            {
                var xform = Transform(uid);
                var diagonal = MetaData(uid).EntityPrototype?.ID.Contains("Diagonal", StringComparison.Ordinal) == true;
                var replacement = diagonal ? rules.ReferenceDiagonalWall : rules.ReferenceWall;
                var coords = xform.Coordinates;
                var rotation = xform.LocalRotation;
                Del(uid);
                var wall = Spawn(replacement, coords);
                _transform.SetLocalRotation(wall, rotation);
                continue;
            }

            Del(uid);
        }

        return changes.Count;
    }

    /// <summary>
    /// Deletes everything aboard that a player ship may not keep, wherever it is stored. Armament and walls are
    /// <see cref="EnforceStructures"/>'s job; people and their minds are never touched.
    /// </summary>
    public int RemoveRestrictedItems(EntityUid grid)
    {
        var doomed = new List<EntityUid>();
        var query = EntityQueryEnumerator<TransformComponent>();
        while (query.MoveNext(out var uid, out var xform))
        {
            if (uid == grid || xform.GridUid != grid || HasComp<Content.Shared.Mind.Components.MindContainerComponent>(uid))
                continue;

            var restriction = GetRestriction(uid);
            if (restriction != ShipRestriction.None && !IsStructural(restriction))
                doomed.Add(uid);
        }

        foreach (var uid in doomed)
        {
            if (!TerminatingOrDeleted(uid))
                Del(uid);
        }

        return doomed.Count;
    }

    /// <summary>
    /// Makes a ship fit the rules: for a ship fresh from the shipyard or out of storage.
    /// </summary>
    public void EnforceAll(EntityUid grid)
    {
        var structures = EnforceStructures(grid);
        var items = RemoveRestrictedItems(grid);
        var materials = CapStoredMaterials(grid);
        if (structures + items + materials > 0)
        {
            Log.Info($"Ship {ToPrettyString(grid)}: removed or replaced {structures} armament/wall pieces and {items} restricted items, "
                     + $"took {materials} units of stored material out of machines.");
        }
    }

    /// <summary>
    /// Material stored inside machines (ore processors, silos, sheetifiers, printers, generator fuel) never goes past
    /// what each machine is built with: nothing for most of them, the starting fuel for a ship's generator. Otherwise
    /// stored material would carry valuables (plasma, gold, uranium...) from round to round that aren't allowed aboard
    /// as items. Only ever takes material away, never adds any. Returns how many units it took.
    /// </summary>
    public int CapStoredMaterials(EntityUid grid)
    {
        var found = new List<(EntityUid Uid, Content.Shared.Materials.MaterialStorageComponent Storage)>();
        var query = EntityQueryEnumerator<Content.Shared.Materials.MaterialStorageComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var storage, out var xform))
        {
            if (xform.GridUid == grid && storage.Storage.Count > 0)
                found.Add((uid, storage));
        }

        var taken = 0;
        foreach (var (uid, storage) in found)
        {
            if (TerminatingOrDeleted(uid))
                continue;

            // What it's built with: the prototype's own storage.
            Dictionary<ProtoId<Content.Shared.Materials.MaterialPrototype>, int>? start = null;
            if (MetaData(uid).EntityPrototype is { } proto
                && proto.TryGetComponent<Content.Shared.Materials.MaterialStorageComponent>(out var built, _factory))
            {
                start = built.Storage;
            }

            foreach (var (material, amount) in storage.Storage.ToList())
            {
                var cap = start != null && start.TryGetValue(material, out var allowed) ? Math.Max(0, allowed) : 0;
                if (amount <= cap)
                    continue;

                // Only this machine's own store, never a silo it draws from.
                if (_materials.TryChangeMaterialAmount(uid, material.Id, cap - amount, storage, localOnly: true))
                    taken += amount - cap;
            }
        }

        return taken;
    }

    /// <summary>
    /// Construction may not turn something on a player ship into armament or a stronger wall.
    /// </summary>
    public bool BlocksConstruction(EntityUid uid, string? newPrototype)
    {
        if (newPrototype == null || !_proto.TryIndex<EntityPrototype>(newPrototype, out var proto))
            return false;

        if (GetRestriction(proto) == ShipRestriction.None || AllowedMidRound(proto) || !IsPlayerShip(Transform(uid).GridUid))
            return false;

        DenyPopup(uid, "ship-restriction-construction-denied");
        return true;
    }

    private void OnAnchorAttempt(Entity<AnchorableComponent> ent, ref AnchorAttemptEvent args)
    {
        if (args.Cancelled || GetRestriction(ent.Owner) == ShipRestriction.None || !IsPlayerShip(Transform(ent).GridUid))
            return;

        if (MetaData(ent).EntityPrototype is { } proto && AllowedMidRound(proto))
            return;

        _popup.PopupEntity(Loc.GetString("ship-restriction-anchor-denied"), ent, args.User);
        args.Cancel();
    }

    private void DenyPopup(EntityUid uid, string message)
    {
        var now = _timing.CurTime;
        if (_nextPopup.TryGetValue(uid, out var next) && now < next)
            return;

        _nextPopup[uid] = now + TimeSpan.FromSeconds(1);
        if (_nextPopup.Count > 128)
            _nextPopup.Clear();

        _popup.PopupEntity(Loc.GetString(message), uid);
    }

    #endregion
}

public enum ShipRestriction : byte
{
    None,

    /// <summary>
    /// Ship guns, fire control, shield generators, turrets, and boards or flatpacks for them.
    /// </summary>
    Armament,

    /// <summary>
    /// Walls stronger than reinforced walls.
    /// </summary>
    StrongWall,

    /// <summary>
    /// Guns, ammunition, real melee weapons, grenades.
    /// </summary>
    Weapon,

    Contraband,

    /// <summary>
    /// ID cards and PDAs.
    /// </summary>
    Identity,

    /// <summary>
    /// Headsets and encryption keys.
    /// </summary>
    Comms,

    /// <summary>
    /// Steal objective targets.
    /// </summary>
    Objective,

    /// <summary>
    /// Listed by name in the rules: special equipment, coffins, presents, explosive payloads.
    /// </summary>
    Listed,

    /// <summary>
    /// Admin-only and debug things.
    /// </summary>
    Admin,

    /// <summary>
    /// Supermatter, singularity and tesla generation and containment.
    /// </summary>
    Hazard,

    /// <summary>
    /// Cult, heretic, wizard and other antagonist gear, uplinks and telecrystals.
    /// </summary>
    Antag,

    /// <summary>
    /// Security and response team non-lethal gear: flashes, handcuffs (stun batons, tasers and disablers are weapons).
    /// </summary>
    Security,

    /// <summary>
    /// Research and technology disks, anomaly cores, glimmer gear, and anything only researched at a high tier.
    /// </summary>
    Science,

    /// <summary>
    /// Medicine and medical gear: medipens, hyposprays, kits, healing items, pills, clone and cryo pods.
    /// </summary>
    Medical,

    /// <summary>
    /// Chemical containers holding anything but food and drink.
    /// </summary>
    Chemical,

    /// <summary>
    /// Plants, seeds and produce with mutated or otherwise altered genetics.
    /// </summary>
    CustomPlant,

    /// <summary>
    /// Gold, silver, diamond, plasma, uranium and bananium materials and ores, and plasma, tritium or frezon gas.
    /// </summary>
    Valuable,

    /// <summary>
    /// Armour that really protects: helmets, vests, suits, shields.
    /// </summary>
    Armor,

    /// <summary>
    /// Hand and power tools: engineering, mining and the like.
    /// </summary>
    Tool,

    /// <summary>
    /// Working gear: space and fire protection, jetpacks, special boots, vision and status HUDs, disguises, implants,
    /// access and construction devices, lights.
    /// </summary>
    Gear,

    /// <summary>
    /// Seeds, plants, hydroponics trays and botany tools.
    /// </summary>
    Botany,

    /// <summary>
    /// Mech suits, their parts and equipment.
    /// </summary>
    Mech,

    /// <summary>
    /// Structures not allowed on a player ship at all: gas miners and station terminals (communications, crew
    /// monitoring, cameras, records), and their boards.
    /// </summary>
    BannedFixture,
}
