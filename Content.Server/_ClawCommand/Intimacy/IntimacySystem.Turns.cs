// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - turns. Nothing happens by itself: everyone in a group takes turns, and a turn is one sound (or
///     none) and one thing done (a touch, keeping it going, a suggestion, finishing, or just taking it in). The server
///     says the whole turn as one line, then it's the next one's turn. Stopping, easing out, answering a suggestion and
///     stance or mood work at any time.
/// </summary>
/// <remarks>
///     The handlers of the things a turn can do (<see cref="OnAct"/>, <see cref="OnMove"/>, <see cref="OnClimax"/>...)
///     only run from inside a turn; each one calls <see cref="TurnActed"/> once it did something. While a turn runs,
///     <see cref="Narrate"/> collects its lines instead of saying them.
/// </remarks>
public sealed partial class IntimacySystem
{
    /// <summary>
    ///     How much louder everything sounds to the people taking part than to anyone else around.
    /// </summary>
    private const float EngagedBoost = 6f;

    /// <summary>
    ///     How long a touch counts as "just now" when the one touched answers it with a sound.
    /// </summary>
    private static readonly TimeSpan TouchReplyTime = TimeSpan.FromSeconds(90);

    /// <summary>
    ///     How often a sound comes with a line about how it feels, besides the sound itself.
    /// </summary>
    private const float VoiceFeelingChance = 0.45f;

    /// <summary>
    ///     The lines of the turn being taken. Null outside a turn: lines are said at once.
    /// </summary>
    private List<string>? _turnLines;

    /// <summary>
    ///     The thing the turn does went through.
    /// </summary>
    private bool _turnActed;

    /// <summary>
    ///     Lines said while this is set are also kept in it (the "happening now" card keeps the climax this way).
    /// </summary>
    private List<string>? _capturedLines;

    private int _turnCounter;

    /// <summary>
    ///     Everyone's last turn, as it was said, for the "happening now" card.
    /// </summary>
    private readonly Dictionary<EntityUid, (string Text, TimeSpan At)> _lastTurn = new();

    private void TurnActed()
    {
        _turnActed = true;
    }

    private bool InTurn => _turnLines != null;

    private void OnTurn(EntityUid target, IntimacyPanelComponent comp, IntimacyTurnMessage msg)
    {
        var actor = msg.Actor;
        if (InTurn
            || msg.Action is IntimacyTurnMessage
            || !TryGetSession(actor, target, out var session)
            || !_groupOf.TryGetValue(actor, out var group))
        {
            return;
        }

        if (group.Turn != actor)
        {
            if (group.Turn is { } holder)
                PopupTo(Loc.GetString("intimacy-turn-not-yours", ("name", Ident(holder))), actor, actor, PopupType.SmallCaution);

            return;
        }

        IntimacyVoicePrototype? voice = null;
        if (msg.Voice is { } voiceId
            && (!_proto.TryIndex(voiceId, out voice) || !AvailableVoices(actor).Contains(voice)))
        {
            return;
        }

        // The thing done first, so a turn whose action can't happen (out of reach, too soon) doesn't make a sound
        // either: it stays their turn, and the popup says why.
        var actionLines = new List<string>();
        _turnLines = actionLines;
        _turnActed = msg.Action == null;
        try
        {
            if (msg.Action is { } action)
            {
                action.Actor = actor;
                DoTurnAction(target, comp, action);
            }
        }
        finally
        {
            _turnLines = null;
        }

        if (!_turnActed)
        {
            // Anything said on the way (a question asked) still goes out, but the turn is still theirs.
            SayTurn(actor, actionLines, keep: false);
            RefreshGroupOf(actor);
            return;
        }

        var lines = new List<string>(actionLines.Count + 2);
        if (voice != null && !session.Ended)
        {
            _turnLines = lines;
            try
            {
                TurnVoice(session, actor, target, voice);
            }
            finally
            {
                _turnLines = null;
            }
        }

        lines.AddRange(actionLines);

        // Nothing done and nothing said: they take a moment, and the others are told so.
        if (lines.Count == 0 && !session.Ended)
            lines.Add(PickLine(new[] { "intimacy-turn-savour" }, PairArgs(actor, target)) ?? string.Empty);

        SayTurn(actor, lines, keep: true);

        // The group may have changed in the middle of it (a suggestion taken up, someone gone).
        if (_groupOf.TryGetValue(actor, out var after))
            AdvanceTurn(after, actor);
    }

    /// <summary>
    ///     Runs what a turn does. Only the messages a turn can carry; anything else does nothing.
    /// </summary>
    private void DoTurnAction(EntityUid target, IntimacyPanelComponent comp, BoundUserInterfaceMessage action)
    {
        switch (action)
        {
            case IntimacyActMessage act:
                OnAct(target, comp, act);
                break;
            case IntimacyMoveMessage move:
                OnMove(target, comp, move);
                break;
            case IntimacyClimaxMessage climax:
                OnClimax(target, comp, climax);
                break;
            case IntimacyProposePositionMessage position:
                OnProposePosition(target, comp, position);
                break;
            case IntimacyProposeActivityMessage activity:
                OnProposeActivity(target, comp, activity);
                break;
            case IntimacyTurnPartnerMessage turn:
                OnTurnPartner(target, comp, turn);
                break;
            case IntimacyArrangeMessage arrange:
                OnArrange(target, comp, arrange);
                break;
            case IntimacyGroupActivityMessage groupActivity:
                OnGroupActivity(target, comp, groupActivity);
                break;
        }
    }

    /// <summary>
    ///     Says a turn's lines as one: subtle chat from the one whose turn it was and every group member's panel log.
    ///     With <paramref name="keep"/>, it's also their "last turn" on the card.
    /// </summary>
    private void SayTurn(EntityUid actor, List<string> lines, bool keep)
    {
        var text = string.Join(" ", lines.Where(l => !string.IsNullOrWhiteSpace(l)));
        if (text.Length == 0)
            return;

        _chat.SendIntimacyNarration(actor, text, NarratesFar(actor));

        var readers = new HashSet<EntityUid>(GroupMembers(actor)) { actor };
        foreach (var uid in readers)
        {
            SendLog(uid, text);
        }

        if (keep)
            _lastTurn[actor] = (text, _timing.CurTime);
    }

    /// <summary>
    ///     Passes the turn on from <paramref name="from"/> to the next one in the group.
    /// </summary>
    private void AdvanceTurn(Group group, EntityUid from)
    {
        var members = group.Members;
        if (members.Count == 0)
            return;

        var index = members.IndexOf(from);
        var next = members[(index + 1) % members.Count];
        GiveTurn(group, next);

        PopupTo(Loc.GetString("intimacy-turn-yours"), next, next, PopupType.Medium);
        RefreshGroup(group);
    }

    private void GiveTurn(Group group, EntityUid uid)
    {
        group.Turn = uid;
        group.TurnSince = _timing.CurTime;
        group.TurnNumber = ++_turnCounter;
    }

    /// <summary>
    ///     A group that lost whoever's turn it was (or never had one) gives it to someone in it.
    /// </summary>
    private void EnsureTurn(Group group)
    {
        if (group.Turn is { } holder && group.Members.Contains(holder))
            return;

        if (group.Members.Count > 0)
            GiveTurn(group, group.Members[0]);
    }

    /// <summary>
    ///     Someone took too long: anyone else in the group may move the turn on.
    /// </summary>
    private void OnSkipTurn(EntityUid target, IntimacyPanelComponent comp, IntimacySkipTurnMessage msg)
    {
        var actor = msg.Actor;
        if (!_groupOf.TryGetValue(actor, out var group)
            || group.Turn is not { } holder
            || holder == actor
            || !CanSkipTurn(group))
        {
            return;
        }

        PopupTo(Loc.GetString("intimacy-turn-skipped-you", ("user", Ident(actor))), holder, holder, PopupType.Medium);
        foreach (var member in group.Members)
        {
            if (member != holder && member != actor)
            {
                PopupTo(Loc.GetString("intimacy-turn-skipped", ("user", Ident(actor)), ("name", Ident(holder))),
                    member, member);
            }
        }

        AdvanceTurn(group, holder);
    }

    private bool CanSkipTurn(Group group)
    {
        var seconds = Cfg.GetCVar(ClawCCVars.IntimacyTurnSkipSeconds);
        return seconds > 0f && _timing.CurTime - group.TurnSince >= TimeSpan.FromSeconds(seconds);
    }

    private IntimacyTurnState? BuildTurnState(EntityUid actor)
    {
        if (!_groupOf.TryGetValue(actor, out var group) || group.Turn is not { } holder)
            return null;

        var state = new IntimacyTurnState
        {
            Mine = holder == actor,
            Holder = holder == actor ? Loc.GetString("intimacy-turn-you") : Identity.Name(holder, EntityManager, actor),
            HolderEntity = GetNetEntity(holder),
            CanSkip = holder != actor && CanSkipTurn(group),
            Number = group.TurnNumber,
        };

        var start = Math.Max(0, group.Members.IndexOf(holder));
        for (var i = 0; i < group.Members.Count; i++)
        {
            var member = group.Members[(start + i) % group.Members.Count];
            state.Order.Add(member == actor ? Loc.GetString("intimacy-turn-you") : Identity.Name(member, EntityManager, actor));
        }

        return state;
    }

    /// <summary>
    ///     A sound made on one's turn: the sound itself, said as a line, and now and then how it feels, the feeling
    ///     going by the sound (a giggle is playful, a whimper needy) and by what was just done to them.
    /// </summary>
    private void TurnVoice(Session session, EntityUid actor, EntityUid partner, IntimacyVoicePrototype voice)
    {
        var mood = MoodOf(actor);
        var heated = mood.Heated
                     || session.Activity is { Held: false, Pace: >= IntimacyPace.Fast };

        PlayVoice(actor, voice, heated, mood.Heat * 5f);
        Narrate(session, actor, PickLine(new[] { $"intimacy-voice-{Key(voice.ID)}" }, PairArgs(actor, partner)));

        // A cold mood shows less, a heated one more.
        if (voice.Feelings.Count == 0 || !_random.Prob(Math.Clamp(VoiceFeelingChance * mood.ReactionChance, 0f, 0.9f)))
            return;

        // What they answer: the partner's last touch on them, if it was just now.
        string? part = null;
        IntimacyFeeling? touched = null;
        if (session.Touches.TryGetValue(partner, out var touch)
            && _timing.CurTime - touch.At < TouchReplyTime
            && _proto.TryIndex(touch.Action, out var action)
            && _proto.TryIndex(touch.Zone, out var zone))
        {
            part = NarrationName(zone, actor);
            touched = action.Feeling;
        }

        // The feeling always fits the sound: what the touch made them feel, else what their mood leans to, else
        // anything the sound expresses.
        var moodFeelings = mood.Feelings.Where(f => voice.Feelings.Contains(f.Key)).ToDictionary(f => f.Key, f => f.Value);
        var feeling = touched is { } wanted && voice.Feelings.Contains(wanted)
            ? wanted
            : PickWeighted(moodFeelings) ?? _random.Pick(voice.Feelings);

        var keys = new List<string>(4);
        if (StanceKey(partner) is { } theirStance && StanceKey(actor) is { } myStance && _random.Prob(0.35f))
            keys.Add($"intimacy-react-{theirStance}-{myStance}");

        // The mood's own lines, when the sound is one it would make.
        if (!mood.Default && moodFeelings.Count > 0 && _random.Prob(0.4f))
            keys.Add($"intimacy-react-{mood.Key}");

        keys.Add($"intimacy-react-{Key(feeling)}");
        Narrate(session, actor, PickLine(keys, PairArgs(actor, partner, ("part", part ?? string.Empty))));
    }

    #region Sounds

    /// <summary>
    ///     Plays a sound from <paramref name="source"/>: louder for everyone taking part with them, as loud as it
    ///     always was for anyone else around.
    /// </summary>
    private void PlayIntimate(SoundSpecifier? sound, EntityUid source, AudioParams audioParams)
    {
        if (sound == null)
            return;

        var resolved = _audio.ResolveSound(sound);
        var engaged = new List<ICommonSession>(MaxGroupSize);
        var members = GroupMembers(source);
        foreach (var member in members.Count > 0 ? members : new[] { source })
        {
            if (TryComp<ActorComponent>(Player(member), out var actor))
                engaged.Add(actor.PlayerSession);
        }

        if (engaged.Count > 0)
        {
            _audio.PlayEntity(resolved, Filter.Empty().AddPlayers(engaged), source, false,
                audioParams.WithVolume(audioParams.Volume + EngagedBoost));
        }

        _audio.PlayEntity(resolved, Filter.Pvs(source).RemovePlayers(engaged), source, false, audioParams);
    }

    /// <summary>
    ///     A character's own emote sound (a fox's whine, a cat's purr), played like any other.
    /// </summary>
    private bool PlayEmoteVoice(EntityUid uid, string emote, AudioParams audioParams)
    {
        if (!TryComp<VocalComponent>(uid, out var vocal)
            || vocal.EmoteSounds is not { } soundsId
            || !_proto.TryIndex(soundsId, out var sounds))
        {
            return false;
        }

        if (!sounds.Sounds.TryGetValue(emote, out var sound))
            sound = sounds.FallbackSound;

        if (sound == null)
            return false;

        PlayIntimate(sound, uid, audioParams);
        return true;
    }

    #endregion
}
