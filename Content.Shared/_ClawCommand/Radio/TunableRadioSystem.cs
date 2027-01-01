using Content.Shared.DeviceNetwork;
using Content.Shared.Examine;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;

namespace Content.Shared._ClawCommand.Radio;

/// <summary>
/// Handles tuning handheld radios and their mic/speaker buttons. See <see cref="TunableRadioComponent"/>.
/// The radio system asks <see cref="GetFrequency"/> which frequency a device sends and listens on.
/// </summary>
public sealed partial class TunableRadioSystem : EntitySystem
{
    [Dependency] private SharedRadioDeviceSystem _radioDevice = default!;
    [Dependency] private EntityQuery<TunableRadioComponent> _tunableQuery = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<TunableRadioComponent, TunableRadioMicMessage>(OnMic);
        SubscribeLocalEvent<TunableRadioComponent, TunableRadioSpeakerMessage>(OnSpeaker);
        SubscribeLocalEvent<TunableRadioComponent, TunableRadioFrequencyMessage>(OnFrequency);
        SubscribeLocalEvent<TunableRadioComponent, ExaminedEvent>(OnExamined);
    }

    /// <summary>
    /// The frequency a device sends and listens on for a channel: its tuned frequency if it is a tuned
    /// radio, otherwise the channel's own frequency.
    /// </summary>
    public DeviceFrequency GetFrequency(EntityUid device, RadioChannelPrototype channel)
    {
        if (_tunableQuery.TryComp(device, out var tunable) && tunable.Frequency is { } frequency)
            return frequency;

        return channel.Frequency;
    }

    private void OnMic(Entity<TunableRadioComponent> ent, ref TunableRadioMicMessage args)
    {
        _radioDevice.SetMicrophoneEnabled(ent.Owner, args.Actor, args.Enabled, true);
    }

    private void OnSpeaker(Entity<TunableRadioComponent> ent, ref TunableRadioSpeakerMessage args)
    {
        _radioDevice.SetSpeakerEnabled(ent.Owner, args.Actor, args.Enabled, true);
    }

    private void OnFrequency(Entity<TunableRadioComponent> ent, ref TunableRadioFrequencyMessage args)
    {
        DeviceFrequency? frequency = null;
        if (args.Frequency is { } wanted)
        {
            var clamped = Math.Clamp(wanted, ent.Comp.MinFrequency.FrequencyId, ent.Comp.MaxFrequency.FrequencyId);
            frequency = new DeviceFrequency(clamped);

            // tuning to the channel's own frequency is the same as not being tuned
            if (TryComp<RadioMicrophoneComponent>(ent, out var mic)
                && ProtoMan.TryIndex(mic.BroadcastChannel, out var channel)
                && channel.Frequency == frequency.Value)
            {
                frequency = null;
            }
        }

        if (ent.Comp.Frequency == frequency)
            return;

        ent.Comp.Frequency = frequency;
        Dirty(ent);
    }

    private void OnExamined(Entity<TunableRadioComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Frequency is not { } frequency)
            return;

        args.PushMarkup(Loc.GetString("tunable-radio-examine-tuned", ("frequency", frequency.ToString())));
    }
}
