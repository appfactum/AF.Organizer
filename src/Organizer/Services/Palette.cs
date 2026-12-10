using System.Windows.Media;
using static Organizer.Services.Loc;

namespace Organizer.Services;

/// <summary>Zentrale Farben (eingefroren, threadsicher).</summary>
public static class Palette
{
    public static SolidColorBrush FromHex(string hex)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        brush.Freeze();
        return brush;
    }

    public static readonly SolidColorBrush Ink = FromHex("#2C2A26");
    public static readonly SolidColorBrush InkSoft = FromHex("#7A7263");
    public static readonly SolidColorBrush Rule = FromHex("#D9CFB8");
    public static readonly SolidColorBrush Weekend = FromHex("#F1EAD8");
    public static readonly SolidColorBrush WeekendText = FromHex("#A0503F");
    public static readonly SolidColorBrush HolidayCell = FromHex("#F6DCD3");
    public static readonly SolidColorBrush Holiday = FromHex("#C0503F");
    public static readonly SolidColorBrush Overdue = FromHex("#C0392B");
    public static readonly SolidColorBrush InvalidDay = FromHex("#D9CFB6");
    public static readonly SolidColorBrush Card = FromHex("#FFFEFA");
    public static readonly SolidColorBrush DefaultEntry = FromHex("#8C8C8C");
    public static readonly SolidColorBrush Anniversary = FromHex("#8E6CC4");
    public static readonly SolidColorBrush Birthday = FromHex("#D8669A");
    public static readonly SolidColorBrush Todo = FromHex("#C9A227");

    public static readonly SolidColorBrush PrioHigh = FromHex("#C0392B");
    public static readonly SolidColorBrush PrioMid = FromHex("#D68910");
    public static readonly SolidColorBrush PrioLow = FromHex("#2E86C1");

    public static Brush PriorityBrush(int priority) => priority switch
    {
        1 => PrioHigh,
        2 => PrioMid,
        3 => PrioLow,
        _ => InkSoft
    };

    /// <summary>Gut lesbare Schriftfarbe auf dem angegebenen Hintergrund (dunkel oder weiß).</summary>
    public static Brush TextOn(Brush background)
    {
        if (background is not SolidColorBrush solid) return Ink;
        var c = solid.Color;
        double luminance = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255;
        return luminance < 0.55 ? Brushes.White : Ink;
    }

    public static string PriorityName(int priority) => priority switch
    {
        1 => T("Hoch"),
        2 => T("Mittel"),
        3 => T("Niedrig"),
        _ => T("Keine")
    };
}

/// <summary>Kategorien für Termine, Aufgaben und Adressen.</summary>
public static class Categories
{
    public static readonly string[] Names = ["Geschäftlich", "Privat", "Wichtig", "Reise", "Familie", "Feiertag", "Sonstiges"];

    static readonly Dictionary<string, SolidColorBrush> Brushes = new(StringComparer.CurrentCultureIgnoreCase)
    {
        ["Geschäftlich"] = Palette.FromHex("#3E76B0"),
        ["Privat"] = Palette.FromHex("#4E9A3A"),
        ["Wichtig"] = Palette.FromHex("#C0392B"),
        ["Reise"] = Palette.FromHex("#E08A2C"),
        ["Familie"] = Palette.FromHex("#B0486A"),
        ["Feiertag"] = Palette.FromHex("#C0503F"),
        ["Sonstiges"] = Palette.FromHex("#8C8C8C"),
    };

    public static Brush BrushFor(string? category)
        => category != null && Brushes.TryGetValue(category, out var b) ? b : Palette.DefaultEntry;
}

/// <summary>Kennzeichnungen ("Legende") im Jahresplaner.</summary>
public sealed record PlannerKey(string Name, Brush Brush)
{
    public bool IsCustom => PlannerKeys.IsCustom(Name);

    /// <summary>Anzeigename in der aktuellen Sprache (gespeichert wird <see cref="Name"/>, deutsch).</summary>
    public string DisplayName => Loc.T(Name);

    public override string ToString() => DisplayName;
}

public static class PlannerKeys
{
    /// <summary>Kennzeichnung mit frei wählbarer Farbe.</summary>
    public const string CustomName = "Eigene";
    public const string DefaultCustomColor = "#7FB3D5";

    /// <summary>Farbverlauf als Symbol für "eigene Farbe" (Legende, Auswahlliste).</summary>
    static readonly Brush RainbowBrush = CreateRainbow();

    public static readonly PlannerKey[] All =
    [
        new("Urlaub", Palette.FromHex("#9ED08A")),
        new("Geschäftsreise", Palette.FromHex("#F3B56B")),
        new("Konferenz", Palette.FromHex("#8EB8E6")),
        new("Schulung", Palette.FromHex("#C9A6E0")),
        new("Krank", Palette.FromHex("#EE9A92")),
        new("Projekt", Palette.FromHex("#F0DC6E")),
        new("Sonstiges", Palette.FromHex("#C4BBA8")),
        new(CustomName, RainbowBrush),
    ];

    public static bool IsCustom(string? name)
        => string.Equals(name, CustomName, StringComparison.CurrentCultureIgnoreCase);

    public static PlannerKey Get(string? name)
        => All.FirstOrDefault(k => string.Equals(k.Name, name, StringComparison.CurrentCultureIgnoreCase))
           ?? All.First(k => k.Name == "Sonstiges");

    static readonly Dictionary<string, SolidColorBrush> CustomCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Pinsel für eine eigene Farbe (#RRGGBB); ungültige Werte ergeben die Standardfarbe.</summary>
    public static SolidColorBrush CustomBrush(string? hex)
    {
        var key = NormalizeColor(hex) ?? DefaultCustomColor;
        lock (CustomCache)
        {
            if (!CustomCache.TryGetValue(key, out var brush))
                CustomCache[key] = brush = Palette.FromHex(key);
            return brush;
        }
    }

    /// <summary>Liefert "#RRGGBB" in Großbuchstaben oder null, wenn der Wert keine gültige Farbe ist.</summary>
    public static string? NormalizeColor(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var v = value.Trim().TrimStart('#');
        if (v.Length == 3) v = string.Concat(v.Select(c => new string(c, 2)));
        if (v.Length == 8) v = v[2..]; // #AARRGGBB -> Alphakanal ignorieren
        if (v.Length != 6 || !v.All(Uri.IsHexDigit)) return null;
        return "#" + v.ToUpperInvariant();
    }

    static Brush CreateRainbow()
    {
        var brush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0), EndPoint = new System.Windows.Point(1, 0) };
        string[] stops = ["#EE9A92", "#F3B56B", "#F0DC6E", "#9ED08A", "#8EB8E6", "#C9A6E0"];
        for (int i = 0; i < stops.Length; i++)
            brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(stops[i]), i / (double)(stops.Length - 1)));
        brush.Freeze();
        return brush;
    }
}

/// <summary>Kategorien für Jahrestage.</summary>
public static class AnniversaryCategories
{
    public static readonly string[] Names = ["Geburtstag", "Hochzeitstag", "Jahrestag", "Gedenktag", "Sonstiges"];

    public static Brush BrushFor(string? category) => category switch
    {
        "Geburtstag" => Palette.Birthday,
        "Hochzeitstag" => Palette.FromHex("#C0392B"),
        "Jahrestag" => Palette.FromHex("#C9A227"),
        "Gedenktag" => Palette.FromHex("#7F8C8D"),
        _ => Palette.Anniversary
    };
}
