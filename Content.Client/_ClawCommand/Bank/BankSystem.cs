// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Client.Lobby;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Maths;

namespace Content.Client._ClawCommand.Bank;

/// <summary>
/// Client side of personal bank accounts; the server does all the money handling.
/// Shows the player's account balance in the lobby.
/// </summary>
public sealed partial class BankSystem : SharedBankSystem
{
    [Dependency] private IStateManager _state = default!;

    /// <summary>
    /// The player's account balance, once the server has sent it.
    /// </summary>
    public int? Balance { get; private set; }

    private Label? _lobbyLabel;
    private const string LobbyLabelName = "ClawBankBalance";

    public override void Initialize()
    {
        base.Initialize();

        SubscribeNetworkEvent<BankBalanceUpdatedEvent>(OnBalanceUpdated);
        _state.OnStateChanged += OnStateChanged;
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _state.OnStateChanged -= OnStateChanged;
        _lobbyLabel = null;
    }

    private void OnBalanceUpdated(BankBalanceUpdatedEvent ev)
    {
        Balance = ev.Balance;
        UpdateLobbyLabel();
    }

    private void OnStateChanged(StateChangedEventArgs args)
    {
        _lobbyLabel = null;
        if (args.NewState is LobbyState)
            UpdateLobbyLabel();
    }

    private void UpdateLobbyLabel()
    {
        if (_state.CurrentState is not LobbyState { Lobby: { } lobby })
            return;

        if (_lobbyLabel == null || _lobbyLabel.Parent == null)
        {
            // Goes right under the station time in the server info block.
            if (lobby.StationTime.Parent is not { } parent)
                return;

            // The lobby screen is kept between visits: reuse the line added last time instead of adding another.
            _lobbyLabel = null;
            foreach (var child in parent.Children)
            {
                if (child is Label { Name: LobbyLabelName } existing)
                {
                    _lobbyLabel = existing;
                    break;
                }
            }

            if (_lobbyLabel == null)
            {
                _lobbyLabel = new Label
                {
                    Name = LobbyLabelName,
                    FontColorOverride = Color.Gold,
                    Margin = new Thickness(3),
                    HorizontalAlignment = Control.HAlignment.Left,
                };
                parent.AddChild(_lobbyLabel);
                _lobbyLabel.SetPositionInParent(lobby.StationTime.GetPositionInParent() + 1);
            }
        }

        _lobbyLabel.Text = Balance is { } balance
            ? Loc.GetString("bank-lobby-balance", ("balance", ToSpesoString(balance)))
            : Loc.GetString("bank-lobby-balance-unknown");
    }
}
