using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Organizer.Controls;
using Organizer.Data;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Beschreibung eines verknüpften Eintrags für die Anzeige im Popup.</summary>
public sealed record LinkInfo(LinkRef Ref, string Title, string Detail)
{
    public SectionInfo Section => SectionCatalog.Get(Ref.Kind);
}

/// <summary>
/// Verknüpfungen zwischen Einträgen (wie im Lotus Organizer): Anzahl je Eintrag,
/// Anlegen/Lösen, Beschreibung der Gegenstellen und Navigation dorthin.
/// </summary>
public static class LinkService
{
    static Dictionary<LinkRef, int>? _counts;

    /// <summary>Verknüpfung angelegt/gelöst (Parameter: Statusmeldung).</summary>
    public static event Action<string>? Changed;

    /// <summary>Der Benutzer möchte zu einem Eintrag springen.</summary>
    public static event Action<LinkRef>? NavigateRequested;

    static LinkService()
    {
        OrganizerRepository.LinksChanged += Invalidate;
    }

    public static void Invalidate() => _counts = null;

    public static int CountFor(LinkRef item)
    {
        if (_counts == null)
        {
            var counts = new Dictionary<LinkRef, int>();
            try
            {
                foreach (var (a, b) in AppServices.Repo.GetAllLinks())
                {
                    counts[a] = counts.GetValueOrDefault(a) + 1;
                    counts[b] = counts.GetValueOrDefault(b) + 1;
                }
            }
            catch
            {
                // Datenbank (noch) nicht verfügbar
            }
            _counts = counts;
        }
        return _counts.GetValueOrDefault(item);
    }

    /// <summary>Startet das Ziehen eines Verknüpfungspunkts.</summary>
    public static void BeginDrag(DependencyObject source, LinkRef item)
        => DragSession.Run(source, typeof(LinkRef), item, DragDropEffects.Link);

    public static void Link(LinkRef first, LinkRef second)
    {
        if (first == second) return;
        var a = Describe(first);
        var b = Describe(second);
        if (a == null || b == null) return;

        bool added = AppServices.Repo.AddLink(first, second);
        Changed?.Invoke(added
            ? F("Verknüpft: „{0}“ ({1}) ↔ „{2}“ ({3})", a.Title, a.Section.Title, b.Title, b.Section.Title)
            : F("„{0}“ und „{1}“ sind bereits verknüpft.", a.Title, b.Title));
    }

    public static void Unlink(LinkRef first, LinkRef second)
    {
        AppServices.Repo.RemoveLink(first, second);
        var a = Describe(first);
        var b = Describe(second);
        Changed?.Invoke(F("Verknüpfung gelöst: „{0}“ ↔ „{1}“", a?.Title, b?.Title));
    }

    /// <summary>Alle mit dem Eintrag verknüpften Elemente (verwaiste Verknüpfungen werden entfernt).</summary>
    public static List<LinkInfo> GetLinked(LinkRef item)
    {
        var result = new List<LinkInfo>();
        foreach (var other in AppServices.Repo.GetLinksOf(item))
        {
            var info = Describe(other);
            if (info != null) result.Add(info);
            else AppServices.Repo.RemoveLink(item, other);
        }
        return result;
    }

    public static void Navigate(LinkRef item) => NavigateRequested?.Invoke(item);

    /// <summary>Titel und Kurzbeschreibung eines Eintrags; null, wenn er nicht (mehr) existiert.</summary>
    public static LinkInfo? Describe(LinkRef item)
    {
        var repo = AppServices.Repo;
        switch (item.Kind)
        {
            case SectionKind.Calendar:
            {
                var a = repo.GetAppointment(item.Id);
                if (a == null) return null;
                var when = a.AllDay ? F("{0:ddd dd.MM.yyyy}, ganztägig", a.Start) : F("{0:ddd dd.MM.yyyy, HH:mm} Uhr", a.Start);
                if (a.IsRecurring) when += T(" · Serie");
                return new LinkInfo(item, a.Title, when);
            }
            case SectionKind.Todo:
            {
                var t = repo.GetTodo(item.Id);
                if (t == null) return null;
                var detail = t.DueDate is DateTime due ? F("fällig {0:dd.MM.yyyy}", due) : T("ohne Fälligkeit");
                if (t.Completed) detail += T(" · erledigt");
                return new LinkInfo(item, t.Title, detail);
            }
            case SectionKind.Contacts:
            {
                var c = repo.GetContact(item.Id);
                if (c == null) return null;
                var detail = new[] { c.CompanyLine, c.PrimaryPhone, c.City }.FirstOrDefault(s => !string.IsNullOrWhiteSpace(s)) ?? T("Adresse");
                return new LinkInfo(item, c.DisplayName, detail);
            }
            case SectionKind.Planner:
            {
                var e = repo.GetPlannerEvent(item.Id);
                if (e == null) return null;
                return new LinkInfo(item, e.Title, F("{0:dd.MM.} – {1:dd.MM.yyyy} · {2}", e.StartDate, e.EndDate, Loc.Display(e.Kind)));
            }
            case SectionKind.Notepad:
            {
                var n = repo.GetNote(item.Id);
                if (n == null) return null;
                return new LinkInfo(item, n.DisplayTitle,
                    n.Modified == DateTime.MinValue ? T("Notizbuch") : F("Notizbuch · geändert {0:dd.MM.yyyy}", n.Modified));
            }
            case SectionKind.Anniversary:
            {
                var a = repo.GetAnniversary(item.Id);
                if (a == null) return null;
                return new LinkInfo(item, a.Title,
                    (Loc.IsEnglish ? $"{a.Day:00}/{a.Month:00}" + (a.Year is int y1 ? "/" + y1 : "")
                                   : $"{a.Day:00}.{a.Month:00}." + (a.Year is int y2 ? y2.ToString() : "")) +
                    (string.IsNullOrWhiteSpace(a.Category) ? "" : " · " + Loc.Display(a.Category)));
            }
            default:
                return null;
        }
    }
}

/// <summary>
/// Gemeinsame Drag-&amp;-Drop-Sitzung (Verknüpfen und Verschieben im Kalender).
/// Während einer Sitzung blättern Eselsohren/Register beim Verweilen und Listen scrollen am Rand.
/// </summary>
public static class DragSession
{
    public static bool IsActive { get; private set; }
    public static event Action? Ended;

    public static DragDropEffects Run(DependencyObject source, Type format, object data, DragDropEffects allowed)
    {
        // Über Registern und Eselsohren einen passenden Mauszeiger zeigen (statt des Standard-Drag-Zeigers)
        GiveFeedbackEventHandler feedback = (_, e) =>
        {
            if (DragHover.CurrentCursor is Cursor cursor)
            {
                e.UseDefaultCursors = false;
                Mouse.SetCursor(cursor);
                e.Handled = true;
            }
        };
        var element = source as UIElement;
        if (element != null) element.GiveFeedback += feedback;

        IsActive = true;
        try
        {
            return DragDrop.DoDragDrop(source, new DataObject(format, data), allowed);
        }
        finally
        {
            IsActive = false;
            if (element != null) element.GiveFeedback -= feedback;
            Ended?.Invoke();
        }
    }
}

/// <summary>
/// Löst eine Aktion aus, wenn beim Ziehen kurz über einem Element verweilt wird
/// (Register wechseln, Eselsohr umblättern, Buchstabe aufschlagen).
/// Das Element meldet dabei "Ablegen möglich", wird über <see cref="IsDragOverProperty"/> hervorgehoben
/// und zeigt einen eigenen Mauszeiger.
/// </summary>
public static class DragHover
{
    /// <summary>true, solange beim Ziehen über dem Element verweilt wird (für Hervorhebung im Stil).</summary>
    public static readonly DependencyProperty IsDragOverProperty = DependencyProperty.RegisterAttached(
        "IsDragOver", typeof(bool), typeof(DragHover), new PropertyMetadata(false));

    public static bool GetIsDragOver(DependencyObject d) => (bool)d.GetValue(IsDragOverProperty);
    public static void SetIsDragOver(DependencyObject d, bool value) => d.SetValue(IsDragOverProperty, value);

    static UIElement? _active;
    static Cursor? _activeCursor;
    static long _lastOver;

    /// <summary>
    /// Mauszeiger für das Element, über dem gerade gezogen wird – oder null.
    /// Nur gültig, solange das Element noch DragOver-Meldungen bekommt (OLE sendet sie laufend).
    /// </summary>
    internal static Cursor? CurrentCursor
        => _active != null && Environment.TickCount64 - _lastOver < 250 ? _activeCursor : null;

    /// <param name="delayMilliseconds">Verweildauer bis zur ersten Auslösung.</param>
    /// <param name="repeatMilliseconds">&gt; 0: danach wiederholt auslösen (z. B. weiterblättern).</param>
    /// <param name="cursor">Mauszeiger über dem Element (Standard: Zeigehand).</param>
    public static void Attach(FrameworkElement element, Action action, int delayMilliseconds = 300,
                              int repeatMilliseconds = 0, Cursor? cursor = null)
    {
        element.AllowDrop = true;
        var timer = new DispatcherTimer(DispatcherPriority.Input);
        bool fired = false;

        void Deactivate()
        {
            timer.Stop();
            fired = false;
            SetIsDragOver(element, false);
            if (ReferenceEquals(_active, element))
            {
                _active = null;
                _activeCursor = null;
            }
        }

        void Activate()
        {
            _active = element;
            _activeCursor = cursor ?? Cursors.Hand;
            _lastOver = Environment.TickCount64;
            SetIsDragOver(element, true);
            if (timer.IsEnabled || fired) return; // läuft bereits bzw. schon ausgelöst (ohne Wiederholung)
            timer.Interval = TimeSpan.FromMilliseconds(delayMilliseconds);
            timer.Start();
        }

        timer.Tick += (_, _) =>
        {
            if (!DragSession.IsActive || !element.IsVisible || PresentationSource.FromVisual(element) == null)
            {
                Deactivate();
                return;
            }
            if (repeatMilliseconds > 0)
            {
                timer.Interval = TimeSpan.FromMilliseconds(repeatMilliseconds);
            }
            else
            {
                timer.Stop();
                fired = true;
            }
            action();
        };

        // Wechsel zwischen Kindelementen (Symbol, Beschriftung) lösen DragLeave/DragEnter aus –
        // nur wirklich verlassen, wenn die Maus außerhalb des Elements ist.
        bool IsInside(DragEventArgs e)
        {
            var p = e.GetPosition(element);
            return p.X >= 0 && p.Y >= 0 && p.X < element.RenderSize.Width && p.Y < element.RenderSize.Height;
        }

        void Over(object sender, DragEventArgs e)
        {
            if (!DragSession.IsActive)
            {
                e.Effects = DragDropEffects.None;
                e.Handled = true;
                return;
            }
            Activate();
            e.Effects = EffectFor(e);
            e.Handled = true;
        }

        element.DragEnter += Over;
        element.DragOver += Over;
        element.DragLeave += (_, e) =>
        {
            if (!IsInside(e)) Deactivate();
        };
        element.Drop += (_, e) =>
        {
            Deactivate();
            e.Handled = true; // Loslassen auf Register/Eselsohr bricht nur das Ziehen ab
        };
        element.IsVisibleChanged += (_, _) =>
        {
            if (!element.IsVisible) Deactivate();
        };

        // Ende der Ziehaktion (auch Abbruch mit Esc) setzt die Hervorhebung zurück.
        // An-/Abmelden über Loaded/Unloaded: Register werden bei jedem Bereichswechsel neu erzeugt.
        Action ended = Deactivate;
        element.Loaded += (_, _) =>
        {
            DragSession.Ended -= ended;
            DragSession.Ended += ended;
        };
        element.Unloaded += (_, _) =>
        {
            DragSession.Ended -= ended;
            Deactivate();
        };
        if (element.IsLoaded) DragSession.Ended += ended;
    }

    /// <summary>Der Effekt der laufenden Ziehaktion (Verknüpfen/Verschieben) statt "nicht möglich".</summary>
    static DragDropEffects EffectFor(DragEventArgs e)
    {
        foreach (var effect in new[] { DragDropEffects.Link, DragDropEffects.Move, DragDropEffects.Copy })
            if (e.AllowedEffects.HasFlag(effect)) return effect;
        return DragDropEffects.None;
    }
}

/// <summary>Scrollt Listen automatisch, wenn beim Ziehen der obere oder untere Rand erreicht wird.</summary>
public static class AutoScroll
{
    const double Zone = 22;
    static readonly DispatcherTimer Timer = new() { Interval = TimeSpan.FromMilliseconds(70) };
    static ScrollViewer? _target;
    static int _direction;

    static AutoScroll()
    {
        Timer.Tick += (_, _) => Tick();
        DragSession.Ended += Stop;
    }

    public static void Update(DragEventArgs e)
    {
        var viewer = Ui.FindAncestor<ScrollViewer>(e.OriginalSource as DependencyObject);
        while (viewer != null && viewer.ScrollableHeight <= 0)
            viewer = Ui.FindAncestor<ScrollViewer>(VisualTreeHelper.GetParent(viewer));
        if (viewer == null)
        {
            _direction = 0;
            return;
        }

        var y = e.GetPosition(viewer).Y;
        _direction = y < Zone ? -1 : y > viewer.ActualHeight - Zone ? 1 : 0;
        _target = viewer;
        if (_direction != 0 && !Timer.IsEnabled) Timer.Start();
    }

    static void Tick()
    {
        if (!DragSession.IsActive || _target == null || _direction == 0)
        {
            Stop();
            return;
        }
        if (_direction < 0) _target.LineUp();
        else _target.LineDown();
    }

    public static void Stop()
    {
        Timer.Stop();
        _target = null;
        _direction = 0;
    }
}

/// <summary>Kleines Popup mit der Liste der verknüpften Einträge.</summary>
public static class LinkPopup
{
    public static void Show(FrameworkElement anchor, LinkRef item)
    {
        var self = LinkService.Describe(item);
        var linked = LinkService.GetLinked(item);

        var popup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Bottom,
            StaysOpen = false,
            AllowsTransparency = true,
            PopupAnimation = PopupAnimation.Fade
        };

        var panel = new StackPanel();
        panel.Children.Add(new TextBlock
        {
            Text = linked.Count == 0 ? T("Keine Verknüpfungen") : F("Verknüpft mit ({0})", linked.Count),
            FontWeight = FontWeights.SemiBold, Foreground = Palette.Ink, Margin = new Thickness(4, 0, 4, 2)
        });
        if (self != null)
            panel.Children.Add(new TextBlock
            {
                Text = self.Title, Foreground = Palette.InkSoft, FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(4, 0, 4, 6)
            });
        panel.Children.Add(new Rectangle { Height = 1, Fill = Palette.Rule, Margin = new Thickness(0, 0, 0, 4) });

        if (linked.Count == 0)
        {
            panel.Children.Add(new TextBlock
            {
                Text = T("Ziehen Sie das Verknüpfungssymbol mit gedrückter Maustaste auf den Verknüpfungspunkt eines anderen Eintrags. Beim Verweilen auf Registern oder Eselsohren wird umgeblättert."),
                TextWrapping = TextWrapping.Wrap, Foreground = Palette.InkSoft, FontSize = 11.5,
                Margin = new Thickness(4, 2, 4, 2)
            });
        }

        foreach (var info in linked)
        {
            var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };

            var remove = new Button
            {
                Content = "", FontFamily = Ui.IconFont, FontSize = 10,
                Style = (Style)Application.Current.FindResource("LinkRowButton"),
                ToolTip = new SuperTip(T("Verknüpfung lösen"), T("Entfernt nur die Verknüpfung – beide Einträge bleiben erhalten.")), Padding = new Thickness(6, 4, 6, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            var target = info.Ref;
            remove.Click += (_, _) =>
            {
                popup.IsOpen = false;
                LinkService.Unlink(item, target);
            };
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);

            var icon = new Border
            {
                Width = 24, Height = 24, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 8, 0),
                Background = Palette.FromHex(info.Section.TabColor), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = info.Section.Glyph, FontFamily = Ui.IconFont, FontSize = 12, Foreground = Palette.Ink,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
                }
            };
            var texts = new StackPanel();
            texts.Children.Add(new TextBlock
            {
                Text = info.Title, Foreground = Palette.Ink, TextTrimming = TextTrimming.CharacterEllipsis
            });
            texts.Children.Add(new TextBlock
            {
                Text = $"{info.Section.Title} · {info.Detail}", FontSize = 11, Foreground = Palette.InkSoft,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            var content = new DockPanel();
            content.Children.Add(icon);
            content.Children.Add(texts);

            var go = new Button
            {
                Content = content,
                Style = (Style)Application.Current.FindResource("LinkRowButton"),
                ToolTip = new SuperTip(F("Zu „{0}“ springen", info.Title),
                    F("Wechselt in den Bereich {0}, schlägt die passende Seite auf und markiert den Eintrag.", info.Section.Title))
            };
            go.Click += (_, _) =>
            {
                popup.IsOpen = false;
                LinkService.Navigate(target);
            };
            row.Children.Add(go);
            panel.Children.Add(row);
        }

        popup.Child = new Border
        {
            Background = Palette.Card, BorderBrush = Palette.FromHex("#B5A684"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Padding = new Thickness(6), Margin = new Thickness(4, 2, 10, 10),
            MinWidth = 280, MaxWidth = 420, Child = panel,
            Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Opacity = 0.35 }
        };
        popup.IsOpen = true;
    }
}
