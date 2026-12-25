using System.Globalization;
using System.Security.Cryptography;
using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

/// <summary>Photos de profil : petites images contrôlées (le téléphone les réduit avant l'envoi).</summary>
public static class Photos
{
    public const int TailleMaximale = 600 * 1024;

    /// <summary>Type de l'image d'après son contenu (et non d'après ce que dit l'appareil), ou erreur.</summary>
    public static string Verifier(byte[]? image)
    {
        if (image is null || image.Length < 12) throw new ErreurMetier("Choisissez une photo.");
        if (image.Length > TailleMaximale) throw new ErreurMetier("Cette photo est trop lourde (600 Ko au maximum).");
        if (image[0] == 0xFF && image[1] == 0xD8 && image[2] == 0xFF) return "image/jpeg";
        if (image[0] == 0x89 && image[1] == 0x50 && image[2] == 0x4E && image[3] == 0x47) return "image/png";
        if (image[0] == 'R' && image[1] == 'I' && image[2] == 'F' && image[3] == 'F' && image[8] == 'W' && image[9] == 'E' && image[10] == 'B' && image[11] == 'P')
            return "image/webp";
        throw new ErreurMetier("Cette photo n'est pas une image JPEG, PNG ou WebP.");
    }

    public static string Type(byte[] image) => Verifier(image);

    internal static Requete Requete(long membreId, string type, byte[] image) => new(
        "INSERT INTO photo_membre (membre_id, type, contenu) VALUES ($m, $t, $c) ON CONFLICT (membre_id) DO UPDATE SET type = excluded.type, contenu = excluded.contenu",
        ("$m", membreId), ("$t", type), ("$c", image));

    /// <summary>Photo en adresse « data: », pour l'afficher directement sur la page du membre.</summary>
    internal static string EnAdresse(byte[]? image) => image is null ? "" : $"data:{Type(image)};base64,{Convert.ToBase64String(image)}";
}

/// <summary>
/// Espace des membres avec identifiant et mot de passe, et inscription par le lien reçu sur le téléphone.
/// Le jeton de session remplace le lien secret : la page, le vote et l'émargement acceptent l'un ou l'autre.
/// </summary>
public static class ComptesMembres
{
    public const int LongueurMinimale = 8;
    public const int JoursInvitation = 30;
    private static readonly TimeSpan DureeSession = TimeSpan.FromDays(180);
    private static readonly Dictionary<string, (int Echecs, DateTime Bloque)> Essais = [];

    // ---------- Invitation et inscription ----------

    /// <summary>Nom du groupe et personne invitée, si le lien d'invitation est encore valable.</summary>
    public static (string NomGroupe, string Nom, string Telephone)? LireInvitation(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var invitation = Invitation(bd, jeton, maintenant);
        if (invitation is null) return null;
        var groupe = Services.SurPlace(bd, new Administrateur(0, "", "", Role.Verificateur, true), maintenant).Admins.LireParametres().NomGroupe;
        return (groupe, invitation.Value.Nom, invitation.Value.Telephone);
    }

    private static (string Empreinte, string Nom, string Telephone)? Invitation(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        if (string.IsNullOrWhiteSpace(jeton) || jeton.Length > 64) return null;
        var aujourdhui = Iso(DateOnly.FromDateTime(maintenant()));
        var trouvee = bd.Lire("SELECT empreinte, nom, telephone FROM invitation WHERE empreinte = $e AND utilisee = 0 AND expire >= $a",
            l => (l.GetString(0), l.GetString(1), l.GetString(2)), ("$e", EspaceMembre.Empreinte(jeton.Trim())), ("$a", aujourdhui)).ToList();
        return trouvee.Count == 0 ? null : trouvee[0];
    }

    /// <summary>
    /// Enregistre l'inscription faite par la personne elle-même. Elle reçoit tout de suite son identifiant ;
    /// son compte s'ouvre quand le secrétaire (ou le président) accepte l'inscription.
    /// </summary>
    public static string Inscrire(BaseDeDonnees bd, string jeton, DemandeInscription d, Func<DateTime> maintenant)
    {
        var invitation = Invitation(bd, jeton, maintenant)
            ?? throw new ErreurMetier("Ce lien d'inscription n'est plus valable (déjà utilisé ou trop ancien). Demandez un nouveau lien au secrétaire.");
        var aujourdhui = DateOnly.FromDateTime(maintenant());
        var m = new Membre
        {
            Prenom = d.Prenom ?? "", Nom = d.Nom ?? "", NomPere = d.NomPere ?? "", Telephone = d.Telephone ?? "", Courriel = d.Courriel ?? "",
            Quartier = d.Quartier ?? "", Commune = d.Commune ?? "", Pays = d.Pays ?? "", Langue = d.Langue ?? "fr", SansWhatsapp = d.SansWhatsapp,
            DateInscription = aujourdhui
        };
        MembreService.Verifier(m, aujourdhui);
        if (m.NomPere == "") throw new ErreurMetier("Le nom du père est obligatoire.");
        if (d.MotDePasse is null) throw new ErreurMetier("Choisissez un mot de passe.");
        var photoType = d.Photo is { Length: > 0 } ? Photos.Verifier(d.Photo) : null;
        var s = Services.SurPlace(bd, new Administrateur(0, "", "", Role.Verificateur, true), maintenant);
        if (s.Membres.Doublons(0, "", "", m.Telephone).FirstOrDefault(x => x.EstActif) is not null)
            throw new ErreurMetier("Ce numéro de téléphone est déjà celui d'un membre. Si c'est vous, demandez votre lien personnel au secrétaire.");
        if (LireInscriptions(bd, "WHERE statut = 0").Any(i => Texte.Chiffres(i.Telephone).EndsWith(Texte.Chiffres(m.Telephone)[^8..], StringComparison.Ordinal)))
            throw new ErreurMetier("Une inscription avec ce numéro attend déjà la validation du secrétaire.");
        var (sel, empreinte) = Comptes.Chiffrer(d.MotDePasse, LongueurMinimale);

        var id = MembreService.ProchainNumero(bd);
        var code = MembreService.CodePour(m.Nom, id);
        var c = new Contexte(bd, new Administrateur(0, "", "Inscription en ligne", Role.Secretaire, true), maintenant);
        c.Executer("Inscription en ligne reçue", $"{code} {m.NomComplet} (à valider)",
            new Requete("""
                INSERT INTO inscription (id, code, prenom, nom, nom_pere, telephone, courriel, quartier, commune, pays, langue, sans_whatsapp,
                    sel, empreinte, iterations, photo_type, photo, quand)
                VALUES ($id, $code, $prenom, $nom, $pere, $tel, $courriel, $quartier, $commune, $pays, $langue, $sms, $sel, $empreinte, $iterations, $ptype, $photo, $quand)
                """,
                ("$id", id), ("$code", code), ("$prenom", m.Prenom), ("$nom", m.Nom), ("$pere", m.NomPere), ("$tel", m.Telephone),
                ("$courriel", m.Courriel), ("$quartier", m.Quartier), ("$commune", m.Commune), ("$pays", m.Pays), ("$langue", m.Langue),
                ("$sms", m.SansWhatsapp ? 1 : 0), ("$sel", sel), ("$empreinte", empreinte), ("$iterations", Comptes.IterationsActuelles),
                ("$ptype", photoType), ("$photo", photoType is null ? null : d.Photo),
                ("$quand", maintenant().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))),
            new Requete("UPDATE invitation SET utilisee = 1 WHERE empreinte = $e", ("$e", invitation.Empreinte)));
        return code;
    }

    internal static List<Inscription> LireInscriptions(BaseDeDonnees bd, string filtre, params (string, object?)[] parametres) => bd.Lire(
        $"""
        SELECT id, code, prenom, nom, nom_pere, telephone, courriel, quartier, commune, pays, langue, sans_whatsapp, photo IS NOT NULL, quand, statut, motif
        FROM inscription {filtre} ORDER BY quand, id
        """,
        l => new Inscription(l.GetInt64(0), l.GetString(1), l.GetString(2), l.GetString(3), l.GetString(4), l.GetString(5), l.GetString(6),
            l.GetString(7), l.GetString(8), l.GetString(9), l.GetString(10), l.GetInt32(11) == 1, l.GetInt32(12) == 1,
            DateTime.ParseExact(l.GetString(13), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), (StatutInscription)l.GetInt32(14), l.GetString(15)),
        parametres);

    // ---------- Connexion ----------

    /// <summary>Ouvre une session pour un membre (identifiant du type D00042). Renvoie le jeton à garder sur le téléphone.</summary>
    public static string Connecter(BaseDeDonnees bd, string identifiant, string motDePasse, Func<DateTime> maintenant, string appareil = "")
    {
        var cle = (identifiant ?? "").Trim().ToUpperInvariant();
        motDePasse ??= "";
        lock (Essais)
            if (Essais.TryGetValue(cle, out var e) && maintenant() < e.Bloque)
                throw new ErreurMetier("Trop d'essais. Attendez quelques minutes avant de recommencer.");

        var compte = bd.Lire(
            """
            SELECT m.id, c.sel, c.empreinte, c.iterations, m.date_depart IS NULL
            FROM membre m JOIN compte_membre c ON c.membre_id = m.id WHERE upper(m.code) = $c
            """,
            l => (Id: l.GetInt64(0), Sel: l.GetString(1), Empreinte: l.GetString(2), Iterations: l.GetInt32(3), Actif: l.GetInt32(4) == 1),
            ("$c", cle)).FirstOrDefault();
        if (compte.Id != 0 && Comptes.Verifier(motDePasse, compte.Sel, compte.Empreinte, compte.Iterations))
        {
            if (!compte.Actif) throw new ErreurMetier("Ce compte est fermé : vous ne faites plus partie du groupe.");
            lock (Essais) Essais.Remove(cle);
            var jeton = EspaceMembre.NouveauJeton() + EspaceMembre.NouveauJeton();
            bd.ExecuterEnsemble([
                new Requete("DELETE FROM session_membre WHERE expire <= $t", ("$t", maintenant().Ticks)),
                new Requete("INSERT INTO session_membre (empreinte, membre_id, expire, appareil, cree, vu) VALUES ($e, $m, $t, $a, $c, $c)",
                    ("$e", EspaceMembre.Empreinte(jeton)), ("$m", compte.Id), ("$t", (maintenant() + DureeSession).Ticks),
                    ("$a", (appareil ?? "").Length > 80 ? appareil![..80] : appareil ?? ""), ("$c", maintenant().Ticks))]);
            return jeton;
        }

        // Inscription en ligne pas encore traitée : on le dit, seulement si le mot de passe est le bon.
        var enAttente = bd.Lire("SELECT sel, empreinte, iterations, statut, motif FROM inscription WHERE upper(code) = $c",
            l => (Sel: l.GetString(0), Empreinte: l.GetString(1), Iterations: l.GetInt32(2), Statut: (StatutInscription)l.GetInt32(3), Motif: l.GetString(4)),
            ("$c", cle)).FirstOrDefault();
        if (enAttente.Statut == StatutInscription.EnAttente && enAttente.Sel is { Length: > 0 }
            && Comptes.Verifier(motDePasse, enAttente.Sel, enAttente.Empreinte, enAttente.Iterations))
            throw new ErreurMetier("Votre inscription attend la validation du secrétaire. Vous pourrez vous connecter dès qu'elle sera acceptée.");

        lock (Essais)
        {
            if (Essais.Count > 10_000) Essais.Clear();
            var echecs = Essais.GetValueOrDefault(cle).Echecs + 1;
            Essais[cle] = (echecs, echecs % 5 == 0 ? maintenant().AddMinutes(echecs >= 20 ? 60 : echecs >= 10 ? 15 : 1) : default);
        }
        throw new ErreurMetier("Identifiant ou mot de passe incorrect. Mot de passe oublié ? Demandez-en un nouveau au président.");
    }

    public static void Deconnecter(BaseDeDonnees bd, string jeton)
    {
        if (!string.IsNullOrWhiteSpace(jeton)) bd.Executer("DELETE FROM session_membre WHERE empreinte = $e", ("$e", EspaceMembre.Empreinte(jeton.Trim())));
    }

    /// <summary>Membre actif connecté avec ce jeton de session, ou 0.</summary>
    internal static long MembreDeSession(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant)
    {
        var empreinte = EspaceMembre.Empreinte(jeton.Trim());
        var id = bd.Nombre(
            "SELECT s.membre_id FROM session_membre s JOIN membre m ON m.id = s.membre_id WHERE s.empreinte = $e AND s.expire > $t AND m.date_depart IS NULL",
            ("$e", empreinte), ("$t", maintenant().Ticks));
        // Dernière visite, notée au plus une fois par heure (liste « Mes appareils »).
        if (id != 0)
            bd.Executer("UPDATE session_membre SET vu = $t WHERE empreinte = $e AND vu < $h", ("$e", empreinte), ("$t", maintenant().Ticks), ("$h", maintenant().AddHours(-1).Ticks));
        return id;
    }

    internal static bool EstSession(BaseDeDonnees bd, string jeton, Func<DateTime> maintenant) => MembreDeSession(bd, jeton, maintenant) != 0;

    /// <summary>
    /// Crée ou change le mot de passe du membre. Avec un mot de passe déjà choisi par lui, l'ancien est demandé ;
    /// un mot de passe provisoire (donné par le président) peut être remplacé directement.
    /// </summary>
    public static string ChangerMotDePasse(BaseDeDonnees bd, string jeton, string actuel, string nouveau, Func<DateTime> maintenant)
    {
        var id = EspaceMembre.MembreDuLien(bd, jeton, maintenant);
        if (id == 0) throw new ErreurMetier("Votre session est terminée. Reconnectez-vous.");
        var compte = bd.Lire("SELECT sel, empreinte, iterations, provisoire FROM compte_membre WHERE membre_id = $m",
            l => (Sel: l.GetString(0), Empreinte: l.GetString(1), Iterations: l.GetInt32(2), Provisoire: l.GetInt32(3) == 1), ("$m", id)).ToList();
        if (compte is [{ Provisoire: false } c] && !Comptes.Verifier(actuel ?? "", c.Sel, c.Empreinte, c.Iterations))
            throw new ErreurMetier("Le mot de passe actuel n'est pas le bon.");
        var (sel, empreinte) = Comptes.Chiffrer(nouveau ?? "", LongueurMinimale);
        var code = bd.Lire("SELECT code, prenom || ' ' || nom FROM membre WHERE id = $m", l => $"{l.GetString(0)} {l.GetString(1)}", ("$m", id)).First();
        var cx = new Contexte(bd, new Administrateur(0, "", "Page personnelle", Role.Secretaire, true), maintenant);
        // Les autres téléphones connectés sont déconnectés ; celui-ci garde sa session.
        cx.Executer(compte.Count == 0 ? "Compte d'un membre créé" : "Mot de passe d'un membre changé", code,
            new Requete("""
                INSERT INTO compte_membre (membre_id, sel, empreinte, iterations, provisoire) VALUES ($m, $s, $e, $t, 0)
                ON CONFLICT (membre_id) DO UPDATE SET sel = excluded.sel, empreinte = excluded.empreinte, iterations = excluded.iterations, provisoire = 0
                """, ("$m", id), ("$s", sel), ("$e", empreinte), ("$t", Comptes.IterationsActuelles)),
            new Requete("DELETE FROM session_membre WHERE membre_id = $m AND empreinte <> $e", ("$m", id), ("$e", EspaceMembre.Empreinte(jeton.Trim()))));
        return compte.Count == 0
            ? $"Votre mot de passe est créé. Vous pouvez maintenant vous connecter depuis n'importe quel téléphone avec votre identifiant {code.Split(' ')[0]}."
            : "Votre mot de passe est changé.";
    }

    /// <summary>Le membre change sa propre photo depuis sa page.</summary>
    public static string ChangerPhoto(BaseDeDonnees bd, string jeton, byte[]? image, Func<DateTime> maintenant)
    {
        var id = EspaceMembre.MembreDuLien(bd, jeton, maintenant);
        if (id == 0) throw new ErreurMetier("Votre session est terminée. Reconnectez-vous.");
        var type = Photos.Verifier(image);
        var code = bd.Lire("SELECT code, prenom || ' ' || nom FROM membre WHERE id = $m", l => $"{l.GetString(0)} {l.GetString(1)}", ("$m", id)).First();
        new Contexte(bd, new Administrateur(0, "", "Page personnelle", Role.Secretaire, true), maintenant)
            .Executer("Photo changée par le membre", code, Photos.Requete(id, type, image!));
        return "Votre photo est enregistrée.";
    }

    /// <summary>Mot de passe provisoire facile à dicter : pas de lettres ou chiffres qui se confondent (l, 1, o, 0).</summary>
    internal static string MotDePasseProvisoire()
    {
        const string signes = "abcdefghjkmnpqrstuvwxyz23456789";
        var choix = RandomNumberGenerator.GetItems<char>(signes, 10);
        return $"{new string(choix[..5])}-{new string(choix[5..])}";
    }
}
