using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Microsoft.Win32;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Dialogs;
using Organizer.Services;
using Organizer.Views;

namespace Organizer;

public partial class MainWindow : Window
{
    readonly Dictionary<SectionKind, ISection> _sections = new();
    readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(30) };
    SectionKind _current = SectionKind.Calendar;

    public MainWindow()
    {
        InitializeComponent();

        // Menü und Info-Symbol in die eigene Titelleiste verschieben (Themes/Chrome.xaml).
        // Sie stehen in der XAML im normalen Inhalt, damit Namen (ViewMenu …) und Ereignisse wie gewohnt funktionieren.
        RootPanel.Children.Remove(MainMenu);
        RootPanel.Children.Remove(AboutTitleButton);
        WindowChromeEx.SetTitleBarContent(this, MainMenu);
        WindowChromeEx.SetTitleBarRightContent(this, AboutTitleButton);
        BuildViewMenu();
        ShowSection(SectionKind.Calendar);
        UpdateHeaderInfo();

        _timer.Tick += (_, _) =>
        {
            UpdateHeaderInfo();
            AlarmService.Check(this);
        };
        _timer.Start();
        // Verknüpfungen: nach Änderungen aktuelle Seite neu aufbauen, Sprünge aus dem Popup ausführen
        LinkService.Changed += message =>
        {
            StatusText.Text = message;
            Dispatcher.Post(() => Current.Refresh());
        };
        LinkService.NavigateRequested += target => Dispatcher.Post(() => NavigateTo(target));
        DragSession.Ended += () => _hoverSwitchPoint = null;

        Loaded += (_, _) => Dispatcher.Post(() => AlarmService.Check(this), DispatcherPriority.ApplicationIdle);
    }

    ISection Current => GetSection(_current);

    ISection GetSection(SectionKind kind)
    {
        if (_sections.TryGetValue(kind, out var section)) return section;

        section = kind switch
        {
            SectionKind.Calendar => new CalendarView(),
            SectionKind.Todo => new TodoView(),
            SectionKind.Contacts => new ContactsView(),
            SectionKind.Planner => new PlannerView(),
            SectionKind.Notepad => new NotepadView(),
            SectionKind.Anniversary => new AnniversaryView(),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        section.StatusChanged += (_, message) => StatusText.Text = message;
        _sections[kind] = section;
        return section;
    }

    void ShowSection(SectionKind kind)
    {
        if (_sections.TryGetValue(_current, out var previous)) previous.Flush();

        _current = kind;
        var info = SectionCatalog.Get(kind);
        Application.Current.Resources["SectionAccentBrush"] = Palette.FromHex(info.Accent);
        Application.Current.Resources["SectionTintBrush"] = Palette.FromHex(info.Tint);

        var section = GetSection(kind);
        SectionHost.Content = section;
        SectionToolbarHost.Content = section.Toolbar;
        SectionTitle.Text = info.Title;
        Title = $"Organizer – {info.Title}";
        StatusText.Text = "";
        BuildTabs();
        section.Refresh();
    }

    /// <summary>
    /// Register wie im Original: Bereiche bis einschließlich des aktuellen stehen links heraus,
    /// alle folgenden rechts – als wäre das Buch an dieser Stelle aufgeschlagen.
    /// </summary>
    void BuildTabs()
    {
        LeftTabs.Children.Clear();
        RightTabs.Children.Clear();
        foreach (var info in SectionCatalog.All)
        {
            bool left = info.Kind <= _current;
            var tab = new Button
            {
                Content = info.Title,
                Tag = info.Glyph,
                Background = Palette.FromHex(info.TabColor),
                Style = (Style)FindResource(left ? "SectionTabLeft" : "SectionTabRight"),
                ToolTip = new SuperTip(info.Title, SectionDescription(info.Kind),
                    "Beim Ziehen eines Verknüpfungspunkts kurz auf dem Register verweilen, um den Bereich zu wechseln.",
                    $"Strg+{(int)info.Kind + 1}")
            };
            if (info.Kind == _current)
            {
                tab.FontWeight = FontWeights.Bold;
                tab.Width = 116;
            }
            var kind = info.Kind;
            tab.Click += (_, _) => ShowSection(kind);
            // Beim Ziehen eines Verknüpfungspunkts kurz auf dem Register verweilen = Bereich wechseln
            // Nach einem Wechsel wandern die Laschen – unter dem ruhenden Mauszeiger liegt dann eine andere.
            // Diese soll erst auslösen, wenn die Maus bewegt wurde (kein "Durchrutschen" durch alle Register).
            DragHover.Attach(tab, () =>
            {
                if (_current == kind) return;
                if (_hoverSwitchPoint is Point last && (_lastDragPoint - last).Length < 6) return;
                ShowSection(kind);
                _hoverSwitchPoint = _lastDragPoint;
            }, delayMilliseconds: 300, repeatMilliseconds: 250);
            (left ? LeftTabs : RightTabs).Children.Add(tab);
        }
    }

    static string SectionDescription(SectionKind kind) => kind switch
    {
        SectionKind.Calendar => "Termine in Tages-, Wochen- und Monatsansicht, mit Feiertagen, Jahrestagen, Geburtstagen und fälligen Aufgaben.",
        SectionKind.Todo => "Aufgabenliste mit Fälligkeit, Priorität und Kategorie; erledigte Aufgaben auf der rechten Seite.",
        SectionKind.Contacts => "Adressbuch mit Karteikarten und Buchstabenregister A–Z.",
        SectionKind.Planner => "Jahresübersicht für längere Zeiträume wie Urlaub, Reisen, Konferenzen oder Projekte.",
        SectionKind.Notepad => "Notizbuch mit Inhaltsverzeichnis und linierten Seiten, die automatisch gespeichert werden.",
        SectionKind.Anniversary => "Jährlich wiederkehrende Ereignisse und Geburtstage, Monat für Monat.",
        _ => ""
    };

    void BuildViewMenu()
    {
        ViewMenu.Items.Clear();
        foreach (var info in SectionCatalog.All)
        {
            var kind = info.Kind;
            var item = new MenuItem { Header = info.Title, InputGestureText = $"Strg+{(int)kind + 1}" };
            item.Click += (_, _) => ShowSection(kind);
            ViewMenu.Items.Add(item);
        }
        ViewMenu.Items.Add(new Separator());
        var today = new MenuItem { Header = "_Heute", InputGestureText = "Strg+T" };
        today.Click += (_, _) => Current.GoToday();
        ViewMenu.Items.Add(today);
    }

    /// <summary>Springt zu einem (verknüpften) Eintrag und markiert ihn.</summary>
    void NavigateTo(LinkRef target)
    {
        ShowSection(target.Kind);
        GetSection(target.Kind).Reveal(target.Id);
    }

    // ------------------------------------------------------------ Drag & Drop (Fensterebene)

    Point _lastDragPoint;
    Point? _hoverSwitchPoint;

    void Window_PreviewDragOver(object sender, DragEventArgs e)
    {
        _lastDragPoint = e.GetPosition(this);
        AutoScroll.Update(e);
    }

    /// <summary>Wo niemand den Drag annimmt, das "Nicht möglich"-Symbol anzeigen.</summary>
    void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    void UpdateHeaderInfo()
    {
        TodayText.Text = DateTime.Now.ToString("dddd, d. MMMM yyyy");
        DbText.Text = AppServices.Db?.FilePath ?? "";
        UpdatePasswordStatus();
    }

    // ------------------------------------------------------------ Tastatur

    void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var focused = Keyboard.FocusedElement as DependencyObject;
        bool inTextInput = focused is TextBoxBase || Ui.FindAncestor<DatePicker>(focused) != null
                           || Ui.FindAncestor<ComboBox>(focused) != null;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            switch (key)
            {
                case Key.N: Current.NewItem(); e.Handled = true; return;
                case Key.F: Find(); e.Handled = true; return;
                case Key.T: Current.GoToday(); e.Handled = true; return;
                case Key.E: ExportSections(); e.Handled = true; return;
                case Key.I: ImportSections(); e.Handled = true; return;
            }
            if (key >= Key.D1 && key <= Key.D6)
            {
                ShowSection((SectionKind)(key - Key.D1));
                e.Handled = true;
            }
            else if (key >= Key.NumPad1 && key <= Key.NumPad6)
            {
                ShowSection((SectionKind)(key - Key.NumPad1));
                e.Handled = true;
            }
            return;
        }

        if (Keyboard.Modifiers != ModifierKeys.None || inTextInput) return;

        switch (key)
        {
            case Key.Delete: Current.DeleteSelected(); e.Handled = true; break;
            case Key.F2: Current.EditSelected(); e.Handled = true; break;
            case Key.PageUp: FlipPage(forward: false); e.Handled = true; break;
            case Key.PageDown: FlipPage(forward: true); e.Handled = true; break;
        }
    }

    // ------------------------------------------------------------ Befehle

    void New_Click(object sender, RoutedEventArgs e) => Current.NewItem();
    void Edit_Click(object sender, RoutedEventArgs e) => Current.EditSelected();
    void Delete_Click(object sender, RoutedEventArgs e) => Current.DeleteSelected();
    void Find_Click(object sender, RoutedEventArgs e) => Find();
    void Today_Click(object sender, RoutedEventArgs e) => Current.GoToday();
    void PageBack_Click(object sender, RoutedEventArgs e) => FlipPage(forward: false);
    void PageForward_Click(object sender, RoutedEventArgs e) => FlipPage(forward: true);

    /// <summary>Blättert über die Doppelseite (mit Umblätter-Animation), sofern der Bereich blättern kann.</summary>
    void FlipPage(bool forward)
    {
        if (SectionHost.Content is DependencyObject root && Ui.FindDescendant<Spread>(root) is { ShowPaging: true } spread)
        {
            if (forward) spread.FlipForward();
            else spread.FlipBackward();
        }
        else if (forward)
        {
            Current.PageForward();
        }
        else
        {
            Current.PageBack();
        }
    }
    void Exit_Click(object sender, RoutedEventArgs e) => Close();

    void Find()
    {
        Current.Flush();
        var dialog = new FindDialog { Owner = this };
        if (dialog.ShowDialog() == true && dialog.SelectedHit is { } hit)
        {
            ShowSection(hit.Section);
            GetSection(hit.Section).ShowItem(hit.Id, hit.Date);
        }
    }

    void NewFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Neue Organizer-Datei anlegen",
            Filter = "Organizer-Datei (*.fdb)|*.fdb",
            DefaultExt = ".fdb",
            FileName = "Organizer.fdb",
            OverwritePrompt = false
        };
        if (dialog.ShowDialog(this) != true) return;
        if (File.Exists(dialog.FileName))
        {
            MessageBox.Show(this, "Diese Datei existiert bereits. Bitte „Öffnen…“ verwenden oder einen anderen Namen wählen.",
                "Organizer", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        SwitchDatabase(dialog.FileName);
    }

    void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Organizer-Datei öffnen",
            Filter = "Organizer-Datei (*.fdb)|*.fdb|Alle Dateien (*.*)|*.*",
            CheckFileExists = true
        };
        if (dialog.ShowDialog(this) == true) SwitchDatabase(dialog.FileName);
    }

    void SwitchDatabase(string path)
    {
        Current.Flush();
        try
        {
            Database.ReleaseAll();
            AppServices.OpenDatabase(path); // bei Fehler/Abbruch bleibt die bisherige Datei geöffnet
        }
        catch (OperationCanceledException canceled)
        {
            StatusText.Text = canceled.Message.Replace("\n", " ");
            return;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Die Datei konnte nicht geöffnet werden:\n\n{Database.Describe(ex, path)}", "Organizer",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        LinkService.Invalidate();
        _sections.Clear();
        ShowSection(_current);
        UpdateHeaderInfo();
    }

    // ------------------------------------------------------------ Kennwort

    void Password_Click(object sender, RoutedEventArgs e) => ChangePassword();

    void ChangePassword()
    {
        Current.Flush();
        var repo = AppServices.Repo;
        bool isProtected = PasswordService.IsProtected(repo);
        var dialog = new PasswordDialog(PasswordDialogMode.Change, AppServices.Db.FilePath,
            password => PasswordService.Verify(repo, password), isProtected) { Owner = this };
        if (dialog.ShowDialog() != true) return;

        PasswordService.SetPassword(repo, dialog.Password);
        UpdatePasswordStatus();
        StatusText.Text = dialog.Password == null
            ? "Kennwortschutz entfernt – die Datei kann ohne Kennwort geöffnet werden."
            : isProtected ? "Kennwort geändert." : "Kennwort festgelegt – die Datei wird künftig erst nach Eingabe geöffnet.";
    }

    /// <summary>Zeigt in der Statuszeile, ob die geöffnete Datei kennwortgeschützt ist.</summary>
    void UpdatePasswordStatus()
    {
        bool isProtected;
        try { isProtected = PasswordService.IsProtected(AppServices.Repo); }
        catch { return; }

        PasswordIcon.Text = isProtected ? "\uE72E" : "\uE785";
        PasswordIcon.Foreground = Palette.FromHex(isProtected ? "#4E8A2E" : "#C06A22");
        PasswordLabel.Text = isProtected ? "Kennwortgeschützt" : "Kein Kennwort";
        PasswordButton.ToolTip = isProtected
            ? new SuperTip("Kennwortgeschützt",
                "Diese Organizer-Datei wird erst nach Eingabe des Kennworts geöffnet.",
                "Klicken, um das Kennwort zu ändern oder den Schutz zu entfernen.")
            : new SuperTip("Kein Kennwort",
                "Diese Organizer-Datei kann ohne Kennwort geöffnet werden.",
                "Klicken, um ein Kennwort festzulegen.");
    }

    void Backup_Click(object sender, RoutedEventArgs e)
    {
        Current.Flush();
        var source = AppServices.Db.FilePath;
        var dialog = new SaveFileDialog
        {
            Title = "Sicherungskopie speichern",
            Filter = "Organizer-Datei (*.fdb)|*.fdb",
            DefaultExt = ".fdb",
            FileName = $"{Path.GetFileNameWithoutExtension(source)}_{DateTime.Now:yyyyMMdd_HHmm}.fdb"
        };
        if (dialog.ShowDialog(this) != true) return;
        if (string.Equals(Path.GetFullPath(dialog.FileName), source, StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Die Sicherung kann nicht über die geöffnete Datei geschrieben werden.", "Organizer");
            return;
        }

        try
        {
            // Alle Verbindungen schließen, damit die Datei konsistent kopiert wird
            Database.ReleaseAll();
            File.Copy(source, dialog.FileName, overwrite: true);
            StatusText.Text = $"Sicherungskopie gespeichert: {dialog.FileName}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"Die Sicherung ist fehlgeschlagen:\n\n{ex.Message}", "Organizer",
                MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ------------------------------------------------------------ Export / Import (*.orgx)

    void Export_Click(object sender, RoutedEventArgs e) => ExportSections();
    void Import_Click(object sender, RoutedEventArgs e) => ImportSections();

    void ExportSections()
    {
        Current.Flush();
        var dialog = new ExportDialog(_current) { Owner = this };
        if (dialog.ShowDialog() == true) StatusText.Text = dialog.ResultMessage;
    }

    void ImportSections(string? path = null)
    {
        Current.Flush();
        if (path == null)
        {
            var open = new OpenFileDialog
            {
                Title = "Austauschdatei importieren",
                Filter = ExchangeService.FileFilter + "|Alle Dateien (*.*)|*.*",
                CheckFileExists = true
            };
            if (open.ShowDialog(this) != true) return;
            path = open.FileName;
        }

        ExchangeFile file;
        try
        {
            file = ExchangeService.Read(path);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Importieren", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dialog = new ImportDialog(file, path) { Owner = this };
        if (dialog.ShowDialog() != true || dialog.Result is not { } result) return;

        LinkService.Invalidate();
        _sections.Clear();          // alle Bereiche mit den importierten Daten neu aufbauen
        ShowSection(_current);
        StatusText.Text = $"Import: {result.TotalAdded} neu, {result.TotalUpdated} aktualisiert, {result.TotalSkipped} unverändert" +
                          (result.LinksAdded > 0 ? $", {result.LinksAdded} Verknüpfungen" : "") +
                          (result.TotalFailed > 0 ? $", {result.TotalFailed} fehlerhaft" : "");
        MessageBox.Show(this, result.Summary, "Import abgeschlossen", MessageBoxButton.OK,
            result.TotalFailed > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }

    void ExportVCard_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Adressen exportieren",
            Filter = "vCard (*.vcf)|*.vcf",
            DefaultExt = ".vcf",
            FileName = "Adressen.vcf"
        };
        if (dialog.ShowDialog(this) != true) return;
        var contacts = AppServices.Repo.GetContacts();
        VCardExporter.Export(contacts, dialog.FileName);
        StatusText.Text = $"{contacts.Count} Adressen exportiert nach {dialog.FileName}";
    }

    void Shortcuts_Click(object sender, RoutedEventArgs e)
    {
        MessageBox.Show(this,
            "Strg+1 … Strg+6\tRegister wechseln\n" +
            "Strg+N\t\tNeuer Eintrag\n" +
            "F2 / Doppelklick\tBearbeiten\n" +
            "Entf\t\tLöschen\n" +
            "Strg+F\t\tSuchen\n" +
            "Strg+E / Strg+I\tBereiche exportieren / importieren\n" +
            "Strg+T\t\tHeute\n" +
            "Bild↑ / Bild↓\tBlättern\n\n" +
            "Kalender: Termine per Drag & Drop verschieben.\n" +
            "Planer: Zeitraum mit gedrückter Maustaste markieren.\n\n" +
            "Verknüpfen: Kettensymbol eines Eintrags auf das Kettensymbol eines anderen ziehen.\n" +
            "Beim Ziehen auf Registern/Eselsohren verweilen = umblättern.\n" +
            "Klick auf das Kettensymbol = verknüpfte Einträge anzeigen und dorthin springen.",
            "Tastenkürzel", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    void About_Click(object sender, RoutedEventArgs e) => AboutWindow.ShowFor(this);

    void Window_Closing(object? sender, CancelEventArgs e)
    {
        _timer.Stop();
        foreach (var section in _sections.Values) section.Flush();
    }
}
