using Robust.Shared.Configuration;

namespace Content.Shared._ClawCommand.CCVar;

public sealed partial class ClawCCVars
{
    /// <summary>
    /// Whether cargo consoles may pay department money out as cash. Off: station money only buys things for the
    /// station and can't become personal money at the ATMs. Transfers between departments still work.
    /// </summary>
    public static readonly CVarDef<bool> CargoCashWithdrawalEnabled =
        CVarDef.Create("cargo.cash_withdrawal_enabled", false, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// Base value of one material a station may sell per round before its price starts halving. Each further
    /// quota of the same material sells for half as much as the one before.
    /// </summary>
    public static readonly CVarDef<float> CargoSaleSaturationQuota =
        CVarDef.Create("cargo.sale_saturation_quota", 5000f, CVar.SERVERONLY);

    /// <summary>
    /// Share of the normal price paid for goods that are neither mined material nor a bounty: loot, salvage,
    /// station equipment, printed items. 0 makes them worthless at the pallets.
    /// </summary>
    public static readonly CVarDef<float> CargoSaleOtherGoodsRate =
        CVarDef.Create("cargo.sale_other_goods_rate", 0f, CVar.SERVERONLY);

    /// <summary>
    /// Whether goods bought with station money (and stacks split from or merged with them) can't count toward a cargo
    /// bounty. Things found around the station always count.
    /// </summary>
    public static readonly CVarDef<bool> CargoBountyExcludeStationProperty =
        CVarDef.Create("cargo.bounty_exclude_station_property", true, CVar.SERVERONLY);

    /// <summary>
    /// Share of a pallet sale's value paid to the player who sells it, into their personal bank account, on top
    /// of the full value going to the station. Only sales that earn money pay it: bounties and mined material.
    /// </summary>
    public static readonly CVarDef<float> CargoSaleCommission =
        CVarDef.Create("cargo.sale_commission", 0.2f, CVar.SERVERONLY);

    /// <summary>
    /// Ore and materials that appear on a wreck, planet or expedition grid within this many seconds of the grid
    /// loading count as found there and sell like mined ore. Anything made there later doesn't.
    /// </summary>
    public static readonly CVarDef<float> CargoFoundMaterialWindowSeconds =
        CVarDef.Create("cargo.found_material_window_seconds", 180f, CVar.SERVERONLY);
}
