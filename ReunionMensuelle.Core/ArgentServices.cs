using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

/// <summary>
/// Une cotisation est due du mois d'inscription au mois de départ, tous deux inclus, et jamais avant
/// le début du suivi choisi dans les paramètres. Chaque paiement est un versement distinct.
/// </summary>
internal sealed partial class CotisationService(Contexte c) : ICotisationService
{
    private sealed record Donnees(
        List<Membre> Membres, Dictionary<(long, int), decimal> Tarifs, ILookup<(long, int), Versement> Versements, int Debut)
    {
        public bool EstDu(Membre m, int periode) =>
            periode >= Debut && periode >= Calendrier.Periode(m.DateInscription)
            && (m.DateDepart is not { } d || periode <= Calendrier.Periode(d));

        public LigneCotisation Ligne(Membre m, int periode)
        {
            var versements = Versements[(m.Id, periode)].ToList();
            var du = EstDu(m, periode) ? Tarifs.GetValueOrDefault((m.Id, periode), m.CotisationMensuelle) : 0m;
            var (annee, mois) = Calendrier.DepuisPeriode(periode);
            return new LigneCotisation(m.Id, m.Code, m.NomComplet, annee, mois, du, versements.Sum(v => v.Montant),
                versements.Count == 0 ? null : versements.Max(v => v.Date));
        }
    }

    private Donnees Charger(long? membreId = null)
    {
        var membres = new MembreService(c).Lister(true).Where(m => membreId is null || m.Id == membreId).ToList();
        if (membreId is not null && membres.Count == 0) throw new ErreurMetier("Ce membre n'existe plus.");
        return new Donnees(
            membres,
            c.Bd.Lire("SELECT membre_id, periode, du_cents FROM tarif_mois WHERE $m IS NULL OR membre_id = $m",
                l => ((l.GetInt64(0), l.GetInt32(1)), Montant.DepuisCents(l.GetInt64(2))), ("$m", membreId))
                .ToDictionary(x => x.Item1, x => x.Item2),
            LireVersements("WHERE annule = 0 AND ($m IS NULL OR membre_id = $m)", ("$m", membreId))
                .ToLookup(v => (v.MembreId, Calendrier.Periode(v.Annee, v.Mois))),
            Calendrier.Periode(ParametresEnBase.Lire(c.Bd).PremiereUtilisation));
    }

    private List<Versement> LireVersements(string suite, params (string, object?)[] parametres) => c.Bd.Lire(
        "SELECT id, membre_id, periode, montant_cents, date, mode, auteur, annule, reference FROM versement " + suite,
        l =>
        {
            var (annee, mois) = Calendrier.DepuisPeriode(l.GetInt32(2));
            return new Versement(l.GetInt64(0), l.GetInt64(1), annee, mois, Montant.DepuisCents(l.GetInt64(3)),
                DepuisIso(l.GetString(4)), l.GetString(5), l.GetString(6), l.GetInt32(7) == 1, l.GetString(8));
        }, parametres);

    private static List<LigneCotisation> Mois(Donnees d, int periode) => d.Membres
        .Where(m => d.EstDu(m, periode) || d.Versements.Contains((m.Id, periode)))
        .Select(m => d.Ligne(m, periode)).ToList();

    public List<LigneCotisation> ListerMois(int annee, int mois) => Mois(Charger(), Calendrier.Periode(annee, mois));

    public List<TotalMois> ListerTotaux(int annee)
    {
        var d = Charger();
        return Enumerable.Range(1, 12).Select(mois =>
        {
            var lignes = Mois(d, Calendrier.Periode(annee, mois));
            return new TotalMois(mois, lignes.Sum(l => l.Paye), lignes.Sum(l => l.Du));
        }).ToList();
    }

    public List<LigneCotisation> LireCompte(long membreId)
    {
        var d = Charger(membreId);
        var m = d.Membres[0];
        var periodes = d.Versements.Select(v => v.Key.Item2).ToHashSet();
        for (var p = Math.Max(d.Debut, Calendrier.Periode(m.DateInscription)); p <= Calendrier.Periode(c.Aujourdhui); p++)
            if (d.EstDu(m, p)) periodes.Add(p);
        return periodes.Order().Select(p => d.Ligne(m, p)).ToList();
    }

    public List<Versement> ListerVersements(long membreId) =>
        LireVersements("WHERE membre_id = $m ORDER BY date DESC, id DESC", ("$m", membreId));

    public List<Retard> ListerRetards()
    {
        var d = Charger();
        var fin = Calendrier.Periode(c.Aujourdhui);
        return d.Membres.Where(m => m.EstActif).Select(m =>
        {
            var mois = 0;
            var montant = 0m;
            for (var p = Math.Max(d.Debut, Calendrier.Periode(m.DateInscription)); p <= fin; p++)
                if (d.Ligne(m, p).Reste is var reste and > 0) { mois++; montant += reste; }
            return new Retard(m.Id, m.Code, m.NomComplet, m.Telephone, m.Courriel, m.Pays, mois, montant);
        }).Where(r => r.Montant > 0).OrderByDescending(r => r.Montant).ThenBy(r => r.NomComplet).ToList();
    }

    public Versement Verser(long membreId, int annee, int mois, decimal montant, DateOnly date, string mode)
    {
        VerifierDate(c, date);
        if (montant <= 0) throw new ErreurMetier("Le montant versé doit être plus grand que zéro.");
        var d = Charger(membreId);
        var ligne = d.Ligne(d.Membres[0], Calendrier.Periode(annee, mois));
        if (ligne.Du == 0) throw new ErreurMetier($"Aucune cotisation n'est due par {ligne.NomComplet} pour {Calendrier.MoisAnneeMinuscule(annee, mois)}.");
        // Empêche aussi d'enregistrer deux fois le même paiement depuis deux ordinateurs.
        if (montant > ligne.Reste)
            throw new ErreurMetier(ligne.Reste == 0
                ? $"{Calendrier.MoisAnnee(annee, mois)} est déjà payé par {ligne.NomComplet}."
                : $"Il ne reste que {Montant.Nombre(ligne.Reste)} à payer pour {Calendrier.MoisAnneeMinuscule(annee, mois)}. Enregistrez le surplus sur un autre mois.");
        return Ecrire(ligne, [(Calendrier.Periode(annee, mois), montant)], date, mode)[0];
    }

    public List<Versement> VerserPeriode(long membreId, DateOnly premierMois, DateOnly dernierMois, DateOnly date, string mode) =>
        EncaisserPeriode(membreId, premierMois, dernierMois, date, mode, "");

    public List<Versement> EncaisserPeriode(long membreId, DateOnly premierMois, DateOnly dernierMois, DateOnly date, string mode, string reference)
    {
        reference = VerifierReference(c.Bd, reference);
        VerifierDate(c, date);
        var (de, a) = (Calendrier.Periode(premierMois), Calendrier.Periode(dernierMois));
        if (de > a) throw new ErreurMetier("Le premier mois doit être avant le dernier.");
        if (a > Calendrier.Periode(c.Aujourdhui) + 24) throw new ErreurMetier("Un paiement d'avance est limité à 24 mois.");
        var d = Charger(membreId);
        var lignes = Enumerable.Range(de, a - de + 1).Select(p => d.Ligne(d.Membres[0], p)).Where(l => l.Reste > 0).ToList();
        if (lignes.Count == 0) throw new ErreurMetier("Il n'y a rien à payer pour cette période.");
        return Ecrire(lignes[0], lignes.Select(l => (Calendrier.Periode(l.Annee, l.Mois), l.Reste)).ToList(), date, mode, reference);
    }

    private List<Versement> Ecrire(LigneCotisation membre, List<(int Periode, decimal Montant)> montants, DateOnly date, string mode, string reference = "",
        IEnumerable<Requete>? autres = null)
    {
        var premier = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM versement");
        var mois = montants.Select(m => Calendrier.DepuisPeriode(m.Periode)).Select(m => Calendrier.MoisAnneeMinuscule(m.Annee, m.Mois)).ToList();
        // Encaissé par le bureau : le membre est prévenu sur son téléphone. L'envoi attend 2 minutes, le temps d'un « Annuler ».
        // (Un paiement déclaré par le membre a déjà son propre message « Paiement confirmé ».)
        if (autres is null)
        {
            var (total, devise) = (montants.Sum(m => m.Montant), ParametresEnBase.Lire(c.Bd).Devise);
            var periodes = montants.Select(m => Calendrier.DepuisPeriode(m.Periode)).ToList();
            var en = periodes.Select(p => new DateOnly(p.Annee, p.Mois, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en"))).ToList();
            var fr = $"{Avis.PaiementRecu} {Montant.Afficher(total, devise)} pour {(mois.Count == 1 ? mois[0] : $"{mois.Count} mois, de {mois[0]} à {mois[^1]}")}. Merci ! Votre reçu est dans votre espace.";
            var anglais = $"Payment received: {Montant.Afficher(total, devise)} for {(en.Count == 1 ? en[0] : $"{en.Count} months, {en[0]} to {en[^1]}")}. Thank you! Your receipt is in your space.";
            autres = [Avis.Pour(membre.MembreId, fr, anglais, c.Maintenant().AddMinutes(2))];
        }
        c.Executer("Versement",
            $"{membre.Code} {membre.NomComplet} : {Montant.Nombre(montants.Sum(m => m.Montant))} pour {(mois.Count == 1 ? mois[0] : $"{mois.Count} mois, de {mois[0]} à {mois[^1]}")}",
            montants.Select((m, i) => new Requete(
                """
                INSERT INTO versement (id, membre_id, periode, montant_cents, date, mode, auteur, reference)
                VALUES ($id, $m, $p, $montant, $date, $mode, $auteur, $ref)
                """, ("$ref", reference),
                ("$id", premier + i), ("$m", membre.MembreId), ("$p", m.Periode), ("$montant", Montant.EnCents(m.Montant)),
                ("$date", Iso(date)), ("$mode", mode.Trim()), ("$auteur", c.Moi.NomComplet))).Concat(autres ?? []));
        return LireVersements("WHERE id >= $id ORDER BY id", ("$id", premier));
    }

    public void AnnulerVersement(long id)
    {
        var v = LireVersements("WHERE id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Ce versement n'existe plus.");
        if (v.Annule) return;
        var m = new MembreService(c).Trouver(v.MembreId);
        c.Executer("Versement annulé", $"{m.Code} {m.NomComplet} : {Montant.Nombre(v.Montant)} pour {Calendrier.MoisAnneeMinuscule(v.Annee, v.Mois)}",
            new Requete("UPDATE versement SET annule = 1 WHERE id = $id", ("$id", id)),
            // Annulé tout de suite (« Annuler ») : le message « Paiement reçu » pas encore parti ne part plus.
            new Requete("DELETE FROM avis_membre WHERE membre_id = $m AND envoye = 0 AND texte_fr LIKE $t", ("$m", v.MembreId), ("$t", Avis.PaiementRecu + "%")));
    }

    /// <summary>Une référence de transaction ne sert qu'une fois : évite d'enregistrer deux fois le même paiement.</summary>
    internal static string VerifierReference(BaseDeDonnees bd, string? reference)
    {
        var r = (reference ?? "").Trim();
        if (r.Length > 60) throw new ErreurMetier("La référence est trop longue (60 caractères au plus).");
        if (r != "" && bd.Nombre(
                "SELECT (SELECT COUNT(*) FROM versement WHERE annule = 0 AND reference = $r COLLATE NOCASE) + "
                + "(SELECT COUNT(*) FROM don d JOIN operation o ON o.id = d.operation_id WHERE o.annule = 0 AND d.reference = $r COLLATE NOCASE)", ("$r", r)) > 0)
            throw new ErreurMetier($"La référence {r} est déjà enregistrée : ce paiement a sans doute déjà été encaissé.");
        return r;
    }

    internal static void VerifierDate(Contexte c, DateOnly date)
    {
        if (date > c.Aujourdhui) throw new ErreurMetier("La date ne peut pas être dans le futur.");
        // Sinon, la même somme pourrait être comptée ici et dans les totaux des années précédentes.
        if (ParametresEnBase.Lire(c.Bd).PremiereUtilisation is var premiere && date < premiere)
            throw new ErreurMetier($"Le logiciel suit l'argent depuis {Calendrier.MoisAnneeMinuscule(premiere.Year, premiere.Month)}."
                + " Pour une date plus ancienne, inscrivez le total de l'année dans Caisse, « Années précédentes ».");
    }
}

internal sealed partial class CaisseService(Contexte c) : ICaisseService
{
    public List<Operation> Lister(int annee) => Lire("WHERE date LIKE $a ORDER BY date DESC, id DESC", ("$a", $"{annee:0000}-%"));

    private List<Operation> Lire(string suite, params (string, object?)[] parametres) => c.Bd.Lire(
        """
        SELECT id, date, entree, libelle, montant_cents, auteur, annule, EXISTS (SELECT 1 FROM piece WHERE operation_id = operation.id), categorie,
            CASE WHEN EXISTS (SELECT 1 FROM amende WHERE operation_id = operation.id) THEN 'amende'
                 WHEN EXISTS (SELECT 1 FROM pret WHERE operation_id = operation.id) THEN 'prêt'
                 WHEN EXISTS (SELECT 1 FROM remboursement WHERE operation_id = operation.id) THEN 'remboursement' ELSE '' END
        FROM operation
        """ + " " + suite,
        l => new Operation(l.GetInt64(0), DepuisIso(l.GetString(1)), l.GetInt32(2) == 1, l.GetString(3),
            Montant.DepuisCents(l.GetInt64(4)), l.GetString(5), l.GetInt32(6) == 1, l.GetInt32(7) == 1, l.GetString(8), l.GetString(9)), parametres);

    private Operation TrouverOperation(long id) =>
        Lire("WHERE id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette opération n'existe plus.");

    // ---------- Factures ----------

    public const int TaillePieceMax = 5 * 1024 * 1024;

    public PieceJointe? LirePiece(long operationId) => c.Bd.Lire(
        "SELECT type, donnees FROM piece WHERE operation_id = $id",
        l => new PieceJointe(l.GetString(0), (byte[])l.GetValue(1)), ("$id", operationId)).FirstOrDefault();

    public void JoindrePiece(long operationId, PieceJointe piece)
    {
        var o = TrouverOperation(operationId);
        var d = VerifierPiece(piece, TaillePieceMax);
        c.Executer("Facture jointe", $"{o.Libelle} : {Montant.Nombre(o.Montant)}", new Requete(
            "INSERT INTO piece (operation_id, type, donnees) VALUES ($id, $t, $d) ON CONFLICT (operation_id) DO UPDATE SET type = excluded.type, donnees = excluded.donnees",
            ("$id", operationId), ("$t", piece.Type), ("$d", d)));
    }

    /// <summary>Photo JPEG ou PNG, ou PDF : le contenu doit correspondre au type annoncé (on regarde les premiers octets).</summary>
    internal static byte[] VerifierPiece(PieceJointe piece, int tailleMax)
    {
        var d = piece?.Donnees ?? [];
        var bon = piece?.Type switch
        {
            "image/jpeg" => d is [0xFF, 0xD8, 0xFF, ..],
            "image/png" => d is [0x89, 0x50, 0x4E, 0x47, ..],
            "application/pdf" => d is [0x25, 0x50, 0x44, 0x46, ..],
            _ => false
        };
        if (!bon) throw new ErreurMetier("Choisissez une photo (JPEG ou PNG) ou un fichier PDF.");
        if (d.Length > tailleMax) throw new ErreurMetier($"Ce fichier dépasse {tailleMax / 1024 / 1024} Mo. Prenez une photo moins grande, ou réduisez le PDF.");
        return d;
    }

    public void SupprimerPiece(long operationId)
    {
        var o = TrouverOperation(operationId);
        if (!o.APiece) return;
        c.Executer("Facture retirée", $"{o.Libelle} : {Montant.Nombre(o.Montant)}",
            new Requete("DELETE FROM piece WHERE operation_id = $id", ("$id", operationId)));
    }

    // ---------- Prévision ----------

    private List<DepensePrevue> DepensesPrevues(int annee) => c.Bd.Lire(
        "SELECT id, annee, mois, libelle, montant_cents FROM depense_prevue WHERE annee = $a ORDER BY mois, id",
        l => new DepensePrevue(l.GetInt64(0), l.GetInt32(1), l.GetInt32(2), l.GetString(3), Montant.DepuisCents(l.GetInt64(4))),
        ("$a", annee));

    public Prevision LirePrevision()
    {
        var (annee, moisCourant) = (c.Aujourdhui.Year, c.Aujourdhui.Month);
        var premiere = ParametresEnBase.Lire(c.Bd).PremiereUtilisation;
        var debut = premiere.Year == annee ? premiere.Month : premiere.Year < annee ? 1 : 13;
        var totaux = new CotisationService(c).ListerTotaux(annee);

        // Part des cotisations réellement payées pendant les mois déjà passés.
        var passes = totaux.Where(t => t.Mois >= debut && t.Mois < moisCourant).ToList();
        var attendu = passes.Sum(t => t.Attendu);
        var taux = attendu > 0 ? Math.Min(1, (double)(passes.Sum(t => t.Collecte) / attendu)) : 1;

        // Dépenses et autres entrées habituelles : moyenne des mois passés suivis par le logiciel.
        var moisObserves = Math.Max(0, moisCourant - debut);
        var operations = Lister(annee).Where(o => !o.Annule && o.Date.Month >= debut && o.Date.Month < moisCourant).ToList();
        var depenseMoyenne = moisObserves == 0 ? 0 : operations.Where(o => !o.EstEntree).Sum(o => o.Montant) / moisObserves;
        var entreeMoyenne = moisObserves == 0 ? 0 : operations.Where(o => o.EstEntree).Sum(o => o.Montant) / moisObserves;

        var prevues = DepensesPrevues(annee);
        decimal Arrondi(decimal v) => Math.Round(v, 0, MidpointRounding.AwayFromZero);
        decimal Cotisations(int mois) => Arrondi(totaux[mois - 1].Reste * (decimal)taux);
        decimal Prevues(int mois) => prevues.Where(p => p.Mois == mois).Sum(p => p.Montant);

        var serie = ListerMois(annee).Select(m => new MoisPrevision(m.Mois, m.Solde, false)).ToList();
        var soldeActuel = LireSolde().EnCaisse;
        // Le mois en cours : il reste les cotisations pas encore payées et les dépenses prévues.
        var solde = soldeActuel + Cotisations(moisCourant) - Prevues(moisCourant);
        for (var mois = moisCourant + 1; mois <= 12; mois++)
        {
            solde += Cotisations(mois) + Arrondi(entreeMoyenne) - Arrondi(depenseMoyenne) - Prevues(mois);
            serie.Add(new MoisPrevision(mois, solde, true));
        }
        var restants = 12 - moisCourant;
        return new Prevision(annee, soldeActuel,
            Enumerable.Range(moisCourant, 13 - moisCourant).Sum(Cotisations), taux,
            Arrondi(entreeMoyenne) * restants, Arrondi(depenseMoyenne) * restants,
            prevues.Where(p => p.Mois >= moisCourant).Sum(p => p.Montant), solde, moisObserves, serie, prevues);
    }

    public void AjouterDepensePrevue(int annee, int mois, string libelle, decimal montant)
    {
        if (annee < c.Aujourdhui.Year || annee > c.Aujourdhui.Year + 1 || mois is < 1 or > 12)
            throw new ErreurMetier("Choisissez un mois de cette année ou de l'année prochaine.");
        if (string.IsNullOrWhiteSpace(libelle)) throw new ErreurMetier("Écrivez à quoi servira cette dépense.");
        if (montant <= 0) throw new ErreurMetier("Le montant doit être plus grand que zéro.");
        c.Executer("Dépense prévue", $"{Calendrier.MoisAnneeMinuscule(annee, mois)} : {libelle.Trim()}, {Montant.Nombre(montant)}", new Requete(
            "INSERT INTO depense_prevue (annee, mois, libelle, montant_cents) VALUES ($a, $m, $l, $c)",
            ("$a", annee), ("$m", mois), ("$l", libelle.Trim()), ("$c", Montant.EnCents(montant))));
    }

    public void SupprimerDepensePrevue(long id)
    {
        if (c.Bd.Lire("SELECT libelle FROM depense_prevue WHERE id = $id", l => l.GetString(0), ("$id", id)).FirstOrDefault() is not { } libelle) return;
        c.Executer("Dépense prévue retirée", libelle, new Requete("DELETE FROM depense_prevue WHERE id = $id", ("$id", id)));
    }

    public Solde LireSolde() => new(
        Montant.DepuisCents(c.Bd.Nombre("SELECT SUM(collecte_cents) FROM annee_avant")),
        Montant.DepuisCents(c.Bd.Nombre("SELECT SUM(depenses_cents) FROM annee_avant")),
        Montant.DepuisCents(c.Bd.Nombre("SELECT SUM(montant_cents) FROM versement WHERE annule = 0")),
        Montant.DepuisCents(c.Bd.Nombre("SELECT SUM(montant_cents) FROM operation WHERE annule = 0 AND entree = 1")),
        Montant.DepuisCents(c.Bd.Nombre("SELECT SUM(montant_cents) FROM operation WHERE annule = 0 AND entree = 0")));

    // ---------- Bilans ----------

    /// <summary>Entrées et dépenses du logiciel par mois (AAAA-MM), selon la date réelle du paiement.</summary>
    private Dictionary<string, (decimal Entrees, decimal Depenses)> Mouvements() => c.Bd.Lire(
        """
        SELECT substr(date, 1, 7), SUM(CASE WHEN entree = 1 THEN montant_cents ELSE 0 END), SUM(CASE WHEN entree = 0 THEN montant_cents ELSE 0 END)
        FROM (SELECT date, 1 AS entree, montant_cents FROM versement WHERE annule = 0
              UNION ALL SELECT date, entree, montant_cents FROM operation WHERE annule = 0)
        GROUP BY substr(date, 1, 7)
        """,
        l => (Mois: l.GetString(0), Entrees: Montant.DepuisCents(l.GetInt64(1)), Depenses: Montant.DepuisCents(l.GetInt64(2))))
        .ToDictionary(m => m.Mois, m => (m.Entrees, m.Depenses));

    private Dictionary<int, SaisieAnnee> AnneesAvant() => c.Bd.Lire(
        "SELECT annee, collecte_cents, depenses_cents FROM annee_avant",
        l => new SaisieAnnee(l.GetInt32(0), Montant.DepuisCents(l.GetInt64(1)), Montant.DepuisCents(l.GetInt64(2))))
        .ToDictionary(a => a.Annee);

    /// <summary>Dernière année qui a une période d'avant le logiciel.</summary>
    private int DerniereAnneeAvant() => ParametresEnBase.Lire(c.Bd).PremiereUtilisation.AddDays(-1).Year;

    public List<BilanAnnee> ListerAnnees()
    {
        var (mouvements, avant, derniere) = (Mouvements(), AnneesAvant(), DerniereAnneeAvant());
        var solde = 0m;
        return Enumerable.Range(Calendrier.PremiereAnnee, c.Aujourdhui.Year - Calendrier.PremiereAnnee + 1).Select(annee =>
        {
            var a = avant.GetValueOrDefault(annee) ?? new SaisieAnnee(annee, 0, 0);
            var m = mouvements.Where(x => x.Key.StartsWith($"{annee:0000}-", StringComparison.Ordinal)).Select(x => x.Value).ToList();
            var (entrees, depenses) = (m.Sum(x => x.Entrees), m.Sum(x => x.Depenses));
            solde += a.Collecte + entrees - a.Depenses - depenses;
            return new BilanAnnee(annee, a.Collecte, a.Depenses, entrees, depenses, solde, annee <= derniere);
        }).ToList();
    }

    public List<BilanMois> ListerMois(int annee)
    {
        var mouvements = Mouvements();
        var premiere = ParametresEnBase.Lire(c.Bd).PremiereUtilisation;
        var resultat = new List<BilanMois>();
        for (var mois = 1; mois <= 12; mois++)
        {
            var debut = new DateOnly(annee, mois, 1);
            if (debut < premiere || debut > c.Aujourdhui) continue;
            var cle = $"{annee:0000}-{mois:00}";
            var jusquici = mouvements.Where(x => string.CompareOrdinal(x.Key, cle) <= 0).Sum(x => x.Value.Entrees - x.Value.Depenses);
            var (entrees, depenses) = mouvements.GetValueOrDefault(cle);
            resultat.Add(new BilanMois(mois, entrees, depenses, AnneesAvant().Values.Sum(a => a.Collecte - a.Depenses) + jusquici));
        }
        return resultat;
    }

    public void EnregistrerAnnees(List<SaisieAnnee> annees)
    {
        if (annees.Count == 0) return;
        var derniere = DerniereAnneeAvant();
        foreach (var a in annees)
        {
            if (a.Annee < Calendrier.PremiereAnnee || a.Annee > derniere)
                throw new ErreurMetier($"L'année {a.Annee} est suivie par le logiciel : son total se calcule tout seul.");
            if (a.Collecte < 0 || a.Depenses < 0) throw new ErreurMetier("Les montants ne peuvent pas être négatifs.");
        }
        c.Executer("Années précédentes",
            string.Join(" ; ", annees.Select(a => $"{a.Annee} : collecté {Montant.Nombre(a.Collecte)}, dépensé {Montant.Nombre(a.Depenses)}")),
            annees.Select(a => new Requete(
                """
                INSERT INTO annee_avant (annee, collecte_cents, depenses_cents) VALUES ($a, $c, $d)
                ON CONFLICT (annee) DO UPDATE SET collecte_cents = excluded.collecte_cents, depenses_cents = excluded.depenses_cents
                """,
                ("$a", a.Annee), ("$c", Montant.EnCents(a.Collecte)), ("$d", Montant.EnCents(a.Depenses)))));
    }

    public void Ajouter(DateOnly date, bool estEntree, string libelle, decimal montant) => AjouterOperation(date, estEntree, libelle, montant, "");

    public void AjouterOperation(DateOnly date, bool estEntree, string libelle, decimal montant, string categorie)
    {
        var (id, requete) = RequeteOperation(date, estEntree, libelle, montant, categorie);
        c.Executer(estEntree ? "Entrée d'argent" : "Dépense", $"{libelle.Trim()} : {Montant.Nombre(montant)}", requete);
    }

    /// <summary>Requête d'ajout d'une opération, avec l'identifiant qu'elle aura (pour la lier à une amende ou un prêt).</summary>
    private (long Id, Requete Requete) RequeteOperation(DateOnly date, bool estEntree, string libelle, decimal montant, string categorie)
    {
        CotisationService.VerifierDate(c, date);
        if (string.IsNullOrWhiteSpace(libelle)) throw new ErreurMetier("Écrivez à quoi correspond cette opération.");
        if (montant <= 0) throw new ErreurMetier("Le montant doit être plus grand que zéro.");
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM operation");
        return (id, new Requete(
            "INSERT INTO operation (id, date, entree, libelle, montant_cents, auteur, categorie) VALUES ($id, $d, $e, $l, $m, $a, $c)",
            ("$id", id), ("$d", Iso(date)), ("$e", estEntree ? 1 : 0), ("$l", libelle.Trim()), ("$m", Montant.EnCents(montant)),
            ("$a", c.Moi.NomComplet), ("$c", Categorie(categorie))));
    }

    private static string Categorie(string? texte)
    {
        var t = (texte ?? "").Trim();
        if (t.Length > 60) throw new ErreurMetier("Le nom de la catégorie est trop long (60 caractères au plus).");
        return t;
    }

    public void Classer(long id, string categorie)
    {
        var o = TrouverOperation(id);
        c.Executer("Catégorie d'une opération", $"{o.Libelle} : {Categorie(categorie)}",
            new Requete("UPDATE operation SET categorie = $c WHERE id = $id", ("$c", Categorie(categorie)), ("$id", id)));
    }

    public void Annuler(long id)
    {
        var o = TrouverOperation(id);
        if (o.Annule) return;
        if (o.Origine != "")
            throw new ErreurMetier($"Cette opération vient d'{(o.Origine == "amende" ? "une amende" : "un " + o.Origine)} : annulez-la depuis le dossier du membre.");
        c.Executer("Opération annulée", $"{o.Libelle} : {Montant.Nombre(o.Montant)}",
            new Requete("UPDATE operation SET annule = 1 WHERE id = $id", ("$id", id)));
    }
}
