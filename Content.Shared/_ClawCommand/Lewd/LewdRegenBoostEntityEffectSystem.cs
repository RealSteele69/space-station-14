// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Shared._ClawCommand.Lewd;

/// <summary>
///     Keeps a <see cref="LewdRegenBoostComponent"/> on the metabolizer while the chemical is in their system,
///     plus a short linger after the last dose is processed.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class LewdRegenBoostEntityEffectSystem : EntityEffectSystem<MobStateComponent, BoostLewdRegen>
{
    [Dependency] private IGameTiming _timing = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<BoostLewdRegen> args)
    {
        var boost = EnsureComp<LewdRegenBoostComponent>(entity);
        boost.Multiplier = args.Effect.Multiplier;

        var until = _timing.CurTime + args.Effect.Duration;
        if (until > boost.ExpiresAt)
            boost.ExpiresAt = until;
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class BoostLewdRegen : EntityEffectBase<BoostLewdRegen>
{
    /// <summary>
    ///     Refill speed multiplier while active.
    /// </summary>
    [DataField]
    public float Multiplier = 4f;

    /// <summary>
    ///     How long each application keeps the boost going.
    /// </summary>
    [DataField]
    public TimeSpan Duration = TimeSpan.FromSeconds(30);

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("entity-effect-guidebook-boost-lewd-regen",
            ("chance", Probability),
            ("multiplier", Multiplier));
}
