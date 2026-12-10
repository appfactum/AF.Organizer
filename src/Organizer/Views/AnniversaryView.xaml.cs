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

/// <summary>Jahrestage und Geburtstage, Monat für Monat (Januar–Juni links, Juli–Dezember rechts).</summary>
public partial class AnniversaryView : UserControl, ISection
{
    int _year = DateTime.Today.Year;
    CalendarEntry? _selected;
    readonly List<ListBox> _lists = new();
    bool _syncing;
    readonly StackPanel _toolbar;

    public AnniversaryView()
    {
        InitializeComponent();
        Book.PreviousPage += (_, _) => PageBack();
        Book.NextPage += (_, _) => PageForward();

        _toolbar = new StackPanel { Orientation = Orientation.Horizontal };
        var add = new Button
        {
            Content = T("＋ Neuer Jahrestag"), Style = (Style)FindResource("ToolTextButton"),
            ToolTip = new SuperTip(T("Neuer Jahrestag"), T("Legt einen jährlich wiederkehrenden Tag an, z. B. Hochzeitstag oder Firmenjubiläum."), T("Mit Angabe des Jahres wird die Anzahl der Jahre automatisch mitgezählt."), "Strg+N")
        };
        add.Click += (_, _) => NewItem();
        _toolbar.Children.Add(add);
        _toolbar.Children.Add(new TextBlock
        {
            Text = T("Geburtstage aus den Adressen werden automatisch übernommen (🎂)."),
            Foreground = Palette.FromHex("#C9BFA8"), VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0, 0, 0)
        });
    }

    public string Title => T("Jahrestage");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    // ------------------------------------------------------------ ISection

    public void Refresh() => Render();

    public void NewItem() => NewAnniversary(_selected?.Date.Month ?? DateTime.Today.Month);

    public void EditSelected()
    {
        if (_selected != null && Editors.EditEntry(_selected)) Render();
    }

    public void DeleteSelected()
    {
        if (_selected != null && Editors.DeleteEntry(_selected)) Render();
    }

    public void GoToday()
    {
        _year = DateTime.Today.Year;
        Render();
    }

    public void PageBack()
    {
        _year--;
        Render();
    }

    public void PageForward()
    {
        _year++;
        Render();
    }

    public void Flush() { }

    public void ShowItem(int id, DateTime? date)
    {
        Render();
        if (Editors.EditAnniversaryById(id)) Render();
    }

    public void Reveal(int id)
    {
        Render();
        foreach (var list in _lists)
        {
            var match = list.Items.OfType<CalendarEntry>().FirstOrDefault(e => e.Kind == EntryKind.Anniversary && e.Id == id);
            if (match == null) continue;
            list.SelectedItem = match;
            list.ScrollIntoView(match);
            return;
        }
    }

    // ------------------------------------------------------------ Darstellung

    void Render()
    {
        _lists.Clear();
        _selected = null;

        var byMonth = Enumerable.Range(1, 12).ToDictionary(m => m, _ => new List<CalendarEntry>());
        var repo = AppServices.Repo;

        foreach (var a in repo.GetAnniversaries())
        {
            var date = Anniversary.DateIn(_year, a.Month, a.Day);
            string years = a.Year is int since && since <= _year ? F(" · {0}. Jahr", _year - since) : "";
            byMonth[a.Month].Add(new CalendarEntry
            {
                Kind = EntryKind.Anniversary, Id = a.Id, Date = date,
                TimeText = F("{0:00}.", date.Day), Text = a.Title + years,
                ToolTip = string.Join(Environment.NewLine, new[]
                {
                    $"{Display(a.Category)}: {a.Title}",
                    a.Year is int y ? F("seit {0}", y) : "",
                    a.Notes
                }.Where(s => !string.IsNullOrWhiteSpace(s))),
                Brush = AnniversaryCategories.BrushFor(a.Category),
                SortTime = TimeSpan.FromDays(date.Day)
            });
        }

        foreach (var c in repo.GetContactsWithBirthday())
        {
            var b = c.Birthday!.Value;
            var date = Anniversary.DateIn(_year, b.Month, b.Day);
            string name = string.IsNullOrWhiteSpace(c.FirstName) ? c.DisplayName : $"{c.FirstName} {c.LastName}".Trim();
            string age = _year > b.Year ? F(" · wird {0}", _year - b.Year) : "";
            byMonth[b.Month].Add(new CalendarEntry
            {
                Kind = EntryKind.Birthday, Id = c.Id, Date = date,
                TimeText = F("{0:00}.", date.Day), Text = F("🎂 {0}{1}", name, age),
                ToolTip = F("Geburtstag {0} ({1:dd.MM.yyyy}) – aus den Adressen", name, b),
                Brush = Palette.Birthday, SortTime = TimeSpan.FromDays(date.Day)
            });
        }

        foreach (var list in byMonth.Values)
            list.Sort((x, y) =>
            {
                int c = x.SortTime.CompareTo(y.SortTime);
                return c != 0 ? c : string.Compare(x.Text, y.Text, StringComparison.CurrentCulture);
            });

        Book.LeftHeader = F("Jahrestage {0} · Januar – Juni", _year);
        Book.RightHeader = F("Juli – Dezember {0}", _year);
        Book.LeftContent = BuildHalf(1, byMonth);
        Book.RightContent = BuildHalf(7, byMonth);

        int total = byMonth.Values.Sum(l => l.Count);
        var upcoming = byMonth.Values.SelectMany(l => l)
                              .Where(e => e.Date >= DateTime.Today)
                              .OrderBy(e => e.Date).FirstOrDefault();
        StatusChanged?.Invoke(this, F("{0} Jahrestage/Geburtstage", total) +
            (upcoming != null && _year == DateTime.Today.Year ? F(" · als Nächstes: {0:dd.MM.} {1}", upcoming.Date, upcoming.Text) : ""));
    }

    FrameworkElement BuildHalf(int firstMonth, Dictionary<int, List<CalendarEntry>> byMonth)
    {
        var grid = new UniformGrid { Columns = 2, Rows = 3 };
        for (int m = firstMonth; m < firstMonth + 6; m++)
            grid.Children.Add(BuildMonth(m, byMonth[m]));
        return grid;
    }

    FrameworkElement BuildMonth(int month, List<CalendarEntry> entries)
    {
        bool current = _year == DateTime.Today.Year && month == DateTime.Today.Month;
        var head = new TextBlock
        {
            Text = new DateTime(_year, month, 1).ToString("MMMM"),
            FontFamily = Ui.HeadFont, FontStyle = FontStyles.Italic, FontSize = 16,
            Foreground = Palette.Ink, Margin = new Thickness(0, 0, 0, 3)
        };
        if (current)
        {
            head.FontWeight = FontWeights.Bold;
            head.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");
        }

        var list = new ListBox
        {
            Style = (Style)FindResource("PlainList"),
            ItemTemplate = (DataTemplate)FindResource("EntryTemplate"),
            ItemsSource = entries
        };
        list.SelectionChanged += List_SelectionChanged;
        _lists.Add(list);

        var dock = new DockPanel();
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);
        if (entries.Count == 0)
        {
            var empty = new TextBlock { Text = "—", Foreground = Palette.Rule, Margin = new Thickness(4, 0, 0, 0) };
            DockPanel.SetDock(empty, Dock.Top);
            dock.Children.Add(empty);
        }
        dock.Children.Add(list);

        var border = new Border
        {
            Child = dock, Background = Brushes.Transparent, Margin = new Thickness(0, 0, 10, 8),
            BorderBrush = Palette.Rule, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 0, 0, 4)
        };
        border.AddHandler(MouseLeftButtonDownEvent, new MouseButtonEventHandler((_, e) =>
        {
            if (e.ClickCount != 2) return;
            if (Ui.FindAncestor<LinkPoint>(e.OriginalSource as DependencyObject) != null) return;
            e.Handled = true;
            var item = Ui.FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
            if (item?.DataContext is CalendarEntry entry)
                Dispatcher.Post(() => { if (Editors.EditEntry(entry)) Render(); });
            else
                Dispatcher.Post(() => NewAnniversary(month));
        }), handledEventsToo: true);
        return border;
    }

    void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        var list = (ListBox)sender;
        if (list.SelectedItem is not CalendarEntry entry) return;
        _selected = entry;
        _syncing = true;
        foreach (var other in _lists)
            if (!ReferenceEquals(other, list)) other.SelectedIndex = -1;
        _syncing = false;
        StatusChanged?.Invoke(this, entry.ToolTip.Replace(Environment.NewLine, " · "));
    }

    void NewAnniversary(int month)
    {
        var today = DateTime.Today;
        var a = new Anniversary
        {
            Month = month,
            Day = month == today.Month ? today.Day : 1,
            Category = AnniversaryCategories.Names[0]
        };
        if (Editors.EditAnniversary(a)) Render();
    }
}
