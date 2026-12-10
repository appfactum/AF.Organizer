using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Views;

public enum CalendarMode { Day, Week, Month }

/// <summary>Kalender mit Tages- (2 Tage), Wochen- und Monatsansicht.</summary>
public partial class CalendarView : UserControl, ISection
{
    DateTime _date = DateTime.Today;
    CalendarMode _mode = CalendarMode.Week;
    CalendarEntry? _selected;
    readonly List<ListBox> _lists = new();
    bool _syncingSelection;
    bool _suppressPicker;
    Point _dragStartPoint;
    CalendarEntry? _dragCandidate;

    readonly StackPanel _toolbar;
    DatePicker _picker = null!;

    public CalendarView()
    {
        InitializeComponent();
        _toolbar = BuildToolbar();
        Book.PreviousPage += (_, _) => PageBack();
        Book.NextPage += (_, _) => PageForward();
    }

    public string Title => T("Kalender");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    // ------------------------------------------------------------ ISection

    public void Refresh() => Render();

    public void NewItem() => NewAppointmentAt(_selected?.Date ?? _date, 9);

    public void EditSelected()
    {
        if (_selected != null) EditEntry(_selected);
    }

    public void DeleteSelected()
    {
        if (_selected == null) return;
        if (Editors.DeleteEntry(_selected)) Render();
    }

    public void GoToday()
    {
        _date = DateTime.Today;
        Render();
    }

    public void PageBack() => Flip(-1);
    public void PageForward() => Flip(1);

    public void Flush() { }

    public void ShowItem(int id, DateTime? date)
    {
        if (date is DateTime d) _date = d.Date;
        Render();
        if (Editors.EditAppointmentById(id)) Render();
    }

    public void Reveal(int id)
    {
        var a = AppServices.Repo.GetAppointment(id);
        if (a == null) return;
        // Serien: nächstes Vorkommen ab heute, sonst der Beginn
        var date = a.IsRecurring
            ? a.OccurrencesBetween(DateTime.Today, DateTime.Today.AddYears(5)).Select(o => (DateTime?)o).FirstOrDefault() ?? a.Start
            : a.Start;
        _date = date.Date;
        Render();
        SelectEntry(EntryKind.Appointment, id);
    }

    /// <summary>Markiert einen Eintrag in den aktuell angezeigten Listen.</summary>
    void SelectEntry(EntryKind kind, int id)
    {
        foreach (var list in _lists)
        {
            var match = list.Items.OfType<CalendarEntry>()
                            .FirstOrDefault(e => e.Kind == kind && e.Id == id && e.Date == _date.Date)
                        ?? list.Items.OfType<CalendarEntry>().FirstOrDefault(e => e.Kind == kind && e.Id == id);
            if (match == null) continue;
            list.SelectedItem = match;
            list.ScrollIntoView(match);
            Status(match.ToolTip.Replace(Environment.NewLine, " · "));
            return;
        }
    }

    void Flip(int direction)
    {
        _date = _mode switch
        {
            CalendarMode.Day => _date.AddDays(2 * direction),
            CalendarMode.Week => _date.AddDays(7 * direction),
            _ => _date.AddMonths(direction)
        };
        Render();
    }

    void Status(string message) => StatusChanged?.Invoke(this, message);

    // ------------------------------------------------------------ Werkzeugleiste

    StackPanel BuildToolbar()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(ModeButton(T("Tag"), CalendarMode.Day));
        panel.Children.Add(ModeButton(T("Woche"), CalendarMode.Week));
        panel.Children.Add(ModeButton(T("Monat"), CalendarMode.Month));

        var today = new Button { Content = T("Heute"), Style = (Style)FindResource("ToolTextButton"), Margin = new Thickness(18, 0, 6, 0),
            ToolTip = new SuperTip(T("Heute"), T("Schlägt den heutigen Tag in der gewählten Ansicht auf."), null, "Strg+T") };
        today.Click += (_, _) => GoToday();
        panel.Children.Add(today);

        var label = new TextBlock { Text = T("Gehe zu:"), Foreground = Palette.FromHex("#C9BFA8"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0) };
        panel.Children.Add(label);

        _picker = new DatePicker
        {
            Width = 130, SelectedDate = _date, VerticalAlignment = VerticalAlignment.Center,
            ToolTip = new SuperTip(T("Gehe zu Datum"), T("Springt im Kalender direkt zu einem beliebigen Datum."), T("Datum eintippen (z. B. 24.12.2026) und Enter drücken oder im Kalender auswählen."))
        };
        _picker.SelectedDateChanged += (_, _) =>
        {
            if (_suppressPicker || _picker.SelectedDate is not DateTime d) return;
            _date = d.Date;
            Render();
        };
        panel.Children.Add(_picker);

        var newButton = new Button
        {
            Content = T("＋ Neuer Termin"), Style = (Style)FindResource("ToolTextButton"), Margin = new Thickness(18, 0, 0, 0),
            ToolTip = new SuperTip(T("Neuer Termin"), T("Legt einen neuen Termin am gewählten Tag um 9:00 Uhr an."), T("Doppelklick auf einen Tag oder eine Stunde legt den Termin direkt dort an."), "Strg+N")
        };
        newButton.Click += (_, _) => NewItem();
        panel.Children.Add(newButton);
        return panel;
    }

    RadioButton ModeButton(string text, CalendarMode mode)
    {
        var rb = new RadioButton
        {
            Content = text,
            GroupName = "CalendarMode",
            Style = (Style)FindResource("ToolRadio"),
            IsChecked = mode == _mode,
            ToolTip = mode switch
            {
                CalendarMode.Day => new SuperTip(T("Tagesansicht"), T("Zeigt zwei Tage nebeneinander mit Stundenraster von 7 bis 20 Uhr."), T("Termine lassen sich per Drag & Drop auf eine andere Stunde ziehen.")),
                CalendarMode.Week => new SuperTip(T("Wochenansicht"), T("Montag bis Mittwoch links, Donnerstag bis Sonntag rechts – wie im klassischen Kalenderbuch."), T("Termine per Drag & Drop auf einen anderen Tag ziehen; über dem Eselsohr verweilen blättert zur nächsten Woche.")),
                _ => new SuperTip(T("Monatsansicht"), T("Monatsübersicht links, die Einträge des gewählten Tages rechts."), T("Einmal auf einen Tag klicken zeigt seine Einträge, Doppelklick legt einen Termin an."))
            }
        };
        rb.Checked += (_, _) =>
        {
            _mode = mode;
            Render();
        };
        return rb;
    }

    // ------------------------------------------------------------ Darstellung

    void Render()
    {
        _lists.Clear();
        _selected = null;
        _dragCandidate = null;

        switch (_mode)
        {
            case CalendarMode.Day: RenderDays(); break;
            case CalendarMode.Week: RenderWeek(); break;
            default: RenderMonth(); break;
        }

        _suppressPicker = true;
        _picker.SelectedDate = _date;
        _suppressPicker = false;
    }

    void RenderWeek()
    {
        var start = Dates.StartOfWeek(_date);
        var end = start.AddDays(6);
        var data = CalendarData.Build(start, start.AddDays(7));

        var left = new Grid();
        for (int i = 0; i < 3; i++)
        {
            left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            var day = start.AddDays(i);
            var box = CreateDayBox(day, data[day], compact: false);
            Grid.SetRow(box, i);
            left.Children.Add(box);
        }

        var right = new Grid();
        double[] heights = [2, 2, 1, 1];
        for (int i = 0; i < 4; i++)
        {
            right.RowDefinitions.Add(new RowDefinition { Height = new GridLength(heights[i], GridUnitType.Star) });
            var day = start.AddDays(3 + i);
            var box = CreateDayBox(day, data[day], compact: i >= 2);
            Grid.SetRow(box, i);
            right.Children.Add(box);
        }

        Book.LeftHeader = start.Month == end.Month ? start.ToString("MMMM yyyy")
                        : $"{start:MMMM} / {end:MMMM yyyy}";
        Book.RightHeader = F("KW {0} · {1:dd.MM.} – {2:dd.MM.yyyy}", ISOWeek.GetWeekOfYear(start), start, end);
        Book.LeftContent = left;
        Book.RightContent = right;

        int count = data.Values.Sum(l => l.Count(e => e.Kind == EntryKind.Appointment && e.Date == (e.OccurrenceStart ?? e.Date).Date));
        Status(F("{0} Termin(e) in Kalenderwoche {1}", count, ISOWeek.GetWeekOfYear(start)));
    }

    void RenderDays()
    {
        var d1 = _date.Date;
        var d2 = d1.AddDays(1);
        var data = CalendarData.Build(d1, d1.AddDays(2));

        Book.LeftHeader = d1.ToString(Fmt("dddd, d. MMMM yyyy"));
        Book.RightHeader = d2.ToString(Fmt("dddd, d. MMMM yyyy"));
        Book.LeftContent = CreateDayPage(d1, data[d1]);
        Book.RightContent = CreateDayPage(d2, data[d2]);
        Status(F("{0} Einträge am {1:dd.MM.yyyy}", data[d1].Count(e => e.Kind == EntryKind.Appointment), d1));
    }

    void RenderMonth()
    {
        var first = new DateTime(_date.Year, _date.Month, 1);
        var gridStart = Dates.StartOfWeek(first);
        var data = CalendarData.Build(gridStart, gridStart.AddDays(42));

        var root = new DockPanel();
        var head = new UniformGrid { Columns = 7, Rows = 1, Margin = new Thickness(0, 0, 0, 2) };
        foreach (var name in Dates.ShortDayNamesMondayFirst())
            head.Children.Add(new TextBlock
            {
                Text = name, FontWeight = FontWeights.SemiBold, Foreground = Palette.InkSoft,
                HorizontalAlignment = HorizontalAlignment.Center
            });
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        var cells = new UniformGrid { Columns = 7, Rows = 6 };
        for (int i = 0; i < 42; i++)
        {
            var day = gridStart.AddDays(i);
            cells.Children.Add(CreateMonthCell(day, data[day], day.Month == first.Month));
        }
        var cellsBorder = new Border { BorderBrush = Palette.Rule, BorderThickness = new Thickness(1, 1, 0, 0), Child = cells };
        root.Children.Add(cellsBorder);

        Book.LeftHeader = first.ToString("MMMM yyyy");
        Book.LeftContent = root;
        Book.RightHeader = _date.ToString(Fmt("dddd, d. MMMM yyyy"));
        Book.RightContent = CreateAgenda(_date.Date, data.TryGetValue(_date.Date, out var list) ? list : new List<CalendarEntry>());

        int count = data.Where(kv => kv.Key.Month == first.Month)
                        .Sum(kv => kv.Value.Count(e => e.Kind == EntryKind.Appointment && e.Date == (e.OccurrenceStart ?? e.Date).Date));
        Status(F("{0} Termin(e) im {1:MMMM yyyy}", count, first));
    }

    // ------------------------------------------------------------ Bausteine

    FrameworkElement CreateDayBox(DateTime day, List<CalendarEntry> entries, bool compact)
    {
        bool isToday = day == DateTime.Today;
        bool redDay = Dates.IsWeekend(day) || Holidays.IsHoliday(day);

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 2) };
        var number = new TextBlock
        {
            Text = day.Day.ToString(),
            FontFamily = Ui.HeadFont,
            FontSize = compact ? 17 : 24,
            FontWeight = isToday ? FontWeights.Bold : FontWeights.Normal,
            Foreground = redDay ? Palette.WeekendText : Palette.Ink,
            MinWidth = compact ? 24 : 34,
            VerticalAlignment = VerticalAlignment.Bottom
        };
        if (isToday) number.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");

        var name = new TextBlock
        {
            Text = day.ToString("dddd"),
            FontWeight = FontWeights.SemiBold,
            Foreground = redDay ? Palette.WeekendText : Palette.InkSoft,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(4, 0, 0, compact ? 2 : 4)
        };
        header.Children.Add(number);
        header.Children.Add(name);
        if (isToday)
        {
            var badge = new Border
            {
                CornerRadius = new CornerRadius(3), Padding = new Thickness(5, 0, 5, 1),
                Margin = new Thickness(8, 0, 0, compact ? 2 : 4), VerticalAlignment = VerticalAlignment.Bottom,
                Child = new TextBlock { Text = T("heute"), FontSize = 11, Foreground = Brushes.White }
            };
            badge.SetResourceReference(Border.BackgroundProperty, "SectionAccentBrush");
            header.Children.Add(badge);
        }

        var list = CreateEntryList(entries);
        var dock = new DockPanel();
        DockPanel.SetDock(header, Dock.Top);
        dock.Children.Add(header);
        dock.Children.Add(list);

        var border = new Border
        {
            Child = dock,
            BorderBrush = Palette.Rule,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(0, 0, 0, 3),
            Margin = new Thickness(0, 0, 0, 5),
            Background = Brushes.Transparent
        };
        AttachDayHandlers(border, new DropTarget(day, null));
        return border;
    }

    FrameworkElement CreateDayPage(DateTime day, List<CalendarEntry> entries)
    {
        var dock = new DockPanel();

        // Ganztägiges, Feiertage, Jahrestage, Aufgaben
        var allDay = entries.Where(e => !e.IsTimedStart).ToList();
        var allDayPanel = new DockPanel();
        allDayPanel.Children.Add(new TextBlock
        {
            Text = T("Ganztägig"), Width = 62, FontSize = 11, Foreground = Palette.InkSoft,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 3, 0, 0)
        });
        var allDayList = CreateEntryList(allDay);
        allDayList.MaxHeight = 120;
        allDayPanel.Children.Add(allDayList);
        var allDayBox = new Border
        {
            Child = allDayPanel, MinHeight = 30, Background = Brushes.Transparent,
            BorderBrush = Palette.Rule, BorderThickness = new Thickness(0, 0, 0, 2),
            Padding = new Thickness(0, 0, 0, 4), Margin = new Thickness(0, 0, 0, 2)
        };
        AttachDayHandlers(allDayBox, new DropTarget(day, -1));
        DockPanel.SetDock(allDayBox, Dock.Top);
        dock.Children.Add(allDayBox);

        // Stundenraster 7–20 Uhr
        const int firstHour = 7, lastHour = 20;
        var grid = new Grid();
        for (int h = firstHour; h <= lastHour; h++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            int hour = h;
            var timed = entries.Where(e => e.IsTimedStart &&
                                           Math.Clamp(e.OccurrenceStart!.Value.Hour, firstHour, lastHour) == hour).ToList();

            var row = new DockPanel();
            row.Children.Add(new TextBlock
            {
                Text = $"{h:00}:00", Width = 62, FontSize = 11, Foreground = Palette.InkSoft,
                VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 0, 0)
            });
            row.Children.Add(CreateEntryList(timed));

            var cell = new Border
            {
                Child = row, Background = Brushes.Transparent, BorderBrush = Palette.Rule,
                BorderThickness = new Thickness(0, 0, 0, 1)
            };
            if (h is < 8 or > 17) cell.Background = Palette.FromHex("#0A000000");
            AttachDayHandlers(cell, new DropTarget(day, hour));
            Grid.SetRow(cell, h - firstHour);
            grid.Children.Add(cell);
        }
        dock.Children.Add(grid);
        return dock;
    }

    FrameworkElement CreateMonthCell(DateTime day, List<CalendarEntry> entries, bool inMonth)
    {
        bool isToday = day == DateTime.Today;
        bool selected = day == _date.Date;
        bool redDay = Dates.IsWeekend(day) || Holidays.IsHoliday(day);

        var panel = new StackPanel();
        var number = new TextBlock
        {
            Text = day.Day.ToString(),
            FontWeight = isToday ? FontWeights.Bold : FontWeights.SemiBold,
            Foreground = !inMonth ? Palette.Rule : redDay ? Palette.WeekendText : Palette.Ink,
            Margin = new Thickness(2, 0, 0, 1)
        };
        if (isToday) number.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");
        panel.Children.Add(number);

        foreach (var e in entries.Take(3))
        {
            panel.Children.Add(new Border
            {
                BorderBrush = e.Brush, BorderThickness = new Thickness(3, 0, 0, 0),
                Padding = new Thickness(3, 0, 0, 0), Margin = new Thickness(0, 0, 0, 1),
                Child = new TextBlock
                {
                    Text = (e.TimeText.Length > 0 && e.TimeText != "…" ? e.TimeText + " " : "") + e.Text,
                    FontSize = 10.5, Foreground = inMonth ? e.TextBrush : Palette.InkSoft,
                    TextTrimming = TextTrimming.CharacterEllipsis
                }
            });
        }
        if (entries.Count > 3)
            panel.Children.Add(new TextBlock { Text = F("+ {0} weitere", entries.Count - 3), FontSize = 10, Foreground = Palette.InkSoft });

        var cell = new Border
        {
            Child = panel, ClipToBounds = true, Padding = new Thickness(2),
            BorderBrush = Palette.Rule, BorderThickness = new Thickness(0, 0, 1, 1),
            Background = Dates.IsWeekend(day) ? Palette.Weekend : Brushes.Transparent,
            ToolTip = entries.Count == 0 ? null : string.Join(Environment.NewLine,
                entries.Select(e => (e.TimeText.Length > 0 ? e.TimeText + "  " : "") + e.Text))
        };
        if (selected) cell.SetResourceReference(Border.BackgroundProperty, "SectionTintBrush");

        cell.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2)
            {
                Dispatcher.Post(() => NewAppointmentAt(day, 9));
            }
            else
            {
                _date = day;
                Dispatcher.Post(Render);
            }
        };
        AttachDrop(cell, new DropTarget(day, null));
        return cell;
    }

    FrameworkElement CreateAgenda(DateTime day, List<CalendarEntry> entries)
    {
        var dock = new DockPanel();
        var hint = new TextBlock
        {
            Text = entries.Count == 0
                ? T("Keine Einträge. Doppelklick auf die Seite legt einen Termin an.")
                : F("{0} Eintrag/Einträge", entries.Count),
            Foreground = Palette.InkSoft, FontStyle = FontStyles.Italic, Margin = new Thickness(0, 0, 0, 6)
        };
        DockPanel.SetDock(hint, Dock.Top);
        dock.Children.Add(hint);
        var list = CreateEntryList(entries);
        list.FontSize = 14;
        dock.Children.Add(list);

        var border = new Border { Child = dock, Background = Brushes.Transparent };
        AttachDayHandlers(border, new DropTarget(day, null));
        return border;
    }

    ListBox CreateEntryList(IEnumerable<CalendarEntry> entries)
    {
        var list = new ListBox
        {
            Style = (Style)FindResource("PlainList"),
            ItemTemplate = (DataTemplate)FindResource("EntryTemplate"),
            ItemsSource = entries.ToList()
        };
        list.SelectionChanged += List_SelectionChanged;
        list.PreviewMouseLeftButtonDown += List_PreviewMouseLeftButtonDown;
        list.PreviewMouseMove += List_PreviewMouseMove;
        _lists.Add(list);
        return list;
    }

    // ------------------------------------------------------------ Maus & Auswahl

    /// <summary>Doppelklick: auf Eintrag → bearbeiten, auf freie Fläche → neuer Termin. Dazu Drop-Ziel.</summary>
    void AttachDayHandlers(Border border, DropTarget target)
    {
        border.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.ClickCount != 2) return;
            if (Ui.FindAncestor<LinkPoint>(e.OriginalSource as DependencyObject) != null) return;
            e.Handled = true;
            _dragCandidate = null;
            var item = Ui.FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            if (item?.DataContext is CalendarEntry entry)
                Dispatcher.Post(() => EditEntry(entry));
            else if (target.Hour == -1)
                Dispatcher.Post(() => NewAllDayAppointment(target.Day));
            else
                Dispatcher.Post(() => NewAppointmentAt(target.Day, target.Hour ?? 9));
        }), handledEventsToo: true);
        AttachDrop(border, target);
    }

    void AttachDrop(FrameworkElement element, DropTarget target)
    {
        element.AllowDrop = true;
        element.DragOver += (_, e) =>
        {
            e.Effects = e.Data.GetDataPresent(typeof(CalendarEntry)) ? DragDropEffects.Move : DragDropEffects.None;
            e.Handled = true;
        };
        element.Drop += (_, e) =>
        {
            if (e.Data.GetData(typeof(CalendarEntry)) is not CalendarEntry entry) return;
            e.Handled = true;
            Dispatcher.Post(() => MoveEntry(entry, target));
        };
    }

    void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncingSelection) return;
        var list = (ListBox)sender;
        if (list.SelectedItem is not CalendarEntry entry) return;

        _selected = entry;
        _syncingSelection = true;
        foreach (var other in _lists)
            if (!ReferenceEquals(other, list)) other.SelectedIndex = -1;
        _syncingSelection = false;

        Status(entry.ToolTip.Replace(Environment.NewLine, " · "));
    }

    void List_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _dragStartPoint = e.GetPosition(null);
        if (Ui.FindAncestor<LinkPoint>(e.OriginalSource as DependencyObject) != null)
        {
            _dragCandidate = null; // Verknüpfungspunkt hat eigenes Ziehen
            return;
        }
        _dragCandidate = e.ClickCount == 1
            ? Ui.FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject)?.DataContext as CalendarEntry
            : null;
    }

    void List_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragCandidate == null || e.LeftButton != MouseButtonState.Pressed) return;
        var p = e.GetPosition(null);
        if (Math.Abs(p.X - _dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var entry = _dragCandidate;
        _dragCandidate = null;
        if (!entry.CanMove)
        {
            if (entry.Kind == EntryKind.Appointment && entry.IsRecurring)
                Status(T("Serientermine können nicht verschoben werden – bitte im Dialog ändern."));
            return;
        }
        DragSession.Run((DependencyObject)sender, typeof(CalendarEntry), entry, DragDropEffects.Move);
    }

    // ------------------------------------------------------------ Aktionen

    void EditEntry(CalendarEntry entry)
    {
        if (entry.Kind == EntryKind.Holiday)
        {
            Status(entry.Text + T(" (Feiertag)"));
            return;
        }
        if (Editors.EditEntry(entry)) Render();
    }

    void NewAppointmentAt(DateTime day, int hour)
    {
        var a = new Appointment
        {
            Start = day.Date.AddHours(hour),
            End = day.Date.AddHours(hour + 1),
            Category = "Geschäftlich"
        };
        if (Editors.EditAppointment(a))
        {
            _date = day.Date;
            Render();
        }
    }

    void NewAllDayAppointment(DateTime day)
    {
        var a = new Appointment { Start = day.Date, End = day.Date, AllDay = true, Category = "Privat" };
        if (Editors.EditAppointment(a)) Render();
    }

    void MoveEntry(CalendarEntry entry, DropTarget target)
    {
        var repo = AppServices.Repo;
        if (entry.Kind == EntryKind.Appointment)
        {
            var a = repo.GetAppointment(entry.Id);
            if (a == null || a.IsRecurring) return;
            var duration = a.Duration;
            var newStart = a.Start.AddDays((target.Day - entry.Date).TotalDays);

            if (target.Hour == -1)
            {
                a.AllDay = true;
                newStart = newStart.Date;
                duration = TimeSpan.FromDays(Math.Max(0, (a.End.Date - a.Start.Date).TotalDays));
            }
            else if (target.Hour is int hour)
            {
                if (a.AllDay)
                {
                    a.AllDay = false;
                    duration = TimeSpan.FromHours(1);
                }
                newStart = newStart.Date + new TimeSpan(hour, a.Start.Minute, 0);
            }

            if (newStart == a.Start && target.Hour is null) return;
            a.Start = newStart;
            a.End = newStart + duration;
            a.LastAlarm = null;
            repo.SaveAppointment(a);
            Status(F("„{0}“ verschoben auf {1:dddd, dd.MM.yyyy}{2}", a.Title, a.Start, (a.AllDay ? "" : a.Start.ToString(" HH:mm"))));
        }
        else if (entry.Kind == EntryKind.Todo)
        {
            var t = repo.GetTodo(entry.Id);
            if (t == null) return;
            t.DueDate = target.Day.Date;
            repo.SaveTodo(t);
            Status(F("Aufgabe „{0}“ fällig am {1:dd.MM.yyyy}", t.Title, target.Day));
        }
        Render();
    }
}
