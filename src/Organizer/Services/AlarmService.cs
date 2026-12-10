using System.Diagnostics;
using System.Media;
using System.Windows;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Prüft regelmäßig auf fällige Termin-Erinnerungen ("Wecker").</summary>
public static class AlarmService
{
    static bool _busy;

    public static void Check(Window owner)
    {
        if (_busy || AppServices.Repo == null) return;
        _busy = true;
        try
        {
            var now = DateTime.Now;
            foreach (var a in AppServices.Repo.GetAlarmAppointments())
            {
                foreach (var occ in a.OccurrencesBetween(now.Date.AddDays(-1), now.Date.AddDays(3)))
                {
                    var alarmAt = occ.AddMinutes(-a.AlarmMinutes);
                    if (alarmAt > now) continue;

                    var grace = a.Duration > TimeSpan.FromMinutes(15) ? a.Duration : TimeSpan.FromMinutes(15);
                    if (now > occ + grace) continue;                      // längst vorbei
                    if (a.LastAlarm is DateTime last && last >= occ) continue; // schon erinnert

                    SystemSounds.Exclamation.Play();
                    string when = a.AllDay ? T("ganztägig") : occ.ToString("HH:mm") + T(" Uhr");
                    string text = F("{0}\n\n{1:dddd, d. MMMM yyyy}, {2}", a.Title, occ, when);
                    if (!string.IsNullOrWhiteSpace(a.Location)) text += F("\nOrt: {0}", a.Location);
                    if (!string.IsNullOrWhiteSpace(a.Notes)) text += $"\n\n{a.Notes.Trim()}";

                    if (owner.WindowState == WindowState.Minimized) owner.WindowState = WindowState.Normal;
                    owner.Activate();
                    MessageBox.Show(owner, text, T("Erinnerung"), MessageBoxButton.OK, MessageBoxImage.Information);

                    AppServices.Repo.SetLastAlarm(a.Id, occ);
                    a.LastAlarm = occ;
                }
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine("Alarmprüfung fehlgeschlagen: " + ex);
        }
        finally
        {
            _busy = false;
        }
    }
}
