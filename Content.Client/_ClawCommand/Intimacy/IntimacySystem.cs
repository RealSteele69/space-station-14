// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Intimacy;

namespace Content.Client._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - client half of the intimacy panel. The heart button comes from the shared system; the panel
///     itself is <see cref="IntimacyBoundUserInterface"/>.
/// </summary>
public sealed partial class IntimacySystem : SharedIntimacySystem;
