// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared._ClawCommand.Paint;
using Content.Shared.Clothing;
using Content.Shared.Hands;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Prototypes;

namespace Content.Client._ClawCommand.Paint;

/// <summary>
/// Claw Command - draws <see cref="ColorPaintedComponent"/> tints: on the item itself, and on the layers it adds to
/// whoever wears or holds it.
/// </summary>
public sealed partial class ColorPaintedVisualizerSystem : VisualizerSystem<ColorPaintedComponent>
{
    [Dependency] private IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ColorPaintedComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<ColorPaintedComponent, HeldVisualsUpdatedEvent>(OnHeldVisualsUpdated);
        SubscribeLocalEvent<ColorPaintedComponent, EquipmentVisualsUpdatedEvent>(OnEquipmentVisualsUpdated);
    }

    protected override void OnAppearanceChange(EntityUid uid, ColorPaintedComponent component, ref AppearanceChangeEvent args)
    {
        if (args.Sprite == null
            || !AppearanceSystem.TryGetData(uid, ColorPaintVisuals.Painted, out bool painted, args.Component)
            || !painted
            || !_proto.TryIndex<ShaderPrototype>(component.ShaderName, out var shaderProto))
        {
            return;
        }

        var shader = shaderProto.Instance();
        foreach (var spriteLayer in args.Sprite.AllLayers)
        {
            if (spriteLayer is not SpriteComponent.Layer layer)
                continue;

            // Leave layers that already use some other shader (glow, unshaded effects) alone.
            if (layer.Shader != null && layer.Shader != shader)
                continue;

            layer.Shader = shader;
            layer.ShaderPrototype = component.ShaderName;
            SpriteSystem.LayerSetColor(layer, component.Color);
        }
    }

    private void OnShutdown(Entity<ColorPaintedComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is not SpriteComponent.Layer layer || layer.ShaderPrototype != ent.Comp.ShaderName)
                continue;

            layer.Shader = null;
            layer.ShaderPrototype = null;
            SpriteSystem.LayerSetColor(layer, Color.White);
        }
    }

    private void OnHeldVisualsUpdated(Entity<ColorPaintedComponent> ent, ref HeldVisualsUpdatedEvent args)
    {
        PaintLayers(ent.Comp, args.User, args.RevealedLayers);
    }

    private void OnEquipmentVisualsUpdated(Entity<ColorPaintedComponent> ent, ref EquipmentVisualsUpdatedEvent args)
    {
        PaintLayers(ent.Comp, args.Equipee, args.RevealedLayers);
    }

    /// <summary>
    /// Tints the layers this item added to its wearer / holder.
    /// </summary>
    private void PaintLayers(ColorPaintedComponent paint, EntityUid owner, HashSet<string> layers)
    {
        if (layers.Count == 0 || !TryComp<SpriteComponent>(owner, out var sprite))
            return;

        foreach (var key in layers)
        {
            if (!SpriteSystem.LayerMapTryGet((owner, sprite), key, out var index, false)
                || !SpriteSystem.TryGetLayer((owner, sprite), index, out var layer, false))
            {
                continue;
            }

            if (layer.Shader == null && !string.IsNullOrEmpty(paint.ShaderName))
                sprite.LayerSetShader(index, paint.ShaderName);

            SpriteSystem.LayerSetColor(layer, paint.Color);
        }
    }
}
