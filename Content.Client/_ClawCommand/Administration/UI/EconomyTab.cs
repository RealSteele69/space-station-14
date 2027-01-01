// SPDX-License-Identifier: AGPL-3.0-or-later

using System.Linq;
using System.Numerics;
using Content.Client._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank;
using Content.Shared._ClawCommand.Bank.Events;
using Robust.Client.Graphics;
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
/// clicked (again to flip it), searchable by player, character, ship, model or account id. Each row shows the fleet
/// in one line; clicking it opens the ships one by one (model, in the round or saved, resale). Rows come in
/// pages of <see cref="PageSize"/> so a long list stays quick.</item>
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
    private readonly CheckBox _shipsOnly;
    private readonly Label _summary;
    private readonly Label _topModels;
    private readonly BoxContainer _header;
    private readonly BoxContainer _rows;

    /// <summary>
    /// Players whose ships are opened out, kept across refreshes.
    /// </summary>
    private readonly HashSet<Guid> _expanded = new();

    private const int PageSize = 100;
    private int _limit = PageSize;

    private static readonly Color RowColor = Color.FromHex("#1E2127");
    private static readonly Color RowAltColor = Color.FromHex("#252932");
    private static readonly Color DetailColor = Color.FromHex("#15171C");
    private static readonly Color LiveColor = Color.FromHex("#7BE39A");
    private List<EconomyPlayerInfo> _players = new();
    private bool _playersLoaded;
    private SortBy _sort = SortBy.Worth;
    private bool _descending = true;

    private enum SortBy : byte
    {
        Player,
        Balance,
        Ships,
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
        _search.OnTextChanged += _ => ResetAndRebuild();
        filters.AddChild(_search);
        _onlineOnly = new CheckBox { Text = Loc.GetString("economy-panel-online-only") };
        _onlineOnly.OnToggled += _ => ResetAndRebuild();
        filters.AddChild(_onlineOnly);
        _shipsOnly = new CheckBox { Text = Loc.GetString("economy-panel-ships-only") };
        _shipsOnly.OnToggled += _ => ResetAndRebuild();
        filters.AddChild(_shipsOnly);
        var collapse = new Button { Text = Loc.GetString("economy-panel-collapse-all") };
        collapse.OnPressed += _ =>
        {
            _expanded.Clear();
            RebuildPlayers();
        };
        filters.AddChild(collapse);
        _playersView.AddChild(filters);

        _summary = new Label { FontColorOverride = TotalColor };
        _playersView.AddChild(_summary);
        _topModels = new Label { FontColorOverride = ShipColor, ClipText = true };
        _playersView.AddChild(_topModels);
        _playersView.AddChild(new Label { Text = Loc.GetString("economy-panel-hint"), FontColorOverride = DimColor });

        _header = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 8, Margin = new Thickness(4, 0) };
        _playersView.AddChild(_header);
        _rows = new BoxContainer { Orientation = LayoutOrientation.Vertical, SeparationOverride = 1 };
        _playersView.AddChild(new ScrollContainer
        {
            VerticalExpand = true,
            HorizontalExpand = true,
            HScrollEnabled = false,
            Children = { _rows },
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
        // What the player could actually turn into spesos: the bank plus what their ships would sell for.
        return (row.Balance ?? 0) + row.Resale;
    }

    private IEnumerable<EconomyPlayerInfo> Sorted(IEnumerable<EconomyPlayerInfo> rows)
    {
        IOrderedEnumerable<EconomyPlayerInfo> ordered = _sort switch
        {
            SortBy.Player => _descending ? rows.OrderByDescending(r => r.Name) : rows.OrderBy(r => r.Name),
            SortBy.Balance => _descending ? rows.OrderByDescending(r => r.Balance ?? -1) : rows.OrderBy(r => r.Balance ?? -1),
            SortBy.Ships => _descending ? rows.OrderByDescending(r => r.Ships) : rows.OrderBy(r => r.Ships),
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

        if (_shipsOnly.Pressed && row.Ships == 0)
            return false;

        if (search.Length == 0)
            return true;

        if (row.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
            || row.Character?.Contains(search, StringComparison.OrdinalIgnoreCase) == true
            || row.UserId.ToString().Contains(search, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var ship in row.ShipList)
        {
            if (ship.Name.Contains(search, StringComparison.OrdinalIgnoreCase)
                || ship.Model.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// A new search, filter or sort starts from the first page again.
    /// </summary>
    private void ResetAndRebuild()
    {
        _limit = PageSize;
        RebuildPlayers();
    }

    /// <summary>
    /// The columns, left to right: header text, what it sorts by, and how wide it is. A width of 0 stretches.
    /// </summary>
    private static readonly (string Loc, SortBy? Sort, float Width, float Stretch)[] Columns =
    {
        ("economy-panel-col-rank", null, 56, 0),
        ("economy-panel-col-player", SortBy.Player, 0, 1.1f),
        ("economy-panel-col-character", null, 0, 1f),
        ("economy-panel-col-balance", SortBy.Balance, 100, 0),
        ("economy-panel-col-fleet", SortBy.Ships, 0, 1.6f),
        ("economy-panel-col-resale", SortBy.Resale, 120, 0),
        ("economy-panel-col-worth", SortBy.Worth, 110, 0),
        ("economy-panel-col-seen", SortBy.LastSeen, 118, 0),
    };

    private void RebuildPlayers()
    {
        _header.RemoveAllChildren();
        for (var i = 0; i < Columns.Length; i++)
        {
            Header(i);
        }

        _rows.RemoveAllChildren();
        if (!_playersLoaded)
        {
            _summary.Text = Loc.GetString("economy-panel-loading");
            _topModels.Text = string.Empty;
            return;
        }

        var search = _search.Text.Trim();
        var shown = Sorted(_players.Where(r => Matches(r, search))).ToList();

        _summary.Text = Loc.GetString("economy-panel-summary",
            ("players", shown.Count),
            ("balance", SharedBankSystem.ToSpesoString(shown.Sum(r => r.Balance ?? 0))),
            ("ships", shown.Sum(r => r.Ships)),
            ("value", SharedBankSystem.ToSpesoString(shown.Sum(r => r.Resale))),
            ("worth", SharedBankSystem.ToSpesoString(shown.Sum(Worth))));

        var models = ModelCounts(shown.SelectMany(r => r.ShipList));
        _topModels.Text = models.Count == 0
            ? string.Empty
            : Loc.GetString("economy-panel-top-models", ("models", FleetText(models, 8)));

        var rank = 0;
        foreach (var row in shown)
        {
            if (rank >= _limit)
                break;

            rank++;
            _rows.AddChild(MakeRow(row, rank));
        }

        if (shown.Count > _limit)
        {
            var more = new Button
            {
                Text = Loc.GetString("economy-panel-show-more",
                    ("shown", _limit), ("total", shown.Count), ("page", Math.Min(PageSize, shown.Count - _limit))),
                HorizontalAlignment = HAlignment.Center,
                Margin = new Thickness(0, 6),
            };
            more.OnPressed += _ =>
            {
                _limit += PageSize;
                RebuildPlayers();
            };
            _rows.AddChild(more);
        }
    }

    private Control MakeRow(EconomyPlayerInfo row, int rank)
    {
        var expanded = row.Ships > 0 && _expanded.Contains(row.UserId);
        var block = new BoxContainer { Orientation = LayoutOrientation.Vertical };

        var line = new BoxContainer { Orientation = LayoutOrientation.Horizontal, SeparationOverride = 8, Margin = new Thickness(4, 2) };
        var toggle = row.Ships == 0 ? "  " : expanded ? "\u25be " : "\u25b8 ";
        line.AddChild(Cell(0, string.Concat(toggle, rank.ToString()), DimColor));

        var name = Cell(1, row.Name, row.Online ? OnlineColor : null);
        name.ToolTip = row.UserId.ToString();
        line.AddChild(name);

        line.AddChild(Cell(2, row.Character ?? (row.Online ? Loc.GetString("economy-panel-no-character") : string.Empty), DimColor));
        line.AddChild(Cell(3, row.Balance is { } balance ? SharedBankSystem.ToSpesoString(balance) : Loc.GetString("economy-panel-no-account"),
            row.Balance != null ? MoneyColor : DimColor));

        var fleet = row.Ships == 0
            ? Loc.GetString("economy-panel-no-ships")
            : Loc.GetString("economy-panel-fleet", ("count", row.Ships), ("models", FleetText(ModelCounts(row.ShipList), 3)));
        var fleetCell = Cell(4, fleet, row.Ships > 0 ? ShipColor : DimColor);
        if (row.Ships > 0)
            fleetCell.ToolTip = Loc.GetString("economy-panel-fleet-tooltip", ("models", FleetText(ModelCounts(row.ShipList), int.MaxValue)));
        line.AddChild(fleetCell);

        var resale = Cell(5, SharedBankSystem.ToSpesoString(row.Resale), row.Resale > 0 ? ShipColor : DimColor);
        if (row.Ships > 0)
        {
            resale.ToolTip = Loc.GetString("economy-panel-appraised-tooltip", ("value", SharedBankSystem.ToSpesoString(row.ShipValue)));

            // Ships that can't be sold, and why, so a low figure isn't mistaken for a broken one.
            var unpriced = row.ShipList.Count(s => s.Resale <= 0);
            if (unpriced > 0)
            {
                var unrecorded = row.ShipList.Count(s => s.PriceKind == EconomyShipPrice.Unrecorded && s.Resale <= 0);
                resale.ToolTip = string.Concat(resale.ToolTip, "\n", Loc.GetString("economy-panel-unpriced-tooltip",
                    ("count", unpriced), ("unrecorded", unrecorded)));
            }
        }
        line.AddChild(resale);
        line.AddChild(Cell(6, SharedBankSystem.ToSpesoString(Worth(row)), TotalColor));
        line.AddChild(Cell(7, row.Online
            ? Loc.GetString("economy-panel-online")
            : row.LastSeen == default ? string.Empty : row.LastSeen.ToLocalTime().ToString("yyyy-MM-dd HH:mm"), DimColor));

        var button = new ContainerButton { Children = { line } };
        if (row.Ships > 0)
        {
            button.ToolTip = Loc.GetString(expanded ? "economy-panel-row-collapse" : "economy-panel-row-expand");
            button.OnPressed += _ =>
            {
                if (!_expanded.Remove(row.UserId))
                    _expanded.Add(row.UserId);

                RebuildPlayers();
            };
        }

        block.AddChild(new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = rank % 2 == 0 ? RowAltColor : RowColor },
            Children = { button },
        });

        if (expanded)
            block.AddChild(MakeShips(row));

        return block;
    }

    /// <summary>
    /// The ships of one player, one line each, highest resale first.
    /// </summary>
    private Control MakeShips(EconomyPlayerInfo row)
    {
        var grid = new GridContainer { Columns = 4, HSeparationOverride = 16, VSeparationOverride = 2, HorizontalExpand = true };
        foreach (var loc in new[] { "economy-panel-ship-col-name", "economy-panel-ship-col-model", "economy-panel-ship-col-where", "economy-panel-ship-col-resale" })
        {
            grid.AddChild(new Label { Text = Loc.GetString(loc), FontColorOverride = DimColor });
        }

        foreach (var ship in row.ShipList)
        {
            grid.AddChild(new Label { Text = ship.Name, ClipText = true });

            var model = new Label
            {
                Text = ship.ModelGuessed ? Loc.GetString("economy-panel-model-guessed", ("model", ship.Model)) : ship.Model,
                FontColorOverride = ShipColor,
                ClipText = true,
                MouseFilter = MouseFilterMode.Stop,
            };
            if (ship.ModelGuessed)
                model.ToolTip = Loc.GetString("economy-panel-model-guessed-tooltip");
            grid.AddChild(model);

            grid.AddChild(new Label
            {
                Text = ship.Live
                    ? Loc.GetString("economy-panel-ship-in-round")
                    : Loc.GetString("economy-panel-ship-saved", ("date", ship.SavedAt?.ToLocalTime().ToString("yyyy-MM-dd") ?? "?")),
                FontColorOverride = ship.Live ? LiveColor : DimColor,
            });
            grid.AddChild(ResaleCell(ship));
        }

        return new PanelContainer
        {
            PanelOverride = new StyleBoxFlat { BackgroundColor = DetailColor },
            Margin = new Thickness(28, 0, 4, 4),
            Children = { new BoxContainer { Margin = new Thickness(8, 4), Children = { grid } } },
        };
    }

    /// <summary>
    /// A ship's resale, or (when there is none) the reason, with the amber "no price on record" standing out:
    /// that one is a ship that may well have been paid for.
    /// </summary>
    private static Label ResaleCell(EconomyShipInfo ship)
    {
        var appraised = Loc.GetString("economy-panel-appraised-tooltip", ("value", SharedBankSystem.ToSpesoString(ship.Value)));
        if (ship.Resale > 0)
        {
            return new Label
            {
                Text = SharedBankSystem.ToSpesoString(ship.Resale),
                FontColorOverride = MoneyColor,
                ToolTip = appraised,
                MouseFilter = MouseFilterMode.Stop,
            };
        }

        var (text, color, tip) = ship.PriceKind switch
        {
            EconomyShipPrice.Paid => (Loc.GetString("economy-panel-ship-no-resale-paid"), DimColor,
                Loc.GetString("economy-panel-ship-no-resale-paid-tooltip")),
            EconomyShipPrice.Registered => (Loc.GetString("economy-panel-ship-no-resale-registered"), DimColor,
                Loc.GetString("economy-panel-ship-no-resale-registered-tooltip")),
            EconomyShipPrice.Free => (Loc.GetString("economy-panel-ship-no-resale-free"), DimColor,
                Loc.GetString("economy-panel-ship-no-resale-free-tooltip")),
            _ => (Loc.GetString("economy-panel-ship-no-resale-unrecorded"), WaitingColor,
                ship.ListPrice > 0
                    ? Loc.GetString("economy-panel-ship-no-resale-unrecorded-list",
                        ("price", SharedBankSystem.ToSpesoString(ship.ListPrice)))
                    : Loc.GetString("economy-panel-ship-no-resale-unrecorded-tooltip")),
        };

        return new Label
        {
            Text = text,
            FontColorOverride = color,
            ToolTip = string.Concat(tip, "\n", appraised),
            MouseFilter = MouseFilterMode.Stop,
        };
    }

    /// <summary>
    /// How many of each model, most first.
    /// </summary>
    private static List<(string Model, int Count)> ModelCounts(IEnumerable<EconomyShipInfo> ships)
    {
        return ships
            .GroupBy(s => s.Model)
            .Select(g => (g.Key, g.Count()))
            .OrderByDescending(p => p.Item2)
            .ThenBy(p => p.Key)
            .ToList();
    }

    /// <summary>
    /// "Pioneer ×2, Kestrel, +3 more", showing at most <paramref name="max"/> models.
    /// </summary>
    private static string FleetText(List<(string Model, int Count)> models, int max)
    {
        var parts = new List<string>();
        foreach (var (model, count) in models.Take(max))
        {
            parts.Add(count > 1 ? Loc.GetString("economy-panel-model-count", ("model", model), ("count", count)) : model);
        }

        if (models.Count > max)
            parts.Add(Loc.GetString("economy-panel-model-more", ("count", models.Count - max)));

        return string.Join(", ", parts);
    }

    private void Header(int column)
    {
        var (loc, sort, _, _) = Columns[column];
        var text = Loc.GetString(loc);
        Control control;
        if (sort == null)
        {
            control = new Label { Text = text, StyleClasses = { "LabelHeading" } };
        }
        else
        {
            var button = new Button
            {
                Text = _sort == sort ? Loc.GetString(_descending ? "economy-panel-sort-down" : "economy-panel-sort-up", ("text", text)) : text,
                ToolTip = Loc.GetString("economy-panel-sort-tooltip"),
                ClipText = true,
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

                ResetAndRebuild();
            };
            control = button;
        }

        SizeColumn(control, column);
        _header.AddChild(control);
    }

    private static Label Cell(int column, string text, Color? color)
    {
        var label = new Label { Text = text, ClipText = true, MouseFilter = MouseFilterMode.Stop };
        if (color is { } c)
            label.FontColorOverride = c;

        SizeColumn(label, column);
        return label;
    }

    /// <summary>
    /// Gives a header or cell its column's width, so the header and every row line up.
    /// </summary>
    private static void SizeColumn(Control control, int column)
    {
        var (_, _, width, stretch) = Columns[column];
        if (width > 0)
        {
            control.SetWidth = width;
        }
        else
        {
            control.HorizontalExpand = true;
            control.SizeFlagsStretchRatio = stretch;
            control.MinWidth = 90;
        }
    }

    #endregion
}
