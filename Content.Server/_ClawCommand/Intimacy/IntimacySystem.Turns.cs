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
///     Claw Command - rounds. Nothing happens by itself, and nobody waits in line: everyone in a group plans their move
///     at the same time, and when everyone is ready (or the round's clock runs out once someone is), the round plays
///     out, one move after another a moment apart. A move can answer what was done to you last round, make a sound,
///     change the rhythm of what's running, and do one thing (a touch, a suggestion, finishing, or nothing at all).
///     Whatever is running between two people carries on by itself once per round, so the scene keeps moving even for
///     someone who only watched. Stopping, easing out, answering a suggestion and stance or mood work at any time.
/// </summary>
/// <remarks>
///     The handlers of the things a move can do (<see cref="OnAct"/>, <see cref="OnMove"/>, <see cref="OnClimax"/>...)
///     only run from inside a move; each one calls <see cref="TurnActed"/> once it did something. While a move plays,
///     <see cref="Narrate"/> collects its lines instead of saying them, and the move is said as one.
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
    ///     The pause between one move of a round and the next as it plays out, so it reads like a scene.
    /// </summary>
    private static readonly TimeSpan StepGap = TimeSpan.FromSeconds(1.2);

    /// <summary>
    ///     The shortest a round's clock can be set to.
    /// </summary>
    private const float MinRoundSeconds = 5f;

    /// <summary>
    ///     The lines of the move being played. Null outside a move: lines are said at once.
    /// </summary>
    private List<string>? _turnLines;

    /// <summary>
    ///     The thing the move does went through.
    /// </summary>
    private bool _turnActed;

    /// <summary>
    ///     Lines said while this is set are also kept in it (the "happening now" card keeps the climax this way).
    /// </summary>
    private List<string>? _capturedLines;

    private int _roundCounter;
    private int _moveOrder;

    /// <summary>
    ///     Everyone's last move, as it was said, for the "happening now" card.
    /// </summary>
    private readonly Dictionary<EntityUid, (string Text, TimeSpan At)> _lastTurn = new();

    /// <summary>
    ///     While a round plays out: what's running that already got its line this round (someone changed its rhythm),
    ///     so it doesn't also carry on by itself.
    /// </summary>
    private HashSet<Session>? _roundNarrated;

    /// <summary>
    ///     While a round plays out: every touch, so the ones touched can answer it next round.
    /// </summary>
    private List<RoundTouch>? _roundTouches;

    /// <summary>
    ///     The moves of rounds playing out, each when it's due.
    /// </summary>
    private readonly List<(TimeSpan Due, Action Run)> _roundSteps = new();

    /// <summary>
    ///     A move that's in for a round: through whose panel (the partner it's with), and in which order it came in.
    /// </summary>
    private sealed record PlannedMove(EntityUid Target, IntimacyTurnMessage Message, int Order);

    private readonly record struct RoundTouch(
        EntityUid From,
        EntityUid To,
        ProtoId<IntimacyActionPrototype> Action,
        ProtoId<IntimacyZonePrototype> Zone);

    private void TurnActed()
    {
        _turnActed = true;
    }

    private bool InTurn => _turnLines != null;

    /// <summary>
    ///     Someone's move for this round is in (or changed). The round plays out when everyone's is, or when its clock
    ///     (started by the first one in) runs out.
    /// </summary>
    private void OnTurn(EntityUid target, IntimacyPanelComponent comp, IntimacyTurnMessage msg)
    {
        var actor = msg.Actor;
        if (InTurn
            || msg.Action is IntimacyTurnMessage or IntimacyWithdrawMoveMessage
            || msg.Action != null && !IsMoveAction(msg.Action)
            || !TryGetSession(actor, target, out _)
            || !_groupOf.TryGetValue(actor, out var group))
        {
            return;
        }

        if (msg.Voice is { } voiceId
            && (!_proto.TryIndex(voiceId, out var voice) || !AvailableVoices(actor).Contains(voice)))
        {
            return;
        }

        if (msg.Response is { } responseId && !_proto.HasIndex(responseId))
            return;

        var order = group.Moves.TryGetValue(actor, out var earlier) ? earlier.Order : ++_moveOrder;
        group.Moves[actor] = new PlannedMove(target, msg, order);
        group.RoundEnds ??= _timing.CurTime + TimeSpan.FromSeconds(Math.Max(MinRoundSeconds, Cfg.GetCVar(ClawCCVars.IntimacyRoundSeconds)));
        RefreshGroup(group);
    }

    /// <summary>
    ///     Taking one's move back: to change it, or to sit the round out.
    /// </summary>
    private void OnWithdrawMove(EntityUid target, IntimacyPanelComponent comp, IntimacyWithdrawMoveMessage msg)
    {
        if (!_groupOf.TryGetValue(msg.Actor, out var group) || !group.Moves.Remove(msg.Actor))
            return;

        if (group.Moves.Count == 0)
            group.RoundEnds = null;

        RefreshGroup(group);
    }

    private static bool IsMoveAction(BoundUserInterfaceMessage action)
    {
        return action is IntimacyActMessage or IntimacyMoveMessage or IntimacyClimaxMessage
            or IntimacyProposePositionMessage or IntimacyProposeActivityMessage or IntimacyTurnPartnerMessage
            or IntimacyArrangeMessage or IntimacyGroupActivityMessage;
    }

    /// <summary>
    ///     Runs what a move does. Only the messages a move can carry; anything else does nothing.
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
    ///     Plays out the moves that are due, and starts the rounds that are ready: everyone's move is in, or the clock
    ///     ran out. A round still playing out isn't followed by the next until it's done.
    /// </summary>
    private void UpdateRounds(TimeSpan now)
    {
        for (var i = 0; i < _roundSteps.Count;)
        {
            if (_roundSteps[i].Due > now)
            {
                i++;
                continue;
            }

            var run = _roundSteps[i].Run;
            _roundSteps.RemoveAt(i);
            try
            {
                run();
            }
            catch (Exception e)
            {
                Log.Error($"An intimacy round step failed: {e}");
            }
        }

        foreach (var group in _groups.ToArray())
        {
            if (group.Moves.Count == 0 || now < group.PlayingUntil)
                continue;

            if (group.Members.All(group.Moves.ContainsKey) || group.RoundEnds is { } ends && now >= ends)
                StartRound(group, now);
        }
    }

    /// <summary>
    ///     Plays a round out: every move that's in, in the order they came in, a moment apart; then everything running
    ///     carries on by itself, and the next round begins.
    /// </summary>
    private void StartRound(Group group, TimeSpan now)
    {
        var moves = group.Moves.OrderBy(m => m.Value.Order).Select(m => (Actor: m.Key, Move: m.Value)).ToList();
        group.Moves.Clear();
        group.RoundEnds = null;

        var members = group.Members.ToList();
        var touches = new List<RoundTouch>();
        var narrated = new HashSet<Session>();
        var due = now;
        foreach (var (actor, move) in moves)
        {
            var who = actor;
            var what = move;
            _roundSteps.Add((due, () => PlayMove(who, what, touches, narrated)));
            due += StepGap;
        }

        _roundSteps.Add((due, () => FinishRound(members, touches, narrated)));
        group.PlayingUntil = due + TimeSpan.FromMilliseconds(100);
        RefreshGroup(group);
    }

    /// <summary>
    ///     One move of a round: the answer to last round, the sound, the change of rhythm and the thing done, said as
    ///     one line. What can't be done any more (they moved, it's covered now) is left out, with a popup saying why.
    /// </summary>
    private void PlayMove(EntityUid actor, PlannedMove move, List<RoundTouch> touches, HashSet<Session> narrated)
    {
        var target = move.Target;
        if (TerminatingOrDeleted(actor)
            || TerminatingOrDeleted(target)
            || !TryGetSession(actor, target, out var session)
            || !TryComp<IntimacyPanelComponent>(target, out var comp))
        {
            return;
        }

        var msg = move.Message;
        var lines = new List<string>();
        _turnLines = lines;
        _roundNarrated = narrated;
        _roundTouches = touches;
        _turnActed = false;
        try
        {
            if (msg.Response is { } responseId && _proto.TryIndex(responseId, out var response))
                Respond(session, actor, target, response);

            if (msg.Voice is { } voiceId && !session.Ended
                && _proto.TryIndex(voiceId, out var voice) && AvailableVoices(actor).Contains(voice))
            {
                TurnVoice(session, actor, target, voice);
            }

            if (msg.Rhythm is { } rhythm && !session.Ended)
            {
                rhythm.Actor = actor;
                OnMove(target, comp, rhythm);
            }

            if (msg.Action is { } action && !session.Ended)
            {
                action.Actor = actor;
                DoTurnAction(target, comp, action);
            }
        }
        finally
        {
            _turnLines = null;
            _roundNarrated = null;
            _roundTouches = null;
        }

        // Nothing done and nothing said: they take a moment, and the others are told so.
        if (lines.Count == 0 && msg.Action == null && !session.Ended)
            lines.Add(PickLine(new[] { "intimacy-turn-savour" }, PairArgs(actor, target)) ?? string.Empty);

        // A move whose one thing couldn't be done (a popup said why) isn't their "last move" on the card.
        SayTurn(actor, lines, keep: _turnActed || msg.Action == null);
        RefreshGroupOf(actor);
    }

    /// <summary>
    ///     The end of a round: what's still going between two people (and wasn't already moved this round) carries on
    ///     by itself, one line each; the touches are kept to be answered; a new round begins.
    /// </summary>
    private void FinishRound(List<EntityUid> members, List<RoundTouch> touches, HashSet<Session> narrated)
    {
        var groupsDone = new HashSet<GroupRunning>();
        var sessions = members.Where(m => !TerminatingOrDeleted(m)).SelectMany(SessionsOf).Distinct().ToList();
        foreach (var session in sessions)
        {
            if (session.Ended
                || narrated.Contains(session)
                || session.Activity is not { Held: false } running
                || !_proto.TryIndex(running.Id, out var activity))
            {
                continue;
            }

            // Part of something the whole group does: one line about all of them, every link keeps its rhythm.
            if (running.Group is { } groupRunning)
            {
                if (!groupsDone.Add(groupRunning))
                {
                    Beat(session, running, activity);
                    continue;
                }

                if (_groupOf.TryGetValue(running.Lead, out var owner) && owner.Arrangement is { } arrangement)
                {
                    NarrateGroup(owner, running.Lead,
                        PickLine(GroupLineKeys(groupRunning, arrangement, Key(running.Pace)), CastArgs(arrangement.Cast, running.Lead)));
                    Beat(session, running, activity);
                    continue;
                }
            }

            var speaker = _random.Prob(0.5f) ? running.Lead : session.Other(running.Lead);
            ActivityLine(session, running, activity, speaker);
        }

        var round = ++_roundCounter;
        var refreshed = new HashSet<Group>();
        foreach (var member in members)
        {
            if (!_groupOf.TryGetValue(member, out var group) || !refreshed.Add(group))
                continue;

            group.Round = round;
            group.PlayingUntil = TimeSpan.Zero;
            group.LastRound = touches.Where(t => group.Members.Contains(t.From) && group.Members.Contains(t.To)).ToList();
            RefreshGroup(group);
        }
    }

    /// <summary>
    ///     Answering what <paramref name="partner"/> did last round: melting into it, arching into it, pulling them
    ///     closer... About the touch, if there was one (where it was), else about what's going on between them, else
    ///     plain; a stance of their own colours it when there are lines for that.
    /// </summary>
    private void Respond(Session session, EntityUid actor, EntityUid partner, IntimacyResponsePrototype response)
    {
        var touch = LastTouchOn(actor, partner);
        if (response.NeedsTouch && touch == null)
        {
            PopupTo(Loc.GetString("intimacy-response-nothing", ("name", Ident(partner))), actor, actor, PopupType.SmallCaution);
            return;
        }

        var id = Key(response.ID);
        var stance = StanceKey(actor);
        var keys = new List<string>(6);
        void Add(string context)
        {
            if (stance != null)
                keys.Add($"intimacy-response-{id}{context}-{stance}");

            keys.Add($"intimacy-response-{id}{context}");
        }

        string? part = null;
        if (touch is { } touched && _proto.TryIndex(touched.Zone, out var zone))
        {
            part = NarrationName(zone, actor);
            Add("-touch");
        }

        if (session.Activity != null)
            Add("-activity");

        Add(string.Empty);
        Narrate(session, actor, PickLine(keys, PairArgs(actor, partner, ("part", part ?? string.Empty))));
    }

    /// <summary>
    ///     The last touch <paramref name="from"/> gave <paramref name="to"/> in the last round, if any.
    /// </summary>
    private RoundTouch? LastTouchOn(EntityUid to, EntityUid from)
    {
        if (!_groupOf.TryGetValue(to, out var group))
            return null;

        for (var i = group.LastRound.Count - 1; i >= 0; i--)
        {
            var touch = group.LastRound[i];
            if (touch.To == to && touch.From == from)
                return touch;
        }

        return null;
    }

    /// <summary>
    ///     Says a move's lines as one: subtle chat from whoever made it and every group member's panel log. With
    ///     <paramref name="keep"/>, it's also their "last move" on the card.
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
    ///     The round as the viewer sees it: which one, who's ready, and when it plays out by itself.
    /// </summary>
    private IntimacyRoundState? BuildRoundState(EntityUid actor)
    {
        if (!_groupOf.TryGetValue(actor, out var group))
            return null;

        var state = new IntimacyRoundState
        {
            Number = group.Round,
            Ready = group.Moves.ContainsKey(actor),
            Resolving = _timing.CurTime < group.PlayingUntil,
            Ends = group.RoundEnds,
        };

        foreach (var member in group.Members)
        {
            state.Members.Add(new IntimacyRoundMember
            {
                Name = member == actor ? Loc.GetString("intimacy-turn-you") : Identity.Name(member, EntityManager, actor),
                Entity = GetNetEntity(member),
                Ready = group.Moves.ContainsKey(member),
                Me = member == actor,
            });
        }

        return state;
    }

    /// <summary>
    ///     What <paramref name="partner"/> did to <paramref name="actor"/> last round, in words, to answer.
    /// </summary>
    private List<IntimacyReceived> BuildReceived(EntityUid actor, EntityUid partner)
    {
        var list = new List<IntimacyReceived>();
        if (!_groupOf.TryGetValue(actor, out var group))
            return list;

        foreach (var touch in group.LastRound)
        {
            if (touch.From != partner
                || touch.To != actor
                || !_proto.TryIndex(touch.Action, out var action)
                || !_proto.TryIndex(touch.Zone, out var zone))
            {
                continue;
            }

            list.Add(new IntimacyReceived
            {
                Text = Loc.GetString("intimacy-ui-received", ("action", Loc.GetString(action.Name)), ("part", NarrationName(zone, actor))),
                Zone = touch.Zone,
                Action = touch.Action,
            });
        }

        return list;
    }

    /// <summary>
    ///     A sound made in one's move: the sound itself, said as a line, and now and then how it feels, the feeling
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
