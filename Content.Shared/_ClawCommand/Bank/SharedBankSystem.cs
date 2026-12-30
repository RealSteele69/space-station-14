// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Globalization;
using Content.Shared._ClawCommand.Bank.Components;
using Content.Shared.Containers.ItemSlots;
using Robust.Shared.Serialization;

namespace Content.Shared._ClawCommand.Bank;

[Serializable, NetSerializable]
public enum BankATMMenuUiKey : byte
{
    ATM,
}

/// <summary>
/// Personal bank accounts. The server keeps the money; this side only sets up ATM cash slots.
/// </summary>
public abstract partial class SharedBankSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<BankATMComponent, ComponentInit>(OnATMInit);
        SubscribeLocalEvent<BankATMComponent, ComponentRemove>(OnATMRemove);
    }

    private void OnATMInit(Entity<BankATMComponent> ent, ref ComponentInit args)
    {
        if (ent.Comp.CanDeposit)
            _itemSlots.AddItemSlot(ent.Owner, BankATMComponent.CashSlotId, ent.Comp.CashSlot);
    }

    private void OnATMRemove(Entity<BankATMComponent> ent, ref ComponentRemove args)
    {
        if (ent.Comp.CanDeposit)
            _itemSlots.RemoveItemSlot(ent.Owner, ent.Comp.CashSlot);
    }

    /// <summary>
    /// Formats an amount of money the way every bank UI shows it, e.g. "$12,500".
    /// </summary>
    public static string ToSpesoString(int amount)
    {
        var format = (NumberFormatInfo) CultureInfo.InvariantCulture.NumberFormat.Clone();
        format.CurrencySymbol = "$";
        format.CurrencyPositivePattern = 0; // $n
        format.CurrencyNegativePattern = 1; // -$n
        return string.Format(format, "{0:C0}", amount);
    }
}
