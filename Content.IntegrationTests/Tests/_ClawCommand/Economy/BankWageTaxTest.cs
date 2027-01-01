#nullable enable
using System.Reflection;
using Content.IntegrationTests.Fixtures;
using Content.Server._ClawCommand.Bank;
using Content.Shared._ClawCommand.CCVar;
using Robust.Shared.Configuration;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._ClawCommand.Economy;

/// <summary>
/// Claw Command - the Claw tax on wages: a share comes off every wage for the host, rounded down, and nothing is
/// taken from the host's own pay, with the rate at 0, or when no host is set.
/// </summary>
[TestFixture]
public sealed class BankWageTaxTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true, DummyTicker = false, Connected = true };

    [Test]
    public async Task WageTaxGoesToTheHost()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var cfg = server.ResolveDependency<IConfigurationManager>();
        var bank = entMan.System<BankSystem>();

        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(BankSystem);
        var recipient = type.GetField("_taxRecipient", flags)!;
        var tax = type.GetMethod("WageTax", flags)!;
        var host = new NetUserId(Guid.NewGuid());
        var worker = new NetUserId(Guid.NewGuid());
        int Tax(NetUserId who, int wage) => (int) tax.Invoke(bank, new object[] { who, wage })!;

        await server.WaitAssertion(() =>
        {
            cfg.SetCVar(ClawCCVars.BankWageTaxRate, 0.05f);
            recipient.SetValue(bank, (NetUserId?) host);

            Assert.That(Tax(worker, 400), Is.EqualTo(20), "5% of a wage");
            Assert.That(Tax(worker, 19), Is.EqualTo(0), "rounded down");
            Assert.That(Tax(host, 400), Is.EqualTo(0), "the host's own pay isn't taxed");

            cfg.SetCVar(ClawCCVars.BankWageTaxRate, 0f);
            Assert.That(Tax(worker, 400), Is.EqualTo(0), "rate 0 turns it off");

            cfg.SetCVar(ClawCCVars.BankWageTaxRate, 0.05f);
            recipient.SetValue(bank, null);
            Assert.That(Tax(worker, 400), Is.EqualTo(0), "no host, no tax");
        });
    }
}
