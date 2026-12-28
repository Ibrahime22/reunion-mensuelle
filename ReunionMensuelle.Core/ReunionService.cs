using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

internal sealed partial class ReunionService(Contexte c) : IReunionService
{
    public List<Reunion> ListerAnnee(int annee)
    {
        if (annee < Calendrier.PremiereAnnee || annee > c.Aujourdhui.Year + 5)
            throw new ErreurMetier($"Choisissez une année entre {Calendrier.PremiereAnnee} et {c.Aujourdhui.Year + 5}.");
        var reunions = Lire("WHERE date LIKE $a ORDER BY date", ("$a", $"{annee:0000}-%"));
        if (reunions.Count == 12) return reunions;
        // L'index unique par mois garantit qu'une réunion déplacée n'est pas recréée.
        c.Bd.ExecuterEnsemble(Enumerable.Range(1, 12).Select(mois => new Requete(
            "INSERT OR IGNORE INTO reunion (date) VALUES ($d)", ("$d", Iso(Calendrier.PremierDimanche(annee, mois))))));
        return Lire("WHERE date LIKE $a ORDER BY date", ("$a", $"{annee:0000}-%"));
    }

    public Reunion LireProchaine()
    {
        var maintenant = c.Maintenant();
        return ListerAnnee(maintenant.Year).Concat(ListerAnnee(maintenant.Year + 1))
            .First(r => r.Statut == StatutReunion.Planifiee && maintenant < r.Date.ToDateTime(Essai.Actif ? TimeOnly.MaxValue : Calendrier.HeureFin));
    }

    public Reunion? LireDerniereTerminee() => Lire("WHERE statut = 1 ORDER BY date DESC LIMIT 1").FirstOrDefault();

    private Reunion Trouver(long id) =>
        Lire("WHERE id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette réunion n'existe plus.");

    private List<Reunion> Lire(string suite, params (string, object?)[] parametres) => c.Bd.Lire(
        "SELECT id, date, statut, lieu FROM reunion " + suite,
        l => new Reunion(l.GetInt64(0), DepuisIso(l.GetString(1)), (StatutReunion)l.GetInt32(2), l.GetString(3)),
        parametres);

    private static string Nom(Reunion r) => "Réunion du " + Iso(r.Date);

    public void DefinirLieu(long id, string lieu) => c.Executer("Lieu d'une réunion", $"{Nom(Trouver(id))} : {lieu.Trim()}",
        new Requete("UPDATE reunion SET lieu = $l WHERE id = $id", ("$l", lieu.Trim()), ("$id", id)));

    public void Deplacer(long id, DateOnly date)
    {
        var r = Trouver(id);
        if (r.Statut != StatutReunion.Planifiee) throw new ErreurMetier("Seule une réunion planifiée peut être déplacée.");
        if ((date.Year, date.Month) != (r.Annee, r.Mois))
            throw new ErreurMetier("La nouvelle date doit rester dans le même mois, car il y a une réunion par mois.");
        if (date == r.Date) return;
        c.Executer("Réunion déplacée", $"{Nom(r)} → {Iso(date)}",
            new Requete("UPDATE reunion SET date = $d WHERE id = $id", ("$d", Iso(date)), ("$id", id)));
    }

    /// <summary>Clôt la réunion : tout membre sans présence saisie est compté absent.</summary>
    public void Terminer(long id)
    {
        var r = Trouver(id);
        if (r.Statut != StatutReunion.Planifiee) return;
        if (r.Date > c.Aujourdhui)
            throw new ErreurMetier("Cette réunion n'a pas encore eu lieu : elle ne peut pas être terminée.");
        var requetes = ListerPresences(id).Where(p => p.Statut is null)
            .Select(p => RequetePresence(id, p.MembreId, StatutPresence.Absent, "")).ToList();
        requetes.Add(new("UPDATE reunion SET statut = 1 WHERE id = $id", ("$id", id)));
        // Une réunion terminée ferme ses votes.
        requetes.Add(new("UPDATE vote SET ouvert = 0 WHERE point_id IN (SELECT id FROM point WHERE reunion_id = $id)", ("$id", id)));
        // Amende automatique pour chaque absence non excusée, si le groupe en a fixé une (Paramètres).
        var amende = ParametresEnBase.Lire(c.Bd).AmendeAbsence;
        var deja = c.Bd.Lire("SELECT membre_id FROM amende WHERE reunion_id = $r AND annulee = 0", l => l.GetInt64(0), ("$r", id)).ToHashSet();
        var nouvelles = amende <= 0 ? [] : ListerPresences(id).Where(p => p.Statut is null or StatutPresence.Absent && !deja.Contains(p.MembreId)).ToList();
        requetes.AddRange(nouvelles.Select(p => new Requete(
            "INSERT INTO amende (membre_id, date, motif, montant_cents, reunion_id) VALUES ($m, $d, $t, $c, $r)",
            ("$m", p.MembreId), ("$d", Iso(r.Date)), ("$t", $"Absence non excusée, réunion du {Iso(r.Date)}"), ("$c", Montant.EnCents(amende)), ("$r", id))));
        requetes.AddRange(nouvelles.Select(p => CaisseService.AvisAmende(c, p.MembreId, $"absence non excusée, réunion du {Iso(r.Date)}", amende)));
        // Une présence corrigée après coup annule l'amende pas encore payée.
        requetes.Add(new("UPDATE amende SET annulee = 1 WHERE reunion_id = $r AND annulee = 0 AND operation_id IS NULL "
            + "AND NOT EXISTS (SELECT 1 FROM presence WHERE reunion_id = $r AND membre_id = amende.membre_id AND statut = 0)", ("$r", id)));
        c.Executer("Réunion terminée", Nom(r) + (nouvelles.Count > 0 ? $", {nouvelles.Count} amende(s) d'absence" : ""), requetes);
    }

    public void Annuler(long id)
    {
        var r = Trouver(id);
        if (r.Statut == StatutReunion.Terminee) throw new ErreurMetier("Rouvrez d'abord cette réunion.");
        c.Executer("Réunion annulée", Nom(r), new Requete("UPDATE reunion SET statut = 2 WHERE id = $id", ("$id", id)));
    }

    public void Rouvrir(long id) => c.Executer("Réunion rouverte", Nom(Trouver(id)),
        new Requete("UPDATE reunion SET statut = 0 WHERE id = $id", ("$id", id)));

    /// <summary>Les membres du groupe à la date de la réunion, avec leur présence.</summary>
    public List<LignePresence> ListerPresences(long reunionId) => c.Bd.Lire(
        """
        SELECT m.id, m.code, m.prenom || ' ' || m.nom, p.statut, COALESCE(p.motif, '')
        FROM membre m
        JOIN reunion r ON r.id = $r
        LEFT JOIN presence p ON p.reunion_id = r.id AND p.membre_id = m.id
        WHERE p.membre_id IS NOT NULL
           OR (m.date_inscription <= r.date AND (m.date_depart IS NULL OR m.date_depart >= r.date))
        ORDER BY m.nom COLLATE NOCASE, m.prenom COLLATE NOCASE, m.id
        """,
        l => new LignePresence(l.GetInt64(0), l.GetString(1), l.GetString(2),
            l.IsDBNull(3) ? null : (StatutPresence)l.GetInt32(3), l.GetString(4)),
        ("$r", reunionId));

    public void DefinirPresence(long reunionId, long membreId, StatutPresence statut, string motif)
    {
        var r = VerifierSaisie(reunionId, statut);
        var ligne = ListerPresences(reunionId).FirstOrDefault(p => p.MembreId == membreId)
            ?? throw new ErreurMetier("Cette personne n'était pas membre à cette date.");
        c.Executer("Présence", $"{Nom(r)} : {ligne.Code} {ligne.NomComplet}, {Libelle(statut)}",
            RequetePresence(reunionId, membreId, statut, statut == StatutPresence.Present ? "" : motif.Trim()));
    }

    public void MarquerResteCommePresent(long reunionId)
    {
        var r = VerifierSaisie(reunionId, StatutPresence.Present);
        var reste = ListerPresences(reunionId).Where(p => p.Statut is null).ToList();
        if (reste.Count == 0) return;
        c.Executer("Présences", $"{Nom(r)} : {reste.Count} membres marqués présents",
            reste.Select(p => RequetePresence(reunionId, p.MembreId, StatutPresence.Present, "")));
    }

    private Reunion VerifierSaisie(long reunionId, StatutPresence statut)
    {
        var r = Trouver(reunionId);
        if (r.Statut == StatutReunion.Annulee) throw new ErreurMetier("Cette réunion est annulée.");
        // Une absence motivée peut être annoncée d'avance, pas une présence.
        if (r.Date > c.Aujourdhui && statut != StatutPresence.Excuse)
            throw new ErreurMetier("Cette réunion n'a pas encore eu lieu. Seule une absence excusée peut être saisie d'avance.");
        return r;
    }

    internal static string Libelle(StatutPresence s) => s switch
    {
        StatutPresence.Present => "présent",
        StatutPresence.Excuse => "excusé",
        _ => "absent"
    };

    private static Requete RequetePresence(long reunion, long membre, StatutPresence statut, string motif) => new(
        """
        INSERT INTO presence (reunion_id, membre_id, statut, motif) VALUES ($r, $m, $s, $motif)
        ON CONFLICT (reunion_id, membre_id) DO UPDATE SET statut = excluded.statut, motif = excluded.motif
        """,
        ("$r", reunion), ("$m", membre), ("$s", (int)statut), ("$motif", motif));

    // ---------- Points débattus et décisions ----------

    private List<PointTrouve> LirePoints(string suite, params (string, object?)[] parametres) => c.Bd.Lire(
        """
        SELECT p.id, p.reunion_id, p.titre, p.minutes, p.discussion, p.decision, p.responsable, p.echeance, p.fait, r.date
        FROM point p JOIN reunion r ON r.id = p.reunion_id
        """ + " " + suite,
        l => new PointTrouve(new PointDebattu(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetInt32(3), l.GetString(4),
            l.GetString(5), l.GetString(6), l.IsDBNull(7) ? null : DepuisIso(l.GetString(7)), l.GetInt32(8) == 1),
            DepuisIso(l.GetString(9))),
        parametres);

    public List<PointDebattu> ListerPoints(long reunionId) =>
        LirePoints("WHERE p.reunion_id = $r ORDER BY p.id", ("$r", reunionId)).Select(p => p.Point).ToList();

    public List<PointTrouve> ChercherPoints(string recherche, bool decisionsAFaire) =>
        LirePoints(decisionsAFaire
                ? "WHERE p.decision <> '' AND p.fait = 0 ORDER BY p.echeance IS NULL, p.echeance, r.date DESC"
                : "ORDER BY r.date DESC, p.id")
            .Where(p => Texte.Contient($"{p.Point.Titre} {p.Point.Discussion} {p.Point.Decision} {p.Point.Responsable}", recherche))
            .Take(300).ToList();

    public long AjouterPoint(long reunionId, string titre, int minutes)
    {
        var r = Trouver(reunionId);
        if (string.IsNullOrWhiteSpace(titre)) throw new ErreurMetier("Écrivez le sujet du point avant de l'ajouter.");
        VerifierMinutes(minutes);
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM point");
        c.Executer("Point ajouté", $"{Nom(r)} : {titre.Trim()}", new Requete(
            "INSERT INTO point (id, reunion_id, titre, minutes) VALUES ($id, $r, $t, $m)",
            ("$id", id), ("$r", reunionId), ("$t", titre.Trim()), ("$m", minutes)));
        return id;
    }

    public void ModifierPoint(PointDebattu p)
    {
        if (string.IsNullOrWhiteSpace(p.Titre)) throw new ErreurMetier("Le sujet du point ne peut pas être vide.");
        VerifierMinutes(p.Minutes);
        c.Executer("Point modifié", p.Titre.Trim() + (p.Fait ? " (décision faite)" : ""), new Requete(
            """
            UPDATE point SET titre = $t, minutes = $m, discussion = $d, decision = $c, responsable = $r, echeance = $e, fait = $f
            WHERE id = $id
            """,
            ("$t", p.Titre.Trim()), ("$m", p.Minutes), ("$d", p.Discussion.Trim()), ("$c", p.Decision.Trim()), ("$r", p.Responsable.Trim()),
            ("$e", p.Echeance is { } e ? Iso(e) : null), ("$f", p.Fait ? 1 : 0), ("$id", p.Id)));
    }

    private static void VerifierMinutes(int minutes)
    {
        if (minutes is < 0 or > 600) throw new ErreurMetier("La durée prévue doit être entre 0 et 600 minutes.");
    }

    public void SupprimerPoint(long id)
    {
        if (LirePoints("WHERE p.id = $id", ("$id", id)).FirstOrDefault() is not { } p) return;
        c.Executer("Point supprimé", $"Réunion du {Iso(p.DateReunion)} : {p.Point.Titre}",
            new Requete("DELETE FROM bulletin WHERE vote_id IN (SELECT id FROM vote WHERE point_id = $id)", ("$id", id)),
            new Requete("DELETE FROM vote WHERE point_id = $id", ("$id", id)),
            new Requete("DELETE FROM point WHERE id = $id", ("$id", id)));
    }

    // ---------- Votes ----------

    internal static List<Vote> LireVotes(BaseDeDonnees bd, string condition, params (string, object?)[] parametres) => bd.Lire(
        $$"""
        SELECT v.id, v.point_id, p.titre, v.question, v.ouvert,
            (SELECT COUNT(*) FROM bulletin b WHERE b.vote_id = v.id AND b.choix = 0),
            (SELECT COUNT(*) FROM bulletin b WHERE b.vote_id = v.id AND b.choix = 1),
            (SELECT COUNT(*) FROM bulletin b WHERE b.vote_id = v.id AND b.choix = 2),
            v.pour_salle, v.contre_salle, v.abstention_salle
        FROM vote v JOIN point p ON p.id = v.point_id
        {{condition}}
        ORDER BY v.id
        """,
        l => new Vote(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetString(3), l.GetInt32(4) == 1,
            l.GetInt32(5), l.GetInt32(6), l.GetInt32(7), l.GetInt32(8), l.GetInt32(9), l.GetInt32(10)),
        parametres);

    public List<Vote> ListerVotes(long reunionId) => LireVotes(c.Bd, "WHERE p.reunion_id = $r", ("$r", reunionId));

    private Vote TrouverVote(long id) =>
        LireVotes(c.Bd, "WHERE v.id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Ce vote n'existe plus.");

    public long OuvrirVote(long pointId, string question)
    {
        var p = LirePoints("WHERE p.id = $id", ("$id", pointId)).FirstOrDefault() ?? throw new ErreurMetier("Ce point n'existe plus.");
        var r = Trouver(p.Point.ReunionId);
        if (r.Statut != StatutReunion.Planifiee) throw new ErreurMetier("Rouvrez d'abord cette réunion pour y ajouter un vote.");
        question = string.IsNullOrWhiteSpace(question) ? p.Point.Titre : question.Trim();
        if (question.Length > 300) throw new ErreurMetier("La question est trop longue (300 caractères au plus).");
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM vote");
        c.Executer("Vote ouvert", $"{Nom(r)} : {question}", new Requete(
            "INSERT INTO vote (id, point_id, question) VALUES ($id, $p, $q)", ("$id", id), ("$p", pointId), ("$q", question)),
            Avis.Pour(null, $"Vote ouvert : {question}. Votez depuis votre espace.", $"Vote open: {question}. Vote from your space.", c.Maintenant()));
        return id;
    }

    public void FermerVote(long voteId)
    {
        var v = TrouverVote(voteId);
        if (!v.Ouvert) return;
        c.Executer("Vote fermé", (v with { Ouvert = false }).Resume, new Requete("UPDATE vote SET ouvert = 0 WHERE id = $id", ("$id", voteId)));
    }

    public void RouvrirVote(long voteId)
    {
        var v = TrouverVote(voteId);
        if (v.Ouvert) return;
        c.Executer("Vote rouvert", v.Question, new Requete("UPDATE vote SET ouvert = 1 WHERE id = $id", ("$id", voteId)));
    }

    public void CompterSalle(long voteId, int pour, int contre, int abstention)
    {
        var v = TrouverVote(voteId);
        if (pour < 0 || contre < 0 || abstention < 0 || pour + contre + abstention > 10000)
            throw new ErreurMetier("Écrivez le nombre de voix de la salle (0 ou plus).");
        c.Executer("Voix de la salle", $"{v.Question} : pour {pour}, contre {contre}, abstention {abstention}", new Requete(
            "UPDATE vote SET pour_salle = $p, contre_salle = $c, abstention_salle = $a WHERE id = $id",
            ("$p", pour), ("$c", contre), ("$a", abstention), ("$id", voteId)));
    }

    public void SupprimerVote(long voteId)
    {
        var v = TrouverVote(voteId);
        c.Executer("Vote supprimé", v.Question,
            new Requete("DELETE FROM bulletin WHERE vote_id = $id", ("$id", voteId)),
            new Requete("DELETE FROM vote WHERE id = $id", ("$id", voteId)));
    }

    // ---------- Assiduité ----------

    /// <summary>
    /// Assiduité des membres actifs, d'après les réunions terminées. Une absence excusée ne compte
    /// pas dans la série d'absences, mais ne la remet pas à zéro : seule une présence le fait.
    /// </summary>
    public List<LigneAssiduite> ListerAssiduite()
    {
        var seuil = ParametresEnBase.Lire(c.Bd).SeuilAbsences;
        var historique = c.Bd.Lire(
            """
            SELECT p.membre_id, p.statut, r.date FROM presence p JOIN reunion r ON r.id = p.reunion_id
            WHERE r.statut = 1 ORDER BY r.date DESC
            """,
            l => (Membre: l.GetInt64(0), Statut: (StatutPresence)l.GetInt32(1), Date: DepuisIso(l.GetString(2))))
            .ToLookup(h => h.Membre);

        return new MembreService(c).Lister(false).Select(m =>
        {
            var h = historique[m.Id].ToList();
            var serie = h.TakeWhile(x => x.Statut != StatutPresence.Present).Count(x => x.Statut == StatutPresence.Absent);
            var derniere = h.Where(x => x.Statut == StatutPresence.Present).Select(x => (DateOnly?)x.Date).FirstOrDefault();
            return new LigneAssiduite(m.Id, m.Code, m.NomComplet, m.Telephone, m.Pays, serie,
                h.Count(x => x.Statut == StatutPresence.Present), h.Count(x => x.Statut == StatutPresence.Absent),
                h.Count(x => x.Statut == StatutPresence.Excuse), derniere,
                serie > seuil ? NiveauAssiduite.NeVientPlus
                : serie == seuil ? NiveauAssiduite.ASurveiller
                : NiveauAssiduite.Regulier);
        }).OrderByDescending(a => a.AbsencesConsecutives).ThenBy(a => a.NomComplet).ToList();
    }

    public List<TauxReunion> ListerTaux(int annee) => c.Bd.Lire(
        """
        SELECT CAST(substr(r.date, 6, 2) AS INTEGER), SUM(p.statut = 1), COUNT(*)
        FROM reunion r JOIN presence p ON p.reunion_id = r.id
        WHERE r.statut = 1 AND r.date LIKE $a GROUP BY r.id ORDER BY r.date
        """,
        l => new TauxReunion(l.GetInt32(0), l.GetInt32(1), l.GetInt32(2)), ("$a", $"{annee:0000}-%"));
}
