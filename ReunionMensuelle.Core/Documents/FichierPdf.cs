using System.Globalization;
using System.Text;

namespace ReunionMensuelle.Core;

/// <summary>
/// Petit générateur de PDF (format A4, texte et tableaux) sans bibliothèque externe.
/// Le texte se place de haut en bas ; une nouvelle page s'ouvre au besoin.
/// </summary>
public sealed class FichierPdf(string titre)
{
    private const double Largeur = 595.28, Hauteur = 841.89, Marge = 56, Interligne = 1.35;
    private const double Utile = Largeur - 2 * Marge;

    private readonly List<StringBuilder> _pages = [];
    private double _y;

    private StringBuilder Page => _pages[^1];

    private void Reserver(double hauteur)
    {
        if (_pages.Count > 0 && _y - hauteur >= Marge + 14) return;
        _pages.Add(new StringBuilder());
        _y = Hauteur - Marge;
    }

    public void Titre(string texte) => Bloc(texte, 19, true, apres: 4);

    // ---------- Logo « le cercle des membres » (dessin vectoriel, comme img/logo.svg) ----------

    private static readonly (double X, double Y)[] Membres = [(137.0, 35.9), (164.1, 63.0), (174.0, 100.0), (164.1, 137.0), (137.0, 164.1), (100.0, 174.0), (63.0, 164.1), (35.9, 137.0), (26.0, 100.0), (35.9, 63.0), (63.0, 35.9)];
    private const string LettresTs = "M74.9 121.4V88.2H61.3V78.6H99.4V88.2H85.8V121.4ZM120.5 122.1Q115.7 122.1 111.9 120.8Q108.1 119.5 105.6 117.1Q103.0 114.6 101.7 111.2L111.6 107.6Q112.0 109.3 113.3 110.7Q114.5 112.0 116.4 112.7Q118.4 113.4 120.8 113.4Q122.6 113.4 124.2 113.1Q125.8 112.7 126.8 111.7Q127.8 110.8 127.8 109.2Q127.8 107.1 126.1 106.1Q124.4 105.1 120.8 104.5L115.7 103.5Q111.8 102.8 108.9 101.2Q106.0 99.7 104.3 97.2Q102.7 94.8 102.7 91.4Q102.7 87.8 104.3 85.2Q106.0 82.7 108.6 81.1Q111.3 79.4 114.6 78.6Q117.9 77.9 121.1 77.9Q124.6 77.9 127.9 78.8Q131.2 79.8 133.8 81.9Q136.4 84.0 137.7 87.4L127.9 91.0Q127.4 89.6 126.3 88.6Q125.2 87.6 123.6 87.1Q122.1 86.6 120.0 86.6Q118.0 86.6 116.6 87.0Q115.1 87.5 114.3 88.3Q113.6 89.1 113.6 90.3Q113.6 91.7 114.7 92.7Q115.8 93.7 118.2 94.2L123.9 95.3Q128.6 96.3 131.9 97.8Q135.3 99.2 137.0 101.6Q138.7 104.0 138.7 107.7Q138.7 112.4 136.2 115.6Q133.6 118.8 129.5 120.5Q125.3 122.1 120.5 122.1Z";

    /// <summary>En-tête du document : logo, nom du groupe et filet. À appeler avant le titre.</summary>
    public void EnTete(string nomGroupe)
    {
        Reserver(70);
        const double taille = 46;
        var (x0, haut) = (Marge, _y);
        var e = taille / 200;
        string P(double x, double y) => FormattableString.Invariant($"{x0 + x * e:0.###} {haut - y * e:0.###}");
        void Disque(double cx, double cy, double r)
        {
            const double k = 0.5523;
            Page.Append($"{P(cx + r, cy)} m {P(cx + r, cy - k * r)} {P(cx + k * r, cy - r)} {P(cx, cy - r)} c ");
            Page.Append($"{P(cx - k * r, cy - r)} {P(cx - r, cy - k * r)} {P(cx - r, cy)} c ");
            Page.Append($"{P(cx - r, cy + k * r)} {P(cx - k * r, cy + r)} {P(cx, cy + r)} c ");
            Page.Append($"{P(cx + k * r, cy + r)} {P(cx + r, cy + k * r)} {P(cx + r, cy)} c f\n");
        }
        Page.Append("q 0.161 0.420 0.694 rg\n");
        foreach (var (x, y) in Membres) Disque(x, y, 8);
        Page.Append("0.286 0.510 0.247 rg\n");
        Disque(100, 26, 11);
        Page.Append("0.118 0.231 0.384 rg\n");
        Chemin(LettresTs, P);
        Page.Append("f Q\n");
        Page.Append("0.118 0.231 0.384 rg\n");
        Ecrire(Encoder(nomGroupe), Marge + taille + 12, haut - 22, 14, true);
        Page.Append("0 g\n");
        Ecrire(Encoder("Réunion mensuelle depuis 2017"), Marge + taille + 12, haut - 37, 9.5, false);
        _y = haut - taille - 10;
        Page.Append(FormattableString.Invariant($"0.161 0.420 0.694 RG 1 w {Marge:0.##} {_y:0.##} m {Marge + Utile:0.##} {_y:0.##} l S 0 G\n"));
        _y -= 18;
    }

    /// <summary>Traduit un chemin SVG (M, L, H, V, Q, Z en coordonnées absolues) en opérateurs PDF.</summary>
    private void Chemin(string d, Func<double, double, string> point)
    {
        var jetons = System.Text.RegularExpressions.Regex.Matches(d, @"[MLHVQZ]|-?\d+(\.\d+)?").Select(m => m.Value).ToList();
        var (i, x, y, commande) = (0, 0.0, 0.0, 'M');
        double Lire() => double.Parse(jetons[i++], CultureInfo.InvariantCulture);
        while (i < jetons.Count)
        {
            if (char.IsLetter(jetons[i][0])) commande = jetons[i++][0];
            switch (commande)
            {
                case 'M': (x, y) = (Lire(), Lire()); Page.Append($"{point(x, y)} m "); commande = 'L'; break;
                case 'L': (x, y) = (Lire(), Lire()); Page.Append($"{point(x, y)} l "); break;
                case 'H': x = Lire(); Page.Append($"{point(x, y)} l "); break;
                case 'V': y = Lire(); Page.Append($"{point(x, y)} l "); break;
                case 'Q':
                    // Courbe du second degré convertie en courbe de Bézier cubique.
                    var (qx, qy, fx, fy) = (Lire(), Lire(), Lire(), Lire());
                    Page.Append($"{point(x + 2.0 / 3 * (qx - x), y + 2.0 / 3 * (qy - y))} {point(fx + 2.0 / 3 * (qx - fx), fy + 2.0 / 3 * (qy - fy))} {point(fx, fy)} c ");
                    (x, y) = (fx, fy);
                    break;
                case 'Z': Page.Append("h "); commande = 'M'; break;
                default: throw new FormatException(d);
            }
        }
    }

    public void SousTitre(string texte)
    {
        Espace(12);
        Reserver(50); // le sous-titre ne reste pas seul en bas de page
        Bloc(texte, 13, true, apres: 4);
    }

    public void Paragraphe(string texte, bool gras = false, double retrait = 0)
    {
        foreach (var ligne in texte.ReplaceLineEndings("\n").Split('\n')) Bloc(ligne, 11, gras, retrait, 3);
    }

    public void Espace(double points) => _y -= points;

    private void Bloc(string texte, double taille, bool gras, double retrait = 0, double apres = 0)
    {
        foreach (var ligne in Couper(Encoder(texte), taille, gras, Utile - retrait))
        {
            Reserver(taille * Interligne);
            _y -= taille * Interligne;
            Ecrire(ligne, Marge + retrait, _y + taille * 0.3, taille, gras);
        }
        _y -= apres;
    }

    /// <summary>Tableau dont les colonnes se partagent la largeur selon « parts ». L'en-tête est répété à chaque page.</summary>
    public void Tableau(string[] entetes, double[] parts, IEnumerable<string[]> lignes, params int[] colonnesADroite)
    {
        var total = parts.Sum();
        var largeurs = parts.Select(p => Utile * p / total).ToArray();
        LigneTableau(entetes, largeurs, true, colonnesADroite);
        foreach (var ligne in lignes)
        {
            var avant = _pages.Count;
            var hauteur = HauteurLigne(ligne, largeurs, false);
            if (_y - hauteur < Marge + 14)
            {
                Reserver(double.MaxValue);
                if (_pages.Count > avant) LigneTableau(entetes, largeurs, true, colonnesADroite);
            }
            LigneTableau(ligne, largeurs, false, colonnesADroite);
        }
        _y -= 4;
    }

    private static double HauteurLigne(string[] cellules, double[] largeurs, bool gras) =>
        cellules.Select((c, i) => Couper(Encoder(c), 10, gras, largeurs[i] - 10).Count).Max() * 13.5 + 7;

    private void LigneTableau(string[] cellules, double[] largeurs, bool gras, int[] aDroite)
    {
        var hauteur = HauteurLigne(cellules, largeurs, gras);
        Reserver(hauteur);
        if (gras) Page.Append(FormattableString.Invariant($"0.93 0.95 0.97 rg {Marge:0.##} {_y - hauteur:0.##} {Utile:0.##} {hauteur:0.##} re f 0 g\n"));
        var x = Marge;
        for (var i = 0; i < cellules.Length; i++)
        {
            var y = _y - 13;
            foreach (var ligne in Couper(Encoder(cellules[i]), 10, gras, largeurs[i] - 10))
            {
                var decalage = aDroite.Contains(i) ? largeurs[i] - 5 - Mesurer(ligne, 10, gras) : 5;
                Ecrire(ligne, x + decalage, y, 10, gras);
                y -= 13.5;
            }
            x += largeurs[i];
        }
        _y -= hauteur;
        Page.Append(FormattableString.Invariant($"0.8 G 0.5 w {Marge:0.##} {_y:0.##} m {Marge + Utile:0.##} {_y:0.##} l S 0 G\n"));
    }

    private void Ecrire(byte[] texte, double x, double y, double taille, bool gras) =>
        Page.Append(FormattableString.Invariant($"BT /{(gras ? "F2" : "F1")} {taille:0.##} Tf {x:0.##} {y:0.##} Td <{Convert.ToHexString(texte)}> Tj ET\n"));

    private static double Mesurer(ReadOnlySpan<byte> texte, double taille, bool gras)
    {
        var largeurs = gras ? LargeursPolice.Grasse : LargeursPolice.Normale;
        var total = 0;
        foreach (var o in texte) total += largeurs[o - 32];
        return total * taille / 1000;
    }

    private static List<byte[]> Couper(byte[] texte, double taille, bool gras, double largeur)
    {
        var lignes = new List<byte[]>();
        var debut = 0;
        while (debut < texte.Length)
        {
            var fin = debut;
            var espace = -1;
            while (fin < texte.Length && Mesurer(texte.AsSpan(debut, fin - debut + 1), taille, gras) <= largeur)
            {
                if (texte[fin] == ' ') espace = fin;
                fin++;
            }
            if (fin == texte.Length)
            {
                lignes.Add(texte[debut..]);
                break;
            }
            if (espace > debut)
            {
                lignes.Add(texte[debut..espace]);
                debut = espace + 1;
            }
            else
            {
                fin = Math.Max(fin, debut + 1); // mot plus long que la ligne
                lignes.Add(texte[debut..fin]);
                debut = fin;
            }
        }
        if (lignes.Count == 0) lignes.Add([]);
        return lignes;
    }

    private static readonly Dictionary<char, byte> Speciaux = new()
    {
        ['€'] = 128, ['‚'] = 130, ['„'] = 132, ['…'] = 133, ['Š'] = 138, ['Œ'] = 140, ['Ž'] = 142, ['‘'] = 145, ['’'] = 146, ['“'] = 147,
        ['”'] = 148, ['•'] = 149, ['–'] = 150, ['—'] = 151, ['™'] = 153, ['š'] = 154, ['œ'] = 156, ['ž'] = 158, ['Ÿ'] = 159,
        // Lettres des langues guinéennes absentes de la police standard : lettre la plus proche.
        ['ɓ'] = (byte)'b', ['Ɓ'] = (byte)'B', ['ɗ'] = (byte)'d', ['Ɗ'] = (byte)'D', ['ŋ'] = (byte)'n', ['Ŋ'] = (byte)'N',
        ['ɲ'] = (byte)'n', ['Ɲ'] = (byte)'N', ['ɛ'] = (byte)'e', ['Ɛ'] = (byte)'E', ['ɔ'] = (byte)'o', ['Ɔ'] = (byte)'O', ['ƴ'] = (byte)'y', ['Ƴ'] = (byte)'Y'
    };

    /// <summary>Convertit en WinAnsi ; un caractère inconnu perd son accent, ou devient « ? ».</summary>
    private static byte[] Encoder(string texte)
    {
        var resultat = new List<byte>(texte.Length);
        foreach (var c in texte.Normalize(NormalizationForm.FormC))
        {
            if (c is >= ' ' and <= '~' or > '\u00A0' and <= '\u00FF') resultat.Add((byte)c);
            else if (char.IsWhiteSpace(c)) resultat.Add((byte)' ');
            else if (Speciaux.TryGetValue(c, out var o)) resultat.Add(o);
            else if (!char.IsControl(c) && CharUnicodeInfo.GetUnicodeCategory(c) is not (UnicodeCategory.NonSpacingMark or UnicodeCategory.Format))
                resultat.Add(c.ToString().Normalize(NormalizationForm.FormD)[0] is var b and >= ' ' and <= '~' ? (byte)b : (byte)'?');
        }
        return [.. resultat];
    }

    public byte[] Produire()
    {
        if (_pages.Count == 0) Reserver(0);
        var sortie = new MemoryStream();
        var positions = new List<long>();
        void Texte(string s) => sortie.Write(Encoding.Latin1.GetBytes(s));
        void Objet(string contenu)
        {
            positions.Add(sortie.Position);
            Texte($"{positions.Count} 0 obj\n{contenu}\nendobj\n");
        }

        Texte("%PDF-1.4\n%\u00E2\u00E3\u00CF\u00D3\n");
        Objet("<< /Type /Catalog /Pages 2 0 R /Lang (fr) >>");
        Objet($"<< /Type /Pages /Count {_pages.Count} /Kids [{string.Join(' ', _pages.Select((_, i) => $"{6 + 2 * i} 0 R"))}] >>");
        Objet("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        Objet("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        Objet($"<< /Title <FEFF{Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(titre))}> >>");
        for (var i = 0; i < _pages.Count; i++)
        {
            var pied = Encoder($"{titre}  –  page {i + 1} sur {_pages.Count}");
            _pages[i].Append(FormattableString.Invariant($"0.4 g BT /F1 8 Tf {Marge} {Marge - 18} Td <{Convert.ToHexString(pied)}> Tj ET\n"));
            Objet(FormattableString.Invariant($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {Largeur} {Hauteur}] /Contents {7 + 2 * i} 0 R /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> >>"));
            Objet($"<< /Length {_pages[i].Length} >>\nstream\n{_pages[i]}\nendstream");
        }
        var index = sortie.Position;
        Texte($"xref\n0 {positions.Count + 1}\n0000000000 65535 f \n{string.Concat(positions.Select(p => $"{p:0000000000} 00000 n \n"))}");
        Texte($"trailer\n<< /Size {positions.Count + 1} /Root 1 0 R /Info 5 0 R >>\nstartxref\n{index}\n%%EOF\n");
        return sortie.ToArray();
    }
}
