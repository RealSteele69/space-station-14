using Content.Shared._ClawCommand.CCVar;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Verbs;
using Robust.Shared.Configuration;
using Robust.Shared.Utility;

namespace Content.Shared.DetailExaminable;

public sealed partial class DetailExaminableSystem : EntitySystem
{
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private IConfigurationManager _cfg = default!; // Claw Command

    private static readonly SpriteSpecifier ExamineIcon =
        new SpriteSpecifier.Texture(new("/Textures/Interface/VerbIcons/examine.svg.192dpi.png"));

    // Claw Command - the same icon in red-pink, so "NSFW Detail" stands apart from "Detail".
    private static readonly SpriteSpecifier NsfwExamineIcon =
        new SpriteSpecifier.Texture(new("/Textures/_ClawCommand/Interface/VerbIcons/examine_nsfw.svg.192dpi.png"));

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<DetailExaminableComponent, GetVerbsEvent<ExamineVerb>>(OnGetExamineVerbs);
    }

    private void OnGetExamineVerbs(Entity<DetailExaminableComponent> ent, ref GetVerbsEvent<ExamineVerb> args)
    {
        if (Identity.Name(args.Target, EntityManager) != MetaData(args.Target).EntityName)
            return;

        var detailsRange = _examine.IsInDetailsRange(args.User, ent);
        var user = args.User;
        var target = ent.Owner;
        var comp = ent.Comp;

        // Claw Command - "Detail" opens the character details window: physical appearance, lore/personality
        // and the two Detail reference images. Sexual interests and their two images are deliberately kept
        // behind a separate "NSFW Detail" button. Both only exist on the client; nothing runs on the server.
        var hasDetail = !string.IsNullOrWhiteSpace(comp.Content)
                        || !string.IsNullOrWhiteSpace(comp.Background)
                        || comp.DetailImages.Count > 0;

        if (hasDetail)
        {
            args.Verbs.Add(new ExamineVerb
            {
                Act = () => RaiseLocalEvent(target, new OpenCharacterDetailsEvent(user, nsfw: false)),
                ClientExclusive = true,
                Text = Loc.GetString("detail-examinable-verb-text"),
                Category = VerbCategory.Examine,
                Priority = 1,
                Disabled = !detailsRange,
                Message = detailsRange ? null : Loc.GetString("detail-examinable-verb-disabled"),
                Icon = ExamineIcon,
            });
        }

        var hasNsfw = !string.IsNullOrWhiteSpace(comp.SexualInterests) || comp.NsfwImages.Count > 0;
        if (hasNsfw && _cfg.GetCVar(ClawCCVars.SexualInterestsEnabled))
        {
            args.Verbs.Add(new ExamineVerb
            {
                Act = () => RaiseLocalEvent(target, new OpenCharacterDetailsEvent(user, nsfw: true)),
                ClientExclusive = true,
                Text = Loc.GetString("detail-examinable-verb-sexual-interests"),
                Category = VerbCategory.Examine,
                Priority = 0,
                Disabled = !detailsRange,
                Message = detailsRange ? null : Loc.GetString("detail-examinable-verb-sexual-interests-disabled"),
                Icon = NsfwExamineIcon,
            });
        }
    }
}
