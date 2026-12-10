using System.Windows;
using System.Windows.Controls;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

public partial class PlannerDialog : Window
{
    readonly PlannerEvent _event;
    string _color;
    bool _ready;

    public PlannerDialog(PlannerEvent plannerEvent)
    {
        InitializeComponent();
        _event = plannerEvent;
        Title = plannerEvent.Id == 0 ? T("Neuer Zeitraum") : T("Zeitraum bearbeiten");

        TitleBox.Text = plannerEvent.Title;
        StartDate.SelectedDate = plannerEvent.StartDate;
        EndDate.SelectedDate = plannerEvent.EndDate;
        _color = PlannerKeys.NormalizeColor(plannerEvent.Color) ?? PlannerKeys.DefaultCustomColor;
        KindBox.ItemsSource = PlannerKeys.All;
        KindBox.SelectedItem = PlannerKeys.Get(plannerEvent.Kind);
        NotesBox.Text = plannerEvent.Notes;
        _ready = true;
        UpdateColorUi();

        if (string.IsNullOrWhiteSpace(plannerEvent.Title))
            TitleBox.Text = PlannerKeys.Get(plannerEvent.Kind).DisplayName;

        Loaded += (_, _) =>
        {
            TitleBox.Focus();
            TitleBox.SelectAll();
        };
    }

    void UpdateColorUi()
    {
        bool custom = KindBox.SelectedItem is PlannerKey { IsCustom: true };
        ColorButton.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        ColorSwatch.Background = PlannerKeys.CustomBrush(_color);
    }

    void KindBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        UpdateColorUi();
    }

    void ColorButton_Click(object sender, RoutedEventArgs e)
    {
        List<string> recent;
        try { recent = AppServices.Repo.GetRecentCustomColors(); }
        catch { recent = new List<string>(); }

        var title = string.IsNullOrWhiteSpace(TitleBox.Text) ? T("Vorschau") : TitleBox.Text.Trim();
        var picker = new ColorPickerDialog(_color, title, recent) { Owner = this };
        if (picker.ShowDialog() != true) return;
        _color = picker.SelectedColor;
        UpdateColorUi();
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text))
        {
            Ui.Warn(this, T("Bitte eine Bezeichnung eingeben."));
            return;
        }
        if (StartDate.SelectedDate is not DateTime start || EndDate.SelectedDate is not DateTime end)
        {
            Ui.Warn(this, T("Bitte Beginn und Ende wählen."));
            return;
        }
        if (end < start)
        {
            Ui.Warn(this, T("Das Ende liegt vor dem Beginn."));
            return;
        }

        _event.Title = TitleBox.Text.Trim();
        _event.StartDate = start.Date;
        _event.EndDate = end.Date;
        var key = KindBox.SelectedItem as PlannerKey ?? PlannerKeys.Get(null);
        _event.Kind = key.Name;
        _event.Color = key.IsCustom ? _color : "";
        _event.Notes = NotesBox.Text;
        DialogResult = true;
    }
}
