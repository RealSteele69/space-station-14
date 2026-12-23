// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.Lewd;

/// <summary>
///     Marks a puddle that intimate fluid was released into. The client draws small amounts as a varied splatter
///     (shape, rotation, size and fade follow the volume, so it visibly dries down), and examining it says roughly
///     how much is there. Bigger amounts look like any other puddle.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class LewdSplatterComponent : Component;
