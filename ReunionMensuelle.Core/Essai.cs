namespace ReunionMensuelle.Core;

/// <summary>
/// Site d'essai (version 6.5) : une copie séparée du logiciel, avec des membres fictifs, où la réunion a lieu
/// aujourd'hui, toute la journée. Le bureau s'y entraîne sans toucher aux vraies données.
/// </summary>
public static class Essai
{
    /// <summary>Vrai sur le site d'essai (variable ESSAI=1) ; jamais sur le vrai site.</summary>
    public static bool Actif { get; set; }

    /// <summary>Ce que « Recommencer l'essai » garde : les comptes du bureau, leurs sessions et les réglages du groupe.</summary>
    private static readonly HashSet<string> AGarder = ["administrateur", "session", "parametre", "abonnement_push", "sqlite_sequence"];

    private static readonly (string Prenom, string Nom, string Pere, string Tel, string Quartier, string Commune, string Pays, int Annee, decimal Cotisation, string Langue)[] Membres =
    [
        ("Ibrahima", "Diallo", "Elhadj Mamadou Lamine Diallo", "622 10 20 30", "Soloprimo", "Ratoma", "Guinée", 2017, 50_000, "fr"),
        ("Boubacar", "Diallo", "Thierno Oumar Diallo", "628 40 50 60", "Soloprimo", "Ratoma", "Guinée", 2017, 50_000, "fr"),
        ("Aboubacar", "Diallo", "Elhadj Mamadou Lamine Diallo", "(819) 555-0101", "", "Gatineau", "Canada", 2019, 50_000, "fr"),
        ("Mamadou Aliou", "Diallo", "Alpha Ibrahima Diallo", "624 70 80 90", "Kipé", "Ratoma", "Guinée", 2018, 50_000, "fr"),
        ("Fatoumata Binta", "Barry", "Elhadj Saïdou Barry", "621 11 22 33", "Hamdallaye", "Ratoma", "Guinée", 2020, 30_000, "fr"),
        ("Mariama", "Bah", "Thierno Sadou Bah", "+33 6 12 34 56 78", "", "Paris", "France", 2021, 50_000, "fr"),
        ("Ousmane", "Sow", "Elhadj Boubacar Sow", "629 44 55 66", "Taouyah", "Ratoma", "Guinée", 2022, 30_000, "fr"),
        ("Kadiatou", "Camara", "Mamady Camara", "625 77 88 99", "Kaloum centre", "Kaloum", "Guinée", 2023, 20_000, "en"),
    ];

    /// <summary>Au démarrage : membres d'exemple si la base est vide, puis réunion d'aujourd'hui.</summary>
    public static void Preparer(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        if (!Actif) return;
        if (bd.Nombre("SELECT COUNT(*) FROM membre") == 0) Remplir(bd, maintenant);
        ReunionAujourdhui(bd, maintenant);
    }

    /// <summary>Remet le site d'essai comme au premier jour : tout est effacé sauf les comptes du bureau et les réglages.</summary>
    public static void Recommencer(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        if (!Actif) throw new ErreurMetier("Cette action n'existe que sur le site d'essai.");
        var tables = bd.Lire("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%'", l => l.GetString(0))
            .Where(t => !AGarder.Contains(t)).ToList();
        // Les liens entre tables sont vérifiés à la fin de la transaction, quand tout est effacé.
        bd.ExecuterEnsemble([new Requete("PRAGMA defer_foreign_keys = ON"), .. tables.Select(t => new Requete($"DELETE FROM \"{t}\""))]);
        Remplir(bd, maintenant);
        ReunionAujourdhui(bd, maintenant);
    }

    /// <summary>La réunion du mois a lieu aujourd'hui : on peut s'entraîner n'importe quel jour.</summary>
    public static void ReunionAujourdhui(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        if (!Actif) return;
        var s = Bureau(bd, maintenant);
        var jour = DateOnly.FromDateTime(maintenant());
        var r = s.Reunions.ListerAnnee(jour.Year).First(x => (x.Annee, x.Mois) == (jour.Year, jour.Month));
        if (r.Statut == StatutReunion.Planifiee && r.Date != jour) s.Reunions.Deplacer(r.Id, jour);
    }

    private static Services Bureau(BaseDeDonnees bd, Func<DateTime> maintenant) =>
        Services.SurPlace(bd, new Administrateur(0, "essai", "Site d'essai", Role.President, true), maintenant);

    private static void Remplir(BaseDeDonnees bd, Func<DateTime> maintenant)
    {
        var s = Bureau(bd, maintenant);
        var jour = DateOnly.FromDateTime(maintenant());
        var inscrits = Membres.Select(m => s.Membres.Enregistrer(new Membre
        {
            Prenom = m.Prenom, Nom = m.Nom, NomPere = m.Pere, Telephone = m.Tel, Quartier = m.Quartier, Commune = m.Commune, Pays = m.Pays,
            DateInscription = new DateOnly(m.Annee, 1, 1), CotisationMensuelle = m.Cotisation, Langue = m.Langue
        })).ToList();
        // La moitié des membres a payé le mois ; les autres sont en retard, pour essayer l'encaissement et la relance.
        var debut = Calendrier.DebutMois(jour);
        foreach (var m in inscrits.Where((_, i) => i % 2 == 0))
            s.Cotisations.EncaisserPeriode(m.Id, debut, debut, jour, "Espèces", "");
        s.Caisse.AjouterOperation(jour, false, "Location de la salle (exemple)", 100_000, "Location de salle");
        var reunion = s.Reunions.ListerAnnee(jour.Year).First(x => (x.Annee, x.Mois) == (jour.Year, jour.Month));
        s.Reunions.AjouterPoint(reunion.Id, "Essai du logiciel : questions du bureau", 15);
        s.Reunions.AjouterPoint(reunion.Id, "Préparation de la fête de fin d'année (exemple)", 20);
        s.Admins.PublierAnnonce("Site d'essai", "Ceci est le site d'essai : les membres et les montants sont fictifs.", null);
    }
}
