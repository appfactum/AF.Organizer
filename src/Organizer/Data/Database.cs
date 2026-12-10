using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using FirebirdSql.Data.FirebirdClient;
using static Organizer.Services.Loc;

namespace Organizer.Data;

/// <summary>
/// Zugriff auf eine Organizer-Datei (Firebird-Datenbank) im Embedded-Modus.
/// Die Engine (fbclient.dll + plugins\engine13.dll) liegt im Unterordner "firebird"
/// neben der Anwendung – es ist kein Firebird-Server nötig.
/// </summary>
public sealed class Database
{
    readonly string _connectionString;

    public string FilePath { get; }
    public string ConnectionString => _connectionString;

    public static string FirebirdDirectory => Path.Combine(AppContext.BaseDirectory, "firebird");
    public static string ClientLibraryPath => Path.Combine(FirebirdDirectory, "fbclient.dll");
    public static string EnginePluginPath => Path.Combine(FirebirdDirectory, "plugins", "engine13.dll");
    public static string ConfigPath => Path.Combine(FirebirdDirectory, "firebird.conf");

    public static bool IsEngineAvailable => File.Exists(ClientLibraryPath) && File.Exists(EnginePluginPath);

    public Database(string filePath)
    {
        FilePath = Path.GetFullPath(filePath);
        var builder = new FbConnectionStringBuilder
        {
            Database = FilePath,
            ServerType = FbServerType.Embedded,
            ClientLibrary = ClientLibraryPath,
            UserID = "SYSDBA",
            Password = "masterkey",
            Charset = "UTF8",
            Dialect = 3,
            Pooling = true
        };
        _connectionString = builder.ToString();
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool SetDllDirectory(string lpPathName);

    /// <summary>Setzt eine Variable in der C-Laufzeit (getenv), die fbclient.dll/engine13.dll verwenden.</summary>
    [DllImport("ucrtbase.dll", CharSet = CharSet.Unicode, EntryPoint = "_wputenv_s", CallingConvention = CallingConvention.Cdecl)]
    static extern int CrtPutEnv(string name, string value);

    public static string WorkDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Organizer");

    /// <summary>
    /// Setzt eine Umgebungsvariable sowohl in der Win32-Prozessumgebung als auch in der
    /// C-Laufzeit. Letzteres ist entscheidend: Die CRT legt beim Prozessstart eine eigene
    /// Kopie der Umgebung an, die Environment.SetEnvironmentVariable nicht aktualisiert.
    /// </summary>
    static void SetProcessVariable(string name, string value)
    {
        Environment.SetEnvironmentVariable(name, value);
        try
        {
            CrtPutEnv(name, value);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            // ohne UCRT bleibt nur die Win32-Umgebung
        }
    }

    /// <summary>
    /// Bereitet den Embedded-Betrieb vor. Muss vor der ersten Verbindung aufgerufen werden.
    /// Danach verwendet fbclient.dll ausschließlich die mitgelieferte Engine im Ordner
    /// "firebird" – ein installierter Firebird-Server wird weder angesprochen noch
    /// dessen Konfiguration, Plugins oder Lock-Dateien benutzt.
    /// </summary>
    public static void PrepareEnvironment()
    {
        var dir = FirebirdDirectory;

        // Stammverzeichnis der Engine: unser Ordner (statt Registry-Eintrag eines installierten Servers)
        SetProcessVariable("FIREBIRD", dir);

        // Eigene Lock- und Temp-Verzeichnisse, nicht C:\ProgramData\firebird eines installierten Servers
        var lockDir = Path.Combine(WorkDirectory, "fblock");
        var tmpDir = Path.Combine(WorkDirectory, "fbtmp");
        Directory.CreateDirectory(lockDir);
        Directory.CreateDirectory(tmpDir);
        SetProcessVariable("FIREBIRD_LOCK", lockDir);
        SetProcessVariable("FIREBIRD_TMP", tmpDir);
        SetProcessVariable("FIREBIRD_MSG", dir);

        // Abhängige DLLs (ICU, msvcp140, vcruntime140) aus dem firebird-Ordner laden,
        // auch wenn engine13.dll aus dem Unterordner "plugins" geladen wird.
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        if (!path.Contains(dir, StringComparison.OrdinalIgnoreCase))
            SetProcessVariable("PATH", dir + Path.PathSeparator + path);
        SetDllDirectory(dir);

        EnsureEmbeddedConfig();
    }

    /// <summary>
    /// Erzwingt "Providers = Engine13" in firebird.conf.
    /// Standard ist "Remote, Engine13, Loopback": Dann versucht fbclient zuerst, sich per XNET
    /// mit einem eventuell installierten Firebird-Server-Dienst zu verbinden. Dieser kann die Datei
    /// im Benutzerprofil meist nicht öffnen → "unavailable database".
    /// </summary>
    static void EnsureEmbeddedConfig()
    {
        try
        {
            var lines = File.Exists(ConfigPath)
                ? File.ReadAllLines(ConfigPath).ToList()
                : new List<string>();

            bool changed = false;
            changed |= SetConfigValue(lines, "Providers", "Engine13");
            changed |= SetConfigValue(lines, "ServerMode", "Super");

            if (changed) File.WriteAllLines(ConfigPath, lines, new UTF8Encoding(false));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Ordner schreibgeschützt (z. B. unter "Programme") – dann muss firebird.conf
            // bereits korrekt ausgeliefert werden (das Setup-Skript erledigt das).
        }
    }

    static bool SetConfigValue(List<string> lines, string key, string value)
    {
        int index = lines.FindIndex(l =>
        {
            var t = l.TrimStart();
            return t.StartsWith(key, StringComparison.OrdinalIgnoreCase)
                   && t[key.Length..].TrimStart().StartsWith('=');
        });
        var wanted = $"{key} = {value}";
        if (index >= 0)
        {
            if (lines[index].Trim().Equals(wanted, StringComparison.OrdinalIgnoreCase)) return false;
            lines[index] = wanted;
        }
        else
        {
            lines.Add("");
            lines.Add("# Organizer: Embedded-Betrieb");
            lines.Add(wanted);
        }
        return true;
    }

    /// <summary>Legt die Datenbankdatei an (falls nötig) und aktualisiert das Schema.</summary>
    /// <returns>true, wenn die Datei neu erstellt wurde.</returns>
    public bool EnsureCreated()
    {
        if (IsNetworkPath(FilePath))
            throw new InvalidOperationException(
                F("Die Datei „{0}“ liegt auf einem Netzlaufwerk. Firebird Embedded kann nur Datenbanken auf lokalen Laufwerken öffnen. Bitte einen lokalen Speicherort wählen.", FilePath));

        bool created = false;
        if (!File.Exists(FilePath))
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            FbConnection.CreateDatabase(_connectionString, 16384, true, false);
            created = true;
        }
        Schema.Ensure(this);
        return created;
    }

    public FbConnection Open()
    {
        var connection = new FbConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Schließt alle gepoolten Verbindungen (z. B. vor Dateikopie oder Dateiwechsel).</summary>
    public static void ReleaseAll() => FbConnection.ClearAllPools();

    /// <summary>
    /// true, wenn der Pfad auf einem Netzlaufwerk liegt (UNC-Pfad oder verbundenes Laufwerk,
    /// z. B. ein per Ordnerumleitung auf den Server gelegtes "Dokumente").
    /// Die Firebird-Engine lehnt solche Dateien mit "unavailable database" ab.
    /// </summary>
    public static bool IsNetworkPath(string path)
    {
        try
        {
            var full = Path.GetFullPath(path);
            if (full.StartsWith(@"\\", StringComparison.Ordinal)) return true;
            var root = Path.GetPathRoot(full);
            return !string.IsNullOrEmpty(root) && new DriveInfo(root).DriveType == DriveType.Network;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Ausführliche Fehlerbeschreibung inkl. aller Firebird-Statusmeldungen.</summary>
    public static string Describe(Exception ex, string? databasePath = null)
    {
        var sb = new StringBuilder();
        if (databasePath != null)
        {
            sb.AppendLine(T("Datei: ") + databasePath);
            if (IsNetworkPath(databasePath)) sb.AppendLine(T("  → liegt auf einem NETZLAUFWERK (von Firebird Embedded nicht unterstützt)"));
            sb.AppendLine();
        }
        for (var e = ex; e != null; e = e.InnerException)
        {
            sb.AppendLine(e.Message.Trim());
            if (e is FbException fb)
            {
                foreach (FbError error in fb.Errors)
                {
                    var msg = error.Message?.Trim();
                    if (!string.IsNullOrEmpty(msg) && !sb.ToString().Contains(msg))
                        sb.AppendLine("  • " + msg);
                }
                sb.AppendLine(F("  (Firebird-Fehlercode {0})", fb.ErrorCode));
            }
        }
        sb.AppendLine();
        sb.AppendLine(T("Engine-Ordner: ") + FirebirdDirectory);
        sb.AppendLine("  fbclient.dll:        " + (File.Exists(ClientLibraryPath) ? T("vorhanden") : T("FEHLT")));
        sb.AppendLine("  plugins\\engine13.dll: " + (File.Exists(EnginePluginPath) ? T("vorhanden") : T("FEHLT")));
        sb.AppendLine("  firebird.conf:       " + (File.Exists(ConfigPath) ? T("vorhanden") : T("FEHLT")));
        sb.AppendLine(T("  ICU-Bibliotheken:    ") +
                      (Directory.Exists(FirebirdDirectory) && Directory.GetFiles(FirebirdDirectory, "icu*.dll").Length > 0
                          ? T("vorhanden") : T("FEHLEN")));

        sb.AppendLine();
        sb.AppendLine(T("Geladene Firebird-Module:"));
        bool any = false;
        try
        {
            foreach (System.Diagnostics.ProcessModule module in System.Diagnostics.Process.GetCurrentProcess().Modules)
            {
                var name = module.ModuleName.ToLowerInvariant();
                if (name is "fbclient.dll" or "engine13.dll" or "engine12.dll" || name.StartsWith("icuuc"))
                {
                    sb.AppendLine("  " + module.FileName);
                    any = true;
                }
            }
        }
        catch
        {
            // Modulliste nicht verfügbar
        }
        if (!any) sb.AppendLine(T("  (keine)"));

        try
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Firebird Project\Firebird Server\Instances");
            if (key?.GetValue("DefaultInstance") is string installed)
                sb.AppendLine(F("Hinweis: installierter Firebird in der Registry: {0} (wird nicht verwendet)", installed));
        }
        catch
        {
            // Registry nicht lesbar
        }

        // Die eigentliche Ursache steht bei Engine-Problemen in firebird.log
        foreach (var log in new[] { Path.Combine(FirebirdDirectory, "firebird.log"),
                                    Path.Combine(WorkDirectory, "fblock", "firebird.log") })
        {
            try
            {
                if (!File.Exists(log)) continue;
                using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var reader = new StreamReader(stream);
                var lines = reader.ReadToEnd().Split('\n')
                                  .Select(l => l.TrimEnd())
                                  .Where(l => l.Length > 0)
                                  .TakeLast(12);
                sb.AppendLine();
                sb.AppendLine(F("Letzte Einträge in {0}:", log));
                foreach (var line in lines) sb.AppendLine("  " + line.Trim());
            }
            catch
            {
                // Log nicht lesbar
            }
        }
        return sb.ToString();
    }
}
