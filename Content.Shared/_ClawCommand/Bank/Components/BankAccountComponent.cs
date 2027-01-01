// SPDX-License-Identifier: AGPL-3.0-or-later

using Robust.Shared.GameStates;
using Robust.Shared.Network;

using Robust.Shared.ViewVariables;
namespace Content.Shared._ClawCommand.Bank.Components;

/// <summary>
/// A personal bank account, given to a player's body when they spawn as a saved character.
/// The balance shown here is a copy for UIs; the bank system is the only authority over money.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
[Access(typeof(SharedBankSystem))]
public sealed partial class BankAccountComponent : Component
{
    /// <summary>
    /// The last known balance. Do not change it directly: use the bank system.
    /// </summary>
    [DataField, AutoNetworkedField, ViewVariables(VVAccess.ReadOnly)]
    public int Balance;

    /// <summary>
    /// The player whose saved character owns this account. Server only.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public NetUserId? UserId;

    /// <summary>
    /// The character slot of that player. Server only.
    /// </summary>
    [ViewVariables(VVAccess.ReadOnly)]
    public int Slot = -1;

    /// <summary>
    /// When this body is next paid for its job, on the round clock. Server only.
    /// </summary>
    [ViewVariables]
    public TimeSpan NextPay;

    /// <summary>
    /// Only the owner needs to see how much money they have.
    /// </summary>
    public override bool SendOnlyToOwner => true;
}
