using System.Reflection;
using System.Runtime.ExceptionServices;

namespace ReunionMensuelle.Core;

// Les écrans ne connaissent que ces interfaces. Elles sont exécutées soit sur place (un seul
// ordinateur), soit par le serveur. Ajouter une méthode ici suffit pour qu'elle soit
// disponible à distance. Toute méthode qui modifie des données DOIT porter [Reserve].

/// <summary>Rôles autorisés en plus du président, qui a tous les droits.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ReserveAttribute(params Role[] autres) : Attribute
{
    public bool Autorise(Role role) => role == Role.President || autres.Contains(role);
}

public interface IMembreService
{
    List<Membre> Lister(bool avecAnciens);
    /// <summary>Membres ayant le même nom complet ou le même téléphone.</summary>
    List<Membre> Doublons(long id, string prenom, string nom, string telephone);
    List<PresenceHistorique> LirePresences(long membreId);
    [Reserve(Role.Secretaire)] Membre Enregistrer(Membre membre);
    /// <summary>Change seulement la cotisation mensuelle, à partir du mois courant.</summary>
    [Reserve(Role.Tresorier, Role.Secretaire)] void ModifierCotisation(long id, decimal montant);
    [Reserve(Role.Secretaire)] void MarquerDepart(long id);
    [Reserve(Role.Secretaire)] void Reintegrer(long id);
    /// <summary>Crée le code secret de la page personnelle du membre. L'ancien code cesse de fonctionner.</summary>
    [Reserve(Role.Tresorier, Role.Secretaire)] string CreerLien(long id);
    [Reserve(Role.Tresorier, Role.Secretaire)] void SupprimerLien(long id);
    /// <summary>Vide si le membre peut être supprimé, sinon la raison.</summary>
    string LireBlocageSuppression(long id);
    /// <summary>Seulement pour une personne inscrite par erreur, sans aucun historique.</summary>
    [Reserve(Role.Secretaire)] void SupprimerInscription(long id);

    // ---------- Version 6.1 ----------
    /// <summary>Photo de profil (JPEG, PNG ou WebP), ou null.</summary>
    byte[]? LirePhoto(long id);
    [Reserve(Role.Secretaire)] void ChangerPhoto(long id, byte[] image);
    [Reserve(Role.Secretaire)] void SupprimerPhoto(long id);
    /// <summary>Donne un mot de passe provisoire au membre (oublié, ou pas de smartphone). Réservé au président.</summary>
    [Reserve] string ReinitialiserMotDePasse(long id);
    /// <summary>Crée un lien d'inscription à envoyer par WhatsApp ou SMS ; il sert une fois, pendant 30 jours.</summary>
    [Reserve(Role.Secretaire)] Invitation Inviter(string nom, string telephone);
    /// <summary>Inscriptions faites en ligne, en attente de validation.</summary>
    List<Inscription> ListerInscriptions();
    byte[]? LirePhotoInscription(long id);
    [Reserve(Role.Secretaire)] Membre AccepterInscription(long id, decimal cotisation);
    [Reserve(Role.Secretaire)] void RefuserInscription(long id, string motif);
    /// <summary>Corrections de coordonnées demandées par les membres depuis leur espace.</summary>
    List<CorrectionDemandee> ListerCorrections();
    [Reserve(Role.Secretaire)] void AccepterCorrection(long id);
    [Reserve(Role.Secretaire)] void RefuserCorrection(long id, string motif);

    // ---------- Version 6.3 ----------
    /// <summary>Lit le fichier Excel d'inscription (modèle du logiciel) et vérifie chaque ligne, sans rien enregistrer.</summary>
    List<LigneImport> LireImport(byte[] fichier);
    /// <summary>Inscrit d'un coup les lignes sans erreur du fichier Excel. Renvoie le nombre de membres inscrits.</summary>
    [Reserve(Role.Secretaire)] int Importer(byte[] fichier);
}

public interface IReunionService
{
    List<Reunion> ListerAnnee(int annee);
    /// <summary>La réunion en cours ou à venir ; elle reste « prochaine » jusqu'à 10 h le jour même.</summary>
    Reunion LireProchaine();
    Reunion? LireDerniereTerminee();
    List<LignePresence> ListerPresences(long reunionId);
    List<PointDebattu> ListerPoints(long reunionId);
    List<PointTrouve> ChercherPoints(string recherche, bool decisionsAFaire);
    List<LigneAssiduite> ListerAssiduite();
    List<TauxReunion> ListerTaux(int annee);
    [Reserve(Role.Secretaire)] void DefinirLieu(long id, string lieu);
    [Reserve(Role.Secretaire)] void Deplacer(long id, DateOnly date);
    [Reserve(Role.Secretaire)] void Terminer(long id);
    [Reserve(Role.Secretaire)] void Annuler(long id);
    [Reserve(Role.Secretaire)] void Rouvrir(long id);
    [Reserve(Role.Secretaire)] void DefinirPresence(long reunionId, long membreId, StatutPresence statut, string motif);
    [Reserve(Role.Secretaire)] void MarquerResteCommePresent(long reunionId);
    [Reserve(Role.Secretaire)] long AjouterPoint(long reunionId, string titre, int minutes);
    [Reserve(Role.Secretaire)] void ModifierPoint(PointDebattu point);
    [Reserve(Role.Secretaire)] void SupprimerPoint(long id);
    /// <summary>Votes des points d'une réunion.</summary>
    List<Vote> ListerVotes(long reunionId);
    /// <summary>Ouvre un vote : les membres votent depuis leur page personnelle tant qu'il est ouvert.</summary>
    [Reserve(Role.Secretaire)] long OuvrirVote(long pointId, string question);
    [Reserve(Role.Secretaire)] void FermerVote(long voteId);
    [Reserve(Role.Secretaire)] void RouvrirVote(long voteId);
    /// <summary>Voix comptées à main levée dans la salle, ajoutées aux votes en ligne.</summary>
    [Reserve(Role.Secretaire)] void CompterSalle(long voteId, int pour, int contre, int abstention);
    [Reserve(Role.Secretaire)] void SupprimerVote(long voteId);
    /// <summary>Absences annoncées d'avance par les membres, à accepter (absence excusée) ou refuser.</summary>
    List<AbsenceAnnoncee> ListerAbsencesAnnoncees();
    [Reserve(Role.Secretaire)] void AccepterAbsence(long id);
    [Reserve(Role.Secretaire)] void RefuserAbsence(long id, string motif);
}

public interface ICotisationService
{
    List<LigneCotisation> ListerMois(int annee, int mois);
    List<TotalMois> ListerTotaux(int annee);
    /// <summary>Tous les mois dus ou payés par un membre, du plus ancien au plus récent.</summary>
    List<LigneCotisation> LireCompte(long membreId);
    List<Versement> ListerVersements(long membreId);
    List<Retard> ListerRetards();
    [Reserve(Role.Tresorier)] Versement Verser(long membreId, int annee, int mois, decimal montant, DateOnly date, string mode);
    /// <summary>Solde tous les mois d'une période. Renvoie les versements créés.</summary>
    [Reserve(Role.Tresorier)] List<Versement> VerserPeriode(long membreId, DateOnly premierMois, DateOnly dernierMois, DateOnly date, string mode);
    [Reserve(Role.Tresorier)] void AnnulerVersement(long id);
    /// <summary>Comme VerserPeriode, avec la référence de la transaction (Orange Money…), refusée si elle est déjà utilisée.</summary>
    [Reserve(Role.Tresorier)] List<Versement> EncaisserPeriode(long membreId, DateOnly premierMois, DateOnly dernierMois, DateOnly date, string mode, string reference);
    /// <summary>Paiements Orange Money ou Mobile Money déclarés par les membres, à confirmer.</summary>
    List<PaiementDeclare> ListerPaiementsDeclares();
    /// <summary>Encaisse le paiement déclaré (mêmes mois, même référence) ; le membre est prévenu.</summary>
    [Reserve(Role.Tresorier)] List<Versement> ConfirmerPaiement(long id);
    [Reserve(Role.Tresorier)] void RefuserPaiement(long id, string motif);
}

public interface ICaisseService
{
    List<Operation> Lister(int annee);
    Solde LireSolde();
    /// <summary>Toutes les années depuis la création de la réunion, avec le solde à la fin de chacune.</summary>
    List<BilanAnnee> ListerAnnees();
    /// <summary>Les mois d'une année suivis par le logiciel, jusqu'au mois courant.</summary>
    List<BilanMois> ListerMois(int annee);
    /// <summary>Enregistre les totaux d'avant le logiciel (remplace les montants précédents).</summary>
    [Reserve(Role.Tresorier)] void EnregistrerAnnees(List<SaisieAnnee> annees);
    [Reserve(Role.Tresorier)] void Ajouter(DateOnly date, bool estEntree, string libelle, decimal montant);
    /// <summary>Comme Ajouter, avec une catégorie (fêtes, aides, matériel…) pour le budget.</summary>
    [Reserve(Role.Tresorier)] void AjouterOperation(DateOnly date, bool estEntree, string libelle, decimal montant, string categorie);
    [Reserve(Role.Tresorier)] void Classer(long id, string categorie);
    /// <summary>Budget prévu et dépenses réelles de chaque catégorie pour une année.</summary>
    List<LigneBudget> ListerBudget(int annee);
    /// <summary>Fixe le budget d'une catégorie (0 le retire).</summary>
    [Reserve(Role.Tresorier)] void FixerBudget(int annee, string categorie, decimal montant);
    /// <summary>Amendes d'un membre, ou de tous les membres avec 0.</summary>
    List<Amende> ListerAmendes(long membreId);
    [Reserve(Role.Tresorier)] void AjouterAmende(long membreId, DateOnly date, string motif, decimal montant);
    /// <summary>Le paiement entre dans la caisse (catégorie « Amendes »).</summary>
    [Reserve(Role.Tresorier)] void PayerAmende(long id, DateOnly date, string mode);
    [Reserve(Role.Tresorier)] void AnnulerAmende(long id);
    /// <summary>Prêts d'un membre, ou de tous les membres avec 0, avec leur échéancier.</summary>
    List<Pret> ListerPrets(long membreId);
    /// <summary>L'argent prêté sort de la caisse ; il est remboursé en « mois » échéances à partir du mois suivant.</summary>
    [Reserve(Role.Tresorier)] long AccorderPret(long membreId, DateOnly date, decimal montant, int mois, string motif);
    [Reserve(Role.Tresorier)] void Rembourser(long pretId, DateOnly date, decimal montant);
    /// <summary>Seulement tant qu'aucun remboursement n'est enregistré.</summary>
    [Reserve(Role.Tresorier)] void AnnulerPret(long id);
    [Reserve(Role.Tresorier)] void Annuler(long id);
    /// <summary>Photo ou PDF de la facture d'une opération, ou null s'il n'y en a pas.</summary>
    PieceJointe? LirePiece(long operationId);
    /// <summary>Joint (ou remplace) la facture d'une opération : JPEG, PNG ou PDF, 5 Mo au plus.</summary>
    [Reserve(Role.Tresorier)] void JoindrePiece(long operationId, PieceJointe piece);
    [Reserve(Role.Tresorier)] void SupprimerPiece(long operationId);
    /// <summary>Solde prévu à la fin de l'année en cours, au rythme actuel.</summary>
    Prevision LirePrevision();
    [Reserve(Role.Tresorier)] void AjouterDepensePrevue(int annee, int mois, string libelle, decimal montant);
    [Reserve(Role.Tresorier)] void SupprimerDepensePrevue(long id);
    /// <summary>Collectes ponctuelles (décès, mariage, naissance…), les plus récentes d'abord.</summary>
    List<Collecte> ListerCollectes();
    /// <summary>Ce que chaque membre actif a donné à une collecte.</summary>
    List<LigneCollecte> LireCollecte(long id);
    List<Don> ListerDons(long collecteId);
    [Reserve(Role.Tresorier)] long CreerCollecte(string titre, string motif, DateOnly date, decimal montantParMembre, DateOnly? echeance);
    /// <summary>Le don entre dans la caisse (catégorie « Collectes »).</summary>
    [Reserve(Role.Tresorier)] void Donner(long collecteId, long membreId, DateOnly date, decimal montant, string mode, string reference);
    [Reserve(Role.Tresorier)] void AnnulerDon(long id);
    [Reserve(Role.Tresorier)] void CloturerCollecte(long id, bool cloturee);
    /// <summary>Seulement tant qu'aucun don n'est enregistré.</summary>
    [Reserve(Role.Tresorier)] void AnnulerCollecte(long id);
}

public interface IAdminService
{
    List<Administrateur> Lister();
    List<EntreeJournal> LireJournal(string recherche);
    Parametres LireParametres();
    /// <summary>Change le mot de passe du compte connecté.</summary>
    [Reserve(Role.Tresorier, Role.Secretaire, Role.Verificateur)] void ChangerMonMotDePasse(string actuel, string nouveau);
    [Reserve] void Creer(string identifiant, string nomComplet, Role role, string motDePasse);
    [Reserve] void Modifier(long id, Role role, bool actif);
    [Reserve] void ReinitialiserMotDePasse(long id, string motDePasse);
    [Reserve] void EnregistrerParametres(Parametres parametres);
    [Reserve] byte[] Sauvegarder();
    [Reserve] void Restaurer(byte[] sauvegarde);
    /// <summary>Documents du groupe (statuts, règlement…), que chaque membre voit sur sa page.</summary>
    List<DocumentGroupe> ListerDocuments();
    PieceJointe? LireDocument(long id);
    [Reserve(Role.Secretaire)] void AjouterDocument(string titre, PieceJointe piece);
    [Reserve(Role.Secretaire)] void SupprimerDocument(long id);
    /// <summary>Prépare la double authentification du compte connecté : renvoie l'adresse otpauth:// à scanner.</summary>
    [Reserve(Role.Tresorier, Role.Secretaire, Role.Verificateur)] string PreparerDoubleAuthentification();
    /// <summary>Active la double authentification si le code de l'application est bon.</summary>
    [Reserve(Role.Tresorier, Role.Secretaire, Role.Verificateur)] void ActiverDoubleAuthentification(string code);
    [Reserve(Role.Tresorier, Role.Secretaire, Role.Verificateur)] void DesactiverDoubleAuthentification(string motDePasse);
    /// <summary>Le président retire la double authentification d'un compte (téléphone perdu).</summary>
    [Reserve] void RetirerDoubleAuthentification(long id);
    /// <summary>Annonces du bureau ; « toutes » ajoute les annonces retirées et passées.</summary>
    List<Annonce> ListerAnnonces(bool toutes);
    [Reserve(Role.Secretaire)] long PublierAnnonce(string titre, string texte, DateOnly? jusquau);
    [Reserve(Role.Secretaire)] void RetirerAnnonce(long id);
    /// <summary>Le bureau, actuel et passé.</summary>
    List<Mandat> ListerMandats();
    [Reserve(Role.Secretaire)] long AjouterMandat(string poste, long membreId, string nom, DateOnly debut, DateOnly? fin);
    [Reserve(Role.Secretaire)] void TerminerMandat(long id, DateOnly fin);
    [Reserve(Role.Secretaire)] void SupprimerMandat(long id);
    /// <summary>Ajoute à une réunion un point et un vote par candidature (« Élire X comme trésorier ? »).</summary>
    [Reserve(Role.Secretaire)] void PreparerElection(long reunionId, List<Candidature> candidatures);
    /// <summary>Site d'essai seulement : efface tout sauf les comptes du bureau et remet les membres d'exemple.</summary>
    [Reserve(Role.Secretaire)] void RecommencerEssai();
}

public interface IConnexion
{
    bool PremierLancement();
    /// <summary>Crée le premier compte (président). Le code d'installation n'est exigé que par un serveur.</summary>
    Session CreerPremierCompte(string codeInstallation, string identifiant, string nomComplet, string motDePasse);
    /// <summary>Lève ErreurCodeRequis si le compte a la double authentification.</summary>
    Session Connecter(string identifiant, string motDePasse);
    Session ConnecterAvecCode(string identifiant, string motDePasse, string code);
}

/// <summary>Les services dont les écrans ont besoin, pour l'administrateur connecté.</summary>
public sealed class Services(
    IMembreService membres, IReunionService reunions, ICotisationService cotisations, ICaisseService caisse,
    IAdminService admins, Administrateur moi, Func<DateTime> maintenant)
{
    public IMembreService Membres { get; } = membres;
    public IReunionService Reunions { get; } = reunions;
    public ICotisationService Cotisations { get; } = cotisations;
    public ICaisseService Caisse { get; } = caisse;
    public IAdminService Admins { get; } = admins;
    public Administrateur Moi { get; } = moi;
    /// <summary>Adresse du site, quand le logiciel est relié à un serveur (pour les liens envoyés aux membres).</summary>
    public string? AdresseSite { get; init; }
    public DateOnly Aujourdhui => DateOnly.FromDateTime(maintenant());

    /// <summary>Services exécutés directement sur la base, avec contrôle du rôle à chaque appel.</summary>
    public static Services SurPlace(BaseDeDonnees bd, Administrateur moi, Func<DateTime> maintenant)
    {
        var c = new Contexte(bd, moi, maintenant);
        return new Services(
            Garde<IMembreService>.Proteger(new MembreService(c), moi.Role),
            Garde<IReunionService>.Proteger(new ReunionService(c), moi.Role),
            Garde<ICotisationService>.Proteger(new CotisationService(c), moi.Role),
            Garde<ICaisseService>.Proteger(new CaisseService(c), moi.Role),
            Garde<IAdminService>.Proteger(new AdminService(c), moi.Role),
            moi, maintenant);
    }

    public static readonly Type[] Interfaces =
        [typeof(IMembreService), typeof(IReunionService), typeof(ICotisationService), typeof(ICaisseService), typeof(IAdminService)];

    public object Trouver(Type contrat) =>
        contrat == typeof(IMembreService) ? Membres
        : contrat == typeof(IReunionService) ? Reunions
        : contrat == typeof(ICotisationService) ? Cotisations
        : contrat == typeof(ICaisseService) ? Caisse
        : contrat == typeof(IAdminService) ? Admins
        : throw new ArgumentException("Service inconnu.", nameof(contrat));
}

/// <summary>Ce dont chaque service a besoin : la base, la personne connectée et l'heure.</summary>
internal sealed record Contexte(BaseDeDonnees Bd, Administrateur Moi, Func<DateTime> Maintenant)
{
    public DateOnly Aujourdhui => DateOnly.FromDateTime(Maintenant());

    /// <summary>Exécute les requêtes et écrit l'action au journal, ensemble ou pas du tout.</summary>
    public void Executer(string action, string detail, params IEnumerable<Requete> requetes) =>
        Bd.ExecuterEnsemble([.. requetes, Journal(action, detail)]);

    public Requete Journal(string action, string detail) => new(
        "INSERT INTO journal (quand, auteur, action, detail) VALUES ($q, $a, $x, $d)",
        ("$q", Maintenant().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)),
        ("$a", Moi.NomComplet), ("$x", action), ("$d", detail));
}

/// <summary>Vérifie le rôle avant chaque appel, d'après l'attribut [Reserve] de l'interface.</summary>
public class Garde<T> : DispatchProxy where T : class
{
    private T _cible = null!;
    private Role _role;

    public static T Proteger(T cible, Role role)
    {
        var mandataire = Create<T, Garde<T>>()!;
        var garde = (Garde<T>)(object)mandataire;
        (garde._cible, garde._role) = (cible, role);
        return mandataire;
    }

    protected override object? Invoke(MethodInfo? methode, object?[]? arguments)
    {
        ArgumentNullException.ThrowIfNull(methode);
        if (methode.GetCustomAttribute<ReserveAttribute>() is { } regle && !regle.Autorise(_role))
            throw new ErreurMetier("Votre rôle ne permet pas cette action.");
        try
        {
            return methode.Invoke(_cible, arguments);
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(e.InnerException).Throw();
            throw;
        }
    }
}
