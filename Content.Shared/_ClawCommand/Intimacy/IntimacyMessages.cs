// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Text;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - everything one participant's intimacy panel shows. Sent by the server to each participant
///     separately (the two panels differ), whenever something in it changes.
/// </summary>
/// <remarks>
///     Texts are already localized by the server, so availability reasons can name clothing and characters.
/// </remarks>
[Serializable, NetSerializable]
public sealed class IntimacyUiState
{
    /// <summary>
    ///     Both partners have the panel open on each other.
    /// </summary>
    public bool Connected;

    /// <summary>
    ///     Why nothing can be done yet, while not connected.
    /// </summary>
    public string? Waiting;

    public string PartnerName = string.Empty;

    /// <summary>
    ///     The partner's height and weight and how they compare ("188 cm, 92 kg: taller and heavier than you").
    /// </summary>
    public string? PartnerSize;

    public IntimacyStance MyStance;
    public ProtoId<IntimacyMoodPrototype>? MyMood;
    public IntimacyStance PartnerStance;
    public ProtoId<IntimacyMoodPrototype>? PartnerMood;

    public ProtoId<IntimacyPositionPrototype>? Position;
    public IntimacyRoleSlot MyRole;

    /// <summary>
    ///     How the partner is shown.
    /// </summary>
    public IntimacyView View;

    public bool CanTurnPartner;

    public List<IntimacyZoneState> Zones = new();
    public List<IntimacyPositionOption> Positions = new();
    public List<IntimacyActivityOption> Activities = new();
    public List<IntimacyVoiceOption> Voices = new();

    public IntimacyRunningActivity? Running;
    public IntimacyProposalState? Proposal;

    public bool CanClimax;
    public string? ClimaxBlocked;

    /// <summary>
    ///     A string that changes whenever anything shown changes, so the server only sends real updates.
    /// </summary>
    public string Signature()
    {
        var sb = new StringBuilder(512);
        sb.Append(Connected).Append('|').Append(Waiting).Append('|').Append(PartnerName).Append('|').Append(PartnerSize).Append('|')
            .Append(MyStance).Append(MyMood?.Id).Append(PartnerStance).Append(PartnerMood?.Id).Append('|')
            .Append(Position?.Id).Append(MyRole).Append(View).Append(CanTurnPartner).Append('|')
            .Append(CanClimax).Append(ClimaxBlocked).Append('|');

        foreach (var zone in Zones)
        {
            sb.Append(zone.Zone.Id).Append(':').Append(zone.Name).Append(zone.Visible).Append(zone.Reachable)
                .Append(zone.Covered).Append('[');
            foreach (var action in zone.Actions)
                sb.Append(action.Action.Id).Append('=').Append(action.Blocked).Append(';');
            sb.Append(']');
        }

        sb.Append('|');
        foreach (var pos in Positions)
            sb.Append(pos.Position.Id).Append(pos.BlockedA).Append('/').Append(pos.BlockedB).Append(pos.SizePlay).Append(';');

        sb.Append('|');
        foreach (var act in Activities)
            sb.Append(act.Activity.Id).Append(act.Blocked).Append(';');

        sb.Append('|');
        foreach (var voice in Voices)
            sb.Append(voice.Voice.Id).Append(';');

        sb.Append('|');
        if (Running is { } run)
            sb.Append(run.Activity.Id).Append(run.Pace).Append(run.ILead).Append(run.Paces.Count);

        sb.Append('|');
        if (Proposal is { } prop)
            sb.Append(prop.Kind).Append(prop.Id).Append(prop.FromMe).Append(prop.MyRole).Append(prop.Text);

        return sb.ToString();
    }
}

[Serializable, NetSerializable]
public sealed class IntimacyZoneState
{
    public ProtoId<IntimacyZonePrototype> Zone;

    /// <summary>
    ///     Name on this partner ("muzzle", "breasts"...).
    /// </summary>
    public string Name = string.Empty;

    /// <summary>
    ///     Drawn on the partner in the current view.
    /// </summary>
    public bool Visible;

    /// <summary>
    ///     At least one action can be done to it right now.
    /// </summary>
    public bool Reachable;

    /// <summary>
    ///     The clothing covering it, if any.
    /// </summary>
    public string? Covered;

    public List<IntimacyActionOption> Actions = new();
}

[Serializable, NetSerializable]
public sealed class IntimacyActionOption
{
    public ProtoId<IntimacyActionPrototype> Action;

    /// <summary>
    ///     Why it can't be done right now. Null when it can.
    /// </summary>
    public string? Blocked;
}

[Serializable, NetSerializable]
public sealed class IntimacyPositionOption
{
    public ProtoId<IntimacyPositionPrototype> Position;

    /// <summary>
    ///     Why the viewer can't take side A (or, for symmetric positions, the position at all). Null: they can.
    /// </summary>
    public string? BlockedA;

    /// <summary>
    ///     Why the viewer can't take side B. Ignored for symmetric positions.
    /// </summary>
    public string? BlockedB;

    /// <summary>
    ///     It depends on how the two partners compare in size, so the panel marks it.
    /// </summary>
    public bool SizePlay;
}

[Serializable, NetSerializable]
public sealed class IntimacyActivityOption
{
    public ProtoId<IntimacyActivityPrototype> Activity;

    /// <summary>
    ///     Why the viewer can't start it. Null: they can.
    /// </summary>
    public string? Blocked;
}

[Serializable, NetSerializable]
public sealed class IntimacyVoiceOption
{
    public ProtoId<IntimacyVoicePrototype> Voice;
}

[Serializable, NetSerializable]
public sealed class IntimacyRunningActivity
{
    public ProtoId<IntimacyActivityPrototype> Activity;
    public IntimacyPace Pace;
    public List<IntimacyPace> Paces = new();

    /// <summary>
    ///     The viewer leads it.
    /// </summary>
    public bool ILead;
}

[Serializable, NetSerializable]
public sealed class IntimacyProposalState
{
    public IntimacyProposalKind Kind;
    public string Id = string.Empty;

    /// <summary>
    ///     The viewer made the proposal and is waiting for an answer.
    /// </summary>
    public bool FromMe;

    /// <summary>
    ///     The side the viewer would take (positions).
    /// </summary>
    public IntimacyRoleSlot MyRole;

    /// <summary>
    ///     Ready-made description, e.g. "Spooning - you would be the little spoon".
    /// </summary>
    public string Text = string.Empty;
}

// Server -> client

[Serializable, NetSerializable]
public sealed class IntimacyStateMessage(IntimacyUiState state) : BoundUserInterfaceMessage
{
    public readonly IntimacyUiState State = state;
}

/// <summary>
///     A narration line for the panel's own little log.
/// </summary>
[Serializable, NetSerializable]
public sealed class IntimacyLogMessage(string text) : BoundUserInterfaceMessage
{
    public readonly string Text = text;
}

// Client -> server

[Serializable, NetSerializable]
public sealed class IntimacyActMessage(
    ProtoId<IntimacyZonePrototype> zone,
    ProtoId<IntimacyActionPrototype> action,
    IntimacyFirmness firmness,
    IntimacyIntent intent) : BoundUserInterfaceMessage
{
    public readonly ProtoId<IntimacyZonePrototype> Zone = zone;
    public readonly ProtoId<IntimacyActionPrototype> Action = action;
    public readonly IntimacyFirmness Firmness = firmness;
    public readonly IntimacyIntent Intent = intent;
}

[Serializable, NetSerializable]
public sealed class IntimacyProposePositionMessage(ProtoId<IntimacyPositionPrototype> position, IntimacyRoleSlot role)
    : BoundUserInterfaceMessage
{
    public readonly ProtoId<IntimacyPositionPrototype> Position = position;
    public readonly IntimacyRoleSlot Role = role;
}

[Serializable, NetSerializable]
public sealed class IntimacyProposeActivityMessage(ProtoId<IntimacyActivityPrototype> activity) : BoundUserInterfaceMessage
{
    public readonly ProtoId<IntimacyActivityPrototype> Activity = activity;
}

/// <summary>
///     Accept or decline the partner's proposal, or withdraw one's own.
/// </summary>
[Serializable, NetSerializable]
public sealed class IntimacyRespondMessage(bool accept) : BoundUserInterfaceMessage
{
    public readonly bool Accept = accept;
}

[Serializable, NetSerializable]
public sealed class IntimacySetPaceMessage(IntimacyPace pace) : BoundUserInterfaceMessage
{
    public readonly IntimacyPace Pace = pace;
}

[Serializable, NetSerializable]
public sealed class IntimacyStopActivityMessage : BoundUserInterfaceMessage
{
}

/// <summary>
///     Go back to the default position.
/// </summary>
[Serializable, NetSerializable]
public sealed class IntimacyLeavePositionMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class IntimacySetStatusMessage(IntimacyStance stance, ProtoId<IntimacyMoodPrototype> mood) : BoundUserInterfaceMessage
{
    public readonly IntimacyStance Stance = stance;
    public readonly ProtoId<IntimacyMoodPrototype> Mood = mood;
}

[Serializable, NetSerializable]
public sealed class IntimacyVoiceMessage(ProtoId<IntimacyVoicePrototype> voice) : BoundUserInterfaceMessage
{
    public readonly ProtoId<IntimacyVoicePrototype> Voice = voice;
}

[Serializable, NetSerializable]
public sealed class IntimacyTurnPartnerMessage : BoundUserInterfaceMessage
{
}

[Serializable, NetSerializable]
public sealed class IntimacyClimaxMessage : BoundUserInterfaceMessage
{
}
