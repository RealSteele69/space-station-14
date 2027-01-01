// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Bank.Events;

namespace Content.Client._ClawCommand.Bank;

/// <summary>
/// Staff side of the Economy tab in the admin menu: asks the server for the waiting ATM deposit requests and for
/// every player's balance and ships, keeps the latest of each, and sends the admin's decisions.
/// </summary>
public sealed class BankAdminSystem : EntitySystem
{
    /// <summary>
    /// The most recent list from the server, if any has arrived.
    /// </summary>
    public BankRequestsEvent? Latest { get; private set; }

    public event Action<BankRequestsEvent>? RequestsChanged;

    /// <summary>
    /// The most recent player list (balances and ships), if any has arrived.
    /// </summary>
    public EconomyOverviewEvent? LatestOverview { get; private set; }

    public event Action<EconomyOverviewEvent>? OverviewChanged;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<BankRequestsEvent>(OnRequests);
        SubscribeNetworkEvent<EconomyOverviewEvent>(OnOverview);
    }

    private void OnOverview(EconomyOverviewEvent ev)
    {
        LatestOverview = ev;
        OverviewChanged?.Invoke(ev);
    }

    /// <summary>
    /// Asks for every player's balance and ships (once: press Refresh for a new reading).
    /// </summary>
    public void RefreshOverview()
    {
        RaiseNetworkEvent(new EconomyOverviewRequestEvent());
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
