using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ReunionMensuelle.Core;

/// <summary>
/// Copie chiffrée de la base, chaque nuit, hors du serveur : vers un stockage compatible S3 (Backblaze B2,
/// Cloudflare R2, Wasabi, AWS…) et/ou un dossier monté (disque externe, partage réseau).
/// Réglages : SAUVEGARDE_PHRASE (obligatoire), SAUVEGARDE_DOSSIER, SAUVEGARDE_S3_URL, SAUVEGARDE_S3_SEAU,
/// SAUVEGARDE_S3_REGION, SAUVEGARDE_S3_CLE, SAUVEGARDE_S3_SECRET.
/// </summary>
sealed class SauvegardeExterne
{
    private readonly BaseDeDonnees _bd;
    private readonly ILogger _journal;
    private readonly string? _phrase, _dossier, _s3Url, _seau, _region, _cle, _secret;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(5) };

    public SauvegardeExterne(BaseDeDonnees bd, IConfiguration config, ILogger journal)
    {
        (_bd, _journal) = (bd, journal);
        string? Lire(string nom) => string.IsNullOrWhiteSpace(config[nom]) ? null : config[nom]!.Trim();
        (_phrase, _dossier) = (Lire("SAUVEGARDE_PHRASE"), Lire("SAUVEGARDE_DOSSIER"));
        (_s3Url, _seau, _region, _cle, _secret) = (Lire("SAUVEGARDE_S3_URL")?.TrimEnd('/'), Lire("SAUVEGARDE_S3_SEAU"),
            Lire("SAUVEGARDE_S3_REGION") ?? "us-east-1", Lire("SAUVEGARDE_S3_CLE"), Lire("SAUVEGARDE_S3_SECRET"));
        bd.PhraseSauvegarde = _phrase;
    }

    private bool S3 => _s3Url is not null && _seau is not null && _cle is not null && _secret is not null;

    public bool Configuree => _phrase is not null && (S3 || _dossier is not null);

    public string Destinations => string.Join(" et ", new[]
    {
        S3 ? $"le stockage {new Uri(_s3Url!).Host}" : null, _dossier is not null ? "le dossier de sauvegarde externe" : null
    }.Where(d => d is not null));

    public EtatSauvegarde LireEtat()
    {
        var texte = _bd.Lire("SELECT valeur FROM parametre WHERE cle = 'sauvegarde_externe'", l => l.GetString(0)).FirstOrDefault();
        var dernier = texte is null ? null : JsonSerializer.Deserialize<DerniereCopie>(texte);
        return new EtatSauvegarde(Configuree, Configuree ? Destinations : "", dernier?.Quand, dernier?.Reussie ?? false, dernier?.Message ?? "");
    }

    /// <summary>Une fois par nuit, entre 2 h et 5 h (heure de Guinée).</summary>
    public async Task ParNuit(DateTime maintenant)
    {
        if (!Configuree || maintenant.Hour is < 2 or >= 5) return;
        if (LireEtat() is { Reussie: true, Quand: { } q } && q.Date == maintenant.Date) return;
        await Envoyer(maintenant);
    }

    public async Task<EtatSauvegarde> Envoyer(DateTime maintenant)
    {
        if (!Configuree)
            throw new ErreurMetier("La copie hors du serveur n'est pas réglée : il faut SAUVEGARDE_PHRASE et un stockage S3 ou SAUVEGARDE_DOSSIER.");
        var nom = $"thierno-samba-{maintenant:yyyy-MM-dd-HHmm}.db.chiffre";
        string message;
        var reussie = true;
        try
        {
            var donnees = Coffre.Chiffrer(_bd.Copier(), _phrase!);
            var faits = new List<string>();
            if (_dossier is not null)
            {
                Directory.CreateDirectory(_dossier);
                await File.WriteAllBytesAsync(Path.Combine(_dossier, nom + ".tmp"), donnees);
                File.Move(Path.Combine(_dossier, nom + ".tmp"), Path.Combine(_dossier, nom), overwrite: true);
                // Le dossier garde 90 copies ; un stockage S3 se règle avec une règle de cycle de vie.
                foreach (var ancien in Directory.GetFiles(_dossier, "thierno-samba-*.db.chiffre").Order().SkipLast(90)) File.Delete(ancien);
                faits.Add("dossier externe");
            }
            if (S3)
            {
                await EnvoyerS3(nom, donnees, DateTime.UtcNow);
                faits.Add(new Uri(_s3Url!).Host);
            }
            message = $"Copie {nom} ({donnees.Length / 1024} Ko) envoyée : {string.Join(", ", faits)}.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or HttpRequestException or TaskCanceledException or ErreurMetier)
        {
            (reussie, message) = (false, $"Échec de la copie : {e.Message}");
            _journal.LogError(e, "La copie hors du serveur a échoué.");
        }
        _bd.Executer("INSERT INTO parametre (cle, valeur) VALUES ('sauvegarde_externe', $v) ON CONFLICT (cle) DO UPDATE SET valeur = excluded.valeur",
            ("$v", JsonSerializer.Serialize(new DerniereCopie(maintenant, reussie, message))));
        return LireEtat();
    }

    private async Task EnvoyerS3(string nom, byte[] donnees, DateTime utc)
    {
        var uri = new Uri($"{_s3Url}/{Uri.EscapeDataString(_seau!)}/sauvegardes/{Uri.EscapeDataString(nom)}");
        using var requete = new HttpRequestMessage(HttpMethod.Put, uri) { Content = new ByteArrayContent(donnees) };
        foreach (var (cle, valeur) in SignatureS3("PUT", uri, donnees, utc, _region!, _cle!, _secret!))
            requete.Headers.TryAddWithoutValidation(cle, valeur);
        using var reponse = await _http.SendAsync(requete);
        if (!reponse.IsSuccessStatusCode)
            throw new HttpRequestException($"le stockage a répondu {(int)reponse.StatusCode} {(await reponse.Content.ReadAsStringAsync()).Split('\n')[0]}");
    }

    /// <summary>En-têtes signés « AWS Signature Version 4 » pour une requête sans paramètres d'URL.</summary>
    public static List<(string, string)> SignatureS3(string methode, Uri uri, byte[] corps, DateTime utc, string region, string cle, string secret)
    {
        static string Hex(byte[] o) => Convert.ToHexString(o).ToLowerInvariant();
        static byte[] Hmac(byte[] k, string t) => HMACSHA256.HashData(k, Encoding.UTF8.GetBytes(t));
        var (date, jour) = (utc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture), utc.ToString("yyyyMMdd", CultureInfo.InvariantCulture));
        var empreinteCorps = Hex(SHA256.HashData(corps));
        var hote = uri.IsDefaultPort ? uri.Host : $"{uri.Host}:{uri.Port}";
        var canonique = $"{methode}\n{uri.AbsolutePath}\n\nhost:{hote}\nx-amz-content-sha256:{empreinteCorps}\nx-amz-date:{date}\n\nhost;x-amz-content-sha256;x-amz-date\n{empreinteCorps}";
        var portee = $"{jour}/{region}/s3/aws4_request";
        var aSigner = $"AWS4-HMAC-SHA256\n{date}\n{portee}\n{Hex(SHA256.HashData(Encoding.UTF8.GetBytes(canonique)))}";
        var k = Hmac(Hmac(Hmac(Hmac(Encoding.UTF8.GetBytes("AWS4" + secret), jour), region), "s3"), "aws4_request");
        return
        [
            ("x-amz-date", date), ("x-amz-content-sha256", empreinteCorps),
            ("Authorization", $"AWS4-HMAC-SHA256 Credential={cle}/{portee}, SignedHeaders=host;x-amz-content-sha256;x-amz-date, Signature={Hex(Hmac(k, aSigner))}")
        ];
    }

    private sealed record DerniereCopie(DateTime Quand, bool Reussie, string Message);
}

sealed record EtatSauvegarde(bool Configuree, string Destinations, DateTime? Quand, bool Reussie, string Message);
