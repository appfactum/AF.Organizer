using System.Security.Cryptography;
using System.Text;
using Organizer.Data;

namespace Organizer.Services;

/// <summary>
/// Kennwortschutz einer Organizer-Datei auf Anwendungsebene.
/// Gespeichert wird nur ein PBKDF2-SHA256-Hash mit zufälligem Salt in der Tabelle SETTINGS:
/// <c>PBKDF2$SHA256$&lt;Iterationen&gt;$&lt;Salt Base64&gt;$&lt;Hash Base64&gt;</c>.
/// Hinweis: Die .fdb-Datei selbst wird dadurch nicht verschlüsselt.
/// </summary>
public static class PasswordService
{
    const string SettingKey = "PasswordHash";
    const int Iterations = 210_000;
    const int SaltBytes = 16;
    const int HashBytes = 32;

    public static bool IsProtected(OrganizerRepository repo)
        => !string.IsNullOrEmpty(repo.GetSetting(SettingKey));

    public static bool Verify(OrganizerRepository repo, string password)
    {
        var stored = repo.GetSetting(SettingKey);
        if (string.IsNullOrEmpty(stored)) return true;

        var parts = stored.Split('$');
        if (parts.Length != 5 || parts[0] != "PBKDF2" || parts[1] != "SHA256") return false;
        try
        {
            int iterations = int.Parse(parts[2]);
            var salt = Convert.FromBase64String(parts[3]);
            var expected = Convert.FromBase64String(parts[4]);
            var actual = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, iterations,
                HashAlgorithmName.SHA256, expected.Length);
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Setzt ein neues Kennwort; null oder leer entfernt den Kennwortschutz.</summary>
    public static void SetPassword(OrganizerRepository repo, string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            repo.SetSetting(SettingKey, null);
            return;
        }
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, Iterations,
            HashAlgorithmName.SHA256, HashBytes);
        repo.SetSetting(SettingKey,
            $"PBKDF2$SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}");
    }
}
