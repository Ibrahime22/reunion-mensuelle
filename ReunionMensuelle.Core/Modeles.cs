namespace ReunionMensuelle.Core;

/// <summary>Erreur à montrer telle quelle à l'utilisateur (saisie invalide, règle non respectée, accès refusé).</summary>
public class ErreurMetier(string message) : Exception(message);

/// <summary>La session a expiré ou le compte a été désactivé : il faut se reconnecter.</summary>
public sealed class ErreurSession() : ErreurMetier("Votre session a expiré. Déconnectez-vous, puis reconnectez-vous.");

/// <summary>Le mot de passe est bon, mais le compte demande aussi le code de l'application d'authentification.</summary>
public sealed class ErreurCodeRequis() : ErreurMetier("Entrez le code à 6 chiffres de votre application d'authentification.");

/// <summary>Le vérificateur des comptes voit tout mais ne peut rien modifier.</summary>
public enum Role { President = 0, Tresorier = 1, Secretaire = 2, Verificateur = 3 }

public enum StatutReunion { Planifiee = 0, Terminee = 1, Annulee = 2 }

public enum StatutPresence { Absent = 0, Present = 1, Excuse = 2 }

public enum NiveauAssiduite { Regulier, ASurveiller, NeVientPlus }

public sealed class Membre
{
    public long Id { get; set; }
    /// <summary>Identifiant unique : première lettre du nom + 5 chiffres (ex. D00042). Attribué à l'inscription.</summary>
    public string Code { get; set; } = "";
    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Courriel { get; set; } = "";
    public string Quartier { get; set; } = "";
    public string Commune { get; set; } = "";
    public string Pays { get; set; } = "Guinée";
    public DateOnly DateInscription { get; set; }
    /// <summary>Null tant que la personne est membre.</summary>
    public DateOnly? DateDepart { get; set; }
    public decimal CotisationMensuelle { get; set; }
    /// <summary>Le membre n'a pas WhatsApp : les rappels lui sont envoyés par SMS.</summary>
    public bool SansWhatsapp { get; set; }
    /// <summary>Langue des messages envoyés au membre : « fr » ou « en ».</summary>
    public string Langue { get; set; } = "fr";

    public bool EstActif => DateDepart is null;
    public string NomComplet => $"{Prenom} {Nom}".Trim();
}

public sealed record PresenceHistorique(DateOnly Date, StatutPresence Statut, string Motif);

public sealed record Reunion(long Id, DateOnly Date, StatutReunion Statut, string Lieu)
{
    public int Annee => Date.Year;
    public int Mois => Date.Month;
}

/// <summary>Présence d'un membre à une réunion. Statut null = pas encore saisie.</summary>
public sealed record LignePresence(long MembreId, string Code, string NomComplet, StatutPresence? Statut, string Motif);

public sealed record TauxReunion(int Mois, int Presents, int Total);

public sealed record PointDebattu(
    long Id, long ReunionId, string Titre, int Minutes, string Discussion, string Decision,
    string Responsable, DateOnly? Echeance, bool Fait);

public sealed record PointTrouve(PointDebattu Point, DateOnly DateReunion);

public sealed record LigneAssiduite(
    long MembreId, string Code, string NomComplet, string Telephone, string Pays,
    int AbsencesConsecutives, int Presents, int Absents, int Excuses,
    DateOnly? DernierePresence, NiveauAssiduite Niveau)
{
    public int Total => Presents + Absents + Excuses;
    public double? Taux => Total == 0 ? null : (double)Presents / Total;
}

/// <summary>Situation d'un membre pour un mois de cotisation.</summary>
public sealed record LigneCotisation(
    long MembreId, string Code, string NomComplet, int Annee, int Mois, decimal Du, decimal Paye, DateOnly? DernierPaiement)
{
    public decimal Reste => Math.Max(0, Du - Paye);

    public string Statut =>
        Paye > 0 && Paye >= Du ? "Payée"
        : Du == 0 ? "Exempté"
        : Paye > 0 ? "Partielle"
        : "Non payée";
}

public sealed record TotalMois(int Mois, decimal Collecte, decimal Attendu)
{
    public decimal Reste => Math.Max(0, Attendu - Collecte);
}

/// <summary>Un paiement reçu. Un versement annulé reste visible, mais ne compte plus.</summary>
public sealed record Versement(
    long Id, long MembreId, int Annee, int Mois, decimal Montant, DateOnly Date, string Mode, string Auteur, bool Annule, string Reference = "");

public sealed record Retard(
    long MembreId, string Code, string NomComplet, string Telephone, string Courriel, string Pays, int NombreMois, decimal Montant);

/// <summary>APiece : une photo de la facture ou du reçu est jointe.</summary>
public sealed record Operation(long Id, DateOnly Date, bool EstEntree, string Libelle, decimal Montant, string Auteur, bool Annule, bool APiece = false,
    string Categorie = "", string Origine = "");

/// <summary>Catégories proposées pour ranger les opérations ; on peut en écrire d'autres.</summary>
public static class Categories
{
    public const string Amendes = "Amendes", Prets = "Prêts", Remboursements = "Remboursements de prêts", Aides = "Aides aux membres", Collectes = "Collectes";
    public static readonly string[] Proposees =
        ["Fêtes et cérémonies", Aides, "Matériel", "Location de salle", "Transport", "Communication", Prets, Remboursements, Amendes, Collectes, "Dons reçus", "Autre"];
}

/// <summary>Budget d'une catégorie pour une année, comparé à ce qui a été réellement dépensé.</summary>
public sealed record LigneBudget(string Categorie, decimal Prevu, decimal Depense)
{
    public decimal Reste => Prevu - Depense;
    public double? Part => Prevu == 0 ? null : (double)(Depense / Prevu);
}

/// <summary>Amende d'un membre (absence non excusée, retard…). Payée = entrée dans la caisse.</summary>
public sealed record Amende(long Id, long MembreId, string Code, string NomComplet, DateOnly Date, string Motif, decimal Montant,
    DateOnly? PayeeLe, bool Annulee, long? ReunionId)
{
    public bool Due => !Annulee && PayeeLe is null;
}

/// <summary>Une échéance de remboursement d'un prêt.</summary>
public sealed record Echeance(int Annee, int Mois, decimal Montant, decimal Paye)
{
    public bool Reglee => Paye >= Montant;
}

/// <summary>Prêt accordé à un membre, remboursé en « NombreMois » échéances à partir du mois suivant.</summary>
public sealed record Pret(long Id, long MembreId, string Code, string NomComplet, DateOnly Date, decimal Montant, int NombreMois, string Motif,
    decimal Rembourse, bool Annule, List<Echeance> Echeancier, List<Remboursement> Remboursements)
{
    public decimal Reste => Annule ? 0 : Math.Max(0, Montant - Rembourse);
    public bool Solde => !Annule && Reste == 0;
}

public sealed record Remboursement(long Id, DateOnly Date, decimal Montant);

/// <summary>Document du groupe (statuts, règlement intérieur…), lisible par chaque membre depuis sa page.</summary>
public sealed record DocumentGroupe(long Id, string Titre, string Type, DateOnly Date, int Taille);

/// <summary>Photo (JPEG, PNG) ou PDF d'une facture, joint à une opération de caisse.</summary>
public sealed record PieceJointe(string Type, byte[] Donnees);

public enum ChoixVote { Pour = 0, Contre = 1, Abstention = 2 }

/// <summary>Vote sur un point. En ligne : depuis la page personnelle des membres. Salle : compté à main levée.</summary>
public sealed record Vote(
    long Id, long PointId, string TitrePoint, string Question, bool Ouvert,
    int PourEnLigne, int ContreEnLigne, int AbstentionEnLigne, int PourSalle, int ContreSalle, int AbstentionSalle)
{
    public int Pour => PourEnLigne + PourSalle;
    public int Contre => ContreEnLigne + ContreSalle;
    public int Abstention => AbstentionEnLigne + AbstentionSalle;
    public int Votants => Pour + Contre + Abstention;
    public string Resultat => Votants == 0 ? "Aucun vote" : Pour > Contre ? "Adopté" : Pour < Contre ? "Rejeté" : "Égalité";
    public string Resume => $"{Question} : pour {Pour}, contre {Contre}, abstention {Abstention}. {Resultat}{(Ouvert ? " (vote en cours)" : "")}.";
}

/// <summary>Dépense exceptionnelle prévue (en plus des dépenses habituelles), pour la prévision de fin d'année.</summary>
public sealed record DepensePrevue(long Id, int Annee, int Mois, string Libelle, decimal Montant);

/// <summary>Solde de la caisse à la fin d'un mois : réel pour les mois passés, prévu ensuite.</summary>
public sealed record MoisPrevision(int Mois, decimal Solde, bool Prevu);

/// <summary>Argent qu'on aura à la fin de l'année si le rythme actuel continue.</summary>
public sealed record Prevision(
    int Annee, decimal SoldeActuel, decimal CotisationsAVenir, double TauxPaiement, decimal AutresEntreesAVenir,
    decimal DepensesHabituellesAVenir, decimal DepensesPrevuesAVenir, decimal SoldeFinAnnee, int MoisObserves,
    List<MoisPrevision> Mois, List<DepensePrevue> DepensesPrevues);

/// <summary>Argent de la réunion depuis sa création. « Avant » = totaux par année, d'avant le logiciel.</summary>
public sealed record Solde(decimal CollecteAvant, decimal DepensesAvant, decimal Cotisations, decimal AutresEntrees, decimal Depenses)
{
    public decimal AnneesAvant => CollecteAvant - DepensesAvant;
    public decimal EnCaisse => AnneesAvant + Cotisations + AutresEntrees - Depenses;
}

/// <summary>Totaux d'une année saisis à la main, pour la période d'avant le logiciel.</summary>
public sealed record SaisieAnnee(int Annee, decimal Collecte, decimal Depenses);

/// <summary>Une année complète : totaux saisis à la main + opérations du logiciel. Solde = à la fin de l'année.</summary>
public sealed record BilanAnnee(
    int Annee, decimal CollecteAvant, decimal DepensesAvant, decimal EntreesLogiciel, decimal DepensesLogiciel, decimal Solde, bool SaisiePossible)
{
    public decimal Entrees => CollecteAvant + EntreesLogiciel;
    public decimal Depenses => DepensesAvant + DepensesLogiciel;
}

/// <summary>Argent reçu et dépensé pendant un mois, selon la date réelle. Solde = à la fin du mois.</summary>
public sealed record BilanMois(int Mois, decimal Entrees, decimal Depenses, decimal Solde);

/// <summary>DoubleAuthentification : la connexion demande aussi un code à 6 chiffres (application d'authentification).</summary>
public sealed record Administrateur(long Id, string Identifiant, string NomComplet, Role Role, bool Actif, bool DoubleAuthentification = false);

public sealed record EntreeJournal(DateTime Quand, string Auteur, string Action, string Detail);

/// <summary>AmendeAbsence : donnée automatiquement à chaque absence non excusée (0 = pas d'amende). AmendeRetard : montant proposé pour un retard.</summary>
public sealed record Parametres(
    string NomGroupe, string Devise, int SeuilAbsences, DateOnly PremiereUtilisation, decimal AmendeAbsence = 0, decimal AmendeRetard = 0)
{
    /// <summary>PremiereUtilisation : premier mois suivi en détail. Avant, seuls des totaux par année sont saisis.</summary>
    public static readonly Parametres ParDefaut = new("Thierno Samba", "GNF", 3, Calendrier.DebutMois(DateOnly.FromDateTime(DateTime.UtcNow)));
}

/// <summary>Résultat d'une connexion. Le jeton n'est utilisé qu'avec un serveur.</summary>
public sealed record Session(string Jeton, Administrateur Admin);

// ---------- Version 6 ----------

/// <summary>Somme demandée à tous les membres pour un événement (décès, mariage, naissance…). MontantParMembre = 0 : chacun donne ce qu'il veut.</summary>
public sealed record Collecte(long Id, string Titre, string Motif, DateOnly Date, decimal MontantParMembre, DateOnly? Echeance, bool Cloturee, bool Annulee,
    decimal Recu, int Donateurs, int Membres)
{
    public decimal Attendu => MontantParMembre * Membres;
    public bool Ouverte => !Cloturee && !Annulee;
}

public sealed record LigneCollecte(long MembreId, string Code, string NomComplet, string Telephone, string Pays, bool SansWhatsapp, string Langue, decimal Attendu, decimal Donne)
{
    public decimal Reste => Math.Max(0, Attendu - Donne);
}

public sealed record Don(long Id, long CollecteId, string Collecte, long MembreId, string Code, string NomComplet, DateOnly Date, decimal Montant,
    string Mode, string Reference, string Auteur, bool Annule);

/// <summary>Message du bureau affiché en haut de la page de chaque membre jusqu'à la date de fin.</summary>
public sealed record Annonce(long Id, DateOnly Date, string Titre, string Texte, DateOnly? Jusquau, string Auteur, bool Retiree)
{
    public bool Visible(DateOnly aujourdhui) => !Retiree && (Jusquau is null || Jusquau >= aujourdhui);
}

/// <summary>Un poste du bureau tenu par une personne, de Debut à Fin (null : en cours).</summary>
public sealed record Mandat(long Id, string Poste, string Nom, long? MembreId, DateOnly Debut, DateOnly? Fin)
{
    public bool EnCours => Fin is null;
}

public sealed record Candidature(string Poste, long MembreId);

public static class Postes
{
    public static readonly string[] Proposes = ["Président", "Vice-président", "Trésorier", "Trésorier adjoint", "Secrétaire", "Secrétaire adjoint", "Vérificateur des comptes", "Chargé de communication"];
}

/// <summary>État du serveur, vu par le président dans Paramètres.</summary>
public sealed record EtatServeur(DateTime Demarrage, string Version, DateTime? DerniereCopie, bool? DerniereCopieReussie, string Message, bool AlerteCourriel);
