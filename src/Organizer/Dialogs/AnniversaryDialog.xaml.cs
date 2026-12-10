using System.Globalization;
using System.Windows;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

public partial class AnniversaryDialog : Window
{
    readonly Anniversary _anniversary;

    public AnniversaryDialog(Anniversary anniversary)
    {
        InitializeComponent();
        _anniversary = anniversary;
        Title = anniversary.Id == 0 ? T("Neuer Jahrestag") : T("Jahrestag bearbeiten");

        TitleBox.Text = anniversary.Title;
        DayBox.ItemsSource = Enumerable.Range(1, 31).ToList();
        DayBox.SelectedItem = Math.Clamp(anniversary.Day, 1, 31);
        MonthBox.ItemsSource = CultureInfo.CurrentCulture.DateTimeFormat.MonthNames.Take(12).ToList();
        MonthBox.SelectedIndex = Math.Clamp(anniversary.Month, 1, 12) - 1;
        YearBox.Text = anniversary.Year?.ToString() ?? "";
        CategoryBox.ItemsSource = DisplayList(AnniversaryCategories.Names);
        CategoryBox.Text = Display(anniversary.Category);
        NotesBox.Text = anniversary.Notes;

        Loaded += (_, _) =>
        {
            TitleBox.Focus();
            TitleBox.SelectAll();
        };
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text))
        {
            Ui.Warn(this, T("Bitte den Anlass eingeben."));
            return;
        }

        int month = MonthBox.SelectedIndex + 1;
        int day = DayBox.SelectedItem is int d ? d : 1;
        if (month < 1)
        {
            Ui.Warn(this, T("Bitte einen Monat wählen."));
            return;
        }
        if (day > DateTime.DaysInMonth(2024, month)) // 2024 = Schaltjahr, damit der 29.02. erlaubt ist
        {
            Ui.Warn(this, T("Diesen Tag gibt es im gewählten Monat nicht."));
            return;
        }

        int? year = null;
        var yearText = YearBox.Text.Trim();
        if (yearText.Length > 0)
        {
            if (!int.TryParse(yearText, out var y) || y < 1 || y > 9999)
            {
                Ui.Warn(this, T("Das Jahr ist ungültig."));
                return;
            }
            year = y;
        }

        _anniversary.Title = TitleBox.Text.Trim();
        _anniversary.Day = day;
        _anniversary.Month = month;
        _anniversary.Year = year;
        _anniversary.Category = Stored(CategoryBox.Text, AnniversaryCategories.Names);
        _anniversary.Notes = NotesBox.Text;
        DialogResult = true;
    }
}
