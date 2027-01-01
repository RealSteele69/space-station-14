// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.CCVar;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Robust.Shared.Network;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// The Claw tax: a share of every ATM deposit (bank.deposit_tax_rate, 5%) and of every wage (bank.wage_tax_rate, 5%)
/// goes to the host's bank account. The host
/// is the player named in console.login_host_user; their account is looked up by that name in the player records
/// (or when they connect, if they never have), so it is paid even while they're offline. The host's own deposits
/// aren't taxed (nor is their pay), and with no host set nothing is taken. The deposit limit counts the whole amount
/// handed in.
/// </summary>
public sealed partial class BankSystem
{
    private string _taxRecipientName = string.Empty;
    private NetUserId? _taxRecipient;

    private void InitializeTax()
    {
        Subs.CVar(_cfg, CCVars.ConsoleLoginHostUser, ResolveTaxRecipient, true);
    }

    private async void ResolveTaxRecipient(string name)
    {
        _taxRecipientName = name.Trim();
        _taxRecipient = null;
        if (_taxRecipientName.Length == 0)
            return;

        var wanted = _taxRecipientName;
        try
        {
            var record = await _db.GetPlayerRecordByUserName(wanted);
            if (wanted != _taxRecipientName)
                return;

            if (record == null)
            {
                Log.Info($"Claw tax: no player record for host {wanted} yet; it starts once they connect.");
                return;
            }

            _taxRecipient = record.UserId;
        }
        catch (Exception e)
        {
            Log.Error($"Claw tax: could not look up host {wanted}: {e}");
        }
    }

    /// <summary>
    /// A host who had never joined before gets their account found when they connect.
    /// </summary>
    private void CheckTaxRecipient(Robust.Shared.Player.ICommonSession session)
    {
        if (_taxRecipient == null && _taxRecipientName.Length > 0
            && string.Equals(session.Name, _taxRecipientName, StringComparison.OrdinalIgnoreCase))
        {
            _taxRecipient = session.UserId;
        }
    }

    /// <summary>
    /// The Claw tax on a deposit of <paramref name="amount"/> by <paramref name="depositor"/>. Nothing is paid here.
    /// </summary>
    private int DepositTax(NetUserId depositor, int amount)
    {
        return ClawTax(depositor, amount, _cfg.GetCVar(ClawCCVars.BankDepositTaxRate));
    }

    /// <summary>
    /// The Claw tax on a wage of <paramref name="amount"/> earned by <paramref name="worker"/>.
    /// </summary>
    private int WageTax(NetUserId worker, int amount)
    {
        return ClawTax(worker, amount, _cfg.GetCVar(ClawCCVars.BankWageTaxRate));
    }

    private int ClawTax(NetUserId payer, int amount, float rate)
    {
        rate = Math.Clamp(rate, 0f, 1f);
        if (amount <= 0 || rate <= 0 || _taxRecipient is not { } host || host == payer)
            return 0;

        return Math.Clamp((int) Math.Floor(amount * (double) rate), 0, amount);
    }

    /// <summary>
    /// Pays a deposit's Claw tax into the host's account (online or not) and logs it.
    /// </summary>
    private void PayDepositTax(string depositor, int amount, int tax)
    {
        PayClawTax(depositor, $"a {amount} deposit", tax);
    }

    /// <summary>
    /// Pays the Claw tax taken from a wage into the host's account and logs it.
    /// </summary>
    private void PayWageTax(string worker, int wage, int tax)
    {
        PayClawTax(worker, $"a {wage} wage", tax);
    }

    private void PayClawTax(string payer, string on, int tax)
    {
        if (tax <= 0 || _taxRecipient is not { } host)
            return;

        CreditAccount(host, tax);
        _adminLog.Add(LogType.Bank, LogImpact.Low,
            $"{payer} paid {tax} Claw tax on {on}, to {_taxRecipientName}");
    }
}
