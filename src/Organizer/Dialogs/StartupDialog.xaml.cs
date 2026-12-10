using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>
/// Startdialog: fragt bei jedem Start, mit welcher Organizer-Datei gearbeitet werden soll –
/// zuletzt verwendete Dateien (neueste vorausgewählt), Standarddatei, vorhandene Datei öffnen
/// oder neue Datei anlegen. Liefert den gewählten Pfad in <see cref="SelectedPath"/>.
/// </summary>
public partial class StartupDialog : Window
{
    public string? SelectedPath { get; private set; }

    readonly Func<string> _reason;

    /// <param name="reason">Hinweis, warum der Dialog erscheint (leer: kein Hinweis). Als Funktion,
    /// damit er nach einem Sprachwechsel in der neuen Sprache erzeugt werden kann.</param>
    public StartupDialog(Func<string> reason)
    {
        InitializeComponent();
        _reason = reason;

        var settings = AppSettings.Load();
        OpenLastCheck.IsChecked = settings.OpenLastOnStartup;
        DefaultPathText.Text = AppSettings.DefaultDatabasePath;

        var preferred = BuildTexts();
        Loaded += (_, _) => preferred.Focus();

        // Sprachumschaltung in der Titelleiste: im Code erzeugte Texte neu aufbauen
        Loc.LanguageChanged += OnLanguageChanged;
        Closed += (_, _) => Loc.LanguageChanged -= OnLanguageChanged;
    }

    void OnLanguageChanged(object? sender, EventArgs e) => BuildTexts().Focus();

    /// <summary>Hinweis, Standarddatei und Liste der zuletzt verwendeten Dateien (sprachabhängig).</summary>
    /// <returns>Die vorausgewählte Schaltfläche.</returns>
    Button BuildTexts()
    {
        var reason = _reason();
        ReasonText.Text = reason;
        ReasonBorder.Visibility = string.IsNullOrWhiteSpace(reason) ? Visibility.Collapsed : Visibility.Visible;

        DefaultTitle.Text = File.Exists(AppSettings.DefaultDatabasePath)
            ? T("Standarddatei öffnen")
            : T("Standarddatei anlegen (mit Beispieleinträgen)");

        RecentList.Children.Clear();
        Button? first = null;
        foreach (var path in AppSettings.Load().ExistingRecent())
        {
            var button = RecentButton(path);
            RecentList.Children.Add(button);
            first ??= button;
        }
        RecentPanel.Visibility = first != null ? Visibility.Visible : Visibility.Collapsed;

        // Enter öffnet die zuletzt verwendete Datei, sonst die Standarddatei
        var preferred = first ?? DefaultButton;
        DefaultButton.IsDefault = preferred == DefaultButton;
        preferred.IsDefault = true;
        return preferred;
    }

    Button RecentButton(string path)
    {
        bool isDefault;
        try
        {
            isDefault = string.Equals(Path.GetFullPath(path), Path.GetFullPath(AppSettings.DefaultDatabasePath),
                                      StringComparison.OrdinalIgnoreCase);
        }
        catch { isDefault = false; }
        string when;
        try { when = F(" · zuletzt geändert {0:dd.MM.yyyy HH:mm}", File.GetLastWriteTime(path)); }
        catch { when = ""; }

        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = Path.GetFileNameWithoutExtension(path) + (isDefault ? T(" (Standarddatei)") : ""),
            FontWeight = FontWeights.SemiBold, FontSize = 14
        });
        text.Children.Add(new TextBlock
        {
            Text = path + when,
            Foreground = (Brush)FindResource("InkSoftBrush"),
            TextWrapping = TextWrapping.Wrap
        });

        var icon = new TextBlock
        {
            Text = "\uE8A5", FontFamily = (FontFamily)FindResource("IconFont"), FontSize = 22,
            Margin = new Thickness(0, 2, 14, 0), VerticalAlignment = VerticalAlignment.Top,
            Foreground = (Brush)FindResource("SectionAccentBrush")
        };
        DockPanel.SetDock(icon, Dock.Left);

        var content = new DockPanel();
        content.Children.Add(icon);
        content.Children.Add(text);

        var button = new Button
        {
            Style = (Style)FindResource("ChoiceButton"),
            Content = content,
            ToolTip = new SuperTip(T("Zuletzt verwendete Datei"), F("Öffnet {0}.", path),
                T("Geschützte Dateien fragen nach dem Kennwort."))
        };
        button.Click += (_, _) => Accept(path);
        return button;
    }

    static string InitialDirectory()
    {
        var dir = Path.GetDirectoryName(AppSettings.DefaultDatabasePath)!;
        try { Directory.CreateDirectory(dir); } catch { /* nur Vorschlag */ }
        return dir;
    }

    bool Accept(string path)
    {
        if (Database.IsNetworkPath(path))
        {
            Ui.Warn(this, F("Die Datei\n{0}\nliegt auf einem Netzlaufwerk.\n\nFirebird Embedded kann nur Datenbanken auf lokalen Laufwerken öffnen. Bitte einen lokalen Speicherort wählen.", path));
            return false;
        }
        var settings = AppSettings.Load();
        settings.OpenLastOnStartup = OpenLastCheck.IsChecked == true;
        settings.Save();

        SelectedPath = path;
        DialogResult = true;
        return true;
    }

    void Default_Click(object sender, RoutedEventArgs e) => Accept(AppSettings.DefaultDatabasePath);

    void Open_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = T("Organizer-Datei öffnen"),
            Filter = T("Organizer-Datei (*.fdb)|*.fdb|Alle Dateien (*.*)|*.*"),
            CheckFileExists = true,
            InitialDirectory = InitialDirectory()
        };
        if (dialog.ShowDialog(this) == true) Accept(dialog.FileName);
    }

    void New_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = T("Neue Organizer-Datei anlegen"),
            Filter = T("Organizer-Datei (*.fdb)|*.fdb"),
            DefaultExt = ".fdb",
            FileName = "Organizer.fdb",
            OverwritePrompt = false,
            InitialDirectory = InitialDirectory()
        };
        if (dialog.ShowDialog(this) != true) return;

        if (File.Exists(dialog.FileName))
        {
            var answer = MessageBox.Show(this,
                F("Die Datei\n{0}\nexistiert bereits.\n\nSoll sie geöffnet werden?", dialog.FileName),
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }
        Accept(dialog.FileName);
    }
}
