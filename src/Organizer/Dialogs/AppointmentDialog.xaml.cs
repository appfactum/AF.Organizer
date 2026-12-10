using System.Windows;
using System.Windows.Controls;
using Organizer.Data;
using Organizer.Services;

namespace Organizer.Dialogs;

public partial class AppointmentDialog : Window
{
    sealed record AlarmOption(int Minutes, string Label)
    {
        public override string ToString() => Label;
    }

    static readonly AlarmOption[] Alarms =
    [
        new(-1, "Keine"),
        new(0, "Zu Beginn"),
        new(5, "5 Minuten vorher"),
        new(10, "10 Minuten vorher"),
        new(15, "15 Minuten vorher"),
        new(30, "30 Minuten vorher"),
        new(60, "1 Stunde vorher"),
        new(120, "2 Stunden vorher"),
        new(1440, "1 Tag vorher"),
    ];

    static readonly string[] Repeats = ["Keine", "Täglich", "Wöchentlich", "Monatlich", "Jährlich"];

    readonly Appointment _appointment;
    readonly bool _ready;
    DateTime? _previousStart;

    public AppointmentDialog(Appointment appointment)
    {
        InitializeComponent();
        _appointment = appointment;
        Title = appointment.Id == 0 ? "Neuer Termin" : "Termin bearbeiten";

        TitleBox.Text = appointment.Title;
        StartDate.SelectedDate = appointment.Start.Date;
        StartTime.Text = appointment.Start.ToString("HH:mm");
        EndDate.SelectedDate = appointment.End.Date;
        EndTime.Text = appointment.End.ToString("HH:mm");
        AllDayBox.IsChecked = appointment.AllDay;
        LocationBox.Text = appointment.Location;
        CategoryBox.ItemsSource = Categories.Names;
        CategoryBox.Text = appointment.Category;
        AlarmBox.ItemsSource = Alarms;
        AlarmBox.SelectedItem = Alarms.FirstOrDefault(a => a.Minutes == appointment.AlarmMinutes) ?? Alarms[0];
        RepeatBox.ItemsSource = Repeats;
        RepeatBox.SelectedIndex = (int)appointment.Repeat;
        RepeatUntil.SelectedDate = appointment.RepeatUntil;
        NotesBox.Text = appointment.Notes;

        _previousStart = StartDate.SelectedDate;
        _ready = true;
        UpdateEnabled();

        Loaded += (_, _) =>
        {
            TitleBox.Focus();
            TitleBox.SelectAll();
        };
    }

    void UpdateEnabled()
    {
        if (!_ready) return;
        bool timed = AllDayBox.IsChecked != true;
        StartTime.IsEnabled = timed;
        EndTime.IsEnabled = timed;
        RepeatUntil.IsEnabled = RepeatBox.SelectedIndex > 0;
    }

    void AllDay_Changed(object sender, RoutedEventArgs e) => UpdateEnabled();
    void RepeatBox_Changed(object sender, SelectionChangedEventArgs e) => UpdateEnabled();

    /// <summary>Verschiebt das Enddatum mit, wenn das Beginndatum geändert wird.</summary>
    void StartDate_Changed(object? sender, SelectionChangedEventArgs e)
    {
        if (!_ready) return;
        if (_previousStart is DateTime oldStart && StartDate.SelectedDate is DateTime newStart
            && EndDate.SelectedDate is DateTime end)
        {
            EndDate.SelectedDate = end + (newStart - oldStart);
        }
        _previousStart = StartDate.SelectedDate;
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text))
        {
            Ui.Warn(this, "Bitte einen Titel eingeben.");
            TitleBox.Focus();
            return;
        }
        if (StartDate.SelectedDate is not DateTime startDay)
        {
            Ui.Warn(this, "Bitte ein Beginndatum wählen.");
            return;
        }
        var endDay = EndDate.SelectedDate ?? startDay;

        DateTime start, end;
        bool allDay = AllDayBox.IsChecked == true;
        if (allDay)
        {
            start = startDay.Date;
            end = endDay.Date;
        }
        else
        {
            if (!Dates.TryParseTime(StartTime.Text, out var startTime))
            {
                Ui.Warn(this, "Die Beginnzeit ist ungültig (Beispiel: 9:30).");
                StartTime.Focus();
                return;
            }
            if (!Dates.TryParseTime(EndTime.Text, out var endTime))
            {
                Ui.Warn(this, "Die Endzeit ist ungültig (Beispiel: 10:30).");
                EndTime.Focus();
                return;
            }
            start = startDay.Date + startTime;
            end = endDay.Date + endTime;
        }

        if (end < start)
        {
            Ui.Warn(this, "Das Ende liegt vor dem Beginn.");
            return;
        }

        var repeat = (RepeatKind)Math.Max(0, RepeatBox.SelectedIndex);
        var until = repeat == RepeatKind.None ? null : RepeatUntil.SelectedDate?.Date;
        if (until is DateTime u && u < start.Date)
        {
            Ui.Warn(this, "Das Ende der Wiederholung liegt vor dem ersten Termin.");
            return;
        }

        int alarm = (AlarmBox.SelectedItem as AlarmOption)?.Minutes ?? -1;
        if (start != _appointment.Start || alarm != _appointment.AlarmMinutes || repeat != _appointment.Repeat)
            _appointment.LastAlarm = null;

        _appointment.Title = TitleBox.Text.Trim();
        _appointment.Start = start;
        _appointment.End = end;
        _appointment.AllDay = allDay;
        _appointment.Location = LocationBox.Text.Trim();
        _appointment.Category = CategoryBox.Text.Trim();
        _appointment.AlarmMinutes = alarm;
        _appointment.Repeat = repeat;
        _appointment.RepeatUntil = until;
        _appointment.Notes = NotesBox.Text;

        DialogResult = true;
    }
}
