namespace ReunionMensuelle.Core;

/// <summary>Présences d'un membre sur une période : sert à la liste des membres imprimable et à son classeur.</summary>
public sealed record StatMembre(Membre Membre, int Presents, int Excuses, int Absents)
{
    public int Reunions => Presents + Excuses + Absents;
    public double? Taux => Reunions == 0 ? null : (double)Presents / Reunions;

    /// <summary>Régulier : présent à 80 % des réunions au moins. Irrégulier : de 50 à 79 %. Souvent absent : moins de 50 %.</summary>
    public string Assiduite => Taux switch
    {
        null => "Pas encore de réunion",
        >= 0.8 => "Régulier",
        >= 0.5 => "Irrégulier",
        _ => "Souvent absent"
    };
}

public static partial class DocumentsReunion
{
    private static Reunion TrouverReunion(Services s, long id) =>
        Enumerable.Range(Calendrier.PremiereAnnee, s.Aujourdhui.Year + 3 - Calendrier.PremiereAnnee)
            .SelectMany(a => s.Reunions.ListerAnnee(a)).FirstOrDefault(r => r.Id == id) ?? throw new ErreurMetier("Cette réunion n'existe plus.");

    /// <summary>
    /// Rapport complet d'une réunion : présences, argent reçu et dépensé ce jour-là, cotisations du mois, amendes, dons,
    /// caisse avant et après, points débattus, décisions et votes.
    /// </summary>
    public static byte[] RapportReunion(Services s, long reunionId, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        var r = TrouverReunion(s, reunionId);
        string Argent(decimal v) => Montant.Afficher(v, p.Devise);
        string Valeur(string nom, string v) => l.EstAnglais ? $"{l.T(nom)}: {v}" : $"{nom} : {v}";

        var pdf = new FichierPdf(l.T("Rapport de la réunion du {0}, {1}", Calendrier.DateCourte(r.Date), p.NomGroupe));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Rapport de la réunion"));
        pdf.Paragraphe(l.T("Réunion du {0}, {1}", l.DateLongue(r.Date), l.Horaire), gras: true);
        if (r.Lieu != "") pdf.Paragraphe(l.T("Lieu : {0}", r.Lieu));
        pdf.Paragraphe(r.Statut switch
        {
            StatutReunion.Terminee => l.T("Réunion terminée."),
            StatutReunion.Annulee => l.T("Réunion annulée."),
            _ => l.T("Version provisoire : la réunion n'est pas encore terminée.")
        });

        // ---------- Présences ----------
        var presences = s.Reunions.ListerPresences(reunionId);
        var (presents, excuses, absents) = (presences.Where(x => x.Statut == StatutPresence.Present).ToList(),
            presences.Where(x => x.Statut == StatutPresence.Excuse).ToList(), presences.Where(x => x.Statut == StatutPresence.Absent).ToList());
        var nonNotes = presences.Count(x => x.Statut is null);
        pdf.SousTitre(l.T("Présences"));
        var chiffres = new List<string[]>
        {
            new[] { l.T("Membres attendus"), presences.Count.ToString() },
            new[] { l.T("Présents"), presents.Count.ToString() },
            new[] { l.T("Absents excusés"), excuses.Count.ToString() },
            new[] { l.T("Absents"), absents.Count.ToString() }
        };
        if (nonNotes > 0) chiffres.Add([l.T("Pas encore notés"), nonNotes.ToString()]);
        chiffres.Add([l.T("Taux de présence"), presences.Count == 0 ? "–" : $"{100.0 * presents.Count / presences.Count:0} %"]);
        pdf.Tableau(["", l.T("Nombre")], [3, 1], chiffres, 1);
        void Noms(string titre, List<LignePresence> liste)
        {
            pdf.Paragraphe($"{l.T(titre)} ({liste.Count})", gras: true);
            pdf.Paragraphe(liste.Count == 0 ? l.T("Aucun")
                : string.Join(", ", liste.Select(x => x.Motif == "" ? $"{x.NomComplet} ({x.Code})" : l.T("{0} (motif : {1})", $"{x.NomComplet} ({x.Code})", x.Motif))), retrait: 12);
            pdf.Espace(4);
        }
        Noms("Présents", presents);
        Noms("Absents excusés", excuses);
        Noms("Absents", absents);

        // ---------- Argent du jour ----------
        var membres = s.Membres.Lister(true);
        var tousVersements = membres.SelectMany(m => s.Cotisations.ListerVersements(m.Id)).Where(v => !v.Annule).ToList();
        var duJour = tousVersements.Where(v => v.Date == r.Date).ToList();
        var annees = Enumerable.Range(r.Date.Year, Math.Max(0, s.Aujourdhui.Year - r.Date.Year) + 1);
        var operations = annees.SelectMany(a => s.Caisse.Lister(a)).Where(o => !o.Annule && o.Date >= r.Date).ToList();
        var operationsDuJour = operations.Where(o => o.Date == r.Date).OrderBy(o => o.Id).ToList();

        pdf.SousTitre(l.T("Cotisations encaissées le jour de la réunion"));
        if (duJour.Count == 0) pdf.Paragraphe(l.T("Aucune cotisation encaissée ce jour-là."));
        else
        {
            var parMembre = duJour.GroupBy(v => v.MembreId).Select(g =>
            {
                var m = membres.First(x => x.Id == g.Key);
                var mois = g.Select(v => (v.Annee, v.Mois)).Distinct().OrderBy(x => x.Annee * 12 + x.Mois).ToList();
                var periode = mois.Count == 1 ? l.MoisAnnee(mois[0].Annee, mois[0].Mois)
                    : l.T("{0} à {1} ({2} mois)", l.MoisAnnee(mois[0].Annee, mois[0].Mois), l.MoisAnnee(mois[^1].Annee, mois[^1].Mois), mois.Count);
                return new[] { m.Code, m.NomComplet, periode, l.T(g.First().Mode), Argent(g.Sum(v => v.Montant)) };
            }).OrderBy(x => x[1]).ToList();
            pdf.Tableau([l.T("Identifiant"), l.T("Membre"), l.T("Mois payés"), l.T("Mode"), l.T("Montant")], [0.9, 2, 2, 1.1, 1.1], parMembre, 4);
            pdf.Paragraphe(Valeur("Total des cotisations du jour", Argent(duJour.Sum(v => v.Montant))), gras: true);
            var avance = duJour.Where(v => v.Annee * 12 + v.Mois > r.Date.Year * 12 + r.Date.Month).ToList();
            if (avance.Count > 0)
                pdf.Paragraphe(l.T("Dont {0} payés d'avance pour les réunions suivantes.", Argent(avance.Sum(v => v.Montant))));
        }

        var lignesMois = s.Cotisations.ListerMois(r.Date.Year, r.Date.Month).Where(x => x.Du > 0).ToList();
        pdf.SousTitre(l.T("Cotisations du mois de {0}", l.MoisAnnee(r.Date.Year, r.Date.Month)));
        pdf.Paragraphe(l.T("{0} payées sur {1} attendus ({2} membres sur {3} à jour pour ce mois).",
            Argent(lignesMois.Sum(x => Math.Min(x.Paye, x.Du))), Argent(lignesMois.Sum(x => x.Du)), lignesMois.Count(x => x.Reste == 0), lignesMois.Count));
        var nonPayes = lignesMois.Where(x => x.Reste > 0).OrderBy(x => x.NomComplet).ToList();
        if (nonPayes.Count > 0)
            pdf.Tableau([l.T("Identifiant"), l.T("Membre"), l.T("Situation"), l.T("Reste")], [0.9, 2.6, 1.2, 1.2],
                nonPayes.Select(x => new[] { x.Code, x.NomComplet, l.T(x.Statut), Argent(x.Reste) }), 3);

        var amendes = s.Caisse.ListerAmendes(0).Where(a => !a.Annulee && (a.ReunionId == reunionId || a.Date == r.Date || a.PayeeLe == r.Date)).ToList();
        if (amendes.Count > 0)
        {
            pdf.SousTitre(l.T("Amendes ({0})", amendes.Count));
            pdf.Tableau([l.T("Membre"), l.T("Motif"), l.T("Montant"), l.T("Situation")], [1.8, 2.4, 1, 1.1],
                amendes.Select(a => new[] { a.NomComplet, a.Motif, Argent(a.Montant), a.PayeeLe is { } d ? l.T("Payée le {0}", Calendrier.DateCourte(d)) : l.T("Due") }), 2);
        }

        var dons = s.Caisse.ListerDons(0).Where(d => !d.Annule && d.Date == r.Date).ToList();
        if (dons.Count > 0)
        {
            pdf.SousTitre(l.T("Dons aux collectes ({0})", dons.Count));
            pdf.Tableau([l.T("Collecte"), l.T("Membre"), l.T("Mode"), l.T("Montant")], [2.2, 1.8, 1, 1.1],
                dons.Select(d => new[] { d.Collecte, d.NomComplet, l.T(d.Mode), Argent(d.Montant) }), 3);
        }

        pdf.SousTitre(l.T("Autres entrées et dépenses du jour"));
        if (operationsDuJour.Count == 0) pdf.Paragraphe(l.T("Aucune autre opération ce jour-là."));
        else pdf.Tableau([l.T("Libellé"), l.T("Catégorie"), l.T("Entrée"), l.T("Dépense")], [2.4, 1.4, 1.1, 1.1],
            operationsDuJour.Select(o => new[] { o.Libelle, l.T(o.Categorie), o.EstEntree ? Argent(o.Montant) : "", o.EstEntree ? "" : Argent(o.Montant) }), 2, 3);

        // Caisse à la fin du jour : la somme d'aujourd'hui, moins tout ce qui a bougé après la réunion.
        if (r.Date <= s.Aujourdhui)
        {
            var maintenant = s.Caisse.LireSolde().EnCaisse;
            var apres = tousVersements.Where(v => v.Date > r.Date).Sum(v => v.Montant)
                + operations.Where(o => o.Date > r.Date).Sum(o => o.EstEntree ? o.Montant : -o.Montant);
            var finJour = maintenant - apres;
            var jour = duJour.Sum(v => v.Montant) + operationsDuJour.Sum(o => o.EstEntree ? o.Montant : -o.Montant);
            pdf.SousTitre(l.T("Caisse"));
            pdf.Tableau(["", l.T("Montant")], [3, 1.2],
            [
                [l.T("Somme avant la réunion"), Argent(finJour - jour)],
                [l.T("Reçu ce jour-là"), Argent(duJour.Sum(v => v.Montant) + operationsDuJour.Where(o => o.EstEntree).Sum(o => o.Montant))],
                [l.T("Dépensé ce jour-là"), Argent(operationsDuJour.Where(o => !o.EstEntree).Sum(o => o.Montant))],
                [l.T("Somme à la fin de la réunion"), Argent(finJour)]
            ], 1);
        }

        // ---------- Points, décisions et votes ----------
        var points = s.Reunions.ListerPoints(reunionId);
        var votes = s.Reunions.ListerVotes(reunionId);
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
                    point.Echeance is { } e ? l.T("échéance : {0}", Calendrier.DateCourte(e)) : "",
                    l.T(point.Fait ? "Fait" : "À faire")
                }.Where(x => x != ""));
                pdf.Paragraphe(l.T("Suivi : {0}", suivi), retrait: 16);
            }
            foreach (var vote in votes.Where(v => v.PointId == point.Id))
                pdf.Paragraphe(l.T("Vote : {0}", ResumeVote(vote, l)), retrait: 16);
            pdf.Espace(6);
        }
        var decisions = points.Where(x => x.Decision != "").ToList();
        if (decisions.Count > 0)
        {
            pdf.SousTitre(l.T("Décisions à suivre ({0})", decisions.Count));
            pdf.Tableau([l.T("Décision"), l.T("Responsable"), l.T("Échéance"), l.T("Suivi")], [2.8, 1.3, 1, 0.8],
                decisions.Select(d => new[] { d.Decision, d.Responsable, d.Echeance is { } e ? Calendrier.DateCourte(e) : "", l.T(d.Fait ? "Fait" : "À faire") }));
        }

        var suivante = Enumerable.Range(r.Date.Year, 2).Where(a => a <= s.Aujourdhui.Year + 5).SelectMany(a => s.Reunions.ListerAnnee(a))
            .FirstOrDefault(x => x.Date > r.Date && x.Statut != StatutReunion.Annulee);
        if (suivante is not null)
        {
            pdf.Espace(8);
            pdf.Paragraphe(l.T("Prochaine réunion : {0}, {1}.", l.DateLongue(suivante.Date), l.Horaire), gras: true);
        }
        pdf.Espace(24);
        pdf.Tableau([l.T("Le président"), l.T("Le secrétaire"), l.T("Le trésorier")], [1, 1, 1],
            [[l.T("Signature :\u00A0"), l.T("Signature :\u00A0"), l.T("Signature :\u00A0")]]);
        pdf.Paragraphe(l.T("Rapport établi le {0} par {1}.", l.DateLongue(s.Aujourdhui), s.Moi.NomComplet));
        return pdf.Produire();
    }

    /// <summary>Présences de chaque membre actif aux réunions terminées d'une année (0 : depuis le début).</summary>
    public static List<StatMembre> StatistiquesMembres(Services s, int annee)
    {
        var annees = annee == 0 ? Enumerable.Range(Calendrier.PremiereAnnee, s.Aujourdhui.Year - Calendrier.PremiereAnnee + 1) : [annee];
        var reunions = annees.SelectMany(a => s.Reunions.ListerAnnee(a)).Where(r => r.Statut == StatutReunion.Terminee).ToList();
        var lignes = reunions.SelectMany(r => s.Reunions.ListerPresences(r.Id)).Where(x => x.Statut is not null).ToLookup(x => x.MembreId);
        return s.Membres.Lister(false).Select(m =>
        {
            var h = lignes[m.Id].ToList();
            return new StatMembre(m, h.Count(x => x.Statut == StatutPresence.Present), h.Count(x => x.Statut == StatutPresence.Excuse),
                h.Count(x => x.Statut == StatutPresence.Absent));
        }).OrderBy(x => x.Membre.DateInscription).ThenBy(x => x.Membre.Id).ToList(); // premiers inscrits en haut
    }

    private static string Periode(Langue l, int annee) => annee == 0 ? l.T("depuis le début") : l.T("en {0}", annee);

    private static string Lieu(Membre m) => ListePays.EstGuinee(m.Pays) ? $"{m.Quartier}, {m.Commune}" : $"{m.Commune}, {m.Pays}";

    /// <summary>Liste imprimable des membres inscrits, avec leurs présences, absences et leur assiduité.</summary>
    public static byte[] ListeMembres(Services s, int annee, string langue = "fr")
    {
        var l = Langue.De(langue);
        var p = s.Admins.LireParametres();
        var stats = StatistiquesMembres(s, annee);
        var annees = annee == 0 ? Enumerable.Range(Calendrier.PremiereAnnee, s.Aujourdhui.Year - Calendrier.PremiereAnnee + 1) : [annee];
        var tenues = annees.SelectMany(a => s.Reunions.ListerAnnee(a)).Count(r => r.Statut == StatutReunion.Terminee);

        var pdf = new FichierPdf(l.T("Liste des membres, {0}", p.NomGroupe));
        pdf.EnTete(p.NomGroupe);
        pdf.Titre(l.T("Liste des membres inscrits"));
        pdf.Paragraphe(l.T("Situation au {0}. Présences {1} ({2} réunions tenues).", l.DateLongue(s.Aujourdhui), Periode(l, annee), tenues) + " " + l.T("Membres dans l'ordre d'inscription."));

        var avecReunions = stats.Where(x => x.Taux is not null).ToList();
        pdf.SousTitre(l.T("En résumé"));
        pdf.Tableau(["", l.T("Nombre")], [3, 1],
        [
            [l.T("Membres inscrits"), stats.Count.ToString()],
            [l.T("En Guinée"), stats.Count(x => ListePays.EstGuinee(x.Membre.Pays)).ToString()],
            [l.T("À l'extérieur du pays"), stats.Count(x => !ListePays.EstGuinee(x.Membre.Pays)).ToString()],
            [l.T("Réguliers (80 % de présence ou plus)"), stats.Count(x => x.Assiduite == "Régulier").ToString()],
            [l.T("Irréguliers (de 50 à 79 %)"), stats.Count(x => x.Assiduite == "Irrégulier").ToString()],
            [l.T("Souvent absents (moins de 50 %)"), stats.Count(x => x.Assiduite == "Souvent absent").ToString()],
            [l.T("Présence moyenne"), avecReunions.Count == 0 ? "–" : $"{100 * avecReunions.Average(x => x.Taux!.Value):0} %"]
        ], 1);

        pdf.SousTitre(l.T("Les membres ({0})", stats.Count));
        pdf.Tableau(["#", l.T("Membre"), l.T("Inscrit le"), l.T("Lieu"), l.T("Prés."), l.T("Exc."), l.T("Abs."), l.T("Taux"), l.T("Assiduité")],
            [0.42, 2.0, 1.45, 1.45, 0.78, 0.72, 0.72, 0.9, 1.25],
            stats.Select((x, i) => new[]
            {
                (i + 1).ToString(), $"{x.Membre.NomComplet} ({x.Membre.Code})\u00A0· {x.Membre.Telephone}", Calendrier.DateCourte(x.Membre.DateInscription), Lieu(x.Membre),
                x.Presents.ToString(), x.Excuses.ToString(), x.Absents.ToString(), x.Taux is { } t ? $"{100 * t:0} %" : "–", l.T(x.Assiduite)
            }), 4, 5, 6, 7);
        pdf.Paragraphe(l.T("Prés. : présent ; Exc. : absent excusé ; Abs. : absent sans excuse. Taux : part des réunions où le membre était présent."));
        return pdf.Produire();
    }

    /// <summary>Même liste en classeur Excel, avec toutes les coordonnées.</summary>
    public static byte[] ClasseurMembres(Services s, int annee, string langue = "fr")
    {
        var l = Langue.De(langue);
        var stats = StatistiquesMembres(s, annee);
        return new FichierExcel()
            .Feuille(l.T("Membres"), [l.T("Identifiant"), l.T("Nom"), l.T("Prénom"), l.T("Nom du père"), l.T("Téléphone"), l.T("Courriel"), l.T("Quartier"),
                    l.T("Commune ou ville"), l.T("Pays"), l.T("Inscription"), l.T("Cotisation"), l.T("Présent"), l.T("Excusé"), l.T("Absent"), l.T("Réunions"),
                    l.T("Taux de présence (%)"), l.T("Assiduité")],
                stats.Select(x => new object?[]
                {
                    x.Membre.Code, x.Membre.Nom, x.Membre.Prenom, x.Membre.NomPere, x.Membre.Telephone, x.Membre.Courriel, x.Membre.Quartier, x.Membre.Commune,
                    x.Membre.Pays, x.Membre.DateInscription, x.Membre.CotisationMensuelle, x.Presents, x.Excuses, x.Absents, x.Reunions,
                    x.Taux is { } t ? (int)Math.Round(100 * t) : null, l.T(x.Assiduite)
                }))
            .Feuille(l.T("Résumé"), [l.T("Période"), l.T("Valeur")],
            [
                [l.T("Présences"), Periode(l, annee)],
                [l.T("Membres inscrits"), stats.Count],
                [l.T("À l'extérieur du pays"), stats.Count(x => !ListePays.EstGuinee(x.Membre.Pays))],
                [l.T("Régulier"), stats.Count(x => x.Assiduite == "Régulier")],
                [l.T("Irrégulier"), stats.Count(x => x.Assiduite == "Irrégulier")],
                [l.T("Souvent absent"), stats.Count(x => x.Assiduite == "Souvent absent")]
            ])
            .Produire();
    }
}
