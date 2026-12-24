using System.Globalization;
using System.Text;

namespace ReunionMensuelle.Core;

/// <summary>Règle du calendrier : premier dimanche du mois, de 8 h 30 à 10 h, depuis janvier 2017.</summary>
public static class Calendrier
{
    public const int PremiereAnnee = 2017;
    public const int DureeMinutes = 90;
    public const string Horaire = "8 h 30 à 10 h";
    public static readonly DateOnly Debut = new(PremiereAnnee, 1, 1);
    public static readonly TimeOnly HeureFin = new(10, 0);
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("fr-CA");

    public static DateOnly DebutMois(DateOnly date) => new(date.Year, date.Month, 1);

    public static DateOnly PremierDimanche(int annee, int mois)
    {
        var premier = new DateOnly(annee, mois, 1);
        return premier.AddDays((7 - (int)premier.DayOfWeek) % 7);
    }

    public static string NomMois(int mois)
    {
        var nom = Culture.DateTimeFormat.GetMonthName(mois);
        return char.ToUpper(nom[0], Culture) + nom[1..];
    }

    public static string MoisAnnee(int annee, int mois) => $"{NomMois(mois)} {annee}";

    /// <summary>Même texte en minuscules, pour le milieu d'une phrase.</summary>
    public static string MoisAnneeMinuscule(int annee, int mois) => MoisAnnee(annee, mois).ToLower(Culture);

    public static string DateLongue(DateOnly date) => date.ToString("dddd d MMMM yyyy", Culture).Replace(" 1 ", " 1er ");

    public static string DateCourte(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    /// <summary>Numéro d'ordre d'un mois, pour comparer et parcourir des périodes.</summary>
    public static int Periode(int annee, int mois) => annee * 12 + mois - 1;
    public static int Periode(DateOnly date) => Periode(date.Year, date.Month);
    public static (int Annee, int Mois) DepuisPeriode(int periode) => (periode / 12, periode % 12 + 1);
}

public static class Montant
{
    /// <summary>Accepte « 50000 », « 50 000 », « 20,50 » et « 20.50 ».</summary>
    public static decimal Lire(string? texte)
    {
        var propre = new string((texte ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray()).Replace(',', '.');
        if (!decimal.TryParse(propre, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var valeur))
            throw new ErreurMetier("Le montant n'est pas valide. Exemple : 50 000.");
        // « 50.000 » veut souvent dire cinquante mille : on refuse plutôt que d'enregistrer 50.
        if (decimal.Round(valeur, 2) != valeur || (propre.Contains('.') && propre.Length - propre.IndexOf('.') - 1 > 2))
            throw new ErreurMetier("Écrivez les milliers sans point ni virgule. Exemple : 50 000 ou 50000.");
        if (valeur > 100_000_000_000m) throw new ErreurMetier("Le montant est trop élevé.");
        return valeur;
    }

    public static string Nombre(decimal valeur) =>
        valeur.ToString(valeur == decimal.Truncate(valeur) ? "N0" : "N2", Calendrier.Culture);

    public static string Afficher(decimal valeur, string devise) => $"{Nombre(valeur)} {devise}";

    internal static long EnCents(decimal valeur) => (long)decimal.Round(valeur * 100m);
    internal static decimal DepuisCents(long cents) => cents / 100m;
}

public static class Texte
{
    /// <summary>Minuscules sans accents, pour comparer et chercher.</summary>
    public static string Simplifier(string texte)
    {
        var resultat = new StringBuilder();
        foreach (var c in texte.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) resultat.Append(char.ToLowerInvariant(c));
        return string.Join(' ', resultat.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Vrai si chaque mot cherché se trouve dans le texte, sans tenir compte des accents.</summary>
    public static bool Contient(string texte, string recherche)
    {
        var simple = Simplifier(texte);
        return Simplifier(recherche).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(mot => simple.Contains(mot, StringComparison.Ordinal));
    }

    public static string Chiffres(string texte) => new(texte.Where(char.IsAsciiDigit).ToArray());

    /// <summary>
    /// Numéro au format international sans « + », ou null s'il n'est pas reconnu.
    /// Sans indicatif, un numéro de 9 chiffres en Guinée reçoit 224 et un numéro de 10 chiffres au Canada ou aux États-Unis reçoit 1.
    /// </summary>
    public static string? NumeroInternational(string telephone, string pays)
    {
        var chiffres = Chiffres(telephone);
        var brut = telephone.Trim();
        if (brut.StartsWith('+')) return chiffres.Length is >= 8 and <= 15 ? chiffres : null;
        if (brut.StartsWith("00", StringComparison.Ordinal)) return chiffres.Length is >= 10 and <= 17 ? chiffres[2..] : null;
        var p = Simplifier(pays);
        if (p is "guinee" or "guinee conakry" or "" && chiffres.Length == 9) return "224" + chiffres;
        if (p is "guinee" or "guinee conakry" && chiffres.Length == 12 && chiffres.StartsWith("224", StringComparison.Ordinal)) return chiffres;
        if (p is "canada" or "etats-unis" or "usa" && chiffres.Length == 10) return "1" + chiffres;
        return null;
    }
}
