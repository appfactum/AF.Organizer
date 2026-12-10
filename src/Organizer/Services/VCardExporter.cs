using System.IO;
using System.Text;
using Organizer.Data;

namespace Organizer.Services;

/// <summary>Exportiert Adressen als vCard 3.0 (UTF-8).</summary>
public static class VCardExporter
{
    public static void Export(IEnumerable<Contact> contacts, string path)
    {
        var sb = new StringBuilder();
        foreach (var c in contacts)
        {
            Line(sb, "BEGIN:VCARD");
            Line(sb, "VERSION:3.0");
            Line(sb, $"N:{E(c.LastName)};{E(c.FirstName)};;{E(c.Salutation)};");
            Line(sb, $"FN:{E(c.IsPersonCard ? $"{c.FirstName} {c.LastName}".Trim() : c.Company)}");
            if (!string.IsNullOrWhiteSpace(c.Company)) Line(sb, $"ORG:{E(c.Company)}");
            if (!string.IsNullOrWhiteSpace(c.JobTitle)) Line(sb, $"TITLE:{E(c.JobTitle)}");
            if (!string.IsNullOrWhiteSpace(c.Street + c.City + c.Zip + c.Country))
                Line(sb, $"ADR;TYPE=WORK:;;{E(c.Street)};{E(c.City)};;{E(c.Zip)};{E(c.Country)}");
            Opt(sb, "TEL;TYPE=WORK,VOICE", c.PhoneWork);
            Opt(sb, "TEL;TYPE=HOME,VOICE", c.PhoneHome);
            Opt(sb, "TEL;TYPE=CELL", c.PhoneMobile);
            Opt(sb, "TEL;TYPE=FAX", c.Fax);
            Opt(sb, "EMAIL;TYPE=INTERNET", c.Email);
            Opt(sb, "URL", c.Web);
            if (c.Birthday is DateTime b) Line(sb, $"BDAY:{b:yyyy-MM-dd}");
            Opt(sb, "CATEGORIES", c.Category);
            Opt(sb, "NOTE", c.Notes);
            Line(sb, "END:VCARD");
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    static void Opt(StringBuilder sb, string key, string value)
    {
        if (!string.IsNullOrWhiteSpace(value)) Line(sb, $"{key}:{E(value)}");
    }

    static void Line(StringBuilder sb, string line) => sb.Append(line).Append("\r\n");

    static string E(string value) => (value ?? "")
        .Replace("\\", "\\\\").Replace(",", "\\,").Replace(";", "\\;")
        .Replace("\r\n", "\\n").Replace("\n", "\\n").Trim();
}
