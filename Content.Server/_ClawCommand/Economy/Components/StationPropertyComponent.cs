// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Server._ClawCommand.Economy.Components;

/// <summary>
/// Station property that isn't recognisable by its id alone: goods bought with station money, and stacks split
/// from or merged with station property. Station property can't be used for cargo bounties.
/// </summary>
[RegisterComponent, Access(typeof(MaterialProvenanceSystem))]
public sealed partial class StationPropertyComponent : Component;
