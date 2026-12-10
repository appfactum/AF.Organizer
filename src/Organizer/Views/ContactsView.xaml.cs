using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using Organizer.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Views;

/// <summary>Adressbuch mit Buchstabenregister A–Z und Karteikarten-Ansicht.</summary>
public partial class ContactsView : UserControl, ISection
{
    const string Letters = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";

    List<Contact> _all = new();
    List<Contact> _shown = new();
    string? _letter;
    int? _selectId;
    readonly StackPanel _toolbar;

    public ContactsView()
    {
        InitializeComponent();
        _toolbar = BuildToolbar();
        Book.PreviousPage += (_, _) => PageBack();
        Book.NextPage += (_, _) => PageForward();
    }

    public string Title => T("Adressen");
    public FrameworkElement? Toolbar => _toolbar;
    public event EventHandler<string>? StatusChanged;

    StackPanel BuildToolbar()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        var add = new Button
        {
            Content = T("＋ Neue Adresse"), Style = (Style)FindResource("ToolTextButton"),
            ToolTip = new SuperTip(T("Neue Adresse"), T("Legt eine neue Adresskarte an."), T("Doppelklick auf eine freie Stelle der Adressliste legt ebenfalls eine Karte an."), "Strg+N")
        };
        add.Click += (_, _) => NewItem();
        panel.Children.Add(add);

        var export = new Button
        {
            Content = T("vCard-Export…"), Style = (Style)FindResource("ToolTextButton"),
            ToolTip = new SuperTip(T("vCard-Export"), T("Speichert die angezeigten Adressen als vCard-Datei (.vcf) für Outlook, Thunderbird oder das Smartphone."), T("Mit Buchstabenregister oder Schnellsuche vorher filtern, um nur einen Teil zu exportieren."))
        };
        export.Click += (_, _) => ExportVCard();
        panel.Children.Add(export);
        return panel;
    }

    // ------------------------------------------------------------ ISection

    public void Refresh()
    {
        if (ContactList.SelectedItem is Contact current) _selectId ??= current.Id;
        _all = AppServices.Repo.GetContacts();
        BuildLetters();
        ApplyFilter();
    }

    public void NewItem()
    {
        var c = new Contact { Category = "Geschäftlich", Country = T("Deutschland") };
        if (Editors.EditContact(c))
        {
            _selectId = c.Id;
            _letter = null;
            Refresh();
        }
    }

    public void EditSelected()
    {
        if (ContactList.SelectedItem is not Contact c) return;
        _selectId = c.Id;
        if (Editors.EditContactById(c.Id)) Refresh();
    }

    public void DeleteSelected()
    {
        if (ContactList.SelectedItem is not Contact c) return;
        if (!Ui.Confirm(F("Adresse „{0}“ wirklich löschen?", c.DisplayName))) return;
        AppServices.Repo.DeleteContact(c.Id);
        _selectId = null;
        Refresh();
    }

    public void GoToday()
    {
        _letter = null;
        SearchBox.Text = "";
        ApplyFilter();
    }

    /// <summary>Blättern = zum vorigen/nächsten Buchstaben mit Einträgen.</summary>
    public void PageBack() => StepLetter(-1);
    public void PageForward() => StepLetter(1);

    public void Flush() { }

    public void ShowItem(int id, DateTime? date)
    {
        _letter = null;
        SearchBox.Text = "";
        _selectId = id;
        Refresh();
    }

    public void Reveal(int id) => ShowItem(id, null);

    // ------------------------------------------------------------ Filter & Register

    static bool StartsWithLetter(Contact c, string letter)
        => CultureInfo.CurrentCulture.CompareInfo.IsPrefix(c.SortKey.Trim(), letter,
               CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace);

    void BuildLetters()
    {
        LetterPanel.Children.Clear();
        LetterPanel.Children.Add(LetterButton("★", null, _all.Count > 0));
        foreach (var ch in Letters)
        {
            var letter = ch.ToString();
            LetterPanel.Children.Add(LetterButton(letter, letter, _all.Any(c => StartsWithLetter(c, letter))));
        }
    }

    Button LetterButton(string text, string? letter, bool hasEntries)
    {
        bool active = letter == _letter;
        var button = new Button
        {
            Content = text,
            Style = (Style)FindResource("LetterTab"),
            Opacity = hasEntries ? 1 : 0.45,
            ToolTip = letter == null
                ? new SuperTip(T("Alle Adressen"), T("Zeigt alle Adressen des Adressbuchs."), null)
                : new SuperTip(F("Buchstabe {0}", letter), F("Zeigt alle Adressen, deren Nachname (bzw. Firma) mit {0} beginnt.", letter),
                    hasEntries ? T("Beim Ziehen eines Verknüpfungspunkts hier verweilen schlägt diesen Buchstaben auf.") : T("Unter diesem Buchstaben gibt es noch keine Adressen."))
        };
        if (active)
        {
            button.SetResourceReference(BackgroundProperty, "SectionAccentBrush");
            button.Foreground = Brushes.White;
        }
        else
        {
            button.SetResourceReference(BackgroundProperty, "SectionTintBrush");
        }
        button.Click += (_, _) =>
        {
            _letter = letter;
            BuildLetters();
            ApplyFilter();
        };
        // Beim Ziehen eines Verknüpfungspunkts auf dem Buchstaben verweilen = Buchstabe aufschlagen
        DragHover.Attach(button, () =>
        {
            if (_letter == letter) return;
            _letter = letter;
            BuildLetters();
            ApplyFilter();
        }, delayMilliseconds: 250);
        return button;
    }

    void StepLetter(int direction)
    {
        var available = Letters.Select(c => c.ToString()).Where(l => _all.Any(c => StartsWithLetter(c, l))).ToList();
        if (available.Count == 0) return;
        int index = _letter == null ? (direction > 0 ? -1 : available.Count) : available.IndexOf(_letter);
        if (index < 0 && _letter != null)
        {
            // aktueller Buchstabe hat keine Einträge: nächsten passenden suchen
            index = direction > 0
                ? available.FindLastIndex(l => string.CompareOrdinal(l, _letter) < 0)
                : available.FindIndex(l => string.CompareOrdinal(l, _letter) > 0);
            if (index < 0) index = direction > 0 ? -1 : available.Count;
        }
        int next = Math.Clamp(index + direction, 0, available.Count - 1);
        _letter = available[next];
        BuildLetters();
        ApplyFilter();
    }

    void ApplyFilter()
    {
        var query = SearchBox.Text.Trim();
        IEnumerable<Contact> list = _all;
        if (_letter != null) list = list.Where(c => StartsWithLetter(c, _letter));
        if (query.Length > 0) list = list.Where(c => c.Matches(query));
        _shown = list.OrderBy(c => c.SortKey, StringComparer.CurrentCultureIgnoreCase)
                     .ThenBy(c => c.FirstName, StringComparer.CurrentCultureIgnoreCase)
                     .ToList();
        ContactList.ItemsSource = _shown;

        Contact? select = null;
        if (_selectId is int id) select = _shown.FirstOrDefault(c => c.Id == id);
        select ??= _shown.FirstOrDefault();
        _selectId = null;
        ContactList.SelectedItem = select;
        if (select != null) ContactList.ScrollIntoView(select);
        ShowDetail(select);

        Book.LeftHeader = _letter == null ? T("Adressen") : F("Adressen · {0}", _letter);
        CountText.Text = F("{0} von {1} Adressen", _shown.Count, _all.Count);
        StatusChanged?.Invoke(this, CountText.Text);
    }

    void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!IsLoaded) return;
        ApplyFilter();
    }

    void ContactList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        => ShowDetail(ContactList.SelectedItem as Contact);

    void ContactList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Ui.FindAncestor<LinkPoint>(e.OriginalSource as DependencyObject) != null) return;
        if (Ui.FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject) != null) EditSelected();
        else NewItem();
    }

    // ------------------------------------------------------------ Karteikarte

    void ShowDetail(Contact? c)
    {
        DetailPanel.Children.Clear();
        if (c == null)
        {
            Book.RightHeader = "";
            DetailPanel.Children.Add(new TextBlock
            {
                Text = T("Keine Adresse ausgewählt.\nDoppelklick links auf eine freie Stelle legt eine neue Adresse an."),
                Foreground = Palette.InkSoft, FontStyle = FontStyles.Italic, TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        Book.RightHeader = c.DisplayName;

        var card = new StackPanel();
        var nameRow = new DockPanel();
        var link = new LinkPoint { Target = c.Link, Margin = new Thickness(8, 4, 0, 0), VerticalAlignment = VerticalAlignment.Top };
        link.LayoutTransform = new ScaleTransform(1.25, 1.25);
        DockPanel.SetDock(link, Dock.Right);
        nameRow.Children.Add(link);
        nameRow.Children.Add(new TextBlock
        {
            Text = c.FullName, FontFamily = Ui.HeadFont, FontSize = 22, TextWrapping = TextWrapping.Wrap,
            Foreground = Palette.Ink
        });
        card.Children.Add(nameRow);
        if (c.IsPersonCard && (c.JobTitle.Length > 0 || c.Company.Length > 0))
            card.Children.Add(new TextBlock
            {
                Text = string.Join(" · ", new[] { c.JobTitle, c.Company }.Where(s => !string.IsNullOrWhiteSpace(s))),
                Foreground = Palette.InkSoft, FontSize = 14, Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap
            });

        Section(card, T("Anschrift"));
        Row(card, T("Straße"), c.Street);
        Row(card, T("Ort"), c.CityLine);
        Row(card, T("Land"), c.Country);

        Section(card, T("Telefon"));
        Row(card, T("Geschäftlich"), c.PhoneWork, () => Ui.OpenShell("tel:" + Digits(c.PhoneWork)));
        Row(card, T("Privat"), c.PhoneHome, () => Ui.OpenShell("tel:" + Digits(c.PhoneHome)));
        Row(card, T("Mobil"), c.PhoneMobile, () => Ui.OpenShell("tel:" + Digits(c.PhoneMobile)));
        Row(card, T("Fax"), c.Fax);

        Section(card, T("Internet"));
        Row(card, T("E-Mail"), c.Email, () => Ui.OpenShell("mailto:" + c.Email.Trim()));
        Row(card, T("Web"), c.Web, () => Ui.OpenShell(c.Web.Contains("://") ? c.Web.Trim() : "https://" + c.Web.Trim()));

        if (c.Birthday != null || !string.IsNullOrWhiteSpace(c.Category))
        {
            Section(card, T("Sonstiges"));
            if (c.Birthday is DateTime birthday)
            {
                var today = DateTime.Today;
                int age = today.Year - birthday.Year - (today < Anniversary.DateIn(today.Year, birthday.Month, birthday.Day) ? 1 : 0);
                Row(card, T("Geburtstag"), F("{0:dd.MM.yyyy} ({1} Jahre)", birthday, age));
            }
            Row(card, T("Kategorie"), Display(c.Category));
        }

        if (!string.IsNullOrWhiteSpace(c.Notes))
        {
            Section(card, T("Notizen"));
            card.Children.Add(new TextBlock { Text = c.Notes.Trim(), TextWrapping = TextWrapping.Wrap, Foreground = Palette.Ink });
        }

        var edit = new Button { Content = T("Bearbeiten…"), Style = (Style)FindResource("PaperButton"),
            ToolTip = new SuperTip(T("Adresse bearbeiten"), T("Öffnet die Adresskarte zum Bearbeiten."), null, "F2"), Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        edit.Click += (_, _) => EditSelected();
        card.Children.Add(edit);

        DetailPanel.Children.Add(new Border
        {
            Background = Palette.Card, BorderBrush = Palette.Rule, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4), Padding = new Thickness(16, 12, 16, 14), Child = card
        });
    }

    static string Digits(string phone) => new string(phone.Where(ch => char.IsDigit(ch) || ch == '+').ToArray());

    static void Section(Panel panel, string title)
    {
        var text = new TextBlock { Text = title, Style = (Style)Application.Current.FindResource("SubHeaderText"), Margin = new Thickness(0, 10, 0, 2) };
        panel.Children.Add(text);
    }

    static void Row(Panel panel, string label, string? value, Action? click = null)
    {
        if (string.IsNullOrWhiteSpace(value)) return;
        var grid = new Grid { Margin = new Thickness(0, 1, 0, 1) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(new TextBlock { Text = label, Foreground = Palette.InkSoft });

        var valueText = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Palette.Ink };
        if (click != null)
        {
            var link = new Hyperlink(new Run(value.Trim()));
            link.Click += (_, _) => click();
            valueText.Inlines.Add(link);
        }
        else
        {
            valueText.Text = value.Trim();
        }
        Grid.SetColumn(valueText, 1);
        grid.Children.Add(valueText);
        panel.Children.Add(grid);
    }

    void ExportVCard()
    {
        var dialog = new SaveFileDialog
        {
            Title = T("Adressen exportieren"),
            Filter = "vCard (*.vcf)|*.vcf",
            DefaultExt = ".vcf",
            FileName = "Adressen.vcf"
        };
        if (dialog.ShowDialog(Window.GetWindow(this)) != true) return;
        var list = _shown.Count > 0 ? _shown : _all;
        VCardExporter.Export(list, dialog.FileName);
        StatusChanged?.Invoke(this, F("{0} Adressen exportiert nach {1}", list.Count, dialog.FileName));
    }
}
