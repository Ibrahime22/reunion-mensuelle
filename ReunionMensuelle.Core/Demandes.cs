using System.Globalization;
using System.Text;
using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

/// <summary>
/// Messages pour le téléphone des membres (notifications). Écrits avec la modification, dans la même transaction ;
/// le serveur les envoie ensuite aux membres abonnés, dans la langue de chacun.
/// </summary>
internal static class Avis
{
    internal const string PaiementRecu = "Paiement reçu :";

    /// <summary>membreId null : pour tous les membres actifs.</summary>
    internal static Requete Pour(long? membreId, string francais, string anglais, DateTime quand) => new(
        "INSERT INTO avis_membre (membre_id, texte_fr, texte_en, quand) VALUES ($m, $f, $e, $q)",
        ("$m", membreId), ("$f", francais), ("$e", anglais), ("$q", quand.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
}

/// <summary>Message à envoyer à un membre (ou à tous : MembreId null).</summary>
public sealed record AvisMembre(long Id, long? MembreId, string TexteFr, string TexteEn);

/// <summary>Ce que le membre fait lui-même depuis son espace : déclarer un paiement, annoncer une absence, corriger ses coordonnées…</summary>
public static class DemandesMembres
{
    private const string FormatQuand = "yyyy-MM-dd HH:mm:ss";
    private static readonly string[] Operateurs = ["Orange Money", "Mobile Money", Comptant];
    /// <summary>Argent remis en main propre : pas de référence de transaction, seulement à qui il a été remis (facultatif).</summary>
    internal const string Comptant = "Comptant";

    /// <summary>Membre connecté (lien ou session), ou erreur « reconnectez-vous ».</summary>
    private static (Membre Membre, Contexte Contexte, Services Services) Moi(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var id = EspaceMembre.MembreDuLien(bd, jeton, maintenant);
        if (id == 0) throw new ErreurMetier("Votre session est terminée. Reconnectez-vous.");
        var lecteur = Services.SurPlace(bd, new Administrateur(0, "", "Page personnelle", Role.Verificateur, true), maintenant);
        var m = lecteur.Membres.Lister(false).First(x => x.Id == id);
        // Le journal montre qui a fait la demande.
        var c = new Contexte(bd, new Administrateur(0, "", $"{m.NomComplet} (membre)", Role.Secretaire, true), maintenant);
        return (m, c, lecteur);
    }

    // ---------- Paiement Orange Money / Mobile Money ----------

    /// <summary>Ce que coûteraient les prochains mois à payer : premier mois, dernier mois et montant.</summary>
    public static (DateOnly Premier, DateOnly Dernier, decimal Montant) Calculer(BaseDeDonnees bd, string jeton, int nombreMois, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        return CotisationService.Preparer(c, m.Id, nombreMois);
    }

    public static string DeclarerPaiement(BaseDeDonnees bd, string jeton, int nombreMois, string operateur, string reference, DateOnly date, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        if (!Operateurs.Contains(operateur)) throw new ErreurMetier("Choisissez Orange Money, Mobile Money ou espèces.");
        if (operateur == Comptant)
        {
            // En espèces : « reference » dit à qui l'argent a été remis. Le trésorier confirme quand il l'a bien reçu.
            reference = (reference ?? "").Trim();
            if (reference.Length > 60) throw new ErreurMetier("Le nom est trop long (60 caractères au plus).");
        }
        else
        {
            reference = CotisationService.VerifierReference(bd, reference);
            if (reference.Length < 4) throw new ErreurMetier("Écrivez la référence de la transaction reçue par SMS (au moins 4 caractères).");
            if (bd.Nombre("SELECT COUNT(*) FROM declaration_paiement WHERE statut <> 2 AND reference = $r COLLATE NOCASE", ("$r", reference)) > 0)
                throw new ErreurMetier("Cette référence a déjà été déclarée.");
        }
        if (bd.Nombre("SELECT COUNT(*) FROM declaration_paiement WHERE membre_id = $m AND statut = 0", ("$m", m.Id)) >= 3)
            throw new ErreurMetier("Vous avez déjà trois paiements en attente de confirmation. Attendez que le trésorier les confirme.");
        if (date > c.Aujourdhui || date < c.Aujourdhui.AddDays(-60)) throw new ErreurMetier("La date du paiement doit être dans les 60 derniers jours.");
        var (premier, dernier, montant) = CotisationService.Preparer(c, m.Id, nombreMois);
        var mois = premier == dernier ? Calendrier.MoisAnneeMinuscule(premier.Year, premier.Month)
            : $"{Calendrier.MoisAnneeMinuscule(premier.Year, premier.Month)} à {Calendrier.MoisAnneeMinuscule(dernier.Year, dernier.Month)}";
        c.Executer("Paiement déclaré par un membre", $"{m.Code} {m.NomComplet} : {Montant.Nombre(montant)}, {mois}, {Decrire(operateur, reference)} (à confirmer)", new Requete(
            """
            INSERT INTO declaration_paiement (membre_id, premier, dernier, montant_cents, operateur, reference, date, quand)
            VALUES ($m, $p, $d, $montant, $o, $r, $date, $q)
            """,
            ("$m", m.Id), ("$p", Iso(premier)), ("$d", Iso(dernier)), ("$montant", Montant.EnCents(montant)), ("$o", operateur), ("$r", reference),
            ("$date", Iso(date)), ("$q", maintenant().ToString(FormatQuand, CultureInfo.InvariantCulture))));
        return operateur == Comptant
            ? "Votre paiement en espèces est déclaré. Le trésorier le confirmera quand il aura bien reçu l'argent ; votre reçu apparaîtra ensuite dans « Mes cotisations »."
            : "Votre paiement est déclaré. Le trésorier va le vérifier ; votre reçu apparaîtra ensuite dans « Mes cotisations ».";
    }

    /// <summary>« Orange Money PP12.34 », ou « Comptant, remis à Mamadou ».</summary>
    internal static string Decrire(string operateur, string reference) =>
        operateur == Comptant ? (reference == "" ? "en espèces" : $"en espèces, remis à {reference}") : $"{operateur} {reference}";

    public static void AnnulerPaiement(BaseDeDonnees bd, string jeton, long id, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        var d = LirePaiements(bd, "WHERE d.id = $i AND d.membre_id = $m", ("$i", id), ("$m", m.Id)).FirstOrDefault()
            ?? throw new ErreurMetier("Ce paiement n'existe plus.");
        if (d.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Ce paiement a déjà été traité par le trésorier.");
        c.Executer("Paiement déclaré retiré par le membre", $"{m.Code} {m.NomComplet} : {Decrire(d.Operateur, d.Reference)}",
            new Requete("DELETE FROM declaration_paiement WHERE id = $i", ("$i", id)));
    }

    internal static List<PaiementDeclare> LirePaiements(BaseDeDonnees bd, string filtre, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT d.id, d.membre_id, m.code, m.prenom || ' ' || m.nom, d.premier, d.dernier, d.montant_cents, d.operateur, d.reference, d.date, d.quand, d.statut, d.motif
        FROM declaration_paiement d JOIN membre m ON m.id = d.membre_id {filtre} ORDER BY d.quand DESC, d.id DESC
        """,
        l => new PaiementDeclare(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetString(3), DepuisIso(l.GetString(4)), DepuisIso(l.GetString(5)),
            Montant.DepuisCents(l.GetInt64(6)), l.GetString(7), l.GetString(8), DepuisIso(l.GetString(9)),
            DateTime.ParseExact(l.GetString(10), FormatQuand, CultureInfo.InvariantCulture), (StatutDemande)l.GetInt32(11), l.GetString(12)),
        parametres);

    // ---------- Absence annoncée ----------

    public static string AnnoncerAbsence(BaseDeDonnees bd, string jeton, long reunionId, string motif, Func<DateTime> maintenant)
    {
        var (m, c, s) = Moi(bd, jeton, maintenant);
        motif = (motif ?? "").Trim();
        if (motif == "") throw new ErreurMetier("Écrivez la raison de votre absence.");
        if (motif.Length > 200) throw new ErreurMetier("La raison est trop longue (200 caractères au plus).");
        var r = s.Reunions.ListerAnnee(DateOnly.FromDateTime(maintenant()).Year).Concat(s.Reunions.ListerAnnee(DateOnly.FromDateTime(maintenant()).Year + 1))
            .FirstOrDefault(x => x.Id == reunionId) ?? throw new ErreurMetier("Cette réunion n'existe pas.");
        if (r.Statut != StatutReunion.Planifiee || r.Date < c.Aujourdhui) throw new ErreurMetier("Cette réunion a déjà eu lieu ou elle est annulée.");
        var existante = LireAbsences(bd, "WHERE a.membre_id = $m AND a.reunion_id = $r", ("$m", m.Id), ("$r", reunionId)).FirstOrDefault();
        if (existante?.Statut == StatutDemande.Acceptee) throw new ErreurMetier("Votre absence à cette réunion est déjà excusée.");
        c.Executer("Absence annoncée par un membre", $"{m.Code} {m.NomComplet}, réunion du {Iso(r.Date)} : {motif} (à valider)", new Requete(
            """
            INSERT INTO absence_annoncee (membre_id, reunion_id, motif, quand) VALUES ($m, $r, $motif, $q)
            ON CONFLICT (membre_id, reunion_id) DO UPDATE SET motif = excluded.motif, quand = excluded.quand, statut = 0, reponse = ''
            """, ("$m", m.Id), ("$r", reunionId), ("$motif", motif), ("$q", maintenant().ToString(FormatQuand, CultureInfo.InvariantCulture))));
        return "Votre absence est annoncée. Le secrétaire vous dira si elle est excusée.";
    }

    public static void AnnulerAbsence(BaseDeDonnees bd, string jeton, long reunionId, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        var a = LireAbsences(bd, "WHERE a.membre_id = $m AND a.reunion_id = $r", ("$m", m.Id), ("$r", reunionId)).FirstOrDefault()
            ?? throw new ErreurMetier("Aucune absence annoncée pour cette réunion.");
        if (a.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Le secrétaire a déjà répondu. Prévenez-le si vous venez finalement.");
        c.Executer("Absence annoncée retirée par le membre", $"{m.Code} {m.NomComplet}, réunion du {Iso(a.DateReunion)}",
            new Requete("DELETE FROM absence_annoncee WHERE id = $i", ("$i", a.Id)));
    }

    internal static List<AbsenceAnnoncee> LireAbsences(BaseDeDonnees bd, string filtre, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT a.id, a.membre_id, m.code, m.prenom || ' ' || m.nom, a.reunion_id, r.date, a.motif, a.quand, a.statut, a.reponse
        FROM absence_annoncee a JOIN membre m ON m.id = a.membre_id JOIN reunion r ON r.id = a.reunion_id {filtre} ORDER BY r.date, a.quand
        """,
        l => new AbsenceAnnoncee(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetString(3), l.GetInt64(4), DepuisIso(l.GetString(5)), l.GetString(6),
            DateTime.ParseExact(l.GetString(7), FormatQuand, CultureInfo.InvariantCulture), (StatutDemande)l.GetInt32(8), l.GetString(9)),
        parametres);

    // ---------- Correction des coordonnées ----------

    public static string DemanderCorrection(BaseDeDonnees bd, string jeton, Coordonnees n, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        var essai = new Membre
        {
            Prenom = m.Prenom, Nom = m.Nom, NomPere = m.NomPere, DateInscription = m.DateInscription, CotisationMensuelle = m.CotisationMensuelle,
            Telephone = n.Telephone ?? "", Courriel = n.Courriel ?? "", Quartier = n.Quartier ?? "", Commune = n.Commune ?? "", Pays = n.Pays ?? "",
            Langue = n.Langue ?? "fr", SansWhatsapp = n.SansWhatsapp
        };
        MembreService.Verifier(essai, c.Aujourdhui);
        if ((essai.Telephone, essai.Courriel, essai.Quartier, essai.Commune, essai.Pays, essai.Langue, essai.SansWhatsapp)
            == (m.Telephone, m.Courriel, m.Quartier, m.Commune, m.Pays, m.Langue, m.SansWhatsapp))
            throw new ErreurMetier("Rien n'a changé.");
        c.Executer("Correction demandée par un membre", $"{m.Code} {m.NomComplet} (à valider)",
            new Requete("DELETE FROM demande_correction WHERE membre_id = $m AND statut = 0", ("$m", m.Id)),
            new Requete("""
                INSERT INTO demande_correction (membre_id, telephone, courriel, quartier, commune, pays, langue, sans_whatsapp, quand)
                VALUES ($m, $t, $c, $q, $co, $p, $l, $s, $quand)
                """, ("$m", m.Id), ("$t", essai.Telephone), ("$c", essai.Courriel), ("$q", essai.Quartier), ("$co", essai.Commune), ("$p", essai.Pays),
                ("$l", essai.Langue), ("$s", essai.SansWhatsapp ? 1 : 0), ("$quand", maintenant().ToString(FormatQuand, CultureInfo.InvariantCulture))));
        return "Votre demande est envoyée. Le secrétaire va mettre votre fiche à jour.";
    }

    public static void AnnulerCorrection(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        c.Executer("Correction retirée par le membre", $"{m.Code} {m.NomComplet}",
            new Requete("DELETE FROM demande_correction WHERE membre_id = $m AND statut = 0", ("$m", m.Id)));
    }

    internal static List<CorrectionDemandee> LireCorrections(BaseDeDonnees bd, string filtre, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT d.id, d.membre_id, m.code, m.prenom || ' ' || m.nom, d.telephone, d.courriel, d.quartier, d.commune, d.pays, d.langue, d.sans_whatsapp,
            d.quand, d.statut, d.motif
        FROM demande_correction d JOIN membre m ON m.id = d.membre_id {filtre} ORDER BY d.quand
        """,
        l => new CorrectionDemandee(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetString(3),
            new Coordonnees(l.GetString(4), l.GetString(5), l.GetString(6), l.GetString(7), l.GetString(8), l.GetString(9), l.GetInt32(10) == 1),
            DateTime.ParseExact(l.GetString(11), FormatQuand, CultureInfo.InvariantCulture), (StatutDemande)l.GetInt32(12), l.GetString(13)),
        parametres);

    // ---------- Appareils connectés ----------

    public static List<AppareilConnecte> ListerAppareils(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var (m, _, _) = Moi(bd, jeton, maintenant);
        var moi = EspaceMembre.Empreinte(jeton.Trim());
        return bd.Lire("SELECT rowid, appareil, cree, vu, empreinte FROM session_membre WHERE membre_id = $m AND expire > $t ORDER BY vu DESC",
            l => new AppareilConnecte(l.GetInt64(0), l.GetString(1) == "" ? "Appareil inconnu" : l.GetString(1),
                new DateTime(l.GetInt64(2), DateTimeKind.Utc), new DateTime(Math.Max(l.GetInt64(3), l.GetInt64(2)), DateTimeKind.Utc), l.GetString(4) == moi),
            ("$m", m.Id), ("$t", maintenant().Ticks));
    }

    public static void DeconnecterAppareil(BaseDeDonnees bd, string jeton, long id, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        c.Executer("Appareil déconnecté par le membre", $"{m.Code} {m.NomComplet}",
            new Requete("DELETE FROM session_membre WHERE rowid = $i AND membre_id = $m", ("$i", id), ("$m", m.Id)));
    }

    /// <summary>
    /// Téléphone perdu : ferme toutes les sessions et le lien personnel. Le membre se reconnecte avec son mot de passe ;
    /// réservé à ceux qui en ont un, pour ne pas se fermer la porte.
    /// </summary>
    public static void DeconnecterPartout(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var (m, c, _) = Moi(bd, jeton, maintenant);
        if (!m.ACompte) throw new ErreurMetier("Créez d'abord votre mot de passe : sans lui, vous ne pourriez plus revenir dans votre espace.");
        c.Executer("Membre déconnecté de tous ses appareils", $"{m.Code} {m.NomComplet}",
            new Requete("DELETE FROM session_membre WHERE membre_id = $m", ("$m", m.Id)),
            new Requete("DELETE FROM lien_membre WHERE membre_id = $m", ("$m", m.Id)),
            new Requete("DELETE FROM abonnement_membre WHERE membre_id = $m", ("$m", m.Id)));
    }

    // ---------- Documents ----------

    /// <summary>Relevé des cotisations d'une année, en PDF.</summary>
    public static byte[] Releve(BaseDeDonnees bd, string jeton, int annee, Func<DateTime> maintenant)
    {
        var (m, _, s) = Moi(bd, jeton, maintenant);
        return DocumentsReunion.ReleveCotisations(s, m.Id, annee, m.Langue);
    }

    /// <summary>Procès-verbal d'une réunion terminée, pour un membre.</summary>
    public static byte[] ProcesVerbal(BaseDeDonnees bd, string jeton, long reunionId, Func<DateTime> maintenant)
    {
        var (m, _, s) = Moi(bd, jeton, maintenant);
        var r = Enumerable.Range(Calendrier.PremiereAnnee, DateOnly.FromDateTime(maintenant()).Year - Calendrier.PremiereAnnee + 1)
            .SelectMany(s.Reunions.ListerAnnee).FirstOrDefault(x => x.Id == reunionId);
        if (r is not { Statut: StatutReunion.Terminee }) throw new ErreurMetier("Le procès-verbal n'est disponible qu'une fois la réunion terminée.");
        return DocumentsReunion.ProcesVerbal(s.Admins.LireParametres(), r, s.Reunions.ListerPresences(r.Id), s.Reunions.ListerPoints(r.Id), s.Reunions.ListerVotes(r.Id), m.Langue);
    }

    /// <summary>
    /// Réunions de l'année à venir au format iCalendar : le téléphone les ajoute à son agenda, avec un rappel la veille.
    /// L'heure de Guinée est celle de Greenwich (UTC), sans heure d'été.
    /// </summary>
    public static string Agenda(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var (m, c, s) = Moi(bd, jeton, maintenant);
        var p = s.Admins.LireParametres();
        var reunions = s.Reunions.ListerAnnee(c.Aujourdhui.Year).Concat(s.Reunions.ListerAnnee(c.Aujourdhui.Year + 1))
            .Where(r => r.Statut == StatutReunion.Planifiee && r.Date >= c.Aujourdhui && r.Date <= c.Aujourdhui.AddMonths(12));
        string Echapper(string t) => t.Replace("\\", "\\\\").Replace(";", "\\;").Replace(",", "\\,").Replace("\n", "\\n");
        var ics = new StringBuilder();
        void Ligne(string l)
        {
            // Lignes de 75 octets au plus (RFC 5545) : les suivantes commencent par une espace.
            var octets = Encoding.UTF8.GetBytes(l);
            if (octets.Length <= 75) { ics.Append(l).Append("\r\n"); return; }
            var morceau = new StringBuilder();
            foreach (var r in l.EnumerateRunes())
            {
                if (Encoding.UTF8.GetByteCount(morceau + r.ToString()) > (ics.Length == 0 || morceau.Length == 0 ? 74 : 74)) { ics.Append(morceau).Append("\r\n "); morceau.Clear(); }
                morceau.Append(r.ToString());
            }
            ics.Append(morceau).Append("\r\n");
        }
        Ligne("BEGIN:VCALENDAR"); Ligne("VERSION:2.0"); Ligne("PRODID:-//Thierno Samba//Reunion mensuelle//FR"); Ligne("CALSCALE:GREGORIAN"); Ligne("METHOD:PUBLISH");
        Ligne($"X-WR-CALNAME:{Echapper(p.NomGroupe)}");
        var horodatage = maintenant().ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        foreach (var r in reunions)
        {
            var jour = r.Date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
            Ligne("BEGIN:VEVENT");
            Ligne($"UID:reunion-{r.Id}-{jour}@thierno-samba");
            Ligne($"DTSTAMP:{horodatage}");
            Ligne($"DTSTART:{jour}T083000Z");
            Ligne($"DTEND:{jour}T100000Z");
            Ligne($"SUMMARY:{Echapper(m.Langue == "en" ? $"{p.NomGroupe} meeting" : $"Réunion {p.NomGroupe}")}");
            if (r.Lieu != "") Ligne($"LOCATION:{Echapper(r.Lieu)}");
            Ligne("BEGIN:VALARM"); Ligne("ACTION:DISPLAY"); Ligne($"DESCRIPTION:{Echapper(m.Langue == "en" ? "Meeting tomorrow" : "Réunion demain")}"); Ligne("TRIGGER:-P1D"); Ligne("END:VALARM");
            Ligne("END:VEVENT");
        }
        Ligne("END:VCALENDAR");
        return ics.ToString();
    }

    // ---------- Notifications ----------

    /// <summary>Messages pas encore envoyés ; ils sont marqués envoyés tout de suite (un seul envoi, même en cas d'erreur).</summary>
    public static List<AvisMembre> PrendreAvis(BaseDeDonnees bd, DateTime? maintenant = null)
    {
        // Un message daté dans le futur attend son heure (paiement reçu : 2 minutes pour pouvoir l'annuler).
        var avis = bd.Lire("SELECT id, membre_id, texte_fr, texte_en FROM avis_membre WHERE envoye = 0 AND quand <= $q ORDER BY id LIMIT 200",
            l => new AvisMembre(l.GetInt64(0), l.IsDBNull(1) ? null : l.GetInt64(1), l.GetString(2), l.GetString(3)),
            ("$q", (maintenant ?? DateTime.UtcNow).ToString(FormatQuand, CultureInfo.InvariantCulture)));
        if (avis.Count > 0)
            bd.ExecuterEnsemble([
                new Requete($"UPDATE avis_membre SET envoye = 1 WHERE id IN ({string.Join(",", avis.Select(a => a.Id))})"),
                new Requete("DELETE FROM avis_membre WHERE envoye = 1 AND quand < $q", ("$q", DateTime.UtcNow.AddDays(-90).ToString(FormatQuand, CultureInfo.InvariantCulture)))]);
        return avis;
    }

    /// <summary>Membre actif correspondant à ce jeton (lien ou session), ou 0 : pour lier un abonnement aux notifications.</summary>
    public static long Identifier(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant) => EspaceMembre.MembreDuLien(bd, jeton, maintenant);
}

// ---------- Côté bureau : confirmer ou refuser les demandes ----------

internal sealed partial class CotisationService
{
    internal static (DateOnly Premier, DateOnly Dernier, decimal Montant) Preparer(Contexte c, long membreId, int nombreMois) =>
        new CotisationService(c).Preparer(membreId, nombreMois);

    /// <summary>Les n prochains mois à payer : d'abord les plus anciens en retard, puis les mois à venir (24 au plus).</summary>
    private (DateOnly, DateOnly, decimal) Preparer(long membreId, int nombreMois)
    {
        if (nombreMois is < 1 or > 24) throw new ErreurMetier("Choisissez entre 1 et 24 mois.");
        var d = Charger(membreId);
        var m = d.Membres[0];
        if (m.CotisationMensuelle <= 0) throw new ErreurMetier("Vous êtes exempté de cotisation : il n'y a rien à payer.");
        var maintenantP = Calendrier.Periode(c.Aujourdhui);
        var lignes = new List<LigneCotisation>();
        for (var p = Math.Max(d.Debut, Calendrier.Periode(m.DateInscription)); p <= maintenantP + 24 && lignes.Count < nombreMois; p++)
        {
            var l = d.Ligne(m, p);
            if (l.Reste > 0) lignes.Add(l);
        }
        if (lignes.Count < nombreMois) throw new ErreurMetier("Un paiement d'avance est limité à 24 mois.");
        return (new DateOnly(lignes[0].Annee, lignes[0].Mois, 1), new DateOnly(lignes[^1].Annee, lignes[^1].Mois, 1), lignes.Sum(l => l.Reste));
    }

    public List<PaiementDeclare> ListerPaiementsDeclares() => DemandesMembres.LirePaiements(c.Bd, "WHERE d.statut = 0");

    public List<Versement> ConfirmerPaiement(long id)
    {
        var d = DemandesMembres.LirePaiements(c.Bd, "WHERE d.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Ce paiement n'existe plus.");
        if (d.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Ce paiement a déjà été traité.");
        var especes = d.Operateur == DemandesMembres.Comptant;
        var reference = especes ? "" : VerifierReference(c.Bd, d.Reference);
        VerifierDate(c, d.Date);
        var donnees = Charger(d.MembreId);
        var lignes = Enumerable.Range(Calendrier.Periode(d.PremierMois), Calendrier.Periode(d.DernierMois) - Calendrier.Periode(d.PremierMois) + 1)
            .Select(p => donnees.Ligne(donnees.Membres[0], p)).Where(l => l.Reste > 0).ToList();
        if (lignes.Count == 0) throw new ErreurMetier("Ces mois sont déjà payés. Refusez cette déclaration en expliquant pourquoi.");
        var total = lignes.Sum(l => l.Reste);
        var detail = especes ? "en espèces" : $"{d.Operateur} {d.Reference}";
        var fr = $"Paiement confirmé : {Montant.Afficher(total, ParametresEnBase.Lire(c.Bd).Devise)} ({detail}). Merci ! Votre reçu est dans votre espace.";
        var en = $"Payment confirmed: {Montant.Afficher(total, ParametresEnBase.Lire(c.Bd).Devise)} ({(especes ? "cash" : detail)}). Thank you! Your receipt is in your space.";
        return Ecrire(lignes[0], lignes.Select(l => (Calendrier.Periode(l.Annee, l.Mois), l.Reste)).ToList(), d.Date, d.Operateur, reference,
            [new Requete("UPDATE declaration_paiement SET statut = 1 WHERE id = $i", ("$i", id)), Avis.Pour(d.MembreId, fr, en, c.Maintenant())]);
    }

    public void RefuserPaiement(long id, string motif)
    {
        var d = DemandesMembres.LirePaiements(c.Bd, "WHERE d.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Ce paiement n'existe plus.");
        if (d.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Ce paiement a déjà été traité.");
        motif = (motif ?? "").Trim();
        if (motif == "") throw new ErreurMetier("Écrivez pourquoi : le membre verra ce motif.");
        c.Executer("Paiement déclaré refusé", $"{d.Code} {d.NomComplet} : {DemandesMembres.Decrire(d.Operateur, d.Reference)}, {motif}",
            new Requete("UPDATE declaration_paiement SET statut = 2, motif = $m WHERE id = $i", ("$i", id), ("$m", motif)),
            Avis.Pour(d.MembreId, $"Paiement non confirmé ({DemandesMembres.Decrire(d.Operateur, d.Reference)}) : {motif}", $"Payment not confirmed ({(d.Operateur == DemandesMembres.Comptant ? "cash" : $"{d.Operateur} {d.Reference}")}): {motif}", c.Maintenant()));
    }
}

internal sealed partial class ReunionService
{
    public List<AbsenceAnnoncee> ListerAbsencesAnnoncees() => DemandesMembres.LireAbsences(c.Bd, "WHERE a.statut = 0");

    public void AccepterAbsence(long id)
    {
        var a = DemandesMembres.LireAbsences(c.Bd, "WHERE a.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette absence n'existe plus.");
        if (a.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Cette absence a déjà été traitée.");
        var r = VerifierSaisie(a.ReunionId, StatutPresence.Excuse);
        c.Executer("Absence annoncée acceptée", $"{Nom(r)} : {a.Code} {a.NomComplet}, excusé ({a.Motif})",
            RequetePresence(a.ReunionId, a.MembreId, StatutPresence.Excuse, a.Motif),
            new Requete("UPDATE absence_annoncee SET statut = 1 WHERE id = $i", ("$i", id)),
            Avis.Pour(a.MembreId, $"Votre absence à la réunion du {Calendrier.DateLongue(a.DateReunion)} est excusée.",
                $"Your absence from the meeting on {a.DateReunion.ToString("dddd d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"))} is excused.", c.Maintenant()));
    }

    public void RefuserAbsence(long id, string motif)
    {
        var a = DemandesMembres.LireAbsences(c.Bd, "WHERE a.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette absence n'existe plus.");
        if (a.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Cette absence a déjà été traitée.");
        motif = (motif ?? "").Trim();
        c.Executer("Absence annoncée refusée", $"Réunion du {Iso(a.DateReunion)} : {a.Code} {a.NomComplet}{(motif == "" ? "" : ", " + motif)}",
            new Requete("UPDATE absence_annoncee SET statut = 2, reponse = $m WHERE id = $i", ("$i", id), ("$m", motif)),
            Avis.Pour(a.MembreId, $"Votre absence à la réunion du {Calendrier.DateLongue(a.DateReunion)} n'est pas excusée{(motif == "" ? "." : " : " + motif)}",
                $"Your absence from the meeting on {a.DateReunion.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("en-GB"))} is not excused{(motif == "" ? "." : ": " + motif)}", c.Maintenant()));
    }
}

internal sealed partial class MembreService
{
    public List<CorrectionDemandee> ListerCorrections() => DemandesMembres.LireCorrections(c.Bd, "WHERE d.statut = 0");

    public void AccepterCorrection(long id)
    {
        var d = DemandesMembres.LireCorrections(c.Bd, "WHERE d.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette demande n'existe plus.");
        if (d.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Cette demande a déjà été traitée.");
        var m = Trouver(d.MembreId);
        var n = d.Nouvelles;
        (m.Telephone, m.Courriel, m.Quartier, m.Commune, m.Pays, m.Langue, m.SansWhatsapp) = (n.Telephone, n.Courriel, n.Quartier, n.Commune, n.Pays, n.Langue, n.SansWhatsapp);
        Verifier(m, c.Aujourdhui);
        c.Executer("Correction acceptée", $"{m.Code} {m.NomComplet} : {m.Telephone}, {m.Quartier}, {m.Commune}, {m.Pays}",
            new Requete("""
                UPDATE membre SET telephone = $t, courriel = $c, quartier = $q, commune = $co, pays = $p, langue = $l, sans_whatsapp = $s WHERE id = $m
                """, ("$m", m.Id), ("$t", m.Telephone), ("$c", m.Courriel), ("$q", m.Quartier), ("$co", m.Commune), ("$p", m.Pays), ("$l", m.Langue),
                ("$s", m.SansWhatsapp ? 1 : 0)),
            new Requete("UPDATE demande_correction SET statut = 1 WHERE id = $i", ("$i", id)),
            Avis.Pour(m.Id, "Vos coordonnées sont mises à jour.", "Your contact details have been updated.", c.Maintenant()));
    }

    public void RefuserCorrection(long id, string motif)
    {
        var d = DemandesMembres.LireCorrections(c.Bd, "WHERE d.id = $i", ("$i", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette demande n'existe plus.");
        if (d.Statut != StatutDemande.EnAttente) throw new ErreurMetier("Cette demande a déjà été traitée.");
        motif = (motif ?? "").Trim();
        c.Executer("Correction refusée", $"{d.Code} {d.NomComplet}{(motif == "" ? "" : " : " + motif)}",
            new Requete("UPDATE demande_correction SET statut = 2, motif = $m WHERE id = $i", ("$i", id), ("$m", motif)),
            Avis.Pour(d.MembreId, $"Votre demande de correction n'a pas été acceptée{(motif == "" ? "." : " : " + motif)}",
                $"Your correction request was not accepted{(motif == "" ? "." : ": " + motif)}", c.Maintenant()));
    }
}
