// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Bank.Events;

namespace Content.Client._ClawCommand.Bank;

/// <summary>
/// Staff side of the bank approvals tab in the admin menu: asks the server for the waiting ATM deposit requests,
/// keeps the latest list, and sends the admin's decisions.
/// </summary>
public sealed class BankAdminSystem : EntitySystem
{
    /// <summary>
    /// The most recent list from the server, if any has arrived.
    /// </summary>
    public BankRequestsEvent? Latest { get; private set; }

    public event Action<BankRequestsEvent>? RequestsChanged;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<BankRequestsEvent>(OnRequests);
    }

    private void OnRequests(BankRequestsEvent ev)
    {
        Latest = ev;
        RequestsChanged?.Invoke(ev);
    }

    /// <summary>
    /// Asks for the list. The server keeps sending updates to admins who asked.
    /// </summary>
    public void Refresh()
    {
        RaiseNetworkEvent(new BankRequestsRefreshEvent());
    }

    public void Decide(int id, bool approve, string note)
    {
        RaiseNetworkEvent(new BankRequestDecisionEvent(id, approve, note));
    }
}
