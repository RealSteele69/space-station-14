// SPDX-License-Identifier: AGPL-3.0-or-later
// Anti-tunnelling for ship shells. Original code licensed under AGPLv3, see LICENSE-AGPLv3.txt.

using System.Linq;
using Content.Shared._ClawCommand.ShipWeapons.SpaceArtillery;
using Content.Shared.Projectiles;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Dynamics;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;

namespace Content.Server._ClawCommand.ShipWeapons.Projectiles;

/// <summary>
/// Ship shells move hundreds of metres a second: far more than a wall's thickness per physics step, so
/// the normal collision check would miss most hits. Every tick, before physics runs, each fast shell
/// looks ahead along its path; on a real hit it is moved to the impact point so the usual projectile
/// collision handles damage, shields and everything else.
/// </summary>
public sealed partial class ShipProjectileRaycastSystem : EntitySystem
{
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    /// <summary>
    /// Slower shells collide normally.
    /// </summary>
    private const float MinRaycastVelocity = 75f;

    private EntityQuery<PhysicsComponent> _physQuery;
    private EntityQuery<FixturesComponent> _fixQuery;

    public override void Initialize()
    {
        base.Initialize();
        _physQuery = GetEntityQuery<PhysicsComponent>();
        _fixQuery = GetEntityQuery<FixturesComponent>();
        UpdatesBefore.Add(typeof(SharedPhysicsSystem));
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<ShipWeaponProjectileComponent, ProjectileComponent, PhysicsComponent, TransformComponent>();
        while (query.MoveNext(out var uid, out var ship, out var projectile, out var body, out var xform))
        {
            if (projectile.ProjectileSpent || TerminatingOrDeleted(uid))
                continue;

            var velocity = body.LinearVelocity;
            var speed = velocity.Length();
            if (speed < MinRaycastVelocity)
                continue;

            var distance = speed * frameTime;
            if (distance <= 0f)
                continue;

            if (!_fixQuery.TryComp(uid, out var fixtures)
                || !fixtures.Fixtures.TryGetValue(SharedProjectileSystem.ProjectileFixture, out var projectileFixture))
            {
                continue;
            }

            var start = _transform.GetWorldPosition(xform);
            var direction = velocity / speed;
            var hits = _physics.IntersectRay(xform.MapID,
                    new CollisionRay(start, direction, projectileFixture.CollisionMask),
                    distance,
                    uid,
                    false)
                .ToList();

            // Nearest first. Stop at the first real hit, or when a handler (a shield) consumed the shell.
            hits.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            foreach (var hit in hits)
            {
                var target = hit.HitEntity;
                if (projectile.Shooter == target || projectile.Weapon == target)
                    continue;

                if (HitPrevented(uid, body, projectileFixture, target))
                {
                    if (projectile.ProjectileSpent || TerminatingOrDeleted(uid) || EntityManager.IsQueuedForDeletion(uid))
                        break;

                    continue;
                }

                _transform.SetWorldPosition(uid, start + direction * hit.Distance);
                if (ship.ResetVelocityOnRaycastHit)
                    _physics.SetLinearVelocity(uid, direction * MinRaycastVelocity * 0.99f);

                break;
            }
        }
    }

    /// <summary>
    /// Asks both sides whether they'd collide, the same way physics does: own-ship hulls, the shooter and
    /// shields passing their own shots all say no.
    /// </summary>
    private bool HitPrevented(EntityUid uid, PhysicsComponent body, Fixture projectileFixture, EntityUid other)
    {
        if (!_physQuery.TryComp(other, out var otherBody) || !_fixQuery.TryComp(other, out var otherFixtures))
            return true;

        Fixture? hard = null;
        foreach (var fixture in otherFixtures.Fixtures.Values)
        {
            if (fixture.Hard)
            {
                hard = fixture;
                break;
            }
        }

        if (hard == null)
            return true;

        var ours = new PreventCollideEvent(uid, other, body, otherBody, projectileFixture, hard);
        RaiseLocalEvent(uid, ref ours);
        if (ours.Cancelled)
            return true;

        var theirs = new PreventCollideEvent(other, uid, otherBody, body, hard, projectileFixture);
        RaiseLocalEvent(other, ref theirs);
        return theirs.Cancelled;
    }
}
