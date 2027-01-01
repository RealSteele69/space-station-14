// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Bank.Events;

/// <summary>
/// An admin opens the Economy tab (deposit approvals): send the current list, and keep sending it as it changes.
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

/// <summary>
/// An admin looks at the players view of the Economy tab: send every account's balance and ships.
/// </summary>
[Serializable, NetSerializable]
public sealed class EconomyOverviewRequestEvent : EntityEventArgs;

/// <summary>
/// Every player account with its bank balance and its ships, for the Economy tab.
/// </summary>
[Serializable, NetSerializable]
public sealed class EconomyOverviewEvent(List<EconomyPlayerInfo> players) : EntityEventArgs
{
    public readonly List<EconomyPlayerInfo> Players = players;
}

/// <summary>
/// One player account: what it has in the bank and in ships (saved ones and ones out in the round).
/// </summary>
[Serializable, NetSerializable]
public sealed class EconomyPlayerInfo
{
    public Guid UserId;

    /// <summary>
    /// Their account name as last seen.
    /// </summary>
    public string Name = string.Empty;

    public bool Online;

    /// <summary>
    /// Who they're playing right now, if anyone.
    /// </summary>
    public string? Character;

    /// <summary>
    /// Null when they never opened an account.
    /// </summary>
    public int? Balance;

    public int Ships;

    /// <summary>
    /// What their ships are appraised at, all together.
    /// </summary>
    public int ShipValue;

    /// <summary>
    /// The most the shipyard would pay for them (half of what was paid, undamaged), all together.
    /// </summary>
    public int Resale;

    /// <summary>
    /// The ships by name, the ones out in the round marked.
    /// </summary>
    public string ShipNames = string.Empty;

    public DateTime LastSeen;
}
