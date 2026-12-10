using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;

namespace Organizer.Services;

/// <summary>
/// Oberflächensprache (Deutsch/Englisch) mit Umschaltung zur Laufzeit.
/// <para>
/// Prinzip: Der deutsche Text ist der Schlüssel. <see cref="T"/> liefert im deutschen Modus den Text
/// unverändert, im englischen die Übersetzung aus <see cref="Strings"/> (fehlt sie, bleibt der deutsche Text).
/// In XAML: <c>{l:T 'Neuer Eintrag'}</c> – aktualisiert sich beim Umschalten sofort.
/// Supertooltips (<c>{c:Tip …}</c>) übersetzen sich selbst.
/// </para>
/// <para>
/// Gespeicherte Werte (Kategorien, Kennzeichnungen) bleiben deutsch in der Datenbank und werden
/// nur bei der Anzeige übersetzt – so bleiben vorhandene Organizer-Dateien in beiden Sprachen gültig.
/// </para>
/// </summary>
public static class Loc
{
    public const string German = "de";
    public const string English = "en";

    static readonly CultureInfo GermanCulture = new("de-DE");
    static readonly CultureInfo EnglishCulture = new("en-GB");   // Montag als Wochenbeginn, 24-Stunden-Uhr

    /// <summary>"de" oder "en".</summary>
    public static string Language { get; private set; } = German;

    public static bool IsEnglish => Language == English;

    /// <summary>Kultur für Datums- und Zahlenformate der aktuellen Sprache.</summary>
    public static CultureInfo Culture => IsEnglish ? EnglishCulture : GermanCulture;

    /// <summary>Wird nach einem Sprachwechsel ausgelöst (Ansichten neu aufbauen).</summary>
    public static event EventHandler? LanguageChanged;

    /// <summary>Beim Programmstart: gespeicherte Sprache, sonst die Sprache von Windows (Deutsch, sonst Englisch).</summary>
    public static void Initialize(string? saved)
    {
        var lang = saved is German or English
            ? saved
            : CultureInfo.InstalledUICulture.TwoLetterISOLanguageName == German ? German : English;
        Language = lang;
        ApplyCulture();
    }

    /// <summary>Schaltet die Sprache um, speichert sie und aktualisiert alle offenen Fenster.</summary>
    public static void SetLanguage(string language)
    {
        if (language is not (German or English) || language == Language) return;
        Language = language;
        ApplyCulture();

        var settings = AppSettings.Load();
        settings.Language = language;
        settings.Save();

        LocSource.Instance.Refresh();
        LanguageChanged?.Invoke(null, EventArgs.Empty);
    }

    public static void Toggle() => SetLanguage(IsEnglish ? German : English);

    static void ApplyCulture()
    {
        var culture = Culture;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
    }

    /// <summary>Übersetzt einen deutschen Text (Schlüssel) in die aktuelle Sprache.</summary>
    public static string T(string german)
    {
        if (!IsEnglish || string.IsNullOrEmpty(german)) return german;
        return Strings.English.TryGetValue(german, out var en) ? en : german;
    }

    /// <summary>Übersetzt und formatiert: <c>F("Datei {0} fehlt", pfad)</c>.</summary>
    public static string F(string german, params object?[] args) => string.Format(Culture, T(german), args);

    /// <summary>
    /// Datumsmuster der aktuellen Sprache. Deutsche Muster ("dd.MM.yyyy", "dddd, d. MMMM yyyy" …)
    /// werden für Englisch passend umgestellt; Muster ohne Satzzeichen ("MMMM yyyy", "HH:mm") bleiben.
    /// </summary>
    public static string Fmt(string germanPattern)
    {
        if (!IsEnglish) return germanPattern;
        return germanPattern switch
        {
            "dddd, d. MMMM yyyy" => "dddd, d MMMM yyyy",
            "ddd, d. MMMM yyyy" => "ddd, d MMMM yyyy",
            "dddd, d. MMMM" => "dddd, d MMMM",
            "ddd, d. MMM" => "ddd, d MMM",
            "d. MMMM yyyy" => "d MMMM yyyy",
            "d. MMMM" => "d MMMM",
            "d. MMM" => "d MMM",
            "d. MMM yyyy" => "d MMM yyyy",
            "dddd, dd.MM.yyyy" => "dddd, dd/MM/yyyy",
            "ddd, dd.MM.yyyy" => "ddd, dd/MM/yyyy",
            "ddd dd.MM." => "ddd dd/MM",
            "dd.MM.yyyy HH:mm" => "dd/MM/yyyy HH:mm",
            "dd.MM. HH:mm" => "dd/MM HH:mm",
            "dd.MM.yyyy" => "dd/MM/yyyy",
            "dd.MM.yy" => "dd/MM/yy",
            "ddd dd.MM.yy" => "ddd dd/MM/yy",
            "dd.MM." => "dd/MM",
            "d.M." => "d/M",
            _ => germanPattern
        };
    }

    /// <summary>
    /// Gespeicherter (deutscher) Wert einer festen Auswahlliste → Anzeige in der aktuellen Sprache.
    /// Eigene Werte des Anwenders bleiben unverändert.
    /// </summary>
    public static string Display(string? stored) => string.IsNullOrEmpty(stored) ? "" : T(stored);

    /// <summary>
    /// Umkehrung von <see cref="Display"/>: Entspricht der eingegebene Text der Übersetzung eines
    /// bekannten Werts, wird der deutsche Wert gespeichert – sonst der Text, wie er eingegeben wurde.
    /// </summary>
    public static string Stored(string? shown, IEnumerable<string> knownGerman)
    {
        var text = (shown ?? "").Trim();
        foreach (var german in knownGerman)
            if (string.Equals(T(german), text, StringComparison.CurrentCultureIgnoreCase) ||
                string.Equals(german, text, StringComparison.CurrentCultureIgnoreCase))
                return german;
        return text;
    }

    /// <summary>Feste Auswahlliste (deutsche Werte) für die Anzeige übersetzen.</summary>
    public static List<string> DisplayList(IEnumerable<string> knownGerman) => knownGerman.Select(T).ToList();

    /// <summary>Tastenbezeichnungen: Strg → Ctrl, Entf → Del, Bild↑ → PgUp …</summary>
    public static string Keys(string keys)
    {
        if (!IsEnglish || string.IsNullOrEmpty(keys)) return keys;
        return keys.Replace("Strg", "Ctrl").Replace("Umschalt", "Shift").Replace("Entf", "Del")
                   .Replace("Einfg", "Ins").Replace("Bild↑", "PgUp").Replace("Bild↓", "PgDn")
                   .Replace("Pos1", "Home").Replace("Ende", "End").Replace("Leertaste", "Space")
                   .Replace("Doppelklick", "Double-click").Replace("Ziehen", "Drag");
    }
}

/// <summary>
/// Bindungsquelle für XAML-Texte: <see cref="Version"/> ändert sich bei jedem Sprachwechsel,
/// alle <c>{l:T …}</c>-Bindungen werden dadurch neu ausgewertet.
/// </summary>
public sealed class LocSource : INotifyPropertyChanged
{
    public static LocSource Instance { get; } = new();

    public int Version { get; private set; }

    /// <summary>Für die Eigenschaft <c>Language</c> der Fenster (Datumsformate in Bindungen).</summary>
    public XmlLanguage XmlLanguage => XmlLanguage.GetLanguage(Loc.Culture.IetfLanguageTag);

    public string Language => Loc.Language;

    /// <summary>Kürzel für den Sprachschalter: "DE" oder "EN".</summary>
    public string LanguageCode => Loc.Language.ToUpperInvariant();

    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Refresh()
    {
        Version++;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(XmlLanguage)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Language)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LanguageCode)));
    }
}

/// <summary>Wandelt den Bindungswert (Version) in den übersetzten Text des Parameters um.</summary>
public sealed class TrConverter : IValueConverter
{
    public static readonly TrConverter Instance = new();

    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        => parameter is string key ? Loc.T(key) : "";

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>
/// XAML: <c>Text="{l:T 'Neuer Eintrag'}"</c> – übersetzter Text, der beim Sprachwechsel mitwechselt.
/// Mit <c>Keys=True</c> werden Tastenbezeichnungen übersetzt (<c>{l:T 'Strg+N', Keys=True}</c>).
/// </summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension : MarkupExtension
{
    public TExtension() { }
    public TExtension(string text) => Text = text;

    [ConstructorArgument("text")]
    public string Text { get; set; } = "";

    public bool Keys { get; set; }

    public override object ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new Binding(nameof(LocSource.Version))
        {
            Source = LocSource.Instance,
            Mode = BindingMode.OneWay,
            Converter = Keys ? KeysConverter.Instance : TrConverter.Instance,
            ConverterParameter = Text
        };
        return binding.ProvideValue(serviceProvider);
    }
}

/// <summary>Wie <see cref="TrConverter"/>, aber für Tastenbezeichnungen.</summary>
public sealed class KeysConverter : IValueConverter
{
    public static readonly KeysConverter Instance = new();

    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        => parameter is string keys ? Loc.Keys(keys) : "";

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => Binding.DoNothing;
}

/// <summary>
/// Für gebundene Kategorie-Felder: zeigt bekannte Kategorien übersetzt an und speichert sie deutsch
/// (siehe <see cref="Loc.Display"/> / <see cref="Loc.Stored"/>).
/// </summary>
public sealed class CategoryTextConverter : IValueConverter
{
    public static readonly CategoryTextConverter Instance = new();

    public object Convert(object value, Type targetType, object? parameter, CultureInfo culture)
        => Loc.Display(value as string);

    public object ConvertBack(object value, Type targetType, object? parameter, CultureInfo culture)
        => Loc.Stored(value as string, Categories.Names);
}
