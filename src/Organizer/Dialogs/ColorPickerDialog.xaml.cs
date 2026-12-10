using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Organizer.Controls;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>Auswahl einer eigenen Farbe für Planer-Zeiträume (Palette, zuletzt verwendet, RGB, Hex).</summary>
public partial class ColorPickerDialog : Window
{
    static readonly int[] Hues = [0, 25, 45, 60, 95, 140, 175, 200, 225, 265, 315];

    readonly List<Border> _swatches = new();
    bool _updating;
    Color _color;

    /// <summary>Gewählte Farbe als "#RRGGBB".</summary>
    public string SelectedColor => $"#{_color.R:X2}{_color.G:X2}{_color.B:X2}";

    public ColorPickerDialog(string? initialColor, string previewTitle, IEnumerable<string>? recentColors = null)
    {
        InitializeComponent();
        PreviewText.Text = string.IsNullOrWhiteSpace(previewTitle) ? T("Vorschau") : previewTitle;

        // Palette: 11 Farbtöne in 4 Helligkeitsstufen + Graustufen
        foreach (var (s, l) in new[] { (0.70, 0.84), (0.62, 0.72), (0.55, 0.58), (0.55, 0.42) })
            foreach (var h in Hues)
                PaletteGrid.Children.Add(CreateSwatch(FromHsl(h, s, l), 30));
        foreach (var l in new[] { 0.97, 0.90, 0.82, 0.74, 0.66, 0.58, 0.50, 0.42, 0.34, 0.26, 0.18 })
            PaletteGrid.Children.Add(CreateSwatch(FromHsl(0, 0, l), 30));

        var recent = (recentColors ?? Enumerable.Empty<string>())
            .Select(PlannerKeys.NormalizeColor).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(16).ToList();
        foreach (var hex in recent)
            RecentPanel.Children.Add(CreateSwatch((Color)ColorConverter.ConvertFromString(hex), 26));
        RecentSection.Visibility = recent.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var start = PlannerKeys.NormalizeColor(initialColor) ?? PlannerKeys.DefaultCustomColor;
        SetColor((Color)ColorConverter.ConvertFromString(start), updateHex: true);

        Loaded += (_, _) => HexBox.Focus();
    }

    Border CreateSwatch(Color color, double size)
    {
        var hex = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        var swatch = new Border
        {
            Width = size, Height = size * 0.72, Margin = new Thickness(1.5),
            Background = new SolidColorBrush(color), CornerRadius = new CornerRadius(3),
            BorderBrush = Palette.Rule, BorderThickness = new Thickness(1),
            Cursor = Cursors.Hand, Tag = color,
            ToolTip = new SuperTip(hex, T("Klicken übernimmt diese Farbe, Doppelklick übernimmt sie und schließt den Dialog."))
        };
        swatch.MouseLeftButtonDown += (_, e) =>
        {
            SetColor(color, updateHex: true);
            if (e.ClickCount == 2) DialogResult = true;
            e.Handled = true;
        };
        _swatches.Add(swatch);
        return swatch;
    }

    void SetColor(Color color, bool updateHex)
    {
        _color = color;
        _updating = true;
        RedSlider.Value = color.R;
        GreenSlider.Value = color.G;
        BlueSlider.Value = color.B;
        if (updateHex)
        {
            HexBox.Text = SelectedColor;
            HexBox.CaretIndex = HexBox.Text.Length;
        }
        _updating = false;

        var brush = new SolidColorBrush(color);
        brush.Freeze();
        PreviewBar.Background = brush;
        PreviewText.Foreground = Palette.TextOn(brush);

        foreach (var swatch in _swatches)
        {
            bool selected = swatch.Tag is Color c && c == color;
            swatch.BorderBrush = selected ? Palette.Ink : Palette.Rule;
            swatch.BorderThickness = new Thickness(selected ? 2 : 1);
        }
    }

    void Channel_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_updating || RedSlider == null || GreenSlider == null || BlueSlider == null) return;
        SetColor(Color.FromRgb((byte)RedSlider.Value, (byte)GreenSlider.Value, (byte)BlueSlider.Value), updateHex: true);
    }

    void HexBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_updating) return;
        if (PlannerKeys.NormalizeColor(HexBox.Text) is string hex)
            SetColor((Color)ColorConverter.ConvertFromString(hex), updateHex: false);
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (PlannerKeys.NormalizeColor(HexBox.Text) is null)
        {
            Ui.Warn(this, T("Der Farbwert ist ungültig. Beispiel: #7FB3D5"));
            HexBox.Focus();
            return;
        }
        DialogResult = true;
    }

    /// <summary>HSL (Farbton 0–360, Sättigung/Helligkeit 0–1) nach RGB.</summary>
    static Color FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        double m = l - c / 2;
        var (r, g, b) = (h % 360) switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x)
        };
        static byte B(double v) => (byte)Math.Round(Math.Clamp(v, 0, 1) * 255);
        return Color.FromRgb(B(r + m), B(g + m), B(b + m));
    }
}
