using System.Diagnostics;
using System.Media;
using System.Windows;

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
                    string when = a.AllDay ? "ganztägig" : occ.ToString("HH:mm") + " Uhr";
                    string text = $"{a.Title}\n\n{occ:dddd, d. MMMM yyyy}, {when}";
                    if (!string.IsNullOrWhiteSpace(a.Location)) text += $"\nOrt: {a.Location}";
                    if (!string.IsNullOrWhiteSpace(a.Notes)) text += $"\n\n{a.Notes.Trim()}";

                    if (owner.WindowState == WindowState.Minimized) owner.WindowState = WindowState.Normal;
                    owner.Activate();
                    MessageBox.Show(owner, text, "Erinnerung", MessageBoxButton.OK, MessageBoxImage.Information);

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
