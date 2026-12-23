// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;

namespace Content.Shared._ClawCommand.Clothing.SlotBlocker;

/// <summary>
/// Claw Command - on inventory owners: lets worn <see cref="SlotBlockerComponent"/> clothing block equipping or
/// removing items that have no blocker of their own. Items that do have one are handled on the item.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class InventorySlotBlockingComponent : Component;
