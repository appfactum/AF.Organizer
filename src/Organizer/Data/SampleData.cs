using Organizer.Services;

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
            Title = "Teambesprechung", Start = today.AddHours(9), End = today.AddHours(10),
            Location = "Besprechungsraum 2", Category = "Geschäftlich", AlarmMinutes = 15
        });
        repo.SaveAppointment(new Appointment
        {
            Title = "Mittagessen mit Anna", Start = today.AddDays(1).AddHours(12.5), End = today.AddDays(1).AddHours(13.5),
            Location = "Ristorante Roma", Category = "Privat"
        });
        repo.SaveAppointment(new Appointment
        {
            Title = "Kundentermin Beispiel GmbH", Start = today.AddDays(2).AddHours(14), End = today.AddDays(2).AddHours(15.5),
            Category = "Wichtig", Notes = "Angebot und Projektplan mitbringen."
        });
        repo.SaveAppointment(new Appointment
        {
            Title = "Fachmesse", Start = today.AddDays(8), End = today.AddDays(9), AllDay = true,
            Location = "Messe", Category = "Reise"
        });
        repo.SaveAppointment(new Appointment
        {
            Title = "Wochenplanung", Start = monday.AddHours(8.5), End = monday.AddHours(9),
            Category = "Geschäftlich", Repeat = RepeatKind.Weekly
        });

        repo.SaveTodo(new TodoItem { Title = "Reisekostenabrechnung einreichen", DueDate = today.AddDays(-1), Priority = 1, Category = "Geschäftlich" });
        repo.SaveTodo(new TodoItem { Title = "Angebot für Beispiel GmbH fertigstellen", DueDate = today.AddDays(1), Priority = 1, Category = "Wichtig" });
        repo.SaveTodo(new TodoItem { Title = "Geburtstagsgeschenk besorgen", DueDate = today.AddDays(5), Priority = 2, Category = "Privat" });
        repo.SaveTodo(new TodoItem { Title = "Fotos sortieren", Priority = 3, Category = "Privat" });
        repo.SaveTodo(new TodoItem { Title = "Organizer einrichten", Completed = true, CompletedOn = today, Category = "Sonstiges" });

        repo.SaveContact(new Contact
        {
            Salutation = "Herr", FirstName = "Max", LastName = "Mustermann", Company = "Beispiel GmbH",
            JobTitle = "Einkaufsleiter", Street = "Musterstraße 1", Zip = "12345", City = "Musterstadt",
            Country = "Deutschland", PhoneWork = "+49 123 456789-0", PhoneMobile = "+49 170 1234567",
            Email = "max.mustermann@example.com", Web = "https://www.example.com", Category = "Geschäftlich",
            Birthday = new DateTime(1980, today.Month, Math.Min(today.Day + 3, DateTime.DaysInMonth(today.Year, today.Month)))
        });
        repo.SaveContact(new Contact
        {
            Salutation = "Frau", FirstName = "Anna", LastName = "Schmidt", Street = "Lindenallee 7", Zip = "54321",
            City = "Beispielhausen", PhoneHome = "+49 987 6543", Email = "anna.schmidt@example.org",
            Category = "Privat", Birthday = new DateTime(1985, 3, 14)
        });
        repo.SaveContact(new Contact
        {
            Company = "Druckerei Papierwerk", Street = "Am Hafen 3", Zip = "20000", City = "Hafenstadt",
            PhoneWork = "+49 40 111222", Fax = "+49 40 111223", Email = "info@example.net", Category = "Geschäftlich"
        });

        int year = today.Year;
        repo.SavePlannerEvent(new PlannerEvent { Title = "Sommerurlaub", StartDate = new DateTime(year, 8, 3), EndDate = new DateTime(year, 8, 14), Kind = "Urlaub" });
        repo.SavePlannerEvent(new PlannerEvent { Title = "Jahreskonferenz", StartDate = new DateTime(year, 9, 22), EndDate = new DateTime(year, 9, 24), Kind = "Konferenz" });
        repo.SavePlannerEvent(new PlannerEvent { Title = "Projekt Relaunch", StartDate = new DateTime(year, 3, 2), EndDate = new DateTime(year, 4, 30), Kind = "Projekt" });

        repo.SaveAnniversary(new Anniversary { Title = "Hochzeitstag", Day = 18, Month = 6, Year = 2012, Category = "Hochzeitstag" });
        repo.SaveAnniversary(new Anniversary { Title = "Firmenjubiläum", Day = 1, Month = 10, Year = 2005, Category = "Jahrestag" });

        repo.SaveNote(new NotePage
        {
            Title = "Willkommen im Organizer",
            SortOrder = 1,
            Modified = DateTime.Now,
            Content =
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
                """
        });
    }
}
