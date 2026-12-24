// SPDX-License-Identifier: AGPL-3.0-or-later

namespace Content.Shared._ClawCommand.Intimacy;

/// <summary>
///     Claw Command - one character's size as the intimacy panel sees it: how tall they stand and what they weigh
///     right now, growth and shrinking included (the figures come from BodyWeightComponent).
/// </summary>
public readonly record struct IntimacyBuild(float HeightCm, float WeightKg);

/// <summary>
///     How one partner measures up against the other, as ratios of the first to the second: 1.2 in
///     <see cref="Height"/> means 20% taller. <see cref="Overall"/> folds height and build into one figure.
/// </summary>
public readonly record struct IntimacySizeComparison(float Height, float Weight, float Overall)
{
    public static readonly IntimacySizeComparison Same = new(1f, 1f, 1f);

    public float Ratio(IntimacySizeAxis axis)
    {
        return axis switch
        {
            IntimacySizeAxis.Height => Height,
            IntimacySizeAxis.Weight => Weight,
            _ => Overall,
        };
    }

    /// <summary>
    ///     The same comparison seen from the other partner.
    /// </summary>
    /// <remarks>
    ///     A method, not a property: the generated <c>ToString</c> of a record prints every property, and a property
    ///     returning another comparison would print forever.
    /// </remarks>
    public IntimacySizeComparison Flip()
    {
        return new IntimacySizeComparison(1f / Height, 1f / Weight, 1f / Overall);
    }

    public override string ToString()
    {
        return $"height x{Height:0.##}, weight x{Weight:0.##}, overall x{Overall:0.##}";
    }
}

/// <summary>
///     Claw Command - turns two builds into size tiers and the words narration keys use for them.
/// </summary>
/// <remarks>
///     <para>
///     Tiers run from -3 to 3: 1 is noticeably bigger, 2 much bigger, 3 a whole different scale (size serums, a
///     resomi with a large human). Each axis has its own words, so a line keyed "-taller" is only ever used for a
///     height difference while standing, and one keyed "-heavier" only where weight matters:
///     </para>
///     <list type="bullet">
///         <item>Overall: smaller / much-smaller / tiny, bigger / much-bigger / huge.</item>
///         <item>Height: shorter / much-shorter / dwarfed, taller / much-taller / towering.</item>
///         <item>Weight: lighter / much-lighter / featherweight, heavier / much-heavier / massive.</item>
///     </list>
///     <para>
///     Lookups fall back from the strongest word to the mildest ("huge", then "much-bigger", then "bigger"), so text
///     for "bigger" also covers everyone much bigger, and the stronger tiers only need lines where they'd say
///     something different.
///     </para>
/// </remarks>
public static class IntimacySize
{
    // Ratios at which someone counts as 1, 2 or 3 tiers bigger than the other.
    // Height: +8% is a noticeable difference (176 vs 190 cm), +22% about a head and a half, +60% another scale.
    private static readonly float[] HeightTiers = { 1.08f, 1.22f, 1.6f };

    // Weight: the character sliders alone span 46 to 123 kg for a human, so the steps are wider.
    private static readonly float[] WeightTiers = { 1.25f, 1.7f, 3f };

    // Overall: see Compare. A tall build against a default one is about 1.13, the biggest against the smallest
    // human about 1.36, and a resomi next to an average human about 1.24.
    private static readonly float[] OverallTiers = { 1.07f, 1.18f, 1.5f };

    private static readonly string[] BiggerWords = { "bigger", "much-bigger", "huge" };
    private static readonly string[] SmallerWords = { "smaller", "much-smaller", "tiny" };
    private static readonly string[] TallerWords = { "taller", "much-taller", "towering" };
    private static readonly string[] ShorterWords = { "shorter", "much-shorter", "dwarfed" };
    private static readonly string[] HeavierWords = { "heavier", "much-heavier", "massive" };
    private static readonly string[] LighterWords = { "lighter", "much-lighter", "featherweight" };

    /// <summary>
    ///     How <paramref name="mine"/> measures up against <paramref name="theirs"/>. Missing figures compare as
    ///     the same size.
    /// </summary>
    public static IntimacySizeComparison Compare(IntimacyBuild mine, IntimacyBuild theirs)
    {
        if (mine.HeightCm <= 0f || mine.WeightKg <= 0f || theirs.HeightCm <= 0f || theirs.WeightKg <= 0f)
            return IntimacySizeComparison.Same;

        var height = mine.HeightCm / theirs.HeightCm;
        var weight = mine.WeightKg / theirs.WeightKg;

        // How big a body looks is mostly its height, then its bulk. Taking the cube root of the weight ratio turns
        // it back into a length, and the geometric mean weighs the two equally: someone simply scaled up by half
        // comes out at exactly 1.5, a lanky build reads a bit smaller than its height and a broad one a bit bigger.
        var overall = MathF.Sqrt(height * MathF.Pow(weight, 1f / 3f));
        return new IntimacySizeComparison(height, weight, overall);
    }

    /// <summary>
    ///     -3 to 3: how many tiers bigger (positive) or smaller (negative) a ratio is on an axis.
    /// </summary>
    public static int Tier(IntimacySizeAxis axis, float ratio)
    {
        if (ratio <= 0f || float.IsNaN(ratio))
            return 0;

        var tiers = Tiers(axis);
        var bigger = ratio >= 1f;
        var measure = bigger ? ratio : 1f / ratio;

        var tier = 0;
        while (tier < tiers.Length && measure >= tiers[tier])
        {
            tier++;
        }

        return bigger ? tier : -tier;
    }

    public static int Tier(IntimacySizeComparison comparison, IntimacySizeAxis axis)
    {
        return Tier(axis, comparison.Ratio(axis));
    }

    /// <summary>
    ///     The word narration keys use for a tier ("much-taller", "lighter"...), or null for the same size.
    /// </summary>
    public static string? Word(IntimacySizeAxis axis, int tier)
    {
        if (tier == 0)
            return null;

        var words = tier > 0 ? BiggerWordsFor(axis) : SmallerWordsFor(axis);
        var index = Math.Clamp(Math.Abs(tier), 1, words.Length) - 1;
        return words[index];
    }

    /// <summary>
    ///     The words for a tier and every milder one in the same direction, strongest first:
    ///     "huge", "much-bigger", "bigger". Empty for the same size.
    /// </summary>
    public static IEnumerable<string> Chain(IntimacySizeAxis axis, int tier)
    {
        var step = Math.Sign(tier);
        for (var t = tier; t != 0; t -= step)
        {
            if (Word(axis, t) is { } word)
                yield return word;
        }
    }

    private static float[] Tiers(IntimacySizeAxis axis)
    {
        return axis switch
        {
            IntimacySizeAxis.Height => HeightTiers,
            IntimacySizeAxis.Weight => WeightTiers,
            _ => OverallTiers,
        };
    }

    private static string[] BiggerWordsFor(IntimacySizeAxis axis)
    {
        return axis switch
        {
            IntimacySizeAxis.Height => TallerWords,
            IntimacySizeAxis.Weight => HeavierWords,
            _ => BiggerWords,
        };
    }

    private static string[] SmallerWordsFor(IntimacySizeAxis axis)
    {
        return axis switch
        {
            IntimacySizeAxis.Height => ShorterWords,
            IntimacySizeAxis.Weight => LighterWords,
            _ => SmallerWords,
        };
    }
}
