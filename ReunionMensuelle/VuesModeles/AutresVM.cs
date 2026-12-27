using System.Globalization;
using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public sealed record LigneAssiduiteVM(LigneAssiduite A)
{
    public string Code => A.Code;
    public string NomComplet => A.NomComplet;
    public string Telephone => A.Telephone;
    public int AbsencesConsecutives => A.AbsencesConsecutives;
    public int Presents => A.Presents;
    public int Absents => A.Absents;
    public int Excuses => A.Excuses;
    public string Taux => A.Taux?.ToString("P0", Calendrier.Culture) ?? "–";
    public string DernierePresence => A.DernierePresence is { } d ? Calendrier.DateCourte(d) : "–";
    public NiveauAssiduite Niveau => A.Niveau;
    public string NiveauTexte => A.Niveau switch
    {
        NiveauAssiduite.NeVientPlus => "Ne vient plus",
        NiveauAssiduite.ASurveiller => "À surveiller",
        _ => "Régulier"
    };
}

public sealed class AssiduiteVM : Page
{
    private bool _seulementAbsents;
    private int _annee;

    public AssiduiteVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        MessageCommande = Cmd<LigneAssiduiteVM>(l => Dialogue.OuvrirLien(Rappels.LienWhatsApp(l.A.Telephone, l.A.Pays, Rappels.Absence(Parametres, l.A, LangueDe(l.A.MembreId)))));
        AnneePrecedente = Cmd(() => ChangerAnnee(-1));
        AnneeSuivante = Cmd(() => ChangerAnnee(1));
    }

    public override string Titre => "Assiduité";
    public ICommand MessageCommande { get; }
    public ICommand AnneePrecedente { get; }
    public ICommand AnneeSuivante { get; }
    public IReadOnlyList<LigneAssiduiteVM> Lignes { get; private set; } = [];
    public IReadOnlyList<Barre> Graphique { get; private set; } = [];
    public int Annee => _annee;
    public string TitreGraphique => $"Part des membres présents à chaque réunion de {_annee}";
    public string Explication { get; private set; } = "";

    public bool SeulementAbsents
    {
        get => _seulementAbsents;
        set { if (Definir(ref _seulementAbsents, value)) Essayer(Charger); }
    }

    private void ChangerAnnee(int delta)
    {
        if (_annee + delta < Calendrier.PremiereAnnee || _annee + delta > Aujourdhui.Year) return;
        _annee += delta;
        Charger();
    }

    protected override void Charger()
    {
        if (_annee == 0) _annee = Aujourdhui.Year;
        var lignes = Services.Reunions.ListerAssiduite();
        Explication = $"« Ne vient plus » : plus de {Parametres.SeuilAbsences} réunions manquées de suite sans excuse."
            + $" Membres concernés : {lignes.Count(l => l.Niveau == NiveauAssiduite.NeVientPlus)}.";
        Lignes = lignes.Where(l => !SeulementAbsents || l.Niveau == NiveauAssiduite.NeVientPlus).Select(l => new LigneAssiduiteVM(l)).ToList();
        Graphique = Barre.Presences(Services.Reunions.ListerTaux(_annee));
        NotifierTout();
    }
}

public sealed class JournalVM : Page
{
    private string _recherche = "";

    public JournalVM(Services services, IDialogue dialogue) : base(services, dialogue) => ChercherCommande = Cmd(Charger);

    public override string Titre => "Journal des actions";
    public ICommand ChercherCommande { get; }
    public string Recherche { get => _recherche; set => Definir(ref _recherche, value); }
    public IReadOnlyList<EntreeJournal> Lignes { get; private set; } = [];

    protected override void Charger()
    {
        Lignes = Services.Admins.LireJournal(Recherche);
        NotifierTout();
    }
}

public sealed record RoleVM(Role Role)
{
    public static readonly IReadOnlyList<RoleVM> Tous = [new(Role.President), new(Role.Tresorier), new(Role.Secretaire), new(Role.Verificateur)];

    public string Texte => Role switch
    {
        Role.President => "Président : tous les droits",
        Role.Tresorier => "Trésorier : cotisations et caisse",
        Role.Verificateur => "Vérificateur des comptes : voit tout, ne modifie rien",
        _ => "Secrétaire : membres et réunions"
    };

    public static string Nom(Role role) => role switch { Role.President => "Président", Role.Tresorier => "Trésorier", Role.Verificateur => "Vérificateur des comptes", _ => "Secrétaire" };
}

public sealed record LigneAdmin(Administrateur A)
{
    public string NomComplet => A.NomComplet;
    public string Identifiant => A.Identifiant;
    public string Role => RoleVM.Nom(A.Role);
    public string Acces => A.Actif ? "Actif" : "Désactivé";
}

public sealed class AdministrateursVM : Page
{
    private LigneAdmin? _selection;

    public AdministrateursVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        ModifierCommande = Cmd(Modifier);
    }

    public override string Titre => "Administrateurs";
    public ICommand ModifierCommande { get; }
    public IReadOnlyList<LigneAdmin> Liste { get; private set; } = [];
    public IReadOnlyList<RoleVM> Roles => RoleVM.Tous;

    public string NomComplet { get; set; } = "";
    public string Identifiant { get; set; } = "";
    public RoleVM NouveauRole { get; set; } = RoleVM.Tous[2];

    /// <summary>Membres déjà inscrits : n'importe lequel peut recevoir un rôle (son nom et un identifiant sont remplis).</summary>
    public IReadOnlyList<Membre> Membres { get; private set; } = [];
    public Membre? MembreChoisi
    {
        get => null;
        set
        {
            if (value is null) return;
            NomComplet = value.NomComplet;
            Identifiant = Comptes.IdentifiantPropose(value, Liste.Select(a => a.Identifiant));
            NotifierTout();
        }
    }

    public LigneAdmin? Selection
    {
        get => _selection;
        set { if (value is not null && value != _selection) Choisir(value); }
    }

    public bool ASelection => _selection is not null;
    public string TitreSelection => _selection?.NomComplet ?? "";
    public RoleVM? RoleSelection { get; set; }
    public bool ActifSelection { get; set; }

    private void Choisir(LigneAdmin? ligne)
    {
        _selection = ligne;
        RoleSelection = ligne is null ? null : RoleVM.Tous.First(r => r.Role == ligne.A.Role);
        ActifSelection = ligne?.A.Actif ?? false;
        NotifierTout();
    }

    protected override void Charger()
    {
        var id = _selection?.A.Id;
        Liste = Services.Admins.Lister().Select(a => new LigneAdmin(a)).ToList();
        Membres = Services.Membres.Lister(false).OrderBy(m => m.NomComplet, StringComparer.Create(Calendrier.Culture, true)).ToList();
        Choisir(Liste.FirstOrDefault(a => a.A.Id == id));
    }

    private void Modifier()
    {
        if (_selection is not { } s || RoleSelection is null) return;
        Services.Admins.Modifier(s.A.Id, RoleSelection.Role, ActifSelection);
        Charger();
        Dialogue.Information("Les droits sont enregistrés.");
    }

    public bool Creer(string motDePasse, string confirmation) => Essayer(() =>
    {
        ParametresVM.VerifierConfirmation(motDePasse, confirmation);
        Services.Admins.Creer(Identifiant, NomComplet, NouveauRole.Role, motDePasse);
        (Identifiant, NomComplet) = ("", "");
        Charger();
    });

    public bool ReinitialiserMotDePasse(string motDePasse, string confirmation) => Essayer(() =>
    {
        if (_selection is not { } s) throw new ErreurMetier("Choisissez d'abord un administrateur dans la liste.");
        ParametresVM.VerifierConfirmation(motDePasse, confirmation);
        Services.Admins.ReinitialiserMotDePasse(s.A.Id, motDePasse);
        Dialogue.Information($"Le mot de passe de {s.NomComplet} est changé.");
    });
}

public sealed class ParametresVM : Page
{
    private readonly Action<Parametres> _apresEnregistrement;
    private readonly Action _deconnecter;

    public ParametresVM(Services services, IDialogue dialogue, Action<Parametres> apresEnregistrement, Action deconnecter) : base(services, dialogue)
    {
        (_apresEnregistrement, _deconnecter) = (apresEnregistrement, deconnecter);
        EnregistrerCommande = Cmd(Enregistrer);
        SauvegarderCommande = Cmd(() =>
        {
            if (Dialogue.EnregistrerFichier($"sauvegarde-reunion-{Calendrier.DateCourte(Aujourdhui)}.db", Services.Admins.Sauvegarder(), false))
                Dialogue.Information("La sauvegarde est enregistrée.");
        });
        RestaurerCommande = Cmd(Restaurer);
        AjouterDocumentCommande = Cmd(AjouterDocument);
        SupprimerDocumentCommande = Cmd<LigneDocument>(d =>
        {
            if (!Dialogue.Confirmer($"Retirer « {d.Titre} » ? Les membres ne le verront plus.")) return;
            Services.Admins.SupprimerDocument(d.D.Id);
            Charger();
        });
        PublierCommande = Cmd(() =>
        {
            Services.Admins.PublierAnnonce(TitreAnnonce, TexteAnnonce, FinAnnonce is null ? null : EnDate(FinAnnonce));
            (TitreAnnonce, TexteAnnonce, FinAnnonce) = ("", "", null);
            Charger();
            Dialogue.Information("L'annonce est publiée sur la page des membres.");
        });
        RetirerAnnonceCommande = Cmd<LigneAnnonce>(a =>
        {
            if (!Dialogue.Confirmer($"Retirer l'annonce « {a.Titre} » ?")) return;
            Services.Admins.RetirerAnnonce(a.A.Id);
            Charger();
        });
    }

    public override string Titre => "Paramètres";
    public bool PeutPublier => ARole(Role.Secretaire);
    public ICommand AjouterDocumentCommande { get; }
    public ICommand SupprimerDocumentCommande { get; }
    public ICommand PublierCommande { get; }
    public ICommand RetirerAnnonceCommande { get; }
    public IReadOnlyList<LigneDocument> Documents { get; private set; } = [];
    public IReadOnlyList<LigneAnnonce> Annonces { get; private set; } = [];
    public IReadOnlyList<LigneMandat> Bureau { get; private set; } = [];
    public string TitreDocument { get; set; } = "";
    public string TitreAnnonce { get; set; } = "";
    public string TexteAnnonce { get; set; } = "";
    public DateTime? FinAnnonce { get; set; }

    private void AjouterDocument()
    {
        if (string.IsNullOrWhiteSpace(TitreDocument)) throw new ErreurMetier("Écrivez d'abord le titre du document (par exemple « Statuts »).");
        if (Dialogue.ChoisirFichier("pdf") is not { } contenu) return;
        Services.Admins.AjouterDocument(TitreDocument, new PieceJointe("application/pdf", contenu));
        TitreDocument = "";
        Charger();
        Dialogue.Information("Le document est ajouté. Les membres le voient sur leur page.");
    }
    public override bool PeutEcrire => Services.Moi.Role == Role.President;
    public ICommand EnregistrerCommande { get; }
    public ICommand SauvegarderCommande { get; }
    public ICommand RestaurerCommande { get; }
    public string NomGroupe { get; set; } = "";
    public string Devise { get; set; } = "";
    public string Seuil { get; set; } = "";
    public string NumeroPaiement { get; set; } = "";
    public DateTime? PremiereUtilisation { get; set; }

    protected override void Charger()
    {
        var p = Parametres;
        (NomGroupe, Devise, Seuil) = (p.NomGroupe, p.Devise, p.SeuilAbsences.ToString(CultureInfo.InvariantCulture));
        NumeroPaiement = p.NumeroPaiement;
        PremiereUtilisation = EnDateTime(p.PremiereUtilisation);
        Documents = Services.Admins.ListerDocuments().Select(d => new LigneDocument(d)).ToList();
        Annonces = Services.Admins.ListerAnnonces(false).Select(a => new LigneAnnonce(a)).ToList();
        Bureau = Services.Admins.ListerMandats().Where(m => m.EnCours).Select(m => new LigneMandat(m)).ToList();
        NotifierTout();
    }

    private void Enregistrer()
    {
        if (!int.TryParse(Seuil, out var seuil)) throw new ErreurMetier("Le seuil d'absences doit être un nombre entier.");
        // Les montants des amendes se règlent sur le site : on les garde tels quels.
        var nouveaux = Services.Admins.LireParametres() with { NomGroupe = NomGroupe, Devise = Devise, SeuilAbsences = seuil, NumeroPaiement = NumeroPaiement.Trim(), PremiereUtilisation = Calendrier.DebutMois(EnDate(PremiereUtilisation)) };
        Services.Admins.EnregistrerParametres(nouveaux);
        Ouvrir();
        _apresEnregistrement(nouveaux);
        Dialogue.Information("Les paramètres sont enregistrés.");
    }

    private void Restaurer()
    {
        if (!Dialogue.Confirmer("Restaurer une sauvegarde remplace TOUTES les données actuelles, pour tous les administrateurs."
            + "\n\nUne copie de l'état actuel est gardée à côté des données. Continuer ?")) return;
        if (Dialogue.ChoisirFichier("db") is not { } contenu) return;
        Services.Admins.Restaurer(contenu);
        Dialogue.Information("La sauvegarde est restaurée. Reconnectez-vous avec un compte de cette sauvegarde.");
        _deconnecter();
    }

    internal static void VerifierConfirmation(string motDePasse, string confirmation)
    {
        if (motDePasse != confirmation) throw new ErreurMetier("Les deux mots de passe sont différents.");
    }

    public bool ChangerMonMotDePasse(string actuel, string nouveau, string confirmation) => Essayer(() =>
    {
        VerifierConfirmation(nouveau, confirmation);
        Services.Admins.ChangerMonMotDePasse(actuel, nouveau);
        Dialogue.Information("Votre mot de passe est changé.");
    });
}

public sealed record LigneDocument(DocumentGroupe D)
{
    public string Titre => D.Titre;
    public string Date => Calendrier.DateCourte(D.Date);
    public string Taille => $"{Math.Max(1, D.Taille / 1024)} Ko";
}

public sealed record LigneAnnonce(Annonce A)
{
    public string Titre => A.Titre;
    public string Texte => A.Texte;
    public string Date => Calendrier.DateCourte(A.Date);
    public string Jusquau => A.Jusquau is { } d ? Calendrier.DateCourte(d) : "";
}

public sealed record LigneMandat(Mandat M)
{
    public string Poste => M.Poste;
    public string Nom => M.Nom;
    public string Depuis => Calendrier.DateLongue(M.Debut);
}
