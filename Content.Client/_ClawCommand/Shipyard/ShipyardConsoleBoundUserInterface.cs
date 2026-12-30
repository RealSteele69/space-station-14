// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client._ClawCommand.Shipyard.UI;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared.Containers.ItemSlots;
using Robust.Client.UserInterface;

namespace Content.Client._ClawCommand.Shipyard;

public sealed class ShipyardConsoleBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private ShipyardConsoleMenu? _menu;

    protected override void Open()
    {
        base.Open();

        _menu = this.CreateWindow<ShipyardConsoleMenu>();
        _menu.OnPurchase += vessel => SendMessage(new ShipyardConsolePurchaseMessage(vessel));
        _menu.OnSell += () => SendMessage(new ShipyardConsoleSellMessage());
        _menu.OnSave += () => SendMessage(new ShipyardConsoleSaveMessage());
        _menu.OnLoad += id => SendMessage(new ShipyardConsoleLoadMessage(id));
        _menu.OnDelete += id => SendMessage(new ShipyardConsoleDeleteSaveMessage(id));
        _menu.OnRegister += grid => SendMessage(new ShipyardConsoleRegisterMessage(grid));
        _menu.TargetIdButton.OnPressed += _ => SendMessage(new ItemSlotButtonPressedEvent(ShipyardConsoleComponent.TargetIdCardSlotId));
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is ShipyardConsoleInterfaceState shipyard)
            _menu?.UpdateState(shipyard);
    }
}
