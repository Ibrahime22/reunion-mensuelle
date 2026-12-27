using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace ReunionMensuelle.Core;

/// <summary>
/// Lit la première feuille d'un classeur .xlsx (Excel, LibreOffice, Google Sheets, Numbers) ou un fichier .csv,
/// sans bibliothèque externe. Chaque ligne est un tableau de textes ; une date Excel reste un nombre (voir <see cref="Date"/>).
/// </summary>
public static class LecteurExcel
{
    private const string Ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string NsRel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    private const int MaxLignes = 5000, MaxColonnes = 60;

    public static List<string[]> Lire(byte[] fichier)
    {
        if (fichier is null || fichier.Length == 0) throw new ErreurMetier("Le fichier est vide.");
        if (fichier.Length > 10 * 1024 * 1024) throw new ErreurMetier("Le fichier est trop gros (10 Mo au plus).");
        // Un .xlsx est un zip : il commence par « PK ».
        return fichier.Length > 4 && fichier[0] == 'P' && fichier[1] == 'K' ? LireXlsx(fichier) : LireCsv(fichier);
    }

    /// <summary>Date écrite dans une cellule : nombre de jours Excel (46000), « 2026-12-27 », « 27/12/2026 » ou « 27-12-2026 ».</summary>
    public static DateOnly? Date(string texte)
    {
        texte = texte.Trim();
        if (texte == "") return null;
        if (double.TryParse(texte, NumberStyles.Float, CultureInfo.InvariantCulture, out var jours) && jours is > 1000 and < 100000)
            return DateOnly.FromDayNumber(new DateOnly(1899, 12, 30).DayNumber + (int)Math.Floor(jours));
        string[] formats = ["yyyy-MM-dd", "yyyy-M-d", "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy", "dd.MM.yyyy", "yyyy/MM/dd", "yyyy-MM-ddTHH:mm:ss"];
        return DateOnly.TryParseExact(texte, formats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d
            : DateTime.TryParse(texte, CultureInfo.GetCultureInfo("fr-FR"), DateTimeStyles.None, out var dt) ? DateOnly.FromDateTime(dt) : null;
    }

    private static List<string[]> LireXlsx(byte[] fichier)
    {
        try
        {
            using var zip = new ZipArchive(new MemoryStream(fichier), ZipArchiveMode.Read);
            XmlDocument Charger(string chemin)
            {
                var entree = zip.GetEntry(chemin) ?? throw new ErreurMetier("Ce classeur Excel est incomplet.");
                if (entree.Length > 50 * 1024 * 1024) throw new ErreurMetier("Le fichier est trop gros.");
                var doc = new XmlDocument { XmlResolver = null };
                using var flux = entree.Open();
                using var lecteur = XmlReader.Create(flux, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
                doc.Load(lecteur);
                return doc;
            }
            var ns = new XmlNamespaceManager(new NameTable());
            ns.AddNamespace("x", Ns);
            ns.AddNamespace("r", NsRel);
            ns.AddNamespace("p", "http://schemas.openxmlformats.org/package/2006/relationships");

            // Textes partagés (Excel les range à part).
            var partages = new List<string>();
            if (zip.GetEntry("xl/sharedStrings.xml") is not null)
                foreach (XmlNode si in Charger("xl/sharedStrings.xml").SelectNodes("//x:si", ns)!)
                    partages.Add(string.Concat(si.SelectNodes(".//x:t", ns)!.Cast<XmlNode>().Select(t => t.InnerText)));

            // Première feuille, d'après le classeur (son fichier ne s'appelle pas toujours sheet1.xml).
            var chemin = "xl/worksheets/sheet1.xml";
            var classeur = Charger("xl/workbook.xml");
            if (classeur.SelectSingleNode("//x:sheets/x:sheet", ns)?.Attributes?["id", NsRel]?.Value is { } rid && zip.GetEntry("xl/_rels/workbook.xml.rels") is not null)
                if (Charger("xl/_rels/workbook.xml.rels").SelectSingleNode($"//p:Relationship[@Id='{rid}']", ns)?.Attributes?["Target"]?.Value is { } cible)
                    chemin = cible.StartsWith('/') ? cible.TrimStart('/') : "xl/" + cible;

            var lignes = new List<string[]>();
            foreach (XmlNode row in Charger(chemin).SelectNodes("//x:sheetData/x:row", ns)!)
            {
                if (lignes.Count >= MaxLignes) throw new ErreurMetier($"Le fichier a trop de lignes ({MaxLignes} au plus).");
                var cellules = new string[MaxColonnes];
                var suivante = 0;
                foreach (XmlNode c in row.SelectNodes("x:c", ns)!)
                {
                    var colonne = c.Attributes?["r"]?.Value is { } reference ? Colonne(reference) : suivante;
                    suivante = colonne + 1;
                    if (colonne >= MaxColonnes) continue;
                    var type = c.Attributes?["t"]?.Value;
                    var v = c.SelectSingleNode("x:v", ns)?.InnerText ?? "";
                    cellules[colonne] = type switch
                    {
                        "s" => int.TryParse(v, out var i) && i >= 0 && i < partages.Count ? partages[i] : "",
                        "inlineStr" => string.Concat(c.SelectNodes(".//x:t", ns)!.Cast<XmlNode>().Select(t => t.InnerText)),
                        "b" => v == "1" ? "oui" : "non",
                        _ => v
                    };
                }
                var derniere = Array.FindLastIndex(cellules, x => !string.IsNullOrWhiteSpace(x));
                lignes.Add(cellules.Take(derniere + 1).Select(x => (x ?? "").Trim()).ToArray());
            }
            return lignes;
        }
        catch (ErreurMetier) { throw; }
        catch (Exception e) when (e is InvalidDataException or XmlException or IOException)
        {
            throw new ErreurMetier("Ce fichier n'est pas un classeur Excel lisible. Enregistrez-le au format .xlsx, puis réessayez.");
        }
    }

    /// <summary>« C12 » → 2 (colonne C).</summary>
    private static int Colonne(string reference)
    {
        var n = 0;
        foreach (var ch in reference.TakeWhile(char.IsAsciiLetter)) n = n * 26 + (char.ToUpperInvariant(ch) - 'A' + 1);
        return Math.Max(0, n - 1);
    }

    private static List<string[]> LireCsv(byte[] fichier)
    {
        string texte;
        try { texte = new UTF8Encoding(false, true).GetString(fichier); }
        catch (DecoderFallbackException) { texte = Encoding.Latin1.GetString(fichier); }
        texte = texte.TrimStart('\uFEFF');
        if (texte.Contains('\0')) throw new ErreurMetier("Ce fichier n'est ni un classeur Excel (.xlsx) ni un fichier CSV.");
        var premiere = texte.Split('\n')[0];
        var separateur = premiere.Count(ch => ch == ';') >= premiere.Count(ch => ch == ',') ? ';' : ',';
        if (premiere.Count(ch => ch == '\t') > premiere.Count(ch => ch == separateur)) separateur = '\t';

        var lignes = new List<string[]>();
        var cellules = new List<string>();
        var cellule = new StringBuilder();
        var guillemets = false;
        for (var i = 0; i < texte.Length; i++)
        {
            var ch = texte[i];
            if (guillemets)
            {
                if (ch == '"' && i + 1 < texte.Length && texte[i + 1] == '"') { cellule.Append('"'); i++; }
                else if (ch == '"') guillemets = false;
                else cellule.Append(ch);
            }
            else if (ch == '"') guillemets = true;
            else if (ch == separateur) { cellules.Add(cellule.ToString().Trim()); cellule.Clear(); }
            else if (ch == '\n')
            {
                cellules.Add(cellule.ToString().Trim()); cellule.Clear();
                lignes.Add([.. cellules]); cellules.Clear();
                if (lignes.Count > MaxLignes) throw new ErreurMetier($"Le fichier a trop de lignes ({MaxLignes} au plus).");
            }
            else if (ch != '\r') cellule.Append(ch);
        }
        if (cellule.Length > 0 || cellules.Count > 0) { cellules.Add(cellule.ToString().Trim()); lignes.Add([.. cellules]); }
        return lignes;
    }
}
