// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Intimacy;

// Claw Command - hooks for other systems. All of them are raised on the server only, by IntimacySystem.
// Subscribe with SubscribeLocalEvent<SomeComponent, IntimacyXEvent>(...) to react for entities with that component.

/// <summary>
///     Raised on a character whenever it's checked whether they can take part (opening the panel, and every few
///     ticks during a session). Set <see cref="DenyReason"/> to keep them out; a running session then ends.
/// </summary>
[ByRefEvent]
public record struct IntimacyEligibilityEvent
{
    public string? DenyReason;
}

/// <summary>
///     Raised on the actor and then on the target before an action is offered or done. Set
///     <see cref="DenyReason"/> to block it; the reason is shown on the greyed-out button.
/// </summary>
/// <remarks>
///     Also raised while building the panel, several times a second: keep handlers cheap and side-effect free.
/// </remarks>
[ByRefEvent]
public record struct IntimacyActionAttemptEvent(
    EntityUid Actor,
    EntityUid Target,
    ProtoId<IntimacyActionPrototype> Action,
    ProtoId<IntimacyZonePrototype> Zone)
{
    public string? DenyReason;
}

/// <summary>
///     Raised on the actor and on the target after an action was done and narrated.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyActionPerformedEvent(
    EntityUid Actor,
    EntityUid Target,
    ProtoId<IntimacyActionPrototype> Action,
    ProtoId<IntimacyZonePrototype> Zone,
    IntimacyFirmness Firmness,
    IntimacyIntent Intent);

/// <summary>
///     Raised on both partners when they have the panel open on each other.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacySessionStartedEvent(EntityUid Partner);

/// <summary>
///     Raised on both partners (that still exist) when their session ends for any reason.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacySessionEndedEvent(EntityUid Partner);

/// <summary>
///     Raised on both partners after they moved into a position.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyPositionChangedEvent(
    EntityUid Partner,
    ProtoId<IntimacyPositionPrototype> Position,
    IntimacyRoleSlot Role);

/// <summary>
///     Raised on both partners when an activity starts.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyActivityStartedEvent(
    EntityUid Partner,
    ProtoId<IntimacyActivityPrototype> Activity,
    bool Leading);

/// <summary>
///     Raised on both partners on every narrated beat of a running activity.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyActivityTickEvent(
    EntityUid Partner,
    ProtoId<IntimacyActivityPrototype> Activity,
    IntimacyPace Pace,
    bool Leading);

/// <summary>
///     Raised on both partners when an activity stops (stopped, replaced by a position change, or the session
///     ended).
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyActivityStoppedEvent(
    EntityUid Partner,
    ProtoId<IntimacyActivityPrototype> Activity);

/// <summary>
///     Raised on a participant who climaxes.
/// </summary>
[ByRefEvent]
public readonly record struct IntimacyClimaxEvent(
    EntityUid Partner,
    ProtoId<IntimacyActivityPrototype>? Activity);
