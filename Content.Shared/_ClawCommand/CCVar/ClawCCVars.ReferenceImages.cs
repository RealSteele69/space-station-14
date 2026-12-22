using Robust.Shared.Configuration;

namespace Content.Shared._ClawCommand.CCVar;

public sealed partial class ClawCCVars
{
    /// <summary>
    /// Whether players can upload and view character reference images.
    /// </summary>
    public static readonly CVarDef<bool> ReferenceImagesEnabled =
        CVarDef.Create("ic.reference_images", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Total playtime, in minutes, a player needs before they can upload reference images.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMinPlaytimeMinutes =
        CVarDef.Create("ic.reference_images_min_playtime", 120, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Largest upload the server accepts, in kilobytes. The client shrinks images before uploading,
    /// so this is about what arrives on the wire, not the size of the file the player picked.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImageMaxUploadKb =
        CVarDef.Create("ic.reference_image_max_upload_kb", 2048, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Longest side, in pixels, of a stored reference image. Bigger images are scaled down.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImageMaxDimension =
        CVarDef.Create("ic.reference_image_max_dimension", 1024, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Largest file, in megabytes, the character editor will even try to open.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImageMaxFileMb =
        CVarDef.Create("ic.reference_image_max_file_mb", 15, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Most reference images one player can have stored, across all of their characters together.
    /// Replacing an image doesn't count twice; it overwrites the old one.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMaxPerPlayer =
        CVarDef.Create("ic.reference_images_max_per_player", 4, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Most bytes of (already compressed) reference images one player can have stored, in kilobytes,
    /// across all of their characters together.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMaxStoredKbPerPlayer =
        CVarDef.Create("ic.reference_images_max_stored_kb", 6144, CVar.SERVER | CVar.REPLICATED);
}
