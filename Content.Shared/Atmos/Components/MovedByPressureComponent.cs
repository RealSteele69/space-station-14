namespace Content.Shared.Atmos.Components;

// Unfortunately can't be friends yet due to magboots.
[RegisterComponent]
public sealed partial class MovedByPressureComponent : Component
{
    public const float MoveForcePushRatio = 1f;
    public const float MoveForceForcePushRatio = 1f;
    public const float ProbabilityOffset = 25f;
    public const float ProbabilityBasePercent = 10f;
    public const float ThrowForce = 100f;

    /// <summary>
    /// Accumulates time when yeeted by high pressure deltas.
    /// </summary>
    [DataField]
    public float Accumulator;

    [DataField]
    public bool Enabled { get; set; } = true;

    [DataField]
    public float PressureResistance { get; set; } = 1f;

    [DataField]
    public float MoveResist { get; set; } = 100f;

    [ViewVariables(VVAccess.ReadWrite)]
    public int LastHighPressureMovementAirCycle { get; set; } = 0;

    /// <summary>
    /// Claw Command - the grid whose air cycle <see cref="LastHighPressureMovementAirCycle"/> counts. Cycle counters
    /// are per grid, so a count from another grid says nothing about this one.
    /// </summary>
    [ViewVariables]
    public EntityUid? LastHighPressureMovementGrid;

    /// <summary>
    /// Used to remember which fixtures we have to remove the table mask from and give it back accordingly
    /// </summary>
    [DataField]
    public HashSet<string> TableLayerRemoved = new();

    /// <summary>
    /// Whether this entity is currently being actively moved around by pressure deltas.
    /// While true, the entity is held in the active-pressure tracking set so its throw
    /// can be ended once it stops being hit by wind.
    /// </summary>
    [ViewVariables]
    public bool Throwing;

    /// <summary>
    /// Time at which the entity should "fall to the ground" again if not hit by another
    /// pressure delta in the meantime.
    /// </summary>
    [ViewVariables]
    public TimeSpan ThrowingCutoffTarget;

    /// <summary>
    /// Claw Command - when space wind last threw this entity (the throw's start time). The cutoff only ends a throw
    /// that started then, never one that replaced it (someone throwing the item, a pounce).
    /// </summary>
    [ViewVariables]
    public TimeSpan? WindThrownTime;

    /// <summary>
    /// How long (in seconds) this object can go between being hit by space wind before
    /// it stops being treated as "in-air" by the pressure system.
    /// </summary>
    [DataField]
    public TimeSpan CutoffTime = TimeSpan.FromSeconds(2.0);
}
