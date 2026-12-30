// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Shipyard;

namespace Content.Client._ClawCommand.Shipyard;

/// <summary>
/// Client side of player ships; the server does the buying, selling, saving and loading.
/// </summary>
public sealed partial class ShipyardSystem : SharedShipyardSystem;
