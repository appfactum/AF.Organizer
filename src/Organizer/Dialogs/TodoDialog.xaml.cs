using System.Windows;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

public partial class TodoDialog : Window
{
    readonly string[] Priorities = [T("Keine"), T("Hoch"), T("Mittel"), T("Niedrig")];
    readonly TodoItem _todo;

    public TodoDialog(TodoItem todo)
    {
        InitializeComponent();
        _todo = todo;
        Title = todo.Id == 0 ? T("Neue Aufgabe") : T("Aufgabe bearbeiten");

        TitleBox.Text = todo.Title;
        StartDate.SelectedDate = todo.StartDate;
        DueDate.SelectedDate = todo.DueDate;
        PriorityBox.ItemsSource = Priorities;
        PriorityBox.SelectedIndex = Math.Clamp(todo.Priority, 0, 3);
        CategoryBox.ItemsSource = DisplayList(Categories.Names);
        CategoryBox.Text = Display(todo.Category);
        CompletedBox.IsChecked = todo.Completed;
        NotesBox.Text = todo.Notes;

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
            Ui.Warn(this, T("Bitte die Aufgabe beschreiben."));
            TitleBox.Focus();
            return;
        }
        if (StartDate.SelectedDate is DateTime s && DueDate.SelectedDate is DateTime d && d < s)
        {
            Ui.Warn(this, T("Das Fälligkeitsdatum liegt vor dem Beginn."));
            return;
        }

        bool completed = CompletedBox.IsChecked == true;
        if (completed && !_todo.Completed) _todo.CompletedOn = DateTime.Today;

        _todo.Title = TitleBox.Text.Trim();
        _todo.StartDate = StartDate.SelectedDate?.Date;
        _todo.DueDate = DueDate.SelectedDate?.Date;
        _todo.Priority = Math.Max(0, PriorityBox.SelectedIndex);
        _todo.Category = Stored(CategoryBox.Text, Categories.Names);
        _todo.Completed = completed;
        _todo.Notes = NotesBox.Text;
        DialogResult = true;
    }
}
