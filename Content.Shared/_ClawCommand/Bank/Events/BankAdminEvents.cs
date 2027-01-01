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
    /// Each ship, highest resale first.
    /// </summary>
    public List<EconomyShipInfo> ShipList = new();

    public DateTime LastSeen;
}

/// <summary>
/// One ship of a player, saved in storage or out in the round.
/// </summary>
[Serializable, NetSerializable]
public sealed class EconomyShipInfo
{
    /// <summary>
    /// Its registered name, e.g. "Pioneer KD-428".
    /// </summary>
    public string Name = string.Empty;

    /// <summary>
    /// The shipyard model it was bought as, ready to show ("Pioneer", "custom build", "unknown model").
    /// </summary>
    public string Model = string.Empty;

    /// <summary>
    /// The model was worked out from the ship's name, for ships from before models were recorded.
    /// </summary>
    public bool ModelGuessed;

    /// <summary>
    /// Out in the round right now, rather than saved in storage.
    /// </summary>
    public bool Live;

    /// <summary>
    /// What it is appraised at.
    /// </summary>
    public int Value;

    /// <summary>
    /// The most the shipyard would pay for it (half of what was paid, undamaged); 0 for free or registered ships.
    /// </summary>
    public int Resale;

    /// <summary>
    /// When it went into storage. Null for ships out in the round.
    /// </summary>
    public DateTime? SavedAt;

    /// <summary>
    /// Why <see cref="Resale"/> is what it is: a recorded purchase price, or the reason there is none.
    /// </summary>
    public EconomyShipPrice PriceKind;

    /// <summary>
    /// What the shipyard lists this model at today, when the ship has no recorded price and its model is known
    /// (worked out from its name). Only shown to staff as a hint: it is never used as what the ship sells for.
    /// </summary>
    public int ListPrice;
}

/// <summary>
/// Where a ship's resale figure comes from.
/// </summary>
[Serializable, NetSerializable]
public enum EconomyShipPrice : byte
{
    /// <summary>
    /// Bought: resale is half of what was paid, less any structure lost since (0 if the hull is gone).
    /// </summary>
    Paid,

    /// <summary>
    /// A shipyard model that was given for free (a voucher): it can't be sold.
    /// </summary>
    Free,

    /// <summary>
    /// Built by the player and registered: it can't be sold.
    /// </summary>
    Registered,

    /// <summary>
    /// Nothing recorded: saved before the purchase price was kept. It can't be sold either way.
    /// </summary>
    Unrecorded,
}
