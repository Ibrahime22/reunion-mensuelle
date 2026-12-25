using System.Globalization;
using Microsoft.Data.Sqlite;

namespace ReunionMensuelle.Core;

public sealed record Requete(string Sql, params (string Nom, object? Valeur)[] Parametres);

/// <summary>Accès au fichier SQLite. Les montants sont stockés en centièmes, les dates en AAAA-MM-JJ.</summary>
public sealed class BaseDeDonnees
{
    private const int VersionSchema = 8;
    private readonly string _chaine;

    /// <summary>Tenu pendant chaque action, pour que deux personnes ne se marchent pas sur les pieds.</summary>
    public object Verrou { get; } = new();

    public string Chemin { get; }

    /// <summary>Phrase secrète des sauvegardes envoyées hors du serveur ; permet aussi de restaurer une copie chiffrée.</summary>
    public string? PhraseSauvegarde { get; set; }
    public string DossierSauvegardes => Path.Combine(Path.GetDirectoryName(Chemin)!, "sauvegardes");

    public BaseDeDonnees(string chemin)
    {
        Chemin = Path.GetFullPath(chemin);
        Directory.CreateDirectory(Path.GetDirectoryName(Chemin)!);
        _chaine = Chaine(Chemin);
        MettreAJour();
    }

    /// <summary>Crée les tables manquantes et adapte une base d'une version plus ancienne.</summary>
    private void MettreAJour()
    {
        lock (Verrou)
        {
            var version = Nombre("PRAGMA user_version");
            Executer(Schema);
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('membre') WHERE name = 'sans_whatsapp'") == 0)
                // Version 4 : membres à prévenir par SMS (sans WhatsApp).
                Executer("ALTER TABLE membre ADD COLUMN sans_whatsapp INTEGER NOT NULL DEFAULT 0");
            // Version 5 : catégorie des opérations, double authentification.
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('operation') WHERE name = 'categorie'") == 0)
                Executer("ALTER TABLE operation ADD COLUMN categorie TEXT NOT NULL DEFAULT ''");
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('administrateur') WHERE name = 'totp_secret'") == 0)
                Executer("ALTER TABLE administrateur ADD COLUMN totp_secret TEXT NULL; ALTER TABLE administrateur ADD COLUMN totp_attente TEXT NULL; "
                    + "ALTER TABLE administrateur ADD COLUMN totp_dernier INTEGER NOT NULL DEFAULT 0");
            // Version 6 : référence des paiements (Orange Money…), langue des messages de chaque membre.
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('versement') WHERE name = 'reference'") == 0)
                Executer("ALTER TABLE versement ADD COLUMN reference TEXT NOT NULL DEFAULT ''");
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('membre') WHERE name = 'langue'") == 0)
                Executer("ALTER TABLE membre ADD COLUMN langue TEXT NOT NULL DEFAULT 'fr'");
            // Version 8 : appareils des membres (demandes, notifications : nouvelles tables).
            foreach (var colonne in new[] { "appareil TEXT NOT NULL DEFAULT ''", "cree INTEGER NOT NULL DEFAULT 0", "vu INTEGER NOT NULL DEFAULT 0" })
                if (Nombre($"SELECT COUNT(*) FROM pragma_table_info('session_membre') WHERE name = '{colonne.Split(' ')[0]}'") == 0)
                    Executer($"ALTER TABLE session_membre ADD COLUMN {colonne}");
            // Version 7 : nom du père (inscription par lien, comptes et photos des membres : nouvelles tables).
            if (Nombre("SELECT COUNT(*) FROM pragma_table_info('membre') WHERE name = 'nom_pere'") == 0)
                Executer("ALTER TABLE membre ADD COLUMN nom_pere TEXT NOT NULL DEFAULT ''");
            if (version == 2)
                // Version 2 : les cotisations étaient réclamées depuis 2017. Elles le sont maintenant depuis la première utilisation.
                ExecuterEnsemble([
                    new Requete("DELETE FROM parametre WHERE cle IN ('debut_cotisations', 'cotisation_cents')"),
                    new Requete("""
                        INSERT INTO parametre (cle, valeur)
                        SELECT 'premiere_utilisation', premier FROM (SELECT substr(MIN(quand), 1, 7) || '-01' AS premier FROM journal)
                        WHERE premier IS NOT NULL
                        """)]);
            Executer($"PRAGMA user_version = {VersionSchema}");
        }
    }

    public static string CheminParDefaut => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ReunionMensuelle", "reunion-v2.db");

    private static string Chaine(string chemin) =>
        new SqliteConnectionStringBuilder { DataSource = chemin, Pooling = false, ForeignKeys = true }.ToString();

    private static SqliteConnection Ouvrir(string chaine)
    {
        var connexion = new SqliteConnection(chaine);
        connexion.Open();
        return connexion;
    }

    private static SqliteCommand Preparer(SqliteConnection connexion, string sql, (string Nom, object? Valeur)[] parametres)
    {
        var commande = connexion.CreateCommand();
        commande.CommandText = sql;
        foreach (var (nom, valeur) in parametres)
            commande.Parameters.AddWithValue(nom, valeur ?? DBNull.Value);
        return commande;
    }

    public void Executer(string sql, params (string, object?)[] parametres)
    {
        lock (Verrou)
        {
            using var connexion = Ouvrir(_chaine);
            using var commande = Preparer(connexion, sql, parametres);
            commande.ExecuteNonQuery();
        }
    }

    public long Nombre(string sql, params (string, object?)[] parametres)
    {
        lock (Verrou)
        {
            using var connexion = Ouvrir(_chaine);
            using var commande = Preparer(connexion, sql, parametres);
            return commande.ExecuteScalar() is { } v and not DBNull ? Convert.ToInt64(v, CultureInfo.InvariantCulture) : 0;
        }
    }

    public List<T> Lire<T>(string sql, Func<SqliteDataReader, T> convertir, params (string, object?)[] parametres)
    {
        lock (Verrou)
        {
            using var connexion = Ouvrir(_chaine);
            using var commande = Preparer(connexion, sql, parametres);
            using var lecteur = commande.ExecuteReader();
            var resultat = new List<T>();
            while (lecteur.Read()) resultat.Add(convertir(lecteur));
            return resultat;
        }
    }

    /// <summary>Exécute toutes les requêtes, ou aucune si l'une d'elles échoue.</summary>
    public void ExecuterEnsemble(IEnumerable<Requete> requetes)
    {
        lock (Verrou)
        {
            using var connexion = Ouvrir(_chaine);
            using var transaction = connexion.BeginTransaction();
            foreach (var r in requetes)
            {
                using var commande = Preparer(connexion, r.Sql, r.Parametres);
                commande.Transaction = transaction;
                commande.ExecuteNonQuery();
            }
            transaction.Commit();
        }
    }

    // ---------- Sauvegardes ----------

    /// <summary>Copie complète de la base, sans les sessions ouvertes.</summary>
    public byte[] Copier()
    {
        var temporaire = Path.Combine(Path.GetTempPath(), $"reunion-{Guid.NewGuid():N}.db");
        try
        {
            lock (Verrou) Executer("VACUUM INTO $f", ("$f", temporaire));
            using (var connexion = Ouvrir(Chaine(temporaire)))
            // Les sessions et les abonnements aux notifications restent liés à ce serveur.
            using (var commande = Preparer(connexion, "DELETE FROM session; DELETE FROM abonnement_push; DELETE FROM action_faite; DELETE FROM session_membre; DELETE FROM abonnement_membre", []))
                commande.ExecuteNonQuery();
            return File.ReadAllBytes(temporaire);
        }
        finally
        {
            File.Delete(temporaire);
        }
    }

    /// <summary>Garde une copie par jour dans le dossier « sauvegardes », pendant 60 jours.</summary>
    public void SauvegarderAujourdhui(DateOnly jour, bool remplacer)
    {
        var fichier = Path.Combine(DossierSauvegardes, $"reunion-{Iso(jour)}.db");
        if (File.Exists(fichier) && !remplacer) return;
        EcrireSauvegarde(fichier);
        foreach (var ancien in Directory.GetFiles(DossierSauvegardes, "reunion-????-??-??.db").Order().SkipLast(60))
            File.Delete(ancien);
    }

    private void EcrireSauvegarde(string fichier)
    {
        Directory.CreateDirectory(DossierSauvegardes);
        File.WriteAllBytes(fichier + ".tmp", Copier());
        File.Move(fichier + ".tmp", fichier, overwrite: true);
    }

    /// <summary>Remplace toutes les données par une sauvegarde. L'état actuel est d'abord mis de côté.</summary>
    public void Restaurer(byte[] sauvegarde, DateTime maintenant)
    {
        var nouveau = Chemin + ".restauration";
        if (Coffre.EstChiffre(sauvegarde))
            sauvegarde = Coffre.Dechiffrer(sauvegarde, PhraseSauvegarde
                ?? throw new ErreurMetier("Cette sauvegarde est chiffrée, mais ce serveur n'a pas de phrase secrète (réglage SAUVEGARDE_PHRASE)."));
        try
        {
            File.WriteAllBytes(nouveau, sauvegarde);
            Verifier(nouveau);
            lock (Verrou)
            {
                EcrireSauvegarde(Path.Combine(DossierSauvegardes, $"avant-restauration-{maintenant:yyyy-MM-dd-HHmmss}.db"));
                File.Move(nouveau, Chemin, overwrite: true);
                MettreAJour();
            }
        }
        finally
        {
            File.Delete(nouveau);
        }
    }

    private static void Verifier(string fichier)
    {
        try
        {
            using var connexion = Ouvrir(Chaine(fichier));
            long Valeur(string sql)
            {
                using var commande = Preparer(connexion, sql, []);
                return Convert.ToInt64(commande.ExecuteScalar(), CultureInfo.InvariantCulture);
            }
            if (Valeur("PRAGMA user_version") is >= 2 and <= VersionSchema
                && Valeur("SELECT COUNT(*) FROM administrateur WHERE actif = 1 AND role = 0") > 0
                && Valeur("SELECT (SELECT COUNT(*) FROM membre) + (SELECT COUNT(*) FROM versement)") >= 0
                && Valeur("SELECT COUNT(*) FROM pragma_integrity_check WHERE integrity_check <> 'ok'") == 0) return;
        }
        catch (SqliteException)
        {
            // Même message que pour un fichier lisible mais incorrect.
        }
        throw new ErreurMetier("Ce fichier n'est pas une sauvegarde valide de ce logiciel. Rien n'a été modifié.");
    }

    internal static string Iso(DateOnly date) => Calendrier.DateCourte(date);

    internal static DateOnly DepuisIso(string texte) =>
        DateOnly.ParseExact(texte, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    private const string Schema = """
        CREATE TABLE IF NOT EXISTS membre (
            id INTEGER PRIMARY KEY,
            code TEXT NOT NULL UNIQUE,
            prenom TEXT NOT NULL,
            nom TEXT NOT NULL,
            telephone TEXT NOT NULL,
            courriel TEXT NOT NULL,
            quartier TEXT NOT NULL,
            commune TEXT NOT NULL,
            pays TEXT NOT NULL,
            date_inscription TEXT NOT NULL,
            date_depart TEXT NULL,
            cotisation_cents INTEGER NOT NULL CHECK (cotisation_cents >= 0),
            sans_whatsapp INTEGER NOT NULL DEFAULT 0,
            langue TEXT NOT NULL DEFAULT 'fr',
            nom_pere TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS lien_membre (
            membre_id INTEGER PRIMARY KEY REFERENCES membre(id),
            empreinte TEXT NOT NULL UNIQUE
        );
        CREATE TABLE IF NOT EXISTS reunion (
            id INTEGER PRIMARY KEY,
            date TEXT NOT NULL,
            statut INTEGER NOT NULL DEFAULT 0,
            lieu TEXT NOT NULL DEFAULT ''
        );
        CREATE UNIQUE INDEX IF NOT EXISTS une_reunion_par_mois ON reunion (substr(date, 1, 7));
        CREATE TABLE IF NOT EXISTS presence (
            reunion_id INTEGER NOT NULL REFERENCES reunion(id),
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            statut INTEGER NOT NULL,
            motif TEXT NOT NULL DEFAULT '',
            PRIMARY KEY (reunion_id, membre_id)
        );
        CREATE TABLE IF NOT EXISTS point (
            id INTEGER PRIMARY KEY,
            reunion_id INTEGER NOT NULL REFERENCES reunion(id),
            titre TEXT NOT NULL,
            minutes INTEGER NOT NULL DEFAULT 0,
            discussion TEXT NOT NULL DEFAULT '',
            decision TEXT NOT NULL DEFAULT '',
            responsable TEXT NOT NULL DEFAULT '',
            echeance TEXT NULL,
            fait INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS tarif_mois (
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            periode INTEGER NOT NULL,
            du_cents INTEGER NOT NULL CHECK (du_cents >= 0),
            PRIMARY KEY (membre_id, periode)
        );
        CREATE TABLE IF NOT EXISTS versement (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            periode INTEGER NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            date TEXT NOT NULL,
            mode TEXT NOT NULL,
            auteur TEXT NOT NULL,
            annule INTEGER NOT NULL DEFAULT 0,
            reference TEXT NOT NULL DEFAULT ''
        );
        CREATE INDEX IF NOT EXISTS versement_membre ON versement (membre_id, periode);
        CREATE TABLE IF NOT EXISTS operation (
            id INTEGER PRIMARY KEY,
            date TEXT NOT NULL,
            entree INTEGER NOT NULL,
            libelle TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            auteur TEXT NOT NULL,
            annule INTEGER NOT NULL DEFAULT 0,
            categorie TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS annee_avant (
            annee INTEGER PRIMARY KEY,
            collecte_cents INTEGER NOT NULL CHECK (collecte_cents >= 0),
            depenses_cents INTEGER NOT NULL CHECK (depenses_cents >= 0)
        );
        CREATE TABLE IF NOT EXISTS administrateur (
            id INTEGER PRIMARY KEY,
            identifiant TEXT NOT NULL UNIQUE COLLATE NOCASE,
            nom_complet TEXT NOT NULL,
            role INTEGER NOT NULL,
            sel TEXT NOT NULL,
            empreinte TEXT NOT NULL,
            iterations INTEGER NOT NULL,
            actif INTEGER NOT NULL DEFAULT 1,
            totp_secret TEXT NULL,
            totp_attente TEXT NULL,
            totp_dernier INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS session (
            empreinte TEXT PRIMARY KEY,
            admin_id INTEGER NOT NULL REFERENCES administrateur(id),
            expire INTEGER NOT NULL
        );
        CREATE TABLE IF NOT EXISTS compte_membre (
            membre_id INTEGER PRIMARY KEY REFERENCES membre(id),
            sel TEXT NOT NULL,
            empreinte TEXT NOT NULL,
            iterations INTEGER NOT NULL,
            provisoire INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS session_membre (
            empreinte TEXT PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            expire INTEGER NOT NULL,
            appareil TEXT NOT NULL DEFAULT '',
            cree INTEGER NOT NULL DEFAULT 0,
            vu INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS declaration_paiement (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            premier TEXT NOT NULL,
            dernier TEXT NOT NULL,
            montant_cents INTEGER NOT NULL,
            operateur TEXT NOT NULL,
            reference TEXT NOT NULL,
            date TEXT NOT NULL,
            quand TEXT NOT NULL,
            statut INTEGER NOT NULL DEFAULT 0,
            motif TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS absence_annoncee (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            reunion_id INTEGER NOT NULL REFERENCES reunion(id),
            motif TEXT NOT NULL,
            quand TEXT NOT NULL,
            statut INTEGER NOT NULL DEFAULT 0,
            reponse TEXT NOT NULL DEFAULT '',
            UNIQUE (membre_id, reunion_id)
        );
        CREATE TABLE IF NOT EXISTS demande_correction (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            telephone TEXT NOT NULL,
            courriel TEXT NOT NULL,
            quartier TEXT NOT NULL,
            commune TEXT NOT NULL,
            pays TEXT NOT NULL,
            langue TEXT NOT NULL,
            sans_whatsapp INTEGER NOT NULL,
            quand TEXT NOT NULL,
            statut INTEGER NOT NULL DEFAULT 0,
            motif TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS abonnement_membre (
            endpoint TEXT PRIMARY KEY,
            p256dh TEXT NOT NULL,
            auth TEXT NOT NULL,
            membre_id INTEGER NOT NULL REFERENCES membre(id)
        );
        CREATE TABLE IF NOT EXISTS avis_membre (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NULL REFERENCES membre(id),
            texte_fr TEXT NOT NULL,
            texte_en TEXT NOT NULL,
            quand TEXT NOT NULL,
            envoye INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS photo_membre (
            membre_id INTEGER PRIMARY KEY REFERENCES membre(id),
            type TEXT NOT NULL,
            contenu BLOB NOT NULL
        );
        CREATE TABLE IF NOT EXISTS invitation (
            empreinte TEXT PRIMARY KEY,
            nom TEXT NOT NULL,
            telephone TEXT NOT NULL,
            expire TEXT NOT NULL,
            utilisee INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS inscription (
            id INTEGER PRIMARY KEY,
            code TEXT NOT NULL UNIQUE,
            prenom TEXT NOT NULL,
            nom TEXT NOT NULL,
            nom_pere TEXT NOT NULL,
            telephone TEXT NOT NULL,
            courriel TEXT NOT NULL,
            quartier TEXT NOT NULL,
            commune TEXT NOT NULL,
            pays TEXT NOT NULL,
            langue TEXT NOT NULL,
            sans_whatsapp INTEGER NOT NULL,
            sel TEXT NOT NULL,
            empreinte TEXT NOT NULL,
            iterations INTEGER NOT NULL,
            photo_type TEXT NULL,
            photo BLOB NULL,
            quand TEXT NOT NULL,
            statut INTEGER NOT NULL DEFAULT 0,
            motif TEXT NOT NULL DEFAULT ''
        );
        CREATE TABLE IF NOT EXISTS journal (
            id INTEGER PRIMARY KEY,
            quand TEXT NOT NULL,
            auteur TEXT NOT NULL,
            action TEXT NOT NULL,
            detail TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS vote (
            id INTEGER PRIMARY KEY,
            point_id INTEGER NOT NULL REFERENCES point(id),
            question TEXT NOT NULL,
            ouvert INTEGER NOT NULL DEFAULT 1,
            pour_salle INTEGER NOT NULL DEFAULT 0,
            contre_salle INTEGER NOT NULL DEFAULT 0,
            abstention_salle INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS bulletin (
            vote_id INTEGER NOT NULL REFERENCES vote(id),
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            choix INTEGER NOT NULL CHECK (choix IN (0, 1, 2)),
            quand TEXT NOT NULL,
            PRIMARY KEY (vote_id, membre_id)
        );
        CREATE TABLE IF NOT EXISTS emargement (
            reunion_id INTEGER PRIMARY KEY REFERENCES reunion(id),
            secret TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS piece (
            operation_id INTEGER PRIMARY KEY REFERENCES operation(id),
            type TEXT NOT NULL,
            donnees BLOB NOT NULL
        );
        CREATE TABLE IF NOT EXISTS depense_prevue (
            id INTEGER PRIMARY KEY,
            annee INTEGER NOT NULL,
            mois INTEGER NOT NULL CHECK (mois BETWEEN 1 AND 12),
            libelle TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0)
        );
        CREATE TABLE IF NOT EXISTS abonnement_push (
            endpoint TEXT PRIMARY KEY,
            p256dh TEXT NOT NULL,
            auth TEXT NOT NULL,
            admin_id INTEGER NOT NULL REFERENCES administrateur(id)
        );
        CREATE TABLE IF NOT EXISTS budget (
            annee INTEGER NOT NULL,
            categorie TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents >= 0),
            PRIMARY KEY (annee, categorie)
        );
        CREATE TABLE IF NOT EXISTS amende (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            date TEXT NOT NULL,
            motif TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            reunion_id INTEGER NULL REFERENCES reunion(id),
            operation_id INTEGER NULL REFERENCES operation(id),
            annulee INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS pret (
            id INTEGER PRIMARY KEY,
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            date TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            mois INTEGER NOT NULL CHECK (mois BETWEEN 1 AND 60),
            motif TEXT NOT NULL,
            operation_id INTEGER NOT NULL REFERENCES operation(id),
            annule INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS remboursement (
            id INTEGER PRIMARY KEY,
            pret_id INTEGER NOT NULL REFERENCES pret(id),
            date TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            operation_id INTEGER NOT NULL REFERENCES operation(id)
        );
        CREATE TABLE IF NOT EXISTS document_groupe (
            id INTEGER PRIMARY KEY,
            titre TEXT NOT NULL,
            type TEXT NOT NULL,
            donnees BLOB NOT NULL,
            date TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS action_faite (
            cle TEXT PRIMARY KEY,
            quand TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS collecte (
            id INTEGER PRIMARY KEY,
            titre TEXT NOT NULL,
            motif TEXT NOT NULL DEFAULT '',
            date TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents >= 0),
            echeance TEXT NULL,
            cloturee INTEGER NOT NULL DEFAULT 0,
            annulee INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS don (
            id INTEGER PRIMARY KEY,
            collecte_id INTEGER NOT NULL REFERENCES collecte(id),
            membre_id INTEGER NOT NULL REFERENCES membre(id),
            date TEXT NOT NULL,
            montant_cents INTEGER NOT NULL CHECK (montant_cents > 0),
            mode TEXT NOT NULL,
            reference TEXT NOT NULL DEFAULT '',
            auteur TEXT NOT NULL,
            operation_id INTEGER NOT NULL REFERENCES operation(id)
        );
        CREATE TABLE IF NOT EXISTS annonce (
            id INTEGER PRIMARY KEY,
            date TEXT NOT NULL,
            titre TEXT NOT NULL,
            texte TEXT NOT NULL,
            jusquau TEXT NULL,
            auteur TEXT NOT NULL,
            retiree INTEGER NOT NULL DEFAULT 0
        );
        CREATE TABLE IF NOT EXISTS mandat (
            id INTEGER PRIMARY KEY,
            poste TEXT NOT NULL,
            nom TEXT NOT NULL,
            membre_id INTEGER NULL REFERENCES membre(id),
            debut TEXT NOT NULL,
            fin TEXT NULL
        );
        CREATE TABLE IF NOT EXISTS parametre (
            cle TEXT PRIMARY KEY,
            valeur TEXT NOT NULL
        );
        """;
}
