using System.Windows;

namespace Organizer.Controls;

/// <summary>
/// Angefügte Eigenschaften für den eigenen Fensterrahmen (Style "ChromeWindow" in Themes/Chrome.xaml):
/// zusätzlicher Inhalt in der Titelleiste – links neben dem Titel (z. B. das Hauptmenü) und rechts
/// vor den Systemschaltflächen (z. B. das Info-Symbol). Elemente darin bleiben anklickbar,
/// der Rest der Titelleiste verschiebt das Fenster.
/// </summary>
public static class WindowChromeEx
{
    public static readonly DependencyProperty TitleBarContentProperty =
        DependencyProperty.RegisterAttached("TitleBarContent", typeof(object), typeof(WindowChromeEx),
            new FrameworkPropertyMetadata(null));

    public static object? GetTitleBarContent(DependencyObject d) => d.GetValue(TitleBarContentProperty);
    public static void SetTitleBarContent(DependencyObject d, object? value) => d.SetValue(TitleBarContentProperty, value);

    /// <summary>Zeigt in der Titelleiste den Sprachschalter (Deutsch/Englisch) direkt vor den Systemschaltflächen.</summary>
    public static readonly DependencyProperty ShowLanguageSwitchProperty =
        DependencyProperty.RegisterAttached("ShowLanguageSwitch", typeof(bool), typeof(WindowChromeEx),
            new FrameworkPropertyMetadata(false));

    public static bool GetShowLanguageSwitch(DependencyObject d) => (bool)d.GetValue(ShowLanguageSwitchProperty);
    public static void SetShowLanguageSwitch(DependencyObject d, bool value) => d.SetValue(ShowLanguageSwitchProperty, value);

    /// <summary>Befehl des Sprachschalters (schaltet zwischen Deutsch und Englisch um).</summary>
    public static readonly System.Windows.Input.RoutedUICommand ToggleLanguage =
        new("Sprache umschalten", nameof(ToggleLanguage), typeof(WindowChromeEx));

    public static readonly DependencyProperty TitleBarRightContentProperty =
        DependencyProperty.RegisterAttached("TitleBarRightContent", typeof(object), typeof(WindowChromeEx),
            new FrameworkPropertyMetadata(null));

    public static object? GetTitleBarRightContent(DependencyObject d) => d.GetValue(TitleBarRightContentProperty);
    public static void SetTitleBarRightContent(DependencyObject d, object? value) => d.SetValue(TitleBarRightContentProperty, value);
}
