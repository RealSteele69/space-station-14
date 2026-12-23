// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.ReferenceImages;

/// <summary>
///     Character reference images: every character can have two images for its "Detail" description
///     (physical appearance / lore and personality) and two for its "NSFW Detail" (sexual interests).
/// </summary>
/// <remarks>
///     Images are uploaded from the character editor, sanitized and re-encoded by the server (the
///     player's original file is never stored or sent to anyone), stored per character slot in the
///     database, and fetched by other players by content hash when they examine the character.
/// </remarks>
public static class CharacterReferenceImages
{
    /// <summary>
    ///     Total image slots per character.
    /// </summary>
    public const int SlotCount = 4;

    /// <summary>
    ///     Slots 0 and 1 belong to "Detail".
    /// </summary>
    public const int DetailSlotCount = 2;

    /// <summary>
    ///     Hard ceiling on any single image payload on the wire, regardless of CVars. Messages claiming
    ///     more than this are rejected before anything is allocated.
    /// </summary>
    public const int MaxWireBytes = 8 * 1024 * 1024;

    /// <summary>
    ///     Hashes are lowercase hex SHA-256 of the sanitized image.
    /// </summary>
    public const int HashLength = 64;

    public static bool IsValidSlot(int index) => index is >= 0 and < SlotCount;

    public static bool IsNsfwSlot(int index) => index >= DetailSlotCount;

    /// <summary>
    ///     Cheap structural check for a hash coming from the network.
    /// </summary>
    public static bool IsValidHash(string? hash)
    {
        if (hash == null || hash.Length != HashLength)
            return false;

        foreach (var c in hash)
        {
            if (c is not (>= '0' and <= '9' or >= 'a' and <= 'f'))
                return false;
        }

        return true;
    }
}

/// <summary>
///     Why an upload or delete was refused. Sent to the client so it can explain it in its own language.
/// </summary>
public enum ReferenceImageError : byte
{
    None,
    Disabled,
    NotEnoughPlaytime,
    CharacterNotSaved,
    InvalidSlot,
    TooLarge,
    UnsupportedFormat,
    BadDimensions,
    RateLimited,
    Busy,
    QuotaExceeded,
    ServerError,
    /// <summary>The server is already processing as many images as it allows (from everyone together).</summary>
    ServerBusy,
}
