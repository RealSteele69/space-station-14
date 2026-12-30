// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Shipyard;

/// <summary>
/// A saved ship in the player's storage, as the shipyard console lists it.
/// </summary>
[Serializable, NetSerializable]
public sealed record SavedShipInfo(string Id, string Name, DateTime SavedAt, int Value, int LoadCost);

/// <summary>
/// A ship docked at the station that nobody owns yet: one a crew built themselves, or a salvaged wreck.
/// It can be registered onto the ID in the console, which makes it an owned ship that can be saved.
/// </summary>
[Serializable, NetSerializable]
public sealed record RegistrableShipInfo(NetEntity Grid, string Name, int Fee);

[Serializable, NetSerializable]
public sealed class ShipyardConsoleInterfaceState : BoundUserInterfaceState
{
    public readonly int Balance;
    public readonly bool HasAccount;
    public readonly string? ShipDeedTitle;
    public readonly int ShipSellValue;
    public readonly bool IsTargetIdPresent;
    public readonly byte UiKey;
    public readonly List<string> Available;
    public readonly List<string> Unavailable;
    public readonly bool FreeListings;
    public readonly float SellRate;
    public readonly bool AllowSaving;
    public readonly bool CanSaveDeed;
    public readonly List<SavedShipInfo> SavedShips;
    public readonly int MaxSavedShips;
    public readonly List<RegistrableShipInfo> Registrable;

    public ShipyardConsoleInterfaceState(
        int balance,
        bool hasAccount,
        string? shipDeedTitle,
        int shipSellValue,
        bool isTargetIdPresent,
        byte uiKey,
        List<string> available,
        List<string> unavailable,
        bool freeListings,
        float sellRate,
        bool allowSaving,
        bool canSaveDeed,
        List<SavedShipInfo> savedShips,
        int maxSavedShips,
        List<RegistrableShipInfo> registrable)
    {
        Balance = balance;
        HasAccount = hasAccount;
        ShipDeedTitle = shipDeedTitle;
        ShipSellValue = shipSellValue;
        IsTargetIdPresent = isTargetIdPresent;
        UiKey = uiKey;
        Available = available;
        Unavailable = unavailable;
        FreeListings = freeListings;
        SellRate = sellRate;
        AllowSaving = allowSaving;
        CanSaveDeed = canSaveDeed;
        SavedShips = savedShips;
        MaxSavedShips = maxSavedShips;
        Registrable = registrable;
    }
}

/// <summary>
/// Buy a vessel.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsolePurchaseMessage(string vessel) : BoundUserInterfaceMessage
{
    public readonly string Vessel = vessel;
}

/// <summary>
/// Sell the ship on the inserted ID's deed. The server re-checks everything.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsoleSellMessage : BoundUserInterfaceMessage;

/// <summary>
/// Save the ship on the inserted ID's deed into the player's ship storage. The ship leaves the round.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsoleSaveMessage : BoundUserInterfaceMessage;

/// <summary>
/// Bring a ship out of the player's storage.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsoleLoadMessage(string saveId) : BoundUserInterfaceMessage
{
    public readonly string SaveId = saveId;
}

/// <summary>
/// Throw a saved ship away for good.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsoleDeleteSaveMessage(string saveId) : BoundUserInterfaceMessage
{
    public readonly string SaveId = saveId;
}

/// <summary>
/// Register a docked, unowned ship onto the ID in the console.
/// </summary>
[Serializable, NetSerializable]
public sealed class ShipyardConsoleRegisterMessage(NetEntity grid) : BoundUserInterfaceMessage
{
    public readonly NetEntity Grid = grid;
}
