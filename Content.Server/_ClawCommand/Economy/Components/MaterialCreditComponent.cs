// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Materials;
using Robust.Shared.Prototypes;

using Robust.Shared.ViewVariables;
namespace Content.Server._ClawCommand.Economy.Components;

/// <summary>
/// Earned material a machine has taken in and not yet passed on. Inserting earned stacks adds to it; sheets
/// ejected or made from it take it back out. So a machine never gives out more earned material than it got.
/// </summary>
[RegisterComponent, Access(typeof(MaterialProvenanceSystem))]
public sealed partial class MaterialCreditComponent : Component
{
    [ViewVariables(VVAccess.ReadOnly)]
    public Dictionary<ProtoId<MaterialPrototype>, int> Credit = new();
}
