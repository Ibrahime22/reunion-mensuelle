using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

/// <summary>Accès aux données : sur cet ordinateur ou par un serveur.</summary>
public sealed record Acces(IConnexion Connexion, Func<Session, Services> Ouvrir, bool SurServeur);

public sealed class ConnexionVM : Observable
{
    private readonly Func<string, Acces> _joindre;
    private Acces? _acces;
    private string _identifiant = "", _nomComplet = "", _codeInstallation = "", _message = "", _adresse;

    /// <param name="joindre">Ouvre l'accès pour une adresse ; une adresse vide désigne cet ordinateur.</param>
    public ConnexionVM(string adresse, Func<string, Acces> joindre)
    {
        (_adresse, _joindre) = (adresse, joindre);
        JoindreCommande = new Commande(_ => Joindre());
    }

    public ICommand JoindreCommande { get; }

    public string Adresse
    {
        get => _adresse;
        set { if (Definir(ref _adresse, value)) { _acces = null; NotifierTout(); } }
    }

    /// <summary>Vrai quand les données sont accessibles : le formulaire de connexion peut s'afficher.</summary>
    public bool Pret => _acces is not null;
    public bool NonPret => !Pret;
    public bool PremierLancement { get; private set; }
    public bool CodeDemande => PremierLancement && _acces is { SurServeur: true };
    public string Emplacement => _acces is { SurServeur: true } ? "Données : serveur" : "Données : cet ordinateur seulement";
    public string Consigne => !Pret
        ? "Indiquez où se trouvent les données."
        : PremierLancement ? "Créez le compte du président pour commencer." : "Connectez-vous avec votre compte administrateur.";
    public string TexteBouton => PremierLancement ? "Créer le compte" : "Se connecter";

    public string Identifiant { get => _identifiant; set => Definir(ref _identifiant, value); }
    public string NomComplet { get => _nomComplet; set => Definir(ref _nomComplet, value); }
    public string CodeInstallation { get => _codeInstallation; set => Definir(ref _codeInstallation, value); }
    private string _codeVerification = "";
    private bool _verificationDemandee;
    /// <summary>Code à 6 chiffres de l'application d'authentification, pour un compte qui l'a activée.</summary>
    public string CodeVerification { get => _codeVerification; set => Definir(ref _codeVerification, value); }
    public bool VerificationDemandee { get => _verificationDemandee; private set => Definir(ref _verificationDemandee, value); }
    public string Message { get => _message; private set => Definir(ref _message, value); }

    public void Joindre()
    {
        Message = "";
        _acces = null;
        try
        {
            var acces = _joindre(Adresse.Trim());
            PremierLancement = acces.Connexion.PremierLancement();
            _acces = acces;
        }
        catch (ErreurMetier e)
        {
            Message = e.Message;
        }
        NotifierTout();
    }

    /// <summary>Permet de revenir au choix de l'emplacement des données.</summary>
    public void ChangerEmplacement()
    {
        _acces = null;
        Message = "";
        NotifierTout();
    }

    /// <summary>Renvoie les services de l'administrateur connecté, ou null si l'accès est refusé (voir Message).</summary>
    public Services? Valider(string motDePasse, string confirmation)
    {
        Message = "";
        if (_acces is null) return null;
        try
        {
            if (!PremierLancement) return _acces.Ouvrir(_acces.Connexion.ConnecterAvecCode(Identifiant, motDePasse, CodeVerification));
            if (motDePasse != confirmation) throw new ErreurMetier("Les deux mots de passe sont différents.");
            return _acces.Ouvrir(_acces.Connexion.CreerPremierCompte(CodeInstallation, Identifiant, NomComplet, motDePasse));
        }
        catch (ErreurCodeRequis e)
        {
            VerificationDemandee = true;
            Message = e.Message;
            return null;
        }
        catch (ErreurMetier e)
        {
            Message = e.Message;
            return null;
        }
    }
}

public sealed class PrincipalVM : Observable
{
    private Page _pageActive;

    public PrincipalVM(Services services, IDialogue dialogue)
    {
        Admin = services.Moi;
        NomGroupe = "Réunion mensuelle";
        var pages = new List<Page>
        {
            new TableauBordVM(services, dialogue, p => { NomGroupe = p.NomGroupe; Notifier(nameof(NomGroupe)); }),
            new MembresVM(services, dialogue),
            new ReunionsVM(services, dialogue),
            new PointsVM(services, dialogue),
            new CotisationsVM(services, dialogue),
            new CaisseVM(services, dialogue),
            new AssiduiteVM(services, dialogue),
            new JournalVM(services, dialogue)
        };
        if (Admin.Role == Role.President) pages.Add(new AdministrateursVM(services, dialogue));
        pages.Add(new ParametresVM(services, dialogue, p => { NomGroupe = p.NomGroupe; Notifier(nameof(NomGroupe)); }, () => Deconnexion?.Invoke()));
        Pages = pages;
        ActualiserCommande = new Commande(_ => PageActive.Ouvrir());
        _pageActive = Pages[0];
        _pageActive.Ouvrir();
    }

    /// <summary>Demande de fermeture de la session, par exemple après une restauration.</summary>
    public event Action? Deconnexion;

    public Administrateur Admin { get; }
    public string RoleTexte => RoleVM.Nom(Admin.Role);
    public string NomGroupe { get; private set; }
    public IReadOnlyList<Page> Pages { get; }
    public ICommand ActualiserCommande { get; }

    public Page PageActive
    {
        get => _pageActive;
        set
        {
            if (value is null || value == _pageActive) return;
            value.Ouvrir();
            Definir(ref _pageActive, value);
        }
    }
}

public sealed class TableauBordVM(Services services, IDialogue dialogue, Action<Parametres> parametresLus) : Page(services, dialogue)
{
    public override string Titre => "Tableau de bord";

    public string ProchaineDate { get; private set; } = "";
    public string ProchainDetail { get; private set; } = "";
    public string NombreMembres { get; private set; } = "";
    public string CollecteMois { get; private set; } = "";
    public string CollecteDetail { get; private set; } = "";
    public string EnCaisse { get; private set; } = "";
    public string TitreGraphique { get; private set; } = "";
    public IReadOnlyList<Barre> Graphique { get; private set; } = [];
    public IReadOnlyList<string> Alertes { get; private set; } = [];
    public bool AucuneAlerte => Alertes.Count == 0;

    protected override void Charger()
    {
        parametresLus(Parametres);
        var prochaine = Services.Reunions.LireProchaine();
        var jours = prochaine.Date.DayNumber - Aujourdhui.DayNumber;
        ProchaineDate = Calendrier.DateLongue(prochaine.Date);
        ProchainDetail = $"{Calendrier.Horaire}, " + jours switch { 0 => "aujourd'hui", 1 => "demain", _ => $"dans {jours} jours" };

        NombreMembres = Services.Membres.Lister(false).Count.ToString(Calendrier.Culture);

        var totaux = Services.Cotisations.ListerTotaux(Aujourdhui.Year);
        var mois = totaux[Aujourdhui.Month - 1];
        CollecteMois = Argent(mois.Collecte);
        CollecteDetail = $"sur {Argent(mois.Attendu)} attendus en {Calendrier.NomMois(mois.Mois).ToLower(Calendrier.Culture)}";
        Graphique = Barre.Cotisations(totaux, Parametres.Devise);
        TitreGraphique = $"Cotisations de {Aujourdhui.Year}, mois par mois : {Argent(totaux.Sum(t => t.Collecte))}";
        EnCaisse = Argent(Services.Caisse.LireSolde().EnCaisse);

        var absents = Services.Reunions.ListerAssiduite().Where(a => a.Niveau == NiveauAssiduite.NeVientPlus).ToList();
        var retards = Services.Reunions.ChercherPoints("", true).Where(p => p.Point.Echeance < Aujourdhui).ToList();
        // À faire, selon le rôle : ce qui attend une réponse vient en premier.
        bool A(Role r) => Services.Moi.Role == Role.President || Services.Moi.Role == r;
        string N(int n, string un, string plusieurs) => n == 0 ? "" : $"{n} {(n > 1 ? plusieurs : un)}";
        var aFaire = new[]
        {
            jours == 0 && A(Role.Secretaire) ? "Réunion aujourd'hui : ouvrez la page Réunions pour l'émargement" : "",
            A(Role.Tresorier) ? N(Services.Cotisations.ListerPaiementsDeclares().Count, "paiement Orange Money à confirmer", "paiements Orange Money à confirmer") : "",
            A(Role.Secretaire) ? N(Services.Membres.ListerInscriptions().Count, "inscription à valider", "inscriptions à valider") : "",
            A(Role.Secretaire) ? N(Services.Reunions.ListerAbsencesAnnoncees().Count, "absence annoncée à excuser", "absences annoncées à excuser") : "",
            A(Role.Secretaire) ? N(Services.Membres.ListerCorrections().Count, "correction de coordonnées à valider", "corrections de coordonnées à valider") : "",
            A(Role.Tresorier) ? N(Services.Cotisations.ListerRetards().Count, "membre en retard de cotisation", "membres en retard de cotisation") : ""
        }.Where(x => x != "");
        Alertes =
        [
            .. aFaire,
            .. absents.Select(a => $"{a.NomComplet} ({a.Code}) : {a.AbsencesConsecutives} absences de suite"),
            .. retards.Select(p => $"Décision en retard, prévue le {Calendrier.DateCourte(p.Point.Echeance!.Value)} : {p.Point.Titre}")
        ];
        NotifierTout();
    }
}
