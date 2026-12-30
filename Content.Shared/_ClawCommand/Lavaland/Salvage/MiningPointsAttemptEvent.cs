// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Research.Prototypes;

namespace Content.Shared._ClawCommand.Lavaland.Salvage;

/// <summary>
/// Raised on a mining points lathe before it awards points for a recipe it starts.
/// Cancel it when the recipe isn't smelting ore that was actually mined.
/// </summary>
[ByRefEvent]
public record struct MiningPointsAttemptEvent(LatheRecipePrototype Recipe)
{
    public bool Cancelled;
}
