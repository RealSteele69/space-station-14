// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Paint;

/// <summary>
/// Claw Command - tints an entity's sprite (and, for clothing, how it looks when worn or held) with a colour.
/// Used for the custom colour of loadout items and for pre-coloured clothing variants.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(ColorPaintSystem))]
public sealed partial class ColorPaintedComponent : Component
{
    [DataField, AutoNetworkedField]
    public Color Color = Color.White;

    /// <summary>
    /// Shader the layers are drawn with while painted. Greyscale first, so the colour isn't muddied by the original.
    /// </summary>
    [DataField, AutoNetworkedField]
    public string ShaderName = "Greyscale";
}

[Serializable, NetSerializable]
public enum ColorPaintVisuals : byte
{
    Painted,
}

/// <summary>
/// Raised on an entity whose paint colour changed. <see cref="NewColor"/> is null when the paint was removed.
/// </summary>
[ByRefEvent]
public readonly record struct ColorPaintChangedEvent(Color? OldColor, Color? NewColor);
