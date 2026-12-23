// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chat.Prototypes;
using Content.Shared.Humanoid;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - a part of the body that can be touched in the intimacy panel.
/// </summary>
/// <remarks>
///     Shapes are rectangles on the 32x32 body sprite, written "x0,y0,x1,y1" in sprite pixels with y growing
///     downwards. <see cref="IntimacyAngle.Side"/> shapes are for someone facing right; facing left mirrors them.
///     A zone without a shape for a view can still be reached from the zone list, it just isn't drawn.
/// </remarks>
[Prototype]
public sealed partial class IntimacyZonePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    /// <summary>
    ///     Name in the panel and in the narration ("{target}'s neck").
    /// </summary>
    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    ///     Names to use instead when the character has a marking on a layer, e.g. "muzzle" for lips with a snout.
    ///     The first match wins.
    /// </summary>
    [DataField]
    public List<IntimacyZoneNameVariant> NameVariants = new();

    /// <summary>
    ///     The zone only exists on characters with a marking on any of these layers (tails). Empty: everyone.
    /// </summary>
    [DataField]
    public List<HumanoidVisualLayers> RequiresAnyLayer = new();

    [DataField]
    public Dictionary<IntimacyAngle, List<Box2>> Shapes = new();

    /// <summary>
    ///     Inventory slots whose clothing covers this zone, outermost first. The first one worn is named in the
    ///     narration ("through her jumpsuit") and blocks actions that need bare skin.
    /// </summary>
    [DataField]
    public List<string> CoveredBy = new();

    /// <summary>
    ///     Covered whenever the character's mouth is blocked (masks that aren't pulled down, sealed helmets).
    /// </summary>
    [DataField]
    public bool Mouth;

    /// <summary>
    ///     0..1, how strongly touches here tend to get a reaction.
    /// </summary>
    [DataField]
    public float Sensitivity = 0.5f;

    /// <summary>
    ///     Wins over other zones where shapes overlap.
    /// </summary>
    [DataField]
    public int Priority;

    [DataField]
    public int Order;
}

[DataDefinition]
public sealed partial class IntimacyZoneNameVariant
{
    [DataField(required: true)]
    public HumanoidVisualLayers Layer;

    [DataField(required: true)]
    public LocId Name;
}

/// <summary>
///     Claw Command - something one partner can do to a zone of the other.
///     Narration comes from "intimacy-act-[id]-..." locale strings, see IntimacySystem.Text.
/// </summary>
[Prototype]
public sealed partial class IntimacyActionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public IntimacyMeans Means;

    [DataField(required: true)]
    public List<ProtoId<IntimacyZonePrototype>> Zones = new();

    /// <summary>
    ///     Can't be done through clothing.
    /// </summary>
    [DataField]
    public bool RequiresBare;

    /// <summary>
    ///     Works with a covered mouth (whispering).
    /// </summary>
    [DataField]
    public bool IgnoresMouthCover;

    /// <summary>
    ///     Whether gentle/firm/rough changes anything. Otherwise it's always narrated as gentle.
    /// </summary>
    [DataField]
    public bool UsesFirmness = true;

    [DataField]
    public SoundSpecifier? Sound;

    /// <summary>
    ///     0..1, how strongly it tends to get a reaction.
    /// </summary>
    [DataField]
    public float Intensity = 0.5f;

    /// <summary>
    ///     The feeling a reaction to it expresses, instead of the one picked from the partner's mood.
    /// </summary>
    [DataField]
    public IntimacyFeeling? Feeling;

    [DataField]
    public int Order;
}

/// <summary>
///     Claw Command - a position two partners can agree to. It decides who reaches which zone with what, which
///     activities are possible, and how the partners are turned and laid down in the game.
/// </summary>
[Prototype]
public sealed partial class IntimacyPositionPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public LocId Category = "intimacy-category-standing";

    [DataField]
    public IntimacyFacing Facing = IntimacyFacing.None;

    [DataField(required: true)]
    public IntimacyRole A = default!;

    /// <summary>
    ///     The other side. Null for symmetric positions, where both partners use <see cref="A"/>.
    /// </summary>
    [DataField]
    public IntimacyRole? B;

    [DataField]
    public List<IntimacyPositionActivity> Activities = new();

    /// <summary>
    ///     The position a session starts in. Exactly one position should have this.
    /// </summary>
    [DataField]
    public bool Default;

    /// <summary>
    ///     Partners can turn each other around in it.
    /// </summary>
    [DataField]
    public bool CanTurnPartner;

    [DataField]
    public int Order;

    public bool Symmetric => B == null;

    public IntimacyRole GetRole(IntimacyRoleSlot slot)
    {
        return slot == IntimacyRoleSlot.A ? A : B ?? A;
    }
}

[DataDefinition]
public sealed partial class IntimacyRole
{
    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public IntimacyPosture Posture = IntimacyPosture.Standing;

    /// <summary>
    ///     How this side sees the partner. Null: however the partner actually faces them in the game.
    /// </summary>
    [DataField]
    public IntimacyView? View;

    /// <summary>
    ///     What this side reaches on the partner, per angle the partner is seen from.
    ///     Fixed views only need their own angle.
    /// </summary>
    [DataField]
    public Dictionary<IntimacyAngle, IntimacyReach> Reach = new();

    /// <summary>
    ///     This side has to be sitting (buckled into a chair, bed or similar).
    /// </summary>
    [DataField]
    public bool RequiresSeat;

    /// <summary>
    ///     This side has to be right next to a wall, window or door.
    /// </summary>
    [DataField]
    public bool RequiresWall;
}

[DataDefinition]
public sealed partial class IntimacyReach
{
    [DataField]
    public List<ProtoId<IntimacyZonePrototype>> Hands = new();

    [DataField]
    public List<ProtoId<IntimacyZonePrototype>> Mouth = new();

    [DataField]
    public List<ProtoId<IntimacyZonePrototype>> Body = new();

    [DataField]
    public List<ProtoId<IntimacyZonePrototype>> Tail = new();

    public List<ProtoId<IntimacyZonePrototype>> Get(IntimacyMeans means)
    {
        return means switch
        {
            IntimacyMeans.Hands => Hands,
            IntimacyMeans.Mouth => Mouth,
            IntimacyMeans.Body => Body,
            _ => Tail,
        };
    }
}

[DataDefinition]
public sealed partial class IntimacyPositionActivity
{
    [DataField(required: true)]
    public ProtoId<IntimacyActivityPrototype> Activity;

    /// <summary>
    ///     Which side can lead it.
    /// </summary>
    [DataField]
    public List<IntimacyRoleSlot> Leads = new() { IntimacyRoleSlot.A, IntimacyRoleSlot.B };

    /// <summary>
    ///     Only while the partner is seen from this angle (positions that follow the partner's facing).
    /// </summary>
    [DataField]
    public IntimacyAngle? RequiresAngle;
}

/// <summary>
///     Claw Command - something two partners do together for a while, at a pace either of them can change.
///     Narration comes from "intimacy-activity-[id]-..." locale strings.
/// </summary>
[Prototype]
public sealed partial class IntimacyActivityPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField]
    public List<IntimacyPace> Paces = new()
    {
        IntimacyPace.Slow,
        IntimacyPace.Steady,
        IntimacyPace.Fast,
        IntimacyPace.Frantic,
    };

    /// <summary>
    ///     Seconds between narration lines at each pace (slow, steady, fast, frantic).
    /// </summary>
    [DataField]
    public List<float> LineIntervals = new() { 10f, 8.5f, 7f, 6f };

    /// <summary>
    ///     Rhythm sound, played on every beat.
    /// </summary>
    [DataField]
    public SoundSpecifier? BeatSound;

    /// <summary>
    ///     Seconds between beats at each pace.
    /// </summary>
    [DataField]
    public List<float> BeatIntervals = new() { 1.5f, 1.05f, 0.75f, 0.55f };

    /// <summary>
    ///     Beat volume in dB at each pace.
    /// </summary>
    [DataField]
    public List<float> BeatVolumes = new() { -10f, -8f, -6f, -5f };

    /// <summary>
    ///     Played with some narration lines (kisses, licks).
    /// </summary>
    [DataField]
    public SoundSpecifier? LineSound;

    [DataField]
    public float LineSoundChance = 0.6f;

    /// <summary>
    ///     Chance per line that the partner reacts, at each pace. The leader reacts less often.
    /// </summary>
    [DataField]
    public List<float> ReactionChances = new() { 0.3f, 0.4f, 0.55f, 0.7f };

    /// <summary>
    ///     Both partners can climax during it.
    /// </summary>
    [DataField]
    public bool Climax;

    /// <summary>
    ///     The feeling reactions lean towards when the partner's mood doesn't say otherwise.
    /// </summary>
    [DataField]
    public IntimacyFeeling Feeling = IntimacyFeeling.Pleasure;

    /// <summary>
    ///     Neither side leads: both react equally.
    /// </summary>
    [DataField]
    public bool Mutual;

    [DataField]
    public int Order;

    public float Pick(List<float> perPace, IntimacyPace pace, float fallback)
    {
        var i = (int) pace;
        return i < perPace.Count ? perPace[i] : perPace.Count > 0 ? perPace[^1] : fallback;
    }
}

/// <summary>
///     Claw Command - a sound a participant can make, by hand from the panel or as a reaction.
///     Either one of the character's own emote sounds (purrs, whines, chirps...) or a sound set of its own (moans).
/// </summary>
[Prototype]
public sealed partial class IntimacyVoicePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    ///     Play this emote from the character's own voice. The voice is only offered if their voice has it.
    /// </summary>
    [DataField]
    public ProtoId<EmotePrototype>? Emote;

    [DataField]
    public SoundSpecifier? Feminine;

    [DataField]
    public SoundSpecifier? Masculine;

    [DataField]
    public SoundSpecifier? FeminineHeated;

    [DataField]
    public SoundSpecifier? MasculineHeated;

    [DataField]
    public List<IntimacyFeeling> Feelings = new();

    [DataField]
    public int Order;
}
