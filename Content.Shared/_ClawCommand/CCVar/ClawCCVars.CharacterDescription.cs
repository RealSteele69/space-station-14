using Robust.Shared.Configuration;

namespace Content.Shared._ClawCommand.CCVar;

public sealed partial class ClawCCVars
{
    // The physical appearance description is the original flavor text and keeps using
    // ic.flavor_text (on/off) and ic.flavor_text_length (limit) from CCVars.

    /// <summary>
    /// Maximum length of a character's lore / personality background.
    /// </summary>
    public static readonly CVarDef<int> MaxCharacterBackgroundLength =
        CVarDef.Create("ic.character_background_length", 1024, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Whether characters can list their sexual interests. When off, the field is hidden in the
    /// character editor and on examine, but whatever players already wrote is kept.
    /// </summary>
    public static readonly CVarDef<bool> SexualInterestsEnabled =
        CVarDef.Create("ic.sexual_interests", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Maximum length of a character's sexual interests.
    /// </summary>
    public static readonly CVarDef<int> MaxSexualInterestsLength =
        CVarDef.Create("ic.sexual_interests_length", 1024, CVar.SERVER | CVar.REPLICATED);
}
