using Content.Shared._ClawCommand.Lewd;
using Content.Shared.Humanoid;
using Content.Shared.Inventory;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.InteractionVerbs.Requirements;

/// <summary>
///     Claw Command - requires the target's body to have (or, inverted, not have) any marking on a visual layer,
///     e.g. a penis marking on <see cref="HumanoidVisualLayers.Penis"/>.
/// </summary>
/// <remarks>
///     Always false for anything without a visual body, inverted or not, so an inverted check never matches
///     non-humanoids.
/// </remarks>
[Serializable, NetSerializable]
public sealed partial class HasBodyMarkingRequirement : InvertableInteractionRequirement
{
    [DataField(required: true)]
    public HumanoidVisualLayers Layer;

    public override bool IsMet(InteractionArgs ctx, InteractionVerbPrototype proto, InteractionAction.VerbDependencies deps)
    {
        // Not a humanoid body: never matches, inverted or not.
        if (LewdAnatomy.HasMarkingOnLayer(deps.EntMan, ctx.Target, Layer) is not { } has)
            return false;

        return has ^ Inverted;
    }
}

/// <summary>
///     Claw Command - requires the target's lower body to be uncovered: no jumpsuit, and nothing (clothing or
///     underwear bottoms) occluding the genital layers.
/// </summary>
/// <remarks>
///     Uniforms, some outerwear and underwear bottoms all hide the genital and penis layers through
///     <see cref="HideableHumanoidLayersComponent"/>, so "no source hides them" is the single check that covers
///     all of them. The jumpsuit slot is checked as well in case a uniform doesn't declare those layers.
/// </remarks>
[Serializable, NetSerializable]
public sealed partial class LowerBodyExposedRequirement : InvertableInteractionRequirement
{
    private static readonly HumanoidVisualLayers[] CoveredLayers =
    {
        HumanoidVisualLayers.Genital,
        HumanoidVisualLayers.Penis,
    };

    public override bool IsMet(InteractionArgs ctx, InteractionVerbPrototype proto, InteractionAction.VerbDependencies deps)
    {
        return IsExposed(ctx.Target, deps) ^ Inverted;
    }

    private static bool IsExposed(EntityUid target, InteractionAction.VerbDependencies deps)
    {
        if (deps.EntMan.System<InventorySystem>().TryGetSlotEntity(target, "jumpsuit", out _))
            return false;

        var layers = deps.EntMan.System<SharedHideableHumanoidLayersSystem>();
        foreach (var layer in CoveredLayers)
        {
            if (layers.IsLayerHidden(target, layer))
                return false;
        }

        return true;
    }
}
