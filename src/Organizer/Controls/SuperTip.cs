using System.Windows.Markup;

namespace Organizer.Controls;

/// <summary>
/// Inhalt eines gestalteten Tooltips ("Supertooltip"): Überschrift, optionales Tastenkürzel,
/// Beschreibung und optionaler Tipp. Dargestellt über das DataTemplate in Themes/Organizer.xaml.
/// </summary>
public sealed class SuperTip
{
    public SuperTip() { }

    public SuperTip(string title, string text, string? tip = null, string? keys = null)
    {
        Title = title;
        Text = text;
        Tip = tip ?? "";
        Keys = keys ?? "";
    }

    public string Title { get; set; } = "";
    public string Text { get; set; } = "";
    public string Tip { get; set; } = "";
    public string Keys { get; set; } = "";

    public bool HasTip => !string.IsNullOrWhiteSpace(Tip);
    public bool HasKeys => !string.IsNullOrWhiteSpace(Keys);
    public bool HasText => !string.IsNullOrWhiteSpace(Text);

    public override string ToString() => Title;
}

/// <summary>
/// XAML-Kurzform: <c>ToolTip="{c:Tip Title=Neu, Keys=Strg+N, Text='…', Tip='…'}"</c>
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
