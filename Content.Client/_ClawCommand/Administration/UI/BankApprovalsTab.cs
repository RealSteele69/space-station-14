// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Client._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Utility;

namespace Content.Client._ClawCommand.Administration.UI;

/// <summary>
/// The "Bank approvals" tab of the admin menu: the ATM deposit requests waiting for staff, each with the player's
/// explanation, and buttons to approve or reject it, with an optional note for the player. Below them, what was
/// approved earlier and hasn't been deposited yet.
/// </summary>
public sealed class BankApprovalsTab : BoxContainer
{
    private static readonly Color WaitingColor = Color.FromHex("#F1C40F");
    private static readonly Color MoneyColor = Color.FromHex("#4FD36B");
    private static readonly Color DimColor = Color.FromHex("#9AA0A8");
    private static readonly Color ApproveColor = Color.FromHex("#3FA34D");
    private static readonly Color RejectColor = Color.FromHex("#C0453B");

    private readonly BankAdminSystem _system;
    private readonly BoxContainer _list;

    /// <summary>
    /// What an admin typed as a note, kept while the list is rebuilt for an update.
    /// </summary>
    private readonly Dictionary<int, string> _notes = new();

    public BankApprovalsTab()
    {
        Orientation = LayoutOrientation.Vertical;
        Margin = new Thickness(6);
        SeparationOverride = 4;
        HorizontalExpand = true;
        VerticalExpand = true;

        _system = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<BankAdminSystem>();

        var header = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 6 };
        header.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-title"),
            StyleClasses = { "LabelHeading" },
            HorizontalExpand = true,
        });
        var refresh = new Button { Text = Loc.GetString("bank-admin-tab-refresh") };
        refresh.OnPressed += _ => _system.Refresh();
        header.AddChild(refresh);
        AddChild(header);

        AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-hint"),
            FontColorOverride = DimColor,
        });

        _list = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 6 };
        AddChild(new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
            Children = { _list },
        });

        _system.RequestsChanged += Rebuild;
        if (_system.Latest is { } latest)
            Rebuild(latest);

        _system.Refresh();
    }

    protected override void VisibilityChanged(bool newVisible)
    {
        base.VisibilityChanged(newVisible);

        if (newVisible)
            _system.Refresh();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _system.RequestsChanged -= Rebuild;

        base.Dispose(disposing);
    }

    private void Rebuild(BankRequestsEvent ev)
    {
        _list.RemoveAllChildren();

        if (ev.Pending.Count == 0)
        {
            _list.AddChild(new Label { Text = Loc.GetString("bank-admin-tab-none"), FontColorOverride = DimColor });
        }

        var waiting = new HashSet<int>();
        foreach (var request in ev.Pending)
        {
            waiting.Add(request.Id);
            _list.AddChild(MakeRequest(request));
        }

        foreach (var id in _notes.Keys.ToList())
        {
            if (!waiting.Contains(id))
                _notes.Remove(id);
        }

        if (ev.Unspent.Count > 0)
        {
            _list.AddChild(new Label
            {
                Text = Loc.GetString("bank-admin-tab-unspent-title"),
                StyleClasses = { "LabelHeading" },
                Margin = new Thickness(0, 8, 0, 0),
            });

            foreach (var approval in ev.Unspent)
            {
                _list.AddChild(MakeUnspent(approval));
            }
        }
    }

    private Control MakeRequest(BankRequestInfo request)
    {
        var box = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 3, Margin = new Thickness(6) };

        var top = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 8 };
        top.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-who", ("id", request.Id), ("player", request.Player), ("character", request.Character)),
            FontColorOverride = WaitingColor,
            HorizontalExpand = true,
        });
        top.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-amount", ("amount", SharedBankSystem.ToSpesoString(request.Amount))),
            FontColorOverride = MoneyColor,
        });
        box.AddChild(top);

        box.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-meta",
                ("where", request.Where),
                ("round", request.Round?.ToString() ?? "?"),
                ("age", FormatAge(request.AgeSeconds)),
                ("deposited", SharedBankSystem.ToSpesoString(request.DepositedSoFar))),
            FontColorOverride = DimColor,
        });

        var reason = new RichTextLabel { HorizontalExpand = true };
        reason.SetMessage(FormattedMessage.FromUnformatted(Loc.GetString("bank-admin-tab-reason", ("reason", request.Reason))));
        box.AddChild(reason);

        var actions = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 6 };
        var note = new LineEdit
        {
            HorizontalExpand = true,
            PlaceHolder = Loc.GetString("bank-admin-tab-note-placeholder"),
            Text = _notes.GetValueOrDefault(request.Id, string.Empty),
        };
        note.OnTextChanged += args => _notes[request.Id] = args.Text;
        actions.AddChild(note);

        var approve = new Button { Text = Loc.GetString("bank-admin-tab-approve"), ModulateSelfOverride = ApproveColor, MinSize = new Vector2(90, 0) };
        approve.OnPressed += _ => Decide(request.Id, true, note.Text);
        actions.AddChild(approve);

        var reject = new Button { Text = Loc.GetString("bank-admin-tab-reject"), ModulateSelfOverride = RejectColor, MinSize = new Vector2(90, 0) };
        reject.OnPressed += _ => Decide(request.Id, false, note.Text);
        actions.AddChild(reject);
        box.AddChild(actions);

        return new PanelContainer
        {
            PanelOverride = new Robust.Client.Graphics.StyleBoxFlat { BackgroundColor = Color.FromHex("#26262E") },
            Children = { box },
        };
    }

    private Control MakeUnspent(BankApprovalInfo approval)
    {
        var line = new RichTextLabel { HorizontalExpand = true, Margin = new Thickness(6, 0, 0, 0) };
        line.SetMessage(FormattedMessage.FromUnformatted(Loc.GetString("bank-admin-tab-unspent-line",
            ("id", approval.Id),
            ("player", approval.Player),
            ("character", approval.Character),
            ("left", SharedBankSystem.ToSpesoString(approval.Left)),
            ("amount", SharedBankSystem.ToSpesoString(approval.Amount)),
            ("reason", approval.Reason))));
        return line;
    }

    private void Decide(int id, bool approve, string note)
    {
        _notes.Remove(id);
        _system.Decide(id, approve, note.Trim());
    }

    private static string FormatAge(int seconds)
    {
        if (seconds < 90)
            return Loc.GetString("bank-admin-tab-age-now");

        if (seconds < 90 * 60)
            return Loc.GetString("bank-admin-tab-age-minutes", ("count", seconds / 60));

        if (seconds < 48 * 3600)
            return Loc.GetString("bank-admin-tab-age-hours", ("count", seconds / 3600));

        return Loc.GetString("bank-admin-tab-age-days", ("count", seconds / 86400));
    }
}
