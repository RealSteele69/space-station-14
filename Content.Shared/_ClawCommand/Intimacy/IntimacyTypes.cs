// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - the intimacy panel, opened on a partner from the examine tooltip's heart button.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyUiKey : byte
{
    Key,
}

/// <summary>
///     Which side of the partner faces whoever is looking at them in the panel.
///     Front shows their south sprite, Back the north one, Left and Right the side profiles.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyView : byte
{
    Front,
    Back,
    Left,
    Right,
}

/// <summary>
///     The views collapsed to the three body layouts the zones are drawn for. Left is the mirror of Right.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyAngle : byte
{
    Front,
    Back,
    Side,
}

/// <summary>
///     What an action is done with. Positions decide which zones each of these can reach.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyMeans : byte
{
    Hands,
    Mouth,
    Body,
    Tail,
}

[Serializable, NetSerializable]
public enum IntimacyFirmness : byte
{
    Gentle,
    Firm,
    Rough,
}

/// <summary>
///     The feel the actor goes for. Flavours the end of their action lines.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyIntent : byte
{
    Tender,
    Teasing,
    Playful,
    Hungry,
}

/// <summary>
///     How a participant carries themselves towards their partner. Set by the player, shown to the partner.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyStance : byte
{
    None,
    Dominant,
    Submissive,
    Switch,
}

/// <summary>
///     How a participant feels right now. Set by the player (climaxing sets <see cref="Afterglow"/>).
///     Changes how they react to being touched and which sounds they make.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyMood : byte
{
    Neutral,
    Aloof,
    Playful,
    Shy,
    InHeat,
    AtPeak,
    Yielding,
    Devoted,
    Afterglow,
}

[Serializable, NetSerializable]
public enum IntimacyPace : byte
{
    Slow,
    Steady,
    Fast,
    Frantic,
}

[Serializable, NetSerializable]
public enum IntimacyPosture : byte
{
    Standing,
    Kneeling,
    Sitting,
    Lying,
}

/// <summary>
///     The two sides of a position. Symmetric positions use the same definition for both.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyRoleSlot : byte
{
    A,
    B,
}

/// <summary>
///     How a position turns the two participants when it starts.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyFacing : byte
{
    /// <summary>Leave everyone facing wherever they face.</summary>
    None,

    /// <summary>A and B turn towards each other.</summary>
    FaceEachOther,

    /// <summary>A turns towards B, B turns away from A, so A ends up behind B.</summary>
    ABehindB,
}

/// <summary>
///     What a proposal waiting for the partner's answer is about.
/// </summary>
[Serializable, NetSerializable]
public enum IntimacyProposalKind : byte
{
    Position,
    Activity,
}

/// <summary>
///     The feeling behind a reaction. Voices list which feelings they can express.
/// </summary>
public enum IntimacyFeeling : byte
{
    Content,
    Pleasure,
    Needy,
    Peak,
    Playful,
    Shy,
    Surprised,
    Assertive,
    Restrained,
}
