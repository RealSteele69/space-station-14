// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Actions;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Speech;
using Content.Shared.Standing;
using Content.Shared.Stunnable;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Timing;

namespace Content.Shared._ClawCommand.MartialArts;

/// <summary>
///     Krav Maga: bonus unarmed damage plus three readied moves.
///     <list type="bullet">
///         <item>Leg Sweep - paralyzes the target.</item>
///         <item>Neck Chop - the target cannot speak for a while.</item>
///         <item>Lung Punch - stamina damage and the target cannot breathe for a while.</item>
///     </list>
///     Unarmed melee hits raise <see cref="MeleeHitEvent"/> on the attacker itself, so subscribing on the
///     attacker's <see cref="KravMagaComponent"/> only ever sees fist attacks, never weapon swings.
/// </summary>
public sealed partial class KravMagaSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private SharedStaminaSystem _stamina = default!;
    [Dependency] private SharedStunSystem _stun = default!;
    [Dependency] private StandingStateSystem _standing = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<KravMagaComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<KravMagaComponent, ComponentShutdown>(OnShutdown);
        SubscribeLocalEvent<KravMagaComponent, KravMagaActionEvent>(OnAction);
        SubscribeLocalEvent<KravMagaComponent, MeleeHitEvent>(OnMeleeHit);

        SubscribeLocalEvent<KravMagaSilencedComponent, SpeakAttemptEvent>(OnSilencedSpeakAttempt);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;

        var silenced = EntityQueryEnumerator<KravMagaSilencedComponent>();
        while (silenced.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.SilencedUntil)
                RemCompDeferred<KravMagaSilencedComponent>(uid);
        }

        var blocked = EntityQueryEnumerator<KravMagaBlockedBreathingComponent>();
        while (blocked.MoveNext(out var uid, out var comp))
        {
            if (now >= comp.BlockedUntil)
                RemCompDeferred<KravMagaBlockedBreathingComponent>(uid);
        }
    }

    /// <summary>
    ///     Whether this entity is currently unable to breathe because of a Lung Punch.
    /// </summary>
    public bool IsBreathingBlocked(EntityUid uid)
    {
        return HasComp<KravMagaBlockedBreathingComponent>(uid);
    }

    private void OnMapInit(Entity<KravMagaComponent> ent, ref MapInitEvent args)
    {
        foreach (var proto in ent.Comp.Moves)
        {
            if (_actions.AddAction(ent, proto) is { } action)
                ent.Comp.MoveActions.Add(action);
        }
    }

    private void OnShutdown(Entity<KravMagaComponent> ent, ref ComponentShutdown args)
    {
        foreach (var action in ent.Comp.MoveActions)
        {
            _actions.RemoveAction(ent.Owner, action);
        }

        ent.Comp.MoveActions.Clear();
    }

    private void OnAction(Entity<KravMagaComponent> ent, ref KravMagaActionEvent args)
    {
        if (args.Handled)
            return;

        if (!TryComp<KravMagaActionComponent>(args.Action.Owner, out var move))
            return;

        args.Handled = true;

        ent.Comp.SelectedMove = move.Move;
        ent.Comp.SelectedAction = args.Action.Owner;
        Dirty(ent);

        _popup.PopupClient(Loc.GetString("krav-maga-ready", ("action", Loc.GetString(move.MoveName))), ent, ent);
    }

    private void OnMeleeHit(Entity<KravMagaComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit || args.HitEntities.Count == 0)
            return;

        var performedMove = false;

        foreach (var target in args.HitEntities)
        {
            if (target == ent.Owner || !HasComp<MobStateComponent>(target))
                continue;

            if (ent.Comp.SelectedMove is { } selected
                && TryComp<KravMagaActionComponent>(ent.Comp.SelectedAction, out var move))
            {
                DoMove(ent, target, selected, move);
                performedMove = true;
                continue;
            }

            var damage = ent.Comp.BaseDamage;
            if (_standing.IsDown(target))
                damage *= ent.Comp.DownedDamageModifier;

            _damageable.TryChangeDamage(target, damage, origin: ent);
        }

        if (!performedMove)
            return;

        ent.Comp.SelectedMove = null;
        ent.Comp.SelectedAction = null;
        Dirty(ent);
    }

    private void DoMove(Entity<KravMagaComponent> ent, EntityUid target, KravMagaMove selected, KravMagaActionComponent move)
    {
        switch (selected)
        {
            case KravMagaMove.LegSweep:
                _stun.TryUpdateParalyzeDuration(target, move.EffectTime);
                break;

            case KravMagaMove.NeckChop:
                var silenced = EnsureComp<KravMagaSilencedComponent>(target);
                silenced.SilencedUntil = _timing.CurTime + move.EffectTime;
                Dirty(target, silenced);
                break;

            case KravMagaMove.LungPunch:
                _stamina.TakeStaminaDamage(target, move.StaminaDamage, source: ent);
                var blocked = EnsureComp<KravMagaBlockedBreathingComponent>(target);
                blocked.BlockedUntil = _timing.CurTime + move.EffectTime;
                Dirty(target, blocked);
                break;
        }
    }

    private void OnSilencedSpeakAttempt(Entity<KravMagaSilencedComponent> ent, ref SpeakAttemptEvent args)
    {
        _popup.PopupEntity(Loc.GetString("krav-maga-silenced"), ent, ent);
        args.Cancel();
    }
}
