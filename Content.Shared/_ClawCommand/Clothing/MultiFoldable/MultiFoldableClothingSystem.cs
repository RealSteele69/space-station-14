// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Shared.Clothing.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Verbs;
using Robust.Shared.Utility;

namespace Content.Shared._ClawCommand.Clothing.MultiFoldable;

/// <summary>
/// Claw Command - the alt-verbs of <see cref="MultiFoldableClothingComponent"/>.
/// </summary>
public sealed partial class MultiFoldableClothingSystem : EntitySystem
{
    [Dependency] private ClothingSystem _clothing = default!;
    [Dependency] private SharedPopupSystem _popup = default!;

    private static readonly SpriteSpecifier FoldIcon =
        new SpriteSpecifier.Texture(new ResPath("/Textures/Interface/VerbIcons/fold.svg.192dpi.png"));

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<MultiFoldableClothingComponent, GetVerbsEvent<AlternativeVerb>>(OnGetVerbs);
    }

    private void OnGetVerbs(Entity<MultiFoldableClothingComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || args.Hands == null)
            return;

        var user = args.User;
        foreach (var type in ent.Comp.Types)
        {
            args.Verbs.Add(new AlternativeVerb
            {
                Act = () => TryToggleFold(ent, type, user),
                Text = Loc.GetString(type.Name),
                Icon = FoldIcon,
                Priority = type.Priority,
            });
        }
    }

    public void TryToggleFold(Entity<MultiFoldableClothingComponent> ent, FoldableClothingType type, EntityUid? user)
    {
        if (type.Prefix == ent.Comp.ActivatedPrefix)
        {
            SetPrefix(ent, null);
            return;
        }

        if (ent.Comp.ActivatedPrefix != null && type.BlacklistedPrefix == ent.Comp.ActivatedPrefix)
        {
            if (type.BlacklistPopup is { } popup && user != null)
                _popup.PopupClient(Loc.GetString(popup), user.Value, user.Value, PopupType.SmallCaution);

            return;
        }

        SetPrefix(ent, type.Prefix);
    }

    public void SetPrefix(Entity<MultiFoldableClothingComponent> ent, string? prefix)
    {
        ent.Comp.ActivatedPrefix = prefix;
        Dirty(ent);

        _clothing.SetEquippedPrefix(ent.Owner, prefix);
    }
}
