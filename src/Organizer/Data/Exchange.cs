using System.IO;
using System.Reflection;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Data;

// =====================================================================================
//  Austauschformat (*.orgx) – JSON, UTF-8.
//  Jeder Eintrag trägt seine organizer-übergreifende Kennung (uid) und den Zeitpunkt der
//  letzten Änderung (modified). Beim Import wird über die uid erkannt, ob ein Eintrag
//  bereits vorhanden ist; modified entscheidet (je nach Modus), ob er aktualisiert wird.
//  Verknüpfungen werden ebenfalls über uids übertragen.
// =====================================================================================

public sealed class ExchangeFile
{
    public string Format { get; set; } = ExchangeService.FormatName;
    public int FormatVersion { get; set; } = ExchangeService.CurrentVersion;
    public string? AppVersion { get; set; }
    public DateTime ExportedAt { get; set; }
    public string? SourceOrganizerId { get; set; }
    public string? SourceName { get; set; }

    public List<AppointmentDto>? Appointments { get; set; }
    public List<TodoDto>? Todos { get; set; }
    public List<ContactDto>? Contacts { get; set; }
    public List<PlannerDto>? Planner { get; set; }
    public List<NoteDto>? Notes { get; set; }
    public List<AnniversaryDto>? Anniversaries { get; set; }
    public List<LinkDto>? Links { get; set; }

    /// <summary>uids der Einträge eines Bereichs in dieser Datei.</summary>
    public IEnumerable<string?> UidsOf(SectionKind kind) => kind switch
    {
        SectionKind.Calendar => Appointments?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        SectionKind.Todo => Todos?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        SectionKind.Contacts => Contacts?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        SectionKind.Planner => Planner?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        SectionKind.Notepad => Notes?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        SectionKind.Anniversary => Anniversaries?.Select(x => x.Uid) ?? Enumerable.Empty<string?>(),
        _ => Enumerable.Empty<string?>()
    };

    public int CountOf(SectionKind kind) => UidsOf(kind).Count();
}

public abstract class ExchangeRecord
{
    public string? Uid { get; set; }
    public DateTime? Modified { get; set; }
}

public sealed class AppointmentDto : ExchangeRecord
{
    public string? Title { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public bool AllDay { get; set; }
    public string? Location { get; set; }
    public string? Category { get; set; }
    public string? Notes { get; set; }
    public int AlarmMinutes { get; set; } = -1;
    public RepeatKind Repeat { get; set; }
    public DateTime? RepeatUntil { get; set; }
}

public sealed class TodoDto : ExchangeRecord
{
    public string? Title { get; set; }
    public string? Notes { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? DueDate { get; set; }
    public int Priority { get; set; }
    public string? Category { get; set; }
    public bool Completed { get; set; }
    public DateTime? CompletedOn { get; set; }
}

public sealed class ContactDto : ExchangeRecord
{
    public string? Salutation { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Company { get; set; }
    public string? JobTitle { get; set; }
    public string? Street { get; set; }
    public string? Zip { get; set; }
    public string? City { get; set; }
    public string? Country { get; set; }
    public string? PhoneWork { get; set; }
    public string? PhoneHome { get; set; }
    public string? PhoneMobile { get; set; }
    public string? Fax { get; set; }
    public string? Email { get; set; }
    public string? Web { get; set; }
    public DateTime? Birthday { get; set; }
    public string? Category { get; set; }
    public string? Notes { get; set; }
}

public sealed class PlannerDto : ExchangeRecord
{
    public string? Title { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? Kind { get; set; }
    public string? Color { get; set; }
    public string? Notes { get; set; }
}

public sealed class NoteDto : ExchangeRecord
{
    public string? Title { get; set; }
    public string? Content { get; set; }
}

public sealed class AnniversaryDto : ExchangeRecord
{
    public string? Title { get; set; }
    public int Day { get; set; }
    public int Month { get; set; }
    public int? Year { get; set; }
    public string? Category { get; set; }
    public string? Notes { get; set; }
}

public sealed class LinkDto
{
    public SectionKind AKind { get; set; }
    public string? AUid { get; set; }
    public SectionKind BKind { get; set; }
    public string? BUid { get; set; }
}

/// <summary>Wie mit Einträgen verfahren wird, die es (gleiche uid) schon gibt.</summary>
public enum ImportMode
{
    /// <summary>Nur aktualisieren, wenn der importierte Stand neuer ist (Standard).</summary>
    UpdateIfNewer,
    /// <summary>Immer mit dem importierten Stand überschreiben.</summary>
    AlwaysOverwrite,
    /// <summary>Vorhandene Einträge nicht verändern, nur neue hinzufügen.</summary>
    OnlyNew
}

public sealed class SectionImportResult
{
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Skipped { get; set; }
    public int Failed { get; set; }
}

public sealed class ImportResult
{
    public Dictionary<SectionKind, SectionImportResult> Sections { get; } = new();
    public int LinksAdded { get; set; }
    public List<string> Errors { get; } = new();

    public int TotalAdded => Sections.Values.Sum(s => s.Added);
    public int TotalUpdated => Sections.Values.Sum(s => s.Updated);
    public int TotalSkipped => Sections.Values.Sum(s => s.Skipped);
    public int TotalFailed => Sections.Values.Sum(s => s.Failed);

    public string Summary
    {
        get
        {
            var sb = new StringBuilder();
            foreach (var (kind, r) in Sections.OrderBy(kv => kv.Key))
            {
                sb.Append(F("{0}: {1} neu, {2} aktualisiert, {3} unverändert", SectionCatalog.Get(kind).Title, r.Added, r.Updated, r.Skipped));
                if (r.Failed > 0) sb.Append(F(", {0} fehlerhaft", r.Failed));
                sb.AppendLine();
            }
            if (LinksAdded > 0) sb.AppendLine(F("Verknüpfungen: {0} neu", LinksAdded));
            if (Errors.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine(T("Fehler:"));
                foreach (var e in Errors.Take(8)) sb.AppendLine("  • " + e);
                if (Errors.Count > 8) sb.AppendLine(F("  … und {0} weitere", Errors.Count - 8));
            }
            return sb.ToString().TrimEnd();
        }
    }
}

/// <summary>Export und Import von Organizer-Bereichen im Austauschformat.</summary>
public static class ExchangeService
{
    public const string FormatName = "Organizer.Exchange";
    public const int CurrentVersion = 1;
    public const string FileExtension = ".orgx";
    public static string FileFilter => T("Organizer-Austauschdatei (*.orgx)|*.orgx");

    static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // Umlaute lesbar lassen
        Converters = { new JsonStringEnumConverter() }
    };

    // ------------------------------------------------------------------ Export

    /// <returns>Anzahl exportierter Einträge je Bereich und Anzahl Verknüpfungen.</returns>
    public static (Dictionary<SectionKind, int> Counts, int Links) Export(
        OrganizerRepository repo, string path, IReadOnlyCollection<SectionKind> sections, bool includeLinks)
    {
        var file = new ExchangeFile
        {
            AppVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3),
            ExportedAt = DateTime.Now,
            SourceOrganizerId = repo.GetOrganizerId(),
            SourceName = AppServices.Db != null ? Path.GetFileNameWithoutExtension(AppServices.Db.FilePath) : null
        };
        var uidOf = new Dictionary<LinkRef, string>();
        var counts = new Dictionary<SectionKind, int>();

        void Remember(SectionKind kind, int id, string uid) => uidOf[new LinkRef(kind, id)] = uid;

        if (sections.Contains(SectionKind.Calendar))
        {
            var list = repo.GetAllAppointments();
            file.Appointments = list.Select(a =>
            {
                Remember(SectionKind.Calendar, a.Id, a.Uid);
                return new AppointmentDto
                {
                    Uid = a.Uid, Modified = a.Modified, Title = a.Title, Start = a.Start, End = a.End, AllDay = a.AllDay,
                    Location = Opt(a.Location), Category = Opt(a.Category), Notes = Opt(a.Notes),
                    AlarmMinutes = a.AlarmMinutes, Repeat = a.Repeat, RepeatUntil = a.RepeatUntil
                };
            }).ToList();
            counts[SectionKind.Calendar] = list.Count;
        }

        if (sections.Contains(SectionKind.Todo))
        {
            var list = repo.GetTodos();
            file.Todos = list.Select(t =>
            {
                Remember(SectionKind.Todo, t.Id, t.Uid);
                return new TodoDto
                {
                    Uid = t.Uid, Modified = t.Modified, Title = t.Title, Notes = Opt(t.Notes), StartDate = t.StartDate,
                    DueDate = t.DueDate, Priority = t.Priority, Category = Opt(t.Category), Completed = t.Completed,
                    CompletedOn = t.CompletedOn
                };
            }).ToList();
            counts[SectionKind.Todo] = list.Count;
        }

        if (sections.Contains(SectionKind.Contacts))
        {
            var list = repo.GetContacts();
            file.Contacts = list.Select(c =>
            {
                Remember(SectionKind.Contacts, c.Id, c.Uid);
                return new ContactDto
                {
                    Uid = c.Uid, Modified = c.Modified, Salutation = Opt(c.Salutation), FirstName = Opt(c.FirstName),
                    LastName = Opt(c.LastName), Company = Opt(c.Company), JobTitle = Opt(c.JobTitle), Street = Opt(c.Street),
                    Zip = Opt(c.Zip), City = Opt(c.City), Country = Opt(c.Country), PhoneWork = Opt(c.PhoneWork),
                    PhoneHome = Opt(c.PhoneHome), PhoneMobile = Opt(c.PhoneMobile), Fax = Opt(c.Fax), Email = Opt(c.Email),
                    Web = Opt(c.Web), Birthday = c.Birthday, Category = Opt(c.Category), Notes = Opt(c.Notes)
                };
            }).ToList();
            counts[SectionKind.Contacts] = list.Count;
        }

        if (sections.Contains(SectionKind.Planner))
        {
            var list = repo.GetAllPlannerEvents();
            file.Planner = list.Select(e =>
            {
                Remember(SectionKind.Planner, e.Id, e.Uid);
                return new PlannerDto
                {
                    Uid = e.Uid, Modified = e.Modified, Title = e.Title, StartDate = e.StartDate, EndDate = e.EndDate,
                    Kind = Opt(e.Kind), Color = Opt(e.Color), Notes = Opt(e.Notes)
                };
            }).ToList();
            counts[SectionKind.Planner] = list.Count;
        }

        if (sections.Contains(SectionKind.Notepad))
        {
            var list = repo.GetNotes();
            file.Notes = list.Select(n =>
            {
                Remember(SectionKind.Notepad, n.Id, n.Uid);
                return new NoteDto
                {
                    Uid = n.Uid, Modified = n.Modified == DateTime.MinValue ? null : n.Modified,
                    Title = n.Title, Content = n.Content
                };
            }).ToList();
            counts[SectionKind.Notepad] = list.Count;
        }

        if (sections.Contains(SectionKind.Anniversary))
        {
            var list = repo.GetAnniversaries();
            file.Anniversaries = list.Select(a =>
            {
                Remember(SectionKind.Anniversary, a.Id, a.Uid);
                return new AnniversaryDto
                {
                    Uid = a.Uid, Modified = a.Modified, Title = a.Title, Day = a.Day, Month = a.Month, Year = a.Year,
                    Category = Opt(a.Category), Notes = Opt(a.Notes)
                };
            }).ToList();
            counts[SectionKind.Anniversary] = list.Count;
        }

        int links = 0;
        if (includeLinks)
        {
            // nur Verknüpfungen, deren beide Enden mit exportiert werden
            file.Links = repo.GetAllLinks()
                .Where(l => uidOf.ContainsKey(l.A) && uidOf.ContainsKey(l.B))
                .Select(l => new LinkDto { AKind = l.A.Kind, AUid = uidOf[l.A], BKind = l.B.Kind, BUid = uidOf[l.B] })
                .ToList();
            links = file.Links.Count;
            if (links == 0) file.Links = null;
        }

        // erst in eine temporäre Datei schreiben, dann ersetzen (keine halbe Datei bei Fehlern)
        var full = Path.GetFullPath(path);
        var temp = full + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(file, Json), new UTF8Encoding(false));
        File.Move(temp, full, overwrite: true);
        return (counts, links);
    }

    static string? Opt(string? s) => string.IsNullOrEmpty(s) ? null : s;

    // ------------------------------------------------------------------ Lesen

    /// <exception cref="InvalidDataException">Keine gültige Organizer-Austauschdatei.</exception>
    public static ExchangeFile Read(string path)
    {
        ExchangeFile? file;
        try
        {
            file = JsonSerializer.Deserialize<ExchangeFile>(File.ReadAllText(path, Encoding.UTF8), Json);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(F("Die Datei ist keine gültige Organizer-Austauschdatei.\n\n{0}", ex.Message), ex);
        }
        if (file == null || !string.Equals(file.Format, FormatName, StringComparison.Ordinal))
            throw new InvalidDataException(T("Die Datei ist keine Organizer-Austauschdatei (*.orgx)."));
        if (file.FormatVersion > CurrentVersion)
            throw new InvalidDataException(
                F("Die Datei wurde mit einer neueren Organizer-Version erstellt (Format {0}). Bitte den Organizer aktualisieren.", file.FormatVersion));
        return file;
    }

    // ------------------------------------------------------------------ Import

    enum Decision { Add, Update, Skip }

    static Decision Decide(Dictionary<string, (int Id, DateTime? Modified)> index, string? uid, DateTime? modified,
                           ImportMode mode, out int existingId)
    {
        existingId = 0;
        if (!Guid.TryParse(uid, out var g) || !index.TryGetValue(g.ToString("D"), out var existing))
            return Decision.Add;
        existingId = existing.Id;
        return mode switch
        {
            ImportMode.OnlyNew => Decision.Skip,
            ImportMode.AlwaysOverwrite => Decision.Update,
            _ => (modified ?? DateTime.MinValue) > (existing.Modified ?? DateTime.MinValue) ? Decision.Update : Decision.Skip
        };
    }

    static string Text(string? s, int max) => (s ?? "").Length <= max ? s ?? "" : s![..max];

    /// <summary>Importiert die gewählten Bereiche. Einträge mit bekannter uid werden je nach Modus aktualisiert.</summary>
    public static ImportResult Import(OrganizerRepository repo, ExchangeFile file,
                                      IReadOnlyCollection<SectionKind> sections, ImportMode mode, bool includeLinks)
    {
        var result = new ImportResult();

        void Run<TDto>(SectionKind kind, List<TDto>? items, Func<TDto, string> describe,
                       Func<TDto, int, int> save) where TDto : ExchangeRecord
        {
            if (!sections.Contains(kind) || items == null) return;
            var stats = new SectionImportResult();
            result.Sections[kind] = stats;
            var index = repo.GetUidIndex(kind);

            foreach (var dto in items)
            {
                try
                {
                    var decision = Decide(index, dto.Uid, dto.Modified, mode, out int existingId);
                    if (decision == Decision.Skip)
                    {
                        stats.Skipped++;
                        continue;
                    }
                    int savedId = save(dto, decision == Decision.Update ? existingId : 0);
                    if (decision == Decision.Update) stats.Updated++;
                    else stats.Added++;

                    // gleiche uid mehrfach in der Datei → beim zweiten Mal aktualisieren statt doppelt anlegen
                    if (Guid.TryParse(dto.Uid, out var g))
                        index[g.ToString("D")] = (savedId, dto.Modified);
                }
                catch (Exception ex)
                {
                    stats.Failed++;
                    result.Errors.Add(F("{0} „{1}“: {2}", SectionCatalog.Get(kind).Title, describe(dto), ex.Message));
                }
            }
        }

        Run(SectionKind.Calendar, file.Appointments, d => d.Title ?? "", (d, id) =>
        {
            var existing = id != 0 ? repo.GetAppointment(id) : null;
            var a = new Appointment
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Title = Fallback(Text(d.Title, 250)), Start = d.Start, End = d.End < d.Start ? d.Start : d.End,
                AllDay = d.AllDay, Location = Text(d.Location, 250), Category = Text(d.Category, 60), Notes = d.Notes ?? "",
                AlarmMinutes = d.AlarmMinutes, Repeat = Enum.IsDefined(d.Repeat) ? d.Repeat : RepeatKind.None,
                RepeatUntil = d.RepeatUntil,
                // Erinnerungsstatus ist lokal: behalten, solange sich der Beginn nicht ändert
                LastAlarm = existing != null && existing.Start == d.Start ? existing.LastAlarm : null
            };
            repo.SaveAppointment(a, keepModified: true);
            return a.Id;
        });

        Run(SectionKind.Todo, file.Todos, d => d.Title ?? "", (d, id) =>
        {
            var t = new TodoItem
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Title = Fallback(Text(d.Title, 250)), Notes = d.Notes ?? "", StartDate = d.StartDate, DueDate = d.DueDate,
                Priority = Math.Clamp(d.Priority, 0, 3), Category = Text(d.Category, 60),
                Completed = d.Completed, CompletedOn = d.CompletedOn
            };
            repo.SaveTodo(t, keepModified: true);
            return t.Id;
        });

        Run(SectionKind.Contacts, file.Contacts, d => $"{d.FirstName} {d.LastName} {d.Company}".Trim(), (d, id) =>
        {
            var c = new Contact
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Salutation = Text(d.Salutation, 40), FirstName = Text(d.FirstName, 100), LastName = Text(d.LastName, 100),
                Company = Text(d.Company, 150), JobTitle = Text(d.JobTitle, 100), Street = Text(d.Street, 150),
                Zip = Text(d.Zip, 20), City = Text(d.City, 100), Country = Text(d.Country, 80),
                PhoneWork = Text(d.PhoneWork, 50), PhoneHome = Text(d.PhoneHome, 50), PhoneMobile = Text(d.PhoneMobile, 50),
                Fax = Text(d.Fax, 50), Email = Text(d.Email, 150), Web = Text(d.Web, 200), Birthday = d.Birthday,
                Category = Text(d.Category, 60), Notes = d.Notes ?? ""
            };
            repo.SaveContact(c, keepModified: true);
            return c.Id;
        });

        Run(SectionKind.Planner, file.Planner, d => d.Title ?? "", (d, id) =>
        {
            var (start, end) = d.EndDate < d.StartDate ? (d.EndDate, d.StartDate) : (d.StartDate, d.EndDate);
            var e = new PlannerEvent
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Title = Fallback(Text(d.Title, 250)), StartDate = start, EndDate = end,
                Kind = Text(d.Kind, 60), Color = d.Color ?? "", Notes = d.Notes ?? ""
            };
            repo.SavePlannerEvent(e, keepModified: true);
            return e.Id;
        });

        int nextOrder = sections.Contains(SectionKind.Notepad) ? repo.GetMaxNoteOrder() : 0;
        Run(SectionKind.Notepad, file.Notes, d => d.Title ?? "", (d, id) =>
        {
            var existing = id != 0 ? repo.GetNote(id) : null;
            var n = new NotePage
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Title = Text(d.Title, 250), Content = d.Content ?? "",
                // neue Seiten hinten anfügen, vorhandene behalten ihre Position
                SortOrder = existing?.SortOrder ?? ++nextOrder
            };
            repo.SaveNote(n);
            return n.Id;
        });

        Run(SectionKind.Anniversary, file.Anniversaries, d => d.Title ?? "", (d, id) =>
        {
            int month = Math.Clamp(d.Month, 1, 12);
            var a = new Anniversary
            {
                Id = id, Uid = d.Uid ?? "", Modified = d.Modified ?? DateTime.Now,
                Title = Fallback(Text(d.Title, 250)), Month = month,
                Day = Math.Clamp(d.Day, 1, DateTime.DaysInMonth(2024, month)), // 2024: 29.02. zulassen
                Year = d.Year is > 0 and < 10000 ? d.Year : null,
                Category = Text(d.Category, 60), Notes = d.Notes ?? ""
            };
            repo.SaveAnniversary(a, keepModified: true);
            return a.Id;
        });

        // Verknüpfungen: beide Enden müssen (jetzt) in diesem Organizer existieren
        if (includeLinks && file.Links != null)
        {
            var indices = new Dictionary<SectionKind, Dictionary<string, (int Id, DateTime? Modified)>>();
            int? Resolve(SectionKind kind, string? uid)
            {
                if (!Guid.TryParse(uid, out var g)) return null;
                if (!indices.TryGetValue(kind, out var index)) indices[kind] = index = repo.GetUidIndex(kind);
                return index.TryGetValue(g.ToString("D"), out var hit) ? hit.Id : null;
            }

            foreach (var link in file.Links)
            {
                if (Resolve(link.AKind, link.AUid) is int a && Resolve(link.BKind, link.BUid) is int b
                    && repo.AddLink(new LinkRef(link.AKind, a), new LinkRef(link.BKind, b)))
                    result.LinksAdded++;
            }
        }

        return result;
    }

    static string Fallback(string title) => string.IsNullOrWhiteSpace(title) ? T("(ohne Titel)") : title;
}
