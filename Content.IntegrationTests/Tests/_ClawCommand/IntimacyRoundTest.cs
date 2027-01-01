#nullable enable
using System.Collections;
using System.Linq;
using System.Reflection;
using Content.Server._ClawCommand.Intimacy;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared._ClawCommand.Intimacy;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._ClawCommand;

/// <summary>
/// Claw Command - intimacy rounds: everyone plans a move at the same time; a round plays out when all are ready (or
/// its clock runs out), a touch can be answered in the next round, moves can be taken back, a group of three all
/// move in one round, and what's running carries on by itself each round.
/// </summary>
[TestFixture]
public sealed class IntimacyRoundTest
{
    private const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;

    [Test]
    public async Task RoundsPlayOutTogether()
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, Dirty = true, DummyTicker = true });
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var map = await pair.CreateTestMap();
        var session = server.PlayerMan.Sessions.First();
        var dummies = await server.AddDummySessions(2);

        EntityUid a = default, b = default, c = default;
        await server.WaitPost(() =>
        {
            a = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 0.5f, 0.5f));
            b = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 1.5f, 0.5f));
            c = entMan.SpawnEntity("MobHuman", new EntityCoordinates(map.Grid, 0.5f, 1.5f));
            server.PlayerMan.SetAttachedEntity(session, a);
            server.PlayerMan.SetAttachedEntity(dummies[0], b);
            server.PlayerMan.SetAttachedEntity(dummies[1], c);
            cfg.SetCVar(ClawCCVars.IntimacyRoundSeconds, 600f);
        });
        await pair.RunTicksSync(10);

        var sys = entMan.System<IntimacySystem>();
        var type = typeof(IntimacySystem);

        async Task Open(EntityUid user, EntityUid target)
        {
            await server.WaitPost(() => type.GetMethod("OpenPanel", Flags)!.Invoke(sys, new object[] { user, target }));
            await pair.RunTicksSync(10);
        }

        IntimacyUiState State(EntityUid user, EntityUid target)
            => (IntimacyUiState) type.GetMethod("BuildState", Flags)!.Invoke(sys, new object[] { user, target })!;

        string LastMove(EntityUid x)
        {
            var moves = (IDictionary) type.GetField("_lastTurn", Flags)!.GetValue(sys)!;
            return moves.Contains(x) ? moves[x]!.ToString()! : "-";
        }

        async Task Move(EntityUid actor, EntityUid target, BoundUserInterfaceMessage? action,
            ProtoId<IntimacyResponsePrototype>? response = null)
        {
            await server.WaitPost(() =>
            {
                var msg = new IntimacyTurnMessage(null, action, null, response) { Actor = actor };
                type.GetMethod("OnTurn", Flags)!.Invoke(sys, new object[] { target, entMan.GetComponent<IntimacyPanelComponent>(target), msg });
            });
            await pair.RunTicksSync(2);
        }

        async Task Withdraw(EntityUid actor, EntityUid target)
        {
            await server.WaitPost(() =>
            {
                var msg = new IntimacyWithdrawMoveMessage { Actor = actor };
                type.GetMethod("OnWithdrawMove", Flags)!.Invoke(sys, new object[] { target, entMan.GetComponent<IntimacyPanelComponent>(target), msg });
            });
            await pair.RunTicksSync(2);
        }

        // Runs until the round number changes (it played out), or gives up.
        async Task<bool> WaitForRound(EntityUid viewer, EntityUid partner, int from, int maxTicks = 900)
        {
            for (var waited = 0; waited < maxTicks; waited += 10)
            {
                var number = 0;
                await server.WaitPost(() => number = State(viewer, partner).Round?.Number ?? 0);
                if (number != from)
                    return true;

                await pair.RunTicksSync(10);
            }

            return false;
        }

        IntimacyActMessage? FirstTouch(EntityUid user, EntityUid target)
        {
            foreach (var zone in State(user, target).Zones)
            foreach (var option in zone.Actions)
            {
                if (option.Blocked == null)
                    return new IntimacyActMessage(zone.Zone, option.Action, IntimacyFirmness.Firm, IntimacyIntent.Tender);
            }

            return null;
        }

        await Open(b, a);
        await Open(a, b);

        // Both see the round; nobody is ready yet.
        var round = 0;
        await server.WaitAssertion(() =>
        {
            var state = State(a, b).Round;
            Assert.That(state, Is.Not.Null, "a pair is in a round");
            Assert.That(state!.Members, Has.Count.EqualTo(2));
            Assert.That(state.Ready, Is.False);
            Assert.That(state.Ends, Is.Null, "the clock only starts once someone is ready");
            round = state.Number;
        });

        // A touches B. One move in is not enough: the round waits for B (the clock started).
        IntimacyActMessage? touch = null;
        await server.WaitPost(() => touch = FirstTouch(a, b));
        Assert.That(touch, Is.Not.Null);
        await Move(a, b, touch);
        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            var state = State(b, a).Round!;
            Assert.That(state.Number, Is.EqualTo(round), "one ready player doesn't play the round out alone");
            Assert.That(state.Ends, Is.Not.Null, "the clock runs once someone is ready");
            Assert.That(state.Members.Single(m => !m.Me).Ready, Is.True, "B sees A is ready");
            Assert.That(State(a, b).Round!.Ready, Is.True);
        });

        // Taking it back stops the clock; putting it in again restarts it.
        await Withdraw(a, b);
        await server.WaitAssertion(() =>
        {
            Assert.That(State(a, b).Round!.Ready, Is.False, "withdrawn");
            Assert.That(State(a, b).Round!.Ends, Is.Null, "nobody ready: no clock");
        });
        await Move(a, b, touch);

        // B is ready too (just taking it in): the round plays out, both moves said.
        await Move(b, a, null);
        Assert.That(await WaitForRound(a, b, round), Is.True, "everyone ready plays the round out");
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            TestContext.Out.WriteLine($"[round 1] A: {LastMove(a)}");
            TestContext.Out.WriteLine($"[round 1] B: {LastMove(b)}");
            Assert.That(LastMove(a), Is.Not.EqualTo("-"), "A's touch was said");
            Assert.That(LastMove(b), Is.Not.EqualTo("-"), "B's moment was said");
            var received = State(b, a).Received;
            Assert.That(received, Has.Count.EqualTo(1), "B has A's touch to answer");
            TestContext.Out.WriteLine($"[round 1] B received: {received[0].Text}");
            Assert.That(State(a, b).Received, Is.Empty, "A wasn't touched");
            round = State(a, b).Round!.Number;
        });

        // B answers the touch (guiding A's hand needs one) while A only watches.
        var beforeB = string.Empty;
        await server.WaitPost(() => beforeB = LastMove(b));
        await Move(b, a, null, "Guide");
        await Move(a, b, null);
        Assert.That(await WaitForRound(a, b, round), Is.True);
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            TestContext.Out.WriteLine($"[round 2] B answered: {LastMove(b)}");
            Assert.That(LastMove(b), Is.Not.EqualTo(beforeB));
            Assert.That(State(b, a).Received, Is.Empty, "nothing was done to B this round");
            round = State(a, b).Round!.Number;
        });

        // The clock: only A is ready, and the round plays out when it runs out.
        await server.WaitPost(() => cfg.SetCVar(ClawCCVars.IntimacyRoundSeconds, 5f));
        await Move(a, b, touch);
        Assert.That(await WaitForRound(a, b, round), Is.True, "the clock plays the round out without B");
        await server.WaitPost(() => round = State(a, b).Round!.Number);
        await server.WaitPost(() => cfg.SetCVar(ClawCCVars.IntimacyRoundSeconds, 600f));

        // Something running between them carries on by itself at the end of a round nobody changed it in. First an
        // embrace (auto-accepted), then something to do in it.
        await Move(b, a, new IntimacyProposePositionMessage("Embrace", IntimacyRoleSlot.A));
        await Move(a, b, null);
        Assert.That(await WaitForRound(a, b, round), Is.True);
        await pair.RunTicksSync(10);
        await server.WaitPost(() => round = State(a, b).Round!.Number);
        await server.WaitAssertion(() => Assert.That(State(a, b).Position?.Id, Is.EqualTo("Embrace")));

        IntimacyProposeActivityMessage? propose = null;
        await server.WaitPost(() =>
        {
            var option = State(a, b).Activities.FirstOrDefault(o => o.Blocked == null);
            if (option != null)
                propose = new IntimacyProposeActivityMessage(option.Activity, option.Variant);
        });
        Assert.That(propose, Is.Not.Null, "something to start");
        await Move(a, b, propose);
        await Move(b, a, null);
        Assert.That(await WaitForRound(a, b, round), Is.True);
        await pair.RunTicksSync(10);
        await server.WaitPost(() => round = State(a, b).Round!.Number);
        await server.WaitAssertion(() => Assert.That(State(a, b).Running, Is.Not.Null, "auto-accept started it"));

        // Forget the line it had, so only a new one counts.
        await server.WaitPost(() => ActivityLineOf(sys, type, a, clear: true));
        await Move(a, b, null);
        await Move(b, a, null);
        Assert.That(await WaitForRound(a, b, round), Is.True);
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            var line = ActivityLineOf(sys, type, a);
            TestContext.Out.WriteLine($"[carry on] {line}");
            Assert.That(line, Is.Not.Null.And.Not.Empty, "what's running got a line by itself");
            round = State(a, b).Round!.Number;
        });

        // A group of three: C joins A. All three move in the same round, nobody waits in line.
        await Open(c, a);
        await Open(a, c);
        await server.WaitAssertion(() =>
        {
            Assert.That(State(a, c).Round!.Members, Has.Count.EqualTo(3), "one round for the whole group");
            round = State(a, c).Round!.Number;
        });

        var cBefore = string.Empty;
        await server.WaitPost(() => cBefore = LastMove(c));
        IntimacyActMessage? cTouch = null;
        await server.WaitPost(() => cTouch = FirstTouch(c, a));
        await Move(c, a, cTouch);
        await Move(b, a, null);
        await pair.RunTicksSync(30);
        await server.WaitAssertion(() => Assert.That(State(a, c).Round!.Number, Is.EqualTo(round), "two of three ready: still waiting"));
        await Move(a, c, null);
        Assert.That(await WaitForRound(a, c, round), Is.True, "all three ready plays it out");
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() =>
        {
            TestContext.Out.WriteLine($"[group] C: {LastMove(c)}");
            Assert.That(LastMove(c), Is.Not.EqualTo(cBefore), "C's move was said in the same round");
            Assert.That(State(a, c).Received, Has.Count.EqualTo(1), "A can answer C's touch");
        });

        await pair.CleanReturnAsync();
    }

    /// <summary>
    /// The "happening now" line of what's running in the first session <paramref name="uid"/> is in (cleared with
    /// <paramref name="clear"/>).
    /// </summary>
    private static string? ActivityLineOf(IntimacySystem sys, System.Type type, EntityUid uid, bool clear = false)
    {
        var sessions = (IEnumerable) type.GetField("_sessionList", Flags)!.GetValue(sys)!;
        foreach (var session in sessions)
        {
            var sessionType = session.GetType();
            var first = (EntityUid) sessionType.GetField("First")!.GetValue(session)!;
            var second = (EntityUid) sessionType.GetField("Second")!.GetValue(session)!;
            if (first != uid && second != uid)
                continue;

            var field = sessionType.GetField("ActivityLine")!;
            var line = (string?) field.GetValue(session);
            if (clear)
                field.SetValue(session, null);

            return line;
        }

        return null;
    }
}
