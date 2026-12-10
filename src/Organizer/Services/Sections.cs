using System.Windows;

namespace Organizer.Services;

public enum SectionKind { Calendar = 0, Todo = 1, Contacts = 2, Planner = 3, Notepad = 4, Anniversary = 5 }

/// <summary>Beschreibung eines Registers (Titel, Registerfarbe, Akzentfarbe, Symbol).</summary>
public sealed record SectionInfo(SectionKind Kind, string GermanTitle, string TabColor, string Accent, string Tint, string Glyph)
{
    /// <summary>Titel in der aktuellen Oberflächensprache.</summary>
    public string Title => Loc.T(GermanTitle);
}

public static class SectionCatalog
{
    public static readonly SectionInfo[] All =
    [
        new(SectionKind.Calendar,    "Kalender",   "#9CC3E6", "#3E76B0", "#DCE9F6", ""),
        new(SectionKind.Todo,        "Aufgaben",   "#F2D873", "#B8901A", "#FBF1C9", ""),
        new(SectionKind.Contacts,    "Adressen",   "#F2AA6B", "#C06A22", "#FBE3CD", ""),
        new(SectionKind.Planner,     "Planer",     "#A8D08D", "#4E8A2E", "#E2F0D8", ""),
        new(SectionKind.Notepad,     "Notizbuch",  "#E9A6B9", "#B0486A", "#F8E0E7", ""),
        new(SectionKind.Anniversary, "Jahrestage", "#BDA8DC", "#6E52A3", "#E9E1F5", ""),
    ];

    public static SectionInfo Get(SectionKind kind) => All[(int)kind];
}

/// <summary>Gemeinsame Schnittstelle aller Organizer-Bereiche.</summary>
public interface ISection
{
    string Title { get; }
    /// <summary>Bereichsspezifische Werkzeugleiste (oben), oder null.</summary>
    FrameworkElement? Toolbar { get; }

    void Refresh();
    void NewItem();
    void EditSelected();
    void DeleteSelected();
    void GoToday();
    void PageBack();
    void PageForward();
    /// <summary>Ausstehende Änderungen speichern (z. B. Notizbuch).</summary>
    void Flush();
    /// <summary>Zu einem Eintrag springen (aus der Suche).</summary>
    void ShowItem(int id, DateTime? date);
    /// <summary>Zu einem Eintrag blättern und ihn markieren, ohne den Editor zu öffnen (Verknüpfungen).</summary>
    void Reveal(int id);

    event EventHandler<string>? StatusChanged;
}
