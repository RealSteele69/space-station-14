// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration;
using Content.Server.Administration.Managers;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ClawCommand.Ert;

/// <summary>
/// Claw Command - lets moderators and admins stop a running crew ERT vote.
/// </summary>
/// <remarks>
/// Registered for everyone and checked here, because <see cref="AdminCommandAttribute"/> can only require one flag
/// set and this should work for either moderators or admins.
/// </remarks>
[AnyCommand]
public sealed partial class CancelErtVoteCommand : LocalizedEntityCommands
{
    [Dependency] private IAdminManager _admin = default!;
    [Dependency] private ErtVoteSystem _ertVote = default!;

    public override string Command => "cancelert";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (shell.Player is { } player
            && !_admin.HasAdminFlag(player, AdminFlags.Moderator)
            && !_admin.HasAdminFlag(player, AdminFlags.Admin))
        {
            shell.WriteError(Loc.GetString("cmd-cancelert-no-permission"));
            return;
        }

        if (!_ertVote.TryCancelVote(shell.Player))
        {
            shell.WriteError(Loc.GetString("cmd-cancelert-no-vote"));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-cancelert-done"));
    }
}
