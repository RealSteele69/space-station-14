// SPDX-License-Identifier: AGPL-3.0-or-later
// Bank ATM. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using Content.Shared.Containers.ItemSlots;
using Content.Shared.Stacks;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

using Robust.Shared.ViewVariables;
namespace Content.Shared._ClawCommand.Bank.Components;

/// <summary>
/// A machine that turns cash into personal bank money and back.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class BankATMComponent : Component
{
    public const string CashSlotId = "bank-ATM-cashSlot";

    /// <summary>
    /// The cash stack this ATM accepts and pays out.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public ProtoId<StackPrototype> CashType = "Credit";

    /// <summary>
    /// Whether cash can be put in. Withdraw-only ATMs only pay out.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public bool CanDeposit = true;

    [DataField]
    public ItemSlot CashSlot = new();

    [DataField]
    public SoundSpecifier ErrorSound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");

    [DataField]
    public SoundSpecifier ConfirmSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");
}
