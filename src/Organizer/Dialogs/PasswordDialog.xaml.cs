using System.IO;
using System.Windows;

namespace Organizer.Dialogs;

public enum PasswordDialogMode
{
    /// <summary>Kennwort zum Öffnen einer geschützten Datei abfragen.</summary>
    Verify,
    /// <summary>Optionales Kennwort für eine neu angelegte Datei vergeben.</summary>
    Create,
    /// <summary>Kennwort festlegen, ändern oder entfernen.</summary>
    Change
}

/// <summary>Kennwort abfragen, vergeben oder ändern.</summary>
public partial class PasswordDialog : Window
{
    const int MinLength = 4;
    const int MaxAttempts = 5;

    readonly PasswordDialogMode _mode;
    readonly Func<string, bool>? _verify;
    readonly bool _isProtected;
    int _failedAttempts;

    /// <summary>
    /// Verify: das eingegebene Kennwort. Create/Change: das neue Kennwort,
    /// null = kein Kennwortschutz.
    /// </summary>
    public string? Password { get; private set; }

    /// <summary>true, wenn die Abfrage wegen zu vieler Fehlversuche beendet wurde.</summary>
    public bool TooManyAttempts { get; private set; }

    /// <param name="verify">Prüft ein Kennwort gegen die Datei (Verify und Change).</param>
    /// <param name="isProtected">Change: ist die Datei derzeit geschützt?</param>
    public PasswordDialog(PasswordDialogMode mode, string filePath, Func<string, bool>? verify = null, bool isProtected = false)
    {
        InitializeComponent();
        _mode = mode;
        _verify = verify;
        _isProtected = isProtected;

        var fileName = Path.GetFileName(filePath);
        switch (mode)
        {
            case PasswordDialogMode.Verify:
                Title = "Kennwort erforderlich";
                HeadingText.Text = "Diese Organizer-Datei ist kennwortgeschützt.";
                InfoText.Text = filePath;
                CurrentLabel.Text = "Kennwort";
                ShowNewRows(false);
                OkButton.Content = "Öffnen";
                break;

            case PasswordDialogMode.Create:
                Title = "Kennwort festlegen";
                HeadingText.Text = $"Kennwort für „{fileName}“ festlegen?";
                InfoText.Text = "Optional: Mit einem Kennwort wird die Datei nur nach dessen Eingabe geöffnet. " +
                                "Sie können es später jederzeit über die Statuszeile ändern.";
                ShowCurrentRow(false);
                HintText.Text = "Beide Felder leer lassen, um die Datei ohne Kennwort zu verwenden.";
                OkButton.Content = "Übernehmen";
                CancelButton.Content = "Ohne Kennwort";
                break;

            default:
                Title = "Kennwort ändern";
                HeadingText.Text = isProtected
                    ? $"Kennwort für „{fileName}“ ändern oder entfernen"
                    : $"Kennwort für „{fileName}“ festlegen";
                InfoText.Text = isProtected
                    ? "Geben Sie zur Bestätigung zuerst das aktuelle Kennwort ein."
                    : "Die Datei ist derzeit nicht geschützt.";
                ShowCurrentRow(isProtected);
                HintText.Text = isProtected
                    ? "Neues Kennwort leer lassen, um den Kennwortschutz zu entfernen."
                    : $"Mindestens {MinLength} Zeichen.";
                OkButton.Content = "Übernehmen";
                if (!isProtected) HeadIcon.Text = "";
                break;
        }

        Loaded += (_, _) =>
        {
            if (CurrentBox.Visibility == Visibility.Visible) CurrentBox.Focus();
            else NewBox.Focus();
        };
    }

    /// <summary>Zeigt den Dialog über dem Hauptfenster oder – beim Start – mittig auf dem Bildschirm.</summary>
    public bool? ShowCentered()
    {
        var owner = Application.Current?.MainWindow;
        if (owner != null && !ReferenceEquals(owner, this) && owner.IsVisible) Owner = owner;
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        return ShowDialog();
    }

    void ShowCurrentRow(bool visible)
    {
        var v = visible ? Visibility.Visible : Visibility.Collapsed;
        CurrentLabel.Visibility = v;
        CurrentBox.Visibility = v;
    }

    void ShowNewRows(bool visible)
    {
        var v = visible ? Visibility.Visible : Visibility.Collapsed;
        NewLabel.Visibility = v;
        NewBox.Visibility = v;
        ConfirmLabel.Visibility = v;
        ConfirmBox.Visibility = v;
        HintText.Visibility = v;
    }

    void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }

    /// <summary>Prüft das aktuelle Kennwort; zählt Fehlversuche.</summary>
    bool CheckCurrent()
    {
        if (_verify == null || _verify(CurrentBox.Password)) return true;

        _failedAttempts++;
        CurrentBox.Clear();
        CurrentBox.Focus();
        if (_failedAttempts >= MaxAttempts)
        {
            TooManyAttempts = true;
            MessageBox.Show(this, "Das Kennwort wurde zu oft falsch eingegeben.", Title,
                MessageBoxButton.OK, MessageBoxImage.Warning);
            DialogResult = false;
            return false;
        }
        ShowError($"Das Kennwort ist falsch. (Versuch {_failedAttempts} von {MaxAttempts})");
        return false;
    }

    /// <summary>Prüft das neue Kennwort; null = kein Kennwort.</summary>
    bool TryGetNewPassword(out string? password)
    {
        password = null;
        var first = NewBox.Password;
        var second = ConfirmBox.Password;

        if (first.Length == 0 && second.Length == 0)
        {
            if (_mode == PasswordDialogMode.Change && !_isProtected)
            {
                ShowError("Bitte ein Kennwort eingeben.");
                NewBox.Focus();
                return false;
            }
            return true;
        }
        if (first != second)
        {
            ShowError("Die beiden Kennwörter stimmen nicht überein.");
            ConfirmBox.Clear();
            ConfirmBox.Focus();
            return false;
        }
        if (first.Length < MinLength)
        {
            ShowError($"Das Kennwort muss mindestens {MinLength} Zeichen lang sein.");
            NewBox.Focus();
            return false;
        }
        password = first;
        return true;
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        switch (_mode)
        {
            case PasswordDialogMode.Verify:
                if (!CheckCurrent()) return;
                Password = CurrentBox.Password;
                DialogResult = true;
                break;

            case PasswordDialogMode.Create:
                if (!TryGetNewPassword(out var created)) return;
                Password = created;
                DialogResult = true;
                break;

            default:
                if (_isProtected && !CheckCurrent()) return;
                if (!TryGetNewPassword(out var changed)) return;
                if (_isProtected && changed == null &&
                    MessageBox.Show(this, "Soll der Kennwortschutz wirklich entfernt werden?", Title,
                        MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
                Password = changed;
                DialogResult = true;
                break;
        }
    }

    void Cancel_Click(object sender, RoutedEventArgs e)
    {
        // Create: "Ohne Kennwort" = bewusst kein Kennwort
        Password = null;
        DialogResult = false;
    }
}
