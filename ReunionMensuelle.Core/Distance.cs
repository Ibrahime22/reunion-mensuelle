using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Reflection;
using System.Text.Json;

namespace ReunionMensuelle.Core;

/// <summary>
/// Format d'échange entre le logiciel et le serveur : POST /api/{interface}/{méthode}, avec la liste
/// des arguments en JSON. Une erreur à montrer à l'utilisateur revient avec le code 422.
/// </summary>
public static class Protocole
{
    /// <summary>À augmenter quand une interface change, pour refuser les logiciels trop anciens.</summary>
    public const string Version = "9";
    public const string EnTeteVersion = "X-Reunion-Version";
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { IgnoreReadOnlyProperties = true };

    public static MethodInfo? Trouver(string contrat, string methode) =>
        Services.Interfaces.Append(typeof(IConnexion)).FirstOrDefault(i => i.Name == contrat)?.GetMethod(methode);
}

public sealed record ErreurDistante(string Message, bool CodeRequis = false);

/// <summary>Client du serveur. « occupe » est appelé avec true au début d'un échange et false à la fin.</summary>
public sealed class ServeurDistant : IDisposable
{
    private readonly HttpClient _http;
    private readonly Action<bool> _occupe;

    public ServeurDistant(string adresse, Action<bool>? occupe = null)
    {
        _occupe = occupe ?? (_ => { });
        _http = new HttpClient { BaseAddress = Adresse(adresse), Timeout = TimeSpan.FromSeconds(40) };
        _http.DefaultRequestHeaders.Add(Protocole.EnTeteVersion, Protocole.Version);
        Connexion = Creer<IConnexion>();
    }

    public IConnexion Connexion { get; }

    /// <summary>Refuse http:// en clair, sauf sur cet ordinateur : les mots de passe passeraient en clair.</summary>
    public static Uri Adresse(string texte)
    {
        texte = texte.Trim().TrimEnd('/');
        if (!texte.Contains("://", StringComparison.Ordinal)) texte = "https://" + texte;
        if (!Uri.TryCreate(texte + "/", UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https"))
            throw new ErreurMetier("L'adresse du serveur n'est pas valide. Exemple : https://reunion.exemple.com");
        if (uri.Scheme == "http" && !uri.IsLoopback)
            throw new ErreurMetier("L'adresse du serveur doit commencer par https:// pour protéger les mots de passe.");
        return uri;
    }

    public Services Ouvrir(Session session)
    {
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.Jeton);
        // Le serveur et les réunions sont à l'heure de Guinée (UTC).
        return new Services(Creer<IMembreService>(), Creer<IReunionService>(), Creer<ICotisationService>(),
            Creer<ICaisseService>(), Creer<IAdminService>(), session.Admin, () => DateTime.UtcNow) { AdresseSite = _http.BaseAddress!.ToString() };
    }

    public void Fermer()
    {
        try
        {
            Envoyer("deconnexion", null, null);
        }
        catch (ErreurMetier)
        {
            // La session expirera d'elle-même.
        }
        _http.DefaultRequestHeaders.Authorization = null;
    }

    private T Creer<T>() where T : class
    {
        var mandataire = DispatchProxy.Create<T, Mandataire>();
        ((Mandataire)(object)mandataire).Serveur = this;
        return mandataire;
    }

    private object? Envoyer(string chemin, object?[]? arguments, Type? retour)
    {
        _occupe(true);
        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, "api/" + chemin)
            {
                Content = JsonContent.Create(arguments ?? [], options: Protocole.Json)
            };
            using var reponse = _http.Send(message);
            using var flux = reponse.Content.ReadAsStream();
            if (reponse.StatusCode == HttpStatusCode.Unauthorized) throw new ErreurSession();
            if (reponse.StatusCode == HttpStatusCode.UpgradeRequired)
                throw new ErreurMetier("Cette version du logiciel ne correspond pas à celle du serveur. Installez la dernière version.");
            if (reponse.StatusCode == HttpStatusCode.UnprocessableEntity)
            {
                var erreur = JsonSerializer.Deserialize<ErreurDistante>(flux, Protocole.Json)!;
                throw erreur.CodeRequis ? new ErreurCodeRequis() : new ErreurMetier(erreur.Message);
            }
            if (!reponse.IsSuccessStatusCode)
                throw new ErreurMetier($"Le serveur a répondu par une erreur ({(int)reponse.StatusCode}). Réessayez plus tard.");
            return retour is null || retour == typeof(void) ? null : JsonSerializer.Deserialize(flux, retour, Protocole.Json);
        }
        catch (HttpRequestException)
        {
            throw new ErreurMetier("Le serveur est injoignable. Vérifiez la connexion Internet et l'adresse du serveur.");
        }
        catch (Exception e) when (e is TaskCanceledException or IOException or JsonException)
        {
            throw new ErreurMetier("Le serveur n'a pas répondu correctement. Cliquez sur Actualiser et vérifiez si votre action est enregistrée avant de la refaire.");
        }
        finally
        {
            _occupe(false);
        }
    }

    public void Dispose() => _http.Dispose();

    /// <summary>Transforme chaque appel d'interface en requête au serveur.</summary>
    public class Mandataire : DispatchProxy
    {
        internal ServeurDistant Serveur { get; set; } = null!;

        protected override object? Invoke(MethodInfo? methode, object?[]? arguments) =>
            Serveur.Envoyer($"{methode!.DeclaringType!.Name}/{methode.Name}", arguments, methode.ReturnType);
    }
}
