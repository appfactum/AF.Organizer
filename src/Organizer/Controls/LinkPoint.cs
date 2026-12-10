using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Controls;

/// <summary>
/// Verknüpfungspunkt eines Eintrags (Kettensymbol, bei vorhandenen Verknüpfungen mit Anzahl).
/// <list type="bullet">
/// <item>Klick: Popup mit den verknüpften Einträgen.</item>
/// <item>Klicken, halten und ziehen: auf den Verknüpfungspunkt eines anderen Eintrags fallen lassen,
/// um beide zu verknüpfen. Unterwegs wechseln Register/Eselsohren beim Verweilen, Listen scrollen am Rand.</item>
/// </list>
/// </summary>
public class LinkPoint : Border
{
    public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
        nameof(Target), typeof(LinkRef?), typeof(LinkPoint),
        new PropertyMetadata(null, (d, _) => ((LinkPoint)d).UpdateVisual()));

    /// <summary>Der Eintrag, zu dem dieser Verknüpfungspunkt gehört.</summary>
    public LinkRef? Target
    {
        get => (LinkRef?)GetValue(TargetProperty);
        set => SetValue(TargetProperty, value);
    }

    readonly TextBlock _icon;
    readonly TextBlock _count;
    Point _pressPoint;
    bool _pressed;

    public LinkPoint()
    {
        Cursor = Cursors.Hand;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(1);
        BorderBrush = Brushes.Transparent;
        CornerRadius = new CornerRadius(8);
        Padding = new Thickness(3, 0, 3, 0);
        Margin = new Thickness(4, 0, 0, 0);
        MinWidth = 20;
        VerticalAlignment = VerticalAlignment.Center;
        AllowDrop = true;
        Focusable = false;

        _icon = new TextBlock
        {
            Text = "",
            FontFamily = Ui.IconFont,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center
        };
        _count = new TextBlock
        {
            FontSize = 10.5,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(2, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        panel.Children.Add(_icon);
        panel.Children.Add(_count);
        Child = panel;

        UpdateVisual();
    }

    /// <summary>Aktualisiert Symbol und Anzahl (z. B. nach dem Anlegen einer Verknüpfung).</summary>
    public void UpdateVisual()
    {
        if (Target is not LinkRef target || target.Id == 0)
        {
            Visibility = Visibility.Collapsed;
            return;
        }
        Visibility = Visibility.Visible;

        int count = LinkService.CountFor(target);
        _count.Text = count > 0 ? count.ToString() : "";
        if (count > 0)
        {
            _icon.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");
            _count.SetResourceReference(TextBlock.ForegroundProperty, "SectionAccentBrush");
            _icon.Opacity = 1;
            ToolTip = new SuperTip(F("Verknüpfungen ({0})", count),
                T("Klicken zeigt die verknüpften Einträge; ein Klick auf einen davon springt dorthin."),
                T("Mit gedrückter Maustaste auf den Verknüpfungspunkt eines anderen Eintrags ziehen, um weitere Verknüpfungen anzulegen."));
        }
        else
        {
            _icon.Foreground = Palette.InkSoft;
            _icon.Opacity = 0.55;
            ToolTip = new SuperTip(T("Verknüpfungspunkt"),
                T("Verbindet diesen Eintrag mit anderen – z. B. einen Termin mit einer Adresse oder eine Notiz mit einer Aufgabe."),
                T("Symbol mit gedrückter Maustaste auf den Verknüpfungspunkt eines anderen Eintrags ziehen. Unterwegs auf Registern oder Eselsohren verweilen, um umzublättern."));
        }
    }

    // ------------------------------------------------------------ Ziehen / Klicken

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        if (Target is null) return;
        _pressed = true;
        _pressPoint = e.GetPosition(this);
        CaptureMouse();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!_pressed || Target is not LinkRef target) return;
        var p = e.GetPosition(this);
        if (Math.Abs(p.X - _pressPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(p.Y - _pressPoint.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        _pressed = false;
        ReleaseMouseCapture();
        e.Handled = true;
        LinkService.BeginDrag(this, target);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!_pressed) return;
        _pressed = false;
        ReleaseMouseCapture();
        e.Handled = true;
        if (Target is LinkRef target) LinkPopup.Show(this, target);
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        _pressed = false;
    }

    // ------------------------------------------------------------ Ablegen

    bool TryGetSource(DragEventArgs e, out LinkRef source)
    {
        source = default;
        if (Target is not LinkRef target || !e.Data.GetDataPresent(typeof(LinkRef))) return false;
        if (e.Data.GetData(typeof(LinkRef)) is not LinkRef s || s == target) return false;
        source = s;
        return true;
    }

    void SetHighlight(bool on)
    {
        if (on)
        {
            SetResourceReference(BackgroundProperty, "SectionTintBrush");
            SetResourceReference(BorderBrushProperty, "SectionAccentBrush");
        }
        else
        {
            Background = Brushes.Transparent;
            BorderBrush = Brushes.Transparent;
        }
    }

    protected override void OnDragEnter(DragEventArgs e) => HandleDragOver(e);
    protected override void OnDragOver(DragEventArgs e) => HandleDragOver(e);

    void HandleDragOver(DragEventArgs e)
    {
        // Andere Drag-Vorgänge (z. B. Termin verschieben) an die übergeordneten Elemente weitergeben
        if (!e.Data.GetDataPresent(typeof(LinkRef))) return;

        bool ok = TryGetSource(e, out _);
        e.Effects = ok ? DragDropEffects.Link : DragDropEffects.None;
        SetHighlight(ok);
        e.Handled = true;
    }

    protected override void OnDragLeave(DragEventArgs e)
    {
        SetHighlight(false);
        base.OnDragLeave(e);
    }

    protected override void OnDrop(DragEventArgs e)
    {
        SetHighlight(false);
        if (!e.Data.GetDataPresent(typeof(LinkRef))) return;
        e.Handled = true;
        if (TryGetSource(e, out var source) && Target is LinkRef target)
        {
            e.Effects = DragDropEffects.Link;
            Dispatcher.Post(() => LinkService.Link(source, target));
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }
}
