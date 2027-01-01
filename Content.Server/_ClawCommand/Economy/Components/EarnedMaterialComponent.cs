// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.ViewVariables;

namespace Content.Server._ClawCommand.Economy.Components;

/// <summary>
/// How much of a material stack was earned by mining: ore dug out of rock, and what was refined from it.
/// Only earned units have a cargo sale value. Earned units move with the stack when it is split or merged,
/// and machines pass them on to what they make; they are never created any other way.
/// </summary>
/// <remarks>
/// Deliberately not saved: a stack saved with a ship or a map comes back unearned.
/// </remarks>
[RegisterComponent, Access(typeof(MaterialProvenanceSystem))]
public sealed partial class EarnedMaterialComponent : Component
{
    /// <summary>
    /// Earned units of the stack, at most its count.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int Earned;
}
