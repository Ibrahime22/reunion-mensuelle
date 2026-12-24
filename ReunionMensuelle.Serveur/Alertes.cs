using System.Globalization;
using System.Net;
using System.Net.Mail;
using ReunionMensuelle.Core;

/// <summary>
/// Prévient le président quand quelque chose ne va pas sur le serveur : copie de nuit en échec, copie trop ancienne,
/// sauvegarde quotidienne en échec, redémarrage. Par notification (téléphones du président) et, si c'est réglé, par courriel :
///   ALERTE_COURRIEL       adresse du président
///   SMTP_HOTE, SMTP_PORT (587), SMTP_UTILISATEUR, SMTP_MOT_DE_PASSE, SMTP_EXPEDITEUR
/// </summary>
sealed class Alertes
{
    private readonly BaseDeDonnees _bd;
    private readonly Notifications _notifications;
    private readonly ILogger _journal;
    private readonly string? _destinataire, _hote, _utilisateur, _motDePasse, _expediteur;
    private readonly int _port;
    public DateTime Demarrage { get; } = DateTime.UtcNow;

    public Alertes(BaseDeDonnees bd, IConfiguration config, Notifications notifications, ILogger journal)
    {
        (_bd, _notifications, _journal) = (bd, notifications, journal);
        static string? Valeur(IConfiguration c, string cle) => string.IsNullOrWhiteSpace(c[cle]) ? null : c[cle]!.Trim();
        _destinataire = Valeur(config, "ALERTE_COURRIEL");
        _hote = Valeur(config, "SMTP_HOTE");
        _port = int.TryParse(config["SMTP_PORT"], out var p) ? p : 587;
        _utilisateur = Valeur(config, "SMTP_UTILISATEUR");
        _motDePasse = Valeur(config, "SMTP_MOT_DE_PASSE");
        _expediteur = Valeur(config, "SMTP_EXPEDITEUR") ?? _utilisateur;
    }

    public bool Courriel => _destinataire is not null && _hote is not null && _expediteur is not null;

    /// <summary>Envoie l'alerte, au plus une fois par jour pour une même clé (évite d'inonder le téléphone).</summary>
    public void Prevenir(string cle, string titre, string texte, DateTime maintenant)
    {
        var jour = $"{maintenant:yyyy-MM-dd}";
        lock (_bd.Verrou)
        {
            if (_bd.Nombre("SELECT COUNT(*) FROM parametre WHERE cle = $c AND valeur = $j", ("$c", "alerte:" + cle), ("$j", jour)) > 0) return;
            _bd.Executer("INSERT INTO parametre (cle, valeur) VALUES ($c, $j) ON CONFLICT (cle) DO UPDATE SET valeur = excluded.valeur", ("$c", "alerte:" + cle), ("$j", jour));
            _bd.Executer("INSERT INTO parametre (cle, valeur) VALUES ('derniere_alerte', $v) ON CONFLICT (cle) DO UPDATE SET valeur = excluded.valeur",
                ("$v", $"{maintenant.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)} : {titre}"));
        }
        _journal.LogWarning("Alerte au président : {Titre}. {Texte}", titre, texte);
        _notifications.EnvoyerAuxPresidents(titre, texte);
        if (Courriel) _ = Task.Run(() => EnvoyerCourriel(titre, texte));
    }

    public string DerniereAlerte => _bd.Lire("SELECT valeur FROM parametre WHERE cle = 'derniere_alerte'", l => l.GetString(0)).FirstOrDefault() ?? "";

    private void EnvoyerCourriel(string titre, string texte)
    {
        try
        {
            using var client = new SmtpClient(_hote!, _port) { EnableSsl = true, DeliveryMethod = SmtpDeliveryMethod.Network, Timeout = 20_000 };
            if (_utilisateur is not null) client.Credentials = new NetworkCredential(_utilisateur, _motDePasse);
            using var message = new MailMessage(_expediteur!, _destinataire!, $"[Réunion] {titre}", texte + "\n\n— Serveur de la réunion mensuelle");
            client.Send(message);
        }
        catch (Exception e) when (e is SmtpException or InvalidOperationException or FormatException)
        {
            _journal.LogError(e, "Le courriel d'alerte n'a pas pu partir.");
        }
    }

    /// <summary>Contrôle de chaque heure : la dernière copie hors du serveur doit dater de moins de 36 heures.</summary>
    public void Verifier(EtatSauvegarde copie, DateTime maintenant)
    {
        if (!copie.Configuree) return;
        if (copie.Quand is { } q && !copie.Reussie)
            Prevenir("copie", "La copie de nuit a échoué", $"{copie.Message} Les données sont toujours sur le serveur ; vérifiez le stockage puis faites une copie dans Paramètres.", maintenant);
        else if (copie.Quand is not { } d || maintenant - d > TimeSpan.FromHours(36))
            Prevenir("copie-ancienne", "Pas de copie récente hors du serveur",
                copie.Quand is { } x ? $"La dernière copie hors du serveur date du {x:yyyy-MM-dd HH:mm}." : "Aucune copie hors du serveur n'a encore été faite.", maintenant);
    }
}
