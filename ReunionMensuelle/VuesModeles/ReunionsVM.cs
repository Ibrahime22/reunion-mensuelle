using System.Windows.Input;
using ReunionMensuelle.Core;

namespace ReunionMensuelle.VuesModeles;

public sealed record LigneReunion(Reunion Reunion)
{
    public string Mois => Calendrier.NomMois(Reunion.Mois);
    public string Date => Reunion.Date.ToString("dddd d", Calendrier.Culture);
    public string Statut => Reunion.Statut switch
    {
        StatutReunion.Terminee => "Terminée",
        StatutReunion.Annulee => "Annulée",
        _ => "Planifiée"
    };
}

/// <summary>Présence d'un membre. Chaque choix est enregistré tout de suite.</summary>
public sealed class PresenceVM(LignePresence ligne, Func<PresenceVM, StatutPresence, string, bool> enregistrer) : Observable
{
    private StatutPresence? _statut = ligne.Statut;
    private string _motif = ligne.Motif;

    public long MembreId => ligne.MembreId;
    public string Code => ligne.Code;
    public string NomComplet => ligne.NomComplet;
    public StatutPresence? Statut => _statut;

    public bool EstPresent { get => _statut == StatutPresence.Present; set => Choisir(value, StatutPresence.Present); }
    public bool EstAbsent { get => _statut == StatutPresence.Absent; set => Choisir(value, StatutPresence.Absent); }
    public bool EstExcuse { get => _statut == StatutPresence.Excuse; set => Choisir(value, StatutPresence.Excuse); }
    public bool MotifPossible => _statut is StatutPresence.Absent or StatutPresence.Excuse;

    public string Motif
    {
        get => _motif;
        set
        {
            if (value == _motif || _statut is not { } s) return;
            if (enregistrer(this, s, value)) _motif = value;
            Notifier();
        }
    }

    private void Choisir(bool coche, StatutPresence statut)
    {
        if (!coche || _statut == statut) return;
        var avant = _statut;
        _statut = statut;
        if (!enregistrer(this, statut, _motif)) _statut = avant;
        else if (statut == StatutPresence.Present) _motif = "";
        NotifierTout();
    }
}

/// <summary>Point débattu. Chaque champ est enregistré quand on le quitte.</summary>
public sealed class PointVM(int numero, PointDebattu point, Func<PointDebattu, bool> enregistrer) : Observable
{
    private PointDebattu _point = point;

    public int Numero => numero;
    public long Id => _point.Id;
    public string Sujet { get => _point.Titre; set => Modifier(_point with { Titre = value }); }
    public string Discussion { get => _point.Discussion; set => Modifier(_point with { Discussion = value }); }
    public string Decision { get => _point.Decision; set => Modifier(_point with { Decision = value }); }
    public string Responsable { get => _point.Responsable; set => Modifier(_point with { Responsable = value }); }
    public DateTime? Echeance
    {
        get => _point.Echeance?.ToDateTime(TimeOnly.MinValue);
        set => Modifier(_point with { Echeance = value is { } d ? DateOnly.FromDateTime(d) : null });
    }
    public bool Fait { get => _point.Fait; set => Modifier(_point with { Fait = value }); }
    public string Minutes
    {
        get => _point.Minutes.ToString();
        set => Modifier(_point with { Minutes = ReunionsVM.LireMinutes(value) });
    }

    private void Modifier(PointDebattu nouveau)
    {
        if (nouveau == _point) return;
        if (enregistrer(nouveau)) _point = nouveau;
        NotifierTout();
    }
}

public sealed class ReunionsVM : Page
{
    private int _annee;
    private LigneReunion? _selection;
    private string _nouveauPoint = "", _nouvellesMinutes = "10";

    public ReunionsVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        AnneePrecedente = Cmd(() => ChangerAnnee(-1));
        AnneeSuivante = Cmd(() => ChangerAnnee(1));
        TousPresentsCommande = Cmd(() => { Services.Reunions.MarquerResteCommePresent(Id); ChargerDetail(); });
        // Le trésorier encaisse depuis la liste de présence : le dossier du membre s'ouvre sur ses cotisations.
        EncaisserCommande = Cmd<PresenceVM>(p =>
        {
            if (Services.Membres.Lister(true).FirstOrDefault(m => m.Id == p.MembreId) is { } membre)
                Dialogue.OuvrirDossier(new DossierVM(Services, Dialogue, membre, Parametres));
        });
        TerminerCommande = Cmd(Terminer);
        AnnulerCommande = Cmd(Annuler);
        RouvrirCommande = Cmd(() => { Services.Reunions.Rouvrir(Id); Recharger(Id); });
        DeplacerCommande = Cmd(Deplacer);
        AjouterPointCommande = Cmd(AjouterPoint);
        SupprimerPointCommande = Cmd<PointVM>(SupprimerPoint);
        ProcesVerbalCommande = Cmd(ProcesVerbal);
        RapportCommande = Cmd(() => Dialogue.EnregistrerFichier($"rapport-reunion-{Calendrier.DateCourte(_selection!.Reunion.Date)}.pdf", DocumentsReunion.RapportReunion(Services, Id), true));
        InvitationCommande = Cmd(CopierInvitation);
        CourrielCommande = Cmd(Courriel);
    }

    public override string Titre => "Réunions";
    public override bool PeutEcrire => ARole(Role.Secretaire);
    public ICommand AnneePrecedente { get; }
    public ICommand AnneeSuivante { get; }
    public ICommand TousPresentsCommande { get; }
    public ICommand TerminerCommande { get; }
    public ICommand AnnulerCommande { get; }
    public ICommand RouvrirCommande { get; }
    public ICommand DeplacerCommande { get; }
    public ICommand AjouterPointCommande { get; }
    public ICommand SupprimerPointCommande { get; }
    public ICommand ProcesVerbalCommande { get; }
    /// <summary>Rapport complet : présences, argent du jour, caisse, décisions et votes.</summary>
    public ICommand RapportCommande { get; }
    public ICommand InvitationCommande { get; }
    public ICommand CourrielCommande { get; }

    public int Annee => _annee;
    public IReadOnlyList<LigneReunion> Liste { get; private set; } = [];
    public IReadOnlyList<PresenceVM> Presences { get; private set; } = [];
    public ICommand EncaisserCommande { get; }
    public bool PeutEncaisser => Services.Moi.Role is Role.President or Role.Tresorier;
    public IReadOnlyList<PointVM> Points { get; private set; } = [];

    public LigneReunion? Selection
    {
        get => _selection;
        set
        {
            if (value is null || value == _selection) return;
            _selection = value;
            Essayer(ChargerDetail);
        }
    }

    private long Id => _selection?.Reunion.Id ?? throw new ErreurMetier("Choisissez d'abord une réunion.");
    private StatutReunion? Statut => _selection?.Reunion.Statut;

    public string TitreReunion => _selection is null ? "" : "Réunion du " + Calendrier.DateLongue(_selection.Reunion.Date);
    public string DetailReunion => _selection is null ? "" : $"{Calendrier.Horaire} (1 h 30), {_selection.Statut.ToLower(Calendrier.Culture)}";
    public bool SaisiePossible => PeutEcrire && Statut is not (null or StatutReunion.Annulee);
    public bool PeutTerminer => PeutEcrire && Statut is StatutReunion.Planifiee && _selection!.Reunion.Date <= Aujourdhui;
    public bool PeutAnnuler => PeutEcrire && Statut is StatutReunion.Planifiee;
    public bool PeutRouvrir => PeutEcrire && Statut is StatutReunion.Terminee or StatutReunion.Annulee;
    public DateTime? NouvelleDate { get; set; }

    public string Lieu
    {
        get => _selection?.Reunion.Lieu ?? "";
        set
        {
            if (_selection is null || value.Trim() == Lieu) return;
            Essayer(() => { Services.Reunions.DefinirLieu(Id, value); Recharger(Id); });
        }
    }

    public string NouveauPoint { get => _nouveauPoint; set => Definir(ref _nouveauPoint, value); }
    public string NouvellesMinutes { get => _nouvellesMinutes; set => Definir(ref _nouvellesMinutes, value); }

    /// <summary>Durée prévue de l'ordre du jour, comparée à 1 h 30.</summary>
    public string DureePrevue
    {
        get
        {
            var total = Points.Sum(p => int.Parse(p.Minutes));
            var ecart = Calendrier.DureeMinutes - total;
            return $"Durée prévue : {total} min sur {Calendrier.DureeMinutes}" + (ecart < 0 ? $", dépassement de {-ecart} min" : $", reste {ecart} min");
        }
    }
    public bool DureeDepassee => Points.Sum(p => int.Parse(p.Minutes)) > Calendrier.DureeMinutes;

    public string Bilan
    {
        get
        {
            int N(StatutPresence? s) => Presences.Count(p => p.Statut == s);
            var aSaisir = N(null);
            return $"Présents : {N(StatutPresence.Present)}     Absents : {N(StatutPresence.Absent)}     Excusés : {N(StatutPresence.Excuse)}"
                + (aSaisir > 0 ? $"     À saisir : {aSaisir}" : "");
        }
    }

    internal static int LireMinutes(string texte) => int.TryParse(texte.Trim(), out var m) ? m : -1; // -1 est refusé à l'enregistrement

    protected override void Charger()
    {
        if (_annee == 0) _annee = Aujourdhui.Year;
        Recharger(_selection?.Reunion.Id);
    }

    private void ChangerAnnee(int delta)
    {
        if (_annee + delta < Calendrier.PremiereAnnee || _annee + delta > Aujourdhui.Year + 2) return;
        _annee += delta;
        Recharger(null);
    }

    private void Recharger(long? idSelection)
    {
        Liste = Services.Reunions.ListerAnnee(_annee).Select(r => new LigneReunion(r)).ToList();
        _selection = Liste.FirstOrDefault(l => l.Reunion.Id == idSelection) ?? ChoixParDefaut();
        ChargerDetail();
    }

    /// <summary>La réunion du mois si elle est passée et encore ouverte, sinon la prochaine de l'année.</summary>
    private LigneReunion ChoixParDefaut() =>
        Liste.FirstOrDefault(l => l.Reunion.Statut == StatutReunion.Planifiee && l.Reunion.Date <= Aujourdhui
                                 && l.Reunion.Annee == Aujourdhui.Year && l.Reunion.Mois == Aujourdhui.Month)
        ?? Liste.FirstOrDefault(l => l.Reunion.Date >= Aujourdhui)
        ?? (_annee == Aujourdhui.Year ? Liste[^1] : Liste[0]);

    private void ChargerDetail()
    {
        var id = Id;
        NouvelleDate = EnDateTime(_selection!.Reunion.Date);
        Presences = Services.Reunions.ListerPresences(id).Select(p => new PresenceVM(p, (vm, statut, motif) =>
        {
            var ok = Essayer(() => Services.Reunions.DefinirPresence(id, vm.MembreId, statut, motif));
            Notifier(nameof(Bilan));
            return ok;
        })).ToList();
        ChargerPoints();
        NotifierTout();
    }

    private void ChargerPoints()
    {
        Points = Services.Reunions.ListerPoints(Id).Select((p, i) => new PointVM(i + 1, p, n => Essayer(() => Services.Reunions.ModifierPoint(n)))).ToList();
        foreach (var p in Points) p.PropertyChanged += (_, _) => NotifierDuree();
        Notifier(nameof(Points));
        NotifierDuree();
    }

    private void NotifierDuree()
    {
        Notifier(nameof(DureePrevue));
        Notifier(nameof(DureeDepassee));
    }

    private void Terminer()
    {
        var restants = Presences.Count(p => p.Statut is null);
        var detail = restants == 0 ? "" : $"\n\nMembres sans présence saisie : {restants}. Ils seront comptés absents.";
        if (!Dialogue.Confirmer("Terminer cette réunion ?" + detail)) return;
        Services.Reunions.Terminer(Id);
        Recharger(Id);
    }

    private void Annuler()
    {
        if (!Dialogue.Confirmer("Annuler cette réunion ?\n\nElle ne comptera pas dans les absences. Pour changer seulement le jour, utilisez « Déplacer ».")) return;
        Services.Reunions.Annuler(Id);
        Recharger(Id);
    }

    private void Deplacer()
    {
        var date = EnDate(NouvelleDate);
        if (date == _selection?.Reunion.Date) throw new ErreurMetier("Choisissez d'abord la nouvelle date.");
        if (!Dialogue.Confirmer($"Déplacer la réunion au {Calendrier.DateLongue(date)} ?")) return;
        Services.Reunions.Deplacer(Id, date);
        Recharger(Id);
    }

    private void AjouterPoint()
    {
        Services.Reunions.AjouterPoint(Id, NouveauPoint, LireMinutes(NouvellesMinutes));
        NouveauPoint = "";
        ChargerPoints();
    }

    private void SupprimerPoint(PointVM p)
    {
        if (!Dialogue.Confirmer($"Supprimer le point « {p.Sujet} » ?\n\nCette action est définitive.")) return;
        Services.Reunions.SupprimerPoint(p.Id);
        ChargerPoints();
    }

    private void ProcesVerbal()
    {
        var id = Id;
        Dialogue.EnregistrerFichier($"proces-verbal-{Calendrier.DateCourte(_selection!.Reunion.Date)}.pdf",
            DocumentsReunion.ProcesVerbal(Parametres, _selection.Reunion, Services.Reunions.ListerPresences(id), Services.Reunions.ListerPoints(id), Services.Reunions.ListerVotes(id)), true);
    }

    private string Invitation() => Rappels.Invitation(Parametres, _selection!.Reunion, Services.Reunions.ListerPoints(Id));

    private void CopierInvitation()
    {
        Dialogue.Copier(Invitation());
        Dialogue.Information("L'invitation est copiée. Collez-la dans votre groupe WhatsApp ou dans un message.");
    }

    private void Courriel()
    {
        var adresses = Services.Membres.Lister(false).Where(m => m.Courriel != "").Select(m => m.Courriel).Distinct().ToList();
        if (adresses.Count == 0) throw new ErreurMetier("Aucun membre n'a d'adresse courriel dans sa fiche.");
        var corps = Invitation();
        // Copie cachée : les membres ne voient pas les adresses des autres.
        var lien = $"mailto:?bcc={string.Join(',', adresses.Select(Uri.EscapeDataString))}&subject={Uri.EscapeDataString($"Réunion du {Calendrier.DateLongue(_selection!.Reunion.Date)}")}&body={Uri.EscapeDataString(corps.ReplaceLineEndings("\r\n"))}";
        if (lien.Length <= 1900)
        {
            Dialogue.OuvrirLien(lien);
            return;
        }
        Dialogue.Copier(string.Join("; ", adresses));
        Dialogue.Information($"Il y a trop d'adresses pour ouvrir le message directement.\n\nLes {adresses.Count} adresses sont copiées : collez-les dans le champ Cci de votre courriel.");
    }
}

public sealed record LignePoint(PointTrouve P, bool EnRetard)
{
    public string Reunion => Calendrier.DateCourte(P.DateReunion);
    public string Sujet => P.Point.Titre;
    public string Discussion => P.Point.Discussion;
    public string Decision => P.Point.Decision;
    public string Responsable => P.Point.Responsable;
    public string Echeance => P.Point.Echeance is { } e ? Calendrier.DateCourte(e) : "";
    public string Suivi => P.Point.Decision == "" ? "" : P.Point.Fait ? "Fait" : EnRetard ? "En retard" : "À faire";
    public bool AFaire => P.Point.Decision != "" && !P.Point.Fait;
}

/// <summary>Recherche dans les points de toutes les réunions et suivi des décisions.</summary>
public sealed class PointsVM : Page
{
    private string _recherche = "";
    private bool _aFaireSeulement = true;

    public PointsVM(Services services, IDialogue dialogue) : base(services, dialogue)
    {
        ChercherCommande = Cmd(Charger);
        FaitCommande = Cmd<LignePoint>(l => { Services.Reunions.ModifierPoint(l.P.Point with { Fait = true }); Charger(); });
    }

    public override string Titre => "Points et décisions";
    public override bool PeutEcrire => ARole(Role.Secretaire);
    public ICommand ChercherCommande { get; }
    public ICommand FaitCommande { get; }
    public IReadOnlyList<LignePoint> Lignes { get; private set; } = [];
    public string Compte => $"Résultats : {Lignes.Count}";
    public string Recherche { get => _recherche; set => Definir(ref _recherche, value); }

    public bool AFaireSeulement
    {
        get => _aFaireSeulement;
        set { if (Definir(ref _aFaireSeulement, value)) Essayer(Charger); }
    }

    protected override void Charger()
    {
        Lignes = Services.Reunions.ChercherPoints(Recherche, AFaireSeulement)
            .Select(p => new LignePoint(p, p.Point.Echeance < Aujourdhui)).ToList();
        NotifierTout();
    }
}
