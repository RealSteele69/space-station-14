#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Bank;
using Content.Server._ClawCommand.Economy;
using Content.Server.Database;
using Content.Server.Preferences.Managers;
using Content.Server.Stack;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Cargo.Components;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Stacks;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._ClawCommand.Economy;

/// <summary>
/// Claw Command - loose cash banks only up to a per-round limit unless staff approve more, and the seller of
/// a pallet sale gets their commission into their account.
/// </summary>
[TestFixture]
public sealed class BankDepositCapTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, DummyTicker = false, Connected = true };

    [Test]
    public async Task DepositCapAndApproval()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var playerMan = server.ResolveDependency<IPlayerManager>();
        var prefs = server.ResolveDependency<IServerPreferencesManager>();
        var session = playerMan.Sessions.Single();
        var bank = entMan.System<BankSystem>();
        var sale = entMan.System<CargoSaleValueSystem>();
        var slots = entMan.System<ItemSlotsSystem>();
        var stacks = entMan.System<StackSystem>();
        var mindSys = entMan.System<SharedMindSystem>();

        EntityUid mob = default, atm = default;
        await server.WaitPost(() =>
        {
            cfg.SetCVar(ClawCCVars.BankDepositCapPerRound, 100);
            cfg.SetCVar(ClawCCVars.BankDepositRequestCooldown, 0);

            mob = entMan.SpawnEntity("MobHuman", map.GridCoords);
            var mind = mindSys.CreateMind(session.UserId, "Probe");
            mindSys.SetUserId(mind, session.UserId);
            mindSys.TransferTo(mind, mob);

            var profile = prefs.GetPreferences(session.UserId).SelectedCharacter;
            entMan.EventBus.RaiseEvent(EventSource.Local,
                new PlayerSpawnCompleteEvent(mob, session, null, false, true, 0, EntityUid.Invalid, profile));

            atm = entMan.SpawnEntity("ComputerBankATM", map.GridCoords);
        });

        await PoolManager.WaitUntil(server, () => bank.TryGetBalance(mob, out _), maxTicks: 300);

        int start = 0;
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.TryGetBalance(mob, out start), Is.True);

            var cash = entMan.SpawnEntity("SpaceCash", map.GridCoords);
            stacks.SetCount((cash, null), 300);
            Assert.That(slots.TryInsert(atm, BankATMComponent.CashSlotId, cash, null), Is.True);

            // Over the limit: refused.
            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositMessage { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
            Assert.That(bank.TryGetBalance(mob, out var after), Is.True);
            Assert.That(after, Is.EqualTo(start), "a deposit over the limit must be refused");
        });

        // The ATM allows one transaction per player per half second.
        await pair.RunTicksSync(40);

        // Asking without saying how the cash was obtained gets nowhere.
        await server.WaitPost(() =>
        {
            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositApprovalRequestMessage("too short") { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
        });
        await pair.RunTicksSync(40);
        await server.WaitAssertion(() => Assert.That(bank.PendingDepositRequests, Is.Empty, "a request needs a real explanation"));

        const string reason = "Found it in the derelict   safe\non the asteroid, about three crates of it.";
        await server.WaitPost(() =>
        {
            // A request for the part over the limit, with the reason it was obtained.
            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositApprovalRequestMessage(reason) { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
        });

        await pair.RunTicksSync(60);

        var db = server.ResolveDependency<IServerDbManager>();
        BankSystem.DepositRequest? request = null;
        await server.WaitAssertion(() =>
        {
            request = bank.PendingDepositRequests.SingleOrDefault();
            Assert.That(request, Is.Not.Null, "no approval request was filed");
            Assert.That(request!.Amount, Is.EqualTo(200), "the request should be for the part over the limit");
            Assert.That(request.Reason, Is.EqualTo("Found it in the derelict safe on the asteroid, about three crates of it."), "the reason is kept, tidied to one line");
        });

        // It is in the database, reason and all.
        var open = await db.GetOpenBankDepositRequestsAsync();
        var stored = open.Single(r => r.Id == request!.Id);
        Assert.That(stored.Status, Is.EqualTo(0));
        Assert.That(stored.Reason, Is.EqualTo(request!.Reason));

        // A new round starts: the request is still waiting for staff.
        await server.WaitPost(() => entMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        await pair.RunTicksSync(5);
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.PendingDepositRequests.Select(r => r.Id), Is.EqualTo(new[] { request!.Id }), "a waiting request must outlast the round");
            Assert.That(bank.TryResolveDepositRequest(request.Id, true, "test", null, out _), Is.True);
            Assert.That(bank.PendingDepositRequests, Is.Empty);
            Assert.That(bank.GetApprovedCredit(session.UserId), Is.EqualTo(200));
        });
        await pair.RunTicksSync(20);

        // The approval is in the database too, unspent, and survives yet another round.
        open = await db.GetOpenBankDepositRequestsAsync();
        stored = open.Single(r => r.Id == request.Id);
        Assert.That(stored.Status, Is.EqualTo(1));
        Assert.That(stored.Remaining, Is.EqualTo(200));
        Assert.That(stored.ResolvedBy, Is.EqualTo("test"));

        await server.WaitPost(() => entMan.EventBus.RaiseEvent(EventSource.Local, new RoundRestartCleanupEvent()));
        await pair.RunTicksSync(40);

        await server.WaitAssertion(() =>
        {
            Assert.That(bank.GetApprovedCredit(session.UserId), Is.EqualTo(200), "an approval must outlast rounds");
            Assert.That(bank.GetDepositAllowance(session.UserId), Is.EqualTo(300), "the limit of the new round plus the unspent approval");

            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositMessage { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
            Assert.That(bank.TryGetBalance(mob, out var after), Is.True);
            Assert.That(after, Is.EqualTo(start + 300), "the approved deposit should go through");
            Assert.That(bank.GetApprovedCredit(session.UserId), Is.EqualTo(0), "the approval is used up");

            // The seller's commission is paid in cash, in neat bills right by the console: 20% of 1175 is 235,
            // which is two 100s, three 10s and five 1s.
            var rate = cfg.GetCVar(ClawCCVars.CargoSaleCommission);
            var before = new HashSet<EntityUid>(entMan.AllEntities<CashComponent>().Select(c => c.Owner));
            var allowanceBefore = bank.GetDepositAllowance(session.UserId);
            sale.PayCommission(mob, atm, 1175);
            var bills = entMan.AllEntities<CashComponent>().Where(c => !before.Contains(c.Owner)).ToList();
            var expected = (int) Math.Floor(1175 * rate);
            var byKind = bills.GroupBy(b => entMan.GetComponent<MetaDataComponent>(b.Owner).EntityPrototype!.ID)
                .ToDictionary(g => g.Key, g => g.Count());
            Assert.That(bills.Sum(b => entMan.GetComponent<StackComponent>(b.Owner).Count), Is.EqualTo(expected), "the whole commission is paid out");
            if (Math.Abs(rate - 0.2f) < 0.0001f)
            {
                Assert.That(byKind, Is.EquivalentTo(new Dictionary<string, int> { ["SpaceCash100"] = 2, ["SpaceCash10"] = 3, ["SpaceCash"] = 5 }));
            }

            // It stays out of the bank until the seller deposits it, and doing so isn't held back by the limit.
            Assert.That(bank.TryGetBalance(mob, out var paid), Is.True);
            Assert.That(paid, Is.EqualTo(start + 300), "the commission is cash, not a bank transfer");
            Assert.That(bank.GetDepositAllowance(session.UserId), Is.EqualTo(allowanceBefore + expected), "commission cash can always be banked");
        });

        // Used up: nothing about it is open anymore.
        await pair.RunTicksSync(20);
        open = await db.GetOpenBankDepositRequestsAsync();
        Assert.That(open.Any(r => r.Id == request.Id), Is.False, "a used approval is no longer open");
    }
}
