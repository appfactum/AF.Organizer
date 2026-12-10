using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Data;

public enum RepeatKind { None = 0, Daily = 1, Weekly = 2, Monthly = 3, Yearly = 4 }

/// <summary>Verweis auf einen verknüpfbaren Eintrag (Bereich + Datensatz-ID).</summary>
public readonly record struct LinkRef(SectionKind Kind, int Id);

/// <summary>Kalendertermin (optional wiederkehrend, optional mit Erinnerung).</summary>
public sealed class Appointment
{
    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieses Eintrags.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Calendar, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";
    /// <summary>Zeitpunkt der letzten inhaltlichen Änderung (entscheidet beim Import, welcher Stand neuer ist).</summary>
    public DateTime? Modified { get; set; }
    public string Title { get; set; } = "";
    public DateTime Start { get; set; }
    /// <summary>Ende. Bei ganztägigen Terminen: der letzte Tag (inklusive), 00:00 Uhr.</summary>
    public DateTime End { get; set; }
    public bool AllDay { get; set; }
    public string Location { get; set; } = "";
    public string Category { get; set; } = "";
    public string Notes { get; set; } = "";
    /// <summary>Minuten vor Beginn für die Erinnerung, -1 = keine.</summary>
    public int AlarmMinutes { get; set; } = -1;
    /// <summary>Beginn des Vorkommens, für das zuletzt erinnert wurde.</summary>
    public DateTime? LastAlarm { get; set; }
    public RepeatKind Repeat { get; set; }
    public DateTime? RepeatUntil { get; set; }

    public bool IsRecurring => Repeat != RepeatKind.None;
    public TimeSpan Duration => End - Start;

    public Appointment Clone() => (Appointment)MemberwiseClone();

    public DateTime OccurrenceStart(int k) => Repeat switch
    {
        RepeatKind.Daily => Start.AddDays(k),
        RepeatKind.Weekly => Start.AddDays(7 * k),
        RepeatKind.Monthly => Start.AddMonths(k),
        RepeatKind.Yearly => Start.AddYears(k),
        _ => Start
    };

    /// <summary>Letzter Kalendertag, den ein Vorkommen belegt.</summary>
    public DateTime LastDayOf(DateTime occurrenceStart)
    {
        var end = occurrenceStart + Duration;
        if (AllDay)
            return end.Date < occurrenceStart.Date ? occurrenceStart.Date : end.Date;
        if (end > occurrenceStart && end.TimeOfDay == TimeSpan.Zero)
            return end.Date.AddDays(-1);
        return end.Date < occurrenceStart.Date ? occurrenceStart.Date : end.Date;
    }

    bool Hits(DateTime occurrenceStart, DateTime from, DateTime to)
        => occurrenceStart < to && LastDayOf(occurrenceStart) >= from.Date;

    /// <summary>Beginnzeiten aller Vorkommen, die den Zeitraum [from, to) berühren.</summary>
    public IEnumerable<DateTime> OccurrencesBetween(DateTime from, DateTime to)
    {
        if (Repeat == RepeatKind.None)
        {
            if (Hits(Start, from, to)) yield return Start;
            yield break;
        }

        int k = 0;
        int spanDays = (int)Math.Ceiling(Math.Max(0, Duration.TotalDays)) + 1;
        if (from > Start)
        {
            int daysAhead = (int)(from - Start).TotalDays - spanDays;
            if (Repeat == RepeatKind.Daily) k = Math.Max(0, daysAhead);
            else if (Repeat == RepeatKind.Weekly) k = Math.Max(0, daysAhead / 7);
        }

        for (int guard = 0; guard < 100000; guard++, k++)
        {
            var s = OccurrenceStart(k);
            if (s >= to) yield break;
            if (RepeatUntil is DateTime until && s.Date > until.Date) yield break;
            if (Hits(s, from, to)) yield return s;
        }
    }
}

/// <summary>Aufgabe (To-do).</summary>
public sealed class TodoItem
{
    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieses Eintrags.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Todo, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";
    /// <summary>Zeitpunkt der letzten inhaltlichen Änderung (entscheidet beim Import, welcher Stand neuer ist).</summary>
    public DateTime? Modified { get; set; }
    public string Title { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    /// <summary>0 = keine, 1 = hoch, 2 = mittel, 3 = niedrig</summary>
    public int Priority { get; set; }
    public string Category { get; set; } = "";
    public bool Completed { get; set; }
    public DateTime? CompletedOn { get; set; }

    // --- nur für die Anzeige ---
    public string Group { get; set; } = "";
    public int GroupOrder { get; set; }

    public string PriorityMark => Priority switch { 1 => "!!!", 2 => "!!", 3 => "!", _ => "" };
    public Brush PriorityBrush => Palette.PriorityBrush(Priority);
    public bool IsOverdue => !Completed && DueDate is DateTime due && due.Date < DateTime.Today;

    public string DueText
    {
        get
        {
            if (Completed)
                return CompletedOn is DateTime c ? F("erledigt {0:dd.MM.}", c) : T("erledigt");
            if (DueDate is not DateTime d) return "";
            if (d.Date == DateTime.Today) return T("heute");
            if (d.Date == DateTime.Today.AddDays(1)) return T("morgen");
            return d.ToString(Fmt("ddd dd.MM.yy"));
        }
    }

    public Brush DueBrush => IsOverdue ? Palette.Overdue : Palette.InkSoft;

    public string SubText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Category)) parts.Add(Category);
            var firstLine = FirstLine(Notes);
            if (firstLine.Length > 0) parts.Add(firstLine);
            return string.Join(" · ", parts);
        }
    }

    public string ToolTipText
    {
        get
        {
            var lines = new List<string> { Title };
            if (StartDate is DateTime s) lines.Add(F("Beginn: {0:dd.MM.yyyy}", s));
            if (DueDate is DateTime d) lines.Add(F("Fällig: {0:dd.MM.yyyy}", d));
            if (Priority > 0) lines.Add(F("Priorität: {0}", Palette.PriorityName(Priority)));
            if (!string.IsNullOrWhiteSpace(Category)) lines.Add(F("Kategorie: {0}", T(Category)));
            if (!string.IsNullOrWhiteSpace(Notes)) lines.Add(Notes.Trim());
            return string.Join(Environment.NewLine, lines);
        }
    }

    public TodoItem Clone() => (TodoItem)MemberwiseClone();

    static string FirstLine(string s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var line = s.Trim().Split('\n')[0].Trim();
        return line.Length > 60 ? line[..60] + "…" : line;
    }
}

/// <summary>Adresskarte.</summary>
public sealed class Contact
{
    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieses Eintrags.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Contacts, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";
    /// <summary>Zeitpunkt der letzten inhaltlichen Änderung (entscheidet beim Import, welcher Stand neuer ist).</summary>
    public DateTime? Modified { get; set; }
    public string Salutation { get; set; } = "";
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Company { get; set; } = "";
    public string JobTitle { get; set; } = "";
    public string Street { get; set; } = "";
    public string Zip { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "";
    public string PhoneWork { get; set; } = "";
    public string PhoneHome { get; set; } = "";
    public string PhoneMobile { get; set; } = "";
    public string Fax { get; set; } = "";
    public string Email { get; set; } = "";
    public string Web { get; set; } = "";
    public DateTime? Birthday { get; set; }
    public string Category { get; set; } = "";
    public string Notes { get; set; } = "";

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(LastName))
                return string.IsNullOrWhiteSpace(FirstName) ? LastName : $"{LastName}, {FirstName}";
            if (!string.IsNullOrWhiteSpace(FirstName)) return FirstName;
            return string.IsNullOrWhiteSpace(Company) ? T("(ohne Namen)") : Company;
        }
    }

    public string FullName => Join(" ", Salutation, FirstName, LastName) is { Length: > 0 } n ? n : Company;
    public string SortKey => !string.IsNullOrWhiteSpace(LastName) ? LastName
                           : !string.IsNullOrWhiteSpace(Company) ? Company : FirstName;
    public string CompanyLine => Join(" · ", JobTitle, IsPersonCard ? Company : "");
    public bool IsPersonCard => !string.IsNullOrWhiteSpace(LastName) || !string.IsNullOrWhiteSpace(FirstName);
    public string PrimaryPhone => FirstNonEmpty(PhoneWork, PhoneMobile, PhoneHome);
    public string CityLine => Join(" ", Zip, City);

    public bool Matches(string q)
    {
        foreach (var s in new[] { FirstName, LastName, Company, JobTitle, City, Street, Email,
                                  PhoneWork, PhoneHome, PhoneMobile, Category, Notes })
            if (!string.IsNullOrEmpty(s) && s.Contains(q, StringComparison.CurrentCultureIgnoreCase))
                return true;
        return false;
    }

    public Contact Clone() => (Contact)MemberwiseClone();

    static string Join(string sep, params string[] parts)
        => string.Join(sep, parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()));

    static string FirstNonEmpty(params string[] parts)
        => parts.FirstOrDefault(p => !string.IsNullOrWhiteSpace(p)) ?? "";
}

/// <summary>Eintrag im Jahresplaner (Zeitraum mit Kennzeichnung).</summary>
public sealed class PlannerEvent
{
    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieses Eintrags.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Planner, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";
    /// <summary>Zeitpunkt der letzten inhaltlichen Änderung (entscheidet beim Import, welcher Stand neuer ist).</summary>
    public DateTime? Modified { get; set; }
    public string Title { get; set; } = "";
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Kind { get; set; } = "";
    /// <summary>Eigene Farbe (#RRGGBB), nur bei der Kennzeichnung „Eigene“.</summary>
    public string Color { get; set; } = "";
    public string Notes { get; set; } = "";

    public bool IsCustom => PlannerKeys.IsCustom(Kind);

    /// <summary>Farbe des Balkens im Planer.</summary>
    public Brush Brush => IsCustom ? PlannerKeys.CustomBrush(Color) : PlannerKeys.Get(Kind).Brush;

    public PlannerEvent Clone() => (PlannerEvent)MemberwiseClone();
}

/// <summary>Seite im Notizbuch.</summary>
public sealed class NotePage : INotifyPropertyChanged
{
    string _title = "";
    int _pageNumber;
    DateTime _modified;

    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieser Seite.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Notepad, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";

    public string Title
    {
        get => _title;
        set
        {
            if (_title == value) return;
            _title = value ?? "";
            OnChanged();
            OnChanged(nameof(DisplayTitle));
        }
    }

    public string Content { get; set; } = "";
    public int SortOrder { get; set; }

    public DateTime Modified
    {
        get => _modified;
        set { _modified = value; OnChanged(); }
    }

    public int PageNumber
    {
        get => _pageNumber;
        set { _pageNumber = value; OnChanged(); }
    }

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? T("(ohne Titel)") : Title;

    public event PropertyChangedEventHandler? PropertyChanged;
    void OnChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Jährlich wiederkehrender Jahrestag.</summary>
public sealed class Anniversary
{
    public int Id { get; set; }

    /// <summary>Verknüpfungspunkt dieses Eintrags.</summary>
    public LinkRef? Link => Id == 0 ? null : new LinkRef(SectionKind.Anniversary, Id);

    /// <summary>Organizer-übergreifend eindeutige Kennung (GUID) – Grundlage für Export/Import.</summary>
    public string Uid { get; set; } = "";
    /// <summary>Zeitpunkt der letzten inhaltlichen Änderung (entscheidet beim Import, welcher Stand neuer ist).</summary>
    public DateTime? Modified { get; set; }
    public string Title { get; set; } = "";
    public int Day { get; set; } = 1;
    public int Month { get; set; } = 1;
    public int? Year { get; set; }
    public string Category { get; set; } = "";
    public string Notes { get; set; } = "";

    public Anniversary Clone() => (Anniversary)MemberwiseClone();

    /// <summary>Datum im angegebenen Jahr (29.02. wird in Nicht-Schaltjahren zum 28.02.).</summary>
    public static DateTime DateIn(int year, int month, int day)
        => new(year, month, Math.Min(Math.Max(day, 1), DateTime.DaysInMonth(year, month)));
}

/// <summary>Treffer der Volltextsuche.</summary>
public sealed record SearchHit(SectionKind Section, int Id, DateTime? Date, string Text)
{
    public string SectionTitle => SectionCatalog.Get(Section).Title;
    public string DateText => Date?.ToString(Fmt("dd.MM.yyyy")) ?? "";
}
