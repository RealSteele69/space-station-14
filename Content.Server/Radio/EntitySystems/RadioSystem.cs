using Content.Server.Administration.Logs;
using Content.Server.Chat.Systems;
using Content.Server.Power.Components;
using Content.Shared.Station.Systems; // Claw Command
using Content.Shared._ClawCommand.Radio; // Claw Command
using Content.Shared.Research.Components; // Claw Command
using Content.Shared.DeviceNetwork; // Claw Command
using Content.Shared.Research.Prototypes; // Claw Command
using Robust.Shared.Prototypes; // Claw Command
using Content.Shared.Chat;
using Content.Shared.Database;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Speech;
using Robust.Shared.Map;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Replays;
using Robust.Shared.Utility;

namespace Content.Server.Radio.EntitySystems;

/// <inheritdoc/>
public sealed partial class RadioSystem : SharedRadioSystem
{
    [Dependency] private INetManager _netMan = default!;
    [Dependency] private IReplayRecordingManager _replay = default!;
    [Dependency] private IAdminLogManager _adminLogger = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ChatSystem _chat = default!;
    [Dependency] private EntityQuery<TelecomExemptComponent> _exemptQuery = default!;
    [Dependency] private TunableRadioSystem _tunable = default!; // Claw Command
    [Dependency] private StationSystem _station = default!; // Claw Command
    [Dependency] private Content.Shared.Research.Systems.SharedResearchSystem _research = default!; // Claw Command

    /// <summary>
    /// Claw Command: once a station research server has this, headsets and borg radios reach across maps
    /// (station, Lavaland, expedition planets) as long as the sender's map has a working telecom server.
    /// </summary>
    private static readonly ProtoId<TechnologyPrototype> LongRangeTelecomTech = "LongRangeTelecom";

    // set used to prevent radio feedback loops.
    private readonly HashSet<string> _messages = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<IntrinsicRadioReceiverComponent, RadioReceiveEvent>(OnIntrinsicReceive);
        SubscribeLocalEvent<IntrinsicRadioTransmitterComponent, EntitySpokeEvent>(OnIntrinsicSpeak);
    }

    private void OnIntrinsicSpeak(EntityUid uid, IntrinsicRadioTransmitterComponent component, EntitySpokeEvent args)
    {
        if (args.Channel != null && component.Channels.Contains(args.Channel.ID))
        {
            SendRadioMessage(uid, args.Message, args.Channel, uid);
            args.Channel = null; // prevent duplicate messages from other listeners.
        }
    }

    private void OnIntrinsicReceive(EntityUid uid, IntrinsicRadioReceiverComponent component, ref RadioReceiveEvent args)
    {
        if (TryComp(uid, out ActorComponent? actor))
            _netMan.ServerSendMessage(args.ChatMsg, actor.PlayerSession.Channel);
    }

    /// <inheritdoc/>
    public override void SendRadioMessage(EntityUid messageSource, string message, RadioChannelPrototype channel, EntityUid radioSource, bool escapeMarkup = true)
    {
        // TODO if radios ever garble / modify messages, feedback-prevention needs to be handled better than this.
        if (!_messages.Add(message))
            return;

        var evt = new TransformSpeakerNameEvent(messageSource, MetaData(messageSource).EntityName);
        RaiseLocalEvent(messageSource, evt);

        var name = evt.VoiceName;
        name = _chat.ChatNameLinks ? $"[textlink=\"{FormattedMessage.EscapeStringParameter(name)}\" entity=\"{GetNetEntity(messageSource)}\" color=\"{channel.Color.ToHex()}\"]" : FormattedMessage.EscapeText(name);

        SpeechVerbPrototype speech;
        if (evt.SpeechVerb != null && ProtoMan.Resolve(evt.SpeechVerb, out var evntProto))
            speech = evntProto;
        else
            speech = _chat.GetSpeechVerb(messageSource, message);

        var content = escapeMarkup
            ? FormattedMessage.EscapeText(message)
            : message;

        // Claw Command: the frequency this message goes out on (a tuned handheld radio's own, otherwise the channel's)
        var frequency = _tunable.GetFrequency(radioSource, channel);

        var wrappedMessage = Loc.GetString(speech.Bold ? "chat-radio-message-wrap-bold" : "chat-radio-message-wrap",
            ("color", channel.Color),
            ("fontType", speech.FontId),
            ("fontSize", speech.FontSize),
            ("verb", Loc.GetString(_random.Pick(speech.SpeechVerbStrings))),
            ("channel", $"\\[{ChannelLabel(channel, frequency)}\\]"), // Claw Command - frequency label
            ("name", name),
            ("message", content));

        // most radios are relayed to chat, so lets parse the chat message beforehand
        var chat = new ChatMessage(
            ChatChannel.Radio,
            message,
            wrappedMessage,
            NetEntity.Invalid,
            null);
        var chatMsg = new MsgChatMessage { Message = chat };
        var ev = new RadioReceiveEvent(message, messageSource, channel, radioSource, chatMsg);

        var sendAttemptEv = new RadioSendAttemptEvent(channel, radioSource);
        RaiseLocalEvent(ref sendAttemptEv);
        RaiseLocalEvent(radioSource, ref sendAttemptEv);
        var canSend = !sendAttemptEv.Cancelled;

        var sourceMapId = Transform(radioSource).MapID;
        var hasActiveServer = HasActiveServer(sourceMapId, channel.ID);
        var sourceServerExempt = _exemptQuery.HasComp(radioSource);
        Dictionary<MapId, bool>? relayServers = null; // Claw Command
        bool? longRangeTelecom = null; // Claw Command

        var radioQuery = EntityQueryEnumerator<ActiveRadioComponent, TransformComponent>();
        while (canSend && radioQuery.MoveNext(out var receiver, out var radio, out var transform))
        {
            if (!radio.ReceiveAllChannels)
            {
                if (!radio.Channels.Contains(channel.ID) || (TryComp<IntercomComponent>(receiver, out var intercom) &&
                                                             !intercom.SupportedChannels.Contains(channel.ID)))
                    continue;
            }

            // Claw Command: a radio tuned to its own frequency only hears that frequency, and a radio left on
            // the channel frequency doesn't hear radios tuned away from it. Admin ghosts hear everything.
            if (!radio.GlobalReceive && !radio.ReceiveAllChannels && _tunable.GetFrequency(receiver, channel) != frequency)
                continue;

            if (!channel.LongRange && transform.MapID != sourceMapId && !radio.GlobalReceive)
            {
                // Claw Command start: crossing to another map (station <-> Lavaland, expedition planets).
                // - Handheld radios and intercoms need no telecom server, so they reach and hear every map.
                // - Long Range Communications research lets anything the sender's telecom server carries cross.
                // - Otherwise telecom servers relay the channel when both maps have a powered server holding it;
                //   knocking out either server cuts the link.
                if (!sourceServerExempt && !_exemptQuery.HasComp(receiver))
                {
                    longRangeTelecom ??= IsLongRangeTelecomResearched();
                    if (!longRangeTelecom.Value)
                    {
                        relayServers ??= new Dictionary<MapId, bool>();
                        if (!relayServers.TryGetValue(transform.MapID, out var receiverHasServer))
                        {
                            receiverHasServer = HasActiveServer(transform.MapID, channel.ID);
                            relayServers[transform.MapID] = receiverHasServer;
                        }

                        if (!hasActiveServer || !receiverHasServer)
                            continue;
                    }
                }
                // Claw Command end
            }

            // don't need telecom server for long range channels or handheld radios and intercoms
            var needServer = !channel.LongRange && !sourceServerExempt;
            if (needServer && !hasActiveServer)
                continue;

            // check if message can be sent to specific receiver
            var attemptEv = new RadioReceiveAttemptEvent(channel, radioSource, receiver);
            RaiseLocalEvent(ref attemptEv);
            RaiseLocalEvent(receiver, ref attemptEv);
            if (attemptEv.Cancelled)
                continue;

            // send the message
            RaiseLocalEvent(receiver, ref ev);
        }

        if (name != Name(messageSource))
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} as {name} on {channel.LocalizedName}: {message}");
        else
            _adminLogger.Add(LogType.Chat, LogImpact.Low, $"Radio message from {ToPrettyString(messageSource):user} on {channel.LocalizedName}: {message}");

        _replay.RecordServerMessage(chat);
        _messages.Remove(message);
    }

    /// <summary>
    /// Claw Command: the channel tag in chat. Walkie-talkie channels show the frequency; a radio tuned away
    /// from a department channel shows both, e.g. "Medical 152.5".
    /// </summary>
    private string ChannelLabel(RadioChannelPrototype channel, DeviceFrequency frequency)
    {
        if (channel.ShowFrequency)
            return frequency.ToString();

        if (frequency == channel.Frequency)
            return channel.LocalizedName;

        return Loc.GetString("tunable-radio-chat-channel", ("channel", channel.LocalizedName), ("frequency", frequency.ToString()));
    }

    /// <summary>
    /// Claw Command: whether a research server that belongs to a station has Long Range Communications.
    /// Research servers on player ships or ruins don't count.
    /// </summary>
    private bool IsLongRangeTelecomResearched()
    {
        var query = EntityQueryEnumerator<ResearchServerComponent, TechnologyDatabaseComponent>();
        while (query.MoveNext(out var uid, out _, out var database))
        {
            if (_research.IsTechnologyUnlocked(uid, LongRangeTelecomTech.Id, database) && _station.GetOwningStation(uid) != null)
                return true;
        }

        return false;
    }

    /// <inheritdoc cref="TelecomServerComponent"/>
    private bool HasActiveServer(MapId mapId, string channelId)
    {
        var servers = EntityQuery<TelecomServerComponent, EncryptionKeyHolderComponent, ApcPowerReceiverComponent, TransformComponent>();
        foreach (var (_, keys, power, transform) in servers)
        {
            if (transform.MapID == mapId &&
                power.Powered &&
                keys.Channels.Contains(channelId))
            {
                return true;
            }
        }
        return false;
    }
}
