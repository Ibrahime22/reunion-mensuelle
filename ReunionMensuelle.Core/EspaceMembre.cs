using System.Security.Cryptography;
using System.Text;

namespace ReunionMensuelle.Core;

/// <summary>Ce qu'un membre voit sur sa page personnelle : ses propres données, en lecture seule.</summary>
public sealed record PageMembre(
    string NomGroupe, string Devise, string NomComplet, string Code, decimal CotisationMensuelle,
    DateOnly ProchaineReunion, string Lieu, List<string> OrdreDuJour,
    List<LigneCotisation> Compte, List<VersementMembre> Versements, List<PresenceHistorique> Presences,
    List<VoteMembre> Votes, List<Amende> Amendes, List<Pret> Prets, List<DocumentGroupe> Documents,
    List<Annonce> Annonces, List<CollecteMembre> Collectes, List<Mandat> Bureau, string Langue,
    string NomPere = "", string Photo = "", bool ACompte = false, bool MotDePasseProvisoire = false, bool Connecte = false,
    Coordonnees? Coordonnees = null, string NumeroPaiement = "", List<PaiementDeclare>? PaiementsDeclares = null, CorrectionDemandee? Correction = null,
    List<ReunionAVenir>? ReunionsAVenir = null, List<ReunionPassee>? ReunionsPassees = null, DateOnly? DateInscription = null,
    Dictionary<string, DateOnly>? DatesReunions = null, DateOnly? PayeJusquA = null);

/// <summary>Une collecte ouverte, vue par un membre : ce qui est demandé et ce qu'il a déjà donné.</summary>
public sealed record CollecteMembre(long Id, string Titre, string Motif, DateOnly Date, DateOnly? Echeance, decimal Demande, decimal Donne);

/// <summary>Vote ouvert, avec le choix du membre s'il a déjà voté (il peut le changer tant que le vote est ouvert).</summary>
public sealed record VoteMembre(long Id, string TitrePoint, string Question, ChoixVote? MonChoix);

public sealed record VersementMembre(DateOnly Date, int Annee, int Mois, decimal Montant, string Mode, long Id = 0, string Reference = "");

public static class EspaceMembre
{
    /// <summary>128 bits au hasard : impossible à deviner. Seule l'empreinte est gardée dans la base.</summary>
    internal static string NouveauJeton() => Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();

    internal static string Empreinte(string jeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));

    /// <summary>La page du membre à qui appartient ce code, ou null si le code est inconnu ou fermé.</summary>
    public static PageMembre? Lire(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var id = MembreDuLien(bd, jeton, maintenant);
        if (id == 0) return null;
        // Un rôle sans droit d'écriture sur l'argent suffit : ici, on ne fait que lire.
        var s = Services.SurPlace(bd, new Administrateur(0, "", "Page personnelle", Role.Secretaire, true), maintenant);
        if (s.Membres.Lister(false).FirstOrDefault(m => m.Id == id) is not { } m) return null;
        var p = s.Admins.LireParametres();
        var prochaine = s.Reunions.LireProchaine();
        var compte = s.Cotisations.LireCompte(id);
        var versements = s.Cotisations.ListerVersements(id).Where(v => !v.Annule).ToList();
        var dateReunion = DocumentsReunion.DatesReunions(s);
        var dates = compte.Select(x => (x.Annee, x.Mois)).Concat(versements.Select(v => (v.Annee, v.Mois))).Distinct()
            .ToDictionary(x => $"{x.Annee:0000}-{x.Mois:00}", x => dateReunion(x.Annee, x.Mois));
        return new PageMembre(p.NomGroupe, p.Devise, m.NomComplet, m.Code, m.CotisationMensuelle,
            prochaine.Date, prochaine.Lieu, s.Reunions.ListerPoints(prochaine.Id).Select(x => x.Titre).ToList(),
            compte,
            versements.Select(v => new VersementMembre(v.Date, v.Annee, v.Mois, v.Montant, v.Mode, v.Id, v.Reference)).ToList(),
            s.Membres.LirePresences(id),
            ReunionService.LireVotes(bd, "WHERE v.ouvert = 1").Select(v => new VoteMembre(v.Id, v.TitrePoint, v.Question,
                bd.Lire("SELECT choix FROM bulletin WHERE vote_id = $v AND membre_id = $m", l => (ChoixVote?)l.GetInt32(0), ("$v", v.Id), ("$m", id))
                    .FirstOrDefault())).ToList(),
            CaisseService.LireAmendes(bd, "WHERE a.membre_id = $m AND a.annulee = 0", ("$m", id)),
            CaisseService.LirePrets(bd, "WHERE p.membre_id = $m AND p.annule = 0", ("$m", id)),
            s.Admins.ListerDocuments(),
            s.Admins.ListerAnnonces(false),
            CaisseService.LireCollectes(bd, "WHERE c.cloturee = 0 AND c.annulee = 0").Select(k => (k, CaisseService.LignesCollecte(bd, k).FirstOrDefault(l => l.MembreId == id)))
                .Where(x => x.Item2 is not null).Select(x => new CollecteMembre(x.k.Id, x.k.Titre, x.k.Motif, x.k.Date, x.k.Echeance, x.Item2!.Attendu, x.Item2.Donne)).ToList(),
            s.Admins.ListerMandats().Where(x => x.EnCours).ToList(),
            m.Langue, m.NomPere, Photos.EnAdresse(s.Membres.LirePhoto(id)), m.ACompte,
            bd.Nombre("SELECT COUNT(*) FROM compte_membre WHERE membre_id = $m AND provisoire = 1", ("$m", id)) > 0,
            ComptesMembres.EstSession(bd, jeton, maintenant),
            new Coordonnees(m.Telephone, m.Courriel, m.Quartier, m.Commune, m.Pays, m.Langue, m.SansWhatsapp),
            p.NumeroPaiement,
            DemandesMembres.LirePaiements(bd, "WHERE d.membre_id = $m", ("$m", id)).Take(10).ToList(),
            // La demande en attente, ou la dernière réponse si elle date de moins de 30 jours.
            DemandesMembres.LireCorrections(bd, "WHERE d.membre_id = $m", ("$m", id)).OrderByDescending(x => x.Id)
                .FirstOrDefault(x => x.Statut == StatutDemande.EnAttente || x.Quand > maintenant().AddDays(-30)),
            ReunionsAVenir(bd, s, id, m, maintenant),
            ReunionsPassees(s, m, maintenant),
            m.DateInscription,
            dates,
            PayeJusquA(compte, DateOnly.FromDateTime(maintenant()), dateReunion));
    }

    /// <summary>Date de la réunion du dernier mois payé d'avance (sans trou depuis le mois courant), ou null.</summary>
    internal static DateOnly? PayeJusquA(List<LigneCotisation> compte, DateOnly aujourdhui, Func<int, int, DateOnly> dateReunion)
    {
        var parPeriode = compte.ToDictionary(x => Calendrier.Periode(x.Annee, x.Mois));
        int? dernier = null;
        for (var periode = Calendrier.Periode(aujourdhui); parPeriode.TryGetValue(periode, out var l) && l.Paye > 0 && l.Reste == 0; periode++) dernier = periode;
        if (dernier is not { } d || d <= Calendrier.Periode(aujourdhui)) return null; // rien d'avance au-delà du mois courant
        var (annee, mois) = Calendrier.DepuisPeriode(d);
        return dateReunion(annee, mois);
    }

    private static List<ReunionAVenir> ReunionsAVenir(BaseDeDonnees bd, Services s, long id, Membre m, Func<DateTime> maintenant)
    {
        var aujourdhui = DateOnly.FromDateTime(maintenant());
        var absences = DemandesMembres.LireAbsences(bd, "WHERE a.membre_id = $m", ("$m", id)).ToDictionary(a => a.ReunionId);
        return s.Reunions.ListerAnnee(aujourdhui.Year).Concat(s.Reunions.ListerAnnee(aujourdhui.Year + 1))
            .Where(r => r.Statut == StatutReunion.Planifiee && r.Date >= aujourdhui).Take(3)
            .Select(r => new ReunionAVenir(r.Id, r.Date, r.Lieu, absences.GetValueOrDefault(r.Id))).ToList();
    }

    /// <summary>Les 12 dernières réunions terminées, avec leurs décisions (procès-verbal téléchargeable).</summary>
    private static List<ReunionPassee> ReunionsPassees(Services s, Membre m, Func<DateTime> maintenant)
    {
        var annee = DateOnly.FromDateTime(maintenant()).Year;
        return s.Reunions.ListerAnnee(annee).Concat(s.Reunions.ListerAnnee(annee - 1))
            .Where(r => r.Statut == StatutReunion.Terminee).OrderByDescending(r => r.Date).Take(12)
            .Select(r => new ReunionPassee(r.Id, r.Date, r.Lieu, s.Reunions.ListerPoints(r.Id).Where(x => x.Decision != "")
                .Select(x => new DecisionMembre(x.Titre, x.Decision, x.Responsable, x.Echeance, x.Fait)).ToList())).ToList();
    }

    /// <summary>Reçu d'un paiement de cotisation (tous les mois payés le même jour, de la même façon), pour le membre lui-même.</summary>
    public static byte[]? Recu(BaseDeDonnees bd, string jeton, long versementId, Func<DateTime> maintenant)
    {
        var id = MembreDuLien(bd, jeton, maintenant);
        if (id == 0) return null;
        var s = Services.SurPlace(bd, new Administrateur(0, "", "Page personnelle", Role.Verificateur, true), maintenant);
        var tous = s.Cotisations.ListerVersements(id).Where(v => !v.Annule).ToList();
        if (tous.FirstOrDefault(v => v.Id == versementId) is not { } choisi) return null;
        var lot = tous.Where(v => v.Date == choisi.Date && v.Mode == choisi.Mode && v.Reference == choisi.Reference && v.Auteur == choisi.Auteur).OrderBy(v => v.Id).ToList();
        var membre = s.Membres.Lister(true).First(m => m.Id == id);
        return DocumentsReunion.Recu(s.Admins.LireParametres(), membre, lot, membre.Langue, DocumentsReunion.DatesReunions(s));
    }

    /// <summary>Un document du groupe, pour un membre qui a un lien valable.</summary>
    public static PieceJointe? Document(BaseDeDonnees bd, string jeton, long id, Func<DateTime> maintenant) =>
        MembreDuLien(bd, jeton, maintenant) == 0 ? null
            : Services.SurPlace(bd, new Administrateur(0, "", "Page personnelle", Role.Secretaire, true), maintenant).Admins.LireDocument(id);

    /// <summary>Le membre actif à qui appartient ce lien secret ou cette session (identifiant et mot de passe), ou 0.</summary>
    internal static long MembreDuLien(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        if (string.IsNullOrWhiteSpace(jeton) || jeton.Length > 128) return 0;
        var lien = bd.Nombre(
            "SELECT l.membre_id FROM lien_membre l JOIN membre m ON m.id = l.membre_id WHERE l.empreinte = $e AND m.date_depart IS NULL",
            ("$e", Empreinte(jeton.Trim())));
        return lien != 0 ? lien : ComptesMembres.MembreDeSession(bd, jeton, maintenant);
    }

    private static Contexte Contexte(BaseDeDonnees bd, string auteur, Func<DateTime> maintenant) =>
        new(bd, new Administrateur(0, "", auteur, Role.Secretaire, true), maintenant);

    // ---------- Vote en ligne ----------

    /// <summary>Enregistre (ou change) le vote d'un membre. Renvoie un message à lui montrer.</summary>
    public static string Voter(BaseDeDonnees bd, string jeton, long voteId, ChoixVote choix, Func<DateTime> maintenant)
    {
        var membre = MembreDuLien(bd, jeton, maintenant);
        if (membre == 0) throw new ErreurMetier("Ce lien ne fonctionne plus. Reconnectez-vous ou demandez un nouveau lien au secrétaire.");
        if (!Enum.IsDefined(choix)) throw new ErreurMetier("Choisissez pour, contre ou abstention.");
        var vote = ReunionService.LireVotes(bd, "WHERE v.id = $id", ("$id", voteId)).FirstOrDefault();
        if (vote is not { Ouvert: true }) throw new ErreurMetier("Ce vote est fermé.");
        var c = Contexte(bd, "Vote en ligne", maintenant);
        // Le journal garde la trace du vote, sans le choix : le vote reste secret.
        c.Executer("Vote en ligne", $"{vote.Question} : un membre a voté", new Requete(
            "INSERT INTO bulletin (vote_id, membre_id, choix, quand) VALUES ($v, $m, $c, $q) "
            + "ON CONFLICT (vote_id, membre_id) DO UPDATE SET choix = excluded.choix, quand = excluded.quand",
            ("$v", voteId), ("$m", membre), ("$c", (int)choix),
            ("$q", maintenant().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture))));
        return $"Votre vote est enregistré : {choix switch { ChoixVote.Pour => "pour", ChoixVote.Contre => "contre", _ => "abstention" }}.";
    }

    // ---------- Émargement par code QR ----------

    /// <summary>Le code affiché change toutes les 30 secondes : une photo envoyée à un absent ne sert plus à rien.</summary>
    public const int DureeCode = 30;

    private static Reunion ReunionDuJour(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        var s = Services.SurPlace(bd, new Administrateur(0, "", "", Role.Secretaire, true), maintenant);
        var aujourdhui = DateOnly.FromDateTime(maintenant());
        return s.Reunions.ListerAnnee(aujourdhui.Year).FirstOrDefault(r => r.Date == aujourdhui && r.Statut == StatutReunion.Planifiee)
            ?? throw new ErreurMetier("L'émargement n'est possible que le jour de la réunion, tant qu'elle n'est pas terminée.");
    }

    private static string Code(string secret, long reunionId, long fenetre) => Convert.ToHexString(
        HMACSHA256.HashData(Convert.FromHexString(secret), Encoding.UTF8.GetBytes($"{reunionId}:{fenetre}")))[..16].ToLowerInvariant();

    private static long Fenetre(Func<DateTime> maintenant) =>
        new DateTimeOffset(DateTime.SpecifyKind(maintenant(), DateTimeKind.Utc)).ToUnixTimeSeconds() / DureeCode;

    /// <summary>Code à afficher en QR pour la réunion du jour (le secret est créé au premier appel).</summary>
    public static string CodeEmargement(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        lock (bd.Verrou)
        {
            var r = ReunionDuJour(bd, maintenant);
            bd.Executer("INSERT OR IGNORE INTO emargement (reunion_id, secret) VALUES ($r, $s)",
                ("$r", r.Id), ("$s", Convert.ToHexString(RandomNumberGenerator.GetBytes(32))));
            var secret = bd.Lire("SELECT secret FROM emargement WHERE reunion_id = $r", l => l.GetString(0), ("$r", r.Id)).First();
            return Code(secret, r.Id, Fenetre(maintenant));
        }
    }

    private static bool Egal(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));

    /// <summary>Note le membre présent s'il montre un code QR encore valable. Renvoie un message à lui montrer.</summary>
    public static string Emarger(BaseDeDonnees bd, string jeton, string code, Func<DateTime> maintenant)
    {
        var membre = MembreDuLien(bd, jeton, maintenant);
        if (membre == 0) throw new ErreurMetier("Connectez-vous d'abord à votre espace (ou ouvrez votre lien personnel), puis scannez à nouveau le code.");
        var r = ReunionDuJour(bd, maintenant);
        var secret = bd.Lire("SELECT secret FROM emargement WHERE reunion_id = $r", l => l.GetString(0), ("$r", r.Id)).FirstOrDefault();
        var fenetre = Fenetre(maintenant);
        var donne = (code ?? "").Trim().ToLowerInvariant();
        // Le code en cours ou le précédent : laisse le temps de scanner.
        if (secret is null || !(Egal(donne, Code(secret, r.Id, fenetre)) || Egal(donne, Code(secret, r.Id, fenetre - 1))))
            throw new ErreurMetier("Ce code a expiré. Scannez le code affiché maintenant dans la salle.");
        var s = new ReunionService(Contexte(bd, "Émargement QR", maintenant));
        var ligne = s.ListerPresences(r.Id).FirstOrDefault(p => p.MembreId == membre)
            ?? throw new ErreurMetier("Vous n'étiez pas encore membre à la date de cette réunion.");
        if (ligne.Statut == StatutPresence.Present) return $"{ligne.NomComplet}, votre présence était déjà notée. Bonne réunion !";
        s.DefinirPresence(r.Id, membre, StatutPresence.Present, "");
        return $"Merci {ligne.NomComplet}, votre présence est notée. Bonne réunion !";
    }
}
