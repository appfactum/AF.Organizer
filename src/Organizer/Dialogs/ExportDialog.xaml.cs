using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using Organizer.Data;
using Organizer.Services;

namespace Organizer.Dialogs;

/// <summary>Auswahl der Bereiche für den Export in eine Austauschdatei (*.orgx).</summary>
public partial class ExportDialog : Window
{
    readonly Dictionary<SectionKind, CheckBox> _boxes = new();
    readonly Dictionary<SectionKind, int> _counts = new();

    /// <summary>Meldung für die Statuszeile nach erfolgreichem Export.</summary>
    public string ResultMessage { get; private set; } = "";

    public ExportDialog(SectionKind current)
    {
        InitializeComponent();
        var repo = AppServices.Repo;

        foreach (var info in SectionCatalog.All)
        {
            int count = repo.CountOf(info.Kind);
            _counts[info.Kind] = count;

            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0),
                Background = Palette.FromHex(info.TabColor),
                Child = new TextBlock
                {
                    Text = info.Glyph, FontFamily = Ui.IconFont, FontSize = 11, Foreground = Palette.Ink,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            });
            row.Children.Add(new TextBlock { Text = info.Title, FontWeight = FontWeights.SemiBold, Width = 110, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock
            {
                Text = ItemText(info.Kind, count), Foreground = Palette.InkSoft, VerticalAlignment = VerticalAlignment.Center
            });

            var box = new CheckBox
            {
                Content = row, Margin = new Thickness(0, 4, 0, 4), VerticalContentAlignment = VerticalAlignment.Center,
                IsChecked = info.Kind == current && count > 0,
                IsEnabled = count > 0
            };
            box.Checked += (_, _) => UpdateTotal();
            box.Unchecked += (_, _) => UpdateTotal();
            _boxes[info.Kind] = box;
            SectionPanel.Children.Add(box);
        }

        // Ist der aktuelle Bereich leer, alles mit Inhalt vorschlagen
        if (!_boxes.Values.Any(b => b.IsChecked == true))
            foreach (var box in _boxes.Values.Where(b => b.IsEnabled)) box.IsChecked = true;
        UpdateTotal();
    }

    /// <summary>"12 Termine", "1 Adresse" …</summary>
    public static string ItemText(SectionKind kind, int count)
    {
        var (one, many) = kind switch
        {
            SectionKind.Calendar => ("Termin", "Termine"),
            SectionKind.Todo => ("Aufgabe", "Aufgaben"),
            SectionKind.Contacts => ("Adresse", "Adressen"),
            SectionKind.Planner => ("Zeitraum", "Zeiträume"),
            SectionKind.Notepad => ("Seite", "Seiten"),
            _ => ("Jahrestag", "Jahrestage")
        };
        return count == 0 ? "keine Einträge" : $"{count} {(count == 1 ? one : many)}";
    }

    List<SectionKind> Selected => _boxes.Where(kv => kv.Value.IsChecked == true).Select(kv => kv.Key).ToList();

    void UpdateTotal()
    {
        int total = Selected.Sum(k => _counts[k]);
        TotalText.Text = total == 0 ? "" : $"{total} Einträge ausgewählt";
    }

    void All_Click(object sender, RoutedEventArgs e)
    {
        foreach (var box in _boxes.Values.Where(b => b.IsEnabled)) box.IsChecked = true;
    }

    void None_Click(object sender, RoutedEventArgs e)
    {
        foreach (var box in _boxes.Values) box.IsChecked = false;
    }

    void Export_Click(object sender, RoutedEventArgs e)
    {
        var sections = Selected;
        if (sections.Count == 0)
        {
            Ui.Warn(this, "Bitte mindestens einen Bereich auswählen.");
            return;
        }

        var name = Path.GetFileNameWithoutExtension(AppServices.Db.FilePath);
        var part = sections.Count == 1 ? SectionCatalog.Get(sections[0]).Title : "Export";
        var dialog = new SaveFileDialog
        {
            Title = "Austauschdatei speichern",
            Filter = ExchangeService.FileFilter,
            DefaultExt = ExchangeService.FileExtension,
            FileName = $"{name}_{part}_{DateTime.Now:yyyy-MM-dd}{ExchangeService.FileExtension}"
        };
        if (dialog.ShowDialog(this) != true) return;

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            var (counts, links) = ExchangeService.Export(AppServices.Repo, dialog.FileName, sections, LinksBox.IsChecked == true);
            int total = counts.Values.Sum();
            ResultMessage = $"{total} Einträge" + (links > 0 ? $" und {links} Verknüpfungen" : "") +
                            $" exportiert nach {dialog.FileName}";
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show(this, $"Der Export ist fehlgeschlagen:\n\n{ex.Message}", Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
        DialogResult = true;
    }
}
