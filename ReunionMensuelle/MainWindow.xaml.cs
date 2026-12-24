using System.ComponentModel;
using System.Windows;
using ReunionMensuelle.VuesModeles;

namespace ReunionMensuelle;

public partial class MainWindow : Window
{
    public MainWindow(PrincipalVM vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.Deconnexion += Deconnecter;
    }

    /// <summary>Vrai si la fenêtre est fermée pour changer d'administrateur.</summary>
    public bool Deconnexion { get; private set; }

    private void SeDeconnecter(object sender, RoutedEventArgs e) => Deconnecter();

    private void Deconnecter()
    {
        Deconnexion = true;
        Close();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        App.ValiderSaisieEnCours();
        base.OnClosing(e);
    }
}
