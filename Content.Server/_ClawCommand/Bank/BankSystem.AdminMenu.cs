// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server._ClawCommand.ShipSaves;
using Content.Server._ClawCommand.Shipyard;
using Content.Server.Administration.Managers;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Robust.Shared.Prototypes;
using Content.Shared.Administration;
using Robust.Shared.Enums;
using Robust.Shared.Map.Components;
using Robust.Shared.Player;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// The Economy tab of the admin menu: staff see the ATM deposit requests waiting for them (the same ones the
/// bankrequests, bankapprove and bankdeny commands work on) and decide on them from there, and every player's bank
/// balance and ships. Only admins get any of it.
/// </summary>
public sealed partial class BankSystem
{
    [Dependency] private IAdminManager _admins = default!;

    /// <summary>
    /// Admins who opened the tab, kept up to date as requests come and go.
    /// </summary>
    private readonly HashSet<ICommonSession> _requestWatchers = new();

    private void InitializeAdminMenu()
    {
        SubscribeNetworkEvent<BankRequestsRefreshEvent>(OnRequestsRefresh);
        SubscribeNetworkEvent<BankRequestDecisionEvent>(OnRequestDecision);
        SubscribeNetworkEvent<EconomyOverviewRequestEvent>(OnOverviewRequest);
    }

    private bool IsStaff(ICommonSession session)
    {
        return _admins.HasAdminFlag(session, AdminFlags.Admin);
    }

    private void OnRequestsRefresh(BankRequestsRefreshEvent ev, EntitySessionEventArgs args)
    {
        if (!IsStaff(args.SenderSession))
            return;

        _requestWatchers.Add(args.SenderSession);
        SendRequests(args.SenderSession);
    }

    private void OnRequestDecision(BankRequestDecisionEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!IsStaff(session))
            return;

        var note = CleanReason(ev.Note);
        if (!TryResolveDepositRequest(ev.Id, ev.Approve, session.Name, note.Length == 0 ? null : note, out _))
        {
            // Somebody else got there first: just show the current list.
            SendRequests(session);
        }
    }

    /// <summary>
    /// Sends the current list to every admin who has the tab open. Called whenever it changes.
    /// </summary>
    public void SendRequestsToWatchers()
    {
        _requestWatchers.RemoveWhere(s => s.Status == SessionStatus.Disconnected || !IsStaff(s));
        foreach (var session in _requestWatchers)
        {
            SendRequests(session);
        }
    }

    private void SendRequests(ICommonSession session)
    {
        var now = DateTime.UtcNow;
        var pending = _requests.Values
            .OrderBy(r => r.Id)
            .Select(r => new BankRequestInfo(
                r.Id, r.UserName, r.CharacterName, r.Amount, r.DepositedSoFar, r.Where, r.Reason, r.RoundId,
                (int) Math.Clamp((now - r.RequestedAt).TotalSeconds, 0, int.MaxValue)))
            .ToList();

        var unspent = UnspentDepositApprovals
            .OrderBy(r => r.Id)
            .Select(r => new BankApprovalInfo(r.Id, r.UserName, r.CharacterName, r.Remaining, r.Amount, r.Reason, r.RoundId))
            .ToList();

        RaiseNetworkEvent(new BankRequestsEvent(pending, unspent), session.Channel);
    }

    #region Players and ships

    /// <summary>
    /// What the shipyard pays back of a ship's price at most (undamaged), as the panel estimates resale.
    /// </summary>
    private const float OverviewResaleRate = 0.5f;

    private async void OnOverviewRequest(EconomyOverviewRequestEvent ev, EntitySessionEventArgs args)
    {
        var session = args.SenderSession;
        if (!IsStaff(session))
            return;

        var rows = new Dictionary<Guid, EconomyPlayerInfo>();
        EconomyPlayerInfo Row(Guid id)
        {
            if (!rows.TryGetValue(id, out var row))
            {
                row = new EconomyPlayerInfo { UserId = id, Name = id.ToString() };
                rows[id] = row;
            }

            return row;
        }

        var models = new ModelNames(ProtoMan);
        void AddShip(Guid owner, string name, string? vesselId, int value, int resale, DateTime? savedAt, int paid)
        {
            var row = Row(owner);
            row.Ships++;
            row.ShipValue += Math.Max(0, value);
            row.Resale += Math.Max(0, resale);
            var model = models.Resolve(vesselId, name, out var guessed);

            // Why there is no resale, when there isn't: nothing is paid for a ship that was free, registered, or
            // saved before prices were kept. Only the last one is worth a second look.
            var kind = paid > 0 ? EconomyShipPrice.Paid
                : vesselId == ShuttleDeedComponent.CustomBuildVessel ? EconomyShipPrice.Registered
                : vesselId != null ? EconomyShipPrice.Free
                : EconomyShipPrice.Unrecorded;

            row.ShipList.Add(new EconomyShipInfo
            {
                Name = name,
                Model = model,
                ModelGuessed = guessed,
                Live = savedAt == null,
                Value = Math.Max(0, value),
                Resale = Math.Max(0, resale),
                SavedAt = savedAt,
                PriceKind = kind,
                ListPrice = kind == EconomyShipPrice.Unrecorded ? models.ListPrice(name) : 0,
            });
        }

        // Saved ships, for everyone who has any.
        var storage = EntityManager.System<ShipStorageSystem>();
        foreach (var user in storage.UsersWithSaves())
        {
            foreach (var record in storage.List(user))
            {
                AddShip(user.UserId, record.Name, record.VesselId, record.Value,
                    (int) (record.PurchasePrice * OverviewResaleRate), record.SavedAt, record.PurchasePrice);
            }
        }

        // Ships out in the round right now.
        var shipyard = EntityManager.System<ShipyardSystem>();
        var query = EntityQueryEnumerator<ShuttleDeedComponent, MapGridComponent>();
        while (query.MoveNext(out var ship, out var deed, out _))
        {
            if (deed.OwnerUserId is not { } owner)
                continue;

            // What the Sell button would pay right now: half of what was paid, less any structure lost since.
            var resale = 0;
            var paid = deed.PurchasedWithVoucher ? 0 : Math.Max(0, deed.PurchasePrice);
            if (paid > 0)
            {
                var intact = deed.PurchaseHullValue > 0
                    ? Math.Clamp(shipyard.AppraiseHull(ship) / (double) deed.PurchaseHullValue, 0, 1)
                    : 1;
                resale = (int) Math.Round(paid * OverviewResaleRate * intact);
            }

            AddShip(owner, ShipyardSystem.GetFullName(deed), deed.VesselId,
                shipyard.AppraiseShip(ship, forSale: false), resale, null, paid);
        }

        // Balances and names from the database, then the live balances of whoever is online.
        var accounts = await _db.GetBankOverviewAsync(rows.Keys.ToList());
        foreach (var (id, name, balance, lastSeen) in accounts)
        {
            var row = Row(id);
            row.Name = name;
            row.Balance = balance;
            row.LastSeen = lastSeen;
        }

        foreach (var player in _players.Sessions)
        {
            if (!rows.ContainsKey(player.UserId.UserId) && !_balances.ContainsKey(player.UserId))
                continue;

            var row = Row(player.UserId.UserId);
            row.Online = true;
            row.Name = player.Name;
            if (player.AttachedEntity is { } body && !TerminatingOrDeleted(body))
                row.Character = Name(body);

            if (_balances.TryGetValue(player.UserId, out var live))
                row.Balance = live;
        }

        foreach (var row in rows.Values)
        {
            row.ShipList.Sort((a, b) => a.Resale != b.Resale ? b.Resale.CompareTo(a.Resale) : b.Value.CompareTo(a.Value));
        }

        if (session.Status != SessionStatus.Disconnected)
            RaiseNetworkEvent(new EconomyOverviewEvent(rows.Values.ToList()), session.Channel);
    }

    /// <summary>
    /// Turns a ship's recorded model into a name for the panel. Ships from before models were recorded are matched
    /// by name: a bought ship starts out named after its model ("Pioneer KD-428").
    /// </summary>
    private sealed class ModelNames
    {
        private readonly Dictionary<string, string> _byId = new();
        private readonly Dictionary<string, string> _byName = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, int> _priceByName = new(StringComparer.OrdinalIgnoreCase);

        public ModelNames(IPrototypeManager protos)
        {
            foreach (var vessel in protos.EnumeratePrototypes<VesselPrototype>())
            {
                if (vessel.Abstract || string.IsNullOrWhiteSpace(vessel.Name))
                    continue;

                _byId[vessel.ID] = vessel.Name;
                _byName.TryAdd(vessel.Name, vessel.Name);
                _priceByName.TryAdd(vessel.Name, vessel.Price);
            }
        }

        /// <summary>
        /// What the model a ship's name points at is listed at, or 0 when it points at none.
        /// </summary>
        public int ListPrice(string shipName)
        {
            return _priceByName.TryGetValue(ShipyardSystem.SplitName(shipName).Name, out var price) ? Math.Max(0, price) : 0;
        }

        public string Resolve(string? vesselId, string shipName, out bool guessed)
        {
            guessed = false;
            if (vesselId == ShuttleDeedComponent.CustomBuildVessel)
                return Robust.Shared.Localization.Loc.GetString("economy-panel-model-custom");

            if (vesselId != null && _byId.TryGetValue(vesselId, out var known))
                return known;

            if (_byName.TryGetValue(ShipyardSystem.SplitName(shipName).Name, out var matched))
            {
                guessed = true;
                return matched;
            }

            return Robust.Shared.Localization.Loc.GetString("economy-panel-model-unknown");
        }
    }

    #endregion
}
