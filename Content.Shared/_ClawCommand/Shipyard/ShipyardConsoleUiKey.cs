// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Shipyard;

/// <summary>
/// Which catalogue a shipyard console sells. Vessels list themselves under one of these.
/// </summary>
[Serializable, NetSerializable]
public enum ShipyardConsoleUiKey : byte
{
    Shipyard,
    Security,
    Syndicate,
    BlackMarket,
    Expedition,
    Scrap,
    Medical,
    /// <summary>
    /// Sells nothing by group: the console's ShipyardListing decides.
    /// </summary>
    Custom,
}
