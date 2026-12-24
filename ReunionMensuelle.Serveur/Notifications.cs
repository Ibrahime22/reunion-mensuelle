using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using ReunionMensuelle.Core;

/// <summary>
/// Envoie les notifications aux appareils abonnés, même quand le site est fermé.
/// La clé VAPID est créée au premier démarrage dans le dossier des données (pas dans la base, ni dans les sauvegardes).
/// </summary>
sealed class Notifications
{
    // Seuls les services de notification des navigateurs sont acceptés : le serveur n'envoie rien ailleurs.
    private static readonly string[] ServicesConnus =
        ["fcm.googleapis.com", "updates.push.services.mozilla.com", "push.services.mozilla.com", "push.apple.com", "notify.windows.com"];

    private readonly BaseDeDonnees _bd;
    private readonly ECDsa _cle;
    private readonly string _sujet;
    private readonly ILogger _journal;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public string ClePublique { get; }

    public Notifications(BaseDeDonnees bd, string sujet, ILogger journal)
    {
        (_bd, _sujet, _journal) = (bd, sujet, journal);
        var fichier = Path.Combine(Path.GetDirectoryName(bd.Chemin)!, "cle-notifications.txt");
        _cle = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        if (File.Exists(fichier)) _cle.ImportPkcs8PrivateKey(Convert.FromBase64String(File.ReadAllText(fichier).Trim()), out _);
        else
        {
            File.WriteAllText(fichier, Convert.ToBase64String(_cle.ExportPkcs8PrivateKey()));
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(fichier, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        ClePublique = Push.Base64Url(Push.ClePublique(_cle.ExportParameters(false)));
    }

    public static bool AdresseAcceptee(string endpoint) =>
        Uri.TryCreate(endpoint, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort
        && ServicesConnus.Any(s => u.Host == s || u.Host.EndsWith("." + s, StringComparison.OrdinalIgnoreCase));

    public void Abonner(long adminId, AbonnementPush a)
    {
        if (!AdresseAcceptee(a.Endpoint)) throw new ErreurMetier("Ce navigateur utilise un service de notifications inconnu.");
        if (Push.DepuisBase64Url(a.P256dh).Length != 65 || Push.DepuisBase64Url(a.Auth).Length != 16)
            throw new ErreurMetier("L'abonnement envoyé par le navigateur n'est pas valide.");
        _bd.Executer("""
            INSERT INTO abonnement_push (endpoint, p256dh, auth, admin_id) VALUES ($e, $p, $a, $i)
            ON CONFLICT (endpoint) DO UPDATE SET p256dh = excluded.p256dh, auth = excluded.auth, admin_id = excluded.admin_id
            """, ("$e", a.Endpoint), ("$p", a.P256dh), ("$a", a.Auth), ("$i", adminId));
    }

    public void Desabonner(string endpoint) => _bd.Executer("DELETE FROM abonnement_push WHERE endpoint = $e", ("$e", endpoint));

    /// <summary>Envoie à tous les administrateurs actifs abonnés, sauf à l'auteur de la modification.</summary>
    public void Envoyer(string titre, string texte, long saufAdmin = -1)
    {
        var abonnes = _bd.Lire("""
            SELECT a.endpoint, a.p256dh, a.auth FROM abonnement_push a JOIN administrateur d ON d.id = a.admin_id
            WHERE d.actif = 1 AND d.id <> $s
            """, l => new AbonnementPush(l.GetString(0), l.GetString(1), l.GetString(2)), ("$s", saufAdmin));
        if (abonnes.Count == 0) return;
        var message = JsonSerializer.SerializeToUtf8Bytes(new { titre, texte = texte.Length > 500 ? texte[..500] + "…" : texte });
        _ = Task.Run(async () =>
        {
            foreach (var a in abonnes) await EnvoyerA(a, message);
        });
    }

    /// <summary>Alerte réservée aux présidents (problème sur le serveur).</summary>
    public void EnvoyerAuxPresidents(string titre, string texte)
    {
        var abonnes = _bd.Lire("""
            SELECT a.endpoint, a.p256dh, a.auth FROM abonnement_push a JOIN administrateur d ON d.id = a.admin_id
            WHERE d.actif = 1 AND d.role = 0
            """, l => new AbonnementPush(l.GetString(0), l.GetString(1), l.GetString(2)));
        var message = JsonSerializer.SerializeToUtf8Bytes(new { titre, texte });
        _ = Task.Run(async () =>
        {
            foreach (var a in abonnes) await EnvoyerA(a, message);
        });
    }

    private async Task EnvoyerA(AbonnementPush a, byte[] message)
    {
        try
        {
            using var requete = new HttpRequestMessage(HttpMethod.Post, a.Endpoint)
            {
                Content = new ByteArrayContent(Push.Chiffrer(message, Push.DepuisBase64Url(a.P256dh), Push.DepuisBase64Url(a.Auth)))
            };
            requete.Content.Headers.ContentType = new("application/octet-stream");
            requete.Content.Headers.ContentEncoding.Add("aes128gcm");
            requete.Headers.TryAddWithoutValidation("Authorization", Push.Autorisation(_cle, a.Endpoint, _sujet, DateTimeOffset.UtcNow));
            requete.Headers.Add("TTL", "86400");
            requete.Headers.Add("Urgency", "normal");
            using var reponse = await _http.SendAsync(requete);
            // 404 ou 410 : l'appareil s'est désabonné, ou le navigateur a été réinstallé.
            if (reponse.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone) Desabonner(a.Endpoint);
            else if (!reponse.IsSuccessStatusCode)
                _journal.LogWarning("Notification refusée par {Hote} : {Code}", new Uri(a.Endpoint).Host, (int)reponse.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or CryptographicException or FormatException)
        {
            _journal.LogWarning("Notification non envoyée à {Hote} : {Erreur}", new Uri(a.Endpoint).Host, e.Message);
        }
    }

    /// <summary>Rappel la veille (18 h) et le matin (7 h) de la réunion, une seule fois chacun.</summary>
    public void RappelerReunion(Func<DateTime> maintenant)
    {
        var s = Services.SurPlace(_bd, new Administrateur(0, "", "", Role.Secretaire, true), maintenant);
        var prochaine = s.Reunions.LireProchaine();
        var heure = maintenant();
        var jours = prochaine.Date.DayNumber - DateOnly.FromDateTime(heure).DayNumber;
        var moment = jours == 1 && heure.Hour >= 18 ? "veille" : jours == 0 && heure.Hour is >= 7 and < 10 ? "jour" : null;
        if (moment is null) return;
        var cle = $"{Calendrier.DateCourte(prochaine.Date)}:{moment}";
        if (_bd.Nombre("SELECT COUNT(*) FROM parametre WHERE cle = 'rappel_push' AND valeur = $v", ("$v", cle)) > 0) return;
        _bd.Executer("INSERT INTO parametre (cle, valeur) VALUES ('rappel_push', $v) ON CONFLICT (cle) DO UPDATE SET valeur = excluded.valeur", ("$v", cle));
        var p = s.Admins.LireParametres();
        Envoyer(p.NomGroupe, $"Réunion {(moment == "veille" ? "demain" : "aujourd'hui")}, {Calendrier.DateLongue(prochaine.Date)}, de 8 h 30 à 10 h."
            + (prochaine.Lieu == "" ? "" : $" Lieu : {prochaine.Lieu}.") + (moment == "veille" ? " Le rapport du trésorier est prêt sur l'accueil." : ""));
    }
}

sealed record AbonnementPush(string Endpoint, string P256dh, string Auth);
