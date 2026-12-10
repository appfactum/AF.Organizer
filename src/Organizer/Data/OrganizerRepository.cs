using FirebirdSql.Data.FirebirdClient;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Data;

/// <summary>Sämtlicher Datenbankzugriff des Organizers (Firebird-SQL).</summary>
public sealed class OrganizerRepository
{
    readonly Database _db;

    public OrganizerRepository(Database db) => _db = db;

    // ------------------------------------------------------------------ Helfer

    static FbCommand Create(FbConnection connection, string sql, (string Name, object? Value)[] parameters)
    {
        var cmd = new FbCommand(sql, connection);
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return cmd;
    }

    int Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _db.Open();
        using var cmd = Create(connection, sql, parameters);
        return cmd.ExecuteNonQuery();
    }

    object? Scalar(string sql, params (string Name, object? Value)[] parameters)
    {
        using var connection = _db.Open();
        using var cmd = Create(connection, sql, parameters);
        return cmd.ExecuteScalar();
    }

    List<T> Query<T>(string sql, Func<FbDataReader, T> map, params (string Name, object? Value)[] parameters)
    {
        using var connection = _db.Open();
        using var cmd = Create(connection, sql, parameters);
        using var reader = cmd.ExecuteReader();
        var list = new List<T>();
        while (reader.Read()) list.Add(map(reader));
        return list;
    }

    static (string Name, object? Value)[] With((string Name, object? Value)[] p, string name, object? value)
    {
        var result = new (string Name, object? Value)[p.Length + 1];
        Array.Copy(p, result, p.Length);
        result[^1] = (name, value);
        return result;
    }

    static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    /// <summary>Neue organizer-übergreifende Kennung.</summary>
    public static string NewUid() => Guid.NewGuid().ToString("D");

    /// <summary>Vorhandene GUID normalisieren (Kleinbuchstaben, mit Bindestrichen) oder neue vergeben.</summary>
    static string EnsureUid(string? uid) => Guid.TryParse(uid, out var g) ? g.ToString("D") : NewUid();

    /// <summary>Änderungszeitpunkt: beim Import den mitgelieferten Stand übernehmen, sonst "jetzt".</summary>
    static DateTime Stamp(DateTime? current, bool keepModified)
        => keepModified && current.HasValue ? current.Value : DateTime.Now;

    // ------------------------------------------------------------- Termine

    const string AppointmentColumns =
        "ID, TITLE, START_TS, END_TS, ALL_DAY, LOCATION, CATEGORY, NOTES, ALARM_MIN, LAST_ALARM, REPEAT_KIND, REPEAT_UNTIL, " +
        "UID, MODIFIED_TS";

    static Appointment MapAppointment(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Title = r.Str("TITLE"),
        Start = r.Dt("START_TS"),
        End = r.Dt("END_TS"),
        AllDay = r.Bool("ALL_DAY"),
        Location = r.Str("LOCATION"),
        Category = r.Str("CATEGORY"),
        Notes = r.Str("NOTES"),
        AlarmMinutes = r.Int("ALARM_MIN"),
        LastAlarm = r.DtN("LAST_ALARM"),
        Repeat = (RepeatKind)r.Int("REPEAT_KIND"),
        RepeatUntil = r.DtN("REPEAT_UNTIL"),
        Uid = r.Str("UID"),
        Modified = r.DtN("MODIFIED_TS")
    };

    /// <summary>Alle Termine (inkl. Serien), die im Zeitraum vorkommen könnten.</summary>
    public List<Appointment> GetAppointmentsInRange(DateTime from, DateTime to) => Query(
        $"""
        SELECT {AppointmentColumns} FROM APPOINTMENTS
        WHERE (REPEAT_KIND = 0 AND START_TS < @to1 AND END_TS >= @from1)
           OR (REPEAT_KIND > 0 AND START_TS < @to2 AND (REPEAT_UNTIL IS NULL OR REPEAT_UNTIL >= @from2))
        ORDER BY START_TS
        """,
        MapAppointment,
        ("@to1", to), ("@from1", from.Date.AddDays(-1)), ("@to2", to), ("@from2", from.Date));

    public Appointment? GetAppointment(int id) => Query(
        $"SELECT {AppointmentColumns} FROM APPOINTMENTS WHERE ID = @id", MapAppointment, ("@id", id))
        .FirstOrDefault();

    public List<Appointment> GetAllAppointments() => Query(
        $"SELECT {AppointmentColumns} FROM APPOINTMENTS ORDER BY START_TS", MapAppointment);

    public List<Appointment> GetAlarmAppointments() => Query(
        $"SELECT {AppointmentColumns} FROM APPOINTMENTS WHERE ALARM_MIN >= 0", MapAppointment);

    /// <param name="keepModified">true beim Import: mitgelieferten Änderungszeitpunkt übernehmen.</param>
    public void SaveAppointment(Appointment a, bool keepModified = false)
    {
        a.Uid = EnsureUid(a.Uid);
        a.Modified = Stamp(a.Modified, keepModified);
        var p = new (string Name, object? Value)[]
        {
            ("@uid", a.Uid), ("@mod", a.Modified),
            ("@title", a.Title.Trim()), ("@start", a.Start), ("@end", a.End), ("@allday", a.AllDay),
            ("@loc", NullIfEmpty(a.Location)), ("@cat", NullIfEmpty(a.Category)), ("@notes", NullIfEmpty(a.Notes)),
            ("@alarm", a.AlarmMinutes), ("@last", a.LastAlarm), ("@rk", (short)a.Repeat),
            ("@ru", a.RepeatUntil?.Date)
        };
        if (a.Id == 0)
        {
            a.Id = Convert.ToInt32(Scalar(
                """
                INSERT INTO APPOINTMENTS (TITLE, START_TS, END_TS, ALL_DAY, LOCATION, CATEGORY, NOTES,
                                          ALARM_MIN, LAST_ALARM, REPEAT_KIND, REPEAT_UNTIL, UID, MODIFIED_TS)
                VALUES (@title, @start, @end, @allday, @loc, @cat, @notes, @alarm, @last, @rk, @ru, @uid, @mod)
                RETURNING ID
                """, p));
        }
        else
        {
            Execute(
                """
                UPDATE APPOINTMENTS SET TITLE = @title, START_TS = @start, END_TS = @end, ALL_DAY = @allday,
                       LOCATION = @loc, CATEGORY = @cat, NOTES = @notes, ALARM_MIN = @alarm,
                       LAST_ALARM = @last, REPEAT_KIND = @rk, REPEAT_UNTIL = @ru, UID = @uid, MODIFIED_TS = @mod
                WHERE ID = @id
                """, With(p, "@id", a.Id));
        }
    }

    public void SetLastAlarm(int id, DateTime occurrence)
        => Execute("UPDATE APPOINTMENTS SET LAST_ALARM = @t WHERE ID = @id", ("@t", occurrence), ("@id", id));

    public void DeleteAppointment(int id)
    {
        Execute("DELETE FROM APPOINTMENTS WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Calendar, id));
    }

    // ------------------------------------------------------------- Aufgaben

    static TodoItem MapTodo(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Title = r.Str("TITLE"),
        Notes = r.Str("NOTES"),
        StartDate = r.DtN("START_DATE"),
        DueDate = r.DtN("DUE_DATE"),
        Priority = r.Int("PRIORITY"),
        Category = r.Str("CATEGORY"),
        Completed = r.Bool("COMPLETED"),
        CompletedOn = r.DtN("COMPLETED_ON"),
        Uid = r.Str("UID"),
        Modified = r.DtN("MODIFIED_TS")
    };

    const string TodoColumns = "ID, TITLE, NOTES, START_DATE, DUE_DATE, PRIORITY, CATEGORY, COMPLETED, COMPLETED_ON, UID, MODIFIED_TS";

    public List<TodoItem> GetTodos() => Query($"SELECT {TodoColumns} FROM TODOS ORDER BY DUE_DATE, PRIORITY", MapTodo);

    public TodoItem? GetTodo(int id)
        => Query($"SELECT {TodoColumns} FROM TODOS WHERE ID = @id", MapTodo, ("@id", id)).FirstOrDefault();

    public List<TodoItem> GetOpenTodosDueBetween(DateTime from, DateTime to) => Query(
        $"SELECT {TodoColumns} FROM TODOS WHERE COMPLETED = FALSE AND DUE_DATE >= @f AND DUE_DATE < @t",
        MapTodo, ("@f", from.Date), ("@t", to.Date));

    public List<TodoItem> GetOverdueTodos() => Query(
        $"SELECT {TodoColumns} FROM TODOS WHERE COMPLETED = FALSE AND DUE_DATE < @today",
        MapTodo, ("@today", DateTime.Today));

    public void SaveTodo(TodoItem t, bool keepModified = false)
    {
        t.Uid = EnsureUid(t.Uid);
        t.Modified = Stamp(t.Modified, keepModified);
        if (t.Completed && t.CompletedOn == null) t.CompletedOn = DateTime.Today;
        if (!t.Completed) t.CompletedOn = null;

        var p = new (string Name, object? Value)[]
        {
            ("@title", t.Title.Trim()), ("@notes", NullIfEmpty(t.Notes)), ("@sd", t.StartDate?.Date),
            ("@dd", t.DueDate?.Date), ("@prio", (short)t.Priority), ("@cat", NullIfEmpty(t.Category)),
            ("@done", t.Completed), ("@doneon", t.CompletedOn?.Date), ("@uid", t.Uid), ("@mod", t.Modified)
        };
        if (t.Id == 0)
        {
            t.Id = Convert.ToInt32(Scalar(
                """
                INSERT INTO TODOS (TITLE, NOTES, START_DATE, DUE_DATE, PRIORITY, CATEGORY, COMPLETED, COMPLETED_ON, UID, MODIFIED_TS)
                VALUES (@title, @notes, @sd, @dd, @prio, @cat, @done, @doneon, @uid, @mod)
                RETURNING ID
                """, p));
        }
        else
        {
            Execute(
                """
                UPDATE TODOS SET TITLE = @title, NOTES = @notes, START_DATE = @sd, DUE_DATE = @dd,
                       PRIORITY = @prio, CATEGORY = @cat, COMPLETED = @done, COMPLETED_ON = @doneon,
                       UID = @uid, MODIFIED_TS = @mod
                WHERE ID = @id
                """, With(p, "@id", t.Id));
        }
    }

    public void SetTodoCompleted(int id, bool completed) => Execute(
        "UPDATE TODOS SET COMPLETED = @c, COMPLETED_ON = @on, MODIFIED_TS = @mod WHERE ID = @id",
        ("@c", completed), ("@on", completed ? DateTime.Today : (DateTime?)null), ("@mod", DateTime.Now), ("@id", id));

    public void DeleteTodo(int id)
    {
        Execute("DELETE FROM TODOS WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Todo, id));
    }

    // ------------------------------------------------------------- Adressen

    const string ContactColumns =
        "ID, SALUTATION, FIRST_NAME, LAST_NAME, COMPANY, JOB_TITLE, STREET, ZIP, CITY, COUNTRY, " +
        "PHONE_WORK, PHONE_HOME, PHONE_MOBILE, FAX, EMAIL, WEB, BIRTHDAY, CATEGORY, NOTES, UID, MODIFIED_TS";

    static Contact MapContact(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Salutation = r.Str("SALUTATION"),
        FirstName = r.Str("FIRST_NAME"),
        LastName = r.Str("LAST_NAME"),
        Company = r.Str("COMPANY"),
        JobTitle = r.Str("JOB_TITLE"),
        Street = r.Str("STREET"),
        Zip = r.Str("ZIP"),
        City = r.Str("CITY"),
        Country = r.Str("COUNTRY"),
        PhoneWork = r.Str("PHONE_WORK"),
        PhoneHome = r.Str("PHONE_HOME"),
        PhoneMobile = r.Str("PHONE_MOBILE"),
        Fax = r.Str("FAX"),
        Email = r.Str("EMAIL"),
        Web = r.Str("WEB"),
        Birthday = r.DtN("BIRTHDAY"),
        Category = r.Str("CATEGORY"),
        Notes = r.Str("NOTES"),
        Uid = r.Str("UID"),
        Modified = r.DtN("MODIFIED_TS")
    };

    public List<Contact> GetContacts() => Query($"SELECT {ContactColumns} FROM CONTACTS", MapContact);

    public Contact? GetContact(int id)
        => Query($"SELECT {ContactColumns} FROM CONTACTS WHERE ID = @id", MapContact, ("@id", id)).FirstOrDefault();

    public List<Contact> GetContactsWithBirthday()
        => Query($"SELECT {ContactColumns} FROM CONTACTS WHERE BIRTHDAY IS NOT NULL", MapContact);

    public void SaveContact(Contact c, bool keepModified = false)
    {
        c.Uid = EnsureUid(c.Uid);
        c.Modified = Stamp(c.Modified, keepModified);
        var p = new (string Name, object? Value)[]
        {
            ("@sal", NullIfEmpty(c.Salutation)), ("@fn", NullIfEmpty(c.FirstName)), ("@ln", NullIfEmpty(c.LastName)),
            ("@co", NullIfEmpty(c.Company)), ("@jt", NullIfEmpty(c.JobTitle)), ("@st", NullIfEmpty(c.Street)),
            ("@zip", NullIfEmpty(c.Zip)), ("@city", NullIfEmpty(c.City)), ("@country", NullIfEmpty(c.Country)),
            ("@pw", NullIfEmpty(c.PhoneWork)), ("@ph", NullIfEmpty(c.PhoneHome)), ("@pm", NullIfEmpty(c.PhoneMobile)),
            ("@fax", NullIfEmpty(c.Fax)), ("@mail", NullIfEmpty(c.Email)), ("@web", NullIfEmpty(c.Web)),
            ("@bday", c.Birthday?.Date), ("@cat", NullIfEmpty(c.Category)), ("@notes", NullIfEmpty(c.Notes)),
            ("@uid", c.Uid), ("@mod", c.Modified)
        };
        if (c.Id == 0)
        {
            c.Id = Convert.ToInt32(Scalar(
                """
                INSERT INTO CONTACTS (SALUTATION, FIRST_NAME, LAST_NAME, COMPANY, JOB_TITLE, STREET, ZIP, CITY, COUNTRY,
                                      PHONE_WORK, PHONE_HOME, PHONE_MOBILE, FAX, EMAIL, WEB, BIRTHDAY, CATEGORY, NOTES,
                                      UID, MODIFIED_TS)
                VALUES (@sal, @fn, @ln, @co, @jt, @st, @zip, @city, @country,
                        @pw, @ph, @pm, @fax, @mail, @web, @bday, @cat, @notes, @uid, @mod)
                RETURNING ID
                """, p));
        }
        else
        {
            Execute(
                """
                UPDATE CONTACTS SET SALUTATION = @sal, FIRST_NAME = @fn, LAST_NAME = @ln, COMPANY = @co,
                       JOB_TITLE = @jt, STREET = @st, ZIP = @zip, CITY = @city, COUNTRY = @country,
                       PHONE_WORK = @pw, PHONE_HOME = @ph, PHONE_MOBILE = @pm, FAX = @fax, EMAIL = @mail,
                       WEB = @web, BIRTHDAY = @bday, CATEGORY = @cat, NOTES = @notes, UID = @uid, MODIFIED_TS = @mod
                WHERE ID = @id
                """, With(p, "@id", c.Id));
        }
    }

    public void DeleteContact(int id)
    {
        Execute("DELETE FROM CONTACTS WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Contacts, id));
    }

    // ------------------------------------------------------------- Planer

    const string PlannerColumns = "ID, TITLE, START_DATE, END_DATE, EVENT_KEY, COLOR, NOTES, UID, MODIFIED_TS";

    static PlannerEvent MapPlanner(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Title = r.Str("TITLE"),
        StartDate = r.Dt("START_DATE"),
        EndDate = r.Dt("END_DATE"),
        Kind = r.Str("EVENT_KEY"),
        Color = r.Str("COLOR"),
        Notes = r.Str("NOTES"),
        Uid = r.Str("UID"),
        Modified = r.DtN("MODIFIED_TS")
    };

    public List<PlannerEvent> GetPlannerEvents(int year) => Query(
        $"SELECT {PlannerColumns} FROM PLANNER_EVENTS " +
        "WHERE START_DATE <= @last AND END_DATE >= @first ORDER BY START_DATE",
        MapPlanner, ("@last", new DateTime(year, 12, 31)), ("@first", new DateTime(year, 1, 1)));

    public List<PlannerEvent> GetAllPlannerEvents() => Query(
        $"SELECT {PlannerColumns} FROM PLANNER_EVENTS ORDER BY START_DATE", MapPlanner);

    public PlannerEvent? GetPlannerEvent(int id) => Query(
        $"SELECT {PlannerColumns} FROM PLANNER_EVENTS WHERE ID = @id", MapPlanner, ("@id", id)).FirstOrDefault();

    /// <summary>Zuletzt verwendete eigene Planerfarben (neueste zuerst).</summary>
    public List<string> GetRecentCustomColors(int max = 12) => Query(
        $"SELECT FIRST {Math.Clamp(max, 1, 50)} COLOR FROM PLANNER_EVENTS WHERE COLOR IS NOT NULL " +
        "GROUP BY COLOR ORDER BY MAX(MODIFIED_TS) DESC NULLS LAST",
        r => r.Str("COLOR"));

    public void SavePlannerEvent(PlannerEvent e, bool keepModified = false)
    {
        e.Uid = EnsureUid(e.Uid);
        e.Modified = Stamp(e.Modified, keepModified);
        var color = e.IsCustom ? PlannerKeys.NormalizeColor(e.Color) ?? PlannerKeys.DefaultCustomColor : null;
        e.Color = color ?? "";
        var p = new (string Name, object? Value)[]
        {
            ("@title", e.Title.Trim()), ("@sd", e.StartDate.Date), ("@ed", e.EndDate.Date),
            ("@key", NullIfEmpty(e.Kind)), ("@color", color), ("@notes", NullIfEmpty(e.Notes)),
            ("@uid", e.Uid), ("@mod", e.Modified)
        };
        if (e.Id == 0)
            e.Id = Convert.ToInt32(Scalar(
                "INSERT INTO PLANNER_EVENTS (TITLE, START_DATE, END_DATE, EVENT_KEY, COLOR, NOTES, UID, MODIFIED_TS) " +
                "VALUES (@title, @sd, @ed, @key, @color, @notes, @uid, @mod) RETURNING ID", p));
        else
            Execute(
                "UPDATE PLANNER_EVENTS SET TITLE = @title, START_DATE = @sd, END_DATE = @ed, EVENT_KEY = @key, " +
                "COLOR = @color, NOTES = @notes, UID = @uid, MODIFIED_TS = @mod WHERE ID = @id", With(p, "@id", e.Id));
    }

    public void DeletePlannerEvent(int id)
    {
        Execute("DELETE FROM PLANNER_EVENTS WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Planner, id));
    }

    // ------------------------------------------------------------- Notizbuch

    static NotePage MapNote(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Title = r.Str("TITLE"),
        Content = r.Str("CONTENT"),
        SortOrder = r.Int("SORT_NO"),
        Modified = r.DtN("MODIFIED_TS") ?? DateTime.MinValue,
        Uid = r.Str("UID")
    };

    const string NoteColumns = "ID, TITLE, CONTENT, SORT_NO, MODIFIED_TS, UID";

    public List<NotePage> GetNotes() => Query(
        $"SELECT {NoteColumns} FROM NOTE_PAGES ORDER BY SORT_NO, ID", MapNote);

    /// <summary>Speichert eine Seite. Den Änderungszeitpunkt setzt das Notizbuch selbst (bzw. der Import).</summary>
    public void SaveNote(NotePage n)
    {
        n.Uid = EnsureUid(n.Uid);
        if (n.Modified == DateTime.MinValue) n.Modified = DateTime.Now;
        var p = new (string Name, object? Value)[]
        {
            ("@title", n.Title), ("@content", n.Content), ("@sort", n.SortOrder), ("@mod", n.Modified), ("@uid", n.Uid)
        };
        if (n.Id == 0)
            n.Id = Convert.ToInt32(Scalar(
                "INSERT INTO NOTE_PAGES (TITLE, CONTENT, SORT_NO, MODIFIED_TS, UID) " +
                "VALUES (@title, @content, @sort, @mod, @uid) RETURNING ID", p));
        else
            Execute("UPDATE NOTE_PAGES SET TITLE = @title, CONTENT = @content, SORT_NO = @sort, MODIFIED_TS = @mod, " +
                    "UID = @uid WHERE ID = @id", With(p, "@id", n.Id));
    }

    public int GetMaxNoteOrder() => Convert.ToInt32(Scalar("SELECT COALESCE(MAX(SORT_NO), 0) FROM NOTE_PAGES"));

    public NotePage? GetNote(int id) => Query(
        $"SELECT {NoteColumns} FROM NOTE_PAGES WHERE ID = @id", MapNote, ("@id", id))
        .FirstOrDefault();

    public void SetNoteOrder(int id, int sortOrder)
        => Execute("UPDATE NOTE_PAGES SET SORT_NO = @s WHERE ID = @id", ("@s", sortOrder), ("@id", id));

    public void DeleteNote(int id)
    {
        Execute("DELETE FROM NOTE_PAGES WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Notepad, id));
    }

    // ------------------------------------------------------------- Jahrestage

    static Anniversary MapAnniversary(FbDataReader r) => new()
    {
        Id = r.Int("ID"),
        Title = r.Str("TITLE"),
        Day = r.Int("A_DAY"),
        Month = r.Int("A_MONTH"),
        Year = r.IntN("A_YEAR"),
        Category = r.Str("CATEGORY"),
        Notes = r.Str("NOTES"),
        Uid = r.Str("UID"),
        Modified = r.DtN("MODIFIED_TS")
    };

    const string AnniversaryColumns = "ID, TITLE, A_DAY, A_MONTH, A_YEAR, CATEGORY, NOTES, UID, MODIFIED_TS";

    public List<Anniversary> GetAnniversaries() => Query(
        $"SELECT {AnniversaryColumns} FROM ANNIVERSARIES ORDER BY A_MONTH, A_DAY", MapAnniversary);

    public Anniversary? GetAnniversary(int id) => Query(
        $"SELECT {AnniversaryColumns} FROM ANNIVERSARIES WHERE ID = @id", MapAnniversary, ("@id", id)).FirstOrDefault();

    public void SaveAnniversary(Anniversary a, bool keepModified = false)
    {
        a.Uid = EnsureUid(a.Uid);
        a.Modified = Stamp(a.Modified, keepModified);
        var p = new (string Name, object? Value)[]
        {
            ("@title", a.Title.Trim()), ("@d", (short)a.Day), ("@m", (short)a.Month),
            ("@y", a.Year.HasValue ? (short?)a.Year.Value : null), ("@cat", NullIfEmpty(a.Category)),
            ("@notes", NullIfEmpty(a.Notes)), ("@uid", a.Uid), ("@mod", a.Modified)
        };
        if (a.Id == 0)
            a.Id = Convert.ToInt32(Scalar(
                "INSERT INTO ANNIVERSARIES (TITLE, A_DAY, A_MONTH, A_YEAR, CATEGORY, NOTES, UID, MODIFIED_TS) " +
                "VALUES (@title, @d, @m, @y, @cat, @notes, @uid, @mod) RETURNING ID", p));
        else
            Execute("UPDATE ANNIVERSARIES SET TITLE = @title, A_DAY = @d, A_MONTH = @m, A_YEAR = @y, " +
                    "CATEGORY = @cat, NOTES = @notes, UID = @uid, MODIFIED_TS = @mod WHERE ID = @id", With(p, "@id", a.Id));
    }

    public void DeleteAnniversary(int id)
    {
        Execute("DELETE FROM ANNIVERSARIES WHERE ID = @id", ("@id", id));
        DeleteLinksOf(new LinkRef(SectionKind.Anniversary, id));
    }

    // ------------------------------------------------------------- Einstellungen der Datei

    public string? GetSetting(string key)
    {
        var value = Scalar("SELECT SVALUE FROM SETTINGS WHERE SKEY = @k", ("@k", key));
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    /// <summary>Setzt einen Wert; null entfernt ihn.</summary>
    public void SetSetting(string key, string? value)
    {
        if (value == null)
            Execute("DELETE FROM SETTINGS WHERE SKEY = @k", ("@k", key));
        else
            Execute("UPDATE OR INSERT INTO SETTINGS (SKEY, SVALUE) VALUES (@k, @v) MATCHING (SKEY)",
                ("@k", key), ("@v", value));
    }

    // ------------------------------------------------------------- Kennungen (UID)

    static string TableOf(SectionKind kind) => kind switch
    {
        SectionKind.Calendar => "APPOINTMENTS",
        SectionKind.Todo => "TODOS",
        SectionKind.Contacts => "CONTACTS",
        SectionKind.Planner => "PLANNER_EVENTS",
        SectionKind.Notepad => "NOTE_PAGES",
        SectionKind.Anniversary => "ANNIVERSARIES",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    /// <summary>Anzahl der Einträge eines Bereichs.</summary>
    public int CountOf(SectionKind kind) => Convert.ToInt32(Scalar($"SELECT COUNT(*) FROM {TableOf(kind)}"));

    /// <summary>Lokaler Datensatz zu einer UID (oder null).</summary>
    public (int Id, DateTime? Modified)? FindByUid(SectionKind kind, string uid)
    {
        if (!Guid.TryParse(uid, out var g)) return null;
        var rows = Query($"SELECT ID, MODIFIED_TS FROM {TableOf(kind)} WHERE UID = @u",
            r => (r.Int("ID"), r.DtN("MODIFIED_TS")), ("@u", g.ToString("D")));
        return rows.Count == 0 ? null : rows[0];
    }

    /// <summary>Alle UIDs eines Bereichs mit lokaler ID und Änderungszeitpunkt.</summary>
    public Dictionary<string, (int Id, DateTime? Modified)> GetUidIndex(SectionKind kind)
    {
        var index = new Dictionary<string, (int, DateTime?)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (uid, id, modified) in Query($"SELECT ID, UID, MODIFIED_TS FROM {TableOf(kind)} WHERE UID IS NOT NULL",
                     r => (r.Str("UID"), r.Int("ID"), r.DtN("MODIFIED_TS"))))
            index[uid] = (id, modified);
        return index;
    }

    /// <summary>Kennung dieser Organizer-Datei (wird beim ersten Bedarf vergeben).</summary>
    public string GetOrganizerId()
    {
        var id = GetSetting("OrganizerId");
        if (Guid.TryParse(id, out var g)) return g.ToString("D");
        id = NewUid();
        SetSetting("OrganizerId", id);
        return id;
    }

    // ------------------------------------------------------------- Verknüpfungen

    /// <summary>Wird ausgelöst, wenn Verknüpfungen angelegt oder entfernt wurden.</summary>
    public static event Action? LinksChanged;

    /// <summary>Jede Verknüpfung wird genau einmal gespeichert (kleinerer Verweis zuerst).</summary>
    static (LinkRef A, LinkRef B) Normalize(LinkRef a, LinkRef b)
        => ((int)a.Kind, a.Id).CompareTo(((int)b.Kind, b.Id)) <= 0 ? (a, b) : (b, a);

    static LinkRef ReadRef(FbDataReader r, string prefix)
        => new((SectionKind)r.Int(prefix + "_KIND"), r.Int(prefix + "_ID"));

    public List<(LinkRef A, LinkRef B)> GetAllLinks() => Query(
        "SELECT A_KIND, A_ID, B_KIND, B_ID FROM LINKS",
        r => (ReadRef(r, "A"), ReadRef(r, "B")));

    /// <summary>Alle Einträge, die mit <paramref name="item"/> verknüpft sind.</summary>
    public List<LinkRef> GetLinksOf(LinkRef item) => Query(
        "SELECT A_KIND, A_ID, B_KIND, B_ID FROM LINKS " +
        "WHERE (A_KIND = @k1 AND A_ID = @i1) OR (B_KIND = @k2 AND B_ID = @i2) ORDER BY CREATED_TS",
        r =>
        {
            var a = ReadRef(r, "A");
            var b = ReadRef(r, "B");
            return a == item ? b : a;
        },
        ("@k1", (short)item.Kind), ("@i1", item.Id), ("@k2", (short)item.Kind), ("@i2", item.Id));

    /// <returns>false, wenn die Verknüpfung bereits bestand.</returns>
    public bool AddLink(LinkRef first, LinkRef second)
    {
        if (first == second) return false;
        var (a, b) = Normalize(first, second);
        var p = new (string Name, object? Value)[]
        {
            ("@ak", (short)a.Kind), ("@ai", a.Id), ("@bk", (short)b.Kind), ("@bi", b.Id)
        };
        bool exists = Convert.ToInt32(Scalar(
            "SELECT COUNT(*) FROM LINKS WHERE A_KIND = @ak AND A_ID = @ai AND B_KIND = @bk AND B_ID = @bi", p)) > 0;
        if (exists) return false;
        Execute("INSERT INTO LINKS (A_KIND, A_ID, B_KIND, B_ID) VALUES (@ak, @ai, @bk, @bi)", p);
        LinksChanged?.Invoke();
        return true;
    }

    public void RemoveLink(LinkRef first, LinkRef second)
    {
        var (a, b) = Normalize(first, second);
        Execute("DELETE FROM LINKS WHERE A_KIND = @ak AND A_ID = @ai AND B_KIND = @bk AND B_ID = @bi",
            ("@ak", (short)a.Kind), ("@ai", a.Id), ("@bk", (short)b.Kind), ("@bi", b.Id));
        LinksChanged?.Invoke();
    }

    void DeleteLinksOf(LinkRef item)
    {
        Execute("DELETE FROM LINKS WHERE (A_KIND = @k1 AND A_ID = @i1) OR (B_KIND = @k2 AND B_ID = @i2)",
            ("@k1", (short)item.Kind), ("@i1", item.Id), ("@k2", (short)item.Kind), ("@i2", item.Id));
        LinksChanged?.Invoke();
    }

    // ------------------------------------------------------------- Suche

    static (string Name, object? Value)[] Q(string text, int count)
    {
        var p = new (string Name, object? Value)[count];
        for (int i = 0; i < count; i++) p[i] = ($"@q{i + 1}", text);
        return p;
    }

    /// <summary>Volltextsuche (Groß-/Kleinschreibung egal) über alle Bereiche.</summary>
    public List<SearchHit> Search(string text)
    {
        var hits = new List<SearchHit>();
        if (string.IsNullOrWhiteSpace(text)) return hits;
        text = text.Trim();

        hits.AddRange(Query(
            "SELECT ID, TITLE, START_TS FROM APPOINTMENTS WHERE TITLE CONTAINING @q1 OR LOCATION CONTAINING @q2 " +
            "OR NOTES CONTAINING @q3 OR CATEGORY CONTAINING @q4 ORDER BY START_TS DESC",
            r => new SearchHit(SectionKind.Calendar, r.Int("ID"), r.Dt("START_TS"), r.Str("TITLE")), Q(text, 4)));

        hits.AddRange(Query(
            "SELECT ID, TITLE, DUE_DATE FROM TODOS WHERE TITLE CONTAINING @q1 OR NOTES CONTAINING @q2 OR CATEGORY CONTAINING @q3",
            r => new SearchHit(SectionKind.Todo, r.Int("ID"), r.DtN("DUE_DATE"), r.Str("TITLE")), Q(text, 3)));

        hits.AddRange(Query(
            $"SELECT {ContactColumns} FROM CONTACTS WHERE FIRST_NAME CONTAINING @q1 OR LAST_NAME CONTAINING @q2 " +
            "OR COMPANY CONTAINING @q3 OR CITY CONTAINING @q4 OR EMAIL CONTAINING @q5 OR NOTES CONTAINING @q6 " +
            "OR PHONE_WORK CONTAINING @q7 OR PHONE_MOBILE CONTAINING @q8 OR PHONE_HOME CONTAINING @q9 OR STREET CONTAINING @q10",
            r => { var c = MapContact(r); return new SearchHit(SectionKind.Contacts, c.Id, null, c.DisplayName); },
            Q(text, 10)));

        hits.AddRange(Query(
            "SELECT ID, TITLE, START_DATE FROM PLANNER_EVENTS WHERE TITLE CONTAINING @q1 OR NOTES CONTAINING @q2 OR EVENT_KEY CONTAINING @q3",
            r => new SearchHit(SectionKind.Planner, r.Int("ID"), r.Dt("START_DATE"), r.Str("TITLE")), Q(text, 3)));

        hits.AddRange(Query(
            "SELECT ID, TITLE, MODIFIED_TS FROM NOTE_PAGES WHERE TITLE CONTAINING @q1 OR CONTENT CONTAINING @q2",
            r => new SearchHit(SectionKind.Notepad, r.Int("ID"), r.DtN("MODIFIED_TS"),
                               string.IsNullOrWhiteSpace(r.Str("TITLE")) ? T("(ohne Titel)") : r.Str("TITLE")), Q(text, 2)));

        hits.AddRange(Query(
            "SELECT ID, TITLE, A_DAY, A_MONTH FROM ANNIVERSARIES WHERE TITLE CONTAINING @q1 OR NOTES CONTAINING @q2 OR CATEGORY CONTAINING @q3",
            r => new SearchHit(SectionKind.Anniversary, r.Int("ID"),
                               Anniversary.DateIn(DateTime.Today.Year, r.Int("A_MONTH"), r.Int("A_DAY")), r.Str("TITLE")),
            Q(text, 3)));

        return hits;
    }
}

internal static class ReaderExtensions
{
    public static string Str(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i)) ?? "";
    }

    public static int Int(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i));
    }

    public static int? IntN(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : Convert.ToInt32(r.GetValue(i));
    }

    public static bool Bool(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return !r.IsDBNull(i) && Convert.ToBoolean(r.GetValue(i));
    }

    public static DateTime Dt(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? DateTime.MinValue : Convert.ToDateTime(r.GetValue(i));
    }

    public static DateTime? DtN(this FbDataReader r, string column)
    {
        int i = r.GetOrdinal(column);
        return r.IsDBNull(i) ? null : Convert.ToDateTime(r.GetValue(i));
    }
}
