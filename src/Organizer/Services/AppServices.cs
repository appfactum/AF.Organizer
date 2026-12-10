using System.IO;
using System.Text.Json;
using Organizer.Data;
using Organizer.Dialogs;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Zugriff auf die aktuell geöffnete Organizer-Datei.</summary>
public static class AppServices
{
    public static Database Db { get; private set; } = null!;
    public static OrganizerRepository Repo { get; private set; } = null!;

    /// <summary>
    /// Öffnet (oder legt an) eine Organizer-Datei.
    /// Neue Dateien: optionales Kennwort vergeben. Geschützte Dateien: Kennwort abfragen.
    /// Die bisher geöffnete Datei bleibt aktiv, falls etwas schiefgeht.
    /// </summary>
    /// <exception cref="OperationCanceledException">Kennworteingabe abgebrochen oder zu viele Fehlversuche.</exception>
    public static void OpenDatabase(string path)
    {
        var db = new Database(path);
        bool created = db.EnsureCreated();
        var repo = new OrganizerRepository(db);

        if (created)
        {
            SampleData.Seed(repo);
            var dialog = new PasswordDialog(PasswordDialogMode.Create, db.FilePath);
            if (dialog.ShowCentered() == true && !string.IsNullOrEmpty(dialog.Password))
                PasswordService.SetPassword(repo, dialog.Password);
        }
        else if (PasswordService.IsProtected(repo))
        {
            var dialog = new PasswordDialog(PasswordDialogMode.Verify, db.FilePath,
                password => PasswordService.Verify(repo, password));
            if (dialog.ShowCentered() != true)
                throw new OperationCanceledException(dialog.TooManyAttempts
                    ? F("Das Kennwort für\n{0}\nwurde zu oft falsch eingegeben.", db.FilePath)
                    : F("Die Kennworteingabe für\n{0}\nwurde abgebrochen.", db.FilePath));
        }

        LinkService.Invalidate();
        Db = db;
        Repo = repo;

        var settings = AppSettings.Load();
        settings.LastDatabase = db.FilePath;
        settings.AddRecent(db.FilePath);
        settings.Save();
    }
}

/// <summary>Benutzereinstellungen (%APPDATA%\Organizer\settings.json).</summary>
public sealed class AppSettings
{
    public string? LastDatabase { get; set; }

    /// <summary>Zuletzt verwendete Organizer-Dateien, neueste zuerst (für den Startdialog).</summary>
    public List<string> RecentDatabases { get; set; } = new();

    /// <summary>
    /// true: beim Start ohne Rückfrage die zuletzt verwendete Datei öffnen.
    /// Standard false – der Startdialog erscheint bei jedem Start.
    /// </summary>
    public bool OpenLastOnStartup { get; set; }

    /// <summary>Oberflächensprache "de" oder "en" (null: Sprache von Windows).</summary>
    public string? Language { get; set; }

    public const int MaxRecent = 6;

    public void AddRecent(string path)
    {
        RecentDatabases ??= new();
        RecentDatabases.RemoveAll(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
        RecentDatabases.Insert(0, path);
        if (RecentDatabases.Count > MaxRecent) RecentDatabases.RemoveRange(MaxRecent, RecentDatabases.Count - MaxRecent);
    }

    /// <summary>Zuletzt verwendete Dateien, die noch vorhanden sind (bisherige Einstellungen ohne Liste: LastDatabase).</summary>
    public IReadOnlyList<string> ExistingRecent()
    {
        var list = new List<string>(RecentDatabases ?? new());
        if (list.Count == 0 && !string.IsNullOrWhiteSpace(LastDatabase)) list.Add(LastDatabase);
        return list.Where(p => !Database.IsNetworkPath(p) && File.Exists(p))
                   .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Organizer");
    static string FilePath => Path.Combine(Folder, "settings.json");

    /// <summary>
    /// Standarddatei auf der lokalen Platte. Bewusst nicht "Dokumente": Dieser Ordner ist in
    /// Firmennetzen oft auf einen Server umgeleitet, und die Firebird-Engine öffnet keine
    /// Datenbanken auf Netzlaufwerken.
    /// </summary>
    public static string DefaultDatabasePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Organizer", "Data", "Organizer.fdb");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch
        {
            // defekte Einstellungen ignorieren
        }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // Einstellungen sind nicht kritisch
        }
    }
}
