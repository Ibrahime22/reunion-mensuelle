using System.Windows;
using System.Windows.Controls;
using ReunionMensuelle.VuesModeles;

namespace ReunionMensuelle.Vues;

// Les écrans n'ont presque pas de code : toute la logique est dans VuesModeles.

public partial class TableauBordVue : UserControl { public TableauBordVue() => InitializeComponent(); }
public partial class MembresVue : UserControl { public MembresVue() => InitializeComponent(); }
public partial class ReunionsVue : UserControl { public ReunionsVue() => InitializeComponent(); }
public partial class PointsVue : UserControl { public PointsVue() => InitializeComponent(); }
public partial class CotisationsVue : UserControl { public CotisationsVue() => InitializeComponent(); }
public partial class CaisseVue : UserControl { public CaisseVue() => InitializeComponent(); }
public partial class AssiduiteVue : UserControl { public AssiduiteVue() => InitializeComponent(); }
public partial class JournalVue : UserControl { public JournalVue() => InitializeComponent(); }

public partial class DossierFenetre : Window
{
    public DossierFenetre(DossierVM vm)
    {
        InitializeComponent();
        DataContext = vm;
    }
}

// WPF interdit la liaison de PasswordBox : les mots de passe sont transmis ici, puis effacés.

public partial class AdministrateursVue : UserControl
{
    public AdministrateursVue() => InitializeComponent();

    private AdministrateursVM Vm => (AdministrateursVM)DataContext;

    private void Creer(object sender, RoutedEventArgs e)
    {
        if (!Vm.Creer(MotDePasse.Password, Confirmation.Password)) return;
        MotDePasse.Clear();
        Confirmation.Clear();
    }

    private void Reinitialiser(object sender, RoutedEventArgs e)
    {
        if (!Vm.ReinitialiserMotDePasse(NouveauMotDePasse.Password, NouvelleConfirmation.Password)) return;
        NouveauMotDePasse.Clear();
        NouvelleConfirmation.Clear();
    }
}

public partial class ParametresVue : UserControl
{
    public ParametresVue() => InitializeComponent();

    private void ChangerMotDePasse(object sender, RoutedEventArgs e)
    {
        if (!((ParametresVM)DataContext).ChangerMonMotDePasse(Actuel.Password, Nouveau.Password, Confirmation.Password)) return;
        Actuel.Clear();
        Nouveau.Clear();
        Confirmation.Clear();
    }
}
