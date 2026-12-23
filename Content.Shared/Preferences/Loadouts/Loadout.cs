using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Preferences.Loadouts;

/// <summary>
/// Specifies the selected prototype and custom data for a loadout.
/// </summary>
[Serializable, NetSerializable, DataDefinition]
public sealed partial class Loadout : IEquatable<Loadout>
{
    [DataField]
    public ProtoId<LoadoutPrototype> Prototype;

    // Claw Command - custom loadout item naming
    [DataField]
    public string? CustomName;

    /// <summary>
    /// Claw Command - custom examine description for the item(s) this loadout spawns.
    /// </summary>
    [DataField]
    public string? CustomDescription;

    /// <summary>
    /// Claw Command - custom colour tint ("#RRGGBB") for the item(s) this loadout spawns.
    /// </summary>
    [DataField]
    public string? CustomColor;

    public const int CustomNameMinLength = 3;
    public const int CustomNameMaxLength = 15;
    public const int CustomDescriptionMaxLength = 256;

    /// <summary>
    /// Tints darker than this are brightened, so nobody can spawn with pitch-black (invisible) items.
    /// </summary>
    public const float CustomColorMinBrightness = 0.25f;

    /// <summary>
    /// A copy with the same prototype and customisation.
    /// </summary>
    public Loadout Clone()
    {
        return new Loadout
        {
            Prototype = Prototype,
            CustomName = CustomName,
            CustomDescription = CustomDescription,
            CustomColor = CustomColor,
        };
    }

    /// <summary>
    /// The parsed custom colour, if a valid one is set.
    /// </summary>
    public Color? GetCustomColor()
    {
        return CustomColor != null && Color.TryFromHex(CustomColor, out var color) ? color : null;
    }
    // Claw Command end

    public bool Equals(Loadout? other)
    {
        if (ReferenceEquals(null, other)) return false;
        if (ReferenceEquals(this, other)) return true;
        return Prototype.Equals(other.Prototype)
               // Claw Command - customising alone must mark the profile dirty
               && CustomName == other.CustomName
               && CustomDescription == other.CustomDescription
               && CustomColor == other.CustomColor;
    }

    public override bool Equals(object? obj)
    {
        return ReferenceEquals(this, obj) || obj is Loadout other && Equals(other);
    }

    public override int GetHashCode()
    {
        return Prototype.GetHashCode();
    }
}
