// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Bank.BUI;

[Serializable, NetSerializable]
public sealed class BankATMMenuInterfaceState : BoundUserInterfaceState
{
    /// <summary>
    /// Bank balance of the player using the ATM.
    /// </summary>
    public int Balance;

    /// <summary>
    /// Whether the user has an account the buttons can work with.
    /// </summary>
    public bool Enabled;

    /// <summary>
    /// How much cash is inserted. -1 when the inserted item is not accepted.
    /// </summary>
    public int Deposit;

    /// <summary>
    /// Cash the user may still deposit this round without staff approval.
    /// </summary>
    public int DepositAllowance;

    /// <summary>
    /// Whether the user already has a deposit approval request waiting for staff.
    /// </summary>
    public bool RequestPending;

    /// <summary>
    /// Part of <see cref="DepositAllowance"/> that staff approved earlier and the user hasn't used yet. It stays
    /// with them from round to round.
    /// </summary>
    public int ApprovedCredit;

    public BankATMMenuInterfaceState(int balance, bool enabled, int deposit, int depositAllowance, bool requestPending, int approvedCredit)
    {
        Balance = balance;
        Enabled = enabled;
        Deposit = deposit;
        DepositAllowance = depositAllowance;
        RequestPending = requestPending;
        ApprovedCredit = approvedCredit;
    }
}
