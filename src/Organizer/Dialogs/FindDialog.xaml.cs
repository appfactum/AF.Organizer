using System.Windows;
using System.Windows.Input;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>Volltextsuche über alle Bereiche des Organizers.</summary>
public partial class FindDialog : Window
{
    static string _lastQuery = "";

    public SearchHit? SelectedHit { get; private set; }

    public FindDialog()
    {
        InitializeComponent();
        QueryBox.Text = _lastQuery;
        Loaded += (_, _) =>
        {
            QueryBox.Focus();
            QueryBox.SelectAll();
        };
    }

    void Search_Click(object sender, RoutedEventArgs e)
    {
        var query = QueryBox.Text.Trim();
        _lastQuery = query;
        if (query.Length == 0)
        {
            ResultList.ItemsSource = null;
            ResultText.Text = "";
            return;
        }

        Mouse.OverrideCursor = Cursors.Wait;
        try
        {
            var hits = AppServices.Repo.Search(query);
            ResultList.ItemsSource = hits;
            ResultText.Text = hits.Count == 0 ? T("Keine Treffer.") : F("{0} Treffer", hits.Count);
            if (hits.Count > 0)
            {
                ResultList.SelectedIndex = 0;
                ResultList.Focus();
            }
        }
        finally
        {
            Mouse.OverrideCursor = null;
        }
    }

    void Go_Click(object sender, RoutedEventArgs e) => Go();

    void ResultList_MouseDoubleClick(object sender, MouseButtonEventArgs e) => Go();

    void Go()
    {
        if (ResultList.SelectedItem is not SearchHit hit) return;
        SelectedHit = hit;
        DialogResult = true;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        // Enter in der Trefferliste springt zum Eintrag statt neu zu suchen
        if (e.Key == Key.Enter && ResultList.IsKeyboardFocusWithin)
        {
            Go();
            e.Handled = true;
            return;
        }
        base.OnPreviewKeyDown(e);
    }
}
