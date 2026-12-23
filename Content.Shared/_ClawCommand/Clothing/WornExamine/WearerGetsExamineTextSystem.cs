// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Text;
using Content.Shared.Clothing.Components;
using Content.Shared.Contraband;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Inventory;
using Content.Shared.Inventory.Events;

namespace Content.Shared._ClawCommand.Clothing.WornExamine;

/// <summary>
/// Claw Command - adds the examine lines of <see cref="WearerGetsExamineTextComponent"/> items to whoever wears them.
/// </summary>
public sealed partial class WearerGetsExamineTextSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<WearerGetsExamineTextComponent, GotEquippedEvent>(OnEquipped);
        SubscribeLocalEvent<WearerGetsExamineTextComponent, GotUnequippedEvent>(OnUnequipped);
        SubscribeLocalEvent<WearerGetsExamineTextComponent, ExaminedEvent>(OnItemExamined);
        SubscribeLocalEvent<WornExamineTextComponent, ExaminedEvent>(OnWearerExamined);
    }

    private void OnEquipped(Entity<WearerGetsExamineTextComponent> ent, ref GotEquippedEvent args)
    {
        if (!ent.Comp.PocketEvident && !IsWornProperly(ent.Owner, args.SlotFlags))
            return;

        ent.Comp.Wearer = args.EquipTarget;
        Dirty(ent);

        var holder = EnsureComp<WornExamineTextComponent>(args.EquipTarget);
        if (holder.Sources.Add(ent.Owner))
            Dirty(args.EquipTarget, holder);
    }

    private void OnUnequipped(Entity<WearerGetsExamineTextComponent> ent, ref GotUnequippedEvent args)
    {
        if (ent.Comp.Wearer is not { } wearer)
            return;

        ent.Comp.Wearer = null;
        Dirty(ent);

        if (!TryComp<WornExamineTextComponent>(wearer, out var holder) || !holder.Sources.Remove(ent.Owner))
            return;

        if (holder.Sources.Count == 0)
            RemCompDeferred<WornExamineTextComponent>(wearer);
        else
            Dirty(wearer, holder);
    }

    private void OnWearerExamined(Entity<WornExamineTextComponent> ent, ref ExaminedEvent args)
    {
        foreach (var source in ent.Comp.Sources)
        {
            if (!TryComp<WearerGetsExamineTextComponent>(source, out var item) || item.Wearer != ent.Owner)
                continue;

            var worn = TryComp<ClothingComponent>(source, out var clothing)
                       && clothing.InSlotFlag is { } slot
                       && IsWornProperly(source, slot);

            args.PushMarkup(BuildWearerLine((source, item), !worn, ent.Owner));
        }
    }

    private void OnItemExamined(Entity<WearerGetsExamineTextComponent> ent, ref ExaminedEvent args)
    {
        var currentlyWorn = ent.Comp.Wearer != null;
        var text = new StringBuilder(Loc.GetString(currentlyWorn ? "obvious-on-item-currently" : "obvious-on-item",
            ("used", Loc.GetString(ent.Comp.PocketEvident ? "obvious-reveal-pockets" : "obvious-reveal-default")),
            ("thing", Loc.GetString(ent.Comp.Category)),
            ("me", Identity.Entity(ent, EntityManager))));

        if (ent.Comp.WarnExamine)
        {
            if (!currentlyWorn && TryComp<ContrabandComponent>(ent, out var contraband))
            {
                var contraLoc = "obvious-on-item-contra-" + contraband.Severity;
                if (Loc.HasString(contraLoc))
                    text.Append(' ').Append(Loc.GetString(contraLoc));
            }

            var wearer = ent.Comp.Wearer ?? args.Examiner;
            text.Append('\n').Append(Loc.GetString("obvious-on-item-for-others",
                ("will", currentlyWorn ? "can" : "will"),
                ("output", BuildWearerLine(ent, false, wearer))));
        }

        args.PushMarkup(text.ToString());
    }

    private bool IsWornProperly(EntityUid item, SlotFlags slot)
    {
        return TryComp<ClothingComponent>(item, out var clothing) && (clothing.Slots & slot) != SlotFlags.NONE;
    }

    private string BuildWearerLine(Entity<WearerGetsExamineTextComponent> ent, bool carriedOnly, EntityUid wearer)
    {
        var user = Identity.Entity(wearer, EntityManager);
        var name = Identity.Name(wearer, EntityManager);
        var thing = Loc.GetString(ent.Comp.Category);
        var type = Loc.GetString(ent.Comp.Specifier);
        var specifier = ent.Comp.Specifier.ToString();
        var shortType = specifier[(specifier.LastIndexOf('-') + 1)..];

        var prefix = Loc.GetString(carriedOnly ? "obvious-prefix-default" : ent.Comp.PrefixExamineOnWearer,
            ("user", user),
            ("name", name),
            ("thing", thing),
            ("type", type));
        var suffix = Loc.GetString(ent.Comp.ExamineOnWearer,
            ("user", user),
            ("name", name),
            ("thing", thing),
            ("type", type),
            ("short-type", shortType));

        return prefix + " " + suffix;
    }
}
