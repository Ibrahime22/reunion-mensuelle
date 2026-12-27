using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public sealed class MembresVM : Page
{
    private string _recherche = "";
    private bool _avecAnciens;
    private Membre? _selection;
    private List<Membre> _tous = [];

    public MembresVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        NouveauCommande = Cmd(Nouveau);
        EnregistrerCommande = Cmd(Enregistrer);
        EnregistrerCotisationCommande = Cmd(EnregistrerCotisation);
        DepartCommande = Cmd(Depart);
        ReintegrerCommande = Cmd(() => { if (_selection is { } m) { Services.Membres.Reintegrer(m.Id); Recharger(m.Id); } });
        DossierCommande = Cmd(() => { if (_selection is { } m) Dialogue.OuvrirDossier(new DossierVM(Services, Dialogue, m, Parametres)); });
        ChangerPhotoCommande = Cmd(ChangerPhoto);
        RetirerPhotoCommande = Cmd(RetirerPhoto);
        MotDePasseCommande = Cmd(DonnerMotDePasse);
        InviterCommande = Cmd(Inviter);
        AccepterCommande = Cmd<Inscription>(Accepter);
        RefuserCommande = Cmd<Inscription>(Refuser);
        AccepterDemandeCommande = Cmd<DemandeAffichee>(AccepterDemande);
        RefuserDemandeCommande = Cmd<DemandeAffichee>(RefuserDemande);
        ImporterCommande = Cmd(Importer);
        ListePdfCommande = Cmd(() => Dialogue.EnregistrerFichier($"liste-membres-{Aujourdhui.Year}.pdf", DocumentsReunion.ListeMembres(Services, Aujourdhui.Year), true));
        ListeExcelCommande = Cmd(() => Dialogue.EnregistrerFichier($"liste-membres-{Aujourdhui.Year}.xlsx", DocumentsReunion.ClasseurMembres(Services, Aujourdhui.Year), true));
        ModeleCommande = Cmd(() => Dialogue.EnregistrerFichier("modele-inscription-membres.xlsx", ModeleInscription.Produire(Parametres), true));
    }

    // ---------- Version 6.3 : inscription depuis Excel, liste imprimable, pays ----------

    public ICommand ImporterCommande { get; }
    public ICommand ModeleCommande { get; }
    public ICommand ListePdfCommande { get; }
    public ICommand ListeExcelCommande { get; }
    /// <summary>Pays proposés : on peut aussi en écrire un autre.</summary>
    public IReadOnlyList<string> PaysProposes { get; } = ListePays.Proposes.Select(p => p.Nom).ToList();

    private void Importer()
    {
        if (Dialogue.ChoisirFichier("xlsx") is not { } fichier) return;
        var lignes = Services.Membres.LireImport(fichier);
        var bonnes = lignes.Count(l => l.Valide);
        var erreurs = lignes.Where(l => !l.Valide).Take(15).Select(l => $"Ligne {l.Ligne} ({(l.NomComplet == "" ? "sans nom" : l.NomComplet)}) : {l.Erreur}").ToList();
        var detail = erreurs.Count == 0 ? "Toutes les lignes sont correctes."
            : $"Ces lignes ne seront pas inscrites :\n{string.Join("\n", erreurs)}{(lignes.Count(l => !l.Valide) > 15 ? "\n…" : "")}";
        if (bonnes == 0)
        {
            Dialogue.Information($"Aucune ligne ne peut être inscrite.\n\n{detail}\n\nCorrigez le fichier, puis importez-le de nouveau.");
            return;
        }
        if (!Dialogue.Confirmer($"Inscrire {bonnes} membre{(bonnes > 1 ? "s" : "")} depuis ce fichier ?\n\n{detail}")) return;
        var nombre = Services.Membres.Importer(fichier);
        Recharger(0);
        Dialogue.Information($"{nombre} membre{(nombre > 1 ? "s inscrits" : " inscrit")}. Chacun a reçu son identifiant.");
    }

    // ---------- Demandes envoyées par les membres depuis leur espace ----------

    public ICommand AccepterDemandeCommande { get; }
    public ICommand RefuserDemandeCommande { get; }
    public IReadOnlyList<DemandeAffichee> Demandes { get; private set; } = [];
    public bool ADemandes => Demandes.Count > 0;
    public string TitreDemandes => Demandes.Count > 1 ? $"Demandes des membres ({Demandes.Count})" : "Demande d'un membre";
    /// <summary>Motif écrit avant de cliquer sur « Refuser » : le membre le voit dans son espace.</summary>
    public string MotifRefus { get; set; } = "";

    private static string Periode(DateOnly de, DateOnly a) =>
        de == a ? Calendrier.MoisAnnee(de.Year, de.Month) : $"{Calendrier.MoisAnnee(de.Year, de.Month)} à {Calendrier.MoisAnnee(a.Year, a.Month)}";

    private void ChargerDemandes()
    {
        var dev = Parametres.Devise;
        var liste = new List<DemandeAffichee>();
        liste.AddRange(Services.Cotisations.ListerPaiementsDeclares().Select(p => new DemandeAffichee("Paiement", p.Id,
            $"{p.NomComplet} ({p.Code}) : paiement de {Montant.Afficher(p.Montant, dev)} pour {Periode(p.PremierMois, p.DernierMois)}",
            $"{p.Operateur}, référence {p.Reference}, payé le {Calendrier.DateLongue(p.Date)}. Vérifiez qu'il est bien arrivé avant de confirmer.",
            "Confirmer le paiement", ARole(Role.Tresorier))));
        liste.AddRange(Services.Reunions.ListerAbsencesAnnoncees().Select(a => new DemandeAffichee("Absence", a.Id,
            $"{a.NomComplet} ({a.Code}) : absent à la réunion du {Calendrier.DateLongue(a.DateReunion)}", $"Raison : {a.Motif}", "Excuser l'absence", ARole(Role.Secretaire))));
        liste.AddRange(Services.Membres.ListerCorrections().Select(c =>
        {
            var m = _tous.FirstOrDefault(x => x.Id == c.MembreId);
            var n = c.Nouvelles;
            var changements = new[] { ("Téléphone", m?.Telephone, n.Telephone), ("Courriel", m?.Courriel, n.Courriel), ("Quartier", m?.Quartier, n.Quartier),
                ("Commune", m?.Commune, n.Commune), ("Pays", m?.Pays, n.Pays) }.Where(x => (x.Item2 ?? "") != x.Item3).Select(x => $"{x.Item1} : {x.Item2} → {x.Item3}");
            return new DemandeAffichee("Correction", c.Id, $"{c.NomComplet} ({c.Code}) : correction de ses coordonnées",
                string.Join(" ; ", changements.DefaultIfEmpty("Langue ou WhatsApp")), "Mettre la fiche à jour", ARole(Role.Secretaire));
        }));
        Demandes = liste;
        Notifier(nameof(Demandes)); Notifier(nameof(ADemandes)); Notifier(nameof(TitreDemandes));
    }

    private void AccepterDemande(DemandeAffichee d)
    {
        switch (d.Genre)
        {
            case "Paiement":
                if (!Dialogue.Confirmer($"{d.Titre}\n\n{d.Detail}\n\nConfirmer ce paiement ? Les versements et le reçu seront enregistrés.")) return;
                Services.Cotisations.ConfirmerPaiement(d.Id);
                break;
            case "Absence": Services.Reunions.AccepterAbsence(d.Id); break;
            default: Services.Membres.AccepterCorrection(d.Id); break;
        }
        Recharger(_selection?.Id);
    }

    private void RefuserDemande(DemandeAffichee d)
    {
        if (string.IsNullOrWhiteSpace(MotifRefus)) { Dialogue.Erreur("Écrivez d'abord le motif du refus, en haut du bloc : le membre le verra dans son espace."); return; }
        if (!Dialogue.Confirmer($"Refuser cette demande ?\n\n{d.Titre}\nMotif : {MotifRefus.Trim()}")) return;
        switch (d.Genre)
        {
            case "Paiement": Services.Cotisations.RefuserPaiement(d.Id, MotifRefus.Trim()); break;
            case "Absence": Services.Reunions.RefuserAbsence(d.Id, MotifRefus.Trim()); break;
            default: Services.Membres.RefuserCorrection(d.Id, MotifRefus.Trim()); break;
        }
        MotifRefus = "";
        Notifier(nameof(MotifRefus));
        Recharger(_selection?.Id);
    }

    public ICommand ChangerPhotoCommande { get; }
    public ICommand RetirerPhotoCommande { get; }
    public ICommand MotDePasseCommande { get; }
    public ICommand InviterCommande { get; }
    public ICommand AccepterCommande { get; }
    public ICommand RefuserCommande { get; }

    public override string Titre => "Membres";
    public override bool PeutEcrire => ARole(Role.Secretaire);
    public ICommand NouveauCommande { get; }
    public ICommand EnregistrerCommande { get; }
    public ICommand EnregistrerCotisationCommande { get; }
    public ICommand DepartCommande { get; }
    public ICommand ReintegrerCommande { get; }
    public ICommand DossierCommande { get; }

    public IReadOnlyList<Membre> Liste { get; private set; } = [];
    public string Compte => Liste.Count > 1 ? $"{Liste.Count} membres" : $"{Liste.Count} membre";

    public string Recherche
    {
        get => _recherche;
        set { if (Definir(ref _recherche, value)) Filtrer(); }
    }

    public bool AvecAnciens
    {
        get => _avecAnciens;
        set { if (Definir(ref _avecAnciens, value)) Essayer(() => Recharger(_selection?.Id)); }
    }

    public Membre? Selection
    {
        get => _selection;
        set
        {
            // La grille remet la sélection à null quand la liste est filtrée : on garde alors la fiche ouverte.
            if (value is null || ReferenceEquals(value, _selection)) return;
            _selection = value;
            Remplir(value);
        }
    }

    // ---------- Fiche ----------

    public string TitreFiche => _selection is null ? "Nouvelle inscription" : _selection.NomComplet;
    public string CodeFiche => _selection is null ? "L'identifiant sera attribué à l'inscription." : $"Identifiant : {_selection.Code}";
    public string TexteEnregistrer => _selection is null ? "Inscrire le membre" : "Enregistrer";
    public bool ASelection => _selection is not null;
    /// <summary>Le trésorier modifie la cotisation d'un membre, sans toucher au reste de la fiche.</summary>
    public bool CotisationSeule => !PeutEcrire && ARole(Role.Tresorier) && ASelection;
    public bool CotisationModifiable => PeutEcrire || CotisationSeule;
    public bool PeutPartir => _selection is { EstActif: true };
    public bool PeutRevenir => _selection is { EstActif: false };
    public string InfoDepart => _selection?.DateDepart is { } d ? $"A quitté le groupe le {Calendrier.DateCourte(d)}." : "";

    public string Prenom { get; set; } = "";
    public string Nom { get; set; } = "";
    public string Telephone { get; set; } = "";
    public string Courriel { get; set; } = "";
    public bool SansWhatsapp { get; set; }
    /// <summary>0 : français, 1 : anglais (langue des messages et de la page du membre).</summary>
    public int IndexLangue { get; set; }
    public IReadOnlyList<string> Langues { get; } = ["Français", "Anglais"];
    public string Quartier { get; set; } = "";
    public string Commune { get; set; } = "";
    public string Pays { get; set; } = "";
    public DateTime? DateInscription { get; set; }
    public string Cotisation { get; set; } = "";
    public string LibelleCotisation => $"Cotisation mensuelle ({Parametres.Devise})";
    public string NomPere { get; set; } = "";
    public string LibelleNomPere => _selection is null ? "Nom du père" : "Nom du père (conseillé)";

    // ---------- Photo et compte (version 6.1) ----------

    /// <summary>Photo du membre choisi (WPF affiche directement les octets d'une image).</summary>
    public byte[]? Photo { get; private set; }
    public bool APhoto => Photo is not null;
    public bool PeutChangerPhoto => PeutEcrire && ASelection;
    public bool PeutRetirerPhoto => PeutChangerPhoto && APhoto;
    public string EtatCompte => _selection switch
    {
        null => "",
        { EstActif: false } => "",
        { ACompte: true } => $"Compte activé : il se connecte à son espace avec l'identifiant {_selection.Code} et son mot de passe.",
        _ => "Compte pas encore activé : envoyez-lui son lien personnel depuis le site, ou donnez-lui un mot de passe provisoire."
    };
    /// <summary>Seul le président donne un mot de passe provisoire (oublié, ou membre sans smartphone).</summary>
    public bool PeutDonnerMotDePasse => Services.Moi.Role == Role.President && _selection is { EstActif: true };

    // ---------- Inscriptions en ligne ----------

    public IReadOnlyList<Inscription> Inscriptions { get; private set; } = [];
    public bool AInscriptions => Inscriptions.Count > 0;
    public string TitreInscriptions => Inscriptions.Count > 1 ? $"Inscriptions à valider ({Inscriptions.Count})" : "Inscription à valider";
    public string CotisationInscription { get; set; } = "";
    /// <summary>Le lien d'inscription n'a de sens qu'avec un serveur joignable par les téléphones.</summary>
    public bool PeutInviter => PeutEcrire && Services.AdresseSite is not null;
    public string NomInvite { get; set; } = "";
    public string TelephoneInvite { get; set; } = "";

    protected override void Charger() => Recharger(_selection?.Id);

    private void Recharger(long? idSelection)
    {
        _tous = Services.Membres.Lister(AvecAnciens);
        Inscriptions = PeutEcrire ? Services.Membres.ListerInscriptions() : [];
        if (Inscriptions.Count > 0 && CotisationInscription == "")
            CotisationInscription = Montant.Nombre(_tous.Where(m => m.EstActif).GroupBy(m => m.CotisationMensuelle).OrderByDescending(g => g.Count()).FirstOrDefault()?.Key ?? 0);
        ChargerDemandes();
        _selection = _tous.FirstOrDefault(m => m.Id == idSelection);
        Filtrer();
        if (_selection is null) Nouveau(); else Remplir(_selection);
    }

    private void Filtrer()
    {
        // Dans l'ordre d'inscription : les premiers inscrits en haut, le dernier en bas.
        Liste = _tous.OrderBy(m => m.DateInscription).ThenBy(m => m.Id).Where(m => Texte.Contient(
            $"{m.Code} {m.NomComplet} {m.NomPere} {m.Telephone} {Texte.Chiffres(m.Telephone)} {m.Quartier} {m.Commune} {m.Pays}", Recherche)).ToList();
        Notifier(nameof(Liste));
        Notifier(nameof(Compte));
        Notifier(nameof(Selection));
    }

    private void Nouveau()
    {
        _selection = null;
        Remplir(new Membre { DateInscription = Aujourdhui });
        Cotisation = ""; // le montant est propre à chaque membre : il doit être écrit à l'inscription
        Notifier(nameof(Cotisation));
    }

    private void Remplir(Membre m)
    {
        (Prenom, Nom, Telephone, Courriel, SansWhatsapp) = (m.Prenom, m.Nom, m.Telephone, m.Courriel, m.SansWhatsapp);
        (Quartier, Commune, Pays, NomPere) = (m.Quartier, m.Commune, m.Pays, m.NomPere);
        Photo = m.Id != 0 && m.APhoto ? Services.Membres.LirePhoto(m.Id) : null;
        IndexLangue = m.Langue == "en" ? 1 : 0;
        DateInscription = EnDateTime(m.DateInscription);
        Cotisation = Montant.Nombre(m.CotisationMensuelle);
        NotifierTout();
    }

    private void Enregistrer()
    {
        var nouveau = _selection is null;
        var membre = new Membre
        {
            Id = _selection?.Id ?? 0, Prenom = Prenom, Nom = Nom, Telephone = Telephone, Courriel = Courriel, SansWhatsapp = SansWhatsapp, Langue = IndexLangue == 1 ? "en" : "fr",
            Quartier = Quartier, Commune = Commune, Pays = Pays, NomPere = NomPere,
            DateInscription = EnDate(DateInscription),
            CotisationMensuelle = LireCotisation()
        };
        if (nouveau && string.IsNullOrWhiteSpace(NomPere))
            throw new ErreurMetier("Écrivez le nom du père : il distingue deux membres qui portent le même nom.");
        if (nouveau && Services.Membres.Doublons(0, Prenom, Nom, Telephone) is { Count: > 0 } doublons
            && !Dialogue.Confirmer("Un membre semble déjà inscrit avec ce nom ou ce numéro :\n\n"
                + string.Join("\n", doublons.Take(5).Select(d => $"{d.Code}  {d.NomComplet}, {d.Telephone}" + (d.EstActif ? "" : " (ancien membre)")))
                + "\n\nInscrire quand même ?")) return;
        var enregistre = Services.Membres.Enregistrer(membre);
        // Après une inscription, la fiche redevient vide pour saisir la personne suivante.
        Recharger(nouveau ? null : enregistre.Id);
        if (nouveau) Dialogue.Information($"Inscription enregistrée : {enregistre.NomComplet}.\n\nIdentifiant : {enregistre.Code}");
    }

    private decimal LireCotisation() => string.IsNullOrWhiteSpace(Cotisation)
        ? throw new ErreurMetier("Écrivez le montant de la cotisation mensuelle de ce membre (0 s'il est exempté).")
        : Montant.Lire(Cotisation);

    private void EnregistrerCotisation()
    {
        if (_selection is not { } m) return;
        Services.Membres.ModifierCotisation(m.Id, LireCotisation());
        Recharger(m.Id);
        Dialogue.Information($"La cotisation de {m.NomComplet} est enregistrée. Le nouveau montant vaut à partir du mois en cours.");
    }

    private void ChangerPhoto()
    {
        if (_selection is not { } m || Dialogue.ChoisirPhoto() is not { } image) return;
        Services.Membres.ChangerPhoto(m.Id, image);
        Recharger(m.Id);
    }

    private void RetirerPhoto()
    {
        if (_selection is not { } m || !Dialogue.Confirmer($"Retirer la photo de {m.NomComplet} ?")) return;
        Services.Membres.SupprimerPhoto(m.Id);
        Recharger(m.Id);
    }

    private void DonnerMotDePasse()
    {
        if (_selection is not { } m) return;
        if (!Dialogue.Confirmer($"Donner un mot de passe provisoire à {m.NomComplet} ?\n\nSes téléphones déjà connectés seront déconnectés ; il choisira ensuite son propre mot de passe.")) return;
        var motDePasse = Services.Membres.ReinitialiserMotDePasse(m.Id);
        var lien = Services.AdresseSite is { } site ? site + "membre.html" : "";
        Dialogue.Copier(Rappels.MotDePasse(Parametres, m, motDePasse, lien));
        Recharger(m.Id);
        Dialogue.Information($"Mot de passe provisoire de {m.NomComplet} :\n\nIdentifiant : {m.Code}\nMot de passe : {motDePasse}\n\nLe message est copié : collez-le dans WhatsApp ou un SMS. Il ne sera plus affiché.");
    }

    private void Inviter()
    {
        var invitation = Services.Membres.Inviter(NomInvite, TelephoneInvite);
        var lien = $"{Services.AdresseSite}membre.html#i={invitation.Lien}";
        var message = Rappels.InscriptionEnLigne(Parametres, invitation.Nom, lien);
        Dialogue.Copier(message);
        (NomInvite, TelephoneInvite) = ("", "");
        Notifier(nameof(NomInvite)); Notifier(nameof(TelephoneInvite));
        if (Texte.NumeroInternational(invitation.Telephone, "Guinée") is not null)
            Dialogue.OuvrirLien(Rappels.LienWhatsApp(invitation.Telephone, "Guinée", message));
        Dialogue.Information($"Lien d'inscription créé, valable jusqu'au {Calendrier.DateCourte(invitation.Expire)} pour une seule inscription.\n\nLe message est copié : collez-le dans WhatsApp ou un SMS s'il ne s'est pas ouvert.");
    }

    private void Accepter(Inscription i)
    {
        var doublons = Services.Membres.Doublons(0, i.Prenom, i.Nom, i.Telephone);
        if (!Dialogue.Confirmer($"Accepter l'inscription de {i.NomComplet} (fils ou fille de {i.NomPere}) ?\n\nIdentifiant : {i.Code}\nCotisation mensuelle : {CotisationInscription} {Parametres.Devise}"
            + (doublons.Count > 0 ? $"\n\nAttention, même nom qu'un membre déjà inscrit : {string.Join(", ", doublons.Take(3).Select(d => $"{d.Code} {d.NomComplet}"))}." : ""))) return;
        var m = Services.Membres.AccepterInscription(i.Id, string.IsNullOrWhiteSpace(CotisationInscription) ? 0 : Montant.Lire(CotisationInscription));
        Recharger(m.Id);
        Dialogue.Information($"{m.NomComplet} est membre, avec l'identifiant {m.Code}. Il peut se connecter tout de suite avec le mot de passe qu'il a choisi.");
    }

    private void Refuser(Inscription i)
    {
        if (!Dialogue.Confirmer($"Refuser l'inscription de {i.NomComplet} ?\n\nSon identifiant et son mot de passe ne fonctionneront pas.")) return;
        Services.Membres.RefuserInscription(i.Id, "");
        Recharger(_selection?.Id);
    }

    private void Depart()
    {
        if (_selection is not { } m) return;
        if (!Dialogue.Confirmer($"{m.NomComplet} quitte le groupe ?\n\nSes présences et ses cotisations passées sont conservées.")) return;
        Services.Membres.MarquerDepart(m.Id);
        Recharger(m.Id);
    }
}

public sealed record LigneCompte(LigneCotisation L, string Devise)
{
    public string Mois => Calendrier.MoisAnnee(L.Annee, L.Mois);
    public string Du => Montant.Afficher(L.Du, Devise);
    public string Paye => Montant.Afficher(L.Paye, Devise);
    public string Statut => L.Statut;
}

public sealed record LigneVersement(Versement V, string Devise)
{
    public string Date => Calendrier.DateCourte(V.Date);
    public string Mois => Calendrier.MoisAnnee(V.Annee, V.Mois);
    public string Montant => Core.Montant.Afficher(V.Montant, Devise);
    public string Mode => V.Mode;
    public string Auteur => V.Auteur;
    public string Etat => V.Annule ? "Annulé" : "Valide";
    public bool Valide => !V.Annule;
}

public sealed record LignePresenceHistorique(PresenceHistorique P)
{
    public string Date => Calendrier.DateLongue(P.Date);
    public string Statut => P.Statut switch { StatutPresence.Present => "Présent", StatutPresence.Excuse => "Excusé", _ => "Absent" };
    public string Motif => P.Motif;
}

/// <summary>Dossier complet d'un membre : compte, versements et présences.</summary>
public sealed class DossierVM : Ecran
{
    private readonly Membre _membre;
    private readonly Parametres _parametres;

    public DossierVM(Services services, IDialogue dialogue, Membre membre, Parametres parametres) : base(services, dialogue)
    {
        (_membre, _parametres) = (membre, parametres);
        VerserCommande = Cmd(Verser);
        RecuCommande = Cmd<LigneVersement>(Recu);
        AnnulerCommande = Cmd<LigneVersement>(Annuler);
        PayerAmendeCommande = Cmd<LigneAmende>(a =>
        {
            if (!Dialogue.Confirmer($"Encaisser l'amende de {a.Montant} ({a.Motif}), payée le {Calendrier.DateCourte(EnDate(DateVersement))} par {Mode} ?")) return;
            Services.Caisse.PayerAmende(a.A.Id, EnDate(DateVersement), Mode);
            Charger();
        });
        RembourserCommande = Cmd<LignePret>(p =>
        {
            var montant = Montant.Lire(MontantRemboursement);
            if (!Dialogue.Confirmer($"Enregistrer un remboursement de {Montant.Afficher(montant, _parametres.Devise)} sur le prêt de {p.Montant} ?")) return;
            Services.Caisse.Rembourser(p.P.Id, EnDate(DateVersement), montant);
            MontantRemboursement = "";
            Charger();
        });
        AccorderPretCommande = Cmd(() =>
        {
            if (!int.TryParse(MoisPret, out var mois)) throw new ErreurMetier("Écrivez le nombre de mois, par exemple 6.");
            var montant = Montant.Lire(MontantPret);
            if (!Dialogue.Confirmer($"Prêter {Montant.Afficher(montant, _parametres.Devise)} à {_membre.NomComplet}, remboursés en {mois} mois ?\n\nL'argent sort de la caisse.")) return;
            Services.Caisse.AccorderPret(_membre.Id, EnDate(DateVersement), montant, mois, MotifPret);
            (MontantPret, MotifPret) = ("", "");
            Charger();
        });
        Annees = Enumerable.Range(parametres.PremiereUtilisation.Year, Aujourdhui.Year + 3 - parametres.PremiereUtilisation.Year).ToList();
        DateVersement = EnDateTime(Aujourdhui);
        Essayer(() => { Charger(); ProposerPeriode(); });
    }

    public ICommand VerserCommande { get; }
    public ICommand RecuCommande { get; }
    public ICommand AnnulerCommande { get; }
    public ICommand PayerAmendeCommande { get; }
    public ICommand RembourserCommande { get; }
    public ICommand AccorderPretCommande { get; }
    public IReadOnlyList<LigneAmende> Amendes { get; private set; } = [];
    public IReadOnlyList<LignePret> Prets { get; private set; } = [];
    /// <summary>Référence de la transaction Orange Money ou Mobile Money (facultative).</summary>
    public string Reference { get; set; } = "";
    public string MontantRemboursement { get; set; } = "";
    public string MontantPret { get; set; } = "";
    public string MoisPret { get; set; } = "6";
    public string MotifPret { get; set; } = "";

    public string Titre => $"{_membre.NomComplet} ({_membre.Code})";
    public string Coordonnees => string.Join(", ", new[] { _membre.Telephone, _membre.Quartier, _membre.Commune, _membre.Pays }.Where(x => x != ""));
    public string Inscription => $"Membre depuis le {Calendrier.DateLongue(_membre.DateInscription)}"
        + (_membre.DateDepart is { } d ? $", parti le {Calendrier.DateLongue(d)}" : "");
    public bool PeutEncaisser => ARole(Role.Tresorier);

    public IReadOnlyList<LigneCompte> Compte { get; private set; } = [];
    public IReadOnlyList<LigneVersement> Versements { get; private set; } = [];
    public IReadOnlyList<LignePresenceHistorique> Presences { get; private set; } = [];
    public string ResumeRetard { get; private set; } = "";
    public string ResumePaye { get; private set; } = "";
    public string ResumePresences { get; private set; } = "";

    public IReadOnlyList<string> NomsMois { get; } = Enumerable.Range(1, 12).Select(Calendrier.NomMois).ToList();
    public IReadOnlyList<int> Annees { get; }
    public IReadOnlyList<string> ModesPaiement => Modes;
    /// <summary>Durées proposées pour un paiement d'avance (0 : choisir les mois soi-même).</summary>
    public IReadOnlyList<string> Durees { get; } = ["Choisir les mois", "1 mois", "2 mois", "3 mois", "4 mois", "6 mois", "12 mois", $"Toute l'année {DateTime.Today.Year + 1}", "24 mois"];
    private static readonly int[] MoisDesDurees = [0, 1, 2, 3, 4, 6, 12, -1, 24];
    private int _duree;
    public int Duree
    {
        get => _duree;
        set
        {
            _duree = value;
            if (value <= 0 || value >= MoisDesDurees.Length) return;
            if (MoisDesDurees[value] == -1) (DeMois, DeAnnee, AMois, AAnnee) = (0, Aujourdhui.Year + 1, 11, Aujourdhui.Year + 1);
            else
            {
                var debut = PremierAPayer();
                var fin = Calendrier.DepuisPeriode(Calendrier.Periode(debut.Annee, debut.Mois) + MoisDesDurees[value] - 1);
                (DeMois, DeAnnee, AMois, AAnnee) = (debut.Mois - 1, debut.Annee, fin.Mois - 1, fin.Annee);
            }
            NotifierTout();
        }
    }

    /// <summary>Le plus ancien mois dû, sinon le mois qui suit le dernier mois payé d'avance, sinon le mois courant.</summary>
    private (int Annee, int Mois) PremierAPayer()
    {
        if (Compte.LastOrDefault(l => l.L.Reste > 0)?.L is { } du) return (du.Annee, du.Mois);
        var dernier = Compte.Select(l => l.L).Where(l => l.Paye > 0 && l.Reste == 0).Select(l => Calendrier.Periode(l.Annee, l.Mois)).DefaultIfEmpty(0).Max();
        return dernier >= Calendrier.Periode(Aujourdhui) ? Calendrier.DepuisPeriode(dernier + 1) : (Aujourdhui.Year, Aujourdhui.Month);
    }

    /// <summary>Les réunions couvertes par la période choisie, avec leurs dates.</summary>
    private string ReunionsCouvertes(DateOnly de, DateOnly a)
    {
        var dates = DocumentsReunion.DatesReunions(Services);
        var n = Calendrier.Periode(a) - Calendrier.Periode(de) + 1;
        return n == 1 ? $"Réunion du {Calendrier.DateLongue(dates(de.Year, de.Month))}."
            : $"{n} réunions, de celle du {Calendrier.DateLongue(dates(de.Year, de.Month))} à celle du {Calendrier.DateLongue(dates(a.Year, a.Month))}.";
    }

    public int DeMois { get; set; }
    public int DeAnnee { get; set; }
    public int AMois { get; set; }
    public int AAnnee { get; set; }
    public DateTime? DateVersement { get; set; }
    public string Mode { get; set; } = Modes[0];

    private void Charger()
    {
        var compte = Services.Cotisations.LireCompte(_membre.Id);
        Compte = compte.AsEnumerable().Reverse().Select(l => new LigneCompte(l, _parametres.Devise)).ToList();
        Versements = Services.Cotisations.ListerVersements(_membre.Id).Select(v => new LigneVersement(v, _parametres.Devise)).ToList();
        Presences = Services.Membres.LirePresences(_membre.Id).Select(p => new LignePresenceHistorique(p)).ToList();
        Amendes = Services.Caisse.ListerAmendes(_membre.Id).Select(a => new LigneAmende(a, _parametres.Devise)).ToList();
        Prets = Services.Caisse.ListerPrets(_membre.Id).Select(p => new LignePret(p, _parametres.Devise)).ToList();
        var dus = compte.Where(l => l.Reste > 0).ToList();
        ResumeRetard = dus.Count == 0 ? "À jour" : $"{Montant.Afficher(dus.Sum(l => l.Reste), _parametres.Devise)} ({dus.Count} mois)";
        ResumePaye = Montant.Afficher(compte.Sum(l => l.Paye), _parametres.Devise);
        ResumePresences = $"{Presences.Count(p => p.P.Statut == StatutPresence.Present)} sur {Presences.Count}";
        NotifierTout();
    }

    /// <summary>Propose de régler tout le retard : du plus ancien mois dû au mois courant.</summary>
    private void ProposerPeriode()
    {
        var premier = Compte.LastOrDefault(l => l.L.Reste > 0)?.L;
        (DeMois, DeAnnee) = premier is null ? (Aujourdhui.Month - 1, Aujourdhui.Year) : (premier.Mois - 1, premier.Annee);
        (AMois, AAnnee) = (Aujourdhui.Month - 1, Aujourdhui.Year);
        NotifierTout();
    }

    private void Verser()
    {
        var (de, a) = (new DateOnly(DeAnnee, DeMois + 1, 1), new DateOnly(AAnnee, AMois + 1, 1));
        if (de > a) throw new ErreurMetier("Le premier mois doit être avant le dernier.");
        if (!Dialogue.Confirmer($"Enregistrer le paiement complet de {_membre.NomComplet}, de {Calendrier.MoisAnneeMinuscule(de.Year, de.Month)} à {Calendrier.MoisAnneeMinuscule(a.Year, a.Month)} ?\n\n{ReunionsCouvertes(de, a)}")) return;
        var versements = Services.Cotisations.EncaisserPeriode(_membre.Id, de, a, EnDate(DateVersement), Mode, Mode == "Comptant" ? "" : Reference);
        Reference = "";
        Charger();
        ProposerPeriode();
        var dernier = versements.MaxBy(v => v.Annee * 12 + v.Mois)!;
        var jusqua = Calendrier.DateLongue(DocumentsReunion.DatesReunions(Services)(dernier.Annee, dernier.Mois));
        if (Dialogue.Confirmer($"Paiement enregistré : {Montant.Afficher(versements.Sum(v => v.Montant), _parametres.Devise)} pour {versements.Count} mois.\n{_membre.NomComplet} a payé jusqu'à la réunion du {jusqua}.\n\nCréer le reçu ?"))
            EnregistrerRecu(versements);
    }

    private void Recu(LigneVersement l) => EnregistrerRecu([l.V]);

    private void EnregistrerRecu(IReadOnlyList<Versement> versements) => Dialogue.EnregistrerFichier(
        $"recu-{versements[0].Id:000000}-{_membre.Code}.pdf", DocumentsReunion.Recu(_parametres, _membre, versements, _membre.Langue, DocumentsReunion.DatesReunions(Services)), true);

    private void Annuler(LigneVersement l)
    {
        if (!Dialogue.Confirmer($"Annuler ce versement de {l.Montant} pour {Calendrier.MoisAnneeMinuscule(l.V.Annee, l.V.Mois)} ?\n\nIl restera visible dans le dossier, mais ne comptera plus.")) return;
        Services.Cotisations.AnnulerVersement(l.V.Id);
        Charger();
    }
}

public sealed record LigneAmende(Amende A, string Devise)
{
    public string Date => Calendrier.DateCourte(A.Date);
    public string Motif => A.Motif;
    public string Montant => Core.Montant.Afficher(A.Montant, Devise);
    public string Etat => A.Annulee ? "Annulée" : A.PayeeLe is null ? "Due" : "Payée";
    public bool Due => A.Due;
}

public sealed record LignePret(Pret P, string Devise)
{
    public string Date => Calendrier.DateCourte(P.Date);
    public string Montant => Core.Montant.Afficher(P.Montant, Devise);
    public string Reste => Core.Montant.Afficher(P.Reste, Devise);
    public string Motif => P.Motif;
    public string Echeance => P.Echeancier.FirstOrDefault(e => !e.Reglee) is { } e && !P.Annule
        ? $"{Calendrier.MoisAnnee(e.Annee, e.Mois)} : {Core.Montant.Afficher(e.Montant - e.Paye, Devise)}" : "";
    public string Etat => P.Annule ? "Annulé" : P.Reste == 0 ? "Remboursé" : "En cours";
    public bool EnCours => !P.Annule && P.Reste > 0;
}

/// <summary>Une demande d'un membre telle qu'affichée : paiement déclaré, absence annoncée ou correction de coordonnées.</summary>
public sealed record DemandeAffichee(string Genre, long Id, string Titre, string Detail, string BoutonAccepter, bool PeutRepondre);
