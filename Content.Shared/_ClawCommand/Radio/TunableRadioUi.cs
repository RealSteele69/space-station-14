using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Radio;

[Serializable, NetSerializable]
public enum TunableRadioUiKey : byte
{
    Key,
}

/// <summary>
/// Turns the radio's microphone on or off.
/// </summary>
[Serializable, NetSerializable]
public sealed class TunableRadioMicMessage : BoundUserInterfaceMessage
{
    public bool Enabled;

    public TunableRadioMicMessage(bool enabled)
    {
        Enabled = enabled;
    }
}

/// <summary>
/// Turns the radio's speaker on or off.
/// </summary>
[Serializable, NetSerializable]
public sealed class TunableRadioSpeakerMessage : BoundUserInterfaceMessage
{
    public bool Enabled;

    public TunableRadioSpeakerMessage(bool enabled)
    {
        Enabled = enabled;
    }
}

/// <summary>
/// Tunes the radio. The frequency is in tenths (1459 is 145.9); null goes back to the channel's own frequency.
/// </summary>
[Serializable, NetSerializable]
public sealed class TunableRadioFrequencyMessage : BoundUserInterfaceMessage
{
    public ushort? Frequency;

    public TunableRadioFrequencyMessage(ushort? frequency)
    {
        Frequency = frequency;
    }
}
