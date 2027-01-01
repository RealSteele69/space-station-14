// SPDX-License-Identifier: AGPL-3.0-or-later
// Shipyard console. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using Content.Shared.Access;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Radio;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

using Robust.Shared.ViewVariables;

namespace Content.Shared._ClawCommand.Shipyard.Components;

/// <summary>
/// A console that sells, buys back, saves and loads player ships. The ship deed goes on the ID card in its slot.
/// </summary>
[RegisterComponent, NetworkedComponent, Access(typeof(SharedShipyardSystem))]
public sealed partial class ShipyardConsoleComponent : Component
{
    public const string TargetIdCardSlotId = "ShipyardConsole-targetId";

    [DataField]
    public ItemSlot TargetIdSlot = new();

    [DataField]
    public SoundSpecifier ErrorSound = new SoundPathSpecifier("/Audio/Effects/Cargo/buzz_sigh.ogg");

    [DataField]
    public SoundSpecifier ConfirmSound = new SoundPathSpecifier("/Audio/Effects/Cargo/ping.ogg");

    /// <summary>
    /// Radio channel that announces ships arriving and leaving. Null keeps it quiet.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype>? ShipyardChannel = "Supply";

    /// <summary>
    /// A second channel told only that some ship was bought, without names. Used by shady shipyards.
    /// </summary>
    [DataField]
    public ProtoId<RadioChannelPrototype>? SecretShipyardChannel;

    /// <summary>
    /// Access levels added to the buyer's ID card.
    /// </summary>
    [DataField]
    public List<ProtoId<AccessLevelPrototype>> NewAccessLevels = new();

    /// <summary>
    /// Share of what was paid that selling a ship here pays back, less any part of the ship that's gone since.
    /// </summary>
    [DataField, ViewVariables(VVAccess.ReadOnly)]
    public float SellRate = 0.5f;

    /// <summary>
    /// Ships bought or loaded here dock only at docks with this priority tag on the console's grid.
    /// With no such dock free they arrive in open space nearby instead, so they never take
    /// arrivals, evac or cargo docks.
    /// </summary>
    [DataField]
    public string DockTag = "DockShipyard";

    /// <summary>
    /// Whether this console can save ships and load saved ships.
    /// </summary>
    [DataField]
    public bool AllowSaving = true;
}
