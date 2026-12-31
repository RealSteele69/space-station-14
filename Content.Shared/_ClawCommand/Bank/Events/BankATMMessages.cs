// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Bank.Events;

/// <summary>
/// Deposit whatever cash is in the ATM's slot. Carries no amount on purpose: the server counts the cash.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankDepositMessage : BoundUserInterfaceMessage;

/// <summary>
/// Withdraw an amount as cash. Validated by the server.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankWithdrawMessage(int amount) : BoundUserInterfaceMessage
{
    public readonly int Amount = amount;
}

/// <summary>
/// Ask staff to approve depositing the cash in the slot that is over this round's allowance.
/// Carries no amount: the server counts the cash. The reason says how the cash was obtained; staff read it
/// before deciding.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankDepositApprovalRequestMessage(string reason) : BoundUserInterfaceMessage
{
    public readonly string Reason = reason;
}

/// <summary>
/// Limits for the explanation that goes with a deposit approval request.
/// </summary>
public static class BankDepositReason
{
    public const int MinLength = 10;
    public const int MaxLength = 300;
}

/// <summary>
/// Sent to a player whenever their account balance is loaded or changes, so the lobby can show it.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankBalanceUpdatedEvent(int balance) : EntityEventArgs
{
    public readonly int Balance = balance;
}
