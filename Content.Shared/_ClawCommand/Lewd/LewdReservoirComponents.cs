// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._ClawCommand.Lewd;

/// <summary>
///     A character's store of intimate fluid: a solution on the mob (see <see cref="SolutionName"/>) that slowly
///     refills, and is partly released by the "Cum"/"Climax" self interactions.
///     Capacity and refill speed scale with the character's size, so a full refill always takes
///     <see cref="FullRegenTime"/> before trait and chemical multipliers.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class LewdReservoirComponent : Component
{
    public const string SolutionName = "lewd_reservoir";

    /// <summary>
    ///     What it fills with. Picked when the reservoir is created, from the character's genital markings.
    /// </summary>
    [DataField]
    public ProtoId<ReagentPrototype> Reagent = "Cum";

    /// <summary>
    ///     Capacity of an average-sized character, in units.
    /// </summary>
    [DataField]
    public FixedPoint2 BaseCapacity = FixedPoint2.New(15);

    /// <summary>
    ///     How long refilling from empty to full takes, before multipliers.
    /// </summary>
    [DataField]
    public TimeSpan FullRegenTime = TimeSpan.FromMinutes(10);

    /// <summary>
    ///     Fraction of the current contents released each time.
    /// </summary>
    [DataField]
    public float ReleaseFraction = 0.6f;

    /// <summary>
    ///     Releases smaller than this leave nothing visible on the floor.
    /// </summary>
    [DataField]
    public FixedPoint2 MinVisibleRelease = FixedPoint2.New(1);

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextUpdate;

    /// <summary>
    ///     Refill that hasn't added up to a whole hundredth of a unit yet (solutions store 0.01u steps).
    /// </summary>
    [DataField]
    public float PendingRegen;

    /// <summary>
    ///     Last fullness level the owner was told about, so refilling only reports changes.
    /// </summary>
    [DataField]
    public LewdFullness LastFullness = LewdFullness.PentUp;
}

/// <summary>
///     Trait: multiplies the refill speed of <see cref="LewdReservoirComponent"/>.
/// </summary>
[RegisterComponent]
public sealed partial class LewdFertilityComponent : Component
{
    [DataField]
    public float RegenMultiplier = 2f;
}

/// <summary>
///     Temporary refill speed boost from a chemical, kept alive while it is being metabolized.
///     Stacks multiplicatively with <see cref="LewdFertilityComponent"/>.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class LewdRegenBoostComponent : Component
{
    [DataField]
    public float Multiplier = 4f;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan ExpiresAt;
}

/// <summary>
///     How full a reservoir feels, from the owner's point of view.
/// </summary>
public enum LewdFullness : byte
{
    Drained,
    AlmostDrained,
    HalfEmpty,
    MostlyFull,
    PentUp,
}
