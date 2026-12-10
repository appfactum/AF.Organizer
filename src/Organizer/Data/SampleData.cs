using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Data;

/// <summary>Beispieldaten für eine neu angelegte Organizer-Datei.</summary>
internal static class SampleData
{
    public static void Seed(OrganizerRepository repo)
    {
        var today = DateTime.Today;
        var monday = Dates.StartOfWeek(today);

        repo.SaveAppointment(new Appointment
        {
            Title = T("Teambesprechung"), Start = today.AddHours(9), End = today.AddHours(10),
            Location = T("Besprechungsraum 2"), Category = "Geschäftlich", AlarmMinutes = 15
        });
        repo.SaveAppointment(new Appointment
        {
            Title = T("Mittagessen mit Anna"), Start = today.AddDays(1).AddHours(12.5), End = today.AddDays(1).AddHours(13.5),
            Location = "Ristorante Roma", Category = "Privat"
        });
        repo.SaveAppointment(new Appointment
        {
            Title = T("Kundentermin Beispiel GmbH"), Start = today.AddDays(2).AddHours(14), End = today.AddDays(2).AddHours(15.5),
            Category = "Wichtig", Notes = T("Angebot und Projektplan mitbringen.")
        });
        repo.SaveAppointment(new Appointment
        {
            Title = T("Fachmesse"), Start = today.AddDays(8), End = today.AddDays(9), AllDay = true,
            Location = T("Messe"), Category = "Reise"
        });
        repo.SaveAppointment(new Appointment
        {
            Title = T("Wochenplanung"), Start = monday.AddHours(8.5), End = monday.AddHours(9),
            Category = "Geschäftlich", Repeat = RepeatKind.Weekly
        });

        repo.SaveTodo(new TodoItem { Title = T("Reisekostenabrechnung einreichen"), DueDate = today.AddDays(-1), Priority = 1, Category = "Geschäftlich" });
        repo.SaveTodo(new TodoItem { Title = T("Angebot für Beispiel GmbH fertigstellen"), DueDate = today.AddDays(1), Priority = 1, Category = "Wichtig" });
        repo.SaveTodo(new TodoItem { Title = T("Geburtstagsgeschenk besorgen"), DueDate = today.AddDays(5), Priority = 2, Category = "Privat" });
        repo.SaveTodo(new TodoItem { Title = T("Fotos sortieren"), Priority = 3, Category = "Privat" });
        repo.SaveTodo(new TodoItem { Title = T("Organizer einrichten"), Completed = true, CompletedOn = today, Category = "Sonstiges" });

        repo.SaveContact(new Contact
        {
            Salutation = T("Herr"), FirstName = "Max", LastName = "Mustermann", Company = "Beispiel GmbH",
            JobTitle = T("Einkaufsleiter"), Street = T("Musterstraße 1"), Zip = "12345", City = T("Musterstadt"),
            Country = T("Deutschland"), PhoneWork = "+49 123 456789-0", PhoneMobile = "+49 170 1234567",
            Email = "max.mustermann@example.com", Web = "https://www.example.com", Category = "Geschäftlich",
            Birthday = new DateTime(1980, today.Month, Math.Min(today.Day + 3, DateTime.DaysInMonth(today.Year, today.Month)))
        });
        repo.SaveContact(new Contact
        {
            Salutation = T("Frau"), FirstName = "Anna", LastName = "Schmidt", Street = T("Lindenallee 7"), Zip = "54321",
            City = T("Beispielhausen"), PhoneHome = "+49 987 6543", Email = "anna.schmidt@example.org",
            Category = "Privat", Birthday = new DateTime(1985, 3, 14)
        });
        repo.SaveContact(new Contact
        {
            Company = "Druckerei Papierwerk", Street = T("Am Hafen 3"), Zip = "20000", City = T("Hafenstadt"),
            PhoneWork = "+49 40 111222", Fax = "+49 40 111223", Email = "info@example.net", Category = "Geschäftlich"
        });

        int year = today.Year;
        repo.SavePlannerEvent(new PlannerEvent { Title = T("Sommerurlaub"), StartDate = new DateTime(year, 8, 3), EndDate = new DateTime(year, 8, 14), Kind = "Urlaub" });
        repo.SavePlannerEvent(new PlannerEvent { Title = T("Jahreskonferenz"), StartDate = new DateTime(year, 9, 22), EndDate = new DateTime(year, 9, 24), Kind = "Konferenz" });
        repo.SavePlannerEvent(new PlannerEvent { Title = T("Projekt Relaunch"), StartDate = new DateTime(year, 3, 2), EndDate = new DateTime(year, 4, 30), Kind = "Projekt" });

        repo.SaveAnniversary(new Anniversary { Title = T("Hochzeitstag"), Day = 18, Month = 6, Year = 2012, Category = "Hochzeitstag" });
        repo.SaveAnniversary(new Anniversary { Title = T("Firmenjubiläum"), Day = 1, Month = 10, Year = 2005, Category = "Jahrestag" });

        repo.SaveNote(new NotePage
        {
            Title = T("Willkommen im Organizer"),
            SortOrder = 1,
            Modified = DateTime.Now,
            Content = IsEnglish ? WelcomeEnglish : WelcomeGerman
        });
    }

    // Begrüßungsseite des Notizbuchs (wird beim Anlegen einer Datei in der aktuellen Sprache gespeichert)
    const string WelcomeGerman =
        """
                Willkommen!

                Klicken Sie auf die farbigen Register rechts und links, um zwischen
                Kalender, Aufgaben, Adressen, Planer, Notizbuch und Jahrestagen zu wechseln.

                Blättern: die Eselsohren unten in den Seitenecken oder Bild↑ / Bild↓.
                Neuer Eintrag: Doppelklick auf eine freie Stelle oder Strg+N.
                Bearbeiten: Doppelklick auf einen Eintrag oder F2.
                Löschen: Entf.   Suchen: Strg+F.   Heute: Strg+T.
                Register direkt: Strg+1 … Strg+6.

                Termine lassen sich im Kalender per Drag & Drop auf einen anderen Tag ziehen.
                Im Planer markieren Sie einen Zeitraum, indem Sie mit gedrückter Maustaste
                über die Tage ziehen.

                Diese Seite wird automatisch gespeichert.
                """;

    const string WelcomeEnglish =
        """
        Welcome!

        Click the coloured tabs on the right and left to switch between
        Calendar, To Do, Addresses, Planner, Notepad and Anniversaries.

        Turn pages: the dog-ears in the bottom page corners or PgUp / PgDn.
        New entry: double-click an empty spot or Ctrl+N.
        Edit: double-click an entry or F2.
        Delete: Del.   Find: Ctrl+F.   Today: Ctrl+T.
        Jump to a section: Ctrl+1 … Ctrl+6.

        In the calendar, drag and drop appointments onto another day.
        In the planner, mark a period by dragging across the days
        with the mouse button held down.

        This page is saved automatically.
        """;
}
