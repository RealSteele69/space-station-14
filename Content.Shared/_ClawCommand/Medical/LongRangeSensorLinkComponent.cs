namespace Content.Shared._ClawCommand.Medical;

/// <summary>
/// Marks a wireless device that belongs to the long-range crew sensor link: suit sensors, tracking implants,
/// crew monitoring servers and crew monitors.
/// A packet between two linked devices ignores the wireless network's map and range limits, so crew on
/// Lavaland, on ships or far out in space keep reporting to their station, and a crew monitor carried away
/// from the station keeps its feed.
/// The station check still applies: a linked device away from every station counts as belonging to the
/// station it was last on.
/// </summary>
[RegisterComponent]
public sealed partial class LongRangeSensorLinkComponent : Component
{
    /// <summary>
    /// The last station this device was on. Kept while the device is away from every station.
    /// </summary>
    [ViewVariables]
    public EntityUid? HomeStation;
}
