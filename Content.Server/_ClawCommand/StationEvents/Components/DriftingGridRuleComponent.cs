// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Server._ClawCommand.StationEvents.Components;

/// <summary>
/// A bluespace rift drops one or more grids (a supply cache, a sealed vault, a scrapped ship) in space near the
/// station. They are only stable for the length of the event: when it ends they vanish, along with anything left
/// aboard that isn't a person. People still aboard are left floating where the grid was.
/// </summary>
[RegisterComponent]
public sealed partial class DriftingGridRuleComponent : Component
{
    /// <summary>
    /// Grid files to pick from; each spawn picks one, trying not to repeat.
    /// </summary>
    [DataField(required: true)]
    public List<ResPath> Paths = new();

    [DataField]
    public int MinCount = 1;

    [DataField]
    public int MaxCount = 1;

    /// <summary>
    /// How far from the station's main grid the grids arrive, in metres.
    /// </summary>
    [DataField]
    public float MinDistance = 150f;

    [DataField]
    public float MaxDistance = 400f;

    /// <summary>
    /// Names to give the grids. Empty keeps the name from the file.
    /// </summary>
    [DataField]
    public List<LocId> Names = new();

    /// <summary>
    /// Components added to every spawned grid.
    /// </summary>
    [DataField]
    public ComponentRegistry AddComponents = new();

    /// <summary>
    /// Announced this long before the grids vanish.
    /// </summary>
    [DataField]
    public TimeSpan WarningBeforeEnd = TimeSpan.FromSeconds(90);

    [DataField]
    public LocId? WarningAnnouncement = "station-event-drifting-grid-warning";

    [ViewVariables]
    public List<EntityUid> Grids = new();

    [ViewVariables]
    public bool Warned;
}
