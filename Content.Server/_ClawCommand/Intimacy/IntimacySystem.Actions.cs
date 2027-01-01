// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.Database;
using Content.Shared.Humanoid;
using Content.Shared.Popups;
using Content.Shared.Speech.Components;
using Robust.Shared.Audio;
using Robust.Shared.Enums;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Touches, voices, stance and mood, turning the partner around. Touches and sounds are made on one's turn
///     (IntimacySystem.Turns); nobody reacts by themselves any more.
/// </summary>
public sealed partial class IntimacySystem
{
    private static readonly TimeSpan StatusCooldown = TimeSpan.FromSeconds(1.5);

    private static readonly ProtoId<IntimacyVoicePrototype> MoanVoice = "Moan";

    // Heard about as far as the narration is read (emote range): voices all the way, softer sounds a little less. The
    // people taking part hear all of it louder (PlayIntimate).
    private static readonly AudioParams VoiceParams = AudioParams.Default.WithVolume(-3f).WithMaxDistance(10f).WithVariation(0.05f);
    private static readonly AudioParams ActionSoundParams = AudioParams.Default.WithVolume(-5f).WithMaxDistance(8f).WithVariation(0.08f);
    private static readonly AudioParams SoftSoundParams = AudioParams.Default.WithVolume(-9f).WithMaxDistance(6f).WithVariation(0.1f);

    // Touches without a sound of their own: lips sound like kisses (licks on the most intimate places), hands on bare
    // genitals wet, anything else the rustle of skin and clothes, a body pressed close a soft thud.
    private static readonly SoundSpecifier KissSound = new SoundCollectionSpecifier("IntimacyKiss");
    private static readonly SoundSpecifier LickSound = new SoundCollectionSpecifier("IntimacyLick");
    private static readonly SoundSpecifier WetSound = new SoundCollectionSpecifier("IntimacyWet");
    private static readonly SoundSpecifier RustleSound = new SoundCollectionSpecifier("IntimacyRustle");
    private static readonly SoundSpecifier PressSound = new SoundCollectionSpecifier("IntimacyPress");

    private void OnAct(EntityUid target, IntimacyPanelComponent comp, IntimacyActMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session)
            || !Enum.IsDefined(msg.Firmness)
            || !Enum.IsDefined(msg.Intent)
            || !_proto.TryIndex(msg.Zone, out var zone)
            || !_proto.TryIndex(msg.Action, out var action)
            || !action.Zones.Contains(zone.ID)
            || !ZonePresent(zone, target))
        {
            return;
        }

        var now = _timing.CurTime;
        var view = GetView(actor, target, session);
        var reach = GetReach(GetRole(session, actor), view);
        var cover = CoverLayers(zone, target);
        if ((ActionBlocked(actor, action, zone, reach, cover, GetAbilities(actor), target, StandingHeightTier(session, actor, target))
             ?? ActionDenied(actor, target, action, zone)) is { } blocked)
        {
            PopupTo(blocked, actor, actor, PopupType.SmallCaution);
            return;
        }

        session.Touches[actor] = new LastTouch(action.ID, zone.ID, msg.Firmness, now);
        _roundTouches?.Add(new RoundTouch(actor, target, action.ID, zone.ID));
        TurnActed();

        Narrate(session, actor, ComposeActionLine(session, actor, target, action, zone, msg.Firmness, msg.Intent, cover));

        if (action.Sound != null)
            PlayIntimate(action.Sound, target, ActionSoundParams);
        else
            PlayTouchSound(action, zone, msg.Firmness, cover.Count == 0, target);

        ApplyEffects(action.Effects, actor, target);
        var performed = new IntimacyActionPerformedEvent(actor, target, action.ID, zone.ID, msg.Firmness, msg.Intent);
        RaiseLocalEvent(actor, ref performed);
        RaiseLocalEvent(target, ref performed);
    }

    /// <summary>
    ///     The sound of a touch that has none of its own: by what it's done with and where.
    /// </summary>
    private void PlayTouchSound(IntimacyActionPrototype action, IntimacyZonePrototype zone, IntimacyFirmness firmness, bool bare, EntityUid target)
    {
        var louder = (int) firmness * 2f;
        switch (action.Means)
        {
            case IntimacyMeans.Mouth:
                PlayIntimate(zone.Genital != null ? LickSound : KissSound, target, ActionSoundParams.WithVolume(ActionSoundParams.Volume - 2f + louder));
                break;
            case IntimacyMeans.Body:
                PlayIntimate(PressSound, target, SoftSoundParams.WithVolume(SoftSoundParams.Volume + louder));
                break;
            default:
                if (zone.Genital != null && bare)
                    PlayIntimate(WetSound, target, ActionSoundParams.WithVolume(ActionSoundParams.Volume - 2f + louder));
                else
                    PlayIntimate(RustleSound, target, SoftSoundParams.WithVolume(SoftSoundParams.Volume + louder));
                break;
        }
    }

    /// <summary>
    ///     Plays one of <paramref name="uid"/>'s sounds: their own species sound when the voice is one, else the
    ///     feminine or masculine set by their voice, heated when it runs hot. <paramref name="louder"/> in dB.
    /// </summary>
    private void PlayVoice(EntityUid uid, IntimacyVoicePrototype voice, bool heated, float louder = 0f)
    {
        var audioParams = VoiceParams.WithVolume(VoiceParams.Volume + louder + (heated ? 2f : 0f));
        if (voice.Emote is { } emote)
        {
            PlayEmoteVoice(uid, emote.Id, audioParams);
            return;
        }

        var feminine = IsFeminineVoice(uid);
        var sound = feminine
            ? (heated ? voice.FeminineHeated ?? voice.Feminine : voice.Feminine)
            : (heated ? voice.MasculineHeated ?? voice.Masculine : voice.Masculine);

        sound ??= voice.Feminine ?? voice.Masculine;
        PlayIntimate(sound, uid, audioParams);
    }

    /// <summary>
    ///     Goes by the voice picked in the character editor, then by sex and gender.
    /// </summary>
    private bool IsFeminineVoice(EntityUid uid)
    {
        if (!TryComp<HumanoidProfileComponent>(uid, out var profile))
            return false;

        var voice = profile.Voice.Id;
        if (voice.Contains("Female", StringComparison.Ordinal))
            return true;

        if (voice.Contains("Male", StringComparison.Ordinal))
            return false;

        return profile.Sex == Sex.Female || profile.Sex != Sex.Male && profile.Gender == Gender.Female;
    }

    private void OnSetStatus(EntityUid target, IntimacyPanelComponent comp, IntimacySetStatusMessage msg)
    {
        var actor = msg.Actor;
        if (!IsOpenOn(actor, target)
            || !Enum.IsDefined(msg.Stance) || !_proto.TryIndex(msg.Mood, out var newMood))
        {
            return;
        }

        var me = EnsureComp<IntimacyParticipantComponent>(actor);
        var now = _timing.CurTime;
        if (now < me.NextStatus)
            return;

        me.NextStatus = now + StatusCooldown;

        var stanceChanged = me.Stance != msg.Stance;
        var moodChanged = MoodOf(actor).ID != newMood.ID;
        me.Stance = msg.Stance;
        me.Mood = newMood.ID;

        if (!TryGetSession(actor, target, out var session))
        {
            RefreshPanel(actor, force: true);
            return;
        }

        var args = PairArgs(actor, target);
        if (stanceChanged && msg.Stance != IntimacyStance.None)
            Narrate(session, actor, PickLine(new[] { $"intimacy-stance-{Key(msg.Stance)}" }, args));

        if (moodChanged && !newMood.Default)
            Narrate(session, actor, PickLine(new[] { $"intimacy-mood-{newMood.Key}" }, args));

        RefreshBoth(session);
    }

    private void OnTurnPartner(EntityUid target, IntimacyPanelComponent comp, IntimacyTurnPartnerMessage msg)
    {
        var actor = msg.Actor;
        if (!TryGetSession(actor, target, out var session) || !_proto.Index(session.Position).CanTurnPartner)
            return;

        var view = GetLiveView(actor, target);
        var toActor = XformSystem.GetWorldPosition(actor) - XformSystem.GetWorldPosition(target);
        if (toActor.LengthSquared() < 0.0001f)
            return;

        var facing = view == IntimacyView.Back;
        var angle = Angle.FromWorldVec(toActor);
        if (!facing)
            angle += Math.PI;

        if (!_rotate.TryFaceAngle(target, angle))
        {
            PopupTo(Loc.GetString("intimacy-turn-failed", ("target", Ident(target))), actor, actor, PopupType.SmallCaution);
            return;
        }

        TurnActed();

        // Turning someone much lighter around takes nothing at all; someone much heavier has to let themselves be turned.
        var turnKey = facing ? "intimacy-turn-face" : "intimacy-turn-away";
        var keys = new List<string>(8);
        var sizeWords = SizeWords(actor, target, IntimacySizeAxis.Weight, standing: false);
        if (RollSize(sizeWords, SizeTurnChance))
            keys.AddRange(SizeKeys(turnKey, sizeWords));

        keys.Add(turnKey);
        Narrate(session, actor, PickLine(keys, PairArgs(actor, target)));

        RefreshBoth(session);
    }

    private bool LowerBodyExposed(EntityUid uid)
    {
        if (_inventory.TryGetSlotEntity(uid, "jumpsuit", out _))
            return false;

        return !_hideable.IsLayerHidden(uid, HumanoidVisualLayers.Genital)
               && !_hideable.IsLayerHidden(uid, HumanoidVisualLayers.Penis);
    }
}
