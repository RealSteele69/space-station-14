// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions;
using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._ClawCommand.MartialArts;

/// <summary>
///     Lets an entity fight with Krav Maga. Normally granted by wearing Krav Maga gloves
///     (via ClothingGrantComponent) and removed again when they come off.
///     Unarmed hits on mobs deal bonus blunt damage (more against downed targets), and three
///     actions ready a special move that is spent on the next unarmed hit.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(KravMagaSystem))]
public sealed partial class KravMagaComponent : Component
{
    /// <summary>
    ///     The move that will be performed on the next unarmed hit, if any.
    /// </summary>
    [DataField, AutoNetworkedField]
    public KravMagaMove? SelectedMove;

    /// <summary>
    ///     The action entity the selected move came from; its <see cref="KravMagaActionComponent"/> holds the move's numbers.
    /// </summary>
    [DataField, AutoNetworkedField]
    public EntityUid? SelectedAction;

    [DataField]
    public List<EntProtoId> Moves = new()
    {
        "ActionKravMagaLegSweep",
        "ActionKravMagaNeckChop",
        "ActionKravMagaLungPunch",
    };

    [DataField]
    public List<EntityUid> MoveActions = new();

    /// <summary>
    ///     Extra damage added to every plain unarmed hit on a mob.
    /// </summary>
    [DataField]
    public DamageSpecifier BaseDamage = new() { DamageDict = { ["Blunt"] = 10 } };

    /// <summary>
    ///     Multiplier on <see cref="BaseDamage"/> when the target is lying down.
    /// </summary>
    [DataField]
    public float DownedDamageModifier = 5f;
}

/// <summary>
///     Configures a Krav Maga move action.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class KravMagaActionComponent : Component
{
    [DataField(required: true)]
    public KravMagaMove Move;

    /// <summary>
    ///     Locale id of the move's name, shown in the "you ready a ..." popup.
    /// </summary>
    [DataField(required: true)]
    public LocId MoveName;

    [DataField]
    public float StaminaDamage;

    /// <summary>
    ///     Duration of the move's effect (knockdown, silence, blocked breathing).
    /// </summary>
    [DataField]
    public TimeSpan EffectTime = TimeSpan.Zero;
}

/// <summary>
///     The target cannot speak until <see cref="SilencedUntil"/>.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(KravMagaSystem))]
public sealed partial class KravMagaSilencedComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan SilencedUntil = TimeSpan.Zero;
}

/// <summary>
///     The target cannot draw breath until <see cref="BlockedUntil"/>. Checked by the respirator system.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
[Access(typeof(KravMagaSystem))]
public sealed partial class KravMagaBlockedBreathingComponent : Component
{
    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField, AutoPausedField]
    public TimeSpan BlockedUntil = TimeSpan.Zero;
}

[Serializable, NetSerializable]
public enum KravMagaMove : byte
{
    LegSweep,
    NeckChop,
    LungPunch,
}

/// <summary>
///     Raised by a Krav Maga move action to ready that move.
/// </summary>
public sealed partial class KravMagaActionEvent : InstantActionEvent;
