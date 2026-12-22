// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Administration.Logs;
using Content.Shared.Database;
using Content.Shared.DoAfter;
using Content.Shared.Effects;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Item;
using Content.Shared.Mobs.Components;
using Content.Shared.Popups;
using Content.Shared.Power.EntitySystems;
using Content.Shared.PowerCell;
using Content.Shared.Verbs;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Network;
using Robust.Shared.Player;

namespace Content.Shared._ClawCommand.SizeManipulation;

/// <summary>
///     Handles the size ray: aiming it at a mob within reach starts a do-after (both of you have to hold
///     still), and when it finishes the target is grown, shrunk or restored and the cell is drained.
/// </summary>
public sealed partial class SizeRaySystem : EntitySystem
{
    [Dependency] private INetManager _net = default!;
    [Dependency] private ISharedAdminLogManager _adminLog = default!;
    [Dependency] private SharedAppearanceSystem _appearance = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedBatterySystem _battery = default!;
    [Dependency] private SharedColorFlashEffectSystem _color = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private PowerCellSystem _powerCell = default!;
    [Dependency] private SizeManipulationSystem _size = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SizeRayComponent, MapInitEvent>(OnMapInit);
        SubscribeLocalEvent<SizeRayComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<SizeRayComponent, SizeRayDoAfterEvent>(OnDoAfter);
        SubscribeLocalEvent<SizeRayComponent, UseInHandEvent>(OnUseInHand);
        SubscribeLocalEvent<SizeRayComponent, GetVerbsEvent<Verb>>(OnGetVerbs);
        SubscribeLocalEvent<SizeRayComponent, ExaminedEvent>(OnExamined);
    }

    private void OnMapInit(Entity<SizeRayComponent> ent, ref MapInitEvent args)
    {
        ent.Comp.SelectedStrength = Math.Clamp(ent.Comp.SelectedStrength, 0, Math.Max(0, ent.Comp.StrengthSettings.Count - 1));
        UpdateVisuals(ent);
    }

    #region Zapping

    private void OnAfterInteract(Entity<SizeRayComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        // Only living things; anything else gets the normal item interaction.
        if (!HasComp<MobStateComponent>(target))
            return;

        args.Handled = true;
        var user = args.User;

        if (!CanZap(ent, user, target, predicted: true))
            return;

        if (!_powerCell.HasCharge(ent.Owner, GetChargeUse(ent), user, predicted: true))
            return;

        var doAfter = new DoAfterArgs(EntityManager, user, ent.Comp.ChargeTime, new SizeRayDoAfterEvent(), ent, target: target, used: ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            NeedHand = true,
            BreakOnHandChange = true,
            BreakOnDropItem = true,
            DistanceThreshold = 1.5f,
        };

        if (!_doAfter.TryStartDoAfter(doAfter))
            return;

        _audio.PlayPredicted(ent.Comp.ChargeSound, ent, user);

        var modeName = Loc.GetString(GetModeLoc(ent.Comp.Mode));
        if (target == user)
        {
            _popup.PopupClient(Loc.GetString("size-ray-aim-self", ("mode", modeName)), user, user);
            return;
        }

        _popup.PopupClient(Loc.GetString("size-ray-aim-user", ("target", Identity.Entity(target, EntityManager)), ("mode", modeName)), user, user);

        // Only the server can reach the target's screen.
        if (_net.IsServer)
        {
            _popup.PopupEntity(Loc.GetString("size-ray-aim-target", ("user", Identity.Entity(user, EntityManager))),
                target,
                target,
                PopupType.MediumCaution);
        }
    }

    private void OnDoAfter(Entity<SizeRayComponent> ent, ref SizeRayDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        // The size change, the charge and the effects are all applied by the server and networked.
        if (_net.IsClient)
            return;

        var user = args.User;

        // Things may have changed during the do-after (someone else zapped them, the cell was swapped...).
        if (!CanZap(ent, user, target, predicted: false))
            return;

        if (!_powerCell.TryUseCharge(ent.Owner, GetChargeUse(ent), user))
            return;

        var before = _size.GetMultiplier(target);
        switch (ent.Comp.Mode)
        {
            case SizeRayMode.Grow:
                _size.TryAdjustSize(target, GetStrength(ent));
                break;
            case SizeRayMode.Shrink:
                _size.TryAdjustSize(target, -GetStrength(ent));
                break;
            case SizeRayMode.Restore:
                _size.ResetSize(target);
                break;
        }

        var after = _size.GetMultiplier(target);

        _audio.PlayPvs(ent.Comp.FireSound, target);
        _color.RaiseEffect(GetModeColor(ent.Comp), new List<EntityUid> { target }, Filter.Pvs(target, entityManager: EntityManager));

        var targetIdentity = Identity.Entity(target, EntityManager);
        var userIdentity = Identity.Entity(user, EntityManager);
        var size = MathF.Round(after * 100f);
        var resultLoc = ent.Comp.Mode switch
        {
            SizeRayMode.Grow => "size-ray-result-grow",
            SizeRayMode.Shrink => "size-ray-result-shrink",
            _ => "size-ray-result-restore",
        };

        if (target == user)
        {
            _popup.PopupEntity(Loc.GetString(resultLoc + "-self", ("size", size)), user, user, PopupType.Medium);
        }
        else
        {
            _popup.PopupEntity(Loc.GetString(resultLoc + "-user", ("target", targetIdentity), ("size", size)), user, user, PopupType.Medium);
            _popup.PopupEntity(Loc.GetString(resultLoc + "-target", ("user", userIdentity)), target, target, PopupType.MediumCaution);
        }

        _adminLog.Add(LogType.Action,
            LogImpact.Low,
            $"{ToPrettyString(user):user} used {ToPrettyString(ent):used} ({ent.Comp.Mode}) on {ToPrettyString(target):target}, size {before:0.00} -> {after:0.00}");
    }

    /// <summary>
    ///     Checks the current mode would actually do something to the target, and tells the user if not.
    /// </summary>
    private bool CanZap(Entity<SizeRayComponent> ent, EntityUid user, EntityUid target, bool predicted)
    {
        string? failLoc = null;

        if (target == user && !ent.Comp.AllowSelf)
            failLoc = "size-ray-fail-self";
        else
        {
            failLoc = ent.Comp.Mode switch
            {
                SizeRayMode.Grow when !_size.CanAdjust(target, GetStrength(ent)) => "size-ray-fail-max",
                SizeRayMode.Shrink when !_size.CanAdjust(target, -GetStrength(ent)) => "size-ray-fail-min",
                SizeRayMode.Restore when !HasComp<SizeManipulatedComponent>(target) => "size-ray-fail-normal",
                _ => null,
            };
        }

        if (failLoc == null)
            return true;

        var message = Loc.GetString(failLoc, ("target", Identity.Entity(target, EntityManager)));
        if (predicted)
            _popup.PopupClient(message, user, user);
        else
            _popup.PopupEntity(message, user, user);

        return false;
    }

    #endregion

    #region Configuration

    private void OnUseInHand(Entity<SizeRayComponent> ent, ref UseInHandEvent args)
    {
        if (args.Handled)
            return;

        args.Handled = true;

        var next = ent.Comp.Mode switch
        {
            SizeRayMode.Grow => SizeRayMode.Shrink,
            SizeRayMode.Shrink => SizeRayMode.Restore,
            _ => SizeRayMode.Grow,
        };

        SetMode(ent, next, args.User);
    }

    private void OnGetVerbs(Entity<SizeRayComponent> ent, ref GetVerbsEvent<Verb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;

        foreach (var mode in Enum.GetValues<SizeRayMode>())
        {
            var selected = mode;
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString(GetModeLoc(selected)),
                Category = VerbCategory.SelectType,
                Priority = -(int) selected,
                Disabled = ent.Comp.Mode == selected,
                Act = () => SetMode(ent, selected, user),
            });
        }

        for (var i = 0; i < ent.Comp.StrengthSettings.Count; i++)
        {
            var index = i;
            var percent = MathF.Round(ent.Comp.StrengthSettings[index] * 100f);
            args.Verbs.Add(new Verb
            {
                Text = Loc.GetString("size-ray-verb-strength", ("percent", percent)),
                Category = VerbCategory.PowerLevel,
                Priority = -index,
                Disabled = ent.Comp.SelectedStrength == index,
                Act = () =>
                {
                    ent.Comp.SelectedStrength = index;
                    Dirty(ent);
                    _audio.PlayPredicted(ent.Comp.ModeSound, ent, user);
                    _popup.PopupClient(Loc.GetString("size-ray-strength-set", ("percent", percent)), ent, user);
                },
            });
        }
    }

    private void SetMode(Entity<SizeRayComponent> ent, SizeRayMode mode, EntityUid user)
    {
        ent.Comp.Mode = mode;
        Dirty(ent);
        UpdateVisuals(ent);

        _audio.PlayPredicted(ent.Comp.ModeSound, ent, user);
        _popup.PopupClient(Loc.GetString("size-ray-mode-set", ("mode", Loc.GetString(GetModeLoc(mode)))), ent, user);
    }

    private void OnExamined(Entity<SizeRayComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        using (args.PushGroup(nameof(SizeRayComponent)))
        {
            args.PushMarkup(Loc.GetString("size-ray-examine-mode",
                ("mode", Loc.GetString(GetModeLoc(ent.Comp.Mode))),
                ("color", GetModeColor(ent.Comp).ToHex())));

            args.PushMarkup(Loc.GetString("size-ray-examine-strength",
                ("percent", MathF.Round(GetStrength(ent) * 100f))));

            var zaps = 0;
            if (_powerCell.TryGetBatteryFromSlot(ent.Owner, out var battery))
                zaps = (int) MathF.Floor(_battery.GetCharge(battery.Value.AsNullable()) / GetChargeUse(ent));

            args.PushMarkup(Loc.GetString("size-ray-examine-charges", ("count", zaps)));
        }
    }

    #endregion

    #region Helpers

    private void UpdateVisuals(Entity<SizeRayComponent> ent)
    {
        _appearance.SetData(ent, SizeRayVisuals.Mode, ent.Comp.Mode);

        // In-hand sprites are per mode: grow-inhand-left, shrink-inhand-left, ...
        _item.SetHeldPrefix(ent, ent.Comp.Mode.ToString().ToLowerInvariant());
    }

    private float GetStrength(Entity<SizeRayComponent> ent)
    {
        var settings = ent.Comp.StrengthSettings;
        if (settings.Count == 0)
            return 0.1f;

        return settings[Math.Clamp(ent.Comp.SelectedStrength, 0, settings.Count - 1)];
    }

    private float GetChargeUse(Entity<SizeRayComponent> ent)
    {
        if (ent.Comp.Mode == SizeRayMode.Restore)
            return ent.Comp.ChargeUse;

        var step = Math.Clamp(ent.Comp.SelectedStrength, 0, Math.Max(0, ent.Comp.StrengthSettings.Count - 1));
        return ent.Comp.ChargeUse * (1f + ent.Comp.ChargeUsePerStrengthStep * step);
    }

    private static Color GetModeColor(SizeRayComponent comp)
    {
        return comp.Mode switch
        {
            SizeRayMode.Grow => comp.GrowColor,
            SizeRayMode.Shrink => comp.ShrinkColor,
            _ => comp.RestoreColor,
        };
    }

    private static string GetModeLoc(SizeRayMode mode)
    {
        return mode switch
        {
            SizeRayMode.Grow => "size-ray-mode-grow",
            SizeRayMode.Shrink => "size-ray-mode-shrink",
            _ => "size-ray-mode-restore",
        };
    }

    #endregion
}
