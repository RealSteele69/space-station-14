using Content.Shared.Implants;
using Content.Shared.Stunnable;

namespace Content.Shared._ClawCommand.Stunnable;

/// <summary>
/// Applies <see cref="GetUpComponent"/> from implants to stun durations and stand-up time.
/// </summary>
public sealed class GetUpSystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<GetUpComponent, ImplantRelayEvent<GetStunDurationModifierEvent>>(OnStunDuration);
        SubscribeLocalEvent<GetUpComponent, ImplantRelayEvent<GetStandUpTimeEvent>>(OnStandUpTime);
    }

    private void OnStunDuration(Entity<GetUpComponent> ent, ref ImplantRelayEvent<GetStunDurationModifierEvent> args)
    {
        args.Args.Modifier = MathF.Min(args.Args.Modifier, ent.Comp.Modifier);
        args.Args.ForceAutoStand = true;
    }

    private void OnStandUpTime(Entity<GetUpComponent> ent, ref ImplantRelayEvent<GetStandUpTimeEvent> args)
    {
        var shortened = args.Args.DoAfterTime * ent.Comp.Modifier;
        if (shortened < args.Args.DoAfterTime)
            args.Args.DoAfterTime = shortened;
    }
}
