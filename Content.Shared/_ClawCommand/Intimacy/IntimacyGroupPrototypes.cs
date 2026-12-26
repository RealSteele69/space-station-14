// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - a way three or four people arrange themselves together, built from ordinary two-person positions:
///     each listed pair of places is in one of them (behind and middle in "all fours", middle and front in "on all
///     fours, facing"), so everything those positions offer (touches, reach, activities) works between those two as
///     usual. Linked pairs that aren't listed get <see cref="Fallback"/>.
/// </summary>
/// <remarks>
///     Everyone given a place has to accept. Group members left without a place watch from close by (the fallback).
///     Narration: "intimacy-arr-[id]-N", with each place's id in lower case as an argument ($front, $middle...).
/// </remarks>
[Prototype]
public sealed partial class IntimacyArrangementPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public List<IntimacyArrangementSlot> Slots = new();

    [DataField(required: true)]
    public List<IntimacyArrangementPair> Pairs = new();

    /// <summary>
    ///     The position for linked pairs the arrangement doesn't list (people across from each other).
    /// </summary>
    [DataField]
    public ProtoId<IntimacyPositionPrototype> Fallback = "GroupNear";

    /// <summary>
    ///     What the group can do together in it, each started at once with one yes from everyone.
    /// </summary>
    [DataField]
    public List<ProtoId<IntimacyGroupActivityPrototype>> Activities = new();

    [DataField]
    public int Order;

    public int RequiredSlots
    {
        get
        {
            var count = 0;
            foreach (var slot in Slots)
            {
                if (!slot.Optional)
                    count++;
            }

            return count;
        }
    }

    public IntimacyArrangementSlot? GetSlot(string id)
    {
        foreach (var slot in Slots)
        {
            if (slot.Id == id)
                return slot;
        }

        return null;
    }
}

[DataDefinition]
public sealed partial class IntimacyArrangementSlot
{
    /// <summary>
    ///     Lower case, letters only: it's the argument name in narration ($middle).
    /// </summary>
    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    ///     Only filled when the group is big enough.
    /// </summary>
    [DataField]
    public bool Optional;
}

[DataDefinition]
public sealed partial class IntimacyArrangementPair
{
    /// <summary>
    ///     The place that takes side A of <see cref="Position"/>.
    /// </summary>
    [DataField(required: true)]
    public string A = string.Empty;

    [DataField(required: true)]
    public string B = string.Empty;

    [DataField(required: true)]
    public ProtoId<IntimacyPositionPrototype> Position;

    /// <summary>
    ///     Turn the two the way the position turns them. Off for pairs whose facing another pair already decides.
    /// </summary>
    [DataField]
    public bool Turn = true;

    /// <summary>
    ///     Skipped, rather than blocking the arrangement, when these two haven't opened the panel on each other
    ///     (everyone in a cuddle pile doesn't have to be with everyone).
    /// </summary>
    [DataField]
    public bool Optional;
}

/// <summary>
///     Claw Command - something a group does together in an arrangement: one ordinary activity per listed link, all
///     started at once and kept at one shared pace. Each link takes the first of its activities that the two bodies
///     and their clothes allow, so it works for every combination of genitals.
/// </summary>
/// <remarks>
///     Narration: "intimacy-gact-[id][-anatomy]-[start|stop|slow|steady|fast|frantic|climax]-N" with the places as
///     arguments ($front, $middle...) and $user for whoever stops it or climaxes. Between group lines the links'
///     own activity lines play as usual.
/// </remarks>
[Prototype]
public sealed partial class IntimacyGroupActivityPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public List<IntimacyGroupLink> Links = new();

    [DataField]
    public List<IntimacyPace> Paces = new()
    {
        IntimacyPace.Slow,
        IntimacyPace.Steady,
        IntimacyPace.Fast,
        IntimacyPace.Frantic,
    };

    /// <summary>
    ///     Seconds between narration lines (group lines and the links' own) at each pace.
    /// </summary>
    [DataField]
    public List<float> LineIntervals = new() { 9f, 7.5f, 6.5f, 5.5f };

    /// <summary>
    ///     How often a line is about the whole group rather than one link.
    /// </summary>
    [DataField]
    public float GroupLineChance = 0.45f;

    /// <summary>
    ///     Group lines for particular bodies, first match wins.
    /// </summary>
    [DataField]
    public List<IntimacyGroupAnatomyLines> AnatomyLines = new();

    [DataField]
    public int Order;

    public float Pick(List<float> perPace, IntimacyPace pace, float fallback)
    {
        var i = (int) pace;
        return i < perPace.Count ? perPace[i] : perPace.Count > 0 ? perPace[^1] : fallback;
    }
}

[DataDefinition]
public sealed partial class IntimacyGroupLink
{
    /// <summary>
    ///     The place that leads the link's activity.
    /// </summary>
    [DataField(required: true)]
    public string Lead = string.Empty;

    [DataField(required: true)]
    public string Partner = string.Empty;

    /// <summary>
    ///     Tried in order; the first the two can do is used.
    /// </summary>
    [DataField(required: true)]
    public List<ProtoId<IntimacyActivityPrototype>> Activities = new();

    /// <summary>
    ///     The version to go for when the bodies fit more than one (anatomy line key, "penis" or "vagina"), so two
    ///     mouths on someone with both find one each.
    /// </summary>
    [DataField]
    public string? Variant;

    /// <summary>
    ///     Left out, rather than blocking it, when nothing fits or a place is empty.
    /// </summary>
    [DataField]
    public bool Optional;
}

[DataDefinition]
public sealed partial class IntimacyGroupAnatomyLines
{
    [DataField(required: true)]
    public string Key = string.Empty;

    /// <summary>
    ///     Genitals each named place has to have, all of them.
    /// </summary>
    [DataField(required: true)]
    public Dictionary<string, List<IntimacyGenitalPart>> Parts = new();
}

/// <summary>
///     Claw Command - a way to finish: where it goes, offered by what's going on. The character's own reservoir
///     (LewdReservoirSystem) decides how much there is; <see cref="Release"/> decides where it ends up.
/// </summary>
/// <remarks>
///     Narration: "intimacy-finish-[id][-anatomy]-[small|normal|large|huge]-N", then "intimacy-finish-[id]-N". Args:
///     user (who finishes), target (the partner), part (the zone's name on the partner, when it lands on one),
///     clothing (when it lands on clothes).
/// </remarks>
[Prototype]
public sealed partial class IntimacyFinishPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public LocId? Description;

    /// <summary>
    ///     Genitals the one finishing needs, all of them.
    /// </summary>
    [DataField]
    public List<IntimacyGenitalPart> Own = new();

    /// <summary>
    ///     Features the first of <see cref="Own"/> has to have, all of them (a knot).
    /// </summary>
    [DataField]
    public List<string> Tags = new();

    /// <summary>
    ///     Genitals the partner needs, all of them.
    /// </summary>
    [DataField]
    public List<IntimacyGenitalPart> PartnerParts = new();

    /// <summary>
    ///     Genitals the partner must not have (a chest, for someone without breasts).
    /// </summary>
    [DataField]
    public List<IntimacyGenitalPart> PartnerLacks = new();

    /// <summary>
    ///     The activity running between the two has to be one of these. Empty: any activity one can climax in.
    /// </summary>
    [DataField]
    public List<ProtoId<IntimacyActivityPrototype>> Activities = new();

    /// <summary>
    ///     The running activity's anatomy lines have to be one of these ("vaginal", "penis"...). Empty: any.
    /// </summary>
    [DataField]
    public List<string> Anatomy = new();

    /// <summary>
    ///     The one finishing has to lead the activity (Lead) or be its partner (Partner). Mutual activities count as
    ///     both.
    /// </summary>
    [DataField]
    public IntimacyFinishRole Role = IntimacyFinishRole.Any;

    /// <summary>
    ///     Lands on this zone of the partner. Offered only if the zone exists on them and, with
    ///     <see cref="NeedsReach"/>, the one finishing reaches it in the position (with anything).
    /// </summary>
    [DataField]
    public ProtoId<IntimacyZonePrototype>? Zone;

    [DataField]
    public bool NeedsReach = true;

    [DataField]
    public IntimacyRelease Release = IntimacyRelease.On;

    [DataField]
    public int Order;
}

public enum IntimacyFinishRole : byte
{
    Any,
    Lead,
    Partner,
}

/// <summary>
///     Where a finish puts what the reservoir gives up.
/// </summary>
public enum IntimacyRelease : byte
{
    /// <summary>Held back: nothing comes out, no recovery time.</summary>
    None,

    /// <summary>Inside the partner: it stays there and slowly leaks out; too much overflows.</summary>
    Inside,

    /// <summary>In the partner's mouth: swallowed, what's too much spills over (and can make them sputter).</summary>
    Mouth,

    /// <summary>On the partner's zone: it marks them, and a lot of it drips onto the floor.</summary>
    On,

    /// <summary>On themselves.</summary>
    Self,
}
