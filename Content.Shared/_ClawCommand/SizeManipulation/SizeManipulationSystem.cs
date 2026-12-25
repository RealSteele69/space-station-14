// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Movement.Systems;
using Content.Shared.Sprite;
using Content.Shared._ClawCommand.Body;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Collision.Shapes;
using Robust.Shared.Physics.Systems;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     Grows and shrinks entities: growth/shrinking serum and the size ray.
/// </summary>
/// <remarks>
///     For characters this works like moving the height and width sliders: the sprite scales from the feet up and
///     <see cref="BodyWeightSystem"/> recomputes their weight, mass and hitbox from the resized build (so carrying,
///     grabs, shoving and pressure throws all feel it). Other mobs get their main collision circle and mass scaled
///     the same way. Health and metabolism stay on the character's own build. Growing slows movement (speed falls
///     as 1 / size, two thirds at the largest size); shrinking doesn't speed anyone up.
/// </remarks>
public sealed partial class SizeManipulationSystem : EntitySystem
{
    [Dependency] private SharedScaleVisualsSystem _scaleVisuals = default!;
    [Dependency] private BodyWeightSystem _bodyWeight = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private MovementSpeedModifierSystem _movementSpeed = default!;

    /// <summary>
    ///     How much of a size change goes into the collision radius (the rest would snag big mobs on doorframes).
    /// </summary>
    private const float CollisionInfluence = 0.5f;

    private const float MinCollisionRadius = 0.1f;
    private const float MaxCollisionRadius = 0.45f;

    public const float DefaultMinMultiplier = 0.5f;
    public const float DefaultMaxMultiplier = 1.5f;

    /// <summary>
    ///     Hard limits on the size an entity can be resized to, as a scale of normal size (1): never smaller than
    ///     0.5 or bigger than 1.5, whatever its own build. A character with a tall profile therefore has less room to
    ///     grow and more to shrink. Nothing can widen these; a component's own limits can only narrow them.
    /// </summary>
    public const float AbsoluteMinMultiplier = 0.5f;
    public const float AbsoluteMaxMultiplier = 1.5f;

    /// <summary>
    ///     How close to a limit counts as "at the limit" (nothing more to grow / shrink).
    /// </summary>
    private const float Epsilon = 0.005f;

    /// <summary>
    ///     Only rounding noise this close to normal size snaps back to exactly normal (and removes the component).
    ///     Must stay far below one metabolism tick's change: an eaten pill changes size in small steps, and a larger
    ///     snap used to swallow every one of them.
    /// </summary>
    private const float SnapToNormalEpsilon = 0.0005f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SizeManipulatedComponent, ExaminedEvent>(OnExamined);
        SubscribeLocalEvent<SizeManipulatedComponent, RefreshMovementSpeedModifiersEvent>(OnRefreshMovementSpeed);
    }

    /// <summary>
    ///     Growing makes a body heavier to haul around: speed falls as 1 / size, so the largest size (1.5) moves at two
    ///     thirds of normal speed. Shrinking never makes anyone faster.
    /// </summary>
    private void OnRefreshMovementSpeed(Entity<SizeManipulatedComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        var size = GetMultiplier(ent.Owner);
        if (size > 1f)
            args.ModifySpeed(1f / size);
    }

    /// <summary>
    ///     Current size relative to normal; 1 when the entity has not been resized.
    /// </summary>
    public float GetMultiplier(EntityUid uid)
    {
        if (!TryComp<SizeManipulatedComponent>(uid, out var comp) || !float.IsFinite(comp.Multiplier))
            return 1f;

        // Clamped on read as well, so a value edited in by hand can't escape the limits either.
        GetLimits(uid, out var min, out var max);
        return Math.Clamp(comp.Multiplier, min, max);
    }

    /// <summary>
    ///     Whether changing size by <paramref name="delta"/> would have any effect, i.e. the entity
    ///     isn't already at the limit in that direction.
    /// </summary>
    public bool CanAdjust(EntityUid uid, float delta)
    {
        GetLimits(uid, out var min, out var max);
        var current = GetMultiplier(uid);

        return delta switch
        {
            > 0f => current < max - Epsilon,
            < 0f => current > min + Epsilon,
            _ => false,
        };
    }

    /// <summary>
    ///     Grows (positive) or shrinks (negative) an entity, clamped to its limits.
    /// </summary>
    /// <returns>False if nothing changed because the entity was already at the limit.</returns>
    public bool TryAdjustSize(EntityUid uid, float delta)
    {
        if (!CanAdjust(uid, delta))
            return false;

        return SetMultiplier(uid, GetMultiplier(uid) + delta);
    }

    /// <summary>
    ///     Sets an entity's size relative to normal, clamped to its limits.
    /// </summary>
    public bool SetMultiplier(EntityUid uid, float multiplier)
    {
        if (TerminatingOrDeleted(uid) || !float.IsFinite(multiplier))
            return false;

        GetLimits(uid, out var min, out var max);
        multiplier = Math.Clamp(multiplier, min, max);

        if (MathF.Abs(multiplier - 1f) < SnapToNormalEpsilon)
        {
            ResetSize(uid);
            return true;
        }

        if (!TryComp<SizeManipulatedComponent>(uid, out var comp))
        {
            comp = AddComp<SizeManipulatedComponent>(uid);
            comp.BaseScale = _scaleVisuals.GetSpriteScale(uid);
        }

        comp.Multiplier = multiplier;
        Dirty(uid, comp);

        _scaleVisuals.SetSpriteScale(uid, GetBaseScale(uid, comp) * multiplier, pinBottom: true);
        ApplyPhysicalSize(uid, comp, multiplier);
        _movementSpeed.RefreshMovementSpeedModifiers(uid);
        return true;
    }

    /// <summary>
    ///     Returns an entity to its normal size.
    /// </summary>
    /// <returns>False if it wasn't resized.</returns>
    public bool ResetSize(EntityUid uid)
    {
        if (!TryComp<SizeManipulatedComponent>(uid, out var comp))
            return false;

        var baseScale = GetBaseScale(uid, comp);
        var terminating = TerminatingOrDeleted(uid);
        if (!terminating)
            ApplyPhysicalSize(uid, comp, 1f);

        RemComp(uid, comp);

        if (!terminating)
        {
            _scaleVisuals.SetSpriteScale(uid, baseScale, pinBottom: true);
            _movementSpeed.RefreshMovementSpeedModifiers(uid);

            // Characters recompute from their (now normal) build once the component is gone.
            if (TryComp<HumanoidProfileComponent>(uid, out var profile))
                _bodyWeight.RefreshWeight((uid, profile));
        }

        return true;
    }

    /// <summary>
    ///     Makes the size change physical. Characters go through their body weight (mass, hitbox); other mobs get
    ///     their main collision circle and mass scaled here, from the values they had before being resized.
    /// </summary>
    private void ApplyPhysicalSize(EntityUid uid, SizeManipulatedComponent comp, float multiplier)
    {
        if (TryComp<HumanoidProfileComponent>(uid, out var profile))
        {
            _bodyWeight.RefreshWeight((uid, profile));
            return;
        }

        if (!TryComp<FixturesComponent>(uid, out var fixtures)
            || !fixtures.Fixtures.TryGetValue("fix1", out var fixture)
            || fixture.Shape is not PhysShapeCircle)
        {
            return;
        }

        if (!comp.PhysicsCaptured)
        {
            comp.BaseRadius = fixture.Shape.Radius;
            comp.BaseDensity = fixture.Density;
            comp.PhysicsCaptured = true;
            Dirty(uid, comp);
        }

        if (comp.BaseRadius <= 0f)
            return;

        // Never shrink an already-big mob below its own size or grow anything past what fits through a door.
        var minRadius = MathF.Min(MinCollisionRadius, comp.BaseRadius);
        var maxRadius = MathF.Max(MaxCollisionRadius, comp.BaseRadius);
        var radius = Math.Clamp(comp.BaseRadius * (1f + (multiplier - 1f) * CollisionInfluence), minRadius, maxRadius);

        // Mass goes with volume (size cubed); divide out the area change of the circle so that holds exactly.
        var areaRatio = comp.BaseRadius / radius;
        var density = comp.BaseDensity * multiplier * multiplier * multiplier * areaRatio * areaRatio;

        _physics.SetRadius(uid, "fix1", fixture, fixture.Shape, radius, fixtures);
        _physics.SetDensity(uid, "fix1", fixture, density, manager: fixtures);
    }

    /// <summary>
    ///     Whether <see cref="RestoreSize"/> would change anything: resized by serum or ray, or a character whose
    ///     sprite doesn't match their own height and width for any other reason.
    /// </summary>
    public bool NeedsRestore(EntityUid uid)
    {
        if (HasComp<SizeManipulatedComponent>(uid))
            return true;

        if (!TryComp<HumanoidProfileComponent>(uid, out var profile))
            return false;

        var wanted = new Vector2(profile.Width, profile.Height);
        return Vector2.Distance(_scaleVisuals.GetSpriteScale(uid), wanted) > Epsilon;
    }

    /// <summary>
    ///     Puts an entity back to its own size. Characters always end up exactly at the height and width of their
    ///     profile (and the weight that goes with it), whatever changed their size, not only serums and the size ray.
    /// </summary>
    /// <returns>False if there was nothing to restore.</returns>
    public bool RestoreSize(EntityUid uid)
    {
        if (!NeedsRestore(uid))
            return false;

        ResetSize(uid);

        if (!TerminatingOrDeleted(uid) && TryComp<HumanoidProfileComponent>(uid, out var profile))
        {
            _scaleVisuals.SetSpriteScale(uid, new Vector2(profile.Width, profile.Height), pinBottom: true);
            _bodyWeight.RefreshWeight((uid, profile));
        }

        return true;
    }

    /// <summary>
    ///     Scale a humanoid profile should apply, with any size change folded in.
    ///     Called by <see cref="HumanoidProfileSystem.ApplyScale"/> so that re-applying a
    ///     profile keeps the entity at its current size.
    /// </summary>
    public Vector2 ModifyProfileScale(EntityUid uid, Vector2 profileScale)
    {
        return profileScale * GetMultiplier(uid);
    }

    /// <summary>
    ///     The multiplier range that keeps the entity between the absolute sizes (0.5 to 1.5 of normal), given its
    ///     own build: a character 1.2 tall may only grow by x1.25 (to 1.5) but shrink by x0.42 (to 0.5).
    /// </summary>
    private void GetLimits(EntityUid uid, out float min, out float max)
    {
        var lowest = DefaultMinMultiplier;
        var highest = DefaultMaxMultiplier;

        TryComp<SizeManipulatedComponent>(uid, out var comp);
        if (comp != null)
        {
            lowest = comp.MinMultiplier;
            highest = comp.MaxMultiplier;
        }

        // Component limits can narrow the range but never widen it past the absolute sizes.
        lowest = float.IsFinite(lowest) ? Math.Clamp(lowest, AbsoluteMinMultiplier, 1f) : AbsoluteMinMultiplier;
        highest = float.IsFinite(highest) ? Math.Clamp(highest, 1f, AbsoluteMaxMultiplier) : AbsoluteMaxMultiplier;

        // Turn those absolute sizes into multipliers on this entity's own scale, so no dimension leaves the range.
        var own = OwnScale(uid, comp);
        var small = MathF.Min(MathF.Abs(own.X), MathF.Abs(own.Y));
        var big = MathF.Max(MathF.Abs(own.X), MathF.Abs(own.Y));
        min = small > 0.001f ? lowest / small : lowest;
        max = big > 0.001f ? highest / big : highest;

        // Something already beyond a limit can still be brought back towards normal, never pushed further.
        min = MathF.Min(min, 1f);
        max = MathF.Max(max, 1f);
    }

    /// <summary>
    ///     The entity's own scale before any resizing: a character's profile build, else what it was before the
    ///     first resize, else its current sprite scale.
    /// </summary>
    private Vector2 OwnScale(EntityUid uid, SizeManipulatedComponent? comp)
    {
        if (TryComp<HumanoidProfileComponent>(uid, out var profile))
            return new Vector2(profile.Width, profile.Height);

        return comp?.BaseScale ?? _scaleVisuals.GetSpriteScale(uid);
    }

    private Vector2 GetBaseScale(EntityUid uid, SizeManipulatedComponent comp)
    {
        if (TryComp<HumanoidProfileComponent>(uid, out var profile))
            return new Vector2(profile.Width, profile.Height);

        return comp.BaseScale;
    }

    private void OnExamined(Entity<SizeManipulatedComponent> ent, ref ExaminedEvent args)
    {
        var multiplier = ent.Comp.Multiplier;
        var loc = multiplier switch
        {
            >= 1.3f => "size-manipulated-examine-huge",
            > 1f => "size-manipulated-examine-large",
            <= 0.7f => "size-manipulated-examine-tiny",
            _ => "size-manipulated-examine-small",
        };

        args.PushMarkup(Loc.GetString(loc, ("target", Identity.Entity(ent, EntityManager))), -1);
    }
}
