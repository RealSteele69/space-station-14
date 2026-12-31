// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client._ClawCommand.Bank.UI;
using Content.Shared._ClawCommand.Bank.BUI;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.Bank.Events;
using Robust.Client.UserInterface;

namespace Content.Client._ClawCommand.Bank;

public sealed class BankATMBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private BankATMMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<BankATMMenu>();
        _menu.SetCanDeposit(EntMan.TryGetComponent<BankATMComponent>(Owner, out var atm) && atm.CanDeposit);
        _menu.WithdrawRequest += amount => SendMessage(new BankWithdrawMessage(amount));
        _menu.DepositRequest += () => SendMessage(new BankDepositMessage());
        _menu.ApprovalRequest += reason => SendMessage(new BankDepositApprovalRequestMessage(reason));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is not BankATMMenuInterfaceState bank || _menu == null)
            return;

        _menu.SetBalance(bank.Balance, bank.Enabled);
        _menu.SetAllowance(bank.DepositAllowance, bank.RequestPending, bank.ApprovedCredit);
        _menu.SetDeposit(bank.Deposit);
    }
}
