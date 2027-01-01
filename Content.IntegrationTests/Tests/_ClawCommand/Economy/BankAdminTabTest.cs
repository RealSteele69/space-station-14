#nullable enable
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Bank;
using Content.Server.Administration.Managers;
using Content.Server.Preferences.Managers;
using Content.Server.Stack;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Administration;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Content.Shared.Stacks;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._ClawCommand.Economy;

/// <summary>
/// Claw Command - the bank approvals tab of the admin menu: staff see the waiting ATM deposit requests with the
/// player's reason, and approve or reject them from the client. Players who aren't staff can do none of it.
/// </summary>
[TestFixture]
public sealed class BankAdminTabTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, DummyTicker = false, Connected = true };

    [Test]
    public async Task StaffDecideFromTheTab()
    {
        var pair = Pair;
        var server = pair.Server;
        var map = await pair.CreateTestMap();

        var entMan = server.ResolveDependency<IEntityManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var playerMan = server.ResolveDependency<IPlayerManager>();
        var prefs = server.ResolveDependency<IServerPreferencesManager>();
        var adminMan = server.ResolveDependency<IAdminManager>();
        var session = playerMan.Sessions.Single();
        var bank = entMan.System<BankSystem>();
        var slots = entMan.System<ItemSlotsSystem>();
        var stacks = entMan.System<StackSystem>();
        var mindSys = entMan.System<SharedMindSystem>();
        var tab = pair.Client.ResolveDependency<IEntityManager>().System<Content.Client._ClawCommand.Bank.BankAdminSystem>();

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
            var cash = entMan.SpawnEntity("SpaceCash", map.GridCoords);
            stacks.SetCount((cash, null), 300);
            Assert.That(slots.TryInsert(atm, BankATMComponent.CashSlotId, cash, null), Is.True);
        });
        await PoolManager.WaitUntil(server, () => bank.TryGetBalance(mob, out _), maxTicks: 300);

        async Task Request(string reason)
        {
            await pair.RunTicksSync(40);
            await server.WaitPost(() =>
                entMan.EventBus.RaiseLocalEvent(atm, new BankDepositApprovalRequestMessage(reason) { Actor = mob, UiKey = BankATMMenuUiKey.ATM }));
            await pair.RunTicksSync(60);
        }

        await Request("Looted it from the derelict vault, roughly three crates.");
        int id = 0;
        await server.WaitAssertion(() => id = bank.PendingDepositRequests.Single().Id);

        // The test client is host admin from the start; stand down so it is an ordinary player.
        Assert.That(adminMan.HasAdminFlag(session, AdminFlags.Admin), Is.True);
        await server.WaitPost(() => adminMan.DeAdmin(session));
        Assert.That(adminMan.HasAdminFlag(session, AdminFlags.Admin), Is.False);

        // A player who isn't staff can't read the list or decide anything.
        // (The client's real admin menu already asked once, as the admin it was, when it connected.)
        var seen = tab.Latest;
        await pair.Client.WaitPost(() => tab.Refresh());
        await pair.RunTicksSync(10);
        Assert.That(tab.Latest, Is.SameAs(seen), "the list is for staff only"); 
        await pair.Client.WaitPost(() => tab.Decide(id, true, string.Empty));
        await pair.RunTicksSync(10);
        await server.WaitAssertion(() => Assert.That(bank.PendingDepositRequests, Has.Count.EqualTo(1), "a non-admin must not be able to approve"));

        // Back to being staff.
        await server.WaitPost(() => adminMan.ReAdmin(session));
        Assert.That(adminMan.HasAdminFlag(session, AdminFlags.Admin), Is.True);

        // They see it, with the reason and how much it is over.
        await pair.Client.WaitPost(() => tab.Refresh());
        await pair.RunTicksSync(10);
        Assert.That(tab.Latest, Is.Not.Null, "staff should receive the list");
        var shown = tab.Latest!.Pending.Single();
        Assert.That(shown.Id, Is.EqualTo(id));
        Assert.That(shown.Amount, Is.EqualTo(200));
        Assert.That(shown.Reason, Does.Contain("derelict vault"));

        // Reject it from the tab: it disappears for them, nothing is approved, and the cash the bank held goes back
        // to the player in the same round.
        await pair.Client.WaitPost(() => tab.Decide(id, false, "not believable"));
        await pair.RunTicksSync(20);
        Assert.That(tab.Latest!.Pending, Is.Empty, "the tab updates by itself");
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.GetApprovedCredit(session.UserId), Is.EqualTo(0));
            var cashLeft = entMan.AllEntities<Content.Shared.Cargo.Components.CashComponent>()
                .Sum(c => entMan.GetComponent<StackComponent>(c.Owner).Count);
            Assert.That(cashLeft, Is.EqualTo(200), "a denied request hands the held cash back");
            Assert.That(entMan.GetComponent<BankATMComponent>(atm).CashSlot.Item, Is.Null, "the cash went to the player, not back into the ATM");
        });

        // Ask again with the handed-back cash and approve it: the bank pays it into the account.
        var balanceBeforeApproval = 0;
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.TryGetBalance(mob, out balanceBeforeApproval), Is.True);
            foreach (var bill in entMan.AllEntities<Content.Shared.Cargo.Components.CashComponent>().Select(c => c.Owner).ToList())
                entMan.DeleteEntity(bill);

            var cash = entMan.SpawnEntity("SpaceCash", entMan.GetComponent<TransformComponent>(atm).Coordinates);
            stacks.SetCount((cash, null), 200);
            Assert.That(slots.TryInsert(atm, BankATMComponent.CashSlotId, cash, null), Is.True);
        });
        await Request("Second try: it is the bounty money from the salvage crew.");
        await pair.RunTicksSync(10);
        Assert.That(tab.Latest!.Pending, Has.Count.EqualTo(1));
        var second = tab.Latest.Pending.Single().Id;
        await pair.Client.WaitPost(() => tab.Decide(second, true, "ok"));
        await pair.RunTicksSync(20);
        Assert.That(tab.Latest!.Pending, Is.Empty);
        Assert.That(tab.Latest.Unspent, Is.Empty, "held cash is paid in, nothing is left to use later");
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.GetApprovedCredit(session.UserId), Is.EqualTo(0));
            Assert.That(bank.TryGetBalance(mob, out var paid), Is.True);
            Assert.That(paid, Is.EqualTo(balanceBeforeApproval + 200), "approval pays the held cash into the account");
        });

        // An admin adjusting a balance goes through the same announcement path (admin chat, log, Discord).
        var console = server.ResolveDependency<Robust.Server.Console.IServerConsoleHost>();
        var balanceBefore = 0;
        await server.WaitAssertion(() => Assert.That(bank.TryGetBalance(mob, out balanceBefore), Is.True));
        await server.WaitPost(() => console.ExecuteCommand(session, $"bankadjust {session.Name} 50"));
        await pair.RunTicksSync(60);
        await server.WaitAssertion(() =>
        {
            Assert.That(bank.TryGetBalance(mob, out var after), Is.True);
            Assert.That(after, Is.EqualTo(balanceBefore + 50), "bankadjust should have run");
        });
    }
}
