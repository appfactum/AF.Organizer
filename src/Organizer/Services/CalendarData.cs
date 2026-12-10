using System.Windows.Media;
using Organizer.Data;
using static Organizer.Services.Loc;

namespace Organizer.Services;

public enum EntryKind { Holiday, Anniversary, Birthday, Appointment, Todo }

/// <summary>Ein Eintrag, wie er auf einer Kalenderseite erscheint.</summary>
public sealed class CalendarEntry
{
    public EntryKind Kind { get; init; }
    public int Id { get; init; }
    /// <summary>Tag, auf dem der Eintrag angezeigt wird.</summary>
    public DateTime Date { get; init; }
    public DateTime? OccurrenceStart { get; init; }
    public string Text { get; init; } = "";
    public string TimeText { get; init; } = "";
    public string ToolTip { get; init; } = "";
    public Brush Brush { get; init; } = Palette.DefaultEntry;
    public Brush TextBrush { get; init; } = Palette.Ink;
    public bool IsRecurring { get; init; }
    public bool AllDay { get; init; }
    public int SortGroup { get; init; }
    public TimeSpan SortTime { get; init; }

    /// <summary>Termin mit Uhrzeit, der an diesem Tag beginnt.</summary>
    public bool IsTimedStart => Kind == EntryKind.Appointment && !AllDay
                                && OccurrenceStart is DateTime s && s.Date == Date;

    /// <summary>Verknüpfungspunkt (Feiertage haben keinen).</summary>
    public LinkRef? Link => Kind switch
    {
        EntryKind.Appointment => new LinkRef(SectionKind.Calendar, Id),
        EntryKind.Todo => new LinkRef(SectionKind.Todo, Id),
        EntryKind.Anniversary => new LinkRef(SectionKind.Anniversary, Id),
        EntryKind.Birthday => new LinkRef(SectionKind.Contacts, Id),
        _ => null
    };

    public bool CanMove => (Kind == EntryKind.Appointment && !IsRecurring) || Kind == EntryKind.Todo;
}

/// <summary>Ziel einer Drag-&amp;-Drop-Operation im Kalender.</summary>
public sealed record DropTarget(DateTime Day, int? Hour);

/// <summary>Sammelt Termine, Aufgaben, Jahrestage, Geburtstage und Feiertage für einen Zeitraum.</summary>
public static class CalendarData
{
    public static Dictionary<DateTime, List<CalendarEntry>> Build(DateTime from, DateTime to)
    {
        from = from.Date;
        to = to.Date;
        var result = new Dictionary<DateTime, List<CalendarEntry>>();
        for (var d = from; d < to; d = d.AddDays(1)) result[d] = new List<CalendarEntry>();
        if (result.Count == 0) return result;

        var repo = AppServices.Repo;
        int firstYear = from.Year, lastYear = to.AddDays(-1).Year;

        // Feiertage
        for (int y = firstYear; y <= lastYear; y++)
        {
            foreach (var (date, name) in Holidays.For(y))
            {
                if (!result.TryGetValue(date, out var list)) continue;
                list.Add(new CalendarEntry
                {
                    Kind = EntryKind.Holiday, Date = date, Text = name, ToolTip = name,
                    Brush = Palette.Holiday, TextBrush = Palette.Holiday, SortGroup = 0
                });
            }
        }

        // Jahrestage
        foreach (var a in repo.GetAnniversaries())
        {
            for (int y = firstYear; y <= lastYear; y++)
            {
                var date = Anniversary.DateIn(y, a.Month, a.Day);
                if (!result.TryGetValue(date, out var list)) continue;
                string suffix = a.Year is int since && since < y ? F(" ({0}.)", y - since) : "";
                list.Add(new CalendarEntry
                {
                    Kind = EntryKind.Anniversary, Id = a.Id, Date = date,
                    Text = "★ " + a.Title + suffix,
                    ToolTip = $"{Loc.Display(a.Category)}: {a.Title}{suffix}",
                    Brush = AnniversaryCategories.BrushFor(a.Category), SortGroup = 1
                });
            }
        }

        // Geburtstage aus den Adressen
        foreach (var c in repo.GetContactsWithBirthday())
        {
            var b = c.Birthday!.Value;
            for (int y = firstYear; y <= lastYear; y++)
            {
                var date = Anniversary.DateIn(y, b.Month, b.Day);
                if (!result.TryGetValue(date, out var list)) continue;
                string age = y > b.Year ? $" ({y - b.Year})" : "";
                string name = string.IsNullOrWhiteSpace(c.FirstName) ? c.DisplayName : $"{c.FirstName} {c.LastName}".Trim();
                list.Add(new CalendarEntry
                {
                    Kind = EntryKind.Birthday, Id = c.Id, Date = date,
                    Text = $"🎂 {name}{age}",
                    ToolTip = F("Geburtstag {0}{1}", name, age),
                    Brush = Palette.Birthday, SortGroup = 1
                });
            }
        }

        // Termine
        foreach (var a in repo.GetAppointmentsInRange(from, to))
        {
            foreach (var occ in a.OccurrencesBetween(from, to))
            {
                var lastDay = a.LastDayOf(occ);
                for (var d = occ.Date; d <= lastDay; d = d.AddDays(1))
                {
                    if (!result.TryGetValue(d, out var list)) continue;
                    bool startsToday = d == occ.Date;
                    string time = a.AllDay ? "" : startsToday ? occ.ToString("HH:mm") : "…";
                    string text = a.Title + (string.IsNullOrWhiteSpace(a.Location) ? "" : " – " + a.Location);
                    if (a.IsRecurring) text = "↻ " + text;
                    var end = occ + a.Duration;
                    string when = a.AllDay
                        ? (lastDay > occ.Date ? F("{0:dd.MM.} – {1:dd.MM.yyyy}, ganztägig", occ, lastDay) : T("ganztägig"))
                        : F("{0:dd.MM. HH:mm} – {1}", occ, (end.Date == occ.Date ? end.ToString("HH:mm") : end.ToString(Loc.Fmt("dd.MM. HH:mm"))));
                    var tip = new List<string> { a.Title, when };
                    if (!string.IsNullOrWhiteSpace(a.Location)) tip.Add(T("Ort: ") + a.Location);
                    if (!string.IsNullOrWhiteSpace(a.Category)) tip.Add(T("Kategorie: ") + Loc.Display(a.Category));
                    if (a.AlarmMinutes >= 0) tip.Add(T("⏰ Erinnerung aktiv"));
                    if (!string.IsNullOrWhiteSpace(a.Notes)) tip.Add(a.Notes.Trim());

                    list.Add(new CalendarEntry
                    {
                        Kind = EntryKind.Appointment, Id = a.Id, Date = d, OccurrenceStart = occ,
                        Text = (a.AlarmMinutes >= 0 ? "⏰ " : "") + text,
                        TimeText = time, ToolTip = string.Join(Environment.NewLine, tip),
                        Brush = Categories.BrushFor(a.Category), IsRecurring = a.IsRecurring, AllDay = a.AllDay,
                        SortGroup = a.AllDay || !startsToday ? 2 : 3,
                        SortTime = startsToday && !a.AllDay ? occ.TimeOfDay : TimeSpan.Zero
                    });
                }
            }
        }

        // Fällige Aufgaben
        foreach (var t in repo.GetOpenTodosDueBetween(from, to))
        {
            var due = t.DueDate!.Value.Date;
            if (!result.TryGetValue(due, out var list)) continue;
            list.Add(TodoEntry(t, due, false));
        }

        // Überfällige Aufgaben erscheinen auf "heute"
        if (result.TryGetValue(DateTime.Today, out var todayList))
            foreach (var t in repo.GetOverdueTodos())
                todayList.Add(TodoEntry(t, DateTime.Today, true));

        foreach (var list in result.Values)
            list.Sort((x, y) =>
            {
                int c = x.SortGroup.CompareTo(y.SortGroup);
                if (c != 0) return c;
                c = x.SortTime.CompareTo(y.SortTime);
                return c != 0 ? c : string.Compare(x.Text, y.Text, StringComparison.CurrentCulture);
            });

        return result;
    }

    static CalendarEntry TodoEntry(TodoItem t, DateTime day, bool overdue) => new()
    {
        Kind = EntryKind.Todo, Id = t.Id, Date = day,
        Text = "☐ " + t.Title + (overdue ? F(" (fällig {0:dd.MM.})", t.DueDate) : ""),
        ToolTip = t.ToolTipText,
        Brush = t.Priority > 0 ? Palette.PriorityBrush(t.Priority) : Palette.Todo,
        TextBrush = overdue ? Palette.Overdue : Palette.Ink,
        SortGroup = 4
    };
}
