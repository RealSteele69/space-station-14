// SPDX-License-Identifier: AGPL-3.0-or-later
// Shipyard consoles. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using System.Linq;
using Content.Server._ClawCommand.Bank;
using Content.Server.Popups;
using Content.Server.Radio.EntitySystems;
using Content.Shared._ClawCommand.Shipyard;
using Content.Shared._ClawCommand.Shipyard.Components;
using Content.Shared._ClawCommand.Shipyard.Prototypes;
using Content.Shared.Access;
using Content.Shared.Access.Components;
using Content.Shared.Access.Systems;
using Content.Shared.Ghost.Components;
using Content.Shared.Mind.Components;
using Content.Shared.Mind;
using Content.Shared.UserInterface;
using Robust.Server.GameObjects;
using Robust.Server.Player;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Shipyard;

public sealed partial class ShipyardSystem
{
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedAccessSystem _access = default!;
    [Dependency] private AccessReaderSystem _accessReader = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;
    [Dependency] private RadioSystem _radio = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private SharedMindSystem _mind = default!;

    private void InitializeConsoles()
    {
        SubscribeLocalEvent<ShipyardConsoleComponent, BoundUIOpenedEvent>(OnConsoleUIOpened);
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsolePurchaseMessage>(OnPurchaseMessage);
        SubscribeLocalEvent<ShipyardConsoleComponent, ShipyardConsoleSellMessage>(OnSellMessage);
        SubscribeLocalEvent<ShipyardConsoleComponent, EntInsertedIntoContainerMessage>((uid, comp, args) => OnItemSlotChanged((uid, comp), args));
        SubscribeLocalEvent<ShipyardConsoleComponent, EntRemovedFromContainerMessage>((uid, comp, args) => OnItemSlotChanged((uid, comp), args));
    }

    #region Purchase

    private void OnPurchaseMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsolePurchaseMessage args)
    {
        var player = args.Actor;
        if (!_enabled || !TryConsumeActionDelay(player))
            return;

        if (!CheckPlaytime(console, player))
            return;

        if (console.Comp.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId)
        {
            Deny(console, player, "shipyard-console-no-idcard");
            return;
        }

        TryComp<IdCardComponent>(targetId, out var idCard);
        TryComp<ShipyardVoucherComponent>(targetId, out var voucher);
        if (idCard == null && voucher == null)
        {
            Deny(console, player, "shipyard-console-no-idcard");
            return;
        }

        if (HasComp<ShuttleDeedComponent>(targetId))
        {
            Deny(console, player, "shipyard-console-already-deeded");
            return;
        }

        if (!_accessReader.IsAllowed(player, console))
        {
            Deny(console, player, "shipyard-console-permission-denied");
            return;
        }

        var key = (ShipyardConsoleUiKey) args.UiKey;
        if (!_proto.TryIndex<VesselPrototype>(args.Vessel, out var vessel)
            || vessel.Price <= 0
            || !GetAvailableShuttles(console, key, targetId).Available.Contains(vessel.ID))
        {
            Deny(console, player, "shipyard-console-invalid-vessel");
            return;
        }

        if (Transform(console).GridUid is not { } consoleGrid)
            return;

        var usedVoucher = false;
        if (voucher != null)
        {
            if (voucher.RedemptionsLeft == 0 || voucher.ConsoleType != key)
            {
                Deny(console, player, voucher.RedemptionsLeft == 0
                    ? "shipyard-console-no-voucher-redemptions"
                    : "shipyard-console-invalid-voucher-type");
                return;
            }

            usedVoucher = true;
        }
        else if (!_bank.TryGetBalance(player, out var balance) || balance < vessel.Price)
        {
            Deny(console, player, "shipyard-console-insufficient-funds", ("cost", ToSpeso(vessel.Price)));
            return;
        }

        if (!TryStartShipOperation(console, player))
            return;

        // Build the ship before taking the money, so a failed load costs nothing.
        if (!TryAddShuttle(vessel.ShuttlePath, out var shipUid))
        {
            Log.Error($"Could not load the vessel {vessel.ID} from {vessel.ShuttlePath}.");
            Deny(console, player, "shipyard-console-load-failed");
            return;
        }

        var ship = shipUid.Value;
        if (usedVoucher)
        {
            voucher!.RedemptionsLeft--;
        }
        else if (!_bank.TryBankWithdraw(player, vessel.Price))
        {
            QueueDel(ship);
            Deny(console, player, "shipyard-console-insufficient-funds", ("cost", ToSpeso(vessel.Price)));
            return;
        }

        var suffix = MakeSuffix();
        var fullName = string.IsNullOrEmpty(suffix) ? vessel.Name : $"{vessel.Name} {suffix}";
        PrepareShipGrid(ship, fullName);
        EntityManager.AddComponents(ship, vessel.AddComponents);

        // Player ships are civilian: no armament, no armour above reinforced walls, nothing restricted aboard.
        _restrictions.EnforceAll(ship);
        // Stock that came with the ship was bought, not found.
        _provenance.ClearEarned(ship);

        if (console.Comp.NewAccessLevels.Count > 0 && TryComp<AccessComponent>(targetId, out var access))
        {
            var tags = access.Tags.ToList();
            tags.AddRange(console.Comp.NewAccessLevels.Where(level => !tags.Contains(level)));
            _access.TrySetTags(targetId, tags, access);
        }

        var (owner, ownerSlot) = GetOwner(player);
        var ownerName = Name(player).Trim();
        if (!TryDeliverShip(ship, consoleGrid, console.Comp.DockTag, Transform(console).Coordinates))
        {
            // Nowhere to put it: undo the sale.
            QueueDel(ship);
            if (usedVoucher)
                voucher!.RedemptionsLeft++;
            else
                _bank.TryBankDeposit(player, vessel.Price);

            Deny(console, player, "shipyard-console-load-failed");
            return;
        }

        var paid = usedVoucher ? 0 : vessel.Price;
        var hull = AppraiseHull(ship);
        AssignDeed(targetId, ship, vessel.Name, suffix, ownerName, owner, ownerSlot, usedVoucher, paid, hull, vessel.ID);
        AssignDeed(ship, ship, vessel.Name, suffix, ownerName, owner, ownerSlot, usedVoucher, paid, hull, vessel.ID);
        SnapshotForRepair(ship);
        GiveShipPinpointer(player, ship, fullName);

        Announce(console, "shipyard-console-docking", ("owner", ownerName), ("vessel", fullName));
        _audio.PlayEntity(console.Comp.ConfirmSound, player, console);
        LogShipyard(player, usedVoucher
            ? $"bought {ToPrettyString(ship)} ({vessel.ID}) with a voucher ({ToPrettyString(targetId)}) at {ToPrettyString(console)}"
            : $"bought {ToPrettyString(ship)} ({vessel.ID}) for {vessel.Price} at {ToPrettyString(console)}");

        if (voucher is { RedemptionsLeft: 0, DestroyOnEmpty: true })
            QueueDel(targetId);

        RefreshState(console, player);
    }

    #endregion

    #region Sale

    private void OnSellMessage(Entity<ShipyardConsoleComponent> console, ref ShipyardConsoleSellMessage args)
    {
        var player = args.Actor;
        if (!_enabled || !TryConsumeActionDelay(player))
            return;

        if (console.Comp.TargetIdSlot.ContainerSlot?.ContainedEntity is not { Valid: true } targetId
            || !TryComp<ShuttleDeedComponent>(targetId, out var deed))
        {
            Deny(console, player, "shipyard-console-no-deed");
            return;
        }

        if (!TryGetDeedShip(deed, out var shipUid))
        {
            RemComp<ShuttleDeedComponent>(targetId);
            Deny(console, player, "shipyard-console-no-ship-found");
            RefreshState(console, player);
            return;
        }

        var ship = shipUid.Value;
        if (!IsOwner(deed, player))
        {
            Deny(console, player, "shipyard-console-sale-not-owner");
            return;
        }

        if (!IsDockedToConsoleGrid(ship, console))
        {
            Deny(console, player, "shipyard-console-sale-not-docked");
            return;
        }

        if (FindSomeoneAboard(ship) is { } someone)
        {
            Deny(console, player, "shipyard-console-sale-organic-aboard", ("name", someone));
            return;
        }

        if (FindSaleBlocker(ship, (ShipyardConsoleUiKey) args.UiKey) is { } reason)
        {
            Deny(console, player, reason);
            return;
        }

        if (!TryStartShipOperation(console, player))
            return;

        var fullName = GetFullName(deed);
        var ownerName = deed.ShuttleOwner ?? string.Empty;
        var noResale = deed.PurchasedWithVoucher;

        // Keep-on-sale items land on the console.
        MovePreservedItems(ship, console);
        var payout = noResale ? 0 : SalePayout(console.Comp, deed, AppraiseHull(ship));

        QueueDel(ship);
        RemComp<ShuttleDeedComponent>(targetId);

        if (payout > 0)
            _bank.TryBankDeposit(player, payout);

        Announce(console, "shipyard-console-leaving", ("owner", ownerName), ("vessel", fullName), ("player", Name(player)));
        _audio.PlayEntity(console.Comp.ConfirmSound, player, console);
        LogShipyard(player, $"sold {fullName} ({ToPrettyString(ship)}) for {payout} at {ToPrettyString(console)}");

        RefreshState(console, player);
    }

    private bool IsDockedToConsoleGrid(EntityUid ship, EntityUid console)
    {
        if (Transform(console).GridUid is not { } consoleGrid)
            return false;

        foreach (var dock in _docking.GetDocks(ship))
        {
            if (dock.Comp.DockedWith is { } other && Transform(other).GridUid == consoleGrid)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The name of anyone aboard who isn't a ghost and is still playing or could come back.
    /// Selling or saving the ship would delete them.
    /// </summary>
    public string? FindSomeoneAboard(EntityUid ship, EntityUid? except = null)
    {
        var query = EntityQueryEnumerator<MindContainerComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var mindContainer, out var xform))
        {
            if (xform.GridUid != ship || !mindContainer.HasMind || HasComp<GhostComponent>(uid) || uid == except)
                continue;

            if (!_mind.TryGetMind(uid, out _, out var mind))
                continue;

            if (mind.UserId is { } user && _players.ValidSessionId(user) || !_mind.IsCharacterDeadPhysically(mind))
                return Name(uid);
        }

        return null;
    }

    /// <summary>
    /// Whether any cash is on the ship, loose or inside anything.
    /// </summary>
    public bool HasCashAboard(EntityUid ship)
    {
        var query = EntityQueryEnumerator<Shared.Cargo.Components.CashComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            if (xform.GridUid == ship)
                return true;
        }

        return false;
    }

    private string? FindSaleBlocker(EntityUid ship, ShipyardConsoleUiKey key)
    {
        var query = EntityQueryEnumerator<ShipyardSellConditionComponent, TransformComponent>();
        while (query.MoveNext(out _, out var condition, out var xform))
        {
            if (xform.GridUid == ship && condition.BlockSale && !condition.AllowedShipyardTypes.Contains(key))
                return condition.Reason ?? "shipyard-console-fallback-prevent-sale";
        }

        return null;
    }

    private void MovePreservedItems(EntityUid ship, EntityUid console)
    {
        var keep = new List<EntityUid>();
        var query = EntityQueryEnumerator<ShipyardSellConditionComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var condition, out var xform))
        {
            if (condition.PreserveOnSale && xform.GridUid == ship)
                keep.Add(uid);
        }

        var target = Transform(console).Coordinates;
        foreach (var uid in keep)
        {
            _transform.SetCoordinates(uid, target);
            _transform.AttachToGridOrMap(uid);
        }
    }

    #endregion

    #region Console state

    private void OnConsoleUIOpened(Entity<ShipyardConsoleComponent> console, ref BoundUIOpenedEvent args)
    {
        RefreshState(console, args.Actor);
    }

    private void OnItemSlotChanged(Entity<ShipyardConsoleComponent> console, ContainerModifiedMessage args)
    {
        if (args.Container.ID != console.Comp.TargetIdSlot.ID)
            return;

        if (!TryComp<ActivatableUIComponent>(console, out var uiComp) || uiComp.Key is null)
            return;

        foreach (var actor in _ui.GetActors(console.Owner, uiComp.Key))
        {
            RefreshState(console, actor);
        }
    }

    public (List<string> Available, List<string> Unavailable) GetAvailableShuttles(
        EntityUid console,
        ShipyardConsoleUiKey key,
        EntityUid? targetId)
    {
        var available = new List<string>();
        var unavailable = new List<string>();

        TryComp<ShipyardListingComponent>(console, out var listing);

        IReadOnlyCollection<ProtoId<AccessLevelPrototype>> tags;
        IReadOnlyCollection<ProtoId<AccessGroupPrototype>> groups;
        var baseAccess = true;
        if (TryComp<ShipyardVoucherComponent>(targetId, out var voucher))
        {
            tags = voucher.Access;
            groups = voucher.AccessGroups;
            baseAccess = voucher.ConsoleType == key;
        }
        else if (TryComp<AccessComponent>(targetId, out var access))
        {
            tags = access.Tags;
            groups = access.Groups;
        }
        else
        {
            tags = Array.Empty<ProtoId<AccessLevelPrototype>>();
            groups = Array.Empty<ProtoId<AccessGroupPrototype>>();
        }

        foreach (var vessel in _proto.EnumeratePrototypes<VesselPrototype>())
        {
            var listed = listing?.Shuttles.Contains(vessel.ID) == true
                         || key != ShipyardConsoleUiKey.Custom && vessel.Group == key;
            if (!listed)
                continue;

            var hasAccess = baseAccess;
            if (hasAccess && vessel.Access is { } needed)
            {
                hasAccess = tags.Contains(needed)
                            || groups.Any(g => _proto.TryIndex(g, out var group) && group.Tags.Contains(needed));
            }

            (hasAccess ? available : unavailable).Add(vessel.ID);
        }

        return (available, unavailable);
    }

    /// <summary>
    /// Sends the console's state as seen by <paramref name="actor"/>: their balance and their saved ships.
    /// </summary>
    public void RefreshState(Entity<ShipyardConsoleComponent> console, EntityUid actor)
    {
        if (!TryComp<ActivatableUIComponent>(console, out var uiComp) || uiComp.Key is not ShipyardConsoleUiKey key)
            return;

        var targetId = console.Comp.TargetIdSlot.ContainerSlot?.ContainedEntity;

        string? deedTitle = null;
        var sellValue = 0;
        var canSave = false;
        if (TryComp<ShuttleDeedComponent>(targetId, out var deed))
        {
            if (!TryGetDeedShip(deed, out var ship))
            {
                // The ship is gone: the deed is worthless paper now.
                RemComp<ShuttleDeedComponent>(targetId.Value);
            }
            else
            {
                deedTitle = GetFullName(deed);
                sellValue = deed.PurchasedWithVoucher
                    ? 0
                    : SalePayout(console.Comp, deed, AppraiseHull(ship.Value));
                canSave = console.Comp.AllowSaving && IsOwner(deed, actor);
            }
        }

        var hasAccount = _bank.TryGetBalance(actor, out var balance);
        var (available, unavailable) = GetAvailableShuttles(console, key, targetId);
        var saved = console.Comp.AllowSaving ? ListSavedShips(actor) : new List<SavedShipInfo>();

        var state = new ShipyardConsoleInterfaceState(
            balance,
            hasAccount,
            deedTitle,
            sellValue,
            targetId != null,
            (byte) key,
            available,
            unavailable,
            HasComp<ShipyardVoucherComponent>(targetId),
            console.Comp.SellRate,
            console.Comp.AllowSaving,
            canSave,
            saved,
            MaxSavedShips,
            console.Comp.AllowSaving ? ListRegistrableShips(console) : new List<RegistrableShipInfo>());

        _ui.SetUiState(console.Owner, key, state);
    }

    #endregion

    #region Helpers

    /// <summary>
    /// The player behind an entity, and the character slot their bank account belongs to.
    /// </summary>
    private (NetUserId? User, int Slot) GetOwner(EntityUid player)
    {
        NetUserId? user = null;
        if (_mind.TryGetMind(player, out _, out var mind))
            user = mind.UserId;

        var slot = TryComp<Shared._ClawCommand.Bank.Components.BankAccountComponent>(player, out var account)
            ? account.Slot
            : -1;

        return (user, slot);
    }

    /// <summary>
    /// Appraised value times the sell rate, but never more than what was paid times the sell rate.
    /// </summary>
    /// <summary>
    /// What selling this ship at this console would pay its owner right now.
    /// </summary>
    public int GetSalePayout(Entity<ShipyardConsoleComponent> console, ShuttleDeedComponent deed, EntityUid ship)
    {
        return SalePayout(console.Comp, deed, AppraiseHull(ship));
    }

    /// <summary>
    /// The console's share (half, at the shipyard) of what was paid, less whatever share of the ship's structure is
    /// gone since. Ships nobody paid for (free, registered) sell for nothing.
    /// </summary>
    private static int SalePayout(ShipyardConsoleComponent console, ShuttleDeedComponent deed, int hullNow)
    {
        if (deed.PurchasedWithVoucher || deed.PurchasePrice <= 0)
            return 0;

        var rate = Math.Clamp(console.SellRate, 0f, 1f);
        var intact = deed.PurchaseHullValue > 0 ? Math.Clamp(hullNow / (double) deed.PurchaseHullValue, 0, 1) : 1;
        return (int) Math.Round(deed.PurchasePrice * rate * intact);
    }

    private bool IsOwner(ShuttleDeedComponent deed, EntityUid actor)
    {
        var (user, _) = GetOwner(actor);
        return user != null && deed.OwnerUserId == user.Value.UserId;
    }

    private void Deny(EntityUid console, EntityUid player, string message, params (string, object)[] args)
    {
        _popup.PopupEntity(Loc.GetString(message, args), player, player);
        if (TryComp<ShipyardConsoleComponent>(console, out var comp))
            _audio.PlayEntity(comp.ErrorSound, player, console);
    }

    private void Announce(Entity<ShipyardConsoleComponent> console, string message, params (string, object)[] args)
    {
        if (console.Comp.ShipyardChannel is { } channel && _proto.HasIndex(channel))
            _radio.SendRadioMessage(console, Loc.GetString(message, args), channel, console);

        if (console.Comp.SecretShipyardChannel is { } secret && _proto.HasIndex(secret))
            _radio.SendRadioMessage(console, Loc.GetString(message + "-secret"), secret, console);
    }

    private static string ToSpeso(int amount) => Shared._ClawCommand.Bank.SharedBankSystem.ToSpesoString(amount);

    #endregion
}
