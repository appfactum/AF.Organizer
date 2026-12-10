using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Kleine WPF-Helfer.</summary>
public static class Ui
{
    public static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null)
        {
            if (d is T match) return match;
            d = d is Visual or Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    public static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
    {
        int count = VisualTreeHelper.GetChildrenCount(root);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) return match;
            if (FindDescendant<T>(child) is T deeper) return deeper;
        }
        return null;
    }

    public static Brush Res(string key) => (Brush)Application.Current.FindResource(key);

    public static readonly FontFamily HeadFont = new("Georgia");
    public static readonly FontFamily IconFont = new("Segoe MDL2 Assets");

    public static void OpenShell(string target)
    {
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(F("„{0}“ konnte nicht geöffnet werden:\n{1}", target, ex.Message), T("Organizer"),
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    public static bool Confirm(string message, string? title = null)
        => MessageBox.Show(Application.Current.MainWindow, message, title ?? Loc.T("Löschen"),
               MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    public static void Info(string message, string title = "Organizer")
        => MessageBox.Show(Application.Current.MainWindow, message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public static void Warn(Window owner, string message)
        => MessageBox.Show(owner, message, owner.Title, MessageBoxButton.OK, MessageBoxImage.Warning);
}

/// <summary>Verzögerte Ausführung auf dem UI-Thread.</summary>
public static class DispatcherExtensions
{
    /// <summary>
    /// Führt die Aktion nach dem aktuellen Ereignis aus. Anders als InvokeAsync landen Ausnahmen
    /// hier im globalen DispatcherUnhandledException-Handler und werden angezeigt, statt
    /// stillschweigend in einem nicht beobachteten Task zu verschwinden.
    /// </summary>
    public static void Post(this Dispatcher dispatcher, Action action,
                            DispatcherPriority priority = DispatcherPriority.Normal)
        => dispatcher.BeginInvoke(priority, action);
}

/// <summary>Datums- und Zeithelfer.</summary>
public static class Dates
{
    public static DateTime StartOfWeek(DateTime d) => d.Date.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    public static bool IsWeekend(DateTime d) => d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    static readonly string[] TimeFormats = ["h\\:mm", "hh\\:mm", "%h", "hh", "hhmm"];

    /// <summary>Akzeptiert "9", "09", "9:30", "09.30", "0930".</summary>
    public static bool TryParseTime(string? text, out TimeSpan time)
    {
        time = TimeSpan.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text.Trim().Replace('.', ':');
        if (s.EndsWith(" Uhr", StringComparison.OrdinalIgnoreCase)) s = s[..^4].Trim();
        return TimeSpan.TryParseExact(s, TimeFormats, CultureInfo.InvariantCulture, out time)
               && time >= TimeSpan.Zero && time < TimeSpan.FromDays(1);
    }

    /// <summary>Montag-zuerst sortierte, abgekürzte Wochentagsnamen.</summary>
    public static string[] ShortDayNamesMondayFirst()
    {
        var names = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames;
        return Enumerable.Range(1, 7).Select(i => names[i % 7]).ToArray();
    }
}
