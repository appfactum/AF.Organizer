using System.ComponentModel;
using System.Windows.Markup;
using Organizer.Services;

namespace Organizer.Controls;

/// <summary>
/// Inhalt eines gestalteten Tooltips ("Supertooltip"): Überschrift, optionales Tastenkürzel,
/// Beschreibung und optionaler Tipp. Dargestellt über das DataTemplate in Themes/Organizer.xaml.
/// <para>
/// Die Texte werden deutsch übergeben und beim Anzeigen über <see cref="Loc"/> übersetzt.
/// Beim Sprachwechsel meldet der Tooltip die Änderung selbst (schwaches Ereignis, kein Speicherleck).
/// Bereits übersetzte oder dynamische Texte (Namen, Pfade) bleiben unverändert.
/// </para>
/// </summary>
public sealed class SuperTip : INotifyPropertyChanged
{
    string _title = "", _text = "", _tip = "", _keys = "";

    public SuperTip()
    {
        PropertyChangedEventManager.AddHandler(LocSource.Instance, OnLanguageChanged, nameof(LocSource.Version));
    }

    public SuperTip(string title, string text, string? tip = null, string? keys = null) : this()
    {
        _title = title;
        _text = text;
        _tip = tip ?? "";
        _keys = keys ?? "";
    }

    public string Title { get => Loc.T(_title); set => _title = value ?? ""; }
    public string Text { get => Loc.T(_text); set => _text = value ?? ""; }
    public string Tip { get => Loc.T(_tip); set => _tip = value ?? ""; }
    public string Keys { get => Loc.Keys(_keys); set => _keys = value ?? ""; }

    public bool HasTip => !string.IsNullOrWhiteSpace(_tip);
    public bool HasKeys => !string.IsNullOrWhiteSpace(_keys);
    public bool HasText => !string.IsNullOrWhiteSpace(_text);

    public event PropertyChangedEventHandler? PropertyChanged;

    void OnLanguageChanged(object? sender, PropertyChangedEventArgs e)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    public override string ToString() => Title;
}

/// <summary>
/// XAML-Kurzform: <c>ToolTip="{c:Tip Title=Neu, Keys=Strg+N, Text='…', Tip='…'}"</c> (deutsche Texte,
/// werden automatisch übersetzt).
/// </summary>
[MarkupExtensionReturnType(typeof(SuperTip))]
public sealed class TipExtension : MarkupExtension
{
    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string Tip { get; set; } = "";
    public string Keys { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider)
        => new SuperTip(Title, Text, Tip, Keys);
}
