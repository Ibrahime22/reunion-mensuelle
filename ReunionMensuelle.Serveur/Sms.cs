using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ReunionMensuelle.Core;

/// <summary>
/// Envoi de SMS pour les membres sans WhatsApp. Réglages :
///   SMS_FOURNISSEUR = orange : ORANGE_CLIENT_ID, ORANGE_CLIENT_SECRET, ORANGE_EXPEDITEUR (ex. +224620000000), ORANGE_NOM (facultatif)
///   SMS_FOURNISSEUR = twilio : TWILIO_SID, TWILIO_JETON, TWILIO_NUMERO
/// Sans réglage, le site ouvre l'application Messages de l'appareil avec les numéros et le texte.
/// </summary>
sealed class Sms(IConfiguration config, ILogger journal)
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(30) };
    private string? Lire(string nom) => string.IsNullOrWhiteSpace(config[nom]) ? null : config[nom]!.Trim();

    public string? Fournisseur => Lire("SMS_FOURNISSEUR")?.ToLowerInvariant() switch
    {
        "orange" when Lire("ORANGE_CLIENT_ID") is not null && Lire("ORANGE_CLIENT_SECRET") is not null && Lire("ORANGE_EXPEDITEUR") is not null => "Orange",
        "twilio" when Lire("TWILIO_SID") is not null && Lire("TWILIO_JETON") is not null && Lire("TWILIO_NUMERO") is not null => "Twilio",
        _ => null
    };

    /// <summary>Envoie le texte à chaque numéro (format international +224…). Renvoie les numéros en échec.</summary>
    public async Task<List<string>> Envoyer(IReadOnlyList<string> numeros, string texte)
    {
        var echecs = new List<string>();
        var jeton = Fournisseur == "Orange" ? await JetonOrange() : null;
        foreach (var numero in numeros)
        {
            try
            {
                using var reponse = Fournisseur == "Orange" ? await Orange(jeton!, numero, texte) : await Twilio(numero, texte);
                if (!reponse.IsSuccessStatusCode)
                {
                    journal.LogWarning("SMS refusé pour un numéro : {Code} {Texte}", (int)reponse.StatusCode, await reponse.Content.ReadAsStringAsync());
                    echecs.Add(numero);
                }
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                journal.LogWarning("SMS non envoyé : {Erreur}", e.Message);
                echecs.Add(numero);
            }
        }
        return echecs;
    }

    private async Task<string> JetonOrange()
    {
        using var requete = new HttpRequestMessage(HttpMethod.Post, "https://api.orange.com/oauth/v3/token")
        {
            Content = new FormUrlEncodedContent([new("grant_type", "client_credentials")])
        };
        requete.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{Lire("ORANGE_CLIENT_ID")}:{Lire("ORANGE_CLIENT_SECRET")}")));
        using var reponse = await _http.SendAsync(requete);
        if (!reponse.IsSuccessStatusCode) throw new ErreurMetier($"Orange a refusé la connexion ({(int)reponse.StatusCode}). Vérifiez ORANGE_CLIENT_ID et ORANGE_CLIENT_SECRET.");
        using var json = JsonDocument.Parse(await reponse.Content.ReadAsStringAsync());
        return json.RootElement.GetProperty("access_token").GetString()!;
    }

    private Task<HttpResponseMessage> Orange(string jeton, string numero, string texte)
    {
        var expediteur = "tel:" + Lire("ORANGE_EXPEDITEUR");
        var corps = new Dictionary<string, object>
        {
            ["address"] = "tel:" + numero, ["senderAddress"] = expediteur,
            ["outboundSMSTextMessage"] = new { message = texte }
        };
        if (Lire("ORANGE_NOM") is { } nom) corps["senderName"] = nom;
        var requete = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.orange.com/smsmessaging/v1/outbound/{Uri.EscapeDataString(expediteur)}/requests")
        {
            Content = JsonContent.Create(new { outboundSMSMessageRequest = corps })
        };
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        return _http.SendAsync(requete);
    }

    private Task<HttpResponseMessage> Twilio(string numero, string texte)
    {
        var sid = Lire("TWILIO_SID")!;
        var requete = new HttpRequestMessage(HttpMethod.Post, $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(sid)}/Messages.json")
        {
            Content = new FormUrlEncodedContent([new("To", numero), new("From", Lire("TWILIO_NUMERO")!), new("Body", texte)])
        };
        requete.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{sid}:{Lire("TWILIO_JETON")}")));
        return _http.SendAsync(requete);
    }
}

sealed record EnvoiSms(long[] Membres, string Texte);
