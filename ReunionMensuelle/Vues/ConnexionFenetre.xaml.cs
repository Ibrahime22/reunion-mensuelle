using System.Windows;
using ReunionMensuelle.Core;
using ReunionMensuelle.VuesModeles;

namespace ReunionMensuelle.Vues;

public partial class ConnexionFenetre : Window
{
    private readonly ConnexionVM _vm;

    public ConnexionFenetre(ConnexionVM vm)
    {
        InitializeComponent();
        DataContext = _vm = vm;
        Loaded += (_, _) => ChampIdentifiant.Focus();
    }

    /// <summary>Les services de la personne connectée, ou null si la fenêtre a été fermée.</summary>
    public Services? Ouverts { get; private set; }

    private void Valider(object sender, RoutedEventArgs e)
    {
        Ouverts = _vm.Valider(ChampMotDePasse.Password, ChampConfirmation.Password);
        if (Ouverts is not null) Close();
        else ChampMotDePasse.SelectAll();
    }

    private void ChangerEmplacement(object sender, RoutedEventArgs e) => _vm.ChangerEmplacement();
}
