// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Shared._ClawCommand.Intimacy;
using Content.Shared.Humanoid;
using Content.Shared.Humanoid.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._ClawCommand.Intimacy;

/// <summary>
///     Species anatomy (<see cref="IntimacyAnatomyPrototype"/>): what a body's parts are called (a vulpkanin has
///     footpaws, a vox a beak) and the features narration can dwell on (soft pads, claws, scales, feathers).
/// </summary>
public sealed partial class IntimacySystem
{
    private static readonly ProtoId<IntimacyZonePrototype> FeetZone = "Feet";
    private static readonly ProtoId<IntimacyZonePrototype> HandsZone = "Hands";
    private static readonly ProtoId<IntimacyZonePrototype> LipsZone = "Lips";
    private static readonly ProtoId<IntimacyZonePrototype> BellyZone = "Belly";

    // How often a line goes for the species when one fits.
    private const float SpeciesActionLineChance = 0.5f;
    private const float SpeciesFlourishChance = 0.22f;
    private const float SpeciesSurfaceChance = 0.2f;
    private const float SpeciesActivityChance = 0.35f;

    private Dictionary<ProtoId<SpeciesPrototype>, IntimacyAnatomyPrototype>? _anatomies;

    private Dictionary<ProtoId<SpeciesPrototype>, IntimacyAnatomyPrototype> Anatomies
    {
        get
        {
            if (_anatomies != null)
                return _anatomies;

            _anatomies = new Dictionary<ProtoId<SpeciesPrototype>, IntimacyAnatomyPrototype>();
            foreach (var anatomy in _proto.EnumeratePrototypes<IntimacyAnatomyPrototype>().OrderBy(a => a.ID))
            {
                foreach (var species in anatomy.Species)
                {
                    if (!_anatomies.TryAdd(species, anatomy))
                        Log.Warning($"Species {species} has more than one intimacyAnatomy; using {_anatomies[species].ID}.");
                }
            }

            return _anatomies;
        }
    }

    /// <summary>
    ///     The anatomy of <paramref name="uid"/>'s species, if it has one.
    /// </summary>
    public IntimacyAnatomyPrototype? AnatomyOf(EntityUid uid)
    {
        return TryComp<HumanoidProfileComponent>(uid, out var profile)
            ? Anatomies.GetValueOrDefault(profile.Species)
            : null;
    }

    private IReadOnlyList<string> AnatomyTags(EntityUid uid)
    {
        return AnatomyOf(uid)?.Tags ?? (IReadOnlyList<string>) Array.Empty<string>();
    }

    private IReadOnlyList<string> SurfaceTags(EntityUid uid)
    {
        return AnatomyOf(uid)?.Surface ?? (IReadOnlyList<string>) Array.Empty<string>();
    }

    /// <summary>
    ///     Keys for a body's features in random order, so every feature gets its turn.
    /// </summary>
    private List<string> TagKeys(string prefix, IReadOnlyList<string> tags)
    {
        var keys = new List<string>(tags.Count);
        foreach (var tag in tags)
        {
            keys.Add($"{prefix}-{tag}");
        }

        _random.Shuffle(keys);
        return keys;
    }

    /// <summary>
    ///     What a zone is called on <paramref name="uid"/>: their species' name for it, a marking's (a snout makes
    ///     lips a muzzle), or the plain one.
    /// </summary>
    private string ZoneName(IntimacyZonePrototype zone, EntityUid uid)
    {
        if (AnatomyOf(uid) is { } anatomy && anatomy.Names.TryGetValue(zone.ID, out var speciesName))
            return Loc.GetString(speciesName);

        if (zone.NameVariants.Count > 0)
        {
            var layers = MarkedLayers(uid);
            foreach (var variant in zone.NameVariants)
            {
                if (layers.Contains(variant.Layer))
                    return Loc.GetString(variant.Name);
            }
        }

        return Loc.GetString(zone.Name);
    }

    private string PartName(EntityUid uid, ProtoId<IntimacyZonePrototype> zone)
    {
        return _proto.TryIndex(zone, out var proto) ? ZoneName(proto, uid) : zone.Id.ToLowerInvariant();
    }

    /// <summary>
    ///     Arguments for position lines: the two sides, and what their feet and hands are called.
    /// </summary>
    private (string, object)[] PositionArgs(EntityUid a, EntityUid b)
    {
        return new (string, object)[]
        {
            ("a", Ident(a)),
            ("b", Ident(b)),
            ("afeet", PartName(a, FeetZone)),
            ("bfeet", PartName(b, FeetZone)),
            ("ahands", PartName(a, HandsZone)),
            ("bhands", PartName(b, HandsZone)),
        };
    }

    /// <summary>
    ///     Arguments for activity lines: who it's about, the other one, and what their feet and hands are called.
    /// </summary>
    private (string, object)[] ActivityArgs(EntityUid user, EntityUid target)
    {
        return new (string, object)[]
        {
            ("user", Ident(user)),
            ("target", Ident(target)),
            ("ufeet", PartName(user, FeetZone)),
            ("tfeet", PartName(target, FeetZone)),
            ("uhands", PartName(user, HandsZone)),
            ("thands", PartName(target, HandsZone)),
        };
    }
}
