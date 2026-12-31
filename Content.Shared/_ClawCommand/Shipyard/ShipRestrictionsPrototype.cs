// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Shipyard;

/// <summary>
/// What player ships may not have built in or keep between rounds. The rules use the "Default" one.
/// Entries apply to the listed prototypes and everything inheriting from them.
/// </summary>
[Prototype]
public sealed partial class ShipRestrictionsPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    /// Always allowed, whatever the other rules say (televisions, mouth swabs, body bags...).
    /// </summary>
    [DataField]
    public List<EntProtoId> AlwaysAllowed = new();

    /// <summary>
    /// Containers of a structure that hold its own parts: machine boards and parts, computer boards, radio keys.
    /// What is in them belongs to the structure and stays with it.
    /// </summary>
    [DataField]
    public List<string> BuiltInContainers = new();

    /// <summary>
    /// Entities defined in prototype folders with one of these names are weapons (melee, guns, ammunition,
    /// grenades). Matched against the folder path, case-insensitively.
    /// </summary>
    [DataField]
    public List<string> WeaponFolders = new() { "/Weapons/" };

    /// <summary>
    /// Weapon-folder items that are really tools or aids, not weapons.
    /// </summary>
    [DataField]
    public List<EntProtoId> AllowedWeapons = new();

    /// <summary>
    /// Weapon-folder items with any of these tags are tools, not weapons.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> AllowedWeaponTags = new();

    /// <summary>
    /// Things that may never be kept aboard, whatever else they are: items and structures alike.
    /// </summary>
    [DataField]
    public List<EntProtoId> ForbiddenItems = new();

    /// <summary>
    /// Anything with one of these components may never be kept aboard (cyborg modules...).
    /// </summary>
    [DataField]
    public List<string> ForbiddenComponents = new();

    /// <summary>
    /// Components that make a structure ship armament: ship guns, their fire control, shield generators.
    /// </summary>
    [DataField]
    public List<string> ArmamentComponents = new();

    /// <summary>
    /// Entities defined in prototype folders matching one of these are antagonist gear (cults, heretics, wizards...).
    /// </summary>
    [DataField]
    public List<string> AntagFolders = new();

    /// <summary>
    /// Stores and currency in these currencies are antagonist gear: uplinks, telecrystals, spellbooks.
    /// </summary>
    [DataField]
    public List<string> AntagCurrencies = new();

    /// <summary>
    /// Entities defined in prototype folders matching one of these are station engine hazards.
    /// </summary>
    [DataField]
    public List<string> HazardFolders = new();

    /// <summary>
    /// Components of engine hazards: supermatter, singularity and tesla generation and containment.
    /// </summary>
    [DataField]
    public List<string> HazardComponents = new();

    /// <summary>
    /// Engine hazard parts without a telling component.
    /// </summary>
    [DataField]
    public List<EntProtoId> HazardEntities = new();

    /// <summary>
    /// Components of security and response team non-lethal gear: stun batons, handcuffs.
    /// </summary>
    [DataField]
    public List<string> SecurityComponents = new();

    /// <summary>
    /// Security and response team non-lethal gear without a telling component (flashes).
    /// </summary>
    [DataField]
    public List<EntProtoId> SecurityEntities = new();

    /// <summary>
    /// Entities from prototype folders matching one of these, or whose editor suffix contains one of
    /// <see cref="AdminSuffixes"/>, are admin-only.
    /// </summary>
    [DataField]
    public List<string> AdminFolders = new();

    [DataField]
    public List<string> AdminSuffixes = new();

    /// <summary>
    /// Components of science gear a ship can't keep: research and technology disks, anomaly cores, glimmer sources.
    /// </summary>
    [DataField]
    public List<string> ScienceComponents = new();

    /// <summary>
    /// Entities defined in prototype folders matching one of these are science gear.
    /// </summary>
    [DataField]
    public List<string> ScienceFolders = new();

    /// <summary>
    /// What a lathe can only make after researching a technology of at least this tier is science gear,
    /// and so are machines built from such boards. 0 turns this off.
    /// </summary>
    [DataField]
    public int ResearchTierLimit = 2;

    /// <summary>
    /// Entities defined in prototype folders matching one of these are medical gear: medipens, hyposprays, kits,
    /// healing items, defibrillators, analysers, surgery tools.
    /// </summary>
    [DataField]
    public List<string> MedicalFolders = new();

    /// <summary>
    /// Components of medical gear and medbay machines: healing items, pills, clone pods, cryo pods.
    /// </summary>
    [DataField]
    public List<string> MedicalComponents = new();

    /// <summary>
    /// Items with one of these components hold chemicals: beakers, bottles, jugs, syringes, vials.
    /// </summary>
    [DataField]
    public List<string> ChemicalContainerComponents = new();

    /// <summary>
    /// Solutions that describe what a container is made of rather than what it holds.
    /// </summary>
    [DataField]
    public List<string> IgnoredSolutions = new();

    /// <summary>
    /// Reagent groups a chemical container may hold and still be kept: food and drink.
    /// </summary>
    [DataField]
    public List<string> AllowedReagentGroups = new();

    /// <summary>
    /// Material stacks made of any of these are valuable or reactive resources: gold, silver, diamond, plasma,
    /// uranium, bananium and their ores.
    /// </summary>
    [DataField]
    public List<string> ValuableMaterials = new();

    /// <summary>
    /// Gas tanks and canisters holding any of these gases are reactive resources (names of the Gas enum).
    /// </summary>
    [DataField]
    public List<string> ReactiveGases = new();

    /// <summary>
    /// Structures with one of these components may not be on a player ship at all (gas miners).
    /// </summary>
    [DataField]
    public List<string> BannedFixtureComponents = new();

    /// <summary>
    /// Worn gear that protects in a fight: an item that cuts any of <see cref="ArmorCombatTypes"/> to this fraction
    /// or less (0.9 is a 10% cut), or takes a flat amount off any damage type, can't be kept. Jackets with a token
    /// 5% don't count.
    /// </summary>
    [DataField]
    public float ArmorMaxCoefficient = 0.9f;

    /// <summary>
    /// The damage types that count for <see cref="ArmorMaxCoefficient"/>.
    /// </summary>
    [DataField]
    public List<string> ArmorCombatTypes = new();

    /// <summary>
    /// Specialist protection (acid, radiation, cold, shock): clothing that cuts any other damage type to this fraction
    /// or less can't be kept either. Lab coats and aprons with a token resistance pass.
    /// </summary>
    [DataField]
    public float ArmorSpecialMaxCoefficient = 0.5f;

    /// <summary>
    /// Tools with any of these qualities (prying, welding, screwing, cutting, anchoring, pulsing, sawing...) can't
    /// be kept: hand tools of every trade.
    /// </summary>
    [DataField]
    public List<string> ToolQualities = new();

    /// <summary>
    /// Tools without a tool component that still count (pickaxes, shovels), by tag.
    /// </summary>
    [DataField]
    public List<ProtoId<TagPrototype>> ToolTags = new();

    /// <summary>
    /// Components that make an item working gear and not decoration: space and fire protection, jetpacks and boots
    /// that grip or speed, insulation, night and thermal sight, status HUDs, disguises, implants, access and
    /// construction devices, lights, shields and the like.
    /// </summary>
    [DataField]
    public List<string> GearComponents = new();

    /// <summary>
    /// Items that carry a gear component but are harmless: toy stamps, novelty lights.
    /// </summary>
    [DataField]
    public List<EntProtoId> AllowedGear = new();

    /// <summary>
    /// Clothing that makes a wearer faster than normal can't be kept.
    /// </summary>
    [DataField]
    public bool BanSpeedClothing = true;

    /// <summary>
    /// Structures that may not be on a player ship at all, by prototype: fabricators, circuit printers, chemistry
    /// dispensers and armoured combat vehicles. Boards and flatpacks for them count too.
    /// </summary>
    [DataField]
    public List<EntProtoId> BannedFixtures = new();

    /// <summary>
    /// Entities defined in prototype folders matching one of these are botany: seeds, trays, tools, plants.
    /// </summary>
    [DataField]
    public List<string> BotanyFolders = new();

    /// <summary>
    /// Entities defined in prototype folders matching one of these are mech suits, their parts and gear.
    /// </summary>
    [DataField]
    public List<string> MechFolders = new();

    /// <summary>
    /// Steal objectives inheriting from these don't make their targets objective items: thieves' collections of
    /// everyday things (lamps, stamps, figurines).
    /// </summary>
    [DataField]
    public List<EntProtoId> IgnoredObjectiveParents = new();

    /// <summary>
    /// The strongest wall a player ship may have. Walls that are stronger are replaced with it.
    /// </summary>
    [DataField]
    public EntProtoId ReferenceWall = "WallReinforced";

    /// <summary>
    /// The replacement for stronger diagonal walls.
    /// </summary>
    [DataField]
    public EntProtoId ReferenceDiagonalWall = "WallReinforcedDiagonal";
}
