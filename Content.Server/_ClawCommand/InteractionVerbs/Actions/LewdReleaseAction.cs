// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server._ClawCommand.Lewd;
using Content.Shared._ClawCommand.InteractionVerbs;
using Content.Shared._ClawCommand.Lewd;
using Content.Shared.Popups;

namespace Content.Server._ClawCommand.InteractionVerbs.Actions;

/// <summary>
///     Claw Command - releases part of the target's <see cref="LewdReservoirComponent"/> onto the floor.
///     Refuses (and tells them) when they're completely drained.
/// </summary>
[Serializable]
public sealed partial class LewdReleaseAction : InteractionAction
{
    public override bool IsAllowed(InteractionArgs ctx, InteractionVerbPrototype proto, VerbDependencies deps)
    {
        return true;
    }

    public override bool CanPerform(InteractionArgs ctx, InteractionVerbPrototype proto, bool beforeDelay, VerbDependencies deps)
    {
        var reservoir = deps.EntMan.System<LewdReservoirSystem>();
        if (!reservoir.EnsureReservoir(ctx.Target))
            return false;

        if (reservoir.HasAnythingLeft(ctx.Target))
            return true;

        // Only say it once, when they try, not again when the do-after would have ended.
        if (beforeDelay)
        {
            deps.EntMan.System<SharedPopupSystem>().PopupEntity(
                Loc.GetString("lewd-release-drained"), ctx.Target, ctx.Target, PopupType.Small);
        }

        return false;
    }

    public override bool Perform(InteractionArgs ctx, InteractionVerbPrototype proto, VerbDependencies deps)
    {
        return deps.EntMan.System<LewdReservoirSystem>().Release(ctx.Target);
    }
}
