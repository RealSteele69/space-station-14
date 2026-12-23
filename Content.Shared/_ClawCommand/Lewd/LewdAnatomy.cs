// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Body;
using Content.Shared.Humanoid;

namespace Content.Shared._ClawCommand.Lewd;

/// <summary>
///     Reads a character's anatomy from their body markings. This fork has no lewd organs, so genital markings
///     are what decide which interactions and fluids a character gets.
/// </summary>
public static class LewdAnatomy
{
    /// <summary>
    ///     Whether any organ of the body carries a marking on <paramref name="layer"/>.
    ///     Null when the entity has no visual body at all (not a humanoid character).
    /// </summary>
    public static bool? HasMarkingOnLayer(IEntityManager entMan, EntityUid uid, HumanoidVisualLayers layer)
    {
        if (!entMan.HasComponent<VisualBodyComponent>(uid))
            return null;

        var filter = new HashSet<HumanoidVisualLayers> { layer };
        if (!entMan.System<SharedVisualBodySystem>().TryGatherMarkingsData(uid, filter, out _, out _, out var applied))
            return null;

        foreach (var layers in applied.Values)
        {
            if (layers.TryGetValue(layer, out var markings) && markings.Count > 0)
                return true;
        }

        return false;
    }

    public static bool? HasPenis(IEntityManager entMan, EntityUid uid)
        => HasMarkingOnLayer(entMan, uid, HumanoidVisualLayers.Penis);
}
