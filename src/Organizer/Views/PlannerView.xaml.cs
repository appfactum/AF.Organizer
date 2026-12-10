using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Views;

/// <summary>
/// Jahresplaner: links Januar–Juni, rechts Juli–Dezember. Jede Spalte ein Monat,
/// jede Zeile ein Tag. Zeiträume erscheinen als farbige Balken (Legende = Kennzeichnungen).
/// </summary>
public partial class PlannerView : UserControl, ISection
{
    sealed class Cell
    {
        public required Border Border { get; init; }
        public required UniformGrid Bars { get; init; }
        public required Rectangle Overlay { get; init; }
        public List<PlannerEvent> Events { get; } = new();
    }

    int _year = DateTime.Today.Year;
    readonly Dictionary<DateTime, Cell> _cells = new();
    List<PlannerEvent> _events = new();
    DateTime? _dragStart, _dragEnd;
    DateTime? _selStart, _selEnd;
    PlannerEvent? _selected;
    bool _dragging;
    readonly StackPanel _toolbar;
    readonly DockPanel _selectionInfo = new() { Margin = new Thickness(0, 8, 0, 0), MinHeight = 26 };

    public PlannerView()
    {
        InitializeComponent();
        _toolbar = BuildToolbar();
        Book.PreviousPage += (_, _) => PageBack();
        Book.NextPage += (_, _) => PageForward();
    }

    public string Title => T("Planer");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    StackPanel BuildToolbar()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var prev = new Button { Content = "◀", Style = (Style)FindResource("ToolTextButton"), ToolTip = new SuperTip(T("Vorjahr"), T("Zeigt den Planer des vorherigen Jahres."), null, "Bild↑") };
        prev.Click += (_, _) => Book.FlipBackward();
        var thisYear = new Button { Content = T("Dieses Jahr"), Style = (Style)FindResource("ToolTextButton"),
            ToolTip = new SuperTip(T("Dieses Jahr"), T("Springt zurück zum aktuellen Jahr."), null, "Strg+T") };
        thisYear.Click += (_, _) => GoToday();
        var next = new Button { Content = "▶", Style = (Style)FindResource("ToolTextButton"), ToolTip = new SuperTip(T("Folgejahr"), T("Zeigt den Planer des nächsten Jahres."), null, "Bild↓") };
        next.Click += (_, _) => Book.FlipForward();
        var add = new Button { Content = T("＋ Neuer Zeitraum"), Style = (Style)FindResource("ToolTextButton"), Margin = new Thickness(18, 0, 0, 0),
            ToolTip = new SuperTip(T("Neuer Zeitraum"), T("Legt einen Zeitraum (Urlaub, Reise, Konferenz …) für die markierten Tage an."), T("Schneller: mit gedrückter Maustaste über die Tage ziehen – beim Loslassen öffnet sich der Dialog."), "Strg+N") };
        add.Click += (_, _) => NewItem();
        panel.Children.Add(prev);
        panel.Children.Add(thisYear);
        panel.Children.Add(next);
        panel.Children.Add(add);
        return panel;
    }

    // ------------------------------------------------------------ ISection

    public void Refresh() => Render();

    public void NewItem()
    {
        DateTime start, end;
        if (_selStart is DateTime s && _selEnd is DateTime e)
        {
            (start, end) = s <= e ? (s, e) : (e, s);
        }
        else
        {
            start = _year == DateTime.Today.Year ? DateTime.Today : new DateTime(_year, 1, 1);
            end = start;
        }
        NewEvent(start, end);
    }

    public void EditSelected()
    {
        if (_selected != null) EditEvent(_selected);
    }

    public void DeleteSelected()
    {
        if (_selected == null) return;
        if (!Ui.Confirm(F("Zeitraum „{0}“ ({1:dd.MM.} – {2:dd.MM.yyyy}) wirklich löschen?", _selected.Title, _selected.StartDate, _selected.EndDate))) return;
        AppServices.Repo.DeletePlannerEvent(_selected.Id);
        _selected = null;
        Render();
    }

    public void GoToday()
    {
        _year = DateTime.Today.Year;
        Render();
    }

    public void PageBack()
    {
        _year--;
        ClearSelection();
        Render();
    }

    public void PageForward()
    {
        _year++;
        ClearSelection();
        Render();
    }

    public void Flush() { }

    public void ShowItem(int id, DateTime? date)
    {
        if (date is DateTime d) _year = d.Year;
        Render();
        _selected = _events.FirstOrDefault(e => e.Id == id);
        if (_selected != null) EditEvent(_selected);
    }

    public void Reveal(int id)
    {
        var ev = AppServices.Repo.GetPlannerEvent(id);
        if (ev == null) return;
        _year = ev.StartDate.Year;
        Render();
        _selected = _events.FirstOrDefault(e => e.Id == id);
        _selStart = ev.StartDate.Date;
        _selEnd = ev.EndDate.Date;
        PaintEvents();
        UpdateSelectionOverlay();
        UpdateSelectionInfo();
        Status(F("{0}: {1} ({2:dd.MM.} – {3:dd.MM.yyyy})", Display(ev.Kind), ev.Title, ev.StartDate, ev.EndDate));
    }

    void Status(string message) => StatusChanged?.Invoke(this, message);

    // ------------------------------------------------------------ Darstellung

    void Render()
    {
        _cells.Clear();
        _events = AppServices.Repo.GetPlannerEvents(_year);
        if (_selected != null) _selected = _events.FirstOrDefault(e => e.Id == _selected.Id);

        Book.LeftHeader = F("Planer {0} · Januar – Juni", _year);
        Book.RightHeader = F("Juli – Dezember {0}", _year);
        Book.LeftContent = BuildHalf(1);

        var right = new DockPanel();
        var legend = BuildLegend();
        DockPanel.SetDock(legend, Dock.Bottom);
        right.Children.Add(legend);
        if (_selectionInfo.Parent is Panel oldParent) oldParent.Children.Remove(_selectionInfo);
        DockPanel.SetDock(_selectionInfo, Dock.Bottom);
        right.Children.Add(_selectionInfo);
        right.Children.Add(BuildHalf(7));
        Book.RightContent = right;

        PaintEvents();
        UpdateSelectionOverlay();
        UpdateSelectionInfo();
        Status(F("{0} Zeiträume im Jahr {1} · Zeitraum markieren: mit gedrückter Maustaste über die Tage ziehen", _events.Count, _year));
    }

    FrameworkElement BuildHalf(int firstMonth)
    {
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        for (int m = 0; m < 6; m++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(22) });
        for (int d = 0; d < 31; d++)
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        // Tagesnummern
        for (int d = 1; d <= 31; d++)
        {
            var num = new TextBlock
            {
                Text = d.ToString(), FontSize = 10, Foreground = Palette.InkSoft,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 4, 0)
            };
            Grid.SetRow(num, d);
            grid.Children.Add(num);
        }

        var today = DateTime.Today;
        for (int m = 0; m < 6; m++)
        {
            int month = firstMonth + m;
            var head = new TextBlock
            {
                Text = new DateTime(_year, month, 1).ToString("MMMM"),
                FontFamily = Ui.HeadFont, FontStyle = FontStyles.Italic, FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            if (_year == today.Year && month == today.Month)
            {
                head.FontWeight = FontWeights.Bold;
                head.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");
            }
            Grid.SetColumn(head, m + 1);
            grid.Children.Add(head);

            int days = DateTime.DaysInMonth(_year, month);
            for (int d = 1; d <= 31; d++)
            {
                var border = new Border
                {
                    BorderBrush = Palette.Rule,
                    BorderThickness = new Thickness(1, d == 1 ? 1 : 0, 0, 1)
                };
                Grid.SetRow(border, d);
                Grid.SetColumn(border, m + 1);
                grid.Children.Add(border);

                if (d > days)
                {
                    border.Background = Palette.InvalidDay;
                    continue;
                }

                var date = new DateTime(_year, month, d);
                bool holiday = Holidays.IsHoliday(date);
                border.Background = holiday ? Palette.HolidayCell : Dates.IsWeekend(date) ? Palette.Weekend : Brushes.Transparent;
                border.Tag = date;
                border.Cursor = Cursors.Cross;

                var inner = new Grid();
                inner.Children.Add(new TextBlock
                {
                    Text = date.ToString("ddd")[..2], FontSize = 8.5, Foreground = Palette.Rule,
                    HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, 0, 2, 0)
                });
                var bars = new UniformGrid { Rows = 1, Margin = new Thickness(1, 0, 1, 0) };
                inner.Children.Add(bars);
                var overlay = new Rectangle { Visibility = Visibility.Hidden, Opacity = 0.35, IsHitTestVisible = false };
                overlay.SetResourceReference(Shape.FillProperty, "SectionAccentBrush");
                inner.Children.Add(overlay);
                if (date == today)
                {
                    var mark = new Rectangle { StrokeThickness = 2, IsHitTestVisible = false };
                    mark.SetResourceReference(Shape.StrokeProperty, "SectionAccentBrush");
                    inner.Children.Add(mark);
                }
                border.Child = inner;

                border.MouseLeftButtonDown += Cell_MouseLeftButtonDown;
                border.MouseEnter += Cell_MouseEnter;
                AttachLinkDrop(border, date);
                _cells[date] = new Cell { Border = border, Bars = bars, Overlay = overlay };
            }
        }
        return grid;
    }

    FrameworkElement BuildLegend()
    {
        var wrap = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
        foreach (var key in PlannerKeys.All)
        {
            var item = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 14, 2) };
            item.Children.Add(new Border
            {
                Width = 16, Height = 12, Background = key.Brush, BorderBrush = Palette.Rule,
                BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center
            });
            item.Children.Add(new TextBlock { Text = key.DisplayName, FontSize = 11.5, Foreground = Palette.Ink });
            wrap.Children.Add(item);
        }
        var holidayItem = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 14, 2) };
        holidayItem.Children.Add(new Border
        {
            Width = 16, Height = 12, Background = Palette.HolidayCell, BorderBrush = Palette.Rule,
            BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center
        });
        holidayItem.Children.Add(new TextBlock { Text = T("Feiertag"), FontSize = 11.5, Foreground = Palette.Ink });
        wrap.Children.Add(holidayItem);
        return wrap;
    }

    void PaintEvents()
    {
        foreach (var cell in _cells.Values)
        {
            cell.Events.Clear();
            cell.Bars.Children.Clear();
        }

        var first = new DateTime(_year, 1, 1);
        var last = new DateTime(_year, 12, 31);
        foreach (var ev in _events)
        {
            var from = ev.StartDate.Date < first ? first : ev.StartDate.Date;
            var to = ev.EndDate.Date > last ? last : ev.EndDate.Date;
            for (var d = from; d <= to; d = d.AddDays(1))
                if (_cells.TryGetValue(d, out var cell)) cell.Events.Add(ev);
        }

        foreach (var (date, cell) in _cells)
        {
            foreach (var ev in cell.Events)
            {
                bool showTitle = date == ev.StartDate.Date || date.Day == 1;
                var bar = new Border
                {
                    Background = ev.Brush,
                    Margin = new Thickness(0.5, 0, 0.5, 0),
                    BorderBrush = ReferenceEquals(ev, _selected) ? Palette.Ink : null,
                    BorderThickness = ReferenceEquals(ev, _selected) ? new Thickness(1, 0, 1, 0) : new Thickness(0)
                };
                if (showTitle)
                    bar.Child = new TextBlock
                    {
                        Text = ev.Title, FontSize = 9.5, Foreground = Palette.TextOn(ev.Brush),
                        TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 0, 0),
                        VerticalAlignment = VerticalAlignment.Center
                    };
                cell.Bars.Children.Add(bar);
            }

            var tip = new List<string> { date.ToString(Fmt("dddd, d. MMMM yyyy")) };
            if (Holidays.NameOf(date) is string holiday) tip.Add(T("Feiertag: ") + holiday);
            foreach (var ev in cell.Events)
                tip.Add(F("{0}: {1} ({2:dd.MM.} – {3:dd.MM.yyyy})", Display(ev.Kind), ev.Title, ev.StartDate, ev.EndDate));
            cell.Border.ToolTip = string.Join(Environment.NewLine, tip);
        }
    }

    // ------------------------------------------------------------ Maus

    void Cell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Border { Tag: DateTime date } || !_cells.TryGetValue(date, out var cell)) return;
        e.Handled = true;

        if (e.ClickCount == 2)
        {
            _dragging = false;
            var ev = cell.Events.FirstOrDefault();
            Dispatcher.Post(() =>
            {
                if (ev != null) EditEvent(ev);
                else NewEvent(date, date);
            });
            return;
        }

        _dragging = true;
        _dragStart = _dragEnd = date;
        _selStart = _selEnd = date;
        _selected = cell.Events.FirstOrDefault();
        PaintEvents();
        UpdateSelectionOverlay();
        UpdateSelectionInfo();
        Status(_selected != null
            ? F("{0}: {1} ({2:dd.MM.} – {3:dd.MM.yyyy}) · Doppelklick zum Bearbeiten", Display(_selected.Kind), _selected.Title, _selected.StartDate, _selected.EndDate)
            : date.ToString(Fmt("dddd, d. MMMM yyyy")));
    }

    void Cell_MouseEnter(object sender, MouseEventArgs e)
    {
        if (!_dragging || e.LeftButton != MouseButtonState.Pressed) return;
        if (sender is not Border { Tag: DateTime date }) return;
        _dragEnd = date;
        _selEnd = date;
        UpdateSelectionOverlay();
        if (_dragStart is DateTime s)
        {
            var (a, b) = s <= date ? (s, date) : (date, s);
            Status(F("Markiert: {0:dd.MM.} – {1:dd.MM.yyyy} ({2} Tage)", a, b, (b - a).Days + 1));
        }
    }

    void UserControl_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        if (_dragStart is DateTime s && _dragEnd is DateTime en && s != en)
        {
            var (a, b) = s <= en ? (s, en) : (en, s);
            Dispatcher.Post(() => NewEvent(a, b));
        }
        _dragStart = _dragEnd = null;
    }

    void UpdateSelectionOverlay()
    {
        DateTime? a = null, b = null;
        if (_selStart is DateTime s && _selEnd is DateTime en) (a, b) = s <= en ? (s, en) : (en, s);
        foreach (var (date, cell) in _cells)
            cell.Overlay.Visibility = a != null && date >= a && date <= b ? Visibility.Visible : Visibility.Hidden;
    }

    /// <summary>Zeigt den gewählten Zeitraum mit seinem Verknüpfungspunkt (rechte Seite unten).</summary>
    void UpdateSelectionInfo()
    {
        _selectionInfo.Children.Clear();
        if (_selected == null)
        {
            _selectionInfo.Children.Add(new TextBlock
            {
                Text = T("Zeitraum anklicken, um ihn auszuwählen und zu verknüpfen."),
                FontStyle = FontStyles.Italic, Foreground = Palette.InkSoft, FontSize = 11.5,
                VerticalAlignment = VerticalAlignment.Center
            });
            return;
        }
        var link = new LinkPoint { Target = _selected.Link };
        DockPanel.SetDock(link, Dock.Right);
        _selectionInfo.Children.Add(link);
        _selectionInfo.Children.Add(new Border
        {
            Width = 14, Height = 14, Background = _selected.Brush, BorderBrush = Palette.Rule,
            BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center
        });
        _selectionInfo.Children.Add(new TextBlock
        {
            Text = F("{0}  ·  {1:dd.MM.} – {2:dd.MM.yyyy}", _selected.Title, _selected.StartDate, _selected.EndDate),
            FontWeight = FontWeights.SemiBold, Foreground = Palette.Ink, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        });
    }

    /// <summary>Verknüpfungspunkt auf einen Planerbalken ziehen = mit diesem Zeitraum verknüpfen.</summary>
    void AttachLinkDrop(Border border, DateTime date)
    {
        PlannerEvent? TargetEvent() => _cells.TryGetValue(date, out var c) ? c.Events.FirstOrDefault() : null;

        void Over(object sender, DragEventArgs e)
        {
            if (!e.Data.GetDataPresent(typeof(LinkRef))) return;
            var ev = TargetEvent();
            bool ok = ev?.Link is LinkRef t && e.Data.GetData(typeof(LinkRef)) is LinkRef src && src != t;
            e.Effects = ok ? DragDropEffects.Link : DragDropEffects.None;
            if (ok) Status(F("Loslassen verknüpft mit „{0}“", ev!.Title));
            e.Handled = true;
        }

        border.AllowDrop = true;
        border.DragEnter += Over;
        border.DragOver += Over;
        border.Drop += (_, e) =>
        {
            if (!e.Data.GetDataPresent(typeof(LinkRef))) return;
            e.Handled = true;
            if (TargetEvent()?.Link is LinkRef target && e.Data.GetData(typeof(LinkRef)) is LinkRef source && source != target)
                Dispatcher.Post(() => LinkService.Link(source, target));
        };
    }

    void ClearSelection()
    {
        _selStart = _selEnd = null;
        _selected = null;
    }

    // ------------------------------------------------------------ Aktionen

    void NewEvent(DateTime start, DateTime end)
    {
        var ev = new PlannerEvent { StartDate = start, EndDate = end, Kind = PlannerKeys.All[0].Name };
        if (Editors.EditPlanner(ev))
        {
            ClearSelection();
            Render();
            _selected = _events.FirstOrDefault(x => x.Id == ev.Id);
            PaintEvents();
            UpdateSelectionInfo();
        }
    }

    void EditEvent(PlannerEvent ev)
    {
        if (Editors.EditPlannerById(ev.Id)) Render();
    }
}
