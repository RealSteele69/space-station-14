using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.InteractionVerbs.Events;

/// <summary>
///     Claw Command - server to client: a <see cref="InteractionVerbPrototype.CooldownOnSuccess"/> verb just went on
///     cooldown for this user, so the client can show it as unavailable with the time left.
/// </summary>
[Serializable, NetSerializable]
public sealed class InteractionVerbCooldownEvent : EntityEventArgs
{
    public NetEntity User;

    /// <summary>
    ///     The cooldown's target key (invalid for global cooldowns).
    /// </summary>
    public NetEntity Target;

    public ProtoId<InteractionVerbPrototype> Verb;

    public TimeSpan ExpiresAt;
}
