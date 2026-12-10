using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Microsoft.Win32;

namespace Organizer.Services;

/// <summary>
/// Steuert den eigenen Fensterrahmen (Style "ChromeWindow" in Themes/Chrome.xaml):
/// <list type="bullet">
/// <item>Farbpalette des Rahmens passend zum hellen bzw. dunklen App-Modus von Windows
///       (Einstellungen › Personalisierung › Farben) – wechselt live, während Organizer läuft.</item>
/// <item>Befehle der Systemschaltflächen (Minimieren, Maximieren, Wiederherstellen, Schließen, Systemmenü).</item>
/// <item>Ausgleich beim Maximieren (Windows legt maximierte Fenster um die Rahmenbreite über den Bildschirmrand).</item>
/// <item>Windows 11: abgerundete Ecken und Rahmenfarbe passend zur Palette.</item>
/// </list>
/// Der Inhalt der Fenster (Ringbuch-Design) bleibt bewusst unverändert.
/// </summary>
public static class WindowTheme
{
    const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;          // ab Windows 10 20H1 / Windows 11
    const int DWMWA_USE_IMMERSIVE_DARK_MODE_OLD = 19;      // Windows 10 1809–1909
    const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;         // Windows 11
    const int DWMWA_BORDER_COLOR = 34;                     // Windows 11
    const int DWMWCP_ROUND = 2;
    const int WM_SETTINGCHANGE = 0x001A;

    const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    [DllImport("dwmapi.dll", PreserveSig = true)]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>Paletten: Schlüssel aus Themes/Chrome.xaml → Farbe (hell, dunkel).</summary>
    static readonly (string Key, Color Light, Color Dark)[] Palette =
    {
        ("ChromeBackgroundBrush",         C("#EDE6D6"), C("#1E2534")),
        ("ChromeForegroundBrush",         C("#2C2A26"), C("#F3E9D2")),
        ("ChromeInactiveForegroundBrush", C("#9A9282"), C("#7D8494")),
        ("ChromeBorderBrush",             C("#B8AD95"), C("#0B101A")),
        ("ChromeHoverBrush",              C("#1A000000"), C("#1FFFFFFF")),
        ("ChromePressedBrush",            C("#30000000"), C("#33FFFFFF")),
        ("ChromeAccentBrush",             C("#3E76B0"), C("#7FB0E3")),
    };

    static bool _initialized;
    static bool? _dark;
    static readonly HashSet<IntPtr> Hooked = new();

    /// <summary>Einmal beim Programmstart aufrufen, bevor das erste Fenster geöffnet wird.</summary>
    public static void Initialize()
    {
        if (_initialized) return;
        _initialized = true;

        ApplyPalette();

        // Befehle der Titelleisten-Schaltflächen für alle Fenster (gelten auch für abgeleitete Klassen)
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(SystemCommands.CloseWindowCommand,
            (s, _) => SystemCommands.CloseWindow((Window)s)));
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(SystemCommands.MinimizeWindowCommand,
            (s, _) => SystemCommands.MinimizeWindow((Window)s),
            (s, e) => e.CanExecute = ((Window)s).ResizeMode != ResizeMode.NoResize));
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(SystemCommands.MaximizeWindowCommand,
            (s, _) => SystemCommands.MaximizeWindow((Window)s),
            (s, e) => e.CanExecute = CanResize((Window)s)));
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(SystemCommands.RestoreWindowCommand,
            (s, _) => SystemCommands.RestoreWindow((Window)s),
            (s, e) => e.CanExecute = CanResize((Window)s)));
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(SystemCommands.ShowSystemMenuCommand,
            (s, e) => ShowSystemMenu((Window)s, e.OriginalSource as FrameworkElement)));

        // Sprachschalter in der Titelleiste
        CommandManager.RegisterClassCommandBinding(typeof(Window), new CommandBinding(Controls.WindowChromeEx.ToggleLanguage,
            (_, _) => Loc.Toggle()));

        // Jedes Fenster beim Laden erfassen (Hauptfenster und alle Dialoge)
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s, _) => { if (s is Window w) Attach(w); }));
    }

    /// <summary>true, wenn Windows für Apps den dunklen Modus eingestellt hat.</summary>
    public static bool IsSystemDark
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
                return key?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch
            {
                return false;
            }
        }
    }

    static bool CanResize(Window w) => w.ResizeMode is ResizeMode.CanResize or ResizeMode.CanResizeWithGrip;

    /// <summary>Setzt die Rahmenfarben passend zum Windows-Modus (nur bei einer Änderung).</summary>
    static void ApplyPalette()
    {
        bool dark = IsSystemDark;
        if (_dark == dark) return;
        _dark = dark;

        var resources = Application.Current.Resources;
        foreach (var (key, light, darkColor) in Palette)
        {
            var brush = new SolidColorBrush(dark ? darkColor : light);
            brush.Freeze();
            resources[key] = brush;   // überdeckt den Standard aus Chrome.xaml, DynamicResource zieht nach
        }

        foreach (Window w in Application.Current.Windows)
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd != IntPtr.Zero && w.WindowStyle != WindowStyle.None) ApplyDwm(hwnd);
        }
    }

    static void Attach(Window window)
    {
        // Fenster ohne Windows-Rahmen (Info-Fenster, Popups) zeichnen sich komplett selbst
        if (window.WindowStyle == WindowStyle.None) return;

        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero || HwndSource.FromHwnd(hwnd) is not { } source) return;

        ApplyDwm(hwnd);
        UpdateMaximizedMargin(window);

        // Nur einmal je Fenster einhängen (Loaded kann mehrfach kommen)
        if (!Hooked.Add(hwnd)) return;
        source.AddHook(WndProc);
        window.StateChanged += (_, _) => UpdateMaximizedMargin(window);
        window.Closed += (_, _) =>
        {
            source.RemoveHook(WndProc);
            Hooked.Remove(hwnd);
        };
    }

    static IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Windows meldet den Wechsel des Hell-/Dunkelmodus als WM_SETTINGCHANGE mit "ImmersiveColorSet"
        if (msg == WM_SETTINGCHANGE && lParam != IntPtr.Zero &&
            Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet")
        {
            ApplyPalette();
        }
        return IntPtr.Zero;
    }

    /// <summary>Windows-11-Feinheiten: runde Ecken, Rahmenfarbe, dunkles Systemmenü/Andock-Vorschau.</summary>
    static void ApplyDwm(IntPtr hwnd)
    {
        int dark = _dark == true ? 1 : 0;
        if (DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int)) != 0)
            DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE_OLD, ref dark, sizeof(int));

        int corner = DWMWCP_ROUND;
        DwmSetWindowAttribute(hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref corner, sizeof(int));

        if (Application.Current.Resources["ChromeBorderBrush"] is SolidColorBrush b)
        {
            int colorRef = b.Color.R | (b.Color.G << 8) | (b.Color.B << 16);   // COLORREF = 0x00BBGGRR
            DwmSetWindowAttribute(hwnd, DWMWA_BORDER_COLOR, ref colorRef, sizeof(int));
        }
    }

    /// <summary>
    /// Maximierte Fenster ragen bei eigenem Rahmen um die Breite des (unsichtbaren) Ziehrahmens über den
    /// Bildschirm hinaus – ohne Ausgleich würden Titelleiste und Ränder abgeschnitten.
    /// </summary>
    static void UpdateMaximizedMargin(Window window)
    {
        if (window.Template?.FindName("PART_Root", window) is not Border root) return;
        root.Margin = window.WindowState == WindowState.Maximized
            ? SystemParameters.WindowResizeBorderThickness
            : new Thickness(0);
    }

    static void ShowSystemMenu(Window window, FrameworkElement? anchor)
    {
        Point screen = anchor != null
            ? anchor.PointToScreen(new Point(0, anchor.ActualHeight))
            : window.PointToScreen(new Point(0, 32));
        // PointToScreen liefert Gerätepixel, ShowSystemMenu erwartet geräteunabhängige Einheiten
        var dpi = VisualTreeHelper.GetDpi(window);
        SystemCommands.ShowSystemMenu(window, new Point(screen.X / dpi.DpiScaleX, screen.Y / dpi.DpiScaleY));
    }

    static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
}
