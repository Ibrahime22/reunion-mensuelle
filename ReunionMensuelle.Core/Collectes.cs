using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

// Collectes ponctuelles : une somme demandée à tous les membres pour un décès, un mariage, une naissance…
// Chaque don est une entrée de caisse (catégorie « Collectes ») ; l'aide remise ensuite est une dépense ordinaire.
internal sealed partial class CaisseService
{
    internal static List<Collecte> LireCollectes(BaseDeDonnees bd, string condition, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT c.id, c.titre, c.motif, c.date, c.montant_cents, c.echeance, c.cloturee, c.annulee,
            (SELECT COALESCE(SUM(d.montant_cents), 0) FROM don d JOIN operation o ON o.id = d.operation_id WHERE d.collecte_id = c.id AND o.annule = 0),
            (SELECT COUNT(DISTINCT d.membre_id) FROM don d JOIN operation o ON o.id = d.operation_id WHERE d.collecte_id = c.id AND o.annule = 0),
            (SELECT COUNT(*) FROM membre m WHERE m.date_inscription <= c.date AND (m.date_depart IS NULL OR m.date_depart >= c.date))
        FROM collecte c {condition} ORDER BY c.date DESC, c.id DESC
        """,
        l => new Collecte(l.GetInt64(0), l.GetString(1), l.GetString(2), DepuisIso(l.GetString(3)), Montant.DepuisCents(l.GetInt64(4)),
            l.IsDBNull(5) ? null : DepuisIso(l.GetString(5)), l.GetInt32(6) == 1, l.GetInt32(7) == 1,
            Montant.DepuisCents(l.GetInt64(8)), l.GetInt32(9), l.GetInt32(10)), parametres);

    public List<Collecte> ListerCollectes() => LireCollectes(c.Bd, "");

    private Collecte TrouverCollecte(long id) =>
        LireCollectes(c.Bd, "WHERE c.id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette collecte n'existe plus.");

    /// <summary>Membres du groupe à la date de la collecte, plus ceux qui ont donné.</summary>
    internal static List<LigneCollecte> LignesCollecte(BaseDeDonnees bd, Collecte k) => bd.Lire(
        """
        SELECT m.id, m.code, m.prenom || ' ' || m.nom, m.telephone, m.pays, m.sans_whatsapp, m.langue,
            (SELECT COALESCE(SUM(d.montant_cents), 0) FROM don d JOIN operation o ON o.id = d.operation_id WHERE d.collecte_id = $c AND d.membre_id = m.id AND o.annule = 0),
            (m.date_inscription <= $d AND (m.date_depart IS NULL OR m.date_depart >= $d))
        FROM membre m
        ORDER BY m.nom COLLATE NOCASE, m.prenom COLLATE NOCASE
        """,
        l => (Ligne: new LigneCollecte(l.GetInt64(0), l.GetString(1), l.GetString(2), l.GetString(3), l.GetString(4), l.GetInt32(5) == 1, l.GetString(6),
            l.GetInt32(8) == 1 ? k.MontantParMembre : 0, Montant.DepuisCents(l.GetInt64(7))), Membre: l.GetInt32(8) == 1),
        ("$c", k.Id), ("$d", Iso(k.Date))).Where(x => x.Membre || x.Ligne.Donne > 0).Select(x => x.Ligne).ToList();

    public List<LigneCollecte> LireCollecte(long id) => LignesCollecte(c.Bd, TrouverCollecte(id));

    public List<Don> ListerDons(long collecteId) => c.Bd.Lire(
        """
        SELECT d.id, d.collecte_id, k.titre, d.membre_id, m.code, m.prenom || ' ' || m.nom, d.date, d.montant_cents, d.mode, d.reference, d.auteur, o.annule
        FROM don d JOIN collecte k ON k.id = d.collecte_id JOIN membre m ON m.id = d.membre_id JOIN operation o ON o.id = d.operation_id
        WHERE ($c = 0 OR d.collecte_id = $c) ORDER BY d.date DESC, d.id DESC
        """,
        l => new Don(l.GetInt64(0), l.GetInt64(1), l.GetString(2), l.GetInt64(3), l.GetString(4), l.GetString(5), DepuisIso(l.GetString(6)),
            Montant.DepuisCents(l.GetInt64(7)), l.GetString(8), l.GetString(9), l.GetString(10), l.GetInt32(11) == 1), ("$c", collecteId));

    public long CreerCollecte(string titre, string motif, DateOnly date, decimal montantParMembre, DateOnly? echeance)
    {
        var t = (titre ?? "").Trim();
        if (t == "") throw new ErreurMetier("Écrivez le titre de la collecte (par exemple « Baptême chez Boubacar Diallo »).");
        if (t.Length > 120) throw new ErreurMetier("Le titre est trop long (120 caractères au plus).");
        if (montantParMembre < 0) throw new ErreurMetier("Le montant ne peut pas être négatif.");
        if (date > c.Aujourdhui) throw new ErreurMetier("La date ne peut pas être dans le futur.");
        if (echeance is { } e && e < date) throw new ErreurMetier("La date limite doit être après le début de la collecte.");
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM collecte");
        c.Executer("Collecte ouverte", $"{t} : {(montantParMembre == 0 ? "montant libre" : Montant.Nombre(montantParMembre) + " par membre")}", new Requete(
            "INSERT INTO collecte (id, titre, motif, date, montant_cents, echeance) VALUES ($id, $t, $m, $d, $c, $e)",
            ("$id", id), ("$t", t), ("$m", (motif ?? "").Trim()), ("$d", Iso(date)), ("$c", Montant.EnCents(montantParMembre)),
            ("$e", echeance is { } x ? Iso(x) : null)));
        return id;
    }

    public void Donner(long collecteId, long membreId, DateOnly date, decimal montant, string mode, string reference)
    {
        var k = TrouverCollecte(collecteId);
        if (!k.Ouverte) throw new ErreurMetier(k.Annulee ? "Cette collecte est annulée." : "Cette collecte est close. Rouvrez-la pour ajouter un don.");
        var m = new MembreService(c).Trouver(membreId);
        if (date < k.Date) throw new ErreurMetier("Un don ne peut pas être avant le début de la collecte.");
        var r = CotisationService.VerifierReference(c.Bd, reference);
        var (operation, requete) = RequeteOperation(date, true, $"Collecte « {k.Titre} » : {m.Code} {m.NomComplet} ({mode}{(r == "" ? "" : ", réf. " + r)})", montant, Categories.Collectes);
        c.Executer("Don à une collecte", $"{k.Titre} : {m.Code} {m.NomComplet}, {Montant.Nombre(montant)}", requete, new Requete(
            "INSERT INTO don (collecte_id, membre_id, date, montant_cents, mode, reference, auteur, operation_id) VALUES ($k, $m, $d, $c, $mode, $r, $a, $o)",
            ("$k", collecteId), ("$m", membreId), ("$d", Iso(date)), ("$c", Montant.EnCents(montant)), ("$mode", (mode ?? "").Trim()), ("$r", r),
            ("$a", c.Moi.NomComplet), ("$o", operation)));
    }

    public void AnnulerDon(long id)
    {
        var d = ListerDons(0).FirstOrDefault(x => x.Id == id) ?? throw new ErreurMetier("Ce don n'existe plus.");
        if (d.Annule) return;
        c.Executer("Don annulé", $"{d.Collecte} : {d.Code} {d.NomComplet}, {Montant.Nombre(d.Montant)}",
            new Requete("UPDATE operation SET annule = 1 WHERE id = (SELECT operation_id FROM don WHERE id = $id)", ("$id", id)));
    }

    public void CloturerCollecte(long id, bool cloturee)
    {
        var k = TrouverCollecte(id);
        if (k.Annulee) throw new ErreurMetier("Cette collecte est annulée.");
        if (k.Cloturee == cloturee) return;
        c.Executer(cloturee ? "Collecte close" : "Collecte rouverte", $"{k.Titre} : {Montant.Nombre(k.Recu)} reçus",
            new Requete("UPDATE collecte SET cloturee = $c WHERE id = $id", ("$c", cloturee ? 1 : 0), ("$id", id)));
    }

    public void AnnulerCollecte(long id)
    {
        var k = TrouverCollecte(id);
        if (k.Annulee) return;
        if (k.Recu > 0) throw new ErreurMetier("Cette collecte a déjà reçu des dons : annulez d'abord les dons, ou close-la.");
        c.Executer("Collecte annulée", k.Titre, new Requete("UPDATE collecte SET annulee = 1 WHERE id = $id", ("$id", id)));
    }
}
