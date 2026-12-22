using Robust.Shared.GameStates;

namespace Content.Shared.DetailExaminable;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class DetailExaminableComponent : Component
{
    /// <summary>
    /// Claw Command - for characters this is their physical appearance description.
    /// </summary>
    [DataField(required: true), AutoNetworkedField]
    public string Content = string.Empty;

    /// <summary>
    /// Claw Command - a character's lore and personality background. Player-written, shown as plain text.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string Background = string.Empty;

    /// <summary>
    /// Claw Command - a character's sexual interests. Player-written, shown as plain text.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string SexualInterests = string.Empty;

    /// <summary>
    /// Claw Command - content hashes of the character's "Detail" reference images (at most two).
    /// Set by the server after spawning; clients fetch the images by hash when someone looks.
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<string> DetailImages = new();

    /// <summary>
    /// Claw Command - content hashes of the character's "NSFW Detail" reference images (at most two).
    /// </summary>
    [DataField, AutoNetworkedField]
    public List<string> NsfwImages = new();
}

/// <summary>
/// Claw Command - raised on the client, on the examined entity, when a player opens its "Detail" or
/// "NSFW Detail". The client opens the character details window in response.
/// </summary>
public sealed class OpenCharacterDetailsEvent(EntityUid user, bool nsfw) : EntityEventArgs
{
    public readonly EntityUid User = user;
    public readonly bool Nsfw = nsfw;
}
