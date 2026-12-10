namespace Organizer.Services;

/// <summary>Bundesweite gesetzliche Feiertage in Deutschland (plus Heiligabend/Silvester als Hinweis).</summary>
public static class Holidays
{
    static readonly Dictionary<int, Dictionary<DateTime, string>> Cache = new();

    public static IReadOnlyDictionary<DateTime, string> For(int year)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(year, out var cached)) return cached;

            var easter = EasterSunday(year);
            var map = new Dictionary<DateTime, string>
            {
                [new DateTime(year, 1, 1)] = "Neujahr",
                [easter.AddDays(-2)] = "Karfreitag",
                [easter] = "Ostersonntag",
                [easter.AddDays(1)] = "Ostermontag",
                [new DateTime(year, 5, 1)] = "Tag der Arbeit",
                [easter.AddDays(39)] = "Christi Himmelfahrt",
                [easter.AddDays(49)] = "Pfingstsonntag",
                [easter.AddDays(50)] = "Pfingstmontag",
                [new DateTime(year, 10, 3)] = "Tag der Deutschen Einheit",
                [new DateTime(year, 12, 24)] = "Heiligabend",
                [new DateTime(year, 12, 25)] = "1. Weihnachtstag",
                [new DateTime(year, 12, 26)] = "2. Weihnachtstag",
                [new DateTime(year, 12, 31)] = "Silvester",
            };
            Cache[year] = map;
            return map;
        }
    }

    /// <summary>Name des Feiertags in der aktuellen Oberflächensprache, oder null.</summary>
    public static string? NameOf(DateTime date)
        => For(date.Year).TryGetValue(date.Date, out var name) ? Loc.T(name) : null;

    /// <summary>Gesetzlicher Feiertag (Heiligabend/Silvester zählen nicht).</summary>
    public static bool IsHoliday(DateTime date)
        => For(date.Year).TryGetValue(date.Date, out var n) && n != "Heiligabend" && n != "Silvester";

    /// <summary>Gaußsche Osterformel (gregorianisch).</summary>
    public static DateTime EasterSunday(int year)
    {
        int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
        int f = (b + 8) / 25, g = (b - f + 1) / 3;
        int h = (19 * a + b - d - g + 15) % 30;
        int i = c / 4, k = c % 4;
        int l = (32 + 2 * e + 2 * i - h - k) % 7;
        int m = (a + 11 * h + 22 * l) / 451;
        int month = (h + l - 7 * m + 114) / 31;
        int day = (h + l - 7 * m + 114) % 31 + 1;
        return new DateTime(year, month, day);
    }
}
