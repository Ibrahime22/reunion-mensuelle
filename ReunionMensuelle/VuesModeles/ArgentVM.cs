using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public sealed class CotisationLigneVM(LigneCotisation ligne, string devise) : Observable
{
    private string _montantSaisi = ligne.Reste > 0 ? Montant.Nombre(ligne.Reste) : "";

    public LigneCotisation Ligne => ligne;
    public string Code => ligne.Code;
    public string NomComplet => ligne.NomComplet;
    public string Du => Montant.Afficher(ligne.Du, devise);
    public string Paye => Montant.Afficher(ligne.Paye, devise);
    public string Reste => ligne.Reste == 0 ? "–" : Montant.Afficher(ligne.Reste, devise);
    public string Statut => ligne.Statut;
    public string DernierPaiement => ligne.DernierPaiement is { } d ? Calendrier.DateCourte(d) : "–";
    public bool ResteAPayer => ligne.Reste > 0;
    public string MontantSaisi { get => _montantSaisi; set => Definir(ref _montantSaisi, value); }
}

public sealed record LigneBilan(TotalMois T, string Devise)
{
    public string Mois => Calendrier.NomMois(T.Mois);
    public string Attendu => Montant.Afficher(T.Attendu, Devise);
    public string Collecte => Montant.Afficher(T.Collecte, Devise);
    public string Reste => Montant.Afficher(T.Reste, Devise);
}

public sealed record LigneRetard(Retard R, string Devise)
{
    public string Code => R.Code;
    public string NomComplet => R.NomComplet;
    public string Telephone => R.Telephone;
    public int NombreMois => R.NombreMois;
    public string Montant => Core.Montant.Afficher(R.Montant, Devise);
}

public sealed class CotisationsVM : Page
{
    private int _annee, _mois;
    private string _recherche = "";
    private List<CotisationLigneVM> _toutes = [];
    private List<TotalMois> _totaux = [];

    public CotisationsVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        AnneePrecedente = Cmd(() => ChangerAnnee(-1));
        AnneeSuivante = Cmd(() => ChangerAnnee(1));
        EncaisserCommande = Cmd<CotisationLigneVM>(Encaisser);
        DossierCommande = Cmd<CotisationLigneVM>(l => OuvrirDossier(l.Ligne.MembreId));
        DossierRetardCommande = Cmd<LigneRetard>(l => OuvrirDossier(l.R.MembreId));
        RappelCommande = Cmd<LigneRetard>(l => Dialogue.OuvrirLien(Rappels.LienWhatsApp(l.R.Telephone, l.R.Pays, Rappels.Cotisation(Parametres, l.R, LangueDe(l.R.MembreId)))));
        ExporterCommande = Cmd(() => Dialogue.EnregistrerFichier($"reunion-{_annee}.xlsx", DocumentsReunion.ClasseurAnnee(Services, _annee), true));
    }

    public override string Titre => "Cotisations";
    public override bool PeutEcrire => ARole(Role.Tresorier);
    public ICommand AnneePrecedente { get; }
    public ICommand AnneeSuivante { get; }
    public ICommand EncaisserCommande { get; }
    public ICommand DossierCommande { get; }
    public ICommand DossierRetardCommande { get; }
    public ICommand RappelCommande { get; }
    public ICommand ExporterCommande { get; }

    public IReadOnlyList<string> NomsMois { get; } = Enumerable.Range(1, 12).Select(Calendrier.NomMois).ToList();
    public IReadOnlyList<string> ModesPaiement => Modes;
    public int Annee => _annee;
    public DateTime? DateVersement { get; set; }
    public string Mode { get; set; } = Modes[0];

    public int IndexMois
    {
        get => _mois - 1;
        set
        {
            if (value < 0 || value == _mois - 1) return;
            _mois = value + 1;
            Essayer(Recharger);
        }
    }

    public string Recherche
    {
        get => _recherche;
        set { if (Definir(ref _recherche, value)) Notifier(nameof(Lignes)); }
    }

    public IReadOnlyList<CotisationLigneVM> Lignes => _toutes.Where(l => Texte.Contient($"{l.Code} {l.NomComplet}", Recherche)).ToList();
    public IReadOnlyList<LigneRetard> Retards { get; private set; } = [];
    public IReadOnlyList<Barre> Graphique { get; private set; } = [];
    public IReadOnlyList<LigneBilan> Bilan { get; private set; } = [];

    private TotalMois TotalCourant => _totaux.Count == 0 ? new(1, 0, 0) : _totaux[_mois - 1];
    public string TotalMoisTexte => Argent(TotalCourant.Collecte);
    public string AttenduMoisTexte => Argent(TotalCourant.Attendu);
    public string ResteMoisTexte => Argent(_toutes.Sum(l => l.Ligne.Reste));
    public string TitreGraphique => $"Somme cotisée par mois en {_annee} (total : {Argent(_totaux.Sum(t => t.Collecte))})";
    public string ResumeRetards => Retards.Count == 0
        ? "Tous les membres sont à jour."
        : $"Membres en retard : {Retards.Count}. Total à recevoir : {Argent(Retards.Sum(r => r.R.Montant))}.";

    protected override void Charger()
    {
        if (_annee == 0) (_annee, _mois) = (Aujourdhui.Year, Aujourdhui.Month);
        DateVersement ??= EnDateTime(Aujourdhui);
        Recharger();
    }

    private void ChangerAnnee(int delta)
    {
        if (_annee + delta < Parametres.PremiereUtilisation.Year || _annee + delta > Aujourdhui.Year + 2) return;
        _annee += delta;
        Recharger();
    }

    private void Recharger()
    {
        _toutes = Services.Cotisations.ListerMois(_annee, _mois).Select(l => new CotisationLigneVM(l, Parametres.Devise)).ToList();
        _totaux = Services.Cotisations.ListerTotaux(_annee);
        Graphique = Barre.Cotisations(_totaux, Parametres.Devise);
        Bilan = _totaux.Select(t => new LigneBilan(t, Parametres.Devise)).ToList();
        Retards = Services.Cotisations.ListerRetards().Select(r => new LigneRetard(r, Parametres.Devise)).ToList();
        NotifierTout();
    }

    private void Encaisser(CotisationLigneVM l)
    {
        Services.Cotisations.Verser(l.Ligne.MembreId, _annee, _mois, Montant.Lire(l.MontantSaisi), EnDate(DateVersement), Mode);
        Recharger();
    }

    private void OuvrirDossier(long membreId)
    {
        var membre = Services.Membres.Lister(true).FirstOrDefault(m => m.Id == membreId) ?? throw new ErreurMetier("Ce membre n'existe plus.");
        Dialogue.OuvrirDossier(new DossierVM(Services, Dialogue, membre, Parametres));
        Recharger();
    }
}

public sealed record LigneOperation(Operation O, string Devise)
{
    public string Date => Calendrier.DateCourte(O.Date);
    public string Libelle => O.Libelle;
    public string Entree => O.EstEntree ? Montant.Afficher(O.Montant, Devise) : "";
    public string Depense => O.EstEntree ? "" : Montant.Afficher(O.Montant, Devise);
    public string Auteur => O.Auteur;
    public string Etat => O.Annule ? "Annulée" : "Valide";
    public bool Valide => !O.Annule;
}

/// <summary>Une année du bilan. Les totaux d'avant le logiciel se saisissent à la main.</summary>
public sealed class LigneAnneeVM(BilanAnnee b, string devise, bool peutEcrire) : Observable
{
    private string _collecte = b.CollecteAvant == 0 ? "" : Montant.Nombre(b.CollecteAvant);
    private string _depenses = b.DepensesAvant == 0 ? "" : Montant.Nombre(b.DepensesAvant);

    public BilanAnnee B => b;
    public int Annee => b.Annee;
    public bool SaisiePossible => b.SaisiePossible && peutEcrire;
    public string Collecte { get => _collecte; set => Definir(ref _collecte, value); }
    public string DepensesSaisies { get => _depenses; set => Definir(ref _depenses, value); }
    public string EntreesLogiciel => Montant.Afficher(b.EntreesLogiciel, devise);
    public string DepensesLogiciel => Montant.Afficher(b.DepensesLogiciel, devise);
    public string Solde => Montant.Afficher(b.Solde, devise);

    /// <summary>Les montants saisis, ou null si rien n'a changé.</summary>
    public SaisieAnnee? Changement()
    {
        decimal Lire(string texte)
        {
            try
            {
                return string.IsNullOrWhiteSpace(texte) ? 0 : Montant.Lire(texte);
            }
            catch (ErreurMetier e)
            {
                throw new ErreurMetier($"Année {b.Annee} : {e.Message}");
            }
        }
        var s = new SaisieAnnee(b.Annee, Lire(_collecte), Lire(_depenses));
        return s.Collecte == b.CollecteAvant && s.Depenses == b.DepensesAvant ? null : s;
    }
}

public sealed record LigneMoisCaisse(BilanMois M, string Devise)
{
    public string Mois => Calendrier.NomMois(M.Mois);
    public string Entrees => Montant.Afficher(M.Entrees, Devise);
    public string Depenses => Montant.Afficher(M.Depenses, Devise);
    public string Solde => Montant.Afficher(M.Solde, Devise);
}

public sealed class CaisseVM : Page
{
    private int _annee;

    public CaisseVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        AnneePrecedente = Cmd(() => ChangerAnnee(-1));
        AnneeSuivante = Cmd(() => ChangerAnnee(1));
        AjouterCommande = Cmd(Ajouter);
        AnnulerCommande = Cmd<LigneOperation>(Annuler);
        EnregistrerAnneesCommande = Cmd(EnregistrerAnnees);
        FixerBudgetCommande = Cmd(() =>
        {
            Services.Caisse.FixerBudget(_annee, CategorieBudget, Montant.Lire(MontantBudget));
            (CategorieBudget, MontantBudget) = ("", "");
            Charger();
        });
        CreerCollecteCommande = Cmd(() =>
        {
            var id = Services.Caisse.CreerCollecte(TitreCollecte, MotifCollecte, Aujourdhui, Montant.Lire(string.IsNullOrWhiteSpace(MontantCollecte) ? "0" : MontantCollecte), null);
            (TitreCollecte, MotifCollecte, MontantCollecte) = ("", "", "");
            Charger();
            CollecteChoisie = Collectes.FirstOrDefault(k => k.K.Id == id);
            Dialogue.Information("La collecte est ouverte. Chaque don s'encaisse dans la liste des membres.");
        });
        DonnerCommande = Cmd<LigneDon>(l =>
        {
            if (CollecteChoisie is not { } k) return;
            var montant = Montant.Lire(string.IsNullOrWhiteSpace(MontantDon) ? Montant.Nombre(l.L.Reste) : MontantDon);
            if (!Dialogue.Confirmer($"Encaisser {Montant.Afficher(montant, Parametres.Devise)} de {l.Nom} pour « {k.Titre} » ({ModeDon}) ?")) return;
            Services.Caisse.Donner(k.K.Id, l.L.MembreId, Aujourdhui, montant, ModeDon, ReferenceDon);
            (MontantDon, ReferenceDon) = ("", "");
            var choisie = k.K.Id;
            Charger();
            CollecteChoisie = Collectes.FirstOrDefault(x => x.K.Id == choisie);
        });
        CloturerCommande = Cmd(() =>
        {
            if (CollecteChoisie is not { } k) return;
            Services.Caisse.CloturerCollecte(k.K.Id, !k.K.Cloturee);
            var choisie = k.K.Id;
            Charger();
            CollecteChoisie = Collectes.FirstOrDefault(x => x.K.Id == choisie);
        });
    }

    public override string Titre => "Caisse";
    public ICommand FixerBudgetCommande { get; }
    public ICommand CreerCollecteCommande { get; }
    public ICommand DonnerCommande { get; }
    public ICommand CloturerCommande { get; }
    public IReadOnlyList<LigneBudgetVM> Budget { get; private set; } = [];
    public string CategorieBudget { get; set; } = "";
    public string MontantBudget { get; set; } = "";
    public IReadOnlyList<string> CategoriesProposees => Categories.Proposees;
    public IReadOnlyList<LigneCollecteVM> Collectes { get; private set; } = [];
    private LigneCollecteVM? _collecte;
    public LigneCollecteVM? CollecteChoisie
    {
        get => _collecte;
        set
        {
            _collecte = value;
            Donateurs = value is null ? [] : Services.Caisse.LireCollecte(value.K.Id).Select(l => new LigneDon(l, Parametres.Devise)).ToList();
            NotifierTout();
        }
    }
    public IReadOnlyList<LigneDon> Donateurs { get; private set; } = [];
    public string TitreCollecte { get; set; } = "";
    public string MotifCollecte { get; set; } = "";
    public string MontantCollecte { get; set; } = "";
    public string MontantDon { get; set; } = "";
    public string ModeDon { get; set; } = Modes[0];
    public string ReferenceDon { get; set; } = "";
    public IReadOnlyList<string> ModesPaiement => Modes;
    public override bool PeutEcrire => ARole(Role.Tresorier);
    public ICommand AnneePrecedente { get; }
    public ICommand AnneeSuivante { get; }
    public ICommand AjouterCommande { get; }
    public ICommand AnnulerCommande { get; }
    public ICommand EnregistrerAnneesCommande { get; }
    public int Annee => _annee;
    public IReadOnlyList<LigneOperation> Lignes { get; private set; } = [];
    public string EnCaisse { get; private set; } = "";
    public string AnneesAvant { get; private set; } = "";
    public string Cotisations { get; private set; } = "";
    public string AutresEntrees { get; private set; } = "";
    public string Depenses { get; private set; } = "";

    public IReadOnlyList<LigneAnneeVM> Annees { get; private set; } = [];
    public IReadOnlyList<LigneMoisCaisse> Mois { get; private set; } = [];
    public IReadOnlyList<Barre> GraphiqueAnnees { get; private set; } = [];
    public IReadOnlyList<Barre> GraphiqueSoldeAnnees { get; private set; } = [];
    public IReadOnlyList<Barre> GraphiqueMois { get; private set; } = [];
    public IReadOnlyList<Barre> GraphiqueSoldeMois { get; private set; } = [];
    public string TitreAnnees => $"Argent reçu et dépensé par année, depuis {Calendrier.PremiereAnnee}";
    public string TitreSoldeAnnees => "Somme totale de la réunion à la fin de chaque année";
    public string TitreMois => $"Argent reçu et dépensé par mois en {_annee}";
    public string TitreSoldeMois => $"Somme totale de la réunion à la fin de chaque mois de {_annee}";
    public string ExplicationAnnees => "Inscrivez ce qui a été collecté et dépensé avant "
        + $"{Calendrier.MoisAnneeMinuscule(Parametres.PremiereUtilisation.Year, Parametres.PremiereUtilisation.Month)}, première utilisation du logiciel."
        + " La suite s'ajoute toute seule à chaque paiement et à chaque dépense.";

    public IReadOnlyList<string> Types { get; } = ["Dépense", "Entrée d'argent"];
    public int IndexType { get; set; }
    public DateTime? Date { get; set; }
    public string Libelle { get; set; } = "";
    public string MontantSaisi { get; set; } = "";
    public string LibelleMontant => $"Montant ({Parametres.Devise})";

    protected override void Charger()
    {
        if (_annee == 0) _annee = Aujourdhui.Year;
        Date ??= EnDateTime(Aujourdhui);
        var s = Services.Caisse.LireSolde();
        AnneesAvant = Argent(s.AnneesAvant);
        (EnCaisse, Cotisations, AutresEntrees, Depenses) = (Argent(s.EnCaisse), Argent(s.Cotisations), Argent(s.AutresEntrees), Argent(s.Depenses));
        Lignes = Services.Caisse.Lister(_annee).Select(o => new LigneOperation(o, Parametres.Devise)).ToList();

        var annees = Services.Caisse.ListerAnnees();
        Annees = annees.Select(a => new LigneAnneeVM(a, Parametres.Devise, PeutEcrire)).ToList();
        GraphiqueAnnees = annees.Select(a => Barre.Argent(a.Annee.ToString(), a.Annee.ToString(), a.Entrees, a.Depenses, a.Solde, Parametres.Devise)).ToList();
        GraphiqueSoldeAnnees = annees.Select(a => Barre.Solde(a.Annee.ToString(), $"Fin {a.Annee}", a.Solde, Parametres.Devise)).ToList();

        var mois = Services.Caisse.ListerMois(_annee);
        Mois = mois.Select(m => new LigneMoisCaisse(m, Parametres.Devise)).ToList();
        GraphiqueMois = mois.Select(m => Barre.Argent(Barre.Abrege(m.Mois), Calendrier.MoisAnnee(_annee, m.Mois), m.Entrees, m.Depenses, m.Solde, Parametres.Devise)).ToList();
        GraphiqueSoldeMois = mois.Select(m => Barre.Solde(Barre.Abrege(m.Mois), "Fin " + Calendrier.MoisAnneeMinuscule(_annee, m.Mois), m.Solde, Parametres.Devise)).ToList();
        Budget = Services.Caisse.ListerBudget(_annee).Select(b => new LigneBudgetVM(b, Parametres.Devise)).ToList();
        Collectes = Services.Caisse.ListerCollectes().Select(k => new LigneCollecteVM(k, Parametres.Devise)).ToList();
        _collecte = null;
        Donateurs = [];
        NotifierTout();
    }

    private void ChangerAnnee(int delta)
    {
        if (_annee + delta < Parametres.PremiereUtilisation.Year || _annee + delta > Aujourdhui.Year) return;
        _annee += delta;
        Charger();
    }

    private void Ajouter()
    {
        var date = EnDate(Date);
        Services.Caisse.Ajouter(date, IndexType == 1, Libelle, Montant.Lire(MontantSaisi));
        (Libelle, MontantSaisi) = ("", "");
        _annee = date.Year;
        Charger();
    }

    private void EnregistrerAnnees()
    {
        var changements = Annees.Select(a => a.Changement()).OfType<SaisieAnnee>().ToList();
        if (changements.Count == 0) throw new ErreurMetier("Aucun montant n'a changé.");
        Services.Caisse.EnregistrerAnnees(changements);
        Charger();
        Dialogue.Information($"Les montants sont enregistrés.\n\nSomme totale de la réunion : {EnCaisse}");
    }

    private void Annuler(LigneOperation l)
    {
        if (!Dialogue.Confirmer($"Annuler l'opération « {l.Libelle} » ?\n\nElle restera visible, mais ne comptera plus.")) return;
        Services.Caisse.Annuler(l.O.Id);
        Charger();
    }
}

public sealed record LigneBudgetVM(LigneBudget B, string Devise)
{
    public string Categorie => B.Categorie == "" ? "À classer" : B.Categorie;
    public string Prevu => B.Prevu == 0 ? "–" : Montant.Afficher(B.Prevu, Devise);
    public string Depense => Montant.Afficher(B.Depense, Devise);
    public string Reste => B.Prevu == 0 ? "–" : Montant.Afficher(B.Reste, Devise);
    public string Utilise => B.Prevu == 0 ? "" : $"{Math.Round(B.Depense / B.Prevu * 100)} %";
    public bool Depasse => B.Prevu > 0 && B.Depense > B.Prevu;
}

public sealed record LigneCollecteVM(Collecte K, string Devise)
{
    public string Titre => K.Titre;
    public string Date => Calendrier.DateCourte(K.Date);
    public string Demande => K.MontantParMembre == 0 ? "Libre" : Montant.Afficher(K.MontantParMembre, Devise);
    public string Recu => Montant.Afficher(K.Recu, Devise);
    public string Donateurs => $"{K.Donateurs} sur {K.Membres}";
    public string Etat => K.Annulee ? "Annulée" : K.Cloturee ? "Close" : "Ouverte";
    public string TexteCloture => K.Cloturee ? "Rouvrir la collecte" : "Clore la collecte";
}

public sealed record LigneDon(LigneCollecte L, string Devise)
{
    public string Code => L.Code;
    public string Nom => L.NomComplet;
    public string Donne => L.Donne == 0 ? "–" : Montant.Afficher(L.Donne, Devise);
    public string Reste => L.Attendu == 0 ? "" : Montant.Afficher(L.Reste, Devise);
}
