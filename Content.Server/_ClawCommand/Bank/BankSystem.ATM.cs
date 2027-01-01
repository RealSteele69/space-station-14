// SPDX-License-Identifier: AGPL-3.0-or-later
// Bank ATMs. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using Content.Server.Popups;
using Content.Server.Stack;
using Content.Shared._ClawCommand.Bank.BUI;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared.Stacks;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;

namespace Content.Server._ClawCommand.Bank;

public sealed partial class BankSystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private StackSystem _stack = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    /// <summary>
    /// Largest amount one withdrawal may pay out, so a typo can't bury the room in cash.
    /// </summary>
    private const int MaxWithdrawal = 1_000_000;

    /// <summary>
    /// One ATM transaction per player per this long: every transaction is a database write.
    /// </summary>
    private static readonly TimeSpan ATMCooldown = TimeSpan.FromSeconds(0.5);
    private readonly Dictionary<EntityUid, TimeSpan> _atmNext = new();

    private bool TryATMCooldown(EntityUid actor)
    {
        var now = _timing.CurTime;
        if (_atmNext.TryGetValue(actor, out var next) && now < next)
            return false;

        _atmNext[actor] = now + ATMCooldown;
        if (_atmNext.Count > 256)
            _atmNext.Clear();

        return true;
    }

    private void InitializeATM()
    {
        SubscribeLocalEvent<BankATMComponent, BankWithdrawMessage>(OnWithdraw);
        SubscribeLocalEvent<BankATMComponent, BankDepositMessage>(OnDeposit);
        SubscribeLocalEvent<BankATMComponent, BankDepositApprovalRequestMessage>(OnDepositApprovalRequest);
        SubscribeLocalEvent<BankATMComponent, BoundUIOpenedEvent>(OnATMUIOpen);
        SubscribeLocalEvent<BankATMComponent, EntInsertedIntoContainerMessage>((uid, comp, args) => OnCashSlotChanged((uid, comp), args));
        SubscribeLocalEvent<BankATMComponent, EntRemovedFromContainerMessage>((uid, comp, args) => OnCashSlotChanged((uid, comp), args));
    }

    private void OnWithdraw(Entity<BankATMComponent> atm, ref BankWithdrawMessage args)
    {
        var player = args.Actor;
        if (!TryATMCooldown(player))
            return;

        var deposit = GetInsertedCashAmount(atm);

        if (!TryGetBalance(player, out var balance))
        {
            Deny(atm, player, "bank-atm-menu-no-bank");
            SetATMState(atm, args.UiKey, 0, false, deposit, player);
            return;
        }

        if (args.Amount <= 0 || args.Amount > MaxWithdrawal)
        {
            Deny(atm, player, "bank-atm-menu-transaction-denied");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        if (balance < args.Amount || !TryBankWithdraw(player, args.Amount))
        {
            Deny(atm, player, "bank-insufficient-funds");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        _popup.PopupEntity(Loc.GetString("bank-atm-menu-withdraw-successful"), player, player);
        _audio.PlayPvs(atm.Comp.ConfirmSound, atm);
        LogMoney(player, $"withdrew {args.Amount} as cash from {ToPrettyString(atm)}");

        // Their own money: it may go back in this round without counting against the deposit cap.
        if (TryGetKey(player, out var key))
            RecordWithdrawal(key.Value, args.Amount);

        _stack.SpawnMultipleAtPosition(atm.Comp.CashType, args.Amount, Transform(atm).Coordinates);

        TryGetBalance(player, out balance);
        SetATMState(atm, args.UiKey, balance, true, deposit, player);
    }

    private void OnDeposit(Entity<BankATMComponent> atm, ref BankDepositMessage args)
    {
        var player = args.Actor;
        if (!TryATMCooldown(player))
            return;

        var deposit = GetInsertedCashAmount(atm);

        if (!TryGetBalance(player, out var balance))
        {
            Deny(atm, player, "bank-atm-menu-no-bank");
            SetATMState(atm, args.UiKey, 0, false, deposit, player);
            return;
        }

        if (!atm.Comp.CanDeposit
            || atm.Comp.CashSlot.ContainerSlot is not { } cashSlot
            || cashSlot.ContainedEntity is not { } cash)
        {
            Deny(atm, player, atm.Comp.CanDeposit ? "bank-atm-menu-insert-cash" : "bank-atm-menu-withdraw-only");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        if (deposit <= 0)
        {
            Deny(atm, player, "bank-atm-menu-wrong-cash");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        if (!TryGetKey(player, out var key))
        {
            Deny(atm, player, "bank-atm-menu-no-bank");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        var allowance = GetDepositAllowance(key.Value);
        if (deposit > allowance)
        {
            _popup.PopupEntity(Loc.GetString("bank-atm-over-cap", ("allowance", ToSpesoString(allowance))), player, player);
            _audio.PlayPvs(atm.Comp.ErrorSound, atm);
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        // The Claw tax comes off what reaches the account; the limit counts everything handed in.
        var tax = DepositTax(key.Value, deposit);
        var credited = deposit - tax;
        if (credited > 0 && !TryBankDeposit(player, credited))
        {
            Deny(atm, player, "bank-atm-menu-transaction-denied");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        _popup.PopupEntity(tax > 0
            ? Loc.GetString("bank-atm-menu-deposit-taxed", ("amount", ToSpesoString(credited)), ("tax", ToSpesoString(tax)))
            : Loc.GetString("bank-atm-menu-deposit-successful"), player, player);
        _audio.PlayPvs(atm.Comp.ConfirmSound, atm);
        LogMoney(player, $"deposited {deposit} cash ({ToPrettyString(cash)}) into {ToPrettyString(atm)}, {tax} of it Claw tax");
        RecordDeposit(key.Value, deposit);
        PayDepositTax(ToPrettyString(player).ToString(), deposit, tax);

        // The cash is spent: delete it.
        _container.CleanContainer(cashSlot);

        TryGetBalance(player, out balance);
        SetATMState(atm, args.UiKey, balance, true, 0, player);
    }

    private void OnDepositApprovalRequest(Entity<BankATMComponent> atm, ref BankDepositApprovalRequestMessage args)
    {
        var player = args.Actor;
        if (!TryATMCooldown(player))
            return;

        var deposit = GetInsertedCashAmount(atm);
        var known = TryGetBalance(player, out var balance);

        if (!known || !atm.Comp.CanDeposit || !TryGetKey(player, out var key))
        {
            Deny(atm, player, known ? "bank-atm-menu-withdraw-only" : "bank-atm-menu-no-bank");
            SetATMState(atm, args.UiKey, balance, known, deposit, player);
            return;
        }

        // Only for cash actually in the slot that is over the allowance.
        var allowance = GetDepositAllowance(key.Value);
        if (deposit <= 0 || deposit <= allowance)
        {
            Deny(atm, player, deposit <= 0 ? "bank-atm-menu-insert-cash" : "bank-atm-request-not-needed");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        var held = deposit - allowance;
        if (!TryRequestDepositApproval(player, atm, held, args.Reason, out var reason))
        {
            Deny(atm, player, reason ?? "bank-atm-menu-transaction-denied");
            SetATMState(atm, args.UiKey, balance, true, deposit, player);
            return;
        }

        // The bank keeps the cash while staff decide. What fits in the allowance is deposited now; the rest is held
        // with the request and paid in on approval. Nothing goes back to the player's hands to be lost.
        if (allowance > 0)
        {
            var tax = DepositTax(key.Value, allowance);
            if (allowance - tax <= 0 || TryBankDeposit(player, allowance - tax))
            {
                RecordDeposit(key.Value, allowance);
                LogMoney(player, $"deposited {allowance} cash into {ToPrettyString(atm)} while asking approval for {held} more, {tax} of it Claw tax");
                PayDepositTax(ToPrettyString(player).ToString(), allowance, tax);
            }
            else
            {
                _stack.SpawnMultipleAtPosition(atm.Comp.CashType, allowance, Transform(atm).Coordinates);
            }
        }

        LogMoney(player, $"handed {held} cash to {ToPrettyString(atm)} to hold until staff decide on their deposit request");
        if (atm.Comp.CashSlot.ContainerSlot is { } cashSlot)
            _container.CleanContainer(cashSlot);

        // The request is written to the database first; the confirmation follows from there.
        _audio.PlayPvs(atm.Comp.ConfirmSound, atm);
        TryGetBalance(player, out balance);
        SetATMState(atm, args.UiKey, balance, true, 0, player);
    }

    private void OnCashSlotChanged(Entity<BankATMComponent> atm, ContainerModifiedMessage args)
    {
        if (args.Container.ID != BankATMComponent.CashSlotId)
            return;

        if (!TryComp<ActivatableUIComponent>(atm, out var uiComp) || uiComp.Key is not { } key)
            return;

        var deposit = GetInsertedCashAmount(atm);
        foreach (var actor in _ui.GetActors(atm.Owner, key))
        {
            var known = TryGetBalance(actor, out var balance);
            SetATMState(atm, key, balance, known, deposit, actor);
        }
    }

    private void OnATMUIOpen(Entity<BankATMComponent> atm, ref BoundUIOpenedEvent args)
    {
        var known = TryGetBalance(args.Actor, out var balance);
        SetATMState(atm, args.UiKey, balance, known, GetInsertedCashAmount(atm), args.Actor);
    }

    /// <summary>
    /// Cash in the slot: 0 for nothing, -1 for something the ATM doesn't take.
    /// </summary>
    private int GetInsertedCashAmount(Entity<BankATMComponent> atm)
    {
        if (atm.Comp.CashSlot.ContainerSlot?.ContainedEntity is not { } cash)
            return 0;

        if (!TryComp<StackComponent>(cash, out var stack) || stack.StackTypeId != atm.Comp.CashType)
            return -1;

        return stack.Count;
    }

    private void SetATMState(Entity<BankATMComponent> atm, Enum key, int balance, bool enabled, int deposit, EntityUid? viewer = null)
    {
        var allowance = 0;
        var pending = false;
        var credit = 0;
        if (viewer is { } who && TryGetKey(who, out var user))
        {
            allowance = GetDepositAllowance(user.Value);
            pending = HasPendingDepositRequest(user.Value);
            credit = GetApprovedCredit(user.Value);
        }

        _ui.SetUiState(atm.Owner, key, new BankATMMenuInterfaceState(balance, enabled, deposit, allowance, pending, credit));
    }

    private void Deny(Entity<BankATMComponent> atm, EntityUid player, string message)
    {
        _popup.PopupEntity(Loc.GetString(message), player, player);
        _audio.PlayPvs(atm.Comp.ErrorSound, atm);
    }
}
