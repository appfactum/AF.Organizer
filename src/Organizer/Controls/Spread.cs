using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Organizer.Services;

namespace Organizer.Controls;

/// <summary>
/// Aufgeschlagene Doppelseite des Ringbuchs: linke und rechte Seite mit Überschrift,
/// Ringbindung in der Mitte und Eselsohren zum Umblättern.
/// Das Aussehen steht in Themes/Organizer.xaml.
/// </summary>
[TemplatePart(Name = "PART_Prev", Type = typeof(ButtonBase))]
[TemplatePart(Name = "PART_Next", Type = typeof(ButtonBase))]
public class Spread : Control
{
    public static readonly DependencyProperty LeftContentProperty =
        DependencyProperty.Register(nameof(LeftContent), typeof(object), typeof(Spread), new PropertyMetadata(null));

    public static readonly DependencyProperty RightContentProperty =
        DependencyProperty.Register(nameof(RightContent), typeof(object), typeof(Spread), new PropertyMetadata(null));

    public static readonly DependencyProperty LeftHeaderProperty =
        DependencyProperty.Register(nameof(LeftHeader), typeof(string), typeof(Spread), new PropertyMetadata(""));

    public static readonly DependencyProperty RightHeaderProperty =
        DependencyProperty.Register(nameof(RightHeader), typeof(string), typeof(Spread), new PropertyMetadata(""));

    public static readonly DependencyProperty ShowPagingProperty =
        DependencyProperty.Register(nameof(ShowPaging), typeof(bool), typeof(Spread), new PropertyMetadata(true));

    public object? LeftContent
    {
        get => GetValue(LeftContentProperty);
        set => SetValue(LeftContentProperty, value);
    }

    public object? RightContent
    {
        get => GetValue(RightContentProperty);
        set => SetValue(RightContentProperty, value);
    }

    public string LeftHeader
    {
        get => (string)GetValue(LeftHeaderProperty);
        set => SetValue(LeftHeaderProperty, value);
    }

    public string RightHeader
    {
        get => (string)GetValue(RightHeaderProperty);
        set => SetValue(RightHeaderProperty, value);
    }

    public bool ShowPaging
    {
        get => (bool)GetValue(ShowPagingProperty);
        set => SetValue(ShowPagingProperty, value);
    }

    public event EventHandler? PreviousPage;
    public event EventHandler? NextPage;

    ButtonBase? _prev;
    ButtonBase? _next;
    FrameworkElement? _leftPage;
    FrameworkElement? _rightPage;
    Canvas? _flipLayer;
    bool _hoverAttached;
    int _flipGeneration;

    /// <summary>Dauer einer Hälfte des Umblätterns (Anheben bzw. Ablegen).</summary>
    static readonly TimeSpan HalfTurn = TimeSpan.FromMilliseconds(240);

    public override void OnApplyTemplate()
    {
        if (_prev != null) _prev.Click -= OnPrev;
        if (_next != null) _next.Click -= OnNext;

        base.OnApplyTemplate();

        _prev = GetTemplateChild("PART_Prev") as ButtonBase;
        _next = GetTemplateChild("PART_Next") as ButtonBase;
        _leftPage = GetTemplateChild("PART_LeftPage") as FrameworkElement;
        _rightPage = GetTemplateChild("PART_RightPage") as FrameworkElement;
        _flipLayer = GetTemplateChild("PART_FlipLayer") as Canvas;
        if (_prev != null) _prev.Click += OnPrev;
        if (_next != null) _next.Click += OnNext;

        // Beim Ziehen (Verknüpfen, Termin verschieben) über einem Eselsohr verweilen = umblättern
        if (!_hoverAttached)
        {
            // erste Seite nach kurzem Verweilen, danach Seite für Seite (Animation dauert ca. 0,5 s)
            if (_prev != null) DragHover.Attach(_prev, FlipBackward, 350, repeatMilliseconds: 850, cursor: Cursors.ScrollW);
            if (_next != null) DragHover.Attach(_next, FlipForward, 350, repeatMilliseconds: 850, cursor: Cursors.ScrollE);
            _hoverAttached = _prev != null || _next != null;
        }
    }

    void OnPrev(object sender, RoutedEventArgs e) => FlipBackward();
    void OnNext(object sender, RoutedEventArgs e) => FlipForward();

    /// <summary>Zurückblättern (linke Seite schlägt nach rechts um).</summary>
    public void FlipBackward() => Flip(forward: false);

    /// <summary>Weiterblättern (rechte Seite schlägt nach links um).</summary>
    public void FlipForward() => Flip(forward: true);

    // ------------------------------------------------------------ Umblätter-Animation

    bool CanAnimate()
        => SystemParameters.ClientAreaAnimation
           && IsLoaded && IsVisible
           && _leftPage is { ActualWidth: > 1, ActualHeight: > 1 }
           && _rightPage is { ActualWidth: > 1, ActualHeight: > 1 }
           && _flipLayer != null;

    /// <summary>
    /// Blättert mit Animation: Schnappschuss der alten Seiten → Inhalt wechseln (PreviousPage/NextPage)
    /// → Schnappschuss der neuen Seiten → das Blatt dreht sich um die Ringbindung.
    /// Vorwärts: alte rechte Seite klappt zur Bindung zusammen, ihre "Rückseite" (neue linke Seite)
    /// legt sich links ab. Rückwärts spiegelbildlich.
    /// </summary>
    void Flip(bool forward)
    {
        var raise = forward ? NextPage : PreviousPage;
        if (raise == null) return;

        if (!CanAnimate())
        {
            raise(this, EventArgs.Empty);
            return;
        }

        int generation = ++_flipGeneration;
        var layer = _flipLayer!;
        layer.Children.Clear();

        var leftRect = BoundsOf(_leftPage!);
        var rightRect = BoundsOf(_rightPage!);
        var oldLeft = Snapshot(_leftPage!);
        var oldRight = Snapshot(_rightPage!);

        // Inhalt wechseln und sofort neu anordnen, damit der neue Zustand fotografiert werden kann
        raise(this, EventArgs.Empty);
        UpdateLayout();
        if (!CanAnimate()) return;

        var newLeft = Snapshot(_leftPage!);
        var newRight = Snapshot(_rightPage!);

        // Die Seite, auf der das Blatt landet, zeigt bis zur Landung noch den alten Inhalt
        layer.Children.Add(MakeImage(forward ? oldLeft : oldRight, forward ? leftRect : rightRect));

        // Phase 1: altes Blatt hebt sich und klappt zur Ringbindung
        var lifting = MakeSheet(forward ? oldRight : oldLeft, forward ? rightRect : leftRect, out var shade1);
        layer.Children.Add(lifting);
        var spineOfLifting = forward ? new Point(0, 0.5) : new Point(1, 0.5);

        Animate(lifting, shade1, spineOfLifting, 1, 0, 1, 1.045, 0, 0.5,
            new QuadraticEase { EasingMode = EasingMode.EaseIn }, () =>
            {
                if (generation != _flipGeneration) return;
                layer.Children.Remove(lifting);

                // Phase 2: Rückseite (neuer Inhalt) legt sich auf der anderen Seite ab
                var landing = MakeSheet(forward ? newLeft : newRight, forward ? leftRect : rightRect, out var shade2);
                layer.Children.Add(landing);
                var spineOfLanding = forward ? new Point(1, 0.5) : new Point(0, 0.5);

                Animate(landing, shade2, spineOfLanding, 0, 1, 1.045, 1, 0.5, 0,
                    new QuadraticEase { EasingMode = EasingMode.EaseOut }, () =>
                    {
                        if (generation == _flipGeneration) layer.Children.Clear();
                    });
            });
    }

    Rect BoundsOf(FrameworkElement element)
        => element.TransformToAncestor(this).TransformBounds(new Rect(element.RenderSize));

    /// <summary>Pixelgenaues Bild eines Elements (über VisualBrush, damit der Versatz im Layout nicht stört).</summary>
    static BitmapSource Snapshot(FrameworkElement element)
    {
        var dpi = VisualTreeHelper.GetDpi(element);
        double w = element.ActualWidth, h = element.ActualHeight;
        var bitmap = new RenderTargetBitmap(
            Math.Max(1, (int)Math.Ceiling(w * dpi.DpiScaleX)),
            Math.Max(1, (int)Math.Ceiling(h * dpi.DpiScaleY)),
            dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var brush = new VisualBrush(element)
            {
                Viewbox = new Rect(0, 0, w, h),
                ViewboxUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.Fill
            };
            context.DrawRectangle(brush, null, new Rect(0, 0, w, h));
        }
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    static Image MakeImage(ImageSource source, Rect rect)
    {
        var image = new Image { Source = source, Width = rect.Width, Height = rect.Height, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Canvas.SetLeft(image, rect.X);
        Canvas.SetTop(image, rect.Y);
        return image;
    }

    /// <summary>Ein Blatt: Seitenbild + Schattierung, mit Schlagschatten.</summary>
    static Grid MakeSheet(ImageSource source, Rect rect, out Rectangle shade)
    {
        var sheet = new Grid
        {
            Width = rect.Width,
            Height = rect.Height,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.45 }
        };
        var image = new Image { Source = source, Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        sheet.Children.Add(image);

        // Je steiler das Blatt steht, desto dunkler wirkt es
        shade = new Rectangle { Fill = Brushes.Black, Opacity = 0, IsHitTestVisible = false, RadiusX = 7, RadiusY = 7 };
        sheet.Children.Add(shade);

        Canvas.SetLeft(sheet, rect.X);
        Canvas.SetTop(sheet, rect.Y);
        return sheet;
    }

    /// <summary>Dreht ein Blatt um die Ringbindung: Breite (ScaleX), leichte Wölbung (ScaleY) und Schattierung.</summary>
    static void Animate(FrameworkElement sheet, Rectangle shade, Point spine,
                        double fromX, double toX, double fromY, double toY,
                        double fromShade, double toShade, IEasingFunction easing, Action completed)
    {
        var scale = new ScaleTransform(fromX, fromY);
        sheet.RenderTransformOrigin = spine;
        sheet.RenderTransform = scale;

        var widthAnimation = new DoubleAnimation(fromX, toX, HalfTurn) { EasingFunction = easing };
        widthAnimation.Completed += (_, _) => completed();
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, widthAnimation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(fromY, toY, HalfTurn) { EasingFunction = easing });
        shade.BeginAnimation(OpacityProperty, new DoubleAnimation(fromShade, toShade, HalfTurn) { EasingFunction = easing });
    }
}
