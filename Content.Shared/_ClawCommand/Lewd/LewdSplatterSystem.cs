// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Examine;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids.Components;
using Robust.Shared.Prototypes;

namespace Content.Shared._ClawCommand.Lewd;

/// <summary>
///     Examine text for <see cref="LewdSplatterComponent"/> puddles: how much is there, in words.
/// </summary>
public sealed partial class LewdSplatterSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private SharedSolutionContainerSystem _solution = default!;

    private static readonly ProtoId<ReagentPrototype>[] Fluids = { "Cum", "NaturalLubricant" };

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LewdSplatterComponent, ExaminedEvent>(OnExamined);
    }

    private void OnExamined(Entity<LewdSplatterComponent> ent, ref ExaminedEvent args)
    {
        if (!TryComp<PuddleComponent>(ent, out var puddle)
            || !_solution.TryGetSolution(ent.Owner, puddle.SolutionName, out _, out var solution))
        {
            return;
        }

        // Describe whichever fluid there's most of.
        ProtoId<ReagentPrototype>? fluid = null;
        var amount = FixedPoint2.Zero;
        foreach (var id in Fluids)
        {
            var quantity = solution.GetTotalPrototypeQuantity(id);
            if (quantity <= amount)
                continue;

            amount = quantity;
            fluid = id;
        }

        if (fluid == null || !_proto.TryIndex(fluid.Value, out var reagent))
            return;

        var loc = amount.Float() switch
        {
            < 1.5f => "lewd-splatter-examine-trace",
            < 4f => "lewd-splatter-examine-small",
            < 8f => "lewd-splatter-examine-medium",
            < 15f => "lewd-splatter-examine-large",
            _ => "lewd-splatter-examine-pool",
        };

        args.PushMarkup(Loc.GetString(loc, ("fluid", reagent.LocalizedName)), -1);
    }
}
