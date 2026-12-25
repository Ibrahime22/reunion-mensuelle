using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

// Annonces aux membres et bureau du groupe (mandats, élections).
internal sealed partial class AdminService
{
    // ---------- Annonces ----------

    internal static List<Annonce> LireAnnonces(BaseDeDonnees bd, string condition, params (string, object?)[] parametres) => bd.Lire(
        $"SELECT id, date, titre, texte, jusquau, auteur, retiree FROM annonce {condition} ORDER BY date DESC, id DESC",
        l => new Annonce(l.GetInt64(0), DepuisIso(l.GetString(1)), l.GetString(2), l.GetString(3), l.IsDBNull(4) ? null : DepuisIso(l.GetString(4)),
            l.GetString(5), l.GetInt32(6) == 1), parametres);

    public List<Annonce> ListerAnnonces(bool toutes)
    {
        var liste = LireAnnonces(c.Bd, "");
        return toutes ? liste : liste.Where(a => a.Visible(c.Aujourdhui)).ToList();
    }

    public long PublierAnnonce(string titre, string texte, DateOnly? jusquau)
    {
        var (t, x) = ((titre ?? "").Trim(), (texte ?? "").Trim());
        if (t == "") throw new ErreurMetier("Écrivez le titre de l'annonce.");
        if (t.Length > 120) throw new ErreurMetier("Le titre est trop long (120 caractères au plus).");
        if (x.Length > 2000) throw new ErreurMetier("Le texte est trop long (2 000 caractères au plus).");
        if (jusquau is { } j && j < c.Aujourdhui) throw new ErreurMetier("La date de fin est déjà passée.");
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM annonce");
        c.Executer("Annonce publiée", t, new Requete(
            "INSERT INTO annonce (id, date, titre, texte, jusquau, auteur) VALUES ($id, $d, $t, $x, $j, $a)",
            ("$id", id), ("$d", Iso(c.Aujourdhui)), ("$t", t), ("$x", x), ("$j", jusquau is { } d ? Iso(d) : null), ("$a", c.Moi.NomComplet)),
            Avis.Pour(null, $"Annonce : {t}", $"Announcement: {t}", c.Maintenant()));
        return id;
    }

    public void RetirerAnnonce(long id)
    {
        var a = LireAnnonces(c.Bd, "WHERE id = $id", ("$id", id)).FirstOrDefault() ?? throw new ErreurMetier("Cette annonce n'existe plus.");
        if (a.Retiree) return;
        c.Executer("Annonce retirée", a.Titre, new Requete("UPDATE annonce SET retiree = 1 WHERE id = $id", ("$id", id)));
    }

    // ---------- Bureau ----------

    internal static List<Mandat> LireMandats(BaseDeDonnees bd) => bd.Lire(
        "SELECT id, poste, nom, membre_id, debut, fin FROM mandat ORDER BY fin IS NOT NULL, COALESCE(fin, '9999') DESC, debut DESC, id",
        l => new Mandat(l.GetInt64(0), l.GetString(1), l.GetString(2), l.IsDBNull(3) ? null : l.GetInt64(3), DepuisIso(l.GetString(4)),
            l.IsDBNull(5) ? null : DepuisIso(l.GetString(5))));

    public List<Mandat> ListerMandats()
    {
        var ordre = Postes.Proposes.ToList();
        var liste = LireMandats(c.Bd);
        // Le bureau actuel dans l'ordre habituel des postes, puis l'historique du plus récent au plus ancien.
        return liste.Where(m => m.EnCours).OrderBy(m => ordre.IndexOf(m.Poste) is var i and >= 0 ? i : 99).ThenBy(m => m.Poste)
            .Concat(liste.Where(m => !m.EnCours)).ToList();
    }

    public long AjouterMandat(string poste, long membreId, string nom, DateOnly debut, DateOnly? fin)
    {
        var p = (poste ?? "").Trim();
        if (p == "") throw new ErreurMetier("Choisissez le poste.");
        if (p.Length > 60) throw new ErreurMetier("Le nom du poste est trop long (60 caractères au plus).");
        var n = (nom ?? "").Trim();
        if (membreId != 0) n = new MembreService(c).Trouver(membreId).NomComplet;
        if (n == "") throw new ErreurMetier("Choisissez le membre qui tient ce poste.");
        if (debut > c.Aujourdhui.AddMonths(3)) throw new ErreurMetier("Le début du mandat est trop loin dans le futur.");
        if (fin is { } f && f < debut) throw new ErreurMetier("La fin du mandat doit être après son début.");
        var requetes = new List<Requete>();
        // Un nouveau titulaire termine le mandat en cours sur le même poste.
        if (fin is null)
            requetes.Add(new("UPDATE mandat SET fin = MAX(debut, $f) WHERE poste = $p AND fin IS NULL", ("$f", Iso(debut.AddDays(-1))), ("$p", p)));
        var id = c.Bd.Nombre("SELECT COALESCE(MAX(id), 0) + 1 FROM mandat");
        requetes.Add(new("INSERT INTO mandat (id, poste, nom, membre_id, debut, fin) VALUES ($id, $p, $n, $m, $d, $f)",
            ("$id", id), ("$p", p), ("$n", n), ("$m", membreId == 0 ? null : membreId), ("$d", Iso(debut)), ("$f", fin is { } x ? Iso(x) : null)));
        c.Executer("Mandat", $"{p} : {n}, depuis le {Calendrier.DateCourte(debut)}", requetes);
        return id;
    }

    private Mandat TrouverMandat(long id) => LireMandats(c.Bd).FirstOrDefault(m => m.Id == id) ?? throw new ErreurMetier("Ce mandat n'existe plus.");

    public void TerminerMandat(long id, DateOnly fin)
    {
        var m = TrouverMandat(id);
        if (fin < m.Debut) throw new ErreurMetier("La fin du mandat doit être après son début.");
        c.Executer("Fin de mandat", $"{m.Poste} : {m.Nom}, jusqu'au {Calendrier.DateCourte(fin)}",
            new Requete("UPDATE mandat SET fin = $f WHERE id = $id", ("$f", Iso(fin)), ("$id", id)));
    }

    public void SupprimerMandat(long id)
    {
        var m = TrouverMandat(id);
        c.Executer("Mandat supprimé", $"{m.Poste} : {m.Nom}", new Requete("DELETE FROM mandat WHERE id = $id", ("$id", id)));
    }

    public void PreparerElection(long reunionId, List<Candidature> candidatures)
    {
        if (candidatures is not { Count: > 0 }) throw new ErreurMetier("Ajoutez au moins une candidature.");
        var membres = new MembreService(c).Lister(false).ToDictionary(m => m.Id);
        var reunions = new ReunionService(c);
        foreach (var k in candidatures)
        {
            if ((k.Poste ?? "").Trim() == "") throw new ErreurMetier("Choisissez le poste de chaque candidature.");
            if (!membres.ContainsKey(k.MembreId)) throw new ErreurMetier("Chaque candidat doit être un membre du groupe.");
        }
        // Un point par poste ; un vote par candidat (s'il y a plusieurs candidats, celui qui a le plus de voix « pour » est élu).
        foreach (var poste in candidatures.GroupBy(k => k.Poste.Trim()))
        {
            var noms = string.Join(", ", poste.Select(k => membres[k.MembreId].NomComplet));
            var point = reunions.AjouterPoint(reunionId, $"Élection : {poste.Key.ToLowerInvariant()} ({noms})", 10);
            foreach (var k in poste)
                reunions.OuvrirVote(point, $"Élire {membres[k.MembreId].NomComplet} comme {poste.Key.ToLowerInvariant()} ?");
        }
    }
}
