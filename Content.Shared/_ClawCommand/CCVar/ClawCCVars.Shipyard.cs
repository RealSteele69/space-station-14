using Robust.Shared.Configuration;

namespace Content.Shared._ClawCommand.CCVar;

public sealed partial class ClawCCVars
{
    /// <summary>
    /// Whether shipyard consoles sell, buy back, save and load player ships.
    /// </summary>
    public static readonly CVarDef<bool> ShipyardEnabled =
        CVarDef.Create("shipyard.enabled", true, CVar.SERVER | CVar.REPLICATED);

    /// <summary>
    /// How many saved ships one player can keep in storage.
    /// </summary>
    public static readonly CVarDef<int> ShipyardMaxSavedShips =
        CVarDef.Create("shipyard.max_saved_ships", 5, CVar.SERVERONLY);

    /// <summary>
    /// Bringing a saved ship back costs this fraction of what it was worth when saved.
    /// </summary>
    public static readonly CVarDef<float> ShipyardLoadCostFraction =
        CVarDef.Create("shipyard.load_cost_fraction", 0.01f, CVar.SERVERONLY);

    /// <summary>
    /// When the round ends, every owned ship still in the round is saved to its owner's storage,
    /// so it can be brought back next round.
    /// </summary>
    public static readonly CVarDef<bool> ShipyardAutoSaveRoundEnd =
        CVarDef.Create("shipyard.autosave_round_end", true, CVar.SERVERONLY);

    /// <summary>
    /// Saves past this size (bytes of YAML) are refused, so one giant grid can't fill the disk.
    /// </summary>
    public static readonly CVarDef<int> ShipyardMaxSaveBytes =
        CVarDef.Create("shipyard.max_save_bytes", 16 * 1024 * 1024, CVar.SERVERONLY);

    /// <summary>
    /// Registering a docked, unowned ship costs this fraction of its value...
    /// </summary>
    public static readonly CVarDef<float> ShipyardRegisterCostFraction =
        CVarDef.Create("shipyard.register_cost_fraction", 0.01f, CVar.SERVERONLY);

    /// <summary>
    /// ...but never less than this.
    /// </summary>
    public static readonly CVarDef<int> ShipyardRegisterMinCost =
        CVarDef.Create("shipyard.register_min_cost", 200, CVar.SERVERONLY);

    /// <summary>
    /// Ships bigger than this many tiles can't be registered (stations, huge wrecks).
    /// </summary>
    public static readonly CVarDef<int> ShipyardRegisterMaxTiles =
        CVarDef.Create("shipyard.register_max_tiles", 700, CVar.SERVERONLY);

    /// <summary>
    /// Total hours a player must have played before they can buy, register, store or load a ship. 0 turns it off.
    /// </summary>
    public static readonly CVarDef<float> ShipyardMinPlaytimeHours =
        CVarDef.Create("shipyard.min_playtime_hours", 3f, CVar.SERVERONLY);
}
