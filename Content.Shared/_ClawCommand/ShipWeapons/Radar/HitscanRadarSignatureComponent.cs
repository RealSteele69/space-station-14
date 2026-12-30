// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.ShipWeapons.Radar;

/// <summary>
/// Put on a hitscan entity (a laser beam) to show its shots as a line on ship radars.
/// </summary>
[RegisterComponent]
public sealed partial class HitscanRadarSignatureComponent : Component
{
    [DataField]
    public Color? RadarColor;

    /// <summary>
    /// Seconds the line stays on radar. 0 uses half a second.
    /// </summary>
    [DataField]
    public float LifeTime;
}
