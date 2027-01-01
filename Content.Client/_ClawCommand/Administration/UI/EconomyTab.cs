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
/// The "Economy" tab of the admin menu, one place for all of it, in two views picked at the top:
/// <list type="bullet">
/// <item>Deposit approvals: the ATM deposit requests waiting for staff, each with the player's explanation and
/// buttons to approve or reject it (with an optional note for the player), then what was approved earlier and
/// hasn't been deposited yet.</item>
/// <item>Players &amp; ships: every player account with its bank balance and ships, ranked by whichever column was
/// clicked (again to flip it), searchable by player, character, ship or account id.</item>
/// </list>
/// It opens on the approvals when any are waiting, otherwise on the players.
/// </summary>
public sealed class EconomyTab : BoxContainer
{
    private static readonly Color ShipColor = Color.FromHex("#5DADE2");
    private static readonly Color TotalColor = Color.FromHex("#F1C40F");
    private static readonly Color OnlineColor = Color.FromHex("#7BE39A");

    private static readonly Color WaitingColor = Color.FromHex("#F1C40F");
    private static readonly Color MoneyColor = Color.FromHex("#4FD36B");
    private static readonly Color DimColor = Color.FromHex("#9AA0A8");
    private static readonly Color ApproveColor = Color.FromHex("#3FA34D");
    private static readonly Color RejectColor = Color.FromHex("#C0453B");

    private readonly BankAdminSystem _system;
    private readonly BoxContainer _list;

    private readonly Button _approvalsButton;
    private readonly Button _playersButton;
    private readonly BoxContainer _approvalsView;
    private readonly BoxContainer _playersView;

    /// <summary>
    /// The players view is on show. Null until the player picks one: then it follows whether requests are waiting.
    /// </summary>
    private bool? _showPlayers;

    private int _waiting;

    private readonly LineEdit _search;
    private readonly CheckBox _onlineOnly;
    private readonly Label _summary;
    private readonly GridContainer _grid;
    private List<EconomyPlayerInfo> _players = new();
    private bool _playersLoaded;
    private SortBy _sort = SortBy.Worth;
    private bool _descending = true;

    private enum SortBy : byte
    {
        Player,
        Balance,
        Ships,
        ShipValue,
        Resale,
        Worth,
        LastSeen,
    }

    /// <summary>
    /// What an admin typed as a note, kept while the list is rebuilt for an update.
    /// </summary>
    private readonly Dictionary<int, string> _notes = new();

    public EconomyTab()
    {
        Orientation = LayoutOrientation.Vertical;
        Margin = new Thickness(6);
        SeparationOverride = 4;
        HorizontalExpand = true;
        VerticalExpand = true;

        _system = IoCManager.Resolve<IEntitySystemManager>().GetEntitySystem<BankAdminSystem>();

        // Which view, and Refresh (for whichever is showing).
        var header = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 4 };
        _approvalsButton = new Button { ToggleMode = true, StyleClasses = { "OpenRight" }, MinSize = new Vector2(200, 30) };
        _approvalsButton.OnPressed += _ => ShowPlayers(false);
        header.AddChild(_approvalsButton);
        _playersButton = new Button { ToggleMode = true, StyleClasses = { "OpenLeft" }, MinSize = new Vector2(200, 30), Text = Loc.GetString("economy-tab-view-players") };
        _playersButton.OnPressed += _ => ShowPlayers(true);
        header.AddChild(_playersButton);
        header.AddChild(new Control { HorizontalExpand = true });
        var refresh = new Button { Text = Loc.GetString("bank-admin-tab-refresh") };
        refresh.OnPressed += _ =>
        {
            _system.Refresh();
            _system.RefreshOverview();
        };
        header.AddChild(refresh);
        AddChild(header);

        // Deposit approvals.
        _approvalsView = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 4, VerticalExpand = true };
        _approvalsView.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-title"),
            StyleClasses = { "LabelHeading" },
        });
        _approvalsView.AddChild(new Label
        {
            Text = Loc.GetString("bank-admin-tab-hint"),
            FontColorOverride = DimColor,
        });

        _list = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 6 };
        _approvalsView.AddChild(new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
            Children = { _list },
        });
        AddChild(_approvalsView);

        // Players and ships.
        _playersView = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 4, VerticalExpand = true };
        var filters = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 6 };
        _search = new LineEdit { PlaceHolder = Loc.GetString("economy-panel-search"), HorizontalExpand = true };
        _search.OnTextChanged += _ => RebuildPlayers();
        filters.AddChild(_search);
        _onlineOnly = new CheckBox { Text = Loc.GetString("economy-panel-online-only") };
        _onlineOnly.OnToggled += _ => RebuildPlayers();
        filters.AddChild(_onlineOnly);
        _playersView.AddChild(filters);

        _summary = new Label { FontColorOverride = TotalColor };
        _playersView.AddChild(_summary);
        _playersView.AddChild(new Label { Text = Loc.GetString("economy-panel-hint"), FontColorOverride = DimColor });

        _grid = new GridContainer { Columns = 9, HSeparationOverride = 12, VSeparationOverride = 2, HorizontalExpand = true };
        _playersView.AddChild(new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
            Children = { _grid },
        });
        AddChild(_playersView);

        _system.RequestsChanged += Rebuild;
        _system.OverviewChanged += OnOverview;
        if (_system.Latest is { } latest)
            Rebuild(latest);

        if (_system.LatestOverview is { } overview)
            OnOverview(overview);

        UpdateView();
        RebuildPlayers();
        _system.Refresh();
    }

    protected override void VisibilityChanged(bool newVisible)
    {
        base.VisibilityChanged(newVisible);

        if (!newVisible)
            return;

        _system.Refresh();
        _system.RefreshOverview();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _system.RequestsChanged -= Rebuild;
            _system.OverviewChanged -= OnOverview;
        }

        base.Dispose(disposing);
    }

    #region Views

    private void ShowPlayers(bool players)
    {
        _showPlayers = players;
        UpdateView();
    }

    private void UpdateView()
    {
        var players = _showPlayers ?? _waiting == 0;
        _approvalsView.Visible = !players;
        _playersView.Visible = players;
        _approvalsButton.Pressed = !players;
        _playersButton.Pressed = players;
        _approvalsButton.Text = _waiting > 0
            ? Loc.GetString("economy-tab-view-approvals-count", ("count", _waiting))
            : Loc.GetString("economy-tab-view-approvals");
        _approvalsButton.ModulateSelfOverride = _waiting > 0 ? WaitingColor : null;
    }

    #endregion

    #region Deposit approvals

    private void Rebuild(BankRequestsEvent ev)
    {
        _list.RemoveAllChildren();
        _waiting = ev.Pending.Count;
        UpdateView();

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

    #endregion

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

    #region Players and ships

    private void OnOverview(EconomyOverviewEvent ev)
    {
        _players = ev.Players;
        _playersLoaded = true;
        RebuildPlayers();
    }

    private static int Worth(EconomyPlayerInfo row)
    {
        return (row.Balance ?? 0) + row.ShipValue;
    }

    private IEnumerable<EconomyPlayerInfo> Sorted(IEnumerable<EconomyPlayerInfo> rows)
    {
        IOrderedEnumerable<EconomyPlayerInfo> ordered = _sort switch
        {
            SortBy.Player => _descending ? rows.OrderByDescending(r => r.Name) : rows.OrderBy(r => r.Name),
            SortBy.Balance => _descending ? rows.OrderByDescending(r => r.Balance ?? -1) : rows.OrderBy(r => r.Balance ?? -1),
            SortBy.Ships => _descending ? rows.OrderByDescending(r => r.Ships) : rows.OrderBy(r => r.Ships),
            SortBy.ShipValue => _descending ? rows.OrderByDescending(r => r.ShipValue) : rows.OrderBy(r => r.ShipValue),
            SortBy.Resale => _descending ? rows.OrderByDescending(r => r.Resale) : rows.OrderBy(r => r.Resale),
            SortBy.LastSeen => _descending
                ? rows.OrderByDescending(r => r.Online).ThenByDescending(r => r.LastSeen)
                : rows.OrderBy(r => r.Online).ThenBy(r => r.LastSeen),
            _ => _descending ? rows.OrderByDescending(Worth) : rows.OrderBy(Worth),
        };

        return ordered.ThenBy(r => r.Name);
    }

    private bool Matches(EconomyPlayerInfo row, string search)
    {
        if (_onlineOnly.Pressed && !row.Online)
            return false;

        if (search.Length == 0)
            return true;

        return row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
               || row.Character?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
               || row.ShipNames.Contains(search, StringComparison.OrdinalIgnoreCase)
               || row.UserId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase);
    }

    private void RebuildPlayers()
    {
        _grid.RemoveAllChildren();

        Header("economy-panel-col-rank", null);
        Header("economy-panel-col-player", SortBy.Player);
        Header("economy-panel-col-character", null);
        Header("economy-panel-col-balance", SortBy.Balance);
        Header("economy-panel-col-ships", SortBy.Ships);
        Header("economy-panel-col-ship-value", SortBy.ShipValue);
        Header("economy-panel-col-resale", SortBy.Resale);
        Header("economy-panel-col-worth", SortBy.Worth);
        Header("economy-panel-col-seen", SortBy.LastSeen);

        if (!_playersLoaded)
        {
            _summary.Text = Loc.GetString("economy-panel-loading");
            return;
        }

        var search = _search.Text.Trim();
        var shown = Sorted(_players.Where(r => Matches(r, search))).ToList();

        _summary.Text = Loc.GetString("economy-panel-summary",
            ("players", shown.Count),
            ("balance", SharedBankSystem.ToSpesoString(shown.Sum(r => r.Balance ?? 0))),
            ("ships", shown.Sum(r => r.Ships)),
            ("value", SharedBankSystem.ToSpesoString(shown.Sum(r => r.ShipValue))),
            ("worth", SharedBankSystem.ToSpesoString(shown.Sum(Worth))));

        var rank = 0;
        foreach (var row in shown)
        {
            rank++;
            Cell(rank.ToString(), DimColor);

            var name = Cell(row.Name, row.Online ? OnlineColor : null);
            name.ToolTip = row.UserId.ToString();

            Cell(row.Character ?? (row.Online ? Loc.GetString("economy-panel-no-character") : string.Empty), DimColor);
            Cell(row.Balance is { } balance ? SharedBankSystem.ToSpesoString(balance) : Loc.GetString("economy-panel-no-account"),
                row.Balance != null ? MoneyColor : DimColor);

            var ships = Cell(row.Ships.ToString(), row.Ships > 0 ? ShipColor : DimColor);
            ships.ToolTip = row.ShipNames.Length > 0 ? row.ShipNames : null;

            Cell(SharedBankSystem.ToSpesoString(row.ShipValue), row.ShipValue > 0 ? ShipColor : DimColor);
            Cell(SharedBankSystem.ToSpesoString(row.Resale), row.Resale > 0 ? ShipColor : DimColor);
            Cell(SharedBankSystem.ToSpesoString(Worth(row)), TotalColor);
            Cell(row.Online
                ? Loc.GetString("economy-panel-online")
                : row.LastSeen == default ? string.Empty : row.LastSeen.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), DimColor);
        }
    }

    private void Header(string loc, SortBy? sort)
    {
        var text = Loc.GetString(loc);
        if (sort == null)
        {
            _grid.AddChild(new Label { Text = text, StyleClasses = { "LabelHeading" } });
            return;
        }

        var button = new Button
        {
            Text = _sort == sort ? Loc.GetString(_descending ? "economy-panel-sort-down" : "economy-panel-sort-up", ("text", text)) : text,
            ToolTip = Loc.GetString("economy-panel-sort-tooltip"),
        };
        var by = sort.Value;
        button.OnPressed += _ =>
        {
            if (_sort == by)
            {
                _descending = !_descending;
            }
            else
            {
                _sort = by;
                _descending = by != SortBy.Player;
            }

            RebuildPlayers();
        };
        _grid.AddChild(button);
    }

    private Label Cell(string text, Color? color)
    {
        var label = new Label { Text = text, ClipText = true, MouseFilter = MouseFilterMode.Stop };
        if (color is { } c)
            label.FontColorOverride = c;

        _grid.AddChild(label);
        return label;
    }

    #endregion
}
