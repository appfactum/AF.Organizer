using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Views;

/// <summary>Aufgabenliste, gruppiert nach Status, Priorität oder Kategorie.</summary>
public partial class TodoView : UserControl, ISection
{
    enum GroupMode { Status, Priority, Category }

    GroupMode _groupMode = GroupMode.Status;
    TodoItem? _selected;
    bool _syncing;
    readonly StackPanel _toolbar;

    public TodoView()
    {
        InitializeComponent();
        _toolbar = BuildToolbar();
    }

    public string Title => T("Aufgaben");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    StackPanel BuildToolbar()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        panel.Children.Add(new TextBlock
        {
            Text = T("Gruppieren nach:"), Foreground = Palette.FromHex("#C9BFA8"),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
        });
        var combo = new ComboBox
        {
            Width = 130, VerticalAlignment = VerticalAlignment.Center,
            ItemsSource = new[] { T("Status"), T("Priorität"), T("Kategorie") }, SelectedIndex = 0,
            ToolTip = new SuperTip(T("Gruppieren nach"), T("Ordnet die offenen Aufgaben nach Status (überfällig, heute, demnächst …), nach Priorität oder nach Kategorie."), null)
        };
        combo.SelectionChanged += (_, _) =>
        {
            _groupMode = (GroupMode)Math.Max(0, combo.SelectedIndex);
            Refresh();
        };
        panel.Children.Add(combo);

        var add = new Button { Content = T("＋ Neue Aufgabe"), Style = (Style)FindResource("ToolTextButton"), Margin = new Thickness(18, 0, 0, 0),
            ToolTip = new SuperTip(T("Neue Aufgabe"), T("Legt eine neue Aufgabe an, standardmäßig heute fällig mit mittlerer Priorität."), T("Doppelklick auf eine freie Stelle der linken Seite legt ebenfalls eine Aufgabe an."), "Strg+N") };
        add.Click += (_, _) => NewItem();
        panel.Children.Add(add);
        return panel;
    }

    // ------------------------------------------------------------ ISection

    public void Refresh()
    {
        int? keepId = _selected?.Id;
        var all = AppServices.Repo.GetTodos();

        var open = all.Where(t => !t.Completed).ToList();
        foreach (var t in open) (t.Group, t.GroupOrder) = GroupOf(t);
        open = open.OrderBy(t => t.GroupOrder)
                   .ThenBy(t => t.Group, StringComparer.CurrentCulture)
                   .ThenBy(t => t.DueDate ?? DateTime.MaxValue)
                   .ThenBy(t => t.Priority == 0 ? 9 : t.Priority)
                   .ThenBy(t => t.Title, StringComparer.CurrentCulture)
                   .ToList();

        var view = new ListCollectionView(open);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(TodoItem.Group)));
        OpenList.ItemsSource = view;

        var done = all.Where(t => t.Completed)
                      .OrderByDescending(t => t.CompletedOn ?? DateTime.MinValue)
                      .ThenBy(t => t.Title, StringComparer.CurrentCulture)
                      .ToList();
        DoneList.ItemsSource = done;

        _selected = null;
        if (keepId is int id)
        {
            var again = open.FirstOrDefault(t => t.Id == id);
            if (again != null) OpenList.SelectedItem = again;
            else if (done.FirstOrDefault(t => t.Id == id) is { } d) DoneList.SelectedItem = d;
        }

        int overdue = open.Count(t => t.IsOverdue);
        SummaryText.Text = F("{0} offen · {1} überfällig · {2} erledigt", open.Count, overdue, done.Count);
        StatusChanged?.Invoke(this, SummaryText.Text);
    }

    public void NewItem()
    {
        var t = new TodoItem { DueDate = DateTime.Today, Priority = 2, Category = "Geschäftlich" };
        if (Editors.EditTodo(t))
        {
            _selected = t;
            Refresh();
        }
    }

    public void EditSelected()
    {
        if (_selected != null && Editors.EditTodoById(_selected.Id)) Refresh();
    }

    public void DeleteSelected()
    {
        if (_selected == null) return;
        if (!Ui.Confirm(F("Aufgabe „{0}“ wirklich löschen?", _selected.Title))) return;
        AppServices.Repo.DeleteTodo(_selected.Id);
        _selected = null;
        Refresh();
    }

    public void GoToday()
    {
        var today = (OpenList.ItemsSource as ListCollectionView)?.Cast<TodoItem>()
                    .FirstOrDefault(t => t.DueDate?.Date == DateTime.Today);
        if (today != null)
        {
            OpenList.SelectedItem = today;
            OpenList.ScrollIntoView(today);
        }
    }

    public void PageBack() { }
    public void PageForward() { }
    public void Flush() { }

    public void ShowItem(int id, DateTime? date)
    {
        _selected = new TodoItem { Id = id };
        Refresh();
        if (Editors.EditTodoById(id)) Refresh();
    }

    public void Reveal(int id)
    {
        _selected = new TodoItem { Id = id };
        Refresh();
        var list = OpenList.SelectedItem != null ? OpenList : DoneList;
        if (list.SelectedItem != null)
        {
            list.ScrollIntoView(list.SelectedItem);
            StatusChanged?.Invoke(this, ((TodoItem)list.SelectedItem).ToolTipText.Replace(Environment.NewLine, " · "));
        }
    }

    // ------------------------------------------------------------ Gruppierung

    (string Group, int Order) GroupOf(TodoItem t)
    {
        switch (_groupMode)
        {
            case GroupMode.Priority:
                return t.Priority switch
                {
                    1 => (T("Priorität hoch"), 0),
                    2 => (T("Priorität mittel"), 1),
                    3 => (T("Priorität niedrig"), 2),
                    _ => (T("Ohne Priorität"), 3)
                };
            case GroupMode.Category:
                if (string.IsNullOrWhiteSpace(t.Category)) return (T("Ohne Kategorie"), 999);
                int index = Array.FindIndex(Categories.Names, n => string.Equals(n, t.Category, StringComparison.CurrentCultureIgnoreCase));
                return (Display(t.Category), index < 0 ? 500 : index);
            default:
                var today = DateTime.Today;
                if (t.DueDate is not DateTime due) return (T("Ohne Fälligkeitsdatum"), 4);
                if (due.Date < today) return (T("Überfällig"), 0);
                if (due.Date == today) return (T("Heute fällig"), 1);
                if (due.Date <= today.AddDays(7)) return (T("In den nächsten 7 Tagen"), 2);
                return (T("Später"), 3);
        }
    }

    // ------------------------------------------------------------ Ereignisse

    void Check_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not CheckBox { DataContext: TodoItem t } box) return;
        bool completed = box.IsChecked == true;
        AppServices.Repo.SetTodoCompleted(t.Id, completed);
        _selected = t;
        StatusChanged?.Invoke(this, completed ? F("„{0}“ erledigt ✓", t.Title) : F("„{0}“ wieder offen", t.Title));
        Dispatcher.Post(Refresh);
    }

    void List_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_syncing) return;
        var list = (ListBox)sender;
        if (list.SelectedItem is not TodoItem t) return;
        _selected = t;
        _syncing = true;
        (ReferenceEquals(list, OpenList) ? DoneList : OpenList).SelectedIndex = -1;
        _syncing = false;
    }

    void List_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (Ui.FindAncestor<CheckBox>(source) != null || Ui.FindAncestor<LinkPoint>(source) != null) return;
        if (Ui.FindAncestor<ListBoxItem>(source)?.DataContext is TodoItem t)
        {
            _selected = t;
            if (Editors.EditTodoById(t.Id)) Refresh();
        }
        else if (ReferenceEquals(sender, OpenList))
        {
            NewItem();
        }
    }
}
