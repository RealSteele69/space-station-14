// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.DoAfter;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     A battery-powered, close-range ray that grows, shrinks or restores the size of a mob.
///     Using it on a target starts a do-after that breaks if either of you moves.
///     Use it in hand to cycle the mode; the strength and the mode can also be picked from the
///     context menu.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SizeRaySystem))]
public sealed partial class SizeRayComponent : Component
{
    [DataField, AutoNetworkedField]
    public SizeRayMode Mode = SizeRayMode.Grow;

    /// <summary>
    ///     Index into <see cref="StrengthSettings"/>.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int SelectedStrength = 1;

    /// <summary>
    ///     How much one zap changes size, relative to normal size (0.1 = 10%).
    /// </summary>
    [DataField]
    public List<float> StrengthSettings = new() { 0.05f, 0.1f, 0.25f };

    /// <summary>
    ///     Charge used by a zap at the weakest strength, and by a restore zap.
    /// </summary>
    [DataField]
    public float ChargeUse = 72f;

    /// <summary>
    ///     Stronger settings cost more: each strength step above the weakest adds this fraction of
    ///     <see cref="ChargeUse"/> (with 0.5: x1, x1.5, x2).
    /// </summary>
    [DataField]
    public float ChargeUsePerStrengthStep = 0.5f;

    /// <summary>
    ///     How long the target has to hold still.
    /// </summary>
    [DataField]
    public TimeSpan ChargeTime = TimeSpan.FromSeconds(6); // doubled from 3 s at the server owner's request

    /// <summary>
    ///     Can the user zap themselves?
    /// </summary>
    [DataField]
    public bool AllowSelf = true;

    [DataField]
    public SoundSpecifier ChargeSound = new SoundPathSpecifier("/Audio/Machines/scanning.ogg");

    [DataField]
    public SoundSpecifier FireSound = new SoundPathSpecifier("/Audio/Weapons/Guns/Gunshots/laser_clown.ogg");

    [DataField]
    public SoundSpecifier ModeSound = new SoundPathSpecifier("/Audio/Machines/quickbeep.ogg");

    [DataField]
    public Color GrowColor = Color.FromHex("#48dc60");

    [DataField]
    public Color ShrinkColor = Color.FromHex("#ec56d6");

    [DataField]
    public Color RestoreColor = Color.FromHex("#60beff");
}

[Serializable, NetSerializable]
public enum SizeRayMode : byte
{
    Grow,
    Shrink,
    Restore,
}

[Serializable, NetSerializable]
public enum SizeRayVisuals : byte
{
    Mode,
}

[Serializable, NetSerializable]
public sealed partial class SizeRayDoAfterEvent : SimpleDoAfterEvent;
