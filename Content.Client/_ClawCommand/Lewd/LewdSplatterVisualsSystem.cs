// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Numerics;
using Content.Client.Fluids;
using Content.Shared._ClawCommand.Lewd;
using Content.Shared.Fluids;
using Content.Shared.Fluids.Components;
using Robust.Client.GameObjects;
using Robust.Shared.Utility;

namespace Content.Client._ClawCommand.Lewd;

/// <summary>
///     Gives small <see cref="LewdSplatterComponent"/> puddles a varied, volume-dependent look instead of the
///     one generic small puddle sprite: a splatter shape picked per puddle, turned and sized per puddle, which
///     shrinks and fades as the amount goes down (it dries as it evaporates). Bigger amounts show the normal
///     puddle sprites. Only these puddles are touched; blood, water and the rest look as before.
/// </summary>
public sealed partial class LewdSplatterVisualsSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    private const string LayerKey = "lewd-splatter";
    private static readonly ResPath SplatterRsi = new("/Textures/Fluids/splatter.rsi");
    private const int SplatterVariants = 6;

    /// <summary>
    ///     (upper bound in units, scale, alpha). Anything at or above the last bound uses the normal puddle sprite.
    /// </summary>
    private static readonly (float Below, float Scale, float Alpha)[] Tiers =
    {
        (1.5f, 0.55f, 0.35f), // a faint, dried-in trace
        (4f, 0.7f, 0.55f),    // a small splatter
        (8f, 0.85f, 0.75f),   // a sizeable splatter
        (15f, 1.0f, 0.9f),    // a large splatter
    };

    public override void Initialize()
    {
        base.Initialize();

        // After the normal puddle visuals have picked their state and colour.
        SubscribeLocalEvent<LewdSplatterComponent, AppearanceChangeEvent>(OnAppearanceChange, after: new[] { typeof(PuddleSystem) });
    }

    private void OnAppearanceChange(Entity<LewdSplatterComponent> ent, ref AppearanceChangeEvent args)
    {
        if (args.Sprite is not { } sprite || !TryComp<PuddleComponent>(ent, out var puddle))
            return;

        if (!args.TryGetData<float>(PuddleVisuals.CurrentVolume, out var fraction))
            fraction = 1f;

        var overflow = puddle.OverflowVolume; // read once; the component is access-restricted
        var units = fraction * overflow.Float();
        var spriteEnt = (ent.Owner, sprite);
        var layer = EnsureLayer(ent.Owner, sprite);

        foreach (var (below, scale, alpha) in Tiers)
        {
            if (units >= below)
                continue;

            // Small amount: our splatter instead of the puddle sprite.
            _sprite.LayerSetVisible(spriteEnt, puddle.PuddleKey, false);
            _sprite.LayerSetVisible(spriteEnt, layer, true);

            // Size wobbles a little per puddle so neighbouring ones never look stamped out.
            var wobble = 0.9f + Hash(ent.Owner, 3) % 21 / 100f;
            _sprite.LayerSetScale(spriteEnt, layer, new Vector2(scale * wobble));
            _sprite.LayerSetColor(spriteEnt, layer, Color.White.WithAlpha(alpha));
            return;
        }

        // Plenty of it: a normal puddle.
        _sprite.LayerSetVisible(spriteEnt, puddle.PuddleKey, true);
        _sprite.LayerSetVisible(spriteEnt, layer, false);
    }

    /// <summary>
    ///     Adds the splatter layer the first time it's needed, with a shape and rotation fixed per puddle.
    /// </summary>
    private int EnsureLayer(EntityUid uid, SpriteComponent sprite)
    {
        if (_sprite.LayerMapTryGet((uid, sprite), LayerKey, out var index, false))
            return index;

        var state = $"splatter-{Hash(uid, 1) % SplatterVariants}";
        index = _sprite.AddRsiLayer((uid, sprite), state, SplatterRsi);
        _sprite.LayerMapSet((uid, sprite), LayerKey, index);
        _sprite.LayerSetRotation((uid, sprite), index, Angle.FromDegrees(Hash(uid, 2) % 360));
        return index;
    }

    /// <summary>
    ///     Stable per-puddle pseudo-random number (same on every client, never changes for that puddle).
    /// </summary>
    private int Hash(EntityUid uid, int salt)
    {
        unchecked
        {
            var h = GetNetEntity(uid).Id * 73856093 ^ salt * 19349663;
            return Math.Abs(h % 100000);
        }
    }
}
