// SPDX-License-Identifier: AGPL-3.0-or-later

using Content.Server.Administration;
using Content.Server.Administration.Logs;
using Content.Shared.Administration;
using Content.Shared.Database;
using Robust.Shared.Console;

namespace Content.Server._ClawCommand.ReferenceImages;

/// <summary>
/// Claw Command - moderation: removes a player's character reference images.
/// </summary>
[AdminCommand(AdminFlags.Moderator)]
public sealed partial class ClearReferenceImagesCommand : LocalizedCommands
{
    [Dependency] private IAdminLogManager _adminLog = default!;
    [Dependency] private ServerReferenceImageManager _images = default!;
    [Dependency] private IPlayerLocator _locator = default!;

    public override string Command => "clearreferenceimages";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length is < 1 or > 2)
        {
            shell.WriteError(Loc.GetString("cmd-clearreferenceimages-help"));
            return;
        }

        int? slot = null;
        if (args.Length == 2)
        {
            if (!int.TryParse(args[1], out var parsed) || parsed < 0)
            {
                shell.WriteError(Loc.GetString("cmd-clearreferenceimages-bad-slot"));
                return;
            }

            slot = parsed;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null)
        {
            shell.WriteError(Loc.GetString("cmd-clearreferenceimages-no-player", ("player", args[0])));
            return;
        }

        var removed = await _images.ClearImages(located.UserId, slot);

        _adminLog.Add(LogType.CharacterReferenceImage,
            LogImpact.Medium,
            $"{shell.Player?.Name ?? "Server"} cleared {removed} reference image(s) of {located.Username} ({located.UserId}){(slot is { } s ? $" in character slot {s}" : "")}");

        shell.WriteLine(Loc.GetString("cmd-clearreferenceimages-done", ("count", removed), ("player", located.Username)));
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return args.Length switch
        {
            1 => CompletionResult.FromHintOptions(CompletionHelper.SessionNames(), Loc.GetString("cmd-clearreferenceimages-arg-player")),
            2 => CompletionResult.FromHint(Loc.GetString("cmd-clearreferenceimages-arg-slot")),
            _ => CompletionResult.Empty,
        };
    }
}
