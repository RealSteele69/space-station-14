// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Clothing.Components;
using Content.Shared.Gravity;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;
using Content.Shared.Movement.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._ClawCommand.Clothing.EmitsSoundOnMove;

/// <summary>
/// Claw Command - plays <see cref="EmitsSoundOnMoveComponent"/> sounds every couple of tiles the item (or its
/// wearer) moves. Predicted for the wearer.
/// </summary>
public sealed partial class EmitsSoundOnMoveSystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedGravitySystem _gravity = default!;

    private EntityQuery<InputMoverComponent> _moverQuery;
    private EntityQuery<ClothingComponent> _clothingQuery;

    public override void Initialize()
    {
        base.Initialize();

        _moverQuery = GetEntityQuery<InputMoverComponent>();
        _clothingQuery = GetEntityQuery<ClothingComponent>();

        SubscribeLocalEvent<EmitsSoundOnMoveComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<EmitsSoundOnMoveComponent, GotUnequippedEvent>(OnUnequipped);
    }

    private void OnEquipped(Entity<EmitsSoundOnMoveComponent> ent, ref GotEquippedEvent args)
    {
        ent.Comp.IsSlotValid = (args.SlotFlags & SlotFlags.POCKET) == 0;
    }

    private void OnUnequipped(Entity<EmitsSoundOnMoveComponent> ent, ref GotUnequippedEvent args)
    {
        ent.Comp.IsSlotValid = true;
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<EmitsSoundOnMoveComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var comp, out var xform))
        {
            UpdateSound((uid, comp, xform));
        }
    }

    private void UpdateSound(Entity<EmitsSoundOnMoveComponent, TransformComponent> ent)
    {
        var (uid, comp, xform) = ent;

        // No sound in space, nor while floating if it needs gravity.
        if (xform.GridUid == null || comp.RequiresGravity && _gravity.IsWeightless(uid))
            return;

        var parent = xform.ParentUid;
        var isWorn = parent.IsValid()
                     && _clothingQuery.TryComp(uid, out var clothing)
                     && clothing.InSlot != null
                     && comp.IsSlotValid;
        var source = isWorn ? parent : uid;

        var coordinates = Transform(source).Coordinates;
        var distanceNeeded = isWorn && _moverQuery.TryComp(parent, out var mover) && mover.Sprinting ? 1.5f : 2f;

        if (!coordinates.TryDistance(EntityManager, comp.LastPosition, out var distance))
            comp.SoundDistance = 0;
        else
            comp.SoundDistance += distance;

        comp.LastPosition = coordinates;
        if (comp.SoundDistance < distanceNeeded)
            return;

        // Never bank more than about one extra sound.
        comp.SoundDistance = Math.Min(comp.SoundDistance - distanceNeeded, distanceNeeded * 0.9f);

        // The client only predicts the sounds of what its own entity wears; the server sends everyone else's.
        if (_net.IsClient && _player.LocalEntity != source)
            return;

        var sound = comp.SoundCollection;
        _audio.PlayPredicted(sound, uid, source, sound.Params.WithVariation(sound.Params.Variation ?? 0f));
    }
}
