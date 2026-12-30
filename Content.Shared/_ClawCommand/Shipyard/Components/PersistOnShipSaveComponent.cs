// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Shipyard.Components;

/// <summary>
/// Saving a ship empties containers and deletes loose items. This entity and everything inside it is kept.
/// </summary>
[RegisterComponent]
public sealed partial class PersistOnShipSaveComponent : Component;

/// <summary>
/// Deleted instead of saved when its ship is saved: things that must not carry over between rounds.
/// </summary>
[RegisterComponent]
public sealed partial class ExcludeFromShipSaveComponent : Component;
