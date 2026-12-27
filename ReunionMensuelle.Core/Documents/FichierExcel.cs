using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace ReunionMensuelle.Core;

/// <summary>Crée un classeur .xlsx simple (en-têtes en gras, montants et dates reconnus par Excel), sans bibliothèque externe.</summary>
public sealed class FichierExcel
{
    private readonly List<(string Nom, string[] Entetes, List<object?[]> Lignes)> _feuilles = [];

    public FichierExcel Feuille(string nom, string[] entetes, IEnumerable<object?[]> lignes)
    {
        _feuilles.Add((nom, entetes, lignes.ToList()));
        return this;
    }

    public byte[] Produire()
    {
        const string entete = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>\n";
        const string ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        const string type = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        var n = Enumerable.Range(1, _feuilles.Count).ToList();

        var sortie = new MemoryStream();
        using (var zip = new ZipArchive(sortie, ZipArchiveMode.Create, leaveOpen: true))
        {
            void Partie(string chemin, string contenu)
            {
                using var flux = zip.CreateEntry(chemin).Open();
                flux.Write(Encoding.UTF8.GetBytes(entete + contenu));
            }

            Partie("[Content_Types].xml",
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">"
                + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                + $"<Override PartName=\"/xl/workbook.xml\" ContentType=\"{type}sheet.main+xml\"/>"
                + $"<Override PartName=\"/xl/styles.xml\" ContentType=\"{type}styles+xml\"/>"
                + string.Concat(n.Select(i => $"<Override PartName=\"/xl/worksheets/sheet{i}.xml\" ContentType=\"{type}worksheet+xml\"/>"))
                + "</Types>");
            Partie("_rels/.rels",
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + $"<Relationship Id=\"rId1\" Type=\"{rel}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
            Partie("xl/_rels/workbook.xml.rels",
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">"
                + string.Concat(n.Select(i => $"<Relationship Id=\"rId{i}\" Type=\"{rel}/worksheet\" Target=\"worksheets/sheet{i}.xml\"/>"))
                + $"<Relationship Id=\"rId{n.Count + 1}\" Type=\"{rel}/styles\" Target=\"styles.xml\"/></Relationships>");
            Partie("xl/workbook.xml",
                $"<workbook xmlns=\"{ns}\" xmlns:r=\"{rel}\"><sheets>"
                + string.Concat(n.Select(i => $"<sheet name=\"{Echapper(_feuilles[i - 1].Nom)}\" sheetId=\"{i}\" r:id=\"rId{i}\"/>"))
                + "</sheets></workbook>");
            // Styles : 0 normal, 1 en-tête gras, 2 montant, 3 date.
            Partie("xl/styles.xml",
                $"<styleSheet xmlns=\"{ns}\"><numFmts count=\"1\"><numFmt numFmtId=\"164\" formatCode=\"yyyy\\-mm\\-dd\"/></numFmts>"
                + "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>"
                + "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>"
                + "<borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf/></cellStyleXfs>"
                + "<cellXfs count=\"4\"><xf/><xf fontId=\"1\" applyFont=\"1\"/><xf numFmtId=\"3\" applyNumberFormat=\"1\"/><xf numFmtId=\"164\" applyNumberFormat=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>");
            foreach (var i in n) Partie($"xl/worksheets/sheet{i}.xml", ContenuFeuille(ns, _feuilles[i - 1].Entetes, _feuilles[i - 1].Lignes));
        }
        return sortie.ToArray();
    }

    private static string ContenuFeuille(string ns, string[] entetes, List<object?[]> lignes)
    {
        var x = new StringBuilder($"<worksheet xmlns=\"{ns}\"><sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews><cols>");
        for (var c = 0; c < entetes.Length; c++)
        {
            var largeur = Math.Clamp(lignes.Select(l => c < l.Length ? Convert.ToString(l[c], CultureInfo.InvariantCulture)?.Length ?? 0 : 0).Append(entetes[c].Length).Max() + 3, 10, 60);
            x.Append($"<col min=\"{c + 1}\" max=\"{c + 1}\" width=\"{largeur}\" customWidth=\"1\"/>");
        }
        x.Append("</cols><sheetData><row>");
        foreach (var e in entetes) x.Append(Cellule(e, 1));
        x.Append("</row>");
        foreach (var ligne in lignes)
        {
            x.Append("<row>");
            foreach (var valeur in ligne) x.Append(Cellule(valeur, 0));
            x.Append("</row>");
        }
        return x.Append("</sheetData></worksheet>").ToString();
    }

    private static string Cellule(object? valeur, int style) => valeur switch
    {
        null or "" => "<c/>",
        decimal or int => $"<c s=\"2\"><v>{Convert.ToString(valeur, CultureInfo.InvariantCulture)}</v></c>",
        DateOnly d => $"<c s=\"3\"><v>{(d.DayNumber - new DateOnly(1899, 12, 30).DayNumber).ToString(CultureInfo.InvariantCulture)}</v></c>",
        // Texte en ligne : Excel ne l'interprète jamais comme une formule.
        _ => $"<c s=\"{style}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Echapper(valeur.ToString()!)}</t></is></c>"
    };

    private static string Echapper(string texte) =>
        new string(texte.Where(XmlConvert.IsXmlChar).ToArray())
            .Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}
