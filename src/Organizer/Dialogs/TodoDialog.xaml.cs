using System.Windows;
using Organizer.Data;
using Organizer.Services;

namespace Organizer.Dialogs;

public partial class TodoDialog : Window
{
    static readonly string[] Priorities = ["Keine", "Hoch", "Mittel", "Niedrig"];
    readonly TodoItem _todo;

    public TodoDialog(TodoItem todo)
    {
        InitializeComponent();
        _todo = todo;
        Title = todo.Id == 0 ? "Neue Aufgabe" : "Aufgabe bearbeiten";

        TitleBox.Text = todo.Title;
        StartDate.SelectedDate = todo.StartDate;
        DueDate.SelectedDate = todo.DueDate;
        PriorityBox.ItemsSource = Priorities;
        PriorityBox.SelectedIndex = Math.Clamp(todo.Priority, 0, 3);
        CategoryBox.ItemsSource = Categories.Names;
        CategoryBox.Text = todo.Category;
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
            Ui.Warn(this, "Bitte die Aufgabe beschreiben.");
            TitleBox.Focus();
            return;
        }
        if (StartDate.SelectedDate is DateTime s && DueDate.SelectedDate is DateTime d && d < s)
        {
            Ui.Warn(this, "Das Fälligkeitsdatum liegt vor dem Beginn.");
            return;
        }

        bool completed = CompletedBox.IsChecked == true;
        if (completed && !_todo.Completed) _todo.CompletedOn = DateTime.Today;

        _todo.Title = TitleBox.Text.Trim();
        _todo.StartDate = StartDate.SelectedDate?.Date;
        _todo.DueDate = DueDate.SelectedDate?.Date;
        _todo.Priority = Math.Max(0, PriorityBox.SelectedIndex);
        _todo.Category = CategoryBox.Text.Trim();
        _todo.Completed = completed;
        _todo.Notes = NotesBox.Text;
        DialogResult = true;
    }
}
