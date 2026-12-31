// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Bank.Events;

/// <summary>
/// An admin opens the bank approvals tab: send the current list, and keep sending it as it changes.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankRequestsRefreshEvent : EntityEventArgs;

/// <summary>
/// The ATM deposit requests waiting for staff, and the approvals that still have cash left to deposit.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankRequestsEvent(List<BankRequestInfo> pending, List<BankApprovalInfo> unspent) : EntityEventArgs
{
    public readonly List<BankRequestInfo> Pending = pending;
    public readonly List<BankApprovalInfo> Unspent = unspent;
}

/// <summary>
/// An admin approves or rejects a waiting request, with an optional note for the player.
/// </summary>
[Serializable, NetSerializable]
public sealed class BankRequestDecisionEvent(int id, bool approve, string note) : EntityEventArgs
{
    public readonly int Id = id;
    public readonly bool Approve = approve;
    public readonly string Note = note;
}

[Serializable, NetSerializable]
public sealed record BankRequestInfo(
    int Id,
    string Player,
    string Character,
    int Amount,
    int DepositedSoFar,
    string Where,
    string Reason,
    int? Round,
    int AgeSeconds);

[Serializable, NetSerializable]
public sealed record BankApprovalInfo(
    int Id,
    string Player,
    string Character,
    int Left,
    int Amount,
    string Reason,
    int? Round);
