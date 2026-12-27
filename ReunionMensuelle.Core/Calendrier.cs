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
    /// Sans indicatif, un numéro de 9 chiffres en Guinée reçoit 224 ; ailleurs, l'indicatif du pays du membre est ajouté
    /// (France « 06 12 34 56 78 » devient 33612345678 ; Canada « (819) 555-0100 » devient 18195550100).
    /// </summary>
    public static string? NumeroInternational(string telephone, string pays)
    {
        var chiffres = Chiffres(telephone);
        var brut = telephone.Trim();
        if (brut.StartsWith('+')) return chiffres.Length is >= 8 and <= 15 ? chiffres : null;
        if (brut.StartsWith("00", StringComparison.Ordinal)) return chiffres.Length is >= 10 and <= 17 ? chiffres[2..] : null;
        if (ListePays.EstGuinee(pays))
            return chiffres.Length == 9 ? "224" + chiffres
                : chiffres.Length == 12 && chiffres.StartsWith("224", StringComparison.Ordinal) ? chiffres : null;
        if (ListePays.Indicatif(pays) is not { } indicatif) return null;
        if (chiffres.StartsWith(indicatif, StringComparison.Ordinal) && chiffres.Length - indicatif.Length is >= 8 and <= 11 && indicatif != "1")
            return chiffres;
        var local = indicatif == "1" ? chiffres : chiffres.TrimStart('0');
        if (indicatif == "1") return local.Length == 10 ? "1" + local : local.Length == 11 && local[0] == '1' ? local : null;
        return local.Length is >= 7 and <= 11 && indicatif.Length + local.Length <= 15 ? indicatif + local : null;
    }
}
