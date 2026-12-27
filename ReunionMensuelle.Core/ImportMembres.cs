using static ReunionMensuelle.Core.BaseDeDonnees;

namespace ReunionMensuelle.Core;

/// <summary>Une ligne du fichier Excel d'inscription, après vérification. Erreur vide : la ligne peut être inscrite.</summary>
public sealed record LigneImport(int Ligne, string Prenom, string Nom, string NomPere, string Telephone, string Pays, string Commune,
    decimal Cotisation, string Erreur)
{
    public bool Valide => Erreur == "";
    public string NomComplet => $"{Prenom} {Nom}".Trim();
}

/// <summary>Inscription de plusieurs membres d'un coup, depuis le modèle Excel (mêmes champs et mêmes règles que le formulaire).</summary>
public static class ModeleInscription
{
    /// <summary>Colonnes du modèle, dans l'ordre. L'astérisque marque une case obligatoire.</summary>
    public static readonly string[] Colonnes =
    [
        "Prénom *", "Nom *", "Nom du père *", "Téléphone *", "Pays *", "Quartier", "Commune ou ville *",
        "Courriel", "Date d'inscription", "Cotisation mensuelle *", "Langue", "Sans WhatsApp"
    ];

    /// <summary>Noms reconnus pour chaque colonne (texte simplifié), y compris en anglais.</summary>
    private static readonly (string Cle, string[] Noms)[] Reconnus =
    [
        ("prenom", ["prenom", "prenoms", "first name", "given name"]),
        ("nom", ["nom", "nom de famille", "last name", "family name", "surname"]),
        ("pere", ["nom du pere", "pere", "father", "father's name", "father name"]),
        ("telephone", ["telephone", "numero", "numero de telephone", "tel", "phone", "phone number", "contact"]),
        ("pays", ["pays", "country"]),
        ("quartier", ["quartier", "neighbourhood", "neighborhood", "district"]),
        ("commune", ["commune ou ville", "commune", "ville", "city", "town"]),
        ("courriel", ["courriel", "email", "e-mail", "adresse courriel", "mail"]),
        ("date", ["date d'inscription", "inscription", "date", "registration date"]),
        ("cotisation", ["cotisation mensuelle", "cotisation", "monthly contribution", "contribution", "montant"]),
        ("langue", ["langue", "language"]),
        ("sms", ["sans whatsapp", "pas de whatsapp", "no whatsapp", "sms"])
    ];

    private static string Cle(string entete)
    {
        var simple = Texte.Simplifier(entete.Replace("*", "").Replace("’", "'")).Trim();
        var paren = simple.IndexOf('(');
        if (paren > 0) simple = simple[..paren].Trim();
        return Reconnus.FirstOrDefault(r => r.Noms.Contains(simple)).Cle ?? "";
    }

    /// <summary>Le modèle vide à remplir : une feuille « Membres » et une feuille « Mode d'emploi ».</summary>
    public static byte[] Produire(Parametres p)
    {
        var aide = new List<object?[]>
        {
            new object?[] { "Remplissez une ligne par membre dans la feuille « Membres », sans changer la première ligne.", "" },
            new object?[] { "Les colonnes marquées * sont obligatoires, comme dans le formulaire d'inscription du logiciel.", "" },
            new object?[] { "", "" },
            new object?[] { "Prénom, Nom", "Exemple : Mamadou Aliou, Diallo." },
            new object?[] { "Nom du père", "Exemple : Elhadj Mamadou Lamine Diallo. Il distingue deux membres qui portent le même nom." },
            new object?[] { "Téléphone", "Avec l'indicatif pour un membre hors de Guinée : +33 6 12 34 56 78. En Guinée, 620 11 22 33 suffit." },
            new object?[] { "Pays", "Guinée, France, Canada, Sénégal… L'indicatif du pays est ajouté au numéro s'il manque." },
            new object?[] { "Quartier", "Obligatoire en Guinée (ex. Soloprimo). Facultatif à l'extérieur." },
            new object?[] { "Commune ou ville", "En Guinée, la commune (ex. Ratoma). À l'extérieur, la ville (ex. Paris)." },
            new object?[] { "Courriel", "Facultatif." },
            new object?[] { "Date d'inscription", "AAAA-MM-JJ, par exemple 2017-01-01. Vide : la date du jour." },
            new object?[] { "Cotisation mensuelle", $"En {p.Devise}, par exemple 20000. Écrivez 0 pour un membre exempté." },
            new object?[] { "Langue", "fr (français) ou en (anglais). Vide : français." },
            new object?[] { "Sans WhatsApp", "oui si le membre n'a pas WhatsApp : ses rappels partiront par SMS. Vide : non." },
            new object?[] { "", "" },
            new object?[] { "Ensuite : Membres › Inscrire depuis Excel › choisir ce fichier. Le logiciel montre chaque ligne avant d'inscrire.", "" },
            new object?[] { "Une ligne avec une erreur n'est pas inscrite : corrigez-la dans le fichier, puis importez-le de nouveau.", "" },
            new object?[] { "Les membres déjà inscrits (même numéro, ou même nom et même père) sont signalés et ne sont pas inscrits deux fois.", "" }
        };
        return new FichierExcel()
            .Feuille("Membres", Colonnes, [])
            .Feuille("Mode d'emploi", ["Inscription des membres", ""], aide)
            .Produire();
    }

    /// <summary>Lit le fichier et vérifie chaque ligne, sans rien enregistrer.</summary>
    internal static List<(LigneImport Ligne, Membre? Membre)> Analyser(byte[] fichier, IReadOnlyList<Membre> inscrits, DateOnly aujourdhui)
    {
        var lignes = LecteurExcel.Lire(fichier);
        var indexEntete = lignes.FindIndex(l => l.Count(x => Cle(x) is "prenom" or "nom" or "telephone") >= 2);
        if (indexEntete < 0)
            throw new ErreurMetier("La ligne des titres est introuvable. Utilisez le modèle : Prénom, Nom, Nom du père, Téléphone, Pays…");
        var entete = lignes[indexEntete];
        var colonnes = new Dictionary<string, int>();
        for (var i = 0; i < entete.Length; i++)
            if (Cle(entete[i]) is { Length: > 0 } cle && !colonnes.ContainsKey(cle)) colonnes[cle] = i;
        var manquantes = new[] { ("prenom", "Prénom"), ("nom", "Nom"), ("telephone", "Téléphone"), ("pays", "Pays"), ("commune", "Commune ou ville"), ("cotisation", "Cotisation mensuelle") }
            .Where(x => !colonnes.ContainsKey(x.Item1)).Select(x => x.Item2).ToList();
        if (manquantes.Count > 0) throw new ErreurMetier($"Colonne absente du fichier : {string.Join(", ", manquantes)}. Utilisez le modèle.");

        var resultat = new List<(LigneImport, Membre?)>();
        var vus = new List<Membre>();
        static string Fin(string t) => Texte.Chiffres(t) is { Length: >= 8 } n ? n[^8..] : "";
        for (var i = indexEntete + 1; i < lignes.Count; i++)
        {
            var l = lignes[i];
            string V(string cle) => colonnes.TryGetValue(cle, out var c) && c < l.Length ? l[c].Trim() : "";
            if (colonnes.Values.All(c => c >= l.Length || string.IsNullOrWhiteSpace(l[c]))) continue; // ligne vide
            var m = new Membre
            {
                Prenom = V("prenom"), Nom = V("nom"), NomPere = V("pere"), Telephone = V("telephone"), Pays = V("pays"),
                Quartier = V("quartier"), Commune = V("commune"), Courriel = V("courriel"),
                Langue = Texte.Simplifier(V("langue")) is "en" or "anglais" or "english" ? "en" : "fr",
                SansWhatsapp = Texte.Simplifier(V("sms")) is "oui" or "o" or "yes" or "y" or "x" or "1" or "vrai" or "true"
            };
            var erreur = "";
            try
            {
                if (m.NomPere == "") throw new ErreurMetier("Écrivez le nom du père.");
                var date = V("date");
                m.DateInscription = date == "" ? aujourdhui : LecteurExcel.Date(date) ?? throw new ErreurMetier($"Date d'inscription illisible : « {date} ». Écrivez-la ainsi : 2017-01-01.");
                var cotisation = V("cotisation");
                if (cotisation == "") throw new ErreurMetier("Écrivez la cotisation mensuelle (0 si le membre est exempté).");
                m.CotisationMensuelle = Montant.Lire(cotisation);
                if (!ListePays.EstGuinee(m.Pays) && !m.Telephone.TrimStart().StartsWith('+') && !m.Telephone.TrimStart().StartsWith("00", StringComparison.Ordinal)
                    && ListePays.Indicatif(m.Pays) is not null && Texte.NumeroInternational(m.Telephone, m.Pays) is { } complet)
                    m.Telephone = "+" + complet; // « 06 12 34 56 78 » en France devient « +33612345678 »
                MembreService.Verifier(m, aujourdhui);
                if (inscrits.Concat(vus).FirstOrDefault(x => Fin(m.Telephone) != "" && Fin(x.Telephone) == Fin(m.Telephone)) is { } memeNumero)
                    throw new ErreurMetier(memeNumero.Code == "" ? $"Même numéro qu'une ligne plus haut ({memeNumero.NomComplet})."
                        : $"Déjà inscrit avec ce numéro : {memeNumero.Code} {memeNumero.NomComplet}.");
                if (inscrits.Concat(vus).FirstOrDefault(x => Texte.Simplifier(x.NomComplet) == Texte.Simplifier(m.NomComplet)
                    && (x.NomPere == "" || Texte.Simplifier(x.NomPere) == Texte.Simplifier(m.NomPere))) is { } memeNom)
                    throw new ErreurMetier(memeNom.Code == "" ? $"Même nom et même père qu'une ligne plus haut."
                        : $"Déjà inscrit : {memeNom.Code} {memeNom.NomComplet}.");
                vus.Add(m);
            }
            catch (ErreurMetier e) { erreur = e.Message; }
            resultat.Add((new LigneImport(i + 1, m.Prenom, m.Nom, m.NomPere, m.Telephone, m.Pays, m.Commune, m.CotisationMensuelle, erreur), erreur == "" ? m : null));
        }
        if (resultat.Count == 0) throw new ErreurMetier("Aucun membre dans le fichier : remplissez une ligne par membre sous la ligne des titres.");
        if (resultat.Count > 2000) throw new ErreurMetier("Trop de membres dans un seul fichier (2 000 au plus).");
        return resultat;
    }
}

internal sealed partial class MembreService
{
    public List<LigneImport> LireImport(byte[] fichier) =>
        ModeleInscription.Analyser(fichier, Lister(true), c.Aujourdhui).Select(x => x.Ligne).ToList();

    public int Importer(byte[] fichier)
    {
        var bons = ModeleInscription.Analyser(fichier, Lister(true), c.Aujourdhui).Where(x => x.Membre is not null).Select(x => x.Membre!).ToList();
        if (bons.Count == 0) throw new ErreurMetier("Aucune ligne ne peut être inscrite : corrigez les erreurs dans le fichier.");
        var id = ProchainNumero(c.Bd);
        var requetes = new List<Requete>();
        foreach (var m in bons)
        {
            (m.Id, m.Code) = (id, CodePour(m.Nom, id));
            id++;
            requetes.Add(new Requete(
                """
                INSERT INTO membre (id, code, prenom, nom, telephone, courriel, quartier, commune, pays, date_inscription, cotisation_cents, sans_whatsapp, langue, nom_pere)
                VALUES ($id, $code, $prenom, $nom, $tel, $courriel, $quartier, $commune, $pays, $inscription, $cotisation, $sms, $langue, $pere)
                """,
                ("$id", m.Id), ("$code", m.Code), ("$prenom", m.Prenom), ("$nom", m.Nom), ("$tel", m.Telephone), ("$courriel", m.Courriel),
                ("$quartier", m.Quartier), ("$commune", m.Commune), ("$pays", m.Pays), ("$inscription", Iso(m.DateInscription)),
                ("$cotisation", Montant.EnCents(m.CotisationMensuelle)), ("$sms", m.SansWhatsapp ? 1 : 0), ("$langue", m.Langue), ("$pere", m.NomPere)));
        }
        c.Executer("Inscription depuis Excel", $"{bons.Count} membres : {string.Join(", ", bons.Take(40).Select(m => $"{m.Code} {m.NomComplet}"))}{(bons.Count > 40 ? "…" : "")}", requetes);
        return bons.Count;
    }
}
