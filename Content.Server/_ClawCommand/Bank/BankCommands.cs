// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using Content.Server.Administration;
using Content.Shared._ClawCommand.Bank;
using Content.Shared.Administration;
using Robust.Shared.Console;

namespace Content.Server._ClawCommand.Bank;

/// <summary>
/// Shows an online player's personal bank balance and this round's deposits.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class BankBalanceCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private BankSystem _bank = default!;

    public override string Command => "bankbalance";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 1)
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null)
        {
            shell.WriteError(Loc.GetString("cmd-bankbalance-no-player", ("name", args[0])));
            return;
        }

        if (!_bank.TryGetBalance(located.UserId, out var balance))
        {
            shell.WriteError(Loc.GetString("cmd-bankbalance-offline", ("name", located.Username)));
            return;
        }

        shell.WriteLine(Loc.GetString("cmd-bankbalance-line",
            ("name", located.Username),
            ("balance", SharedBankSystem.ToSpesoString(balance)),
            ("deposited", SharedBankSystem.ToSpesoString(_bank.GetDepositedThisRound(located.UserId))),
            ("allowance", SharedBankSystem.ToSpesoString(_bank.GetDepositAllowance(located.UserId))),
            ("credit", SharedBankSystem.ToSpesoString(_bank.GetApprovedCredit(located.UserId)))));
    }
}

/// <summary>
/// Adds to (or takes from, with a negative amount) an online player's balance.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class BankAdjustCommand : LocalizedEntityCommands
{
    [Dependency] private IPlayerLocator _locator = default!;
    [Dependency] private BankSystem _bank = default!;

    public override string Command => "bankadjust";

    public override async void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        if (args.Length != 2 || !int.TryParse(args[1], out var delta))
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var located = await _locator.LookupIdByNameOrIdAsync(args[0]);
        if (located == null)
        {
            shell.WriteError(Loc.GetString("cmd-bankbalance-no-player", ("name", args[0])));
            return;
        }

        if (!_bank.TryAdjustBalance(located.UserId, delta))
        {
            shell.WriteError(Loc.GetString("cmd-bankadjust-failed"));
            return;
        }

        _bank.TryGetBalance(located.UserId, out var balance);
        _bank.ReportAdminBalanceAdjustment(shell.Player?.Name ?? "server console", located.Username, delta, balance);
        shell.WriteLine(Loc.GetString("cmd-bankadjust-done",
            ("name", located.Username),
            ("balance", SharedBankSystem.ToSpesoString(balance))));
    }
}

/// <summary>
/// Lists the ATM deposit requests waiting for a staff decision.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class BankRequestsCommand : LocalizedEntityCommands
{
    [Dependency] private BankSystem _bank = default!;

    public override string Command => "bankrequests";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        var any = false;
        foreach (var request in _bank.PendingDepositRequests.OrderBy(r => r.Id))
        {
            any = true;
            shell.WriteLine(Loc.GetString("cmd-bankrequests-line",
                ("id", request.Id),
                ("player", request.UserName),
                ("character", request.CharacterName),
                ("amount", SharedBankSystem.ToSpesoString(request.Amount)),
                ("deposited", SharedBankSystem.ToSpesoString(request.DepositedSoFar)),
                ("where", request.Where),
                ("round", request.RoundId?.ToString() ?? "?"),
                ("reason", request.Reason)));
        }

        if (!any)
            shell.WriteLine(Loc.GetString("cmd-bankrequests-none"));

        // Approved earlier and not used up yet: these stay with the player until they deposit them.
        foreach (var approval in _bank.UnspentDepositApprovals.OrderBy(r => r.Id))
        {
            shell.WriteLine(Loc.GetString("cmd-bankrequests-unspent",
                ("id", approval.Id),
                ("player", approval.UserName),
                ("left", SharedBankSystem.ToSpesoString(approval.Remaining)),
                ("amount", SharedBankSystem.ToSpesoString(approval.Amount)),
                ("reason", approval.Reason)));
        }
    }
}

/// <summary>
/// Approves an ATM deposit request: the player may deposit that much more, whenever they get to it.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class BankApproveCommand : LocalizedEntityCommands
{
    [Dependency] private BankSystem _bank = default!;

    public override string Command => "bankapprove";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        BankDecision.Run(shell, args, _bank, approve: true);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return BankDecision.Complete(args, _bank);
    }
}

/// <summary>
/// Denies an ATM deposit request.
/// </summary>
[AdminCommand(AdminFlags.Admin)]
public sealed partial class BankDenyCommand : LocalizedEntityCommands
{
    [Dependency] private BankSystem _bank = default!;

    public override string Command => "bankdeny";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        BankDecision.Run(shell, args, _bank, approve: false);
    }

    public override CompletionResult GetCompletion(IConsoleShell shell, string[] args)
    {
        return BankDecision.Complete(args, _bank);
    }
}

internal static class BankDecision
{
    public static void Run(IConsoleShell shell, string[] args, BankSystem bank, bool approve)
    {
        if (args.Length < 1 || !int.TryParse(args[0], out var id))
        {
            shell.WriteError(Loc.GetString("shell-wrong-arguments-number"));
            return;
        }

        var note = args.Length > 1 ? string.Join(' ', args[1..]) : null;
        var staff = shell.Player?.Name ?? "server console";

        if (!bank.TryResolveDepositRequest(id, approve, staff, note, out var request) || request == null)
        {
            shell.WriteError(Loc.GetString("cmd-bankdecision-unknown", ("id", id)));
            return;
        }

        shell.WriteLine(Loc.GetString(approve ? "cmd-bankapprove-done" : "cmd-bankdeny-done",
            ("id", id),
            ("player", request.UserName),
            ("amount", SharedBankSystem.ToSpesoString(request.Amount))));
    }

    public static CompletionResult Complete(string[] args, BankSystem bank)
    {
        if (args.Length != 1)
            return CompletionResult.FromHint(Loc.GetString("cmd-bankdecision-note-hint"));

        var options = new List<CompletionOption>();
        foreach (var request in bank.PendingDepositRequests)
        {
            options.Add(new CompletionOption(request.Id.ToString(),
                $"{request.UserName}: {SharedBankSystem.ToSpesoString(request.Amount)}"));
        }

        return CompletionResult.FromHintOptions(options, Loc.GetString("cmd-bankdecision-id-hint"));
    }
}
