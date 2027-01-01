using Content.Shared.DeviceNetwork;
using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.Radio;

/// <summary>
/// A handheld radio that can be tuned to its own frequency inside its channel, like a walkie-talkie.
/// Two tuned radios only hear each other when they share both the channel and the frequency.
/// Headsets, borgs and intercoms always sit on the channel's own frequency, so a radio tuned away from it
/// talks privately with the other radios on that frequency.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(TunableRadioSystem))]
public sealed partial class TunableRadioComponent : Component
{
    /// <summary>
    /// The tuned frequency. Null means the broadcast channel's own frequency.
    /// </summary>
    [DataField, AutoNetworkedField]
    public DeviceFrequency? Frequency;

    /// <summary>
    /// Lowest frequency the radio can be tuned to (100.0).
    /// </summary>
    [DataField]
    public DeviceFrequency MinFrequency = new(1000);

    /// <summary>
    /// Highest frequency the radio can be tuned to (300.0).
    /// </summary>
    [DataField]
    public DeviceFrequency MaxFrequency = new(3000);
}
