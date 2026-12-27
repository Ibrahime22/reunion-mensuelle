namespace ReunionMensuelle.Core;

/// <summary>Pays proposés à l'inscription, avec leur indicatif téléphonique. On peut écrire un autre pays.</summary>
public static class ListePays
{
    public const string Guinee = "Guinée";

    public sealed record Pays(string Nom, string Indicatif, string NomAnglais);

    /// <summary>La Guinée d'abord, puis les pays où vivent le plus souvent les membres de la diaspora.</summary>
    public static readonly Pays[] Proposes =
    [
        new(Guinee, "224", "Guinea"),
        new("Sénégal", "221", "Senegal"), new("Mali", "223", "Mali"), new("Côte d'Ivoire", "225", "Côte d'Ivoire"),
        new("Sierra Leone", "232", "Sierra Leone"), new("Liberia", "231", "Liberia"), new("Guinée-Bissau", "245", "Guinea-Bissau"),
        new("Gambie", "220", "Gambia"), new("Mauritanie", "222", "Mauritania"), new("Burkina Faso", "226", "Burkina Faso"),
        new("Niger", "227", "Niger"), new("Ghana", "233", "Ghana"), new("Nigeria", "234", "Nigeria"), new("Cameroun", "237", "Cameroon"),
        new("Gabon", "241", "Gabon"), new("Congo", "242", "Congo"), new("RD Congo", "243", "DR Congo"), new("Angola", "244", "Angola"),
        new("Maroc", "212", "Morocco"), new("Algérie", "213", "Algeria"), new("Tunisie", "216", "Tunisia"), new("Égypte", "20", "Egypt"),
        new("Afrique du Sud", "27", "South Africa"),
        new("France", "33", "France"), new("Belgique", "32", "Belgium"), new("Suisse", "41", "Switzerland"), new("Luxembourg", "352", "Luxembourg"),
        new("Allemagne", "49", "Germany"), new("Pays-Bas", "31", "Netherlands"), new("Espagne", "34", "Spain"), new("Portugal", "351", "Portugal"),
        new("Italie", "39", "Italy"), new("Royaume-Uni", "44", "United Kingdom"), new("Irlande", "353", "Ireland"), new("Suède", "46", "Sweden"),
        new("Norvège", "47", "Norway"), new("Danemark", "45", "Denmark"), new("Russie", "7", "Russia"), new("Turquie", "90", "Turkey"),
        new("Canada", "1", "Canada"), new("États-Unis", "1", "United States"), new("Brésil", "55", "Brazil"),
        new("Arabie saoudite", "966", "Saudi Arabia"), new("Émirats arabes unis", "971", "United Arab Emirates"), new("Qatar", "974", "Qatar"),
        new("Koweït", "965", "Kuwait"), new("Chine", "86", "China"), new("Inde", "91", "India"), new("Malaisie", "60", "Malaysia"),
        new("Japon", "81", "Japan"), new("Australie", "61", "Australia")
    ];

    private static readonly Dictionary<string, Pays> ParNom = Construire();

    private static Dictionary<string, Pays> Construire()
    {
        var d = new Dictionary<string, Pays>();
        foreach (var p in Proposes)
        {
            d.TryAdd(Texte.Simplifier(p.Nom), p);
            d.TryAdd(Texte.Simplifier(p.NomAnglais), p);
        }
        Pays N(string nom) => Proposes.First(p => p.Nom == nom);
        foreach (var (autre, nom) in new[] { ("guinee conakry", Guinee), ("guinee-conakry", Guinee), ("usa", "États-Unis"), ("etats unis", "États-Unis"),
                     ("cote divoire", "Côte d'Ivoire"), ("rdc", "RD Congo"), ("angleterre", "Royaume-Uni") })
            d.TryAdd(autre, N(nom));
        return d;
    }

    /// <summary>Le pays reconnu (« guinee », « France », « USA »…), ou null pour un pays qui n'est pas dans la liste.</summary>
    public static Pays? Trouver(string? nom) => ParNom.GetValueOrDefault(Texte.Simplifier(nom ?? "").Replace("’", "'"));

    public static string? Indicatif(string? nom) => Trouver(nom)?.Indicatif;

    /// <summary>Vrai pour la Guinée, ou un pays vide (la valeur par défaut).</summary>
    public static bool EstGuinee(string? nom) => string.IsNullOrWhiteSpace(nom) || Trouver(nom)?.Nom == Guinee;

    /// <summary>Le nom tel qu'écrit dans la liste (« france » devient « France ») ; un autre pays reste tel quel.</summary>
    public static string Normaliser(string nom) => Trouver(nom)?.Nom ?? nom.Trim();
}
