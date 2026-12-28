using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using ReunionMensuelle.Core;

// Serveur de la réunion mensuelle. Réglages (variables d'environnement) :
//   BaseDeDonnees      chemin du fichier de données (défaut : donnees/reunion.db)
//   CodeInstallation   code demandé pour créer le premier compte (sinon, généré et affiché au démarrage)
//   ASPNETCORE_URLS    adresse d'écoute, par exemple http://0.0.0.0:8080
//   DOMAINE            nom de domaine du site (sert aussi d'identité aux notifications)
//   SAUVEGARDE_*       copie chiffrée chaque nuit hors du serveur (voir SauvegardeExterne.cs)
//   SMS_FOURNISSEUR... envoi de SMS (voir Sms.cs)
// Placez-le toujours derrière un serveur HTTPS (voir docker-compose.yml).

var constructeur = WebApplication.CreateBuilder(args);
constructeur.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 100 * 1024 * 1024); // restauration
constructeur.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    // Le serveur n'est joignable que par le mandataire HTTPS du même réseau Docker.
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});
constructeur.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("connexion", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
    // Pages des membres : beaucoup de téléphones peuvent partager la même adresse (réseau mobile, partage de connexion).
    o.AddPolicy("membres", c => RateLimitPartition.GetFixedWindowLimiter(
        c.Connection.RemoteIpAddress?.ToString() ?? "", _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1) }));
});

var bd = new BaseDeDonnees(constructeur.Configuration["BaseDeDonnees"] ?? Path.Combine("donnees", "reunion.db"));

if (args is ["dechiffrer", var source, var cible])
{
    // Secours : ouvrir une copie chiffrée sans serveur en marche (la phrase secrète est lue dans SAUVEGARDE_PHRASE).
    var phrase = constructeur.Configuration["SAUVEGARDE_PHRASE"] ?? throw new InvalidOperationException("Réglez SAUVEGARDE_PHRASE.");
    File.WriteAllBytes(cible, Coffre.Dechiffrer(File.ReadAllBytes(source), phrase));
    Console.WriteLine($"Base déchiffrée : {cible}");
    return;
}

if (args is ["copie-externe"])
{
    // Utilisé par regler-copie.sh : envoie une copie chiffrée tout de suite et dit si elle est arrivée.
    using var fabrique = LoggerFactory.Create(_ => { });
    try
    {
        var etat = await new SauvegardeExterne(bd, constructeur.Configuration, fabrique.CreateLogger("copie")).Envoyer(DateTime.UtcNow);
        Console.WriteLine(etat.Message);
        Environment.ExitCode = etat.Reussie ? 0 : 1;
    }
    catch (ErreurMetier e)
    {
        Console.WriteLine(e.Message);
        Environment.ExitCode = 1;
    }
    return;
}

if (args is ["sauvegarder", var fichier])
{
    // Utilisé par mettre-a-jour.sh avant chaque mise à jour.
    File.WriteAllBytes(fichier, bd.Copier());
    Console.WriteLine($"Sauvegarde écrite : {fichier}");
    return;
}

if (args is ["depanner", var identifiant])
{
    Console.WriteLine($"Mot de passe provisoire de {identifiant} : {Comptes.Depanner(bd, identifiant)}");
    Console.WriteLine("Changez-le dès la prochaine connexion (écran Paramètres).");
    return;
}

Func<DateTime> maintenant = () => DateTime.UtcNow; // heure de Guinée
// Site d'essai : copie séparée avec des membres fictifs, où la réunion a lieu aujourd'hui (variable ESSAI=1).
Essai.Actif = constructeur.Configuration["ESSAI"] is "1" or "true" or "oui";
Essai.Preparer(bd, maintenant);
var code = constructeur.Configuration["CodeInstallation"];
var codeGenere = string.IsNullOrWhiteSpace(code);
if (codeGenere) code = Convert.ToHexString(RandomNumberGenerator.GetBytes(6));
var connexion = new ConnexionSurPlace(bd, maintenant, code!.Trim());

// Le site a aussi besoin des valeurs calculées (reste, statut, somme totale) ; le logiciel WPF les recalcule.
var jsonWeb = new JsonSerializerOptions(JsonSerializerDefaults.Web);

var app = constructeur.Build();
var domaine = constructeur.Configuration["DOMAINE"];
var notifications = new Notifications(bd, string.IsNullOrWhiteSpace(domaine) ? "mailto:reunion@example.org" : $"https://{domaine.Trim()}", app.Logger);
var sauvegardeExterne = new SauvegardeExterne(bd, constructeur.Configuration, app.Logger);
var sms = new Sms(constructeur.Configuration, app.Logger);
var alertes = new Alertes(bd, constructeur.Configuration, notifications, app.Logger);
var version = typeof(Alertes).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "";
// Chaque appareil connecté garde un flux ouvert (/api/evenements) ; il reçoit un message à chaque modification.
var abonnes = new ConcurrentDictionary<Guid, Channel<string>>();
app.UseForwardedHeaders();
app.UseRateLimiter();

app.Use(async (http, suite) =>
{
    var h = http.Response.Headers;
    h.ContentSecurityPolicy = "default-src 'self'; img-src 'self' data:; frame-ancestors 'none'; base-uri 'none'; form-action 'self'";
    h.XContentTypeOptions = "nosniff";
    h["Referrer-Policy"] = "no-referrer";
    // Données toujours fraîches, et nouvelle version du site visible dès la mise à jour du serveur.
    h.CacheControl = http.Request.Path.StartsWithSegments("/api") || http.Request.Path.StartsWithSegments("/documents") ? "no-store" : "no-cache";
    await suite();
});
app.UseDefaultFiles();
app.UseStaticFiles();

// Nom du groupe, affiché sur la page de connexion avant toute session.
app.MapGet("/api/groupe", () => Results.Json(new { nomGroupe = Services.SurPlace(bd, new Administrateur(0, "", "", Role.Secretaire, true), maintenant).Admins.LireParametres().NomGroupe, essai = Essai.Actif }, jsonWeb));

// Contrôle de santé (mise à jour, surveillance) : répond seulement si la base est lisible.
app.MapGet("/etat", () =>
{
    try
    {
        lock (bd.Verrou) bd.Nombre("SELECT COUNT(*) FROM administrateur");
        return Results.Text($"Serveur de la réunion mensuelle : en marche (version {version}).");
    }
    catch (Exception e)
    {
        app.Logger.LogError(e, "Base illisible.");
        return Results.Text("Base de données illisible.", statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

// ---------- Site web ----------

app.MapGet("/api/moi", (HttpContext http) => connexion.Retrouver(Jeton(http)) is { } admin ? Results.Json(admin, jsonWeb) : Results.Unauthorized());

app.MapGet("/documents/proces-verbal/{id:long}", (long id, string? langue, HttpContext http) => Document(http, "application/pdf", s =>
{
    var annees = Enumerable.Range(Calendrier.PremiereAnnee, s.Aujourdhui.Year + 3 - Calendrier.PremiereAnnee);
    var reunion = annees.SelectMany(a => s.Reunions.ListerAnnee(a)).FirstOrDefault(r => r.Id == id) ?? throw new ErreurMetier("Cette réunion n'existe plus.");
    return DocumentsReunion.ProcesVerbal(s.Admins.LireParametres(), reunion, s.Reunions.ListerPresences(id), s.Reunions.ListerPoints(id), s.Reunions.ListerVotes(id), langue ?? "fr");
}));

app.MapGet("/documents/recu/{membreId:long}", (long membreId, string versements, string? langue, HttpContext http) => Document(http, "application/pdf", s =>
{
    var ids = versements.Split(',').Select(v => long.TryParse(v, out var n) ? n : 0).ToHashSet();
    var choisis = s.Cotisations.ListerVersements(membreId).Where(v => ids.Contains(v.Id) && !v.Annule).OrderBy(v => v.Id).ToList();
    if (choisis.Count == 0) throw new ErreurMetier("Ce versement n'existe plus ou il est annulé.");
    var membre = s.Membres.Lister(true).First(m => m.Id == membreId);
    return DocumentsReunion.Recu(s.Admins.LireParametres(), membre, choisis, langue ?? membre.Langue, DocumentsReunion.DatesReunions(s));
}));

app.MapGet("/documents/classeur/{annee:int}", (int annee, string? langue, HttpContext http) => Document(http,
    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", s => DocumentsReunion.ClasseurAnnee(s, annee, langue ?? "fr")));

app.MapGet("/documents/rapport/{annee:int}", (int annee, string? langue, HttpContext http) =>
    Document(http, "application/pdf", s => DocumentsReunion.RapportAnnuel(s, annee, langue ?? "fr")));

app.MapGet("/documents/collecte/{id:long}", (long id, string? langue, HttpContext http) =>
    Document(http, "application/pdf", s => DocumentsReunion.FeuilleCollecte(s, id, langue ?? "fr")));

app.MapGet("/documents/rapport-tresorier", (string? langue, HttpContext http) =>
    Document(http, "application/pdf", s => DocumentsReunion.RapportTresorier(s, langue ?? "fr")));
// Version 6.3 : modèle Excel d'inscription, rapport complet d'une réunion, liste des membres avec leurs présences.
const string typeXlsx = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
app.MapGet("/documents/modele-inscription", (HttpContext http) =>
    Document(http, typeXlsx, s => ModeleInscription.Produire(s.Admins.LireParametres())));
app.MapGet("/documents/rapport-reunion/{id:long}", (long id, string? langue, HttpContext http) =>
    Document(http, "application/pdf", s => DocumentsReunion.RapportReunion(s, id, langue ?? "fr")));
app.MapGet("/documents/liste-membres", (int? annee, string? format, string? langue, HttpContext http) => format == "xlsx"
    ? Document(http, typeXlsx, s => DocumentsReunion.ClasseurMembres(s, annee ?? 0, langue ?? "fr"))
    : Document(http, "application/pdf", s => DocumentsReunion.ListeMembres(s, annee ?? 0, langue ?? "fr")));
app.MapGet("/documents/releve/{id:long}", (long id, int annee, string? langue, HttpContext http) =>
    Document(http, "application/pdf", s => DocumentsReunion.ReleveCotisations(s, id, annee, langue ?? "fr")));

// Page personnelle d'un membre : le code secret est dans le corps de la requête, donc jamais dans les journaux du serveur.
app.MapPost("/api/espace-membre", (LienMembre lien) =>
{
    lock (bd.Verrou)
        return EspaceMembre.Lire(bd, lien.Code, maintenant) is { } page ? Results.Json(page, jsonWeb) : Results.NotFound();
}).RequireRateLimiting("membres");

// Vote d'un membre depuis sa page personnelle.
app.MapPost("/api/vote", (VoteDemande v) => ActionMembre(() => EspaceMembre.Voter(bd, v.Code, v.Vote, v.Choix, maintenant))).RequireRateLimiting("membres");

// Émargement : le membre scanne le code QR affiché dans la salle avec son téléphone.
app.MapPost("/api/emargement", (EmargementDemande e) => ActionMembre(() => EspaceMembre.Emarger(bd, e.Code, e.Jeton, maintenant))).RequireRateLimiting("membres");

// ---------- Comptes des membres et inscription par lien (version 6.1) ----------

// Connexion d'un membre avec son identifiant (D00042) et son mot de passe. Le jeton renvoyé est gardé sur son téléphone.
app.MapPost("/api/membre/connexion", (ConnexionMembre d, HttpContext http) =>
{
    try
    {
        // Le calcul du mot de passe est volontairement lent : il se fait hors du verrou.
        return Results.Json(new { jeton = ComptesMembres.Connecter(bd, d.Identifiant, d.MotDePasse, maintenant, Appareil(http.Request.Headers.UserAgent.ToString())) }, jsonWeb);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}).RequireRateLimiting("connexion");

app.MapPost("/api/membre/deconnexion", (LienMembre d) =>
{
    ComptesMembres.Deconnecter(bd, d.Code);
    return Results.Ok();
});

app.MapPost("/api/membre/mot-de-passe", (MotDePasseMembre d) =>
    ActionMembre(() => ComptesMembres.ChangerMotDePasse(bd, d.Code, d.Actuel, d.Nouveau, maintenant))).RequireRateLimiting("connexion");

app.MapPost("/api/membre/photo", (PhotoMembre d) =>
    ActionMembre(() => ComptesMembres.ChangerPhoto(bd, d.Code, d.Image, maintenant))).RequireRateLimiting("membres");

// Lien d'inscription reçu par WhatsApp ou SMS : nom du groupe et personne invitée.
app.MapPost("/api/invitation", (LienMembre d) =>
{
    lock (bd.Verrou)
        return ComptesMembres.LireInvitation(bd, d.Code, maintenant) is { } i
            ? Results.Json(new { nomGroupe = i.NomGroupe, nom = i.Nom, telephone = i.Telephone }, jsonWeb) : Results.NotFound();
}).RequireRateLimiting("connexion");

// La personne remplit elle-même sa fiche ; le bureau est prévenu pour valider l'inscription.
app.MapPost("/api/inscription", (InscriptionDemande d) =>
{
    try
    {
        string code;
        lock (bd.Verrou)
        {
            code = ComptesMembres.Inscrire(bd, d.Jeton, d.Demande, maintenant);
            Diffuser(0);
        }
        return Results.Json(new { code }, jsonWeb);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}).RequireRateLimiting("connexion");

// ---------- Espace du membre : demandes, documents, appareils, notifications (version 6.2) ----------

app.MapPost("/api/espace-membre/paiement/calcul", (CalculPaiement d) =>
{
    try
    {
        lock (bd.Verrou)
        {
            var (premier, dernier, montant) = DemandesMembres.Calculer(bd, d.Code, d.NombreMois, maintenant);
            var dates = DocumentsReunion.DatesReunions(Services.SurPlace(bd, new Administrateur(0, "", "Page personnelle", Role.Verificateur, true), maintenant));
            return Results.Json(new { premier, dernier, montant, reunionPremier = dates(premier.Year, premier.Month), reunionDernier = dates(dernier.Year, dernier.Month) }, jsonWeb);
        }
    }
    catch (ErreurMetier e) { return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity); }
}).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/paiement", (DeclarationPaiement d) =>
    ActionMembre(() => DemandesMembres.DeclarerPaiement(bd, d.Code, d.NombreMois, d.Operateur, d.Reference, d.Date, maintenant), pousser: true)).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/paiement/annuler", (DocumentDemande d) =>
    ActionMembre(() => { DemandesMembres.AnnulerPaiement(bd, d.Code, d.Id, maintenant); return "Votre déclaration est retirée."; })).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/absence", (AnnonceAbsence d) =>
    ActionMembre(() => DemandesMembres.AnnoncerAbsence(bd, d.Code, d.ReunionId, d.Motif, maintenant), pousser: true)).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/absence/annuler", (AnnonceAbsence d) =>
    ActionMembre(() => { DemandesMembres.AnnulerAbsence(bd, d.Code, d.ReunionId, maintenant); return "Votre annonce d'absence est retirée."; })).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/correction", (DemandeCorrection d) =>
    ActionMembre(() => DemandesMembres.DemanderCorrection(bd, d.Code, d.Coordonnees, maintenant), pousser: true)).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/correction/annuler", (LienMembre d) =>
    ActionMembre(() => { DemandesMembres.AnnulerCorrection(bd, d.Code, maintenant); return "Votre demande est retirée."; })).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/appareils", (LienMembre d) =>
{
    try { lock (bd.Verrou) return Results.Json(DemandesMembres.ListerAppareils(bd, d.Code, maintenant), jsonWeb); }
    catch (ErreurMetier e) { return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity); }
}).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/appareils/deconnecter", (DocumentDemande d) =>
    ActionMembre(() => { DemandesMembres.DeconnecterAppareil(bd, d.Code, d.Id, maintenant); return "Cet appareil est déconnecté."; })).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/appareils/tous", (LienMembre d) =>
    ActionMembre(() => { DemandesMembres.DeconnecterPartout(bd, d.Code, maintenant); return "Tous vos appareils sont déconnectés."; })).RequireRateLimiting("membres");

IResult DocumentMembre(Func<byte[]> produire, string type, string nom)
{
    try
    {
        byte[] contenu;
        lock (bd.Verrou) contenu = produire();
        return Results.File(contenu, type, nom);
    }
    catch (ErreurMetier e) { return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity); }
}
app.MapPost("/api/espace-membre/releve", (DocumentDemande d) =>
    DocumentMembre(() => DemandesMembres.Releve(bd, d.Code, (int)d.Id, maintenant), "application/pdf", $"releve-{d.Id}.pdf")).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/pv", (DocumentDemande d) =>
    DocumentMembre(() => DemandesMembres.ProcesVerbal(bd, d.Code, d.Id, maintenant), "application/pdf", "proces-verbal.pdf")).RequireRateLimiting("membres");
app.MapPost("/api/espace-membre/agenda", (LienMembre d) =>
    DocumentMembre(() => System.Text.Encoding.UTF8.GetBytes(DemandesMembres.Agenda(bd, d.Code, maintenant)), "text/calendar; charset=utf-8", "reunions.ics")).RequireRateLimiting("membres");

// Notifications sur le téléphone du membre : la clé publique, puis l'abonnement lié au membre connecté.
app.MapGet("/api/membre/notifications", () => Results.Json(new { cle = notifications.ClePublique }, jsonWeb));
app.MapPost("/api/membre/notifications/abonner", (AbonnementMembre d) =>
{
    try
    {
        lock (bd.Verrou)
        {
            var id = DemandesMembres.Identifier(bd, d.Code, maintenant);
            if (id == 0) return Results.NotFound();
            notifications.AbonnerMembre(id, new AbonnementPush(d.Endpoint, d.P256dh, d.Auth));
        }
        return Results.Ok();
    }
    catch (ErreurMetier e) { return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity); }
}).RequireRateLimiting("membres");
app.MapPost("/api/membre/notifications/etat", (AbonnementMembre d) =>
{
    lock (bd.Verrou)
    {
        var id = DemandesMembres.Identifier(bd, d.Code, maintenant);
        return Results.Json(new { abonne = id != 0 && notifications.MembreAbonne(id, d.Endpoint) }, jsonWeb);
    }
}).RequireRateLimiting("membres");
app.MapPost("/api/membre/notifications/desabonner", (AbonnementMembre d) =>
{
    lock (bd.Verrou)
        if (DemandesMembres.Identifier(bd, d.Code, maintenant) is var id and not 0 && notifications.MembreAbonne(id, d.Endpoint))
            notifications.Desabonner(d.Endpoint);
    return Results.Ok();
}).RequireRateLimiting("membres");

/// Description courte de l'appareil, pour la liste « Mes appareils » (rien de plus n'est gardé du navigateur).
static string Appareil(string ua)
{
    var systeme = ua.Contains("iPhone") ? "iPhone" : ua.Contains("iPad") ? "iPad" : ua.Contains("Android") ? "Android"
        : ua.Contains("Windows") ? "Windows" : ua.Contains("Mac OS") ? "Mac" : ua.Contains("Linux") ? "Linux" : "";
    var navigateur = ua.Contains("SamsungBrowser") ? "Samsung Internet" : ua.Contains("Edg/") ? "Edge" : ua.Contains("OPR/") ? "Opera"
        : ua.Contains("Firefox/") || ua.Contains("FxiOS") ? "Firefox" : ua.Contains("Chrome/") || ua.Contains("CriOS") ? "Chrome" : ua.Contains("Safari/") ? "Safari" : "";
    return string.Join(", ", new[] { systeme, navigateur }.Where(x => x != ""));
}

// Photos de profil, pour les administrateurs connectés (liste des membres, émargement, inscriptions à valider).
app.MapGet("/photos/membre/{id:long}", (long id, HttpContext http) => Photo(http, s => s.Membres.LirePhoto(id)));
app.MapGet("/photos/inscription/{id:long}", (long id, HttpContext http) => Photo(http, s => s.Membres.LirePhotoInscription(id)));

IResult Photo(HttpContext http, Func<Services, byte[]?> lire)
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    byte[]? image;
    lock (bd.Verrou) image = lire(Services.SurPlace(bd, admin, maintenant));
    if (image is null) return Results.NotFound();
    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
    http.Response.Headers.CacheControl = "private, no-cache";
    // Le navigateur garde la photo et ne la recharge que si elle a changé.
    var etiquette = new Microsoft.Net.Http.Headers.EntityTagHeaderValue($"\"{Convert.ToHexString(SHA256.HashData(image))[..16]}\"");
    return Results.File(image, Photos.Type(image), entityTag: etiquette);
}

IResult ActionMembre(Func<string> action, bool pousser = false)
{
    try
    {
        string message;
        lock (bd.Verrou)
        {
            message = action();
            // Une demande du membre (paiement, absence, correction) prévient aussi le bureau sur ses appareils.
            Diffuser(0, pousser);
        }
        return Results.Json(new { message }, jsonWeb);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}

// ---------- Réservé aux administrateurs, hors du protocole commun ----------

IResult PourAdmin(HttpContext http, Role[] roles, Func<Administrateur, IResult> action)
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    if (admin.Role != Role.President && !roles.Contains(admin.Role))
        return Results.Json(new ErreurDistante("Votre rôle ne permet pas cette action."), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    try
    {
        return action(admin);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}
Role[] tous = [Role.Tresorier, Role.Secretaire, Role.Verificateur];

// Code QR de la réunion du jour : il change toutes les 30 secondes.
app.MapGet("/api/emargement", (HttpContext http) => PourAdmin(http, [Role.Secretaire], _ =>
    Results.Json(new { code = EspaceMembre.CodeEmargement(bd, maintenant), duree = EspaceMembre.DureeCode }, jsonWeb)));

app.MapGet("/api/notifications", (HttpContext http) => PourAdmin(http, tous, _ => Results.Json(new { cle = notifications.ClePublique }, jsonWeb)));
app.MapPost("/api/notifications/abonner", (AbonnementPush a, HttpContext http) => PourAdmin(http, tous, admin =>
{
    notifications.Abonner(admin.Id, a);
    return Results.Ok();
}));
app.MapPost("/api/notifications/desabonner", (AbonnementPush a, HttpContext http) => PourAdmin(http, tous, _ =>
{
    notifications.Desabonner(a.Endpoint);
    return Results.Ok();
}));

app.MapGet("/api/sauvegarde-externe", (HttpContext http) => PourAdmin(http, tous, _ => Results.Json(sauvegardeExterne.LireEtat(), jsonWeb)));
app.MapPost("/api/sauvegarde-externe", async (HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { Role: Role.President }) return Results.Unauthorized();
    try
    {
        return Results.Json(await sauvegardeExterne.Envoyer(maintenant()), jsonWeb);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
});

// État du serveur pour le président : démarrage, version, copies, alertes.
app.MapGet("/api/etat-serveur", (HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { Role: Role.President }) return Results.Unauthorized();
    var copie = sauvegardeExterne.LireEtat();
    return Results.Json(new EtatServeur(alertes.Demarrage, version, copie.Quand, copie.Configuree ? copie.Reussie : null,
        alertes.DerniereAlerte, alertes.Courriel), jsonWeb);
});
app.MapPost("/api/etat-serveur/essai", (HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { Role: Role.President }) return Results.Unauthorized();
    alertes.Prevenir("essai-" + Guid.NewGuid().ToString("N")[..6], "Alerte d'essai", "Les alertes du serveur arrivent bien sur cet appareil.", maintenant());
    return Results.Ok();
});

app.MapGet("/api/sms", (HttpContext http) => PourAdmin(http, tous, _ => Results.Json(new { fournisseur = sms.Fournisseur }, jsonWeb)));
app.MapPost("/api/sms", async (EnvoiSms envoi, HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    IResult Erreur(string m) => Results.Json(new ErreurDistante(m), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    if (sms.Fournisseur is null) return Erreur("Aucun service SMS n'est réglé sur le serveur.");
    var texte = (envoi.Texte ?? "").Trim();
    if (texte.Length is 0 or > 480) return Erreur("Le message doit faire entre 1 et 480 caractères.");
    if (envoi.Membres is not { Length: > 0 and <= 300 }) return Erreur("Choisissez entre 1 et 300 membres.");
    List<(string Nom, string? Numero)> destinataires;
    lock (bd.Verrou)
        destinataires = Services.SurPlace(bd, admin, maintenant).Membres.Lister(false).Where(m => envoi.Membres.Contains(m.Id))
            .Select(m => (m.NomComplet, Texte.NumeroInternational(m.Telephone, m.Pays) is { } n ? "+" + n : null)).ToList();
    var numeros = destinataires.Where(d => d.Numero is not null).Select(d => d.Numero!).ToList();
    List<string> echecs;
    try
    {
        echecs = await sms.Envoyer(numeros, texte);
    }
    catch (ErreurMetier e)
    {
        return Erreur(e.Message);
    }
    var nonEnvoyes = destinataires.Where(d => d.Numero is null || echecs.Contains(d.Numero)).Select(d => d.Nom).ToList();
    lock (bd.Verrou)
    {
        bd.Executer("INSERT INTO journal (quand, auteur, action, detail) VALUES ($q, $a, 'SMS envoyés', $d)",
            ("$q", maintenant().ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture)), ("$a", admin.NomComplet),
            ("$d", $"{destinataires.Count - nonEnvoyes.Count} SMS par {sms.Fournisseur} : {(texte.Length > 80 ? texte[..80] + "…" : texte)}"));
        Diffuser(admin.Id, pousser: false);
    }
    return Results.Json(new { envoyes = destinataires.Count - nonEnvoyes.Count, nonEnvoyes }, jsonWeb);
});

// Facture jointe à une opération de caisse (photo ou PDF), affichée dans le navigateur.
app.MapGet("/documents/piece/{id:long}", (long id, HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    PieceJointe? piece;
    lock (bd.Verrou) piece = Services.SurPlace(bd, admin, maintenant).Caisse.LirePiece(id);
    // Le navigateur ne doit jamais interpréter la pièce comme une page.
    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; sandbox";
    return piece is null ? Results.NotFound() : Results.File(piece.Donnees, piece.Type);
});
app.MapGet("/membre", () => Results.Redirect("membre.html"));

// Document du groupe (statuts, règlement…), ouvert depuis la page d'un membre.
app.MapPost("/api/espace-membre/document", (DocumentDemande d, HttpContext http) =>
{
    PieceJointe? piece;
    lock (bd.Verrou) piece = EspaceMembre.Document(bd, d.Code, d.Id, maintenant);
    if (piece is null) return Results.NotFound();
    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; sandbox";
    return Results.File(piece.Donnees, piece.Type);
}).RequireRateLimiting("membres");

// Reçu d'un paiement, téléchargé par le membre depuis sa page.
app.MapPost("/api/espace-membre/recu", (DocumentDemande d) =>
{
    byte[]? pdf;
    lock (bd.Verrou) pdf = EspaceMembre.Recu(bd, d.Code, d.Id, maintenant);
    return pdf is null ? Results.NotFound() : Results.File(pdf, "application/pdf", $"recu-{d.Id:000000}.pdf");
}).RequireRateLimiting("membres");

app.MapGet("/documents/document/{id:long}", (long id, HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    PieceJointe? piece;
    lock (bd.Verrou) piece = Services.SurPlace(bd, admin, maintenant).Admins.LireDocument(id);
    http.Response.Headers.ContentSecurityPolicy = "default-src 'none'; img-src 'self'; style-src 'unsafe-inline'; sandbox";
    return piece is null ? Results.NotFound() : Results.File(piece.Donnees, piece.Type);
});

// ---------- Mises à jour en direct ----------


app.MapGet("/api/evenements", async (HttpContext http) =>
{
    if (connexion.Retrouver(Jeton(http)) is null)
    {
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return;
    }
    http.Response.ContentType = "text/event-stream";
    http.Response.Headers["X-Accel-Buffering"] = "no";
    var canal = Channel.CreateBounded<string>(new BoundedChannelOptions(50) { FullMode = BoundedChannelFullMode.DropOldest });
    var id = Guid.NewGuid();
    abonnes[id] = canal;
    var arret = http.RequestAborted;
    try
    {
        await http.Response.WriteAsync("retry: 5000\n\n", arret);
        await http.Response.Body.FlushAsync(arret);
        var lecture = canal.Reader.ReadAsync(arret).AsTask();
        while (!arret.IsCancellationRequested)
        {
            if (await Task.WhenAny(lecture, Task.Delay(25_000, arret)) == lecture)
            {
                await http.Response.WriteAsync($"data: {await lecture}\n\n", arret);
                lecture = canal.Reader.ReadAsync(arret).AsTask();
            }
            else if (connexion.Retrouver(Jeton(http)) is null) break; // session expirée ou compte désactivé
            else await http.Response.WriteAsync(": attente\n\n", arret); // garde la connexion ouverte
            await http.Response.Body.FlushAsync(arret);
        }
    }
    catch (Exception e) when (e is OperationCanceledException or IOException)
    {
        // L'appareil s'est déconnecté.
    }
    finally
    {
        abonnes.TryRemove(id, out _);
    }
});

void Diffuser(long auteurId, bool pousser = true)
{
    var derniere = bd.Lire("SELECT quand, auteur, action, detail FROM journal ORDER BY id DESC LIMIT 1",
        l => new { quand = l.GetString(0), auteur = l.GetString(1), action = l.GetString(2), detail = l.GetString(3), auteurId }).FirstOrDefault();
    if (derniere is null) return;
    var message = JsonSerializer.Serialize(derniere, jsonWeb);
    foreach (var canal in abonnes.Values) canal.Writer.TryWrite(message);
    if (pousser)
        notifications.Envoyer(ParametresDuGroupe().NomGroupe, $"{derniere.auteur} : {derniere.action}{(derniere.detail == "" ? "" : ", " + derniere.detail)}", auteurId);
    notifications.EnvoyerAvisMembres();
}

Parametres ParametresDuGroupe() => Services.SurPlace(bd, new Administrateur(0, "", "", Role.Secretaire, true), maintenant).Admins.LireParametres();

// ---------- Services ----------

app.MapPost("/api/IConnexion/{methode}", (string methode, JsonElement[] arguments, HttpContext http) =>
    Executer(http, "IConnexion", methode, arguments, () => connexion)).RequireRateLimiting("connexion");

app.MapPost("/api/deconnexion", (HttpContext http) =>
{
    connexion.Fermer(Jeton(http));
    http.Response.Cookies.Delete(NomCookie);
    return Results.Ok();
});

app.MapPost("/api/{contrat}/{methode}", (string contrat, string methode, JsonElement[] arguments, HttpContext http) =>
    Executer(http, contrat, methode, arguments, () =>
    {
        var admin = connexion.Retrouver(Jeton(http)) ?? throw new ErreurSession();
        return Services.SurPlace(bd, admin, maintenant)
            .Trouver(Services.Interfaces.First(i => i.Name == contrat));
    }));

// Un redémarrage imprévu (panne, mise à jour du système) mérite d'être signalé, sauf au tout premier lancement.
if (!connexion.PremierLancement() && !Essai.Actif)
    alertes.Prevenir("demarrage-" + maintenant().ToString("HHmm", System.Globalization.CultureInfo.InvariantCulture), "Le serveur a redémarré",
        $"Le serveur (version {version}) a redémarré le {maintenant():yyyy-MM-dd} à {maintenant():HH:mm}, heure de Guinée. Si ce n'était pas une mise à jour, vérifiez l'hébergeur.", maintenant());

if (codeGenere && connexion.PremierLancement())
    app.Logger.LogWarning("Aucun compte. Code d'installation à saisir dans le logiciel : {Code}", code);

// Une sauvegarde par jour, gardée 60 jours.
using var minuterie = new Timer(_ =>
{
    try
    {
        bd.SauvegarderAujourdhui(DateOnly.FromDateTime(maintenant()), remplacer: false);
    }
    catch (Exception e)
    {
        app.Logger.LogError(e, "La sauvegarde quotidienne a échoué.");
        alertes.Prevenir("quotidienne", "La sauvegarde quotidienne a échoué", $"{e.Message} Vérifiez la place sur le disque du serveur.", maintenant());
    }
}, null, TimeSpan.FromMinutes(1), TimeSpan.FromHours(1));

// Rappels de réunion, copie de nuit hors du serveur et ménage des clés de saisie hors ligne.
using var minuterieRappels = new Timer(_ =>
{
    try
    {
        if (Essai.Actif)
        {
            // Pas de rappels ni d'alertes sur le site d'essai ; la réunion suit le jour.
            Essai.ReunionAujourdhui(bd, maintenant);
        }
        else
        {
            notifications.RappelerReunion(maintenant);
            sauvegardeExterne.ParNuit(maintenant()).GetAwaiter().GetResult();
            alertes.Verifier(sauvegardeExterne.LireEtat(), maintenant());
        }
        bd.Executer("DELETE FROM action_faite WHERE quand < $q",
            ("$q", maintenant().AddDays(-60).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
    }
    catch (Exception e)
    {
        app.Logger.LogError(e, "Tâche de fond en échec.");
    }
}, null, TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10));

// Messages aux membres qui attendaient leur heure (« Paiement reçu », 2 minutes après l'encaissement).
using var minuterieAvis = new Timer(_ =>
{
    try { notifications.EnvoyerAvisMembres(); }
    catch (Exception e) { app.Logger.LogError(e, "Envoi des messages aux membres en échec."); }
}, null, TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));

app.Run();

static string Jeton(HttpContext http)
{
    var valeur = http.Request.Headers.Authorization.ToString();
    // Logiciel WPF : en-tête. Site web : cookie que le JavaScript de la page ne peut pas lire.
    return valeur.StartsWith("Bearer ", StringComparison.Ordinal) ? valeur["Bearer ".Length..] : http.Request.Cookies[NomCookie] ?? "";
}

IResult Document(HttpContext http, string type, Func<Services, byte[]> produire)
{
    if (connexion.Retrouver(Jeton(http)) is not { } admin) return Results.Unauthorized();
    try
    {
        lock (bd.Verrou) return Results.File(produire(Services.SurPlace(bd, admin, maintenant)), type);
    }
    catch (ErreurMetier e)
    {
        return Results.Json(new ErreurDistante(e.Message), jsonWeb, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}

IResult Executer(HttpContext http, string contrat, string methode, JsonElement[] arguments, Func<object> cible)
{
    if (http.Request.Headers[Protocole.EnTeteVersion] != Protocole.Version) return Results.StatusCode(StatusCodes.Status426UpgradeRequired);
    if (Protocole.Trouver(contrat, methode) is not { } m) return Results.NotFound();
    var parametres = m.GetParameters();
    if (parametres.Length != arguments.Length) return Results.BadRequest();
    try
    {
        // null n'est accepté que pour un paramètre facultatif (une date de fin, par exemple).
        var valeurs = parametres.Select((p, i) => arguments[i].Deserialize(p.ParameterType, Protocole.Json)
            ?? (Nullable.GetUnderlyingType(p.ParameterType) is not null ? null : throw new JsonException())).ToArray();
        // L'authentification reste hors du verrou : le calcul du mot de passe est volontairement lent.
        if (contrat != nameof(IConnexion))
        {
            object? resultatService;
            long auteur;
            // Clé envoyée par un appareil qui rejoue des saisies faites sans Internet : une action n'est jamais faite deux fois.
            var cle = http.Request.Headers["X-Reunion-Cle"].ToString();
            if (cle.Length is > 0 and > 64) return Results.BadRequest();
            lock (bd.Verrou)
            {
                var service = cible();
                if (cle != "" && bd.Nombre("SELECT COUNT(*) FROM action_faite WHERE cle = $c", ("$c", cle)) > 0)
                {
                    http.Response.Headers["X-Reunion-Deja"] = "1";
                    return Results.Ok();
                }
                auteur = connexion.Retrouver(Jeton(http))?.Id ?? 0;
                var journalAvant = bd.Nombre("SELECT COALESCE(MAX(id), 0) FROM journal");
                resultatService = m.Invoke(service, valeurs);
                if (cle != "")
                    bd.Executer("INSERT INTO action_faite (cle, quand) VALUES ($c, $q)",
                        ("$c", cle), ("$q", maintenant().ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture)));
                // Les autres appareils sont prévenus seulement si quelque chose a été enregistré au journal.
                if (m.GetCustomAttribute<ReserveAttribute>() is not null && bd.Nombre("SELECT COALESCE(MAX(id), 0) FROM journal") > journalAvant) Diffuser(auteur);
            }
            return Reponse(http, m, resultatService);
        }
        var resultat = m.Invoke(cible(), valeurs);
        if (resultat is not Session session || !EstSite(http)) return Reponse(http, m, resultat);
        http.Response.Cookies.Append(NomCookie, session.Jeton, new CookieOptions
        {
            HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = http.Request.IsHttps, MaxAge = TimeSpan.FromHours(12)
        });
        return Reponse(http, m, session with { Jeton = "" });
    }
    catch (JsonException)
    {
        return Results.BadRequest();
    }
    catch (Exception e) when ((e as TargetInvocationException)?.InnerException is ErreurSession || e is ErreurSession)
    {
        return Results.Unauthorized();
    }
    catch (Exception e) when (((e as TargetInvocationException)?.InnerException ?? e) is ErreurCodeRequis erreur)
    {
        return Results.Json(new ErreurDistante(erreur.Message, CodeRequis: true), EstSite(http) ? jsonWeb : Protocole.Json,
            statusCode: StatusCodes.Status422UnprocessableEntity);
    }
    catch (Exception e) when (((e as TargetInvocationException)?.InnerException ?? e) is ErreurMetier erreur)
    {
        return Results.Json(new ErreurDistante(erreur.Message), Protocole.Json, statusCode: StatusCodes.Status422UnprocessableEntity);
    }
}

IResult Reponse(HttpContext http, MethodInfo m, object? valeur) => m.ReturnType == typeof(void)
    ? Results.Ok()
    : Results.Text(JsonSerializer.Serialize(valeur, m.ReturnType, EstSite(http) ? jsonWeb : Protocole.Json), "application/json");

static bool EstSite(HttpContext http) => http.Request.Headers.ContainsKey("X-Reunion-Web");

public sealed record LienMembre(string Code);
public sealed record VoteDemande(string Code, long Vote, ChoixVote Choix);
public sealed record EmargementDemande(string Code, string Jeton);
public sealed record DocumentDemande(string Code, long Id);
public sealed record ConnexionMembre(string Identifiant, string MotDePasse);
public sealed record CalculPaiement(string Code, int NombreMois);
public sealed record DeclarationPaiement(string Code, int NombreMois, string Operateur, string Reference, DateOnly Date);
public sealed record AnnonceAbsence(string Code, long ReunionId, string Motif);
public sealed record DemandeCorrection(string Code, Coordonnees Coordonnees);
public sealed record AbonnementMembre(string Code, string Endpoint, string P256dh, string Auth);
public sealed record MotDePasseMembre(string Code, string Actuel, string Nouveau);
public sealed record PhotoMembre(string Code, byte[] Image);
public sealed record InscriptionDemande(string Jeton, DemandeInscription Demande);

partial class Program
{
    private const string NomCookie = "reunion-session";
}
