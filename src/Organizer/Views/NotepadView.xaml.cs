using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Views;

/// <summary>Notizbuch: Inhaltsverzeichnis links, linierte Seite rechts, automatisches Speichern.</summary>
public partial class NotepadView : UserControl, ISection
{
    List<NotePage> _pages = new();
    NotePage? _current;
    bool _loading;
    bool _dirty;
    readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromSeconds(1.5) };
    readonly StackPanel _toolbar;

    public NotepadView()
    {
        InitializeComponent();
        _saveTimer.Tick += (_, _) => SaveCurrent();
        Book.PreviousPage += (_, _) => PageBack();
        Book.NextPage += (_, _) => PageForward();

        _toolbar = new StackPanel { Orientation = Orientation.Horizontal };
        var add = new Button
        {
            Content = T("＋ Neue Seite"), Style = (Style)FindResource("ToolTextButton"),
            ToolTip = new SuperTip(T("Neue Seite"), T("Fügt am Ende des Notizbuchs eine neue Seite ein."), T("Seiten werden beim Schreiben automatisch gespeichert."), "Strg+N")
        };
        add.Click += (_, _) => NewItem();
        _toolbar.Children.Add(add);
    }

    public string Title => T("Notizbuch");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    // ------------------------------------------------------------ ISection

    public void Refresh() => Reload(_current?.Id);

    public void NewItem()
    {
        SaveCurrent();
        var page = new NotePage
        {
            Title = T("Neue Seite"),
            SortOrder = _pages.Count == 0 ? 1 : _pages.Max(p => p.SortOrder) + 1,
            Modified = DateTime.Now
        };
        AppServices.Repo.SaveNote(page);
        Reload(page.Id);
        Dispatcher.Post(() =>
        {
            TitleBox.Focus();
            TitleBox.SelectAll();
        }, DispatcherPriority.Input);
    }

    public void EditSelected()
    {
        ContentBox.Focus();
        ContentBox.CaretIndex = ContentBox.Text.Length;
    }

    public void DeleteSelected()
    {
        if (_current == null) return;
        if (!Ui.Confirm(F("Seite „{0}“ wirklich aus dem Notizbuch entfernen?", _current.DisplayTitle))) return;
        int index = _pages.IndexOf(_current);
        AppServices.Repo.DeleteNote(_current.Id);
        _current = null;
        _dirty = false;
        var nextId = _pages.Count > 1 ? _pages[Math.Clamp(index + 1 < _pages.Count ? index + 1 : index - 1, 0, _pages.Count - 1)].Id : (int?)null;
        Reload(nextId);
    }

    public void GoToday() => SelectIndex(0);
    public void PageBack() => SelectIndex(PageList.SelectedIndex - 1);
    public void PageForward() => SelectIndex(PageList.SelectedIndex + 1);

    public void Flush() => SaveCurrent();

    public void ShowItem(int id, DateTime? date) => Reload(id);

    public void Reveal(int id) => Reload(id);

    // ------------------------------------------------------------ Laden & Speichern

    void Reload(int? selectId)
    {
        SaveCurrent();
        _pages = AppServices.Repo.GetNotes();
        if (_pages.Count == 0)
        {
            var first = new NotePage { Title = T("Notizen"), SortOrder = 1, Modified = DateTime.Now };
            AppServices.Repo.SaveNote(first);
            _pages.Add(first);
        }
        for (int i = 0; i < _pages.Count; i++) _pages[i].PageNumber = i + 1;

        _loading = true;
        PageList.ItemsSource = _pages;
        _loading = false;

        var select = _pages.FirstOrDefault(p => p.Id == selectId) ?? _pages[0];
        PageList.SelectedItem = select;
        PageList.ScrollIntoView(select);
        if (!ReferenceEquals(select, _current)) Load(select);
        StatusChanged?.Invoke(this, F("{0} Seite(n) im Notizbuch", _pages.Count));
    }

    void SelectIndex(int index)
    {
        if (_pages.Count == 0) return;
        PageList.SelectedIndex = Math.Clamp(index, 0, _pages.Count - 1);
        PageList.ScrollIntoView(PageList.SelectedItem);
    }

    void Load(NotePage? page)
    {
        _current = page;
        _loading = true;
        TitleBox.Text = page?.Title ?? "";
        ContentBox.Text = page?.Content ?? "";
        _loading = false;
        _dirty = false;
        EditorPanel.IsEnabled = page != null;
        PageLink.Target = page?.Link;
        PageLink.UpdateVisual(); // Anzahl auch bei unverändertem Ziel aktualisieren
        Book.RightHeader = page == null ? "" : F("Seite {0} von {1}", page.PageNumber, _pages.Count);
        UpdateModifiedText();
    }

    void SaveCurrent()
    {
        _saveTimer.Stop();
        if (!_dirty || _current == null) return;
        _current.Title = TitleBox.Text.Trim();
        _current.Content = ContentBox.Text;
        _current.Modified = DateTime.Now;
        AppServices.Repo.SaveNote(_current);
        _dirty = false;
        UpdateModifiedText();
    }

    void UpdateModifiedText()
    {
        ModifiedText.Text = _current == null || _current.Modified == DateTime.MinValue
            ? ""
            : F("Zuletzt geändert: {0:dd.MM.yyyy HH:mm}", _current.Modified);
    }

    // ------------------------------------------------------------ Ereignisse

    void PageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        SaveCurrent();
        Load(PageList.SelectedItem as NotePage);
    }

    void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_loading || _current == null) return;
        _dirty = true;
        if (ReferenceEquals(sender, TitleBox)) _current.Title = TitleBox.Text;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    void NewPage_Click(object sender, RoutedEventArgs e) => NewItem();
    void MoveUp_Click(object sender, RoutedEventArgs e) => Move(-1);
    void MoveDown_Click(object sender, RoutedEventArgs e) => Move(1);

    void Move(int direction)
    {
        if (_current == null) return;
        SaveCurrent();
        int index = _pages.IndexOf(_current);
        int other = index + direction;
        if (index < 0 || other < 0 || other >= _pages.Count) return;

        // Reihenfolge neu durchnummerieren und die beiden Seiten tauschen
        var ordered = _pages.ToList();
        (ordered[index], ordered[other]) = (ordered[other], ordered[index]);
        for (int i = 0; i < ordered.Count; i++)
            if (ordered[i].SortOrder != i + 1)
                AppServices.Repo.SetNoteOrder(ordered[i].Id, i + 1);
        Reload(_current.Id);
    }
}
