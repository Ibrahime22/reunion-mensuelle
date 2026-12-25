using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Notifier([CallerMemberName] string? nom = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nom));

    /// <summary>Signale que toutes les propriétés ont pu changer.</summary>
    protected void NotifierTout() => Notifier("");

    protected bool Definir<T>(ref T champ, T valeur, [CallerMemberName] string? nom = null)
    {
        if (EqualityComparer<T>.Default.Equals(champ, valeur)) return false;
        champ = valeur;
        Notifier(nom);
        return true;
    }
}

public sealed class Commande(Action<object?> action) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }
    public bool CanExecute(object? parameter) => true;
    public void Execute(object? parameter) => action(parameter);
}

/// <summary>Échanges avec Windows, isolés ici pour que les écrans restent testables.</summary>
public interface IDialogue
{
    void Erreur(string message);
    void Information(string message);
    bool Confirmer(string question);
    /// <summary>Demande où enregistrer, écrit le fichier, puis l'ouvre si « ouvrir » est vrai.</summary>
    bool EnregistrerFichier(string nomPropose, byte[] contenu, bool ouvrir);
    byte[]? ChoisirFichier(string extension);
    void OuvrirLien(string lien);
    void Copier(string texte);
    void OuvrirDossier(DossierVM dossier);
    /// <summary>Choisit une photo sur l'ordinateur et la renvoie réduite (JPEG, 480 pixels au plus), ou null.</summary>
    byte[]? ChoisirPhoto();
}

/// <summary>Base des écrans : accès aux services et affichage des erreurs.</summary>
public abstract class Ecran(Services services, IDialogue dialogue) : Observable
{
    public static readonly string[] Modes = ["Comptant", "Orange Money", "Mobile Money", "Virement", "Autre"];

    protected Services Services { get; } = services;
    protected IDialogue Dialogue { get; } = dialogue;
    protected DateOnly Aujourdhui => Services.Aujourdhui;

    /// <summary>Langue des messages choisie dans la fiche du membre.</summary>
    protected string LangueDe(long membreId) => Services.Membres.Lister(true).FirstOrDefault(m => m.Id == membreId)?.Langue ?? "fr";

    protected bool ARole(Role role) => Services.Moi.Role == Role.President || Services.Moi.Role == role;

    protected Commande Cmd(Action action) => new(_ => Essayer(action));

    protected Commande Cmd<T>(Action<T> action) => new(p => { if (p is T t) Essayer(() => action(t)); });

    /// <summary>Exécute l'action ; une erreur prévue est montrée à l'utilisateur. Renvoie false si elle a échoué.</summary>
    protected bool Essayer(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (ErreurMetier e)
        {
            Dialogue.Erreur(e.Message);
            return false;
        }
    }

    protected static DateOnly EnDate(DateTime? date) => date is { } d
        ? DateOnly.FromDateTime(d)
        : throw new ErreurMetier("Choisissez une date.");

    protected static DateTime EnDateTime(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);
}

/// <summary>Un écran du menu principal.</summary>
public abstract class Page(Services services, IDialogue dialogue) : Ecran(services, dialogue)
{
    protected Parametres Parametres { get; private set; } = Parametres.ParDefaut;

    public abstract string Titre { get; }

    /// <summary>Faux quand le rôle de la personne connectée permet seulement de consulter cet écran.</summary>
    public virtual bool PeutEcrire => true;
    public bool LectureSeule => !PeutEcrire;

    /// <summary>Relit les données. Appelé à l'ouverture de l'écran et par « Actualiser ».</summary>
    public void Ouvrir() => Essayer(() =>
    {
        Parametres = Services.Admins.LireParametres();
        Charger();
    });

    protected abstract void Charger();

    protected string Argent(decimal valeur) => Montant.Afficher(valeur, Parametres.Devise);
}

/// <summary>Une barre de graphique. Cible = trait gris de comparaison ; Seconde = deuxième barre, à côté de la première.</summary>
public sealed record Barre(string Libelle, string Titre, double Valeur, double? Cible, string ValeurTexte, string Detail, double? Seconde = null)
{
    public static Barre Argent(string libelle, string titre, decimal entrees, decimal depenses, decimal solde, string devise) => new(
        libelle, titre, (double)entrees, null, "Reçu : " + Montant.Afficher(entrees, devise),
        $"Dépensé : {Montant.Afficher(depenses, devise)}\nSomme totale : {Montant.Afficher(solde, devise)}", (double)depenses);

    public static Barre Solde(string libelle, string titre, decimal solde, string devise) =>
        new(libelle, titre, (double)solde, null, Montant.Afficher(solde, devise), "Somme totale de la réunion");

    public static IReadOnlyList<Barre> Cotisations(IEnumerable<TotalMois> totaux, string devise) => totaux.Select(t => new Barre(
        Abrege(t.Mois), Calendrier.NomMois(t.Mois), (double)t.Collecte, (double)t.Attendu,
        Montant.Afficher(t.Collecte, devise), "Attendu : " + Montant.Afficher(t.Attendu, devise))).ToList();

    public static IReadOnlyList<Barre> Presences(IReadOnlyList<TauxReunion> taux) => Enumerable.Range(1, 12).Select(mois =>
    {
        var t = taux.FirstOrDefault(x => x.Mois == mois);
        var pourcent = t is null || t.Total == 0 ? 0 : 100.0 * t.Presents / t.Total;
        return new Barre(Abrege(mois), Calendrier.NomMois(mois), pourcent, null,
            t is null ? "Pas de réunion terminée" : $"{pourcent:0} % présents", t is null ? "" : $"{t.Presents} sur {t.Total} membres");
    }).ToList();

    public static string Abrege(int mois) => Calendrier.Culture.DateTimeFormat.GetAbbreviatedMonthName(mois);
}

/// <summary>Messages de rappel. Rien n'est envoyé automatiquement : la personne les vérifie et les envoie elle-même.</summary>
public static class Rappels
{
    public static string Invitation(Parametres p, Reunion r, IEnumerable<PointDebattu> points)
    {
        var ordre = string.Join("\n", points.Select(x => "- " + x.Titre + (x.Minutes > 0 ? $" ({x.Minutes} min)" : "")));
        return $"Bonjour,\n\nLa prochaine réunion ({p.NomGroupe}) aura lieu le {Calendrier.DateLongue(r.Date)}, de {Calendrier.Horaire} (heure de Guinée)."
            + (r.Lieu == "" ? "" : $"\nLieu : {r.Lieu}")
            + (ordre == "" ? "" : $"\n\nOrdre du jour :\n{ordre}")
            + "\n\nMerci de prévenir en cas d'absence.";
    }

    public static string Cotisation(Parametres p, Retard r, string langue = "fr") => langue == "en"
        ? $"Hello {r.NomComplet},\n\nUnless we are mistaken, {Montant.Afficher(r.Montant, p.Devise)} of contributions remain to be paid"
          + $" ({r.NombreMois} month{(r.NombreMois > 1 ? "s" : "")}). If you have already paid, please tell us so we can correct it.\n\nThank you, {p.NomGroupe}"
        : $"Bonjour {r.NomComplet},\n\nSauf erreur de notre part, il reste {Montant.Afficher(r.Montant, p.Devise)} de cotisation à régler"
        + $" ({(r.NombreMois == 1 ? "1 mois" : $"{r.NombreMois} mois")}). Si vous avez déjà payé, dites-le-nous pour corriger.\n\nMerci, {p.NomGroupe}";

    public static string Absence(Parametres p, LigneAssiduite a, string langue = "fr") => langue == "en"
        ? $"Hello {a.NomComplet},\n\nWe have not seen you at the last meetings. We hope all is well and would be happy to see you again.\n\n{p.NomGroupe}"
        : $"Bonjour {a.NomComplet},\n\nNous ne vous avons pas vu aux dernières réunions. Nous espérons que tout va bien et serions heureux de vous revoir.\n\n{p.NomGroupe}";

    public static string InscriptionEnLigne(Parametres p, string nom, string lien, string langue = "fr") => langue == "en"
        ? $"Hello{(nom == "" ? "" : " " + nom)},\n\nYou are invited to join {p.NomGroupe}. Fill in your details (including your father's name and, if you wish, your photo) and choose your password:\n{lien}\n\nYou will get your member ID straight away. The link works once, for 30 days."
        : $"Bonjour{(nom == "" ? "" : " " + nom)},\n\nVous êtes invité(e) à vous inscrire à {p.NomGroupe}. Remplissez votre fiche (avec le nom de votre père et, si vous voulez, votre photo) et choisissez votre mot de passe :\n{lien}\n\nVotre identifiant vous sera donné tout de suite. Le lien sert une seule fois, pendant 30 jours.";

    public static string MotDePasse(Parametres p, Membre m, string motDePasse, string lien) => m.Langue == "en"
        ? $"Hello {m.NomComplet},\n\nHere is your new temporary password for your {p.NomGroupe} space:\n\nID: {m.Code}\nPassword: {motDePasse}\n\nSign in here, then choose your own password:\n{lien}"
        : $"Bonjour {m.NomComplet},\n\nVoici votre nouveau mot de passe provisoire pour votre espace {p.NomGroupe} :\n\nIdentifiant : {m.Code}\nMot de passe : {motDePasse}\n\nConnectez-vous ici, puis choisissez votre propre mot de passe :\n{lien}";

    public static string LienWhatsApp(string telephone, string pays, string message)
    {
        var numero = Texte.NumeroInternational(telephone, pays)
            ?? throw new ErreurMetier("Ajoutez l'indicatif du pays au numéro de ce membre, par exemple +224 ou +33.");
        return $"https://wa.me/{numero}?text={Uri.EscapeDataString(message)}";
    }
}
