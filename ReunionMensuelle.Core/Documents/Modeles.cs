namespace ReunionMensuelle.Core;

/// <summary>Contenu des documents remis aux membres.</summary>
public static partial class DocumentsReunion
{
    public static byte[] ProcesVerbal(Parametres p, Reunion reunion, IReadOnlyList<LignePresence> presences, IReadOnlyList<PointDebattu> points,
        IReadOnlyList<Vote>? votes = null, string langue = "fr")
    {
        var l = Langue.De(langue);
        var pdf = new FichierPdf(l.T("Procès-verbal, {0}, {1}", p.NomGroupe, Calendrier.DateCourte(reunion.Date)));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Procès-verbal de réunion"));
        pdf.Paragraphe(l.T("Réunion du {0}, {1}", l.DateLongue(reunion.Date), l.Horaire));
        if (reunion.Lieu != "") pdf.Paragraphe(l.T("Lieu : {0}", reunion.Lieu));
        if (reunion.Statut != StatutReunion.Terminee) pdf.Paragraphe(l.T("Version provisoire : la réunion n'est pas encore terminée."), gras: true);

        void Groupe(string titre, StatutPresence statut)
        {
            var liste = presences.Where(x => x.Statut == statut).ToList();
            pdf.SousTitre($"{l.T(titre)} ({liste.Count})");
            pdf.Paragraphe(liste.Count == 0
                ? l.T("Aucun")
                : string.Join(", ", liste.Select(x => x.Motif == "" ? x.NomComplet : l.T("{0} (motif : {1})", x.NomComplet, x.Motif))));
        }
        Groupe("Présents", StatutPresence.Present);
        Groupe("Absents excusés", StatutPresence.Excuse);
        Groupe("Absents", StatutPresence.Absent);

        pdf.SousTitre(l.T("Points débattus ({0})", points.Count));
        if (points.Count == 0) pdf.Paragraphe(l.T("Aucun point enregistré."));
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            pdf.Paragraphe($"{i + 1}. {point.Titre}", gras: true);
            if (point.Discussion != "") pdf.Paragraphe(point.Discussion, retrait: 16);
            if (point.Decision != "")
            {
                pdf.Paragraphe(l.T("Décision : {0}", point.Decision), retrait: 16);
                var suivi = string.Join(", ", new[]
                {
                    point.Responsable == "" ? "" : l.T("responsable : {0}", point.Responsable),
                    point.Echeance is { } e ? l.T("échéance : {0}", Calendrier.DateCourte(e)) : ""
                }.Where(s => s != ""));
                if (suivi != "") pdf.Paragraphe(l.T("Suivi : {0}", suivi), retrait: 16);
            }
            foreach (var vote in votes?.Where(v => v.PointId == point.Id) ?? [])
                pdf.Paragraphe(l.T("Vote : {0}", ResumeVote(vote, l)) + (vote.PourSalle + vote.ContreSalle + vote.AbstentionSalle > 0 && vote.PourEnLigne + vote.ContreEnLigne + vote.AbstentionEnLigne > 0
                    ? l.T(" Dont en ligne : pour {0}, contre {1}, abstention {2}.", vote.PourEnLigne, vote.ContreEnLigne, vote.AbstentionEnLigne) : ""), retrait: 16);
            pdf.Espace(6);
        }
        pdf.Espace(30);
        pdf.Tableau([l.T("Le président"), l.T("Le secrétaire")], [1, 1], [[l.T("Signature :\u00A0"), l.T("Signature :\u00A0")]]);
        return pdf.Produire();
    }

    /// <summary>
    /// Date de la réunion de chaque mois (« dateReunion(annee, mois) »), d'après le calendrier enregistré : une réunion déplacée
    /// garde sa nouvelle date. Au-delà de cinq ans, le premier dimanche du mois.
    /// </summary>
    public static Func<int, int, DateOnly> DatesReunions(Services s)
    {
        var annees = new Dictionary<int, List<Reunion>>();
        return (annee, mois) =>
        {
            if (annee < Calendrier.PremiereAnnee || annee > s.Aujourdhui.Year + 5) return Calendrier.PremierDimanche(annee, mois);
            if (!annees.TryGetValue(annee, out var liste)) annees[annee] = liste = s.Reunions.ListerAnnee(annee);
            return liste.FirstOrDefault(r => r.Mois == mois)?.Date ?? Calendrier.PremierDimanche(annee, mois);
        };
    }

    public static byte[] Recu(Parametres p, Membre membre, IReadOnlyList<Versement> versements, string langue = "fr", Func<int, int, DateOnly>? dateReunion = null)
    {
        dateReunion ??= Calendrier.PremierDimanche;
        var l = Langue.De(langue);
        var pdf = new FichierPdf(l.T("Reçu {0}, {1}", versements[0].Id.ToString("000000"), p.NomGroupe));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Reçu de cotisation n° {0}", versements[0].Id.ToString("000000")));
        pdf.Espace(10);
        pdf.Paragraphe(l.T("Reçu de : {0}, identifiant {1}", membre.NomComplet, membre.Code));
        pdf.Paragraphe(l.T("Adresse : {0}", string.Join(", ", new[] { membre.Quartier, membre.Commune, membre.Pays }.Where(x => x != ""))));
        pdf.Paragraphe(l.T("Date du paiement : {0}", l.DateLongue(versements[0].Date)));
        if (versements[0].Mode != "") pdf.Paragraphe(l.T("Mode de paiement : {0}", l.T(versements[0].Mode)));
        if (versements[0].Reference != "") pdf.Paragraphe(l.T("Référence de la transaction : {0}", versements[0].Reference));
        pdf.Espace(10);
        pdf.Tableau([l.T("Mois de cotisation"), l.T("Réunion"), l.T("Montant")], [1.4, 2, 1],
            versements.Select(v => new[] { l.MoisAnnee(v.Annee, v.Mois), l.DateLongue(dateReunion(v.Annee, v.Mois)), Montant.Afficher(v.Montant, p.Devise) }), 2);
        pdf.Paragraphe(l.T("Total reçu : {0}", Montant.Afficher(versements.Sum(v => v.Montant), p.Devise)), gras: true);
        var nombreMois = versements.Select(v => v.Annee * 12 + v.Mois).Distinct().Count();
        if (nombreMois > 1)
        {
            var (premier, dernier) = (versements.MinBy(v => v.Annee * 12 + v.Mois)!, versements.MaxBy(v => v.Annee * 12 + v.Mois)!);
            pdf.Paragraphe(l.T("Ce paiement couvre {0} réunions, de celle du {1} à celle du {2}.", nombreMois,
                l.DateLongue(dateReunion(premier.Annee, premier.Mois)), l.DateLongue(dateReunion(dernier.Annee, dernier.Mois))));
        }
        pdf.Espace(14);
        pdf.Paragraphe(l.T("Encaissé par : {0}", versements[0].Auteur));
        pdf.Espace(20);
        pdf.Paragraphe(l.T("Signature : ______________________________"));
        return pdf.Produire();
    }

    /// <summary>Relevé des cotisations d'un membre pour une année : sert d'attestation de paiement.</summary>
    public static byte[] ReleveCotisations(Services s, long membreId, int annee, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        var membre = s.Membres.Lister(true).First(m => m.Id == membreId);
        var lignes = s.Cotisations.LireCompte(membreId).Where(x => x.Annee == annee).ToList();
        var versements = s.Cotisations.ListerVersements(membreId).Where(v => !v.Annule && v.Date.Year == annee).OrderBy(v => v.Date).ThenBy(v => v.Id).ToList();
        var pdf = new FichierPdf(l.T("Relevé de cotisations {0}, {1}", annee, membre.NomComplet));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Relevé de cotisations {0}", annee));
        pdf.Paragraphe(l.T("Membre : {0}, identifiant {1}", membre.NomComplet, membre.Code));
        if (membre.NomPere != "") pdf.Paragraphe(l.T("Fils ou fille de {0}", membre.NomPere));
        pdf.Paragraphe(l.T("Membre depuis le {0}", l.DateLongue(membre.DateInscription)));
        pdf.Paragraphe(l.T("Cotisation mensuelle : {0}", Montant.Afficher(membre.CotisationMensuelle, p.Devise)));
        pdf.SousTitre(l.T("Cotisations de l'année"));
        if (lignes.Count == 0) pdf.Paragraphe(l.T("Aucune cotisation suivie par le logiciel pour cette année."));
        else
        {
            pdf.Tableau([l.T("Mois"), l.T("Dû"), l.T("Payé"), l.T("Reste")], [2, 1, 1, 1],
                lignes.Select(x => new[] { l.MoisAnnee(x.Annee, x.Mois), Montant.Afficher(x.Du, p.Devise), Montant.Afficher(x.Paye, p.Devise), Montant.Afficher(x.Reste, p.Devise) }), 1, 2, 3);
            pdf.Paragraphe(l.T("Total dû : {0}. Total payé : {1}. Reste à payer : {2}.",
                Montant.Afficher(lignes.Sum(x => x.Du), p.Devise), Montant.Afficher(lignes.Sum(x => x.Paye), p.Devise), Montant.Afficher(lignes.Sum(x => x.Reste), p.Devise)), gras: true);
        }
        pdf.SousTitre(l.T("Versements reçus en {0}", annee));
        if (versements.Count == 0) pdf.Paragraphe(l.T("Aucun versement reçu cette année."));
        else
            pdf.Tableau([l.T("Date"), l.T("Mois de cotisation"), l.T("Mode"), l.T("Montant")], [1.2, 1.6, 1.6, 1],
                versements.Select(v => new[] { Calendrier.DateCourte(v.Date), l.MoisAnnee(v.Annee, v.Mois), v.Reference == "" ? l.T(v.Mode) : $"{l.T(v.Mode)} {v.Reference}", Montant.Afficher(v.Montant, p.Devise) }), 3);
        pdf.Espace(14);
        pdf.Paragraphe(l.T("Relevé établi le {0} par le logiciel du groupe, d'après les paiements enregistrés par le trésorier.", l.DateLongue(s.Aujourdhui)));
        return pdf.Produire();
    }

    /// <summary>Rapport à présenter aux membres : argent, présences et décisions d'une année.</summary>
    public static byte[] RapportAnnuel(Services s, int annee, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        var bilan = s.Caisse.ListerAnnees().FirstOrDefault(a => a.Annee == annee) ?? throw new ErreurMetier("Il n'y a pas de rapport pour cette année.");
        string Argent(decimal v) => Montant.Afficher(v, p.Devise);
        var pdf = new FichierPdf(l.T("Rapport {0}, {1}", annee, p.NomGroupe));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Rapport de l'année {0}", annee));
        if (annee == s.Aujourdhui.Year) pdf.Paragraphe(l.T("Année en cours : situation au {0}.", l.DateLongue(s.Aujourdhui)));

        pdf.SousTitre(l.T("Argent de la réunion"));
        pdf.Tableau(["", l.T("Montant")], [2, 1],
        [
            [l.T("Somme au début de l'année"), Argent(bilan.Solde - bilan.Entrees + bilan.Depenses)],
            [l.T("Argent reçu"), Argent(bilan.Entrees)],
            [l.T("Argent dépensé"), Argent(bilan.Depenses)],
            [l.T(annee == s.Aujourdhui.Year ? "Somme totale aujourd'hui" : "Somme à la fin de l'année"), Argent(bilan.Solde)]
        ], 1);
        if (bilan.CollecteAvant > 0 || bilan.DepensesAvant > 0)
            pdf.Paragraphe(l.T("Dont, avant l'utilisation du logiciel : {0} reçus et {1} dépensés.", Argent(bilan.CollecteAvant), Argent(bilan.DepensesAvant)));

        var mois = s.Caisse.ListerMois(annee);
        if (mois.Count > 0)
        {
            pdf.SousTitre(l.T("Mois par mois"));
            pdf.Tableau([l.T("Mois"), l.T("Reçu"), l.T("Dépensé"), l.T("Somme totale")], [1.2, 1, 1, 1.2],
                mois.Select(m => new[] { l.NomMois(m.Mois), Argent(m.Entrees), Argent(m.Depenses), Argent(m.Solde) }), 1, 2, 3);
        }
        var depenses = s.Caisse.Lister(annee).Where(o => !o.Annule).OrderBy(o => o.Date).ToList();
        if (depenses.Count > 0)
        {
            pdf.SousTitre(l.T("Dépenses et autres entrées"));
            pdf.Tableau([l.T("Date"), l.T("Libellé"), l.T("Entrée"), l.T("Dépense")], [1, 2.4, 1.2, 1.2],
                depenses.Select(o => new[] { Calendrier.DateCourte(o.Date), o.Libelle, o.EstEntree ? Argent(o.Montant) : "", o.EstEntree ? "" : Argent(o.Montant) }), 2, 3);
        }

        var reunions = s.Reunions.ListerAnnee(annee);
        var taux = s.Reunions.ListerTaux(annee);
        pdf.SousTitre(l.T("Présences aux réunions"));
        if (taux.Count == 0) pdf.Paragraphe(l.T("Aucune réunion terminée n'est enregistrée pour cette année."));
        else
        {
            pdf.Tableau([l.T("Réunion"), l.T("Présents"), l.T("Membres"), l.T("Part")], [2.2, 1, 1, 1], taux.Select(t => new[]
            {
                l.DateLongue(reunions[t.Mois - 1].Date), t.Presents.ToString(), t.Total.ToString(), $"{100.0 * t.Presents / t.Total:0} %"
            }), 1, 2, 3);
            pdf.Paragraphe(l.T("Réunions tenues : {0}. Présence moyenne : {1} %.", taux.Count, taux.Average(t => 100.0 * t.Presents / t.Total).ToString("0")));
        }

        var decisions = reunions.SelectMany(r => s.Reunions.ListerPoints(r.Id).Where(x => x.Decision != "").Select(x => (Reunion: r, Point: x))).ToList();
        pdf.SousTitre(l.T("Décisions prises ({0})", decisions.Count));
        if (decisions.Count == 0) pdf.Paragraphe(l.T("Aucune décision n'est enregistrée pour cette année."));
        else
            pdf.Tableau([l.T("Réunion"), l.T("Sujet"), l.T("Décision"), l.T("Suivi")], [1, 1.6, 2.4, 0.8], decisions.Select(d => new[]
            {
                Calendrier.DateCourte(d.Reunion.Date), d.Point.Titre, d.Point.Responsable == "" ? d.Point.Decision : l.T("{0} (responsable : {1})", d.Point.Decision, d.Point.Responsable), l.T(d.Point.Fait ? "Fait" : "À faire")
            }));
        return pdf.Produire();
    }

    private static string ResumeVote(Vote v, Langue l) => l.EstAnglais
        ? $"{v.Question}: for {v.Pour}, against {v.Contre}, abstain {v.Abstention}. {l.T(v.Resultat)}{(v.Ouvert ? " (vote in progress)" : "")}."
        : v.Resume;

    /// <summary>Classeur de l'année : cotisations par mois et par membre, totaux, caisse, collectes et membres.</summary>
    public static byte[] ClasseurAnnee(Services s, int annee, string langue = "fr")
    {
        var l = Langue.De(langue);
        var lignes = Enumerable.Range(1, 12).SelectMany(m => s.Cotisations.ListerMois(annee, m)).ToList();
        return new FichierExcel()
            .Feuille(l.T("Cotisations {0}", annee), [l.T("Mois"), l.T("Identifiant"), l.T("Membre"), l.T("Dû"), l.T("Payé"), l.T("Reste"), l.T("Statut"), l.T("Dernier paiement")],
                lignes.Select(x => new object?[] { l.NomMois(x.Mois), x.Code, x.NomComplet, x.Du, x.Paye, x.Reste, l.T(x.Statut), x.DernierPaiement }))
            .Feuille(l.T("Totaux par mois"), [l.T("Mois"), l.T("Attendu"), l.T("Collecté"), l.T("Reste")],
                s.Cotisations.ListerTotaux(annee).Select(t => new object?[] { l.NomMois(t.Mois), t.Attendu, t.Collecte, t.Reste }))
            .Feuille(l.T("Caisse"), [l.T("Date"), l.T("Type"), l.T("Libellé"), l.T("Montant"), l.T("Enregistré par")],
                s.Caisse.Lister(annee).Where(o => !o.Annule)
                    .Select(o => new object?[] { o.Date, l.T(o.EstEntree ? "Entrée" : "Dépense"), o.Libelle, o.Montant, o.Auteur }))
            .Feuille(l.T("Collectes"), [l.T("Date"), l.T("Collecte"), l.T("Identifiant"), l.T("Membre"), l.T("Donné"), l.T("Mode"), l.T("Référence")],
                s.Caisse.ListerDons(0).Where(d => !d.Annule && d.Date.Year == annee).OrderBy(d => d.Date)
                    .Select(d => new object?[] { d.Date, d.Collecte, d.Code, d.NomComplet, d.Montant, l.T(d.Mode), d.Reference }))
            .Feuille(l.T("Bilan par année"), [l.T("Année"), l.T("Entrées"), l.T("Dépenses"), l.T("Solde à la fin de l'année")],
                s.Caisse.ListerAnnees().Select(a => new object?[] { a.Annee.ToString(), a.Entrees, a.Depenses, a.Solde }))
            .Feuille(l.T("Membres"), [l.T("Identifiant"), l.T("Nom"), l.T("Prénom"), l.T("Téléphone"), l.T("Quartier"), l.T("Commune"), l.T("Pays"), l.T("Inscription"), l.T("Départ"), l.T("Cotisation")],
                s.Membres.Lister(true).Select(m => new object?[] { m.Code, m.Nom, m.Prenom, m.Telephone, m.Quartier, m.Commune, m.Pays, m.DateInscription, m.DateDepart, m.CotisationMensuelle }))
            .Produire();
    }

    /// <summary>Feuille d'une collecte : à lire ou à faire circuler en réunion.</summary>
    public static byte[] FeuilleCollecte(Services s, long id, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        var k = s.Caisse.ListerCollectes().FirstOrDefault(x => x.Id == id) ?? throw new ErreurMetier("Cette collecte n'existe plus.");
        string Argent(decimal v) => Montant.Afficher(v, p.Devise);
        var pdf = new FichierPdf($"{l.T("Collecte")} : {k.Titre}");
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(k.Titre);
        if (k.Motif != "") pdf.Paragraphe(k.Motif);
        pdf.Paragraphe(l.T("Ouverte le {0}.", l.DateLongue(k.Date)) + (k.Echeance is { } e ? " " + l.T("Date limite : {0}.", l.DateLongue(e)) : "")
            + " " + (k.MontantParMembre == 0 ? l.T("Chacun donne ce qu'il veut.") : l.T("{0} demandés à chaque membre.", Argent(k.MontantParMembre))));
        pdf.Paragraphe(l.T("Reçu : {0}, de {1} membres sur {2}.", Argent(k.Recu), k.Donateurs, k.Membres), gras: true);
        var lignes = s.Caisse.LireCollecte(id);
        pdf.Tableau([l.T("Identifiant"), l.T("Membre"), l.T("Donné"), l.T("Reste")], [0.9, 2.6, 1.2, 1.2],
            lignes.Select(x => new[] { x.Code, x.NomComplet, x.Donne == 0 ? "–" : Argent(x.Donne), k.MontantParMembre == 0 ? "" : x.Reste == 0 ? "" : Argent(x.Reste) }), 2, 3);
        return pdf.Produire();
    }

    /// <summary>Une page à lire en début de réunion : la caisse, ce qui a bougé depuis la dernière réunion, les retards, les amendes, les prêts et les collectes.</summary>
    public static byte[] RapportTresorier(Services s, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        string Argent(decimal v) => Montant.Afficher(v, p.Devise);
        string Valeur(string nom, string v) => l.EstAnglais ? $"{l.T(nom)}: {v}" : $"{nom} : {v}";
        var prochaine = s.Reunions.LireProchaine();
        var derniere = s.Reunions.LireDerniereTerminee();
        var depuis = derniere?.Date ?? p.PremiereUtilisation;
        var pdf = new FichierPdf(l.T("Rapport du trésorier, {0}, {1}", p.NomGroupe, Calendrier.DateCourte(prochaine.Date)));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Rapport du trésorier"));
        pdf.Paragraphe(l.T("Pour la réunion du {0}. Situation au {1}.", l.DateLongue(prochaine.Date), l.DateLongue(s.Aujourdhui)));
        pdf.Paragraphe(Valeur("Somme totale de la réunion", Argent(s.Caisse.LireSolde().EnCaisse)), gras: true);

        // Toutes les entrées et sorties d'argent depuis la dernière réunion : cotisations regroupées, opérations détaillées.
        var annees = Enumerable.Range(depuis.Year, s.Aujourdhui.Year - depuis.Year + 1);
        var operations = annees.SelectMany(a => s.Caisse.Lister(a)).Where(o => !o.Annule && o.Date > depuis).OrderBy(o => o.Date).ToList();
        var versements = s.Membres.Lister(true).SelectMany(m => s.Cotisations.ListerVersements(m.Id)).Where(v => !v.Annule && v.Date > depuis).ToList();
        pdf.SousTitre(l.T("Depuis la dernière réunion ({0})", l.DateLongue(depuis)));
        var lignes = new List<string[]>();
        if (versements.Count > 0)
            lignes.Add([Calendrier.DateCourte(versements.Max(v => v.Date)), l.T("Cotisations {0}", "").Trim() + $" ({versements.Select(v => v.MembreId).Distinct().Count()})", Argent(versements.Sum(v => v.Montant)), ""]);
        lignes.AddRange(operations.Select(o => new[] { Calendrier.DateCourte(o.Date), o.Libelle, o.EstEntree ? Argent(o.Montant) : "", o.EstEntree ? "" : Argent(o.Montant) }));
        if (lignes.Count == 0) pdf.Paragraphe(l.T("Rien n'a été encaissé ni dépensé depuis la dernière réunion."));
        else
        {
            pdf.Tableau([l.T("Date"), l.T("Libellé"), l.T("Entrée"), l.T("Dépense")], [1, 2.6, 1.1, 1.1], lignes, 2, 3);
            pdf.Paragraphe(Valeur("Total des entrées", Argent(versements.Sum(v => v.Montant) + operations.Where(o => o.EstEntree).Sum(o => o.Montant))) + ". "
                + Valeur("Total des dépenses", Argent(operations.Where(o => !o.EstEntree).Sum(o => o.Montant))) + ".");
        }

        var mois = s.Cotisations.ListerMois(s.Aujourdhui.Year, s.Aujourdhui.Month).Where(x => x.Du > 0).ToList();
        pdf.SousTitre(l.T("Cotisations de {0}", l.MoisAnnee(s.Aujourdhui.Year, s.Aujourdhui.Month)));
        pdf.Paragraphe(l.T("{0} payées sur {1} attendus ({2} membres sur {3} à jour pour ce mois).",
            Argent(mois.Sum(x => Math.Min(x.Paye, x.Du))), Argent(mois.Sum(x => x.Du)), mois.Count(x => x.Reste == 0), mois.Count));

        var retards = s.Cotisations.ListerRetards();
        pdf.SousTitre(l.T("Membres en retard ({0})", retards.Count));
        if (retards.Count == 0) pdf.Paragraphe(l.T("Aucun membre n'est en retard."));
        else pdf.Tableau([l.T("Identifiant"), l.T("Membre"), l.T("Mois en retard"), l.T("Montant dû")], [0.9, 2.4, 1, 1.2],
            retards.Select(r => new[] { r.Code, r.NomComplet, r.NombreMois.ToString(), Argent(r.Montant) }), 2, 3);

        var amendes = s.Caisse.ListerAmendes(0).Where(a => a.Due).ToList();
        if (amendes.Count > 0)
        {
            pdf.SousTitre(l.T("Amendes non payées ({0})", amendes.Count));
            pdf.Tableau([l.T("Date"), l.T("Membre"), l.T("Motif"), l.T("Montant")], [1, 1.8, 2.4, 1],
                amendes.Select(a => new[] { Calendrier.DateCourte(a.Date), a.NomComplet, a.Motif, Argent(a.Montant) }), 3);
        }
        var prets = s.Caisse.ListerPrets(0).Where(x => !x.Annule && x.Reste > 0).ToList();
        if (prets.Count > 0)
        {
            pdf.SousTitre(l.T("Prêts en cours ({0})", prets.Count));
            pdf.Tableau([l.T("Membre"), l.T("Prêté"), l.T("Remboursé"), l.T("Reste")], [2.2, 1.2, 1.2, 1.2],
                prets.Select(x => new[] { x.NomComplet, Argent(x.Montant), Argent(x.Rembourse), Argent(x.Reste) }), 1, 2, 3);
        }
        var collectes = s.Caisse.ListerCollectes().Where(k => k.Ouverte).ToList();
        if (collectes.Count > 0)
        {
            pdf.SousTitre(l.T("Collectes ouvertes ({0})", collectes.Count));
            pdf.Tableau([l.T("Collecte"), l.T("Demandé"), l.T("Reçu"), l.T("Donateurs")], [2.4, 1.2, 1.2, 1],
                collectes.Select(k => new[] { k.Titre, k.MontantParMembre == 0 ? l.T("Libre") : Argent(k.MontantParMembre), Argent(k.Recu), l.T("{0} sur {1}", k.Donateurs, k.Membres) }), 1, 2, 3);
        }
        pdf.Espace(16);
        pdf.Paragraphe(l.T("Préparé par : {0}", s.Moi.NomComplet));
        return pdf.Produire();
    }
}
