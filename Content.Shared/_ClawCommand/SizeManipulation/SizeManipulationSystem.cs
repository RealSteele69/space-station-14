// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.IdentityManagement;
using Content.Shared.Sprite;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     Grows and shrinks entities cosmetically, by scaling their sprite (like <c>setscale</c>) without
///     touching collision. Used by growth/shrinking serum and the size ray.
/// </summary>
public sealed partial class SizeManipulationSystem : EntitySystem
{
    [Dependency] private SharedScaleVisualsSystem _scaleVisuals = default!;

    public const float DefaultMinMultiplier = 0.5f;
    public const float DefaultMaxMultiplier = 1.5f;

    /// <summary>
    ///     Anything closer to normal size than this snaps back to exactly normal.
    /// </summary>
    private const float Epsilon = 0.005f;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SizeManipulatedComponent, ExaminedEvent>(OnExamined);
    }

    /// <summary>
    ///     Current size relative to normal; 1 when the entity has not been resized.
    /// </summary>
    public float GetMultiplier(EntityUid uid)
    {
        return TryComp<SizeManipulatedComponent>(uid, out var comp) ? comp.Multiplier : 1f;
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

        if (MathF.Abs(multiplier - 1f) < Epsilon)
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
        RemComp(uid, comp);

        if (!TerminatingOrDeleted(uid))
            _scaleVisuals.SetSpriteScale(uid, baseScale, pinBottom: true);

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

    private void GetLimits(EntityUid uid, out float min, out float max)
    {
        if (TryComp<SizeManipulatedComponent>(uid, out var comp))
        {
            min = comp.MinMultiplier;
            max = comp.MaxMultiplier;
            return;
        }

        min = DefaultMinMultiplier;
        max = DefaultMaxMultiplier;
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
