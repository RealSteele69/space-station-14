using Content.Server.Shuttles.Components;
using Content.Shared._ClawCommand.ShipWeapons.FireControl;
using Content.Shared._ClawCommand.ShipWeapons.Ships.Components;
using Content.Shared.Shuttles.Components;
using Robust.Server.GameObjects;

namespace Content.Server._ClawCommand.ShipWeapons.Ships.Systems;

/// <summary>
/// Helper queries for ensuring a crewed shuttle is only piloted and gunned by two
/// separate people. Used by <see cref="Content.Server.Shuttles.Systems.ShuttleConsoleSystem"/>
/// and <see cref="Content.Server._ClawCommand.ShipWeapons.FireControl.FireControlSystem"/> to gate
/// dual-console open attempts on grids tagged with <see cref="CrewedShuttleComponent"/>.
/// </summary>
public sealed partial class CrewedShuttleSystem : EntitySystem
{
    [Dependency] private UserInterfaceSystem _ui = default!;

    public bool AnyConsoleActiveByPlayer<T>(Entity<CrewedShuttleComponent?> shuttle, Enum key, EntityUid actor) where T : IComponent
    {
        if (!Resolve(shuttle.Owner, ref shuttle.Comp, false))
            return false;

        var query = EntityQueryEnumerator<T>();

        while (query.MoveNext(out var uid, out _))
        {
            if (Transform(uid).ParentUid != shuttle.Owner)
                continue;

            if (!TryComp<UserInterfaceComponent>(uid, out var ui))
                continue;

            if (_ui.IsUiOpen((uid, ui), key, actor))
                return true;
        }

        return false;
    }

    public bool AnyGunneryConsoleActiveByPlayer(Entity<CrewedShuttleComponent?> shuttle, EntityUid actor)
    {
        return AnyConsoleActiveByPlayer<FireControlConsoleComponent>(shuttle, FireControlConsoleUiKey.Key, actor);
    }

    public bool AnyShuttleConsoleActiveByPlayer(Entity<CrewedShuttleComponent?> shuttle, EntityUid actor)
    {
        return AnyConsoleActiveByPlayer<ShuttleConsoleComponent>(shuttle, ShuttleConsoleUiKey.Key, actor);
    }
}
