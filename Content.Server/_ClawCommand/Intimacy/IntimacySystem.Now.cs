// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.IdentityManagement;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - the panel's "happening now" card: the whole scene in full sentences, so nobody has to read back
///     through the narration. Where they are (as the narration put it), what they're doing together and how (pace,
///     depth, holding still), a climax just now with everything that came of it, and everyone's last turn, theirs
///     first. Stance and mood aren't repeated here: the panel already shows them by each name.
/// </summary>
public sealed partial class IntimacySystem
{
    /// <summary>
    ///     How long a climax stays on the card.
    /// </summary>
    private static readonly TimeSpan NowClimaxTime = TimeSpan.FromSeconds(90);

    private void BuildNow(IntimacyUiState state, Session session, EntityUid actor, EntityUid partner)
    {
        var now = _timing.CurTime;
        var partnerName = Identity.Name(partner, EntityManager, actor);
        string Who(EntityUid uid) => uid == actor ? Loc.GetString("intimacy-now-you") : Identity.Name(uid, EntityManager, actor);

        // With more than one partner, the parts about this one say who they're about.
        var inGroup = GroupMembers(actor).Count > 2;
        string With(string text) => inGroup ? Loc.GetString("intimacy-now-with", ("name", partnerName), ("text", text)) : text;

        // Where they are.
        var position = _proto.Index(session.Position);
        var positionName = Loc.GetString(position.Name);
        Add(state, IntimacyNowKind.Position, With(position.Symmetric
                ? positionName
                : Loc.GetString("intimacy-now-position",
                    ("position", positionName),
                    ("mine", Loc.GetString(position.GetRole(session.RoleOf(actor)).Name)),
                    ("partner", partnerName),
                    ("theirs", Loc.GetString(position.GetRole(session.RoleOf(partner)).Name)))),
            session.PositionLine ?? Loc.GetString(position.Description));

        // What they're doing together.
        if (session.Activity is { } running && _proto.TryIndex(running.Id, out var activity))
        {
            var name = Loc.GetString(activity.Name);
            if (state.Running?.VariantName is { } variant)
                name = Loc.GetString("intimacy-now-variant", ("activity", name), ("variant", variant));

            var pace = running.Held
                ? Loc.GetString("intimacy-now-held")
                : Loc.GetString($"intimacy-pace-name-{running.Pace.ToString().ToLowerInvariant()}");
            var lead = running.Lead == actor
                ? Loc.GetString("intimacy-now-lead-you")
                : Loc.GetString("intimacy-now-lead-them", ("name", Identity.Name(running.Lead, EntityManager, actor)));
            Add(state, IntimacyNowKind.Doing, With(TryGetDepthInfo(session, running, out var depthInfo)
                    ? Loc.GetString("intimacy-now-doing-depth", ("activity", name), ("lead", lead), ("pace", pace),
                        ("depth", DepthName(running.Depth, depthInfo.Into)))
                    : Loc.GetString("intimacy-now-doing", ("activity", name), ("lead", lead), ("pace", pace))),
                session.ActivityLine ?? string.Empty);
        }
        else
        {
            Add(state, IntimacyNowKind.Doing, With(Loc.GetString("intimacy-now-nothing")), string.Empty);
        }

        // A climax just now, and where it went.
        if (session.Climax is { } climax && now - climax.At < NowClimaxTime && _proto.TryIndex(climax.Finish, out var finish))
        {
            Add(state, IntimacyNowKind.Climax, finish.Release == IntimacyRelease.None
                    ? Loc.GetString("intimacy-now-edge", ("who", Who(climax.Who)))
                    : Loc.GetString("intimacy-now-climax", ("who", Who(climax.Who)),
                        ("finish", Loc.GetString(finish.Name, ("target", Ident(session.Other(climax.Who)))))),
                climax.Text);
        }

        // Everyone's last turn: the others' first, newest at the top, then one's own.
        var members = GroupMembers(actor);
        var turns = new List<(EntityUid Who, string Text, TimeSpan At)>();
        foreach (var member in members.Count > 0 ? members : new[] { actor, partner })
        {
            if (member != actor && _lastTurn.TryGetValue(member, out var turn))
                turns.Add((member, turn.Text, turn.At));
        }

        turns.Sort((a, b) => b.At.CompareTo(a.At));
        foreach (var (who, text, _) in turns)
        {
            Add(state, IntimacyNowKind.TheirTurn,
                Loc.GetString("intimacy-now-their-turn", ("name", Identity.Name(who, EntityManager, actor))), text);
        }

        if (_lastTurn.TryGetValue(actor, out var myTurn))
            Add(state, IntimacyNowKind.MyTurn, Loc.GetString("intimacy-now-my-turn"), myTurn.Text);

        // Everyone else in the group, pair by pair.
        var seen = new HashSet<Session> { session };
        foreach (var member in members)
        {
            foreach (var other in SessionsOf(member))
            {
                if (other.Ended || !seen.Add(other))
                    continue;

                string what;
                if (other.Activity is { } otherRunning && _proto.TryIndex(otherRunning.Id, out var otherActivity))
                {
                    what = Loc.GetString("intimacy-now-group-doing", ("activity", Loc.GetString(otherActivity.Name)),
                        ("pace", otherRunning.Held
                            ? Loc.GetString("intimacy-now-held")
                            : Loc.GetString($"intimacy-pace-name-{otherRunning.Pace.ToString().ToLowerInvariant()}")));
                }
                else
                {
                    what = Loc.GetString(_proto.Index(other.Position).Name);
                }

                Add(state, IntimacyNowKind.Group, Loc.GetString("intimacy-now-group",
                    ("a", Who(other.First)), ("b", Who(other.Second)), ("what", what)), other.ActivityLine ?? string.Empty);
            }
        }
    }

    private static void Add(IntimacyUiState state, IntimacyNowKind kind, string title, string text)
    {
        state.Now.Add(new IntimacyNowLine { Kind = kind, Title = title, Text = text });
    }
}
