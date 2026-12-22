// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     Grows or shrinks the metabolizer a little each time it is applied, within the
///     size limits of <see cref="SizeManipulationSystem"/>.
/// </summary>
/// <inheritdoc cref="EntityEffectSystem{T, TEffect}"/>
public sealed partial class AdjustSizeEntityEffectSystem : EntityEffectSystem<MobStateComponent, AdjustSize>
{
    [Dependency] private SizeManipulationSystem _size = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<AdjustSize> args)
    {
        _size.TryAdjustSize(entity, args.Effect.Amount * args.Scale);
    }
}

/// <inheritdoc cref="EntityEffect"/>
public sealed partial class AdjustSize : EntityEffectBase<AdjustSize>
{
    /// <summary>
    ///     Change in size relative to normal per application. Positive grows, negative shrinks.
    /// </summary>
    [DataField(required: true)]
    public float Amount;

    public override string EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
        => Loc.GetString("entity-effect-guidebook-adjust-size",
            ("chance", Probability),
            ("deltasign", MathF.Sign(Amount)),
            ("amount", MathF.Round(MathF.Abs(Amount) * 100f, 1)),
            ("limit", MathF.Round((Amount > 0 ? SizeManipulationSystem.DefaultMaxMultiplier : SizeManipulationSystem.DefaultMinMultiplier) * 100f)));
}
