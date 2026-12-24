using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

internal sealed class MembreService(Contexte c) : IMembreService
{
    public List<Membre> Lister(bool avecAnciens) => c.Bd.Lire(
        $"""
        SELECT id, code, prenom, nom, telephone, courriel, quartier, commune, pays, date_inscription, date_depart, cotisation_cents, sans_whatsapp, langue
        FROM membre {(avecAnciens ? "" : "WHERE date_depart IS NULL")}
        ORDER BY nom COLLATE NOCASE, prenom COLLATE NOCASE, id
        """,
        l => new Membre
        {
            Id = l.GetInt64(0), Code = l.GetString(1), Prenom = l.GetString(2), Nom = l.GetString(3),
            Telephone = l.GetString(4), Courriel = l.GetString(5), Quartier = l.GetString(6), Commune = l.GetString(7),
            Pays = l.GetString(8), DateInscription = DepuisIso(l.GetString(9)),
            DateDepart = l.IsDBNull(10) ? null : DepuisIso(l.GetString(10)),
            CotisationMensuelle = Montant.DepuisCents(l.GetInt64(11)), SansWhatsapp = l.GetInt32(12) == 1, Langue = l.GetString(13)
        });

    public Membre Trouver(long id) =>
        Lister(true).FirstOrDefault(m => m.Id == id) ?? throw new ErreurMetier("Ce membre n'existe plus.");

    public List<Membre> Doublons(long id, string prenom, string nom, string telephone)
    {
        var nomComplet = Texte.Simplifier($"{prenom} {nom}");
        // Les 8 derniers chiffres suffisent : « +224 620… » et « 620… » sont le même numéro.
        static string Fin(string t) => Texte.Chiffres(t) is { Length: >= 8 } n ? n[^8..] : "";
        var numero = Fin(telephone);
        return Lister(true).Where(m => m.Id != id
            && (Texte.Simplifier(m.NomComplet) == nomComplet || (numero != "" && Fin(m.Telephone) == numero))).ToList();
    }

    public List<PresenceHistorique> LirePresences(long membreId) => c.Bd.Lire(
        """
        SELECT r.date, p.statut, p.motif FROM presence p JOIN reunion r ON r.id = p.reunion_id
        WHERE p.membre_id = $m AND r.statut = 1 ORDER BY r.date DESC
        """,
        l => new PresenceHistorique(DepuisIso(l.GetString(0)), (StatutPresence)l.GetInt32(1), l.GetString(2)),
        ("$m", membreId));

    public Membre Enregistrer(Membre m)
    {
        (m.Prenom, m.Nom, m.Telephone, m.Courriel) = (m.Prenom.Trim(), m.Nom.Trim(), m.Telephone.Trim(), m.Courriel.Trim());
        (m.Quartier, m.Commune, m.Pays) = (m.Quartier.Trim(), m.Commune.Trim(), m.Pays.Trim());
        if (m.Prenom == "" || m.Nom == "") throw new ErreurMetier("Le prénom et le nom sont obligatoires.");
        if (Texte.Chiffres(m.Telephone).Length < 8) throw new ErreurMetier("Le numéro de téléphone est obligatoire (8 chiffres au minimum).");
        if (m.Quartier == "" || m.Commune == "" || m.Pays == "")
            throw new ErreurMetier("Le quartier, la commune et le pays sont obligatoires.");
        if (m.Courriel != "" && !System.Net.Mail.MailAddress.TryCreate(m.Courriel, out _))
            throw new ErreurMetier("L'adresse courriel n'est pas valide.");
        if (m.DateInscription > c.Aujourdhui) throw new ErreurMetier("La date d'inscription ne peut pas être dans le futur.");
        if (m.DateInscription < Calendrier.Debut)
            throw new ErreurMetier($"La date d'inscription ne peut pas être avant {Calendrier.PremiereAnnee}.");
        if (m.CotisationMensuelle < 0) throw new ErreurMetier("La cotisation ne peut pas être négative.");
        m.Langue = m.Langue == "en" ? "en" : "fr";

        (string, object?)[] valeurs =
        [
            ("$prenom", m.Prenom), ("$nom", m.Nom), ("$tel", m.Telephone), ("$courriel", m.Courriel),
            ("$quartier", m.Quartier), ("$commune", m.Commune), ("$pays", m.Pays),
            ("$inscription", Iso(m.DateInscription)), ("$cotisation", Montant.EnCents(m.CotisationMensuelle)),
            ("$sms", m.SansWhatsapp ? 1 : 0), ("$langue", m.Langue)
        ];

        if (m.Id == 0)
        {
            m.Id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM membre");
            m.Code = $"{Initiale(m.Nom)}{m.Id:00000}";
            c.Executer("Inscription", $"{m.Code} {m.NomComplet}", new Requete(
                """
                INSERT INTO membre (id, code, prenom, nom, telephone, courriel, quartier, commune, pays, date_inscription, cotisation_cents, sans_whatsapp, langue)
                VALUES ($id, $code, $prenom, $nom, $tel, $courriel, $quartier, $commune, $pays, $inscription, $cotisation, $sms, $langue)
                """, [.. valeurs, ("$id", m.Id), ("$code", m.Code)]));
            return Trouver(m.Id);
        }

        var avant = Trouver(m.Id);
        var requetes = new List<Requete>();
        var detail = $"{avant.Code} {m.NomComplet}";
        if (avant.CotisationMensuelle != m.CotisationMensuelle)
        {
            // Un nouveau tarif vaut à partir du mois courant : on fige l'ancien montant pour les mois passés.
            requetes.AddRange(FixerMontant(m.Id, Calendrier.Periode(avant.DateInscription), Calendrier.Periode(c.Aujourdhui), avant.CotisationMensuelle));
            detail += $", cotisation : {Montant.Nombre(avant.CotisationMensuelle)} → {Montant.Nombre(m.CotisationMensuelle)}";
        }
        requetes.Add(new(
            """
            UPDATE membre SET prenom = $prenom, nom = $nom, telephone = $tel, courriel = $courriel, quartier = $quartier,
                commune = $commune, pays = $pays, date_inscription = $inscription, cotisation_cents = $cotisation, sans_whatsapp = $sms, langue = $langue
            WHERE id = $id
            """, [.. valeurs, ("$id", m.Id)]));
        c.Executer("Modification d'un membre", detail, requetes);
        return Trouver(m.Id);
    }

    public void ModifierCotisation(long id, decimal montant)
    {
        var m = Trouver(id);
        if (m.CotisationMensuelle == montant) return;
        m.CotisationMensuelle = montant;
        Enregistrer(m);
    }

    public void MarquerDepart(long id)
    {
        var m = Trouver(id);
        if (!m.EstActif) return;
        c.Executer("Départ d'un membre", $"{m.Code} {m.NomComplet}",
            new Requete("UPDATE membre SET date_depart = $d WHERE id = $id", ("$d", Iso(c.Aujourdhui)), ("$id", id)));
    }

    public void Reintegrer(long id)
    {
        var m = Trouver(id);
        if (m.DateDepart is not { } depart) return;
        // Les mois passés hors du groupe ne sont pas réclamés.
        var requetes = FixerMontant(id, Calendrier.Periode(depart) + 1, Calendrier.Periode(c.Aujourdhui), 0m).ToList();
        requetes.Add(new("UPDATE membre SET date_depart = NULL WHERE id = $id", ("$id", id)));
        c.Executer("Retour d'un membre", $"{m.Code} {m.NomComplet}", requetes);
    }

    public string CreerLien(long id)
    {
        var m = Trouver(id);
        if (!m.EstActif) throw new ErreurMetier("Cette personne a quitté le groupe.");
        var jeton = EspaceMembre.NouveauJeton();
        c.Executer("Page personnelle créée", $"{m.Code} {m.NomComplet}", new Requete(
            "INSERT INTO lien_membre (membre_id, empreinte) VALUES ($m, $e) ON CONFLICT (membre_id) DO UPDATE SET empreinte = excluded.empreinte",
            ("$m", id), ("$e", EspaceMembre.Empreinte(jeton))));
        return jeton;
    }

    public void SupprimerLien(long id)
    {
        var m = Trouver(id);
        c.Executer("Page personnelle fermée", $"{m.Code} {m.NomComplet}", new Requete("DELETE FROM lien_membre WHERE membre_id = $m", ("$m", id)));
    }

    public string LireBlocageSuppression(long id)
    {
        var m = Trouver(id);
        (string Sql, string Raison)[] traces =
        [
            ("SELECT COUNT(*) FROM versement WHERE membre_id = $m", "il a déjà des paiements"),
            ("SELECT COUNT(*) FROM presence p JOIN reunion r ON r.id = p.reunion_id WHERE p.membre_id = $m AND r.statut = 1", "il a des présences à des réunions terminées"),
            ("SELECT COUNT(*) FROM amende WHERE membre_id = $m", "il a des amendes"),
            ("SELECT COUNT(*) FROM pret WHERE membre_id = $m", "il a un prêt"),
            ("SELECT COUNT(*) FROM don WHERE membre_id = $m", "il a donné à une collecte"),
            ("SELECT COUNT(*) FROM bulletin WHERE membre_id = $m", "il a voté"),
            ("SELECT COUNT(*) FROM mandat WHERE membre_id = $m", "il a un mandat au bureau"),
        ];
        var raisons = traces.Where(t => c.Bd.Nombre(t.Sql, ("$m", m.Id)) > 0).Select(t => t.Raison).ToList();
        return raisons.Count == 0 ? "" : $"{m.NomComplet} ne peut pas être supprimé : {string.Join(", ", raisons)}. Marquez-le plutôt comme parti.";
    }

    public void SupprimerInscription(long id)
    {
        var m = Trouver(id);
        if (LireBlocageSuppression(id) is { Length: > 0 } raison) throw new ErreurMetier(raison);
        c.Executer("Inscription supprimée", $"{m.Code} {m.NomComplet} (inscrit par erreur)",
            new Requete("DELETE FROM presence WHERE membre_id = $m", ("$m", id)),
            new Requete("DELETE FROM tarif_mois WHERE membre_id = $m", ("$m", id)),
            new Requete("DELETE FROM lien_membre WHERE membre_id = $m", ("$m", id)),
            new Requete("DELETE FROM membre WHERE id = $m", ("$m", id)));
    }

    private static char Initiale(string nom)
    {
        var simple = nom.Normalize(System.Text.NormalizationForm.FormD).FirstOrDefault(char.IsAsciiLetter);
        return simple == default ? 'X' : char.ToUpperInvariant(simple);
    }

    /// <summary>Fige le montant dû de la période « du » incluse à « au » exclue, sans toucher aux mois déjà figés.</summary>
    private static IEnumerable<Requete> FixerMontant(long id, int du, int au, decimal montant)
    {
        for (var periode = du; periode < au; periode++)
            yield return new Requete(
                "INSERT OR IGNORE INTO tarif_mois (membre_id, periode, du_cents) VALUES ($id, $p, $du)",
                ("$id", id), ("$p", periode), ("$du", Montant.EnCents(montant)));
    }
}
