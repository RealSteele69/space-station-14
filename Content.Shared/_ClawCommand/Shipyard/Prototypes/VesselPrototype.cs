// SPDX-License-Identifier: AGPL-3.0-or-later
// Vessel listings for shipyard consoles. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using Content.Shared.Access;
using Content.Shared.Guidebook;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;
using Robust.Shared.Utility;

namespace Content.Shared._ClawCommand.Shipyard.Prototypes;

/// <summary>
/// A ship that shipyard consoles can sell.
/// </summary>
[Prototype]
public sealed partial class VesselPrototype : IPrototype, IInheritingPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<VesselPrototype>))]
    public string[]? Parents { get; private set; }

    [NeverPushInheritance]
    [AbstractDataField]
    public bool Abstract { get; private set; }

    /// <summary>
    /// Vessel name.
    /// </summary>
    [DataField]
    public string Name = string.Empty;

    /// <summary>
    /// Short description of the vessel.
    /// </summary>
    [DataField]
    public string Description = string.Empty;

    /// <summary>
    /// The price of the vessel.
    /// </summary>
    [DataField(required: true)]
    public int Price;

    /// <summary>
    /// The size of the vessel.
    /// </summary>
    [DataField(required: true)]
    public VesselSize Category = VesselSize.Small;

    /// <summary>
    /// Which shipyard consoles list it.
    /// </summary>
    [DataField(required: true)]
    public ShipyardConsoleUiKey Group = ShipyardConsoleUiKey.Shipyard;

    /// <summary>
    /// What the vessel is for.
    /// </summary>
    [DataField("class")]
    public List<VesselClass> Classes = new();

    /// <summary>
    /// What powers the vessel.
    /// </summary>
    [DataField("engine")]
    public List<VesselEngine> Engines = new();

    /// <summary>
    /// Access the buyer's ID needs, if any.
    /// </summary>
    [DataField]
    public ProtoId<AccessLevelPrototype>? Access;

    /// <summary>
    /// The grid file, e.g. /Maps/_ClawCommand/Ships/pioneer.yml.
    /// </summary>
    [DataField(required: true)]
    public ResPath ShuttlePath = default!;

    /// <summary>
    /// Guidebook page about the vessel.
    /// </summary>
    [DataField]
    public ProtoId<GuideEntryPrototype>? GuidebookPage;

    /// <summary>
    /// The listed price must be at least this many times what the ship appraises for, so buying and
    /// selling a fresh ship never makes money. Checked by the shipyard test.
    /// </summary>
    [DataField]
    public float MinPriceMarkup = 1.05f;

    /// <summary>
    /// Components added to the ship grid when it is bought.
    /// </summary>
    [DataField]
    [AlwaysPushInheritance]
    public ComponentRegistry AddComponents { get; set; } = new();
}

public enum VesselSize : byte
{
    All, // Placeholder meaning "every size" in filters, never on a vessel.
    Micro,
    Small,
    Medium,
    Large,
}

public enum VesselClass : byte
{
    All, // Placeholder meaning "every class" in filters, never on a vessel.
    // Security
    Capital,
    Detainment,
    Detective,
    Fighter,
    Patrol,
    Pursuit,
    // Capabilities
    Expedition,
    Scrapyard,
    // General
    Salvage,
    Science,
    Cargo,
    Chemistry,
    Botany,
    Engineering,
    Atmospherics,
    Mercenary,
    Medical,
    Civilian, // Service catch-all: reporter, legal, entertainment, misc.
    Kitchen,
    // Antagonist ships
    Syndicate,
    Pirate,
}

public enum VesselEngine : byte
{
    All, // Placeholder meaning "every engine" in filters, never on a vessel.
    AME,
    TEG,
    Supermatter,
    Tesla,
    Singularity,
    Solar,
    RTG,
    APU,
    Welding,
    Plasma,
    Uranium,
    Bananium,
    Nuclear,
}
