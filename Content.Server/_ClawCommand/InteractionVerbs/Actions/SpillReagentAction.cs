using Content.Server.Fluids.EntitySystems;
using Content.Shared._ClawCommand.InteractionVerbs;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Content.Shared.Forensics.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.InteractionVerbs.Actions;

/// <summary>
///     Claw Command - spills a fixed amount of a reagent as a puddle under the target. The reagent carries the
///     target's DNA, the same way bodily fluids do in forensics.
/// </summary>
[Serializable]
public sealed partial class SpillReagentAction : InteractionAction
{
    [DataField(required: true)]
    public ProtoId<ReagentPrototype> Reagent;

    [DataField]
    public FixedPoint2 Amount = FixedPoint2.New(10);

    public override bool IsAllowed(InteractionArgs ctx, InteractionVerbPrototype proto, VerbDependencies deps)
    {
        return true;
    }

    public override bool CanPerform(InteractionArgs ctx, InteractionVerbPrototype proto, bool beforeDelay, VerbDependencies deps)
    {
        return true;
    }

    public override bool Perform(InteractionArgs ctx, InteractionVerbPrototype proto, VerbDependencies deps)
    {
        List<ReagentData>? data = null;
        if (deps.EntMan.TryGetComponent<DnaComponent>(ctx.Target, out var dna) && dna.DNA is { } sequence)
            data = new List<ReagentData> { new DnaData { DNA = sequence } };

        var solution = new Solution();
        solution.AddReagent(new ReagentId(Reagent.Id, data), Amount);

        // The verb's own success effect plays the sound.
        return deps.EntMan.System<PuddleSystem>().TrySpillAt(ctx.Target, solution, out _, sound: false);
    }
}
