// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Bank;
using Content.Server.Popups;
using Content.Server.Cargo.Systems;
using Content.Server.Station.Systems;
using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Database;
using Content.Shared.GameTicking;
using Content.Shared.Materials;
using Content.Server.Administration.Logs;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Economy;

/// <summary>
/// What cargo pallets pay. Only work earns money:
/// <list type="bullet">
/// <item>completed bounties pay their reward;</item>
/// <item>mined material (ore and what was refined from it) pays its material price, but each material's price
/// halves for every quota of it a station has already sold this round;</item>
/// <item>everything else (round-start stock, loot, station parts, printed items, cargo orders) pays the
/// <see cref="ClawCCVars.CargoSaleOtherGoodsRate"/> share of its price, nothing by default.</item>
/// </list>
/// The full value goes to the station. The player who sells it also gets a commission on top, paid into their
/// personal bank account: the only way station work turns into personal money.
/// </summary>
public sealed partial class CargoSaleValueSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private CargoSystem _cargo = default!;
    [Dependency] private PricingSystem _pricing = default!;
    [Dependency] private ServerStationSystem _station = default!;
    [Dependency] private MaterialProvenanceSystem _provenance = default!;
    [Dependency] private BankSystem _bank = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// Base value of each material each station has sold this round.
    /// </summary>
    private readonly Dictionary<EntityUid, Dictionary<ProtoId<MaterialPrototype>, double>> _sold = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<RoundRestartCleanupEvent>(_ => _sold.Clear());
        SubscribeLocalEvent<EntitySoldEvent>(OnSold);
    }

    /// <summary>
    /// A running appraisal of one pallet sale: it remembers what earlier goods in the same sale already sold,
    /// so the saturation applies across the whole load in any order.
    /// </summary>
    public sealed class Appraisal(EntityUid? station, Dictionary<ProtoId<MaterialPrototype>, double> sold)
    {
        public readonly EntityUid? Station = station;
        public readonly Dictionary<ProtoId<MaterialPrototype>, double> Sold = sold;
    }

    public Appraisal BeginAppraisal(EntityUid gridUid)
    {
        var station = _station.GetOwningStation(gridUid) ?? gridUid;
        var sold = _sold.TryGetValue(station, out var committed)
            ? new Dictionary<ProtoId<MaterialPrototype>, double>(committed)
            : new Dictionary<ProtoId<MaterialPrototype>, double>();

        return new Appraisal(station, sold);
    }

    /// <summary>
    /// What a pallet pays for this entity and everything inside it.
    /// </summary>
    public double GetSaleValue(EntityUid uid, Appraisal appraisal)
    {
        // A completed bounty crate pays its reward and nothing else.
        if (_cargo.IsBountyComplete(uid, out _))
            return _pricing.GetPrice(uid);

        var materials = new Dictionary<ProtoId<MaterialPrototype>, double>();
        CollectEarnedMaterial(uid, materials);

        var quota = _cfg.GetCVar(ClawCCVars.CargoSaleSaturationQuota);
        double value = 0;
        double baseTotal = 0;
        foreach (var (material, baseValue) in materials)
        {
            var before = appraisal.Sold.GetValueOrDefault(material);
            value += Saturated(before, baseValue, quota);
            appraisal.Sold[material] = before + baseValue;
            baseTotal += baseValue;
        }

        // Things spawned in by hand are never worth anything, whatever the rate.
        var otherRate = _cfg.GetCVar(ClawCCVars.CargoSaleOtherGoodsRate);
        if (otherRate > 0)
            value += otherRate * Math.Max(0, _pricing.GetPrice(uid) - baseTotal - SpawnedByHandPrice(uid));

        return value;
    }

    /// <summary>
    /// What the things spawned in by hand in an entity (itself, or what it holds) are priced at, taken off its sale.
    /// </summary>
    private double SpawnedByHandPrice(EntityUid uid)
    {
        if (_provenance.IsAdminSpawned(uid))
            return _pricing.GetPrice(uid);

        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return 0;

        double total = 0;
        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                total += SpawnedByHandPrice(contained);
            }
        }

        return total;
    }

    /// <summary>
    /// The value of selling <paramref name="amount"/> after <paramref name="before"/> was already sold, when
    /// the price halves for every <paramref name="quota"/> sold: the integral of 2^(-x/quota).
    /// </summary>
    public static double Saturated(double before, double amount, double quota)
    {
        if (amount <= 0)
            return 0;

        if (quota <= 0)
            return amount;

        var k = Math.Log(2) / quota;
        return (Math.Exp(-k * before) - Math.Exp(-k * (before + amount))) / k;
    }

    /// <summary>
    /// Base sale value of the earned material in an entity and everything it contains, by material.
    /// </summary>
    private void CollectEarnedMaterial(EntityUid uid, Dictionary<ProtoId<MaterialPrototype>, double> materials)
    {
        var earned = _provenance.GetEarned(uid);
        if (earned > 0 && TryComp<PhysicalCompositionComponent>(uid, out var composition))
        {
            foreach (var (material, volume) in composition.MaterialComposition)
            {
                if (!_proto.TryIndex(material, out var proto) || proto.Price <= 0)
                    continue;

                materials[material] = materials.GetValueOrDefault(material) + (double) volume * earned * proto.Price;
            }
        }

        if (!TryComp<ContainerManagerComponent>(uid, out var manager))
            return;

        foreach (var container in manager.Containers.Values)
        {
            foreach (var contained in container.ContainedEntities)
            {
                CollectEarnedMaterial(contained, materials);
            }
        }
    }

    /// <summary>
    /// Pays the seller their commission on a sale worth <paramref name="saleValue"/> to the station.
    /// </summary>
    public void PayCommission(EntityUid seller, EntityUid console, double saleValue)
    {
        var rate = Math.Clamp(_cfg.GetCVar(ClawCCVars.CargoSaleCommission), 0f, 1f);
        var commission = (int) Math.Floor(saleValue * rate);
        if (commission <= 0)
            return;

        // Paid in cash, in neat bills, right where the sale was made.
        var bills = CountBills(commission);
        SpawnBills(seller, console, bills);

        // Their own earnings: it may go straight into their account without using up the per-round limit.
        _bank.GrantDepositAllowance(seller, commission);

        _popup.PopupEntity(Loc.GetString("cargo-sale-commission-paid",
            ("amount", Shared._ClawCommand.Bank.SharedBankSystem.ToSpesoString(commission))), seller, seller);
        _adminLog.Add(LogType.Bank, LogImpact.Low,
            $"{ToPrettyString(seller):actor} was paid a {commission} cash commission for a {saleValue:0} sale at {ToPrettyString(console)}");
    }

    /// <summary>
    /// The bills a commission is paid in, biggest first: 2,350 is two 1,000s, three 100s and five 10s.
    /// </summary>
    private static readonly (string Proto, int Value)[] BillTypes =
    {
        ("SpaceCash10000", 10000),
        ("SpaceCash1000", 1000),
        ("SpaceCash100", 100),
        ("SpaceCash10", 10),
        ("SpaceCash", 1),
    };

    public static List<(string Proto, int Count)> CountBills(int amount)
    {
        var bills = new List<(string Proto, int Count)>();
        foreach (var (proto, value) in BillTypes)
        {
            var count = amount / value;
            if (count <= 0)
                continue;

            bills.Add((proto, count));
            amount -= count * value;
        }

        return bills;
    }

    /// <summary>
    /// Lays the bills out in tidy rows, one row per kind of bill, on the floor in front of the console on the
    /// seller's side.
    /// </summary>
    private void SpawnBills(EntityUid seller, EntityUid console, List<(string Proto, int Count)> bills)
    {
        const float spacing = 0.22f;
        const int perRow = 6;

        var consolePos = _transform.GetWorldPosition(console);
        var toSeller = _transform.GetWorldPosition(seller) - consolePos;
        var origin = toSeller.LengthSquared() < 0.01f
            ? consolePos + new System.Numerics.Vector2(0f, -0.9f)
            : consolePos + System.Numerics.Vector2.Normalize(toSeller) * MathF.Min(toSeller.Length(), 0.9f);

        var mapId = Transform(console).MapID;
        var row = 0;
        foreach (var (proto, count) in bills)
        {
            for (var i = 0; i < count; i++)
            {
                var column = i % perRow;
                var rowsHere = i / perRow;
                var inRow = Math.Min(perRow, count - rowsHere * perRow);
                var x = (column - (inRow - 1) / 2f) * spacing;
                var y = -(row + rowsHere) * spacing;
                var coordinates = _transform.ToCoordinates(new MapCoordinates(origin + new System.Numerics.Vector2(x, y), mapId));
                Spawn(proto, coordinates);
            }

            row += (count + perRow - 1) / perRow;
        }
    }

    private void OnSold(ref EntitySoldEvent args)
    {
        if (!_sold.TryGetValue(args.Station, out var sold))
        {
            sold = new Dictionary<ProtoId<MaterialPrototype>, double>();
            _sold[args.Station] = sold;
        }

        var materials = new Dictionary<ProtoId<MaterialPrototype>, double>();
        foreach (var uid in args.Sold)
        {
            if (_cargo.IsBountyComplete(uid, out _))
                continue;

            CollectEarnedMaterial(uid, materials);
        }

        foreach (var (material, baseValue) in materials)
        {
            sold[material] = sold.GetValueOrDefault(material) + baseValue;
            _adminLog.Add(LogType.Action, LogImpact.Low,
                $"Station {ToPrettyString(args.Station)} sold mined {material} worth {baseValue:0} base; {sold[material]:0} this round");
        }
    }
}
