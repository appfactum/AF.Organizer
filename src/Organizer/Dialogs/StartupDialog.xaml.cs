using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;

namespace Organizer.Dialogs;

/// <summary>
/// Startdialog: fragt bei jedem Start, mit welcher Organizer-Datei gearbeitet werden soll –
/// zuletzt verwendete Dateien (neueste vorausgewählt), Standarddatei, vorhandene Datei öffnen
/// oder neue Datei anlegen. Liefert den gewählten Pfad in <see cref="SelectedPath"/>.
/// </summary>
public partial class StartupDialog : Window
{
    public string? SelectedPath { get; private set; }

    public StartupDialog(string reason)
    {
        InitializeComponent();

        ReasonText.Text = reason;
        ReasonBorder.Visibility = string.IsNullOrWhiteSpace(reason) ? Visibility.Collapsed : Visibility.Visible;

        var defaultPath = AppSettings.DefaultDatabasePath;
        DefaultPathText.Text = defaultPath;
        DefaultTitle.Text = File.Exists(defaultPath)
            ? "Standarddatei öffnen"
            : "Standarddatei anlegen (mit Beispieleinträgen)";

        var settings = AppSettings.Load();
        OpenLastCheck.IsChecked = settings.OpenLastOnStartup;

        Button? first = null;
        foreach (var path in settings.ExistingRecent())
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
        Loaded += (_, _) => preferred.Focus();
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
        try { when = $" · zuletzt geändert {File.GetLastWriteTime(path):dd.MM.yyyy HH:mm}"; }
        catch { when = ""; }

        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = Path.GetFileNameWithoutExtension(path) + (isDefault ? " (Standarddatei)" : ""),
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
            ToolTip = new SuperTip("Zuletzt verwendete Datei", $"Öffnet {path}.",
                "Geschützte Dateien fragen nach dem Kennwort.")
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
            Ui.Warn(this, $"Die Datei\n{path}\nliegt auf einem Netzlaufwerk.\n\n" +
                          "Firebird Embedded kann nur Datenbanken auf lokalen Laufwerken öffnen. " +
                          "Bitte einen lokalen Speicherort wählen.");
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
            Title = "Organizer-Datei öffnen",
            Filter = "Organizer-Datei (*.fdb)|*.fdb|Alle Dateien (*.*)|*.*",
            CheckFileExists = true,
            InitialDirectory = InitialDirectory()
        };
        if (dialog.ShowDialog(this) == true) Accept(dialog.FileName);
    }

    void New_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Neue Organizer-Datei anlegen",
            Filter = "Organizer-Datei (*.fdb)|*.fdb",
            DefaultExt = ".fdb",
            FileName = "Organizer.fdb",
            OverwritePrompt = false,
            InitialDirectory = InitialDirectory()
        };
        if (dialog.ShowDialog(this) != true) return;

        if (File.Exists(dialog.FileName))
        {
            var answer = MessageBox.Show(this,
                $"Die Datei\n{dialog.FileName}\nexistiert bereits.\n\nSoll sie geöffnet werden?",
                Title, MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;
        }
        Accept(dialog.FileName);
    }
}
