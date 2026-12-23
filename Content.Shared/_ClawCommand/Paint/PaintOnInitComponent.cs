// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Paint;

/// <summary>
/// Claw Command - gives the entity this paint colour when it is map-initialised (pre-coloured clothing variants).
/// </summary>
[RegisterComponent]
public sealed partial class PaintOnInitComponent : Component
{
    [DataField(required: true)]
    public Color Color = Color.White;
}
