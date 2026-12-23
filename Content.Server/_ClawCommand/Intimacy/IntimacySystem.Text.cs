// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.Database;
using Content.Shared.IdentityManagement;
using Robust.Shared.Random;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Narration. Every line is a locale string with numbered variants ("intimacy-act-kiss-gentle-1", "-2", ...);
///     one variant is picked at random, from the most specific key that has any.
/// </summary>
/// <remarks>
///     Arguments: user (who does it), target (to whom), part (the zone's name on the target), through (", through
///     her jumpsuit" or empty), flourish (an intent/stance clause or empty).
/// </remarks>
public sealed partial class IntimacySystem
{
    private const int MaxVariants = 24;

    private readonly Dictionary<string, int> _variantCounts = new();

    private int VariantCount(string baseKey)
    {
        if (_variantCounts.TryGetValue(baseKey, out var count))
            return count;

        count = 0;
        while (count < MaxVariants && _loc.HasString($"{baseKey}-{count + 1}"))
        {
            count++;
        }

        _variantCounts[baseKey] = count;
        return count;
    }

    private bool HasLines(string baseKey)
    {
        return VariantCount(baseKey) > 0;
    }

    /// <summary>
    ///     A random variant of the first key in <paramref name="baseKeys"/> that has any, or null.
    /// </summary>
    private string? PickLine(IReadOnlyList<string> baseKeys, params (string, object)[] args)
    {
        foreach (var baseKey in baseKeys)
        {
            var count = VariantCount(baseKey);
            if (count == 0)
                continue;

            return Loc.GetString($"{baseKey}-{_random.Next(1, count + 1)}", args);
        }

        return null;
    }

    private static string Key<T>(T value) where T : struct, Enum
    {
        return value.ToString().ToLowerInvariant();
    }

    private static string Key(string id)
    {
        return id.ToLowerInvariant();
    }

    /// <summary>
    ///     "dom" or "sub" for lines that differ by stance; a switch is either, at random. Null without a stance.
    /// </summary>
    private string? StanceKey(EntityUid uid)
    {
        if (!TryComp<IntimacyParticipantComponent>(uid, out var participant))
            return null;

        return participant.Stance switch
        {
            IntimacyStance.Dominant => "dom",
            IntimacyStance.Submissive => "sub",
            IntimacyStance.Switch => _random.Prob(0.5f) ? "dom" : "sub",
            _ => null,
        };
    }

    private IntimacyMood MoodOf(EntityUid uid)
    {
        return TryComp<IntimacyParticipantComponent>(uid, out var participant) ? participant.Mood : IntimacyMood.Neutral;
    }

    private EntityUid Ident(EntityUid uid)
    {
        return Identity.Entity(uid, EntityManager);
    }

    /// <summary>
    ///     A closing clause for an action line, flavoured by the intent and the actor's stance. Often empty.
    /// </summary>
    private string PickFlourish(EntityUid actor, EntityUid target, IntimacyIntent intent)
    {
        if (!_random.Prob(0.5f))
            return string.Empty;

        var intentKey = Key(intent);
        var keys = new List<string>(2);
        if (StanceKey(actor) is { } stance && _random.Prob(0.6f))
            keys.Add($"intimacy-flourish-{intentKey}-{stance}");

        keys.Add($"intimacy-flourish-{intentKey}");
        return PickLine(keys, ("user", Ident(actor)), ("target", Ident(target))) ?? string.Empty;
    }

    private string ComposeActionLine(
        EntityUid actor,
        EntityUid target,
        IntimacyActionPrototype action,
        IntimacyZonePrototype zone,
        IntimacyFirmness firmness,
        IntimacyIntent intent,
        string? covered)
    {
        var a = Key(action.ID);
        var z = Key(zone.ID);
        var f = Key(action.UsesFirmness ? firmness : IntimacyFirmness.Gentle);
        var user = Ident(actor);
        var who = Ident(target);

        var through = covered == null
            ? string.Empty
            : Loc.GetString("intimacy-through", ("target", who), ("clothing", covered));

        var args = new (string, object)[]
        {
            ("user", user),
            ("target", who),
            ("part", ZoneName(zone, target)),
            ("through", through),
            ("flourish", PickFlourish(actor, target, intent)),
        };

        return PickLine(new[]
               {
                   $"intimacy-act-{a}-{z}-{f}",
                   $"intimacy-act-{a}-{z}",
                   $"intimacy-act-{a}-{f}",
                   $"intimacy-act-{a}",
               }, args)
               ?? Loc.GetString("intimacy-act-fallback", args);
    }

    /// <summary>
    ///     Says a line to both partners and whoever is close enough to notice (the subtle chat range), puts it in
    ///     both panels' logs, and logs it for admins.
    /// </summary>
    private void Narrate(Session session, EntityUid source, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;

        _chat.SendIntimacyNarration(source, text);

        foreach (var uid in new[] { session.First, session.Second })
        {
            if (_openOn.TryGetValue(uid, out var on) && !TerminatingOrDeleted(on))
                _ui.ServerSendUiMessage(on, IntimacyUiKey.Key, new IntimacyLogMessage(text), uid);
        }

        _adminLog.Add(LogType.Intimacy, LogImpact.Low, $"{ToPrettyString(source):player} (intimacy): {text}");
    }
}
