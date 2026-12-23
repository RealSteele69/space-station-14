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
    /// A server ban at least this many days long (or permanent) deletes all of the banned player's character
    /// reference images. 0 or less: only permanent bans do.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesPurgeBanDays =
        CVarDef.Create("ic.reference_images_purge_ban_days", 60, CVar.SERVERONLY); // 2 months

    /// <summary>
    /// Once at server start, accounts that haven't connected for at least this many days lose their character
    /// reference images (only the images; characters and descriptions stay). 0 or less disables it.
    /// </summary>
    /// <summary>
    /// Seconds one player has to wait between two reference image uploads (failed ones count too).
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesUploadCooldownSeconds =
        CVarDef.Create("ic.reference_images_upload_cooldown_seconds", 10, CVar.SERVERONLY);

    /// <summary>
    /// Most reference image uploads one player may make in any 10 minutes. Filling a character's four slots,
    /// with a couple of retries, fits.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesUploadsPer10Minutes =
        CVarDef.Create("ic.reference_images_uploads_per_10_minutes", 8, CVar.SERVERONLY);

    /// <summary>
    /// Most reference image uploads one player may make in any hour. Survives reconnecting.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesUploadsPerHour =
        CVarDef.Create("ic.reference_images_uploads_per_hour", 20, CVar.SERVERONLY);

    /// <summary>
    /// Server-wide: how many uploaded images may be decoded and re-encoded at the same time. More waiting uploads
    /// are refused with "server busy" instead of piling up.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMaxConcurrentProcessing =
        CVarDef.Create("ic.reference_images_max_concurrent_processing", 2, CVar.SERVERONLY);

    /// <summary>
    /// Server-wide: most reference image uploads accepted per minute from all players together.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesServerUploadsPerMinute =
        CVarDef.Create("ic.reference_images_server_uploads_per_minute", 30, CVar.SERVERONLY);

    public static readonly CVarDef<int> ReferenceImagesPurgeInactiveDays =
        CVarDef.Create("ic.reference_images_purge_inactive_days", 365, CVar.SERVERONLY);

    /// <summary>
    /// Backstop on how many reference images one player can have stored across all of their characters.
    /// Every character has exactly 4 image slots, so by default this is 4 x 30 character slots and never
    /// limits anyone on its own; the storage cap below is the real per-account limit.
    /// Replacing an image doesn't count twice; it overwrites the old one.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMaxPerPlayer =
        CVarDef.Create("ic.reference_images_max_per_player", 120, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Most bytes of (already compressed) reference images one player can have stored, in kilobytes,
    /// across all of their characters together. Images are stored as WebP and usually come out around 50-200 KB, so
    /// 64 MB is far more than every character slot filled; it stops anyone parking hundreds of MB.
    /// </summary>
    public static readonly CVarDef<int> ReferenceImagesMaxStoredKbPerPlayer =
        CVarDef.Create("ic.reference_images_max_stored_kb", 65536, CVar.SERVER | CVar.REPLICATED);
}
