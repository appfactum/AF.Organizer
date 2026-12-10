using System.Windows;
using Organizer.Data;
using Organizer.Services;
using static Organizer.Services.Loc;

namespace Organizer.Dialogs;

/// <summary>Adresskarte bearbeiten (Datenbindung direkt an eine Kopie des Kontakts).</summary>
public partial class ContactDialog : Window
{
    readonly Contact _contact;

    public ContactDialog(Contact contact)
    {
        InitializeComponent();
        _contact = contact;
        Title = contact.Id == 0 ? T("Neue Adresse") : F("Adresse bearbeiten – {0}", contact.DisplayName);
        SalutationBox.ItemsSource = new[] { T("Herr"), T("Frau"), T("Divers"), T("Dr."), T("Prof.") };
        CategoryBox.ItemsSource = DisplayList(Categories.Names);
        DataContext = contact;

        Loaded += (_, _) => FirstNameBox.Focus();
    }

    void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_contact.LastName) && string.IsNullOrWhiteSpace(_contact.FirstName)
            && string.IsNullOrWhiteSpace(_contact.Company))
        {
            Ui.Warn(this, T("Bitte mindestens einen Namen oder eine Firma eingeben."));
            FirstNameBox.Focus();
            return;
        }
        DialogResult = true;
    }
}
