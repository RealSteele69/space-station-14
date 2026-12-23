using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.Stunnable;

/// <summary>
/// Put on an implant: shortens every stun, paralysis and knockdown the implanted entity suffers, the time it stays in
/// stamina crit, and how long it takes to stand back up. Security starts with one.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class GetUpComponent : Component
{
    /// <summary>
    /// Multiplier applied to stun/knockdown/stand-up durations. Several implants don't stack; the strongest wins.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Modifier = 0.6f;
}

/// <summary>
/// Raised on an entity (and relayed to its implants) before a stun, paralysis or knockdown duration is applied.
/// <see cref="ForceAutoStand"/>: when an involuntary knockdown (slip, hit, stamina crit) lands on someone already
/// lying down by choice, still stand them back up automatically once they can.
/// </summary>
/// <remarks>
/// Always construct it with explicit values (<c>new GetStunDurationModifierEvent(1f, false)</c>): a parameterless
/// <c>new</c> on a record struct ignores the defaults below and gives Modifier = 0, which zeroes every stun.
/// </remarks>
[ByRefEvent]
public record struct GetStunDurationModifierEvent(float Modifier = 1f, bool ForceAutoStand = false);
