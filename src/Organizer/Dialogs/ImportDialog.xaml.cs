using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>Vorschau und Optionen für den Import einer Austauschdatei (*.orgx).</summary>
public partial class ImportDialog : Window
{
    readonly ExchangeFile _file;
    readonly Dictionary<SectionKind, CheckBox> _boxes = new();

    /// <summary>Ergebnis des Imports (nach OK).</summary>
    public ImportResult? Result { get; private set; }

    public ImportDialog(ExchangeFile file, string path)
    {
        InitializeComponent();
        _file = file;
        var repo = AppServices.Repo;

        FileText.Text = Path.GetFileName(path);
        var source = string.IsNullOrWhiteSpace(file.SourceName) ? T("einem Organizer") : $"„{file.SourceName}“";
        SourceText.Text = F("Exportiert am {0:dd.MM.yyyy} um {1:HH:mm} Uhr aus {2}", file.ExportedAt, file.ExportedAt, source) +
                          (string.IsNullOrWhiteSpace(file.AppVersion) ? "." : F(" (Organizer {0}).", file.AppVersion));
        try
        {
            if (string.Equals(file.SourceOrganizerId, repo.GetOrganizerId(), StringComparison.OrdinalIgnoreCase))
                SameOrganizerText.Visibility = Visibility.Visible;
        }
        catch
        {
            // nur ein Hinweis
        }

        foreach (var info in SectionCatalog.All)
        {
            var uids = file.UidsOf(info.Kind).ToList();
            if (uids.Count == 0) continue;

            // Vorschau: wie viele Einträge gibt es hier schon (gleiche Kennung)?
            var index = repo.GetUidIndex(info.Kind);
            int existing = uids.Count(u => Guid.TryParse(u, out var g) && index.ContainsKey(g.ToString("D")));
            int fresh = uids.Count - existing;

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
            row.Children.Add(new TextBlock { Text = info.Title, FontWeight = FontWeights.SemiBold, Width = 100, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock { Text = ExportDialog.ItemText(info.Kind, uids.Count), Width = 110, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(new TextBlock
            {
                Text = existing == 0 ? T("alle neu") : fresh == 0 ? T("alle bereits vorhanden") : F("{0} neu, {1} vorhanden", fresh, existing),
                Foreground = Palette.InkSoft, VerticalAlignment = VerticalAlignment.Center
            });

            var box = new CheckBox
            {
                Content = row, IsChecked = true, Margin = new Thickness(0, 4, 0, 4),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            _boxes[info.Kind] = box;
            SectionPanel.Children.Add(box);
        }

        if (_boxes.Count == 0)
            SectionPanel.Children.Add(new TextBlock { Text = T("Die Datei enthält keine Einträge."), FontStyle = FontStyles.Italic, Foreground = Palette.InkSoft });

        int links = file.Links?.Count ?? 0;
        LinksBox.Content = F("Verknüpfungen übernehmen ({0})", links);
        LinksBox.Visibility = links > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    ImportMode Mode => ModeAlways.IsChecked == true ? ImportMode.AlwaysOverwrite
                     : ModeOnlyNew.IsChecked == true ? ImportMode.OnlyNew
                     : ImportMode.UpdateIfNewer;

    void Import_Click(object sender, RoutedEventArgs e)
    {
        var sections = _boxes.Where(kv => kv.Value.IsChecked == true).Select(kv => kv.Key).ToList();
        if (sections.Count == 0)
        {
            Ui.Warn(this, T("Bitte mindestens einen Bereich auswählen."));
            return;
        }
        if (Mode == ImportMode.AlwaysOverwrite &&
            MessageBox.Show(this, T("Vorhandene Einträge werden ohne Rücksicht auf das Änderungsdatum überschrieben.\n\nFortfahren?"),
                Title, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            Result = ExchangeService.Import(AppServices.Repo, _file, sections, Mode,
                LinksBox.Visibility == Visibility.Visible && LinksBox.IsChecked == true);
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show(this, F("Der Import ist fehlgeschlagen:\n\n{0}", ex.Message), Title, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
        DialogResult = true;
    }
}
