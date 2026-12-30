#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Bank;
using Content.Server._ClawCommand.Economy;
using Content.Server.Preferences.Managers;
using Content.Server.Stack;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Containers.ItemSlots;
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

        await server.WaitPost(() =>
        {
            // A request for the part over the limit.
            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositApprovalRequestMessage { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
        });

        await pair.RunTicksSync(40);

        await server.WaitAssertion(() =>
        {
            var request = bank.PendingDepositRequests.SingleOrDefault();
            Assert.That(request, Is.Not.Null, "no approval request was filed");
            Assert.That(request!.Amount, Is.EqualTo(200), "the request should be for the part over the limit");

            Assert.That(bank.TryResolveDepositRequest(request.Id, true, "test", null, out _), Is.True);
            Assert.That(bank.PendingDepositRequests, Is.Empty);

            entMan.EventBus.RaiseLocalEvent(atm, new BankDepositMessage { Actor = mob, UiKey = BankATMMenuUiKey.ATM });
            Assert.That(bank.TryGetBalance(mob, out var after), Is.True);
            Assert.That(after, Is.EqualTo(start + 300), "the approved deposit should go through");

            // The seller's commission goes straight into their account.
            sale.PayCommission(mob, atm, 1000);
            Assert.That(bank.TryGetBalance(mob, out var paid), Is.True);
            var rate = cfg.GetCVar(ClawCCVars.CargoSaleCommission);
            Assert.That(paid, Is.EqualTo(start + 300 + (int) Math.Floor(1000 * rate)));
        });
    }
}
