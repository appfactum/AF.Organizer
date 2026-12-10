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

    public static readonly DependencyProperty TitleBarRightContentProperty =
        DependencyProperty.RegisterAttached("TitleBarRightContent", typeof(object), typeof(WindowChromeEx),
            new FrameworkPropertyMetadata(null));

    public static object? GetTitleBarRightContent(DependencyObject d) => d.GetValue(TitleBarRightContentProperty);
    public static void SetTitleBarRightContent(DependencyObject d, object? value) => d.SetValue(TitleBarRightContentProperty, value);
}
