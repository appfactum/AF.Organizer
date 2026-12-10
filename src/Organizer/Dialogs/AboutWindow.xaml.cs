using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>
/// Info-Fenster ("Über Organizer"): links die Grafik, rechts ein Lauftext, der langsam von unten
/// nach oben läuft und danach von vorn beginnt. Mauszeiger über dem Text hält ihn an.
/// </summary>
public partial class AboutWindow : Window
{
    /// <summary>Geschwindigkeit des Lauftexts in geräteunabhängigen Pixeln pro Sekunde.</summary>
    const double PixelsPerSecond = 28;

    Storyboard? _scroll;

    public AboutWindow()
    {
        InitializeComponent();

        // Seitengrafik mit eingebrannten Bereichsnamen: englische Fassung bei englischer Oberfläche
        if (IsEnglish)
            SideImage.ImageSource = new BitmapImage(new Uri("pack://application:,,,/Assets/about-side-en.png"));

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = $"Version {version?.ToString(3) ?? "1.2.0"}  ·  {(Environment.Is64BitProcess ? "64 Bit" : "32 Bit")}";
        var file = AppServices.Db?.FilePath;
        CopyrightText.Text = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright
                             ?? "© 2026 Heiko Müller, Softwareentwicklung";
        CopyrightText.ToolTip = file == null ? null : F("Geöffnete Datei: {0}", file);
    }

    /// <summary>Öffnet das Info-Fenster über dem angegebenen Fenster.</summary>
    public static void ShowFor(Window owner)
    {
        var about = new AboutWindow();
        if (owner.IsVisible) about.Owner = owner;
        else about.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        about.ShowDialog();
    }

    void ScrollHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // Text auf Viewportbreite umbrechen; bei Größenänderung Lauf neu starten
        ScrollContent.Width = e.NewSize.Width;
        if (IsLoaded) Dispatcher.Post(StartScrolling, System.Windows.Threading.DispatcherPriority.Loaded);
    }

    void Window_ContentRendered(object? sender, EventArgs e) => StartScrolling();

    void StartScrolling()
    {
        _scroll?.Stop(this);
        ScrollContent.UpdateLayout();

        double viewport = ScrollHost.ActualHeight;
        double content = ScrollContent.ActualHeight;
        if (viewport <= 0 || content <= 0) return;

        // Startet unterhalb des sichtbaren Bereichs und läuft, bis der Text oben herausgerollt ist
        var animation = new DoubleAnimation(viewport, -content,
            TimeSpan.FromSeconds((viewport + content) / PixelsPerSecond))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        Storyboard.SetTarget(animation, ScrollContent);
        Storyboard.SetTargetProperty(animation,
            new PropertyPath("(UIElement.RenderTransform).(TranslateTransform.Y)"));

        _scroll = new Storyboard();
        _scroll.Children.Add(animation);
        _scroll.Begin(this, isControllable: true);
    }

    void ScrollHost_MouseEnter(object sender, MouseEventArgs e) => _scroll?.Pause(this);
    void ScrollHost_MouseLeave(object sender, MouseEventArgs e) => _scroll?.Resume(this);

    void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Escape or Key.Enter) Close();
    }

    /// <summary>Rahmenloses Fenster an beliebiger Stelle verschieben.</summary>
    void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed && Ui.FindAncestor<ButtonBase>(e.OriginalSource as DependencyObject) == null)
        {
            try { DragMove(); } catch (InvalidOperationException) { /* Maus bereits losgelassen */ }
        }
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        _scroll?.Stop(this);
        base.OnClosed(e);
    }
}
