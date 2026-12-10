using System.Windows;
using Organizer.Data;
using Organizer.Services;

namespace Organizer.Dialogs;

/// <summary>Adresskarte bearbeiten (Datenbindung direkt an eine Kopie des Kontakts).</summary>
public partial class ContactDialog : Window
{
    readonly Contact _contact;

    public ContactDialog(Contact contact)
    {
        InitializeComponent();
        _contact = contact;
        Title = contact.Id == 0 ? "Neue Adresse" : $"Adresse bearbeiten – {contact.DisplayName}";
        SalutationBox.ItemsSource = new[] { "Herr", "Frau", "Divers", "Dr.", "Prof." };
        CategoryBox.ItemsSource = Categories.Names;
        DataContext = contact;

        Loaded += (_, _) => FirstNameBox.Focus();
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_contact.LastName) && string.IsNullOrWhiteSpace(_contact.FirstName)
            && string.IsNullOrWhiteSpace(_contact.Company))
        {
            Ui.Warn(this, "Bitte mindestens einen Namen oder eine Firma eingeben.");
            FirstNameBox.Focus();
            return;
        }
        DialogResult = true;
    }
}
