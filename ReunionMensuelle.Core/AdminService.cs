using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

internal sealed partial class AdminService(Contexte c) : IAdminService
{
    public List<Administrateur> Lister() => Comptes.Lister(c.Bd);

    public List<EntreeJournal> LireJournal(string recherche) => c.Bd.Lire(
            "SELECT quand, auteur, action, detail FROM journal ORDER BY id DESC LIMIT 5000",
            l => new EntreeJournal(DateTime.ParseExact(l.GetString(0), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                l.GetString(1), l.GetString(2), l.GetString(3)))
        .Where(j => Texte.Contient($"{j.Auteur} {j.Action} {j.Detail}", recherche)).Take(500).ToList();

    public Parametres LireParametres() => ParametresEnBase.Lire(c.Bd);

    public void RecommencerEssai() => Essai.Recommencer(c.Bd, c.Maintenant);

    public void ChangerMonMotDePasse(string actuel, string nouveau)
    {
        if (Comptes.Authentifier(c.Bd, c.Moi.Identifiant, actuel) is null) throw new ErreurMetier("Le mot de passe actuel est incorrect.");
        c.Executer("Mot de passe changé", c.Moi.NomComplet, Comptes.RequeteMotDePasse(c.Moi.Id, nouveau));
    }

    public void Creer(string identifiant, string nomComplet, Role role, string motDePasse) =>
        c.Executer("Administrateur ajouté", $"{nomComplet.Trim()} ({Nom(role)})",
            Comptes.RequeteCreation(c.Bd, identifiant, nomComplet, role, motDePasse));

    public void Modifier(long id, Role role, bool actif)
    {
        var a = Trouver(id);
        if (a.Id == c.Moi.Id && (!actif || role != a.Role))
            throw new ErreurMetier("Vous ne pouvez pas retirer vos propres droits. Demandez à un autre président.");
        c.Executer("Administrateur modifié", $"{a.NomComplet} : {Nom(role)}, {(actif ? "actif" : "désactivé")}",
            new Requete("UPDATE administrateur SET role = $r, actif = $a WHERE id = $id", ("$r", (int)role), ("$a", actif ? 1 : 0), ("$id", id)),
            new Requete("DELETE FROM session WHERE admin_id = $id AND $a = 0", ("$id", id), ("$a", actif ? 1 : 0)));
    }

    public void ReinitialiserMotDePasse(long id, string motDePasse)
    {
        var a = Trouver(id);
        c.Executer("Mot de passe réinitialisé", a.NomComplet, Comptes.RequeteMotDePasse(id, motDePasse),
            new Requete("DELETE FROM session WHERE admin_id = $id AND $id <> $moi", ("$id", id), ("$moi", c.Moi.Id)));
    }

    private Administrateur Trouver(long id) =>
        Lister().FirstOrDefault(a => a.Id == id) ?? throw new ErreurMetier("Ce compte n'existe plus.");

    public static string Nom(Role role) => role switch
    {
        Role.President => "Président",
        Role.Tresorier => "Trésorier",
        Role.Verificateur => "Vérificateur des comptes",
        _ => "Secrétaire"
    };

    public void EnregistrerParametres(Parametres p)
    {
        if (p.PremiereUtilisation > c.Aujourdhui) throw new ErreurMetier("La première utilisation ne peut pas être dans le futur.");
        // Déplacer ce mois après coup ferait compter deux fois, ou oublier, l'argent déjà saisi.
        if (Calendrier.DebutMois(p.PremiereUtilisation) != ParametresEnBase.Lire(c.Bd).PremiereUtilisation && c.Bd.Nombre("""
                SELECT (SELECT COUNT(*) FROM versement WHERE annule = 0) + (SELECT COUNT(*) FROM operation WHERE annule = 0)
                     + (SELECT COUNT(*) FROM annee_avant WHERE collecte_cents > 0 OR depenses_cents > 0)
                """) > 0)
            throw new ErreurMetier("Le mois de première utilisation ne peut plus changer : de l'argent est déjà enregistré."
                + " Pour le corriger, annulez d'abord les versements et les opérations, et videz les montants des années précédentes.");
        c.Executer("Paramètres modifiés",
            $"Devise : {p.Devise}, première utilisation : {p.PremiereUtilisation:yyyy-MM}, seuil : {p.SeuilAbsences}",
            ParametresEnBase.Requetes(p));
    }

    public byte[] Sauvegarder()
    {
        c.Executer("Sauvegarde téléchargée", "");
        return c.Bd.Copier();
    }

    // ---------- Documents du groupe ----------

    public List<DocumentGroupe> ListerDocuments() => c.Bd.Lire(
        "SELECT id, titre, type, date, length(donnees) FROM document_groupe ORDER BY date DESC, id DESC",
        l => new DocumentGroupe(l.GetInt64(0), l.GetString(1), l.GetString(2), DepuisIso(l.GetString(3)), l.GetInt32(4)));

    public PieceJointe? LireDocument(long id) => c.Bd.Lire("SELECT type, donnees FROM document_groupe WHERE id = $id",
        l => new PieceJointe(l.GetString(0), (byte[])l.GetValue(1)), ("$id", id)).FirstOrDefault();

    public void AjouterDocument(string titre, PieceJointe piece)
    {
        if (string.IsNullOrWhiteSpace(titre) || titre.Trim().Length > 120) throw new ErreurMetier("Écrivez le titre du document (120 caractères au plus).");
        CaisseService.VerifierPiece(piece, 10 * 1024 * 1024);
        c.Executer("Document ajouté", titre.Trim(), new Requete("INSERT INTO document_groupe (titre, type, donnees, date) VALUES ($t, $y, $d, $j)",
            ("$t", titre.Trim()), ("$y", piece.Type), ("$d", piece.Donnees), ("$j", Iso(c.Aujourdhui))));
    }

    public void SupprimerDocument(long id)
    {
        if (ListerDocuments().FirstOrDefault(d => d.Id == id) is not { } d) return;
        c.Executer("Document retiré", d.Titre, new Requete("DELETE FROM document_groupe WHERE id = $id", ("$id", id)));
    }

    // ---------- Double authentification ----------

    public string PreparerDoubleAuthentification()
    {
        var secret = Totp.NouveauSecret();
        c.Bd.Executer("UPDATE administrateur SET totp_attente = $s WHERE id = $id", ("$s", secret), ("$id", c.Moi.Id));
        return Totp.Adresse(secret, c.Moi.Identifiant, ParametresEnBase.Lire(c.Bd).NomGroupe);
    }

    public void ActiverDoubleAuthentification(string code)
    {
        if (!Comptes.VerifierCode(c.Bd, c.Moi.Id, code, c.Maintenant(), attente: true))
            throw new ErreurMetier("Ce code n'est pas bon. Vérifiez l'heure du téléphone, puis écrivez le code affiché maintenant.");
        c.Executer("Double authentification activée", c.Moi.NomComplet,
            new Requete("UPDATE administrateur SET totp_secret = totp_attente, totp_attente = NULL WHERE id = $id", ("$id", c.Moi.Id)));
    }

    public void DesactiverDoubleAuthentification(string motDePasse)
    {
        if (Comptes.Authentifier(c.Bd, c.Moi.Identifiant, motDePasse) is null) throw new ErreurMetier("Le mot de passe actuel est incorrect.");
        c.Executer("Double authentification retirée", c.Moi.NomComplet,
            new Requete("UPDATE administrateur SET totp_secret = NULL, totp_attente = NULL WHERE id = $id", ("$id", c.Moi.Id)));
    }

    public void RetirerDoubleAuthentification(long id)
    {
        var a = Trouver(id);
        c.Executer("Double authentification retirée", $"{a.NomComplet}, par {c.Moi.NomComplet}",
            new Requete("UPDATE administrateur SET totp_secret = NULL, totp_attente = NULL WHERE id = $id", ("$id", id)));
    }

    public void Restaurer(byte[] sauvegarde)
    {
        c.Bd.Restaurer(sauvegarde, c.Maintenant());
        c.Executer("Sauvegarde restaurée", "Toutes les données ont été remplacées.");
    }
}

internal static class ParametresEnBase
{
    public static Parametres Lire(BaseDeDonnees bd)
    {
        var v = bd.Lire("SELECT cle, valeur FROM parametre", l => (l.GetString(0), l.GetString(1)))
            .ToDictionary(x => x.Item1, x => x.Item2);
        var d = Parametres.ParDefaut;
        return new Parametres(
            v.GetValueOrDefault("nom_groupe", d.NomGroupe),
            v.GetValueOrDefault("devise", d.Devise),
            v.TryGetValue("seuil_absences", out var s) ? int.Parse(s, CultureInfo.InvariantCulture) : d.SeuilAbsences,
            v.TryGetValue("premiere_utilisation", out var b) ? DepuisIso(b) : d.PremiereUtilisation,
            v.TryGetValue("amende_absence", out var aa) ? Montant.DepuisCents(long.Parse(aa, CultureInfo.InvariantCulture)) : 0,
            v.TryGetValue("amende_retard", out var ar) ? Montant.DepuisCents(long.Parse(ar, CultureInfo.InvariantCulture)) : 0,
            v.GetValueOrDefault("numero_paiement", ""));
    }

    public static IEnumerable<Requete> Requetes(Parametres p)
    {
        if (string.IsNullOrWhiteSpace(p.NomGroupe) || string.IsNullOrWhiteSpace(p.Devise))
            throw new ErreurMetier("Le nom du groupe et la devise sont obligatoires.");
        if (p.SeuilAbsences is < 1 or > 24) throw new ErreurMetier("Le seuil d'absences doit être entre 1 et 24.");
        if (p.AmendeAbsence < 0 || p.AmendeRetard < 0) throw new ErreurMetier("Le montant d'une amende ne peut pas être négatif.");
        if ((p.NumeroPaiement ?? "").Length > 120) throw new ErreurMetier("Le numéro de paiement est trop long.");
        if (p.PremiereUtilisation < Calendrier.Debut)
            throw new ErreurMetier($"La première utilisation ne peut pas être avant {Calendrier.PremiereAnnee}.");
        return new[]
        {
            ("nom_groupe", p.NomGroupe.Trim()), ("devise", p.Devise.Trim()),
            ("seuil_absences", p.SeuilAbsences.ToString(CultureInfo.InvariantCulture)),
            ("premiere_utilisation", Iso(Calendrier.DebutMois(p.PremiereUtilisation))),
            ("amende_absence", Montant.EnCents(p.AmendeAbsence).ToString(CultureInfo.InvariantCulture)),
            ("amende_retard", Montant.EnCents(p.AmendeRetard).ToString(CultureInfo.InvariantCulture)),
            ("numero_paiement", (p.NumeroPaiement ?? "").Trim())
        }.Select(v => new Requete(
            "INSERT INTO parametre (cle, valeur) VALUES ($c, $v) ON CONFLICT (cle) DO UPDATE SET valeur = excluded.valeur",
            ("$c", v.Item1), ("$v", v.Item2)));
    }
}

/// <summary>Comptes et mots de passe. Seule l'empreinte PBKDF2 du mot de passe est conservée.</summary>
public static class Comptes
{
    /// <summary>
    /// Identifiant de connexion proposé pour un membre qui devient administrateur : « prénom.nom » en minuscules,
    /// sans accents (« Boubacar Diallo » → boubacar.diallo), suivi d'un chiffre s'il est déjà pris.
    /// </summary>
    public static string IdentifiantPropose(Membre m, IEnumerable<string> existants)
    {
        static string Propre(string t) => string.Concat(Texte.Simplifier(t).Where(c => char.IsAsciiLetterOrDigit(c) || c == ' ' || c == '-')).Replace(' ', '-').Trim('-');
        var prenom = Propre(m.Prenom.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "");
        var baseId = string.Join('.', new[] { prenom, Propre(m.Nom) }.Where(x => x != ""));
        if (baseId == "") baseId = m.Code.ToLowerInvariant();
        var pris = existants.Select(x => x.ToLowerInvariant()).ToHashSet();
        var id = baseId;
        for (var n = 2; pris.Contains(id); n++) id = baseId + n;
        return id;
    }

    private const int Iterations = 210_000;
    internal const int IterationsActuelles = Iterations;

    /// <summary>Compare un mot de passe à son empreinte, en temps constant.</summary>
    internal static bool Verifier(string motDePasse, string sel, string empreinte, int iterations)
    {
        var attendue = Convert.FromBase64String(empreinte);
        var obtenue = Rfc2898DeriveBytes.Pbkdf2(motDePasse, Convert.FromBase64String(sel), iterations, HashAlgorithmName.SHA512, attendue.Length);
        return CryptographicOperations.FixedTimeEquals(attendue, obtenue);
    }
    public const int LongueurMinimale = 10;

    public static bool AucunCompte(BaseDeDonnees bd) => bd.Nombre("SELECT COUNT(*) FROM administrateur") == 0;

    public static List<Administrateur> Lister(BaseDeDonnees bd) => bd.Lire(
        "SELECT id, identifiant, nom_complet, role, actif, totp_secret IS NOT NULL FROM administrateur ORDER BY nom_complet COLLATE NOCASE",
        l => new Administrateur(l.GetInt64(0), l.GetString(1), l.GetString(2), (Role)l.GetInt32(3), l.GetInt32(4) == 1, l.GetInt32(5) == 1));

    /// <summary>Vérifie le code de l'application d'authentification et le marque utilisé (un code ne sert qu'une fois).</summary>
    internal static bool VerifierCode(BaseDeDonnees bd, long id, string code, DateTime maintenant, bool attente = false)
    {
        var (secret, dernier) = bd.Lire($"SELECT {(attente ? "totp_attente" : "totp_secret")}, totp_dernier FROM administrateur WHERE id = $id",
            l => (l.IsDBNull(0) ? null : l.GetString(0), l.GetInt64(1)), ("$id", id)).FirstOrDefault();
        if (secret is null || Totp.Verifier(secret, code, maintenant, dernier) is not { } compteur) return false;
        bd.Executer("UPDATE administrateur SET totp_dernier = $c WHERE id = $id", ("$c", compteur), ("$id", id));
        return true;
    }

    public static Administrateur? Authentifier(BaseDeDonnees bd, string identifiant, string motDePasse)
    {
        var compte = bd.Lire(
            "SELECT id, sel, empreinte, iterations FROM administrateur WHERE identifiant = $i AND actif = 1",
            l => (Id: l.GetInt64(0), Sel: l.GetString(1), Empreinte: l.GetString(2), Iterations: l.GetInt32(3)),
            ("$i", identifiant.Trim())).FirstOrDefault();
        if (compte.Id == 0) return null;
        var attendue = Convert.FromBase64String(compte.Empreinte);
        var obtenue = Rfc2898DeriveBytes.Pbkdf2(motDePasse, Convert.FromBase64String(compte.Sel),
            compte.Iterations, HashAlgorithmName.SHA512, attendue.Length);
        return CryptographicOperations.FixedTimeEquals(attendue, obtenue) ? Lister(bd).First(a => a.Id == compte.Id) : null;
    }

    internal static Requete RequeteCreation(BaseDeDonnees bd, string identifiant, string nomComplet, Role role, string motDePasse)
    {
        (identifiant, nomComplet) = (identifiant.Trim(), nomComplet.Trim());
        if (identifiant == "" || nomComplet == "") throw new ErreurMetier("Le nom et l'identifiant sont obligatoires.");
        if (!Enum.IsDefined(role)) throw new ErreurMetier("Choisissez un rôle.");
        if (bd.Nombre("SELECT COUNT(*) FROM administrateur WHERE identifiant = $i", ("$i", identifiant)) > 0)
            throw new ErreurMetier("Cet identifiant est déjà utilisé.");
        var (sel, empreinte) = Chiffrer(motDePasse);
        return new Requete(
            """
            INSERT INTO administrateur (identifiant, nom_complet, role, sel, empreinte, iterations)
            VALUES ($i, $n, $r, $s, $e, $t)
            """,
            ("$i", identifiant), ("$n", nomComplet), ("$r", (int)role), ("$s", sel), ("$e", empreinte), ("$t", Iterations));
    }

    internal static Requete RequeteMotDePasse(long id, string motDePasse)
    {
        var (sel, empreinte) = Chiffrer(motDePasse);
        return new Requete("UPDATE administrateur SET sel = $s, empreinte = $e, iterations = $t WHERE id = $id",
            ("$s", sel), ("$e", empreinte), ("$t", Iterations), ("$id", id));
    }

    /// <summary>Dépannage en ligne de commande sur le serveur, si le président a perdu son mot de passe.</summary>
    public static string Depanner(BaseDeDonnees bd, string identifiant)
    {
        var compte = Lister(bd).FirstOrDefault(a => string.Equals(a.Identifiant, identifiant, StringComparison.OrdinalIgnoreCase))
            ?? throw new ErreurMetier("Cet identifiant n'existe pas.");
        var provisoire = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        // Le dépannage retire aussi la double authentification (téléphone perdu).
        bd.ExecuterEnsemble([RequeteMotDePasse(compte.Id, provisoire),
            new Requete("UPDATE administrateur SET totp_secret = NULL, totp_attente = NULL WHERE id = $id", ("$id", compte.Id)),
            new Requete("DELETE FROM session WHERE admin_id = $id", ("$id", compte.Id))]);
        return provisoire;
    }

    private static (string Sel, string Empreinte) Chiffrer(string motDePasse) => Chiffrer(motDePasse, LongueurMinimale);

    /// <summary>Empreinte PBKDF2 d'un mot de passe (aussi pour les comptes des membres). Iterations : voir <see cref="IterationsActuelles"/>.</summary>
    internal static (string Sel, string Empreinte) Chiffrer(string motDePasse, int longueurMinimale)
    {
        if (motDePasse.Length < longueurMinimale)
            throw new ErreurMetier($"Le mot de passe doit contenir au moins {longueurMinimale} caractères.");
        if (motDePasse.Length > 200) throw new ErreurMetier("Le mot de passe est trop long.");
        var sel = RandomNumberGenerator.GetBytes(16);
        var empreinte = Rfc2898DeriveBytes.Pbkdf2(motDePasse, sel, Iterations, HashAlgorithmName.SHA512, 32);
        return (Convert.ToBase64String(sel), Convert.ToBase64String(empreinte));
    }
}

/// <summary>Connexion et sessions, sur place ou côté serveur.</summary>
public sealed class ConnexionSurPlace(BaseDeDonnees bd, Func<DateTime> maintenant, string? codeInstallation = null) : IConnexion
{
    private static readonly TimeSpan Duree = TimeSpan.FromHours(12);
    private readonly Dictionary<string, (int Echecs, DateTime Bloque)> _essais = [];

    public bool PremierLancement() => Comptes.AucunCompte(bd);

    public Session CreerPremierCompte(string code, string identifiant, string nomComplet, string motDePasse)
    {
        lock (bd.Verrou)
        {
            if (!PremierLancement()) throw new ErreurMetier("Un administrateur existe déjà. Connectez-vous.");
            if (codeInstallation is not null)
            {
                VerifierBlocage("code-installation");
                if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(code.Trim()), Encoding.UTF8.GetBytes(codeInstallation)))
                    throw Echec("code-installation", "Le code d'installation est incorrect.");
            }
            // Le suivi détaillé commence le mois où le logiciel est utilisé pour la première fois.
            var premiere = Parametres.ParDefaut with { PremiereUtilisation = DateOnly.FromDateTime(maintenant()) };
            bd.ExecuterEnsemble([Comptes.RequeteCreation(bd, identifiant, nomComplet, Role.President, motDePasse), .. ParametresEnBase.Requetes(premiere)]);
            return Ouvrir(Comptes.Lister(bd).Single());
        }
    }

    public Session Connecter(string identifiant, string motDePasse) => ConnecterAvecCode(identifiant, motDePasse, "");

    public Session ConnecterAvecCode(string identifiant, string motDePasse, string code)
    {
        var cle = identifiant.Trim().ToLowerInvariant();
        VerifierBlocage(cle);
        if (Comptes.Authentifier(bd, identifiant, motDePasse) is not { } admin)
            throw Echec(cle, "Identifiant ou mot de passe incorrect.");
        if (admin.DoubleAuthentification)
        {
            if (string.IsNullOrWhiteSpace(code)) throw new ErreurCodeRequis();
            bool bon;
            lock (bd.Verrou) bon = Comptes.VerifierCode(bd, admin.Id, code, maintenant());
            if (!bon) throw Echec(cle, "Ce code n'est pas bon, ou il a déjà servi. Attendez le code suivant de l'application.");
        }
        lock (_essais) _essais.Remove(cle);
        return Ouvrir(admin);
    }

    /// <summary>Administrateur d'une session valide, sinon null.</summary>
    public Administrateur? Retrouver(string jeton)
    {
        var id = bd.Nombre("SELECT admin_id FROM session WHERE empreinte = $e AND expire > $t", ("$e", Empreinte(jeton)), ("$t", maintenant().Ticks));
        return id == 0 ? null : Comptes.Lister(bd).FirstOrDefault(a => a.Id == id && a.Actif);
    }

    public void Fermer(string jeton) => bd.Executer("DELETE FROM session WHERE empreinte = $e", ("$e", Empreinte(jeton)));

    private Session Ouvrir(Administrateur admin)
    {
        var jeton = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        bd.ExecuterEnsemble([
            new Requete("DELETE FROM session WHERE expire <= $t", ("$t", maintenant().Ticks)),
            new Requete("INSERT INTO session (empreinte, admin_id, expire) VALUES ($e, $a, $t)",
                ("$e", Empreinte(jeton)), ("$a", admin.Id), ("$t", (maintenant() + Duree).Ticks))]);
        return new Session(jeton, admin);
    }

    private static string Empreinte(string jeton) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(jeton)));

    private void VerifierBlocage(string cle)
    {
        lock (_essais)
            if (_essais.TryGetValue(cle, out var e) && maintenant() < e.Bloque)
                throw new ErreurMetier("Trop d'essais. Attendez une minute avant de recommencer.");
    }

    private ErreurMetier Echec(string cle, string message)
    {
        lock (_essais)
        {
            if (_essais.Count > 10_000) _essais.Clear();
            var echecs = _essais.GetValueOrDefault(cle).Echecs + 1;
            // Le blocage s'allonge : 1 minute après 5 erreurs, 15 après 10, 1 heure après 20.
            _essais[cle] = (echecs, echecs % 5 == 0 ? maintenant().AddMinutes(echecs >= 20 ? 60 : echecs >= 10 ? 15 : 1) : default);
        }
        return new ErreurMetier(message);
    }
}
