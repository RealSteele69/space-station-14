using Robust.Shared.Configuration;

namespace Content.Shared._ClawCommand.CCVar;

public sealed partial class ClawCCVars
{
    /// <summary>
    /// Money a player's personal bank account starts with the first time it is opened. One account per player.
    /// </summary>
    public static readonly CVarDef<int> BankStartingBalance =
        CVarDef.Create("bank.starting_balance", 3000, CVar.SERVERONLY);

    /// <summary>
    /// Whether crew are paid into their personal bank account while they work.
    /// </summary>
    public static readonly CVarDef<bool> BankPayEnabled =
        CVarDef.Create("bank.pay_enabled", true, CVar.SERVERONLY);

    /// <summary>
    /// Minutes between job pay deposits. Each deposit pays the job's full pay.
    /// </summary>
    public static readonly CVarDef<int> BankPayIntervalMinutes =
        CVarDef.Create("bank.pay_interval_minutes", 20, CVar.SERVERONLY);

    /// <summary>
    /// Pay per interval for jobs without their own jobPay prototype.
    /// </summary>
    public static readonly CVarDef<int> BankPayDefault =
        CVarDef.Create("bank.pay_default", 400, CVar.SERVERONLY);

    /// <summary>
    /// Cash a player may deposit at ATMs per round, on top of what they withdrew themselves that round.
    /// More needs a staff approval, requested at the ATM.
    /// </summary>
    public static readonly CVarDef<int> BankDepositCapPerRound =
        CVarDef.Create("bank.deposit_cap_per_round", 5000, CVar.SERVERONLY);

    /// <summary>
    /// Discord webhook that receives ATM deposit approval requests and their outcome. Empty: in-game only.
    /// </summary>
    public static readonly CVarDef<string> BankDepositApprovalWebhook =
        CVarDef.Create("bank.deposit_approval_webhook", string.Empty, CVar.SERVERONLY | CVar.CONFIDENTIAL);

    /// <summary>
    /// Seconds a player must wait between two deposit approval requests.
    /// </summary>
    public static readonly CVarDef<int> BankDepositRequestCooldown =
        CVarDef.Create("bank.deposit_request_cooldown", 60, CVar.SERVERONLY);

    /// <summary>
    /// The Claw tax: the share of every ATM deposit (including approved held cash) that goes to the host's account,
    /// the player named in console.login_host_user. 0 turns it off; the host's own deposits are never taxed.
    /// </summary>
    public static readonly CVarDef<float> BankDepositTaxRate =
        CVarDef.Create("bank.deposit_tax_rate", 0.05f, CVar.SERVERONLY);

    /// <summary>
    /// The Claw tax on job pay: the share of every wage that goes to the host's account instead of the worker's.
    /// 0 turns it off; the host's own pay is never taxed.
    /// </summary>
    public static readonly CVarDef<float> BankWageTaxRate =
        CVarDef.Create("bank.wage_tax_rate", 0.05f, CVar.SERVERONLY);
}
