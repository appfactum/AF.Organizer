using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Organizer.Data;
using Organizer.Dialogs;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Oberflächensprache (Deutsch/Englisch, umschaltbar in der Titelleiste) samt Datums-/Zahlenformaten.
        // Fenster folgen einem späteren Wechsel über den Stil "ChromeWindow" (Eigenschaft Language).
        Loc.Initialize(AppSettings.Load().Language);
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag)));

        DispatcherUnhandledException += OnUnhandledException;

        // Titelleiste und Rahmen aller Fenster folgen dem hellen/dunklen Modus von Windows
        WindowTheme.Initialize();

        if (!Database.IsEngineAvailable)
        {
            MessageBox.Show(
                F("Die Firebird-Embedded-Engine wurde nicht gefunden.\n\nErwartet:\n  {0}\n  {1}\n\nBitte im Projektordner einmalig das Skript\n    tools\\Get-FirebirdEmbedded.ps1\nausführen und die Anwendung neu erstellen.", Database.ClientLibraryPath, Database.EnginePluginPath),
                "Organizer", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        Database.PrepareEnvironment();

        // Solange noch kein Hauptfenster existiert, darf das Schließen des Startdialogs
        // die Anwendung nicht beenden.
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        if (!OpenInitialDatabase())
        {
            Shutdown(0);
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
    }

    /// <summary>
    /// Fragt beim Start, mit welcher Organizer-Datei gearbeitet werden soll (zuletzt verwendete Dateien,
    /// Standarddatei, andere Datei öffnen, neue Datei). Nur wenn der Benutzer im Startdialog
    /// "Beim Start immer die zuletzt verwendete Datei öffnen" gewählt hat, wird diese direkt geöffnet –
    /// ist sie nicht erreichbar, erscheint der Dialog mit dem Grund.
    /// </summary>
    /// <returns>false, wenn der Benutzer "Beenden" gewählt hat.</returns>
    static bool OpenInitialDatabase()
    {
        var settings = AppSettings.Load();
        var last = settings.LastDatabase;
        Func<string> reason = () => "";

        if (settings.OpenLastOnStartup)
        {
            if (string.IsNullOrWhiteSpace(last))
            {
                reason = () => T("Es wurde bisher noch keine Organizer-Datei verwendet.");
            }
            else if (Database.IsNetworkPath(last))
            {
                reason = () => F("Die zuletzt verwendete Datei\n{0}\nliegt auf einem Netzlaufwerk und kann mit Firebird Embedded nicht geöffnet werden.", last);
            }
            else if (!File.Exists(last))
            {
                reason = () => F("Die zuletzt verwendete Datei\n{0}\nwurde nicht gefunden oder ist nicht erreichbar.", last);
            }
            else
            {
                try
                {
                    AppServices.OpenDatabase(last);
                    return true;
                }
                catch (OperationCanceledException canceled)
                {
                    var message = canceled.Message;
                    reason = () => message;
                }
                catch (Exception ex)
                {
                    reason = () => F("Die zuletzt verwendete Datei konnte nicht geöffnet werden:\n\n{0}", Database.Describe(ex, last));
                }
            }
        }
        else if (!string.IsNullOrWhiteSpace(last) && !settings.ExistingRecent().Any())
        {
            reason = () => F("Die zuletzt verwendete Datei\n{0}\nwurde nicht gefunden oder ist nicht erreichbar.", last);
        }

        while (true)
        {
            var dialog = new StartupDialog(reason);
            if (dialog.ShowDialog() != true || dialog.SelectedPath is not string path) return false;

            try
            {
                AppServices.OpenDatabase(path);
                return true;
            }
            catch (OperationCanceledException canceled)
            {
                var message = canceled.Message;
                reason = () => message;
            }
            catch (Exception ex)
            {
                reason = () => F("Die Datei konnte nicht geöffnet werden:\n\n{0}", Database.Describe(ex, path));
            }
        }
    }

    void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        var messages = new List<string>();
        for (var ex = e.Exception; ex != null; ex = ex.InnerException)
            if (!messages.Contains(ex.Message)) messages.Add(ex.Message);
        MessageBox.Show(string.Join("\n\n→ ", messages), T("Organizer – Fehler"), MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { Database.ReleaseAll(); } catch { /* beim Beenden ignorieren */ }
        base.OnExit(e);
    }
}
