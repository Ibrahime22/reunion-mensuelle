using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public sealed class MembresVM : Page
{
    private string _recherche = "";
    private bool _avecAnciens;
    private Membre? _selection;
    private List<Membre> _tous = [];

    public MembresVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        NouveauCommande = Cmd(Nouveau);
        EnregistrerCommande = Cmd(Enregistrer);
        EnregistrerCotisationCommande = Cmd(EnregistrerCotisation);
        DepartCommande = Cmd(Depart);
        ReintegrerCommande = Cmd(() => { if (_selection is { } m) { Services.Membres.Reintegrer(m.Id); Recharger(m.Id); } });
        DossierCommande = Cmd(() => { if (_selection is { } m) Dialogue.OuvrirDossier(new DossierVM(Services, Dialogue, m, Parametres)); });
    }

    public override string Titre => "Membres";
    public override bool PeutEcrire => ARole(Role.Secretaire);
    public ICommand NouveauCommande { get; }
    public ICommand EnregistrerCommande { get; }
    public ICommand EnregistrerCotisationCommande { get; }
    public ICommand DepartCommande { get; }
    public ICommand ReintegrerCommande { get; }
    public ICommand DossierCommande { get; }

    public IReadOnlyList<Membre> Liste { get; private set; } = [];
    public string Compte => Liste.Count > 1 ? $"{Liste.Count} membres" : $"{Liste.Count} membre";

    public string Recherche
    {
        get => _recherche;
        set { if (Definir(ref _recherche, value)) Filtrer(); }
    }

    public bool AvecAnciens
    {
        get => _avecAnciens;
        set { if (Definir(ref _avecAnciens, value)) Essayer(() => Recharger(_selection?.Id)); }
    }

    public Membre? Selection
    {
        get => _selection;
        set
        {
            // La grille remet la sélection à null quand la liste est filtrée : on garde alors la fiche ouverte.
            if (value is null || ReferenceEquals(value, _selection)) return;
            _selection = value;
            Remplir(value);
        }
    }

    // ---------- Fiche ----------

    public string TitreFiche => _selection is null ? "Nouvelle inscription" : _selection.NomComplet;
    public string CodeFiche => _selection is null ? "L'identifiant sera attribué à l'inscription." : $"Identifiant : {_selection.Code}";
    public string TexteEnregistrer => _selection is null ? "Inscrire le membre" : "Enregistrer";
    public bool ASelection => _selection is not null;
    /// <summary>Le trésorier modifie la cotisation d'un membre, sans toucher au reste de la fiche.</summary>
    public bool CotisationSeule => !PeutEcrire && ARole(Role.Tresorier) && ASelection;
    public bool CotisationModifiable => PeutEcrire || CotisationSeule;
    public bool PeutPartir => _selection is { EstActif: true };
    public bool PeutRevenir => _selection is { EstActif: false };
    public string InfoDepart => _selection?.DateDepart is { } d ? $"A quitté le groupe le {Calendrier.DateCourte(d)}." : "";

    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Courriel { get; set; } = "";
    public bool SansWhatsapp { get; set; }
    /// <summary>0 : français, 1 : anglais (langue des messages et de la page du membre).</summary>
    public int IndexLangue { get; set; }
    public IReadOnlyList<string> Langues { get; } = ["Français", "Anglais"];
    public string Quartier { get; set; } = "";
    public string Commune { get; set; } = "";
    public string Pays { get; set; } = "";
    public DateTime? DateInscription { get; set; }
    public string Cotisation { get; set; } = "";
    public string LibelleCotisation => $"Cotisation mensuelle ({Parametres.Devise})";

    protected override void Charger() => Recharger(_selection?.Id);

    private void Recharger(long? idSelection)
    {
        _tous = Services.Membres.Lister(AvecAnciens);
        _selection = _tous.FirstOrDefault(m => m.Id == idSelection);
        Filtrer();
        if (_selection is null) Nouveau(); else Remplir(_selection);
    }

    private void Filtrer()
    {
        Liste = _tous.Where(m => Texte.Contient(
            $"{m.Code} {m.NomComplet} {m.Telephone} {Texte.Chiffres(m.Telephone)} {m.Quartier} {m.Commune} {m.Pays}", Recherche)).ToList();
        Notifier(nameof(Liste));
        Notifier(nameof(Compte));
        Notifier(nameof(Selection));
    }

    private void Nouveau()
    {
        _selection = null;
        Remplir(new Membre { DateInscription = Aujourdhui });
        Cotisation = ""; // le montant est propre à chaque membre : il doit être écrit à l'inscription
        Notifier(nameof(Cotisation));
    }

    private void Remplir(Membre m)
    {
        (Prenom, Nom, Telephone, Courriel, SansWhatsapp) = (m.Prenom, m.Nom, m.Telephone, m.Courriel, m.SansWhatsapp);
        (Quartier, Commune, Pays) = (m.Quartier, m.Commune, m.Pays);
        IndexLangue = m.Langue == "en" ? 1 : 0;
        DateInscription = EnDateTime(m.DateInscription);
        Cotisation = Montant.Nombre(m.CotisationMensuelle);
        NotifierTout();
    }

    private void Enregistrer()
    {
        var nouveau = _selection is null;
        var membre = new Membre
        {
            Id = _selection?.Id ?? 0, Prenom = Prenom, Nom = Nom, Telephone = Telephone, Courriel = Courriel, SansWhatsapp = SansWhatsapp, Langue = IndexLangue == 1 ? "en" : "fr",
            Quartier = Quartier, Commune = Commune, Pays = Pays,
            DateInscription = EnDate(DateInscription),
            CotisationMensuelle = LireCotisation()
        };
        if (nouveau && Services.Membres.Doublons(0, Prenom, Nom, Telephone) is { Count: > 0 } doublons
            && !Dialogue.Confirmer("Un membre semble déjà inscrit avec ce nom ou ce numéro :\n\n"
                + string.Join("\n", doublons.Take(5).Select(d => $"{d.Code}  {d.NomComplet}, {d.Telephone}" + (d.EstActif ? "" : " (ancien membre)")))
                + "\n\nInscrire quand même ?")) return;
        var enregistre = Services.Membres.Enregistrer(membre);
        // Après une inscription, la fiche redevient vide pour saisir la personne suivante.
        Recharger(nouveau ? null : enregistre.Id);
        if (nouveau) Dialogue.Information($"Inscription enregistrée : {enregistre.NomComplet}.\n\nIdentifiant : {enregistre.Code}");
    }

    private decimal LireCotisation() => string.IsNullOrWhiteSpace(Cotisation)
        ? throw new ErreurMetier("Écrivez le montant de la cotisation mensuelle de ce membre (0 s'il est exempté).")
        : Montant.Lire(Cotisation);

    private void EnregistrerCotisation()
    {
        if (_selection is not { } m) return;
        Services.Membres.ModifierCotisation(m.Id, LireCotisation());
        Recharger(m.Id);
        Dialogue.Information($"La cotisation de {m.NomComplet} est enregistrée. Le nouveau montant vaut à partir du mois en cours.");
    }

    private void Depart()
    {
        if (_selection is not { } m) return;
        if (!Dialogue.Confirmer($"{m.NomComplet} quitte le groupe ?\n\nSes présences et ses cotisations passées sont conservées.")) return;
        Services.Membres.MarquerDepart(m.Id);
        Recharger(m.Id);
    }
}

public sealed record LigneCompte(LigneCotisation L, string Devise)
{
    public string Mois => Calendrier.MoisAnnee(L.Annee, L.Mois);
    public string Du => Montant.Afficher(L.Du, Devise);
    public string Paye => Montant.Afficher(L.Paye, Devise);
    public string Statut => L.Statut;
}

public sealed record LigneVersement(Versement V, string Devise)
{
    public string Date => Calendrier.DateCourte(V.Date);
    public string Mois => Calendrier.MoisAnnee(V.Annee, V.Mois);
    public string Montant => Core.Montant.Afficher(V.Montant, Devise);
    public string Mode => V.Mode;
    public string Auteur => V.Auteur;
    public string Etat => V.Annule ? "Annulé" : "Valide";
    public bool Valide => !V.Annule;
}

public sealed record LignePresenceHistorique(PresenceHistorique P)
{
    public string Date => Calendrier.DateLongue(P.Date);
    public string Statut => P.Statut switch { StatutPresence.Present => "Présent", StatutPresence.Excuse => "Excusé", _ => "Absent" };
    public string Motif => P.Motif;
}

/// <summary>Dossier complet d'un membre : compte, versements et présences.</summary>
public sealed class DossierVM : Ecran
{
    private readonly Membre _membre;
    private readonly Parametres _parametres;

    public DossierVM(Services services, IDialogue dialogue, Membre membre, Parametres parametres) : base(services, dialogue)
    {
        (_membre, _parametres) = (membre, parametres);
        VerserCommande = Cmd(Verser);
        RecuCommande = Cmd<LigneVersement>(Recu);
        AnnulerCommande = Cmd<LigneVersement>(Annuler);
        PayerAmendeCommande = Cmd<LigneAmende>(a =>
        {
            if (!Dialogue.Confirmer($"Encaisser l'amende de {a.Montant} ({a.Motif}), payée le {Calendrier.DateCourte(EnDate(DateVersement))} par {Mode} ?")) return;
            Services.Caisse.PayerAmende(a.A.Id, EnDate(DateVersement), Mode);
            Charger();
        });
        RembourserCommande = Cmd<LignePret>(p =>
        {
            var montant = Montant.Lire(MontantRemboursement);
            if (!Dialogue.Confirmer($"Enregistrer un remboursement de {Montant.Afficher(montant, _parametres.Devise)} sur le prêt de {p.Montant} ?")) return;
            Services.Caisse.Rembourser(p.P.Id, EnDate(DateVersement), montant);
            MontantRemboursement = "";
            Charger();
        });
        AccorderPretCommande = Cmd(() =>
        {
            if (!int.TryParse(MoisPret, out var mois)) throw new ErreurMetier("Écrivez le nombre de mois, par exemple 6.");
            var montant = Montant.Lire(MontantPret);
            if (!Dialogue.Confirmer($"Prêter {Montant.Afficher(montant, _parametres.Devise)} à {_membre.NomComplet}, remboursés en {mois} mois ?\n\nL'argent sort de la caisse.")) return;
            Services.Caisse.AccorderPret(_membre.Id, EnDate(DateVersement), montant, mois, MotifPret);
            (MontantPret, MotifPret) = ("", "");
            Charger();
        });
        Annees = Enumerable.Range(parametres.PremiereUtilisation.Year, Aujourdhui.Year + 3 - parametres.PremiereUtilisation.Year).ToList();
        DateVersement = EnDateTime(Aujourdhui);
        Essayer(() => { Charger(); ProposerPeriode(); });
    }

    public ICommand VerserCommande { get; }
    public ICommand RecuCommande { get; }
    public ICommand AnnulerCommande { get; }
    public ICommand PayerAmendeCommande { get; }
    public ICommand RembourserCommande { get; }
    public ICommand AccorderPretCommande { get; }
    public IReadOnlyList<LigneAmende> Amendes { get; private set; } = [];
    public IReadOnlyList<LignePret> Prets { get; private set; } = [];
    /// <summary>Référence de la transaction Orange Money ou Mobile Money (facultative).</summary>
    public string Reference { get; set; } = "";
    public string MontantRemboursement { get; set; } = "";
    public string MontantPret { get; set; } = "";
    public string MoisPret { get; set; } = "6";
    public string MotifPret { get; set; } = "";

    public string Titre => $"{_membre.NomComplet} ({_membre.Code})";
    public string Coordonnees => $"{_membre.Telephone}, {_membre.Quartier}, {_membre.Commune}, {_membre.Pays}";
    public string Inscription => $"Membre depuis le {Calendrier.DateLongue(_membre.DateInscription)}"
        + (_membre.DateDepart is { } d ? $", parti le {Calendrier.DateLongue(d)}" : "");
    public bool PeutEncaisser => ARole(Role.Tresorier);

    public IReadOnlyList<LigneCompte> Compte { get; private set; } = [];
    public IReadOnlyList<LigneVersement> Versements { get; private set; } = [];
    public IReadOnlyList<LignePresenceHistorique> Presences { get; private set; } = [];
    public string ResumeRetard { get; private set; } = "";
    public string ResumePaye { get; private set; } = "";
    public string ResumePresences { get; private set; } = "";

    public IReadOnlyList<string> NomsMois { get; } = Enumerable.Range(1, 12).Select(Calendrier.NomMois).ToList();
    public IReadOnlyList<int> Annees { get; }
    public IReadOnlyList<string> ModesPaiement => Modes;
    public int DeMois { get; set; }
    public int DeAnnee { get; set; }
    public int AMois { get; set; }
    public int AAnnee { get; set; }
    public DateTime? DateVersement { get; set; }
    public string Mode { get; set; } = Modes[0];

    private void Charger()
    {
        var compte = Services.Cotisations.LireCompte(_membre.Id);
        Compte = compte.AsEnumerable().Reverse().Select(l => new LigneCompte(l, _parametres.Devise)).ToList();
        Versements = Services.Cotisations.ListerVersements(_membre.Id).Select(v => new LigneVersement(v, _parametres.Devise)).ToList();
        Presences = Services.Membres.LirePresences(_membre.Id).Select(p => new LignePresenceHistorique(p)).ToList();
        Amendes = Services.Caisse.ListerAmendes(_membre.Id).Select(a => new LigneAmende(a, _parametres.Devise)).ToList();
        Prets = Services.Caisse.ListerPrets(_membre.Id).Select(p => new LignePret(p, _parametres.Devise)).ToList();
        var dus = compte.Where(l => l.Reste > 0).ToList();
        ResumeRetard = dus.Count == 0 ? "À jour" : $"{Montant.Afficher(dus.Sum(l => l.Reste), _parametres.Devise)} ({dus.Count} mois)";
        ResumePaye = Montant.Afficher(compte.Sum(l => l.Paye), _parametres.Devise);
        ResumePresences = $"{Presences.Count(p => p.P.Statut == StatutPresence.Present)} sur {Presences.Count}";
        NotifierTout();
    }

    /// <summary>Propose de régler tout le retard : du plus ancien mois dû au mois courant.</summary>
    private void ProposerPeriode()
    {
        var premier = Compte.LastOrDefault(l => l.L.Reste > 0)?.L;
        (DeMois, DeAnnee) = premier is null ? (Aujourdhui.Month - 1, Aujourdhui.Year) : (premier.Mois - 1, premier.Annee);
        (AMois, AAnnee) = (Aujourdhui.Month - 1, Aujourdhui.Year);
        NotifierTout();
    }

    private void Verser()
    {
        var (de, a) = (new DateOnly(DeAnnee, DeMois + 1, 1), new DateOnly(AAnnee, AMois + 1, 1));
        if (!Dialogue.Confirmer($"Enregistrer le paiement complet de {_membre.NomComplet}, de {Calendrier.MoisAnneeMinuscule(de.Year, de.Month)} à {Calendrier.MoisAnneeMinuscule(a.Year, a.Month)} ?")) return;
        var versements = Services.Cotisations.EncaisserPeriode(_membre.Id, de, a, EnDate(DateVersement), Mode, Mode == "Comptant" ? "" : Reference);
        Reference = "";
        Charger();
        ProposerPeriode();
        if (Dialogue.Confirmer($"Paiement enregistré : {Montant.Afficher(versements.Sum(v => v.Montant), _parametres.Devise)} pour {versements.Count} mois.\n\nCréer le reçu ?"))
            EnregistrerRecu(versements);
    }

    private void Recu(LigneVersement l) => EnregistrerRecu([l.V]);

    private void EnregistrerRecu(IReadOnlyList<Versement> versements) => Dialogue.EnregistrerFichier(
        $"recu-{versements[0].Id:000000}-{_membre.Code}.pdf", DocumentsReunion.Recu(_parametres, _membre, versements, _membre.Langue), true);

    private void Annuler(LigneVersement l)
    {
        if (!Dialogue.Confirmer($"Annuler ce versement de {l.Montant} pour {Calendrier.MoisAnneeMinuscule(l.V.Annee, l.V.Mois)} ?\n\nIl restera visible dans le dossier, mais ne comptera plus.")) return;
        Services.Cotisations.AnnulerVersement(l.V.Id);
        Charger();
    }
}

public sealed record LigneAmende(Amende A, string Devise)
{
    public string Date => Calendrier.DateCourte(A.Date);
    public string Motif => A.Motif;
    public string Montant => Core.Montant.Afficher(A.Montant, Devise);
    public string Etat => A.Annulee ? "Annulée" : A.PayeeLe is null ? "Due" : "Payée";
    public bool Due => A.Due;
}

public sealed record LignePret(Pret P, string Devise)
{
    public string Date => Calendrier.DateCourte(P.Date);
    public string Montant => Core.Montant.Afficher(P.Montant, Devise);
    public string Reste => Core.Montant.Afficher(P.Reste, Devise);
    public string Motif => P.Motif;
    public string Echeance => P.Echeancier.FirstOrDefault(e => !e.Reglee) is { } e && !P.Annule
        ? $"{Calendrier.MoisAnnee(e.Annee, e.Mois)} : {Core.Montant.Afficher(e.Montant - e.Paye, Devise)}" : "";
    public string Etat => P.Annule ? "Annulé" : P.Reste == 0 ? "Remboursé" : "En cours";
    public bool EnCours => !P.Annule && P.Reste > 0;
}
