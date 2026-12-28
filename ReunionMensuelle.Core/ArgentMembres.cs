using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

// Budget par catégorie, amendes et prêts aux membres. Chaque mouvement d'argent passe par une opération de caisse :
// la somme totale, les graphiques et la prévision en tiennent compte tout seuls.
internal sealed partial class CaisseService
{
    // ---------- Budget ----------

    public List<LigneBudget> ListerBudget(int annee)
    {
        var prevus = c.Bd.Lire("SELECT categorie, montant_cents FROM budget WHERE annee = $a", l => (l.GetString(0), Montant.DepuisCents(l.GetInt64(1))), ("$a", annee))
            .ToDictionary(x => x.Item1, x => x.Item2);
        var depenses = c.Bd.Lire(
            "SELECT categorie, SUM(montant_cents) FROM operation WHERE entree = 0 AND annule = 0 AND date LIKE $a GROUP BY categorie",
            l => (l.GetString(0), Montant.DepuisCents(l.GetInt64(1))), ("$a", $"{annee:0000}-%")).ToDictionary(x => x.Item1, x => x.Item2);
        return prevus.Keys.Union(depenses.Keys)
            .Select(k => new LigneBudget(k, prevus.GetValueOrDefault(k), depenses.GetValueOrDefault(k)))
            .OrderBy(l => l.Categorie == "" ? 1 : 0).ThenByDescending(l => Math.Max(l.Prevu, l.Depense)).ToList();
    }

    public void FixerBudget(int annee, string categorie, decimal montant)
    {
        var nom = Categorie(categorie);
        if (nom == "") throw new ErreurMetier("Choisissez ou écrivez une catégorie.");
        if (annee < Calendrier.PremiereAnnee || annee > c.Aujourdhui.Year + 1) throw new ErreurMetier("Choisissez cette année ou l'année prochaine.");
        if (montant < 0) throw new ErreurMetier("Le montant ne peut pas être négatif.");
        c.Executer("Budget", $"{annee}, {nom} : {Montant.Nombre(montant)}", montant == 0
            ? new Requete("DELETE FROM budget WHERE annee = $a AND categorie = $c", ("$a", annee), ("$c", nom))
            : new Requete("INSERT INTO budget (annee, categorie, montant_cents) VALUES ($a, $c, $m) ON CONFLICT (annee, categorie) DO UPDATE SET montant_cents = excluded.montant_cents",
                ("$a", annee), ("$c", nom), ("$m", Montant.EnCents(montant))));
    }

    // ---------- Amendes ----------

    internal static List<Amende> LireAmendes(BaseDeDonnees bd, string condition, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT a.id, a.membre_id, m.code, m.prenom || ' ' || m.nom, a.date, a.motif, a.montant_cents, o.date, a.annulee, a.reunion_id
        FROM amende a JOIN membre m ON m.id = a.membre_id LEFT JOIN operation o ON o.id = a.operation_id AND o.annule = 0
        {condition}
        ORDER BY a.date DESC, a.id DESC
        """,
        l => new Amende(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetString(3), DepuisIso(l.GetString(4)), l.GetString(5),
            Montant.DepuisCents(l.GetInt64(6)), l.IsDBNull(7) ? null : DepuisIso(l.GetString(7)), l.GetInt32(8) == 1, l.IsDBNull(9) ? null : l.GetInt64(9)),
        parametres);

    public List<Amende> ListerAmendes(long membreId) =>
        membreId == 0 ? LireAmendes(c.Bd, "") : LireAmendes(c.Bd, "WHERE a.membre_id = $m", ("$m", membreId));

    private Amende TrouverAmende(long id) =>
        LireAmendes(c.Bd, "WHERE a.id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette amende n'existe plus.");

    public void AjouterAmende(long membreId, DateOnly date, string motif, decimal montant)
    {
        var m = new MembreService(c).Trouver(membreId);
        if (string.IsNullOrWhiteSpace(motif)) throw new ErreurMetier("Écrivez le motif de l'amende.");
        if (montant <= 0) throw new ErreurMetier("Le montant doit être plus grand que zéro.");
        if (date > c.Aujourdhui) throw new ErreurMetier("La date ne peut pas être dans le futur.");
        c.Executer("Amende", $"{m.Code} {m.NomComplet} : {motif.Trim()}, {Montant.Nombre(montant)}", new Requete(
            "INSERT INTO amende (membre_id, date, motif, montant_cents) VALUES ($m, $d, $t, $c)",
            ("$m", membreId), ("$d", Iso(date)), ("$t", motif.Trim()), ("$c", Montant.EnCents(montant))),
            AvisAmende(c, membreId, motif.Trim(), montant));
    }

    /// <summary>Le membre est prévenu sur son téléphone : l'amende s'affiche aussi en haut de son espace.</summary>
    internal static Requete AvisAmende(Contexte c, long membreId, string motif, decimal montant)
    {
        var somme = Montant.Afficher(montant, ParametresEnBase.Lire(c.Bd).Devise);
        return Avis.Pour(membreId, $"Amende de {somme} : {motif}. À régler auprès du trésorier ; elle est dans votre espace.",
            $"Fine of {somme}: {motif}. To be paid to the treasurer; it is shown in your space.", c.Maintenant());
    }

    public void PayerAmende(long id, DateOnly date, string mode)
    {
        var a = TrouverAmende(id);
        if (!a.Due) throw new ErreurMetier(a.Annulee ? "Cette amende est annulée." : "Cette amende est déjà payée.");
        var (operation, requete) = RequeteOperation(date, true, $"Amende : {a.Code} {a.NomComplet}, {a.Motif} ({mode})", a.Montant, Categories.Amendes);
        c.Executer("Amende payée", $"{a.Code} {a.NomComplet} : {Montant.Nombre(a.Montant)}", requete,
            new Requete("UPDATE amende SET operation_id = $o WHERE id = $id", ("$o", operation), ("$id", id)));
    }

    public void AnnulerAmende(long id)
    {
        var a = TrouverAmende(id);
        if (a.Annulee) return;
        c.Executer("Amende annulée", $"{a.Code} {a.NomComplet} : {a.Motif}",
            new Requete("UPDATE operation SET annule = 1 WHERE id = (SELECT operation_id FROM amende WHERE id = $id)", ("$id", id)),
            new Requete("UPDATE amende SET annulee = 1 WHERE id = $id", ("$id", id)));
    }

    // ---------- Prêts ----------

    internal static List<Pret> LirePrets(BaseDeDonnees bd, string condition, params (string, object?)[] parametres)
    {
        var remboursements = bd.Lire(
            "SELECT r.id, r.pret_id, r.date, r.montant_cents FROM remboursement r JOIN operation o ON o.id = r.operation_id WHERE o.annule = 0 ORDER BY r.date, r.id",
            l => (Pret: l.GetInt64(1), R: new Remboursement(l.GetInt64(0), DepuisIso(l.GetString(2)), Montant.DepuisCents(l.GetInt64(3)))))
            .ToLookup(x => x.Pret, x => x.R);
        return bd.Lire(
            $"""
            SELECT p.id, p.membre_id, m.code, m.prenom || ' ' || m.nom, p.date, p.montant_cents, p.mois, p.motif, p.annule
            FROM pret p JOIN membre m ON m.id = p.membre_id {condition} ORDER BY p.date DESC, p.id DESC
            """,
            l =>
            {
                var (id, date, montant, mois) = (l.GetInt64(0), DepuisIso(l.GetString(4)), Montant.DepuisCents(l.GetInt64(5)), l.GetInt32(6));
                var liste = remboursements[id].ToList();
                var rembourse = liste.Sum(r => r.Montant);
                return new Pret(id, l.GetInt64(1), l.GetString(2), l.GetString(3), date, montant, mois, l.GetString(7), rembourse,
                    l.GetInt32(8) == 1, Echeancier(date, montant, mois, rembourse), liste);
            }, parametres);
    }

    /// <summary>Échéances égales (arrondies à l'unité, la dernière prend le reste) ; les remboursements règlent les plus anciennes d'abord.</summary>
    internal static List<Echeance> Echeancier(DateOnly date, decimal montant, int mois, decimal rembourse)
    {
        var part = Math.Floor(montant / mois);
        var resultat = new List<Echeance>();
        var reste = rembourse;
        for (var i = 1; i <= mois; i++)
        {
            var d = date.AddMonths(i);
            var du = i == mois ? montant - part * (mois - 1) : part;
            var paye = Math.Min(du, reste);
            reste -= paye;
            resultat.Add(new Echeance(d.Year, d.Month, du, paye));
        }
        return resultat;
    }

    public List<Pret> ListerPrets(long membreId) =>
        membreId == 0 ? LirePrets(c.Bd, "") : LirePrets(c.Bd, "WHERE p.membre_id = $m", ("$m", membreId));

    private Pret TrouverPret(long id) => LirePrets(c.Bd, "WHERE p.id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Ce prêt n'existe plus.");

    public long AccorderPret(long membreId, DateOnly date, decimal montant, int mois, string motif)
    {
        var m = new MembreService(c).Trouver(membreId);
        if (!m.EstActif) throw new ErreurMetier("Cette personne a quitté le groupe.");
        if (mois is < 1 or > 60) throw new ErreurMetier("Le remboursement doit se faire en 1 à 60 mois.");
        if (montant <= 0) throw new ErreurMetier("Le montant doit être plus grand que zéro.");
        var texte = string.IsNullOrWhiteSpace(motif) ? "Prêt" : motif.Trim();
        var (operation, requete) = RequeteOperation(date, false, $"Prêt à {m.Code} {m.NomComplet} : {texte}", montant, Categories.Prets);
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM pret");
        c.Executer("Prêt accordé", $"{m.Code} {m.NomComplet} : {Montant.Nombre(montant)} en {mois} mois", requete,
            new Requete("INSERT INTO pret (id, membre_id, date, montant_cents, mois, motif, operation_id) VALUES ($id, $m, $d, $c, $n, $t, $o)",
                ("$id", id), ("$m", membreId), ("$d", Iso(date)), ("$c", Montant.EnCents(montant)), ("$n", mois), ("$t", texte), ("$o", operation)));
        return id;
    }

    public void Rembourser(long pretId, DateOnly date, decimal montant)
    {
        var p = TrouverPret(pretId);
        if (p.Annule) throw new ErreurMetier("Ce prêt est annulé.");
        if (montant <= 0) throw new ErreurMetier("Le montant doit être plus grand que zéro.");
        if (montant > p.Reste) throw new ErreurMetier($"Il ne reste que {Montant.Nombre(p.Reste)} à rembourser.");
        if (date < p.Date) throw new ErreurMetier("Un remboursement ne peut pas être avant le prêt.");
        var (operation, requete) = RequeteOperation(date, true, $"Remboursement de {p.Code} {p.NomComplet} : {p.Motif}", montant, Categories.Remboursements);
        c.Executer("Remboursement de prêt", $"{p.Code} {p.NomComplet} : {Montant.Nombre(montant)}", requete,
            new Requete("INSERT INTO remboursement (pret_id, date, montant_cents, operation_id) VALUES ($p, $d, $c, $o)",
                ("$p", pretId), ("$d", Iso(date)), ("$c", Montant.EnCents(montant)), ("$o", operation)));
    }

    public void AnnulerPret(long id)
    {
        var p = TrouverPret(id);
        if (p.Annule) return;
        if (p.Remboursements.Count > 0) throw new ErreurMetier("Ce prêt a déjà des remboursements : il ne peut plus être annulé.");
        c.Executer("Prêt annulé", $"{p.Code} {p.NomComplet} : {Montant.Nombre(p.Montant)}",
            new Requete("UPDATE operation SET annule = 1 WHERE id = (SELECT operation_id FROM pret WHERE id = $id)", ("$id", id)),
            new Requete("UPDATE pret SET annule = 1 WHERE id = $id", ("$id", id)));
    }
}
