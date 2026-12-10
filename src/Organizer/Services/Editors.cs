using System.Windows;
using Organizer.Data;
using Organizer.Dialogs;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Öffnet die Bearbeitungsdialoge und speichert bei OK.</summary>
public static class Editors
{
    static bool Show(Window dialog)
    {
        dialog.Owner = Application.Current.MainWindow;
        return dialog.ShowDialog() == true;
    }

    static OrganizerRepository Repo => AppServices.Repo;

    // Termine
    public static bool EditAppointment(Appointment a)
    {
        var copy = a.Clone();
        if (!Show(new AppointmentDialog(copy))) return false;
        Repo.SaveAppointment(copy);
        a.Id = copy.Id;
        return true;
    }

    public static bool EditAppointmentById(int id)
        => Repo.GetAppointment(id) is { } a && EditAppointment(a);

    // Aufgaben
    public static bool EditTodo(TodoItem t)
    {
        var copy = t.Clone();
        if (!Show(new TodoDialog(copy))) return false;
        Repo.SaveTodo(copy);
        t.Id = copy.Id;
        return true;
    }

    public static bool EditTodoById(int id) => Repo.GetTodo(id) is { } t && EditTodo(t);

    // Adressen
    public static bool EditContact(Contact c)
    {
        var copy = c.Clone();
        if (!Show(new ContactDialog(copy))) return false;
        Repo.SaveContact(copy);
        c.Id = copy.Id;
        return true;
    }

    public static bool EditContactById(int id) => Repo.GetContact(id) is { } c && EditContact(c);

    // Planer
    public static bool EditPlanner(PlannerEvent e)
    {
        var copy = e.Clone();
        if (!Show(new PlannerDialog(copy))) return false;
        Repo.SavePlannerEvent(copy);
        e.Id = copy.Id;
        return true;
    }

    public static bool EditPlannerById(int id) => Repo.GetPlannerEvent(id) is { } e && EditPlanner(e);

    // Jahrestage
    public static bool EditAnniversary(Anniversary a)
    {
        var copy = a.Clone();
        if (!Show(new AnniversaryDialog(copy))) return false;
        Repo.SaveAnniversary(copy);
        a.Id = copy.Id;
        return true;
    }

    public static bool EditAnniversaryById(int id) => Repo.GetAnniversary(id) is { } a && EditAnniversary(a);

    /// <summary>Bearbeitet einen Kalendereintrag passend zu seiner Art.</summary>
    public static bool EditEntry(CalendarEntry entry) => entry.Kind switch
    {
        EntryKind.Appointment => EditAppointmentById(entry.Id),
        EntryKind.Todo => EditTodoById(entry.Id),
        EntryKind.Anniversary => EditAnniversaryById(entry.Id),
        EntryKind.Birthday => EditContactById(entry.Id),
        _ => false
    };

    /// <summary>Löscht einen Kalendereintrag nach Rückfrage.</summary>
    public static bool DeleteEntry(CalendarEntry entry)
    {
        switch (entry.Kind)
        {
            case EntryKind.Appointment:
                var a = Repo.GetAppointment(entry.Id);
                if (a == null) return false;
                var msg = a.IsRecurring
                    ? F("Der Termin „{0}“ ist ein Serientermin.\nSoll die gesamte Serie gelöscht werden?", a.Title)
                    : F("Termin „{0}“ wirklich löschen?", a.Title);
                if (!Ui.Confirm(msg)) return false;
                Repo.DeleteAppointment(a.Id);
                return true;
            case EntryKind.Todo:
                if (!Ui.Confirm(T("Aufgabe wirklich löschen?"))) return false;
                Repo.DeleteTodo(entry.Id);
                return true;
            case EntryKind.Anniversary:
                if (!Ui.Confirm(T("Jahrestag wirklich löschen?"))) return false;
                Repo.DeleteAnniversary(entry.Id);
                return true;
            case EntryKind.Birthday:
                Ui.Info(T("Geburtstage stammen aus den Adressen. Bitte das Geburtsdatum in der Adresskarte ändern."));
                return false;
            default:
                Ui.Info(T("Feiertage können nicht gelöscht werden."));
                return false;
        }
    }
}
