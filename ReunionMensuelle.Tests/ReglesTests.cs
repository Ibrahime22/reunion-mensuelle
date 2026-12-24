using System.Text;
using ReunionMensuelle.Core;
using Xunit;

namespace ReunionMensuelle.Tests;

public sealed class ReglesTests
{
    private static readonly Administrateur President = new(1, "p", "La Présidence", Role.President, true);
    private DateTime _maintenant = new(2026, 12, 20, 9, 0, 0);
    private readonly BaseDeDonnees _bd;
    private readonly Services _s;

    public ReglesTests()
    {
        _bd = new BaseDeDonnees(Path.Combine(Path.GetTempPath(), "reunion-tests", Guid.NewGuid() + ".db"));
        _s = Pour(Role.President);
        Suivre(new(2017, 1, 1)); // la plupart des tests ont besoin de mois passés
    }

    private void Suivre(DateOnly premiere) => _s.Admins.EnregistrerParametres(_s.Admins.LireParametres() with { PremiereUtilisation = premiere });

    private Services Pour(Role role) => Services.SurPlace(_bd, President with { Role = role }, () => _maintenant);

    private static Membre Fiche(string prenom, string nom = "Diallo", string telephone = "620000001") => new()
    {
        Prenom = prenom, Nom = nom, Telephone = telephone, Quartier = "Kipé", Commune = "Ratoma",
        DateInscription = new(2026, 1, 1), CotisationMensuelle = 50_000m
    };

    private Membre Inscrire(string prenom, DateOnly date, decimal cotisation = 50_000m, string nom = "Diallo")
    {
        var m = Fiche(prenom, nom);
        (m.DateInscription, m.CotisationMensuelle) = (date, cotisation);
        return _s.Membres.Enregistrer(m);
    }

    private Reunion Reunion(int mois, int annee = 2026) => _s.Reunions.ListerAnnee(annee)[mois - 1];
    private LigneAssiduite Assiduite(Membre m) => _s.Reunions.ListerAssiduite().Single(a => a.MembreId == m.Id);
    private static void Refuse(Action action) => Assert.Throws<ErreurMetier>(action);

    // ---------- Calendrier ----------

    [Fact]
    public void Les_reunions_existent_depuis_2017_le_premier_dimanche()
    {
        Assert.Equal(new DateOnly(2017, 1, 1), Reunion(1, 2017).Date); // le 1er janvier 2017 est un dimanche
        for (var annee = 2017; annee <= 2027; annee++)
        {
            var reunions = _s.Reunions.ListerAnnee(annee);
            Assert.Equal(12, reunions.Count);
            Assert.True(reunions.All(r => r.Date.DayOfWeek == DayOfWeek.Sunday && r.Date.Day <= 7));
        }
        Refuse(() => _s.Reunions.ListerAnnee(2016));
    }

    [Fact]
    public void La_prochaine_reunion_change_a_10_h_le_jour_meme()
    {
        Assert.Equal(new DateOnly(2027, 1, 3), _s.Reunions.LireProchaine().Date);
        _maintenant = new(2027, 1, 3, 9, 59, 0);
        Assert.Equal(new DateOnly(2027, 1, 3), _s.Reunions.LireProchaine().Date);
        _maintenant = new(2027, 1, 3, 10, 0, 0);
        Assert.Equal(new DateOnly(2027, 2, 7), _s.Reunions.LireProchaine().Date);
    }

    [Fact]
    public void Une_reunion_deplacee_reste_unique_dans_son_mois()
    {
        var r = Reunion(1, 2027);
        _s.Reunions.Deplacer(r.Id, new(2027, 1, 10));
        Assert.Equal(12, _s.Reunions.ListerAnnee(2027).Count);
        Assert.Equal(new DateOnly(2027, 1, 10), _s.Reunions.LireProchaine().Date);
        Refuse(() => _s.Reunions.Deplacer(r.Id, new(2027, 2, 1)));
    }

    // ---------- Membres ----------

    [Fact]
    public void L_identifiant_est_l_initiale_du_nom_suivie_de_5_chiffres()
    {
        Assert.Equal("D00001", Inscrire("Awa", new(2017, 1, 1)).Code);
        Assert.Equal("E00002", Inscrire("Binta", new(2017, 1, 1), nom: "élégance").Code);
        var m = _s.Membres.Lister(false).First(x => x.Id == 1);
        m.Nom = "Barry"; // corriger le nom ne change pas l'identifiant
        Assert.Equal("D00001", _s.Membres.Enregistrer(m).Code);
    }

    [Fact]
    public void Une_inscription_incomplete_est_refusee()
    {
        foreach (var modifier in new Action<Membre>[]
        {
            m => m.Nom = " ", m => m.Prenom = "", m => m.Telephone = "62", m => m.Quartier = "", m => m.Commune = "", m => m.Pays = "",
            m => m.Courriel = "pas un courriel", m => m.DateInscription = new(2016, 12, 31), m => m.DateInscription = new(2027, 1, 1)
        })
        {
            var m = Fiche("Awa");
            modifier(m);
            Refuse(() => _s.Membres.Enregistrer(m));
        }
        Assert.Equal(0, _s.Membres.Lister(true).Count);
    }

    [Fact]
    public void Les_doublons_sont_trouves_par_nom_ou_par_telephone()
    {
        var awa = _s.Membres.Enregistrer(Fiche("Aïssatou", telephone: "+224 620 11 22 33"));
        Assert.Equal(1, _s.Membres.Doublons(0, "aissatou", "DIALLO", "").Count);
        Assert.Equal(1, _s.Membres.Doublons(0, "Autre", "Nom", "620112233").Count);
        Assert.Equal(0, _s.Membres.Doublons(awa.Id, "Aïssatou", "Diallo", "620112233").Count);
        Assert.Equal(0, _s.Membres.Doublons(0, "Autre", "Nom", "620112234").Count);
    }

    // ---------- Présences et assiduité ----------

    [Fact]
    public void Terminer_compte_absents_les_membres_non_saisis()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var binta = Inscrire("Binta", new(2026, 1, 1));
        var r = Reunion(12);
        _s.Reunions.DefinirPresence(r.Id, awa.Id, StatutPresence.Present, "");
        _s.Reunions.Terminer(r.Id);
        var presences = _s.Reunions.ListerPresences(r.Id);
        Assert.Equal(StatutPresence.Present, presences.Single(p => p.MembreId == awa.Id).Statut);
        Assert.Equal(StatutPresence.Absent, presences.Single(p => p.MembreId == binta.Id).Statut);
        Assert.Equal(new TauxReunion(12, 1, 2), _s.Reunions.ListerTaux(2026).Single());
    }

    [Fact]
    public void Une_reunion_future_n_accepte_que_les_absences_excusees()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var r = Reunion(1, 2027);
        Refuse(() => _s.Reunions.Terminer(r.Id));
        Refuse(() => _s.Reunions.DefinirPresence(r.Id, awa.Id, StatutPresence.Present, ""));
        _s.Reunions.DefinirPresence(r.Id, awa.Id, StatutPresence.Excuse, "Voyage");
        Assert.Equal("Voyage", _s.Reunions.ListerPresences(r.Id).Single().Motif);
    }

    [Fact]
    public void Plus_de_3_absences_de_suite_signale_le_membre()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        foreach (var mois in new[] { 8, 9, 10 }) _s.Reunions.Terminer(Reunion(mois).Id);
        Assert.Equal(NiveauAssiduite.ASurveiller, Assiduite(awa).Niveau);
        _s.Reunions.Terminer(Reunion(11).Id);
        Assert.Equal(NiveauAssiduite.NeVientPlus, Assiduite(awa).Niveau);
        var r = Reunion(12);
        _s.Reunions.MarquerResteCommePresent(r.Id);
        _s.Reunions.Terminer(r.Id);
        Assert.Equal(0, Assiduite(awa).AbsencesConsecutives);
    }

    [Fact]
    public void Une_absence_excusee_ou_une_reunion_annulee_ne_compte_pas()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        foreach (var mois in new[] { 7, 8, 9 }) _s.Reunions.Terminer(Reunion(mois).Id);
        _s.Reunions.DefinirPresence(Reunion(10).Id, awa.Id, StatutPresence.Excuse, "Maladie");
        _s.Reunions.Terminer(Reunion(10).Id);
        _s.Reunions.Annuler(Reunion(11).Id);
        Assert.Equal(3, Assiduite(awa).AbsencesConsecutives);
    }

    [Fact]
    public void Les_decisions_a_faire_se_retrouvent_par_recherche()
    {
        var r = Reunion(12);
        var id = _s.Reunions.AjouterPoint(r.Id, "Réparation du forage", 20);
        _s.Reunions.AjouterPoint(r.Id, "Divers", 10);
        var point = _s.Reunions.ListerPoints(r.Id)[0] with { Decision = "Demander un devis", Responsable = "Awa", Echeance = new(2027, 1, 3) };
        _s.Reunions.ModifierPoint(point);
        Assert.Equal(id, _s.Reunions.ChercherPoints("reparation", true).Single().Point.Id);
        Assert.Equal(2, _s.Reunions.ChercherPoints("", false).Count);
        _s.Reunions.ModifierPoint(point with { Fait = true });
        Assert.Equal(0, _s.Reunions.ChercherPoints("", true).Count);
    }

    // ---------- Cotisations ----------

    [Fact]
    public void Chaque_versement_est_conserve_et_le_mois_les_additionne()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        Inscrire("Binta", new(2026, 12, 1), 25_000m);
        _s.Cotisations.Verser(awa.Id, 2026, 12, 20_000m, new(2026, 12, 6), "Comptant");
        _s.Cotisations.Verser(awa.Id, 2026, 12, 10_000m, new(2026, 12, 15), "Orange Money");
        Assert.Equal(2, _s.Cotisations.ListerVersements(awa.Id).Count);
        Assert.Equal(new TotalMois(12, 30_000m, 75_000m), _s.Cotisations.ListerTotaux(2026)[11]);
        Assert.Equal("Partielle", _s.Cotisations.ListerMois(2026, 12)[0].Statut);
        Refuse(() => _s.Cotisations.Verser(awa.Id, 2026, 12, 20_001m, new(2026, 12, 15), "Comptant"));
    }

    [Fact]
    public void Un_versement_annule_reste_visible_mais_ne_compte_plus()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        var v = _s.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        Refuse(() => _s.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant")); // doublon
        _s.Cotisations.AnnulerVersement(v.Id);
        Assert.True(_s.Cotisations.ListerVersements(awa.Id).Single().Annule);
        Assert.Equal(0m, _s.Cotisations.ListerTotaux(2026)[11].Collecte);
        Assert.Equal(0m, _s.Caisse.LireSolde().EnCaisse);
    }

    [Fact]
    public void Le_retard_commence_a_la_premiere_utilisation()
    {
        var awa = Inscrire("Awa", new(2017, 1, 1));
        Assert.Equal(120, _s.Cotisations.ListerRetards().Single().NombreMois);
        var payes = _s.Cotisations.VerserPeriode(awa.Id, new(2017, 1, 1), new(2026, 10, 1), new(2026, 12, 20), "Comptant");
        Assert.Equal(118, payes.Count);
        Assert.Equal(100_000m, _s.Cotisations.ListerRetards().Single().Montant);
        Refuse(() => _s.Cotisations.VerserPeriode(awa.Id, new(2017, 1, 1), new(2017, 12, 1), new(2026, 12, 20), "Comptant"));

        // De l'argent est enregistré : déplacer le début le ferait compter deux fois.
        Refuse(() => Suivre(new(2026, 12, 1)));
        _s.Admins.EnregistrerParametres(_s.Admins.LireParametres() with { NomGroupe = "Autre nom" });
    }

    [Fact]
    public void Un_nouveau_tarif_ne_change_pas_les_mois_passes()
    {
        var awa = Inscrire("Awa", new(2026, 10, 1));
        awa.CotisationMensuelle = 60_000m;
        _s.Membres.Enregistrer(awa);
        Assert.Equal("50000,50000,60000", string.Join(",", _s.Cotisations.LireCompte(awa.Id).Select(l => (int)l.Du)));
    }

    [Fact]
    public void Un_membre_parti_puis_revenu_ne_doit_pas_les_mois_d_absence()
    {
        _maintenant = new(2026, 3, 15);
        var awa = Inscrire("Awa", new(2026, 2, 1));
        _s.Membres.MarquerDepart(awa.Id);
        Assert.Equal(0, _s.Cotisations.ListerMois(2026, 4).Count);
        _maintenant = new(2026, 6, 10);
        _s.Membres.Reintegrer(awa.Id);
        Assert.Equal("50,50,0,0,50", string.Join(",", _s.Cotisations.LireCompte(awa.Id).Select(l => (int)l.Du / 1000)));
    }

    [Fact]
    public void La_caisse_tient_compte_des_depenses()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        _s.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        _s.Caisse.Ajouter(new(2026, 12, 1), true, "Solde de départ", 200_000m);
        _s.Caisse.Ajouter(new(2026, 12, 7), false, "Location de la salle", 80_000m);
        Assert.Equal(170_000m, _s.Caisse.LireSolde().EnCaisse);
        _s.Caisse.Annuler(_s.Caisse.Lister(2026).Single(o => !o.EstEntree).Id);
        Assert.Equal(250_000m, _s.Caisse.LireSolde().EnCaisse);
    }

    [Fact]
    public void La_premiere_utilisation_est_le_mois_du_premier_compte()
    {
        new ConnexionSurPlace(_bd, () => _maintenant).CreerPremierCompte("", "a", "A", "exemple-test-1");
        Assert.Equal(new DateOnly(2026, 12, 1), _s.Admins.LireParametres().PremiereUtilisation);
        var awa = Inscrire("Awa", new(2017, 1, 1));
        Assert.Equal(1, _s.Cotisations.ListerRetards().Single().NombreMois); // décembre 2026 seulement
        Refuse(() => _s.Cotisations.Verser(awa.Id, 2026, 11, 50_000m, new(2026, 12, 6), "Comptant"));
        Refuse(() => _s.Caisse.Ajouter(new(2026, 11, 30), false, "Ancienne dépense", 1_000m));
    }

    [Fact]
    public void La_somme_totale_reprend_chaque_annee_et_suit_les_operations()
    {
        Suivre(new(2026, 12, 1));
        _s.Caisse.EnregistrerAnnees([new(2017, 1_000_000m, 400_000m), new(2018, 2_000_000m, 500_000m), new(2026, 300_000m, 0m)]);
        var awa = Inscrire("Awa", new(2017, 1, 1));
        _s.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        _s.Caisse.Ajouter(new(2026, 12, 7), false, "Salle", 20_000m);

        var annees = _s.Caisse.ListerAnnees();
        Assert.Equal(10, annees.Count);
        Assert.Equal(600_000m, annees[0].Solde);
        Assert.Equal(2_100_000m, annees[1].Solde);
        Assert.Equal(new BilanAnnee(2026, 300_000m, 0m, 50_000m, 20_000m, 2_430_000m, true), annees[9]);
        Assert.Equal(2_430_000m, _s.Caisse.LireSolde().EnCaisse);
        Assert.Equal(new BilanMois(12, 50_000m, 20_000m, 2_430_000m), _s.Caisse.ListerMois(2026).Single());

        // Le mois suivant part de la somme du mois précédent.
        _maintenant = new(2027, 1, 10);
        _s.Cotisations.Verser(awa.Id, 2027, 1, 50_000m, new(2027, 1, 3), "Comptant");
        Assert.Equal(2_480_000m, _s.Caisse.ListerMois(2027).Single().Solde);
        Assert.Equal(2_480_000m, _s.Caisse.ListerAnnees()[^1].Solde);

        // Corriger une année remplace son montant ; une année suivie par le logiciel ne se saisit pas.
        _s.Caisse.EnregistrerAnnees([new(2017, 1_100_000m, 400_000m)]);
        Assert.Equal(2_580_000m, _s.Caisse.LireSolde().EnCaisse);
        Refuse(() => _s.Caisse.EnregistrerAnnees([new(2027, 1m, 0m)]));
    }

    [Fact]
    public void Une_base_de_la_version_2_est_adaptee()
    {
        Inscrire("Awa", new(2017, 1, 1));
        _bd.Executer("DELETE FROM parametre WHERE cle = 'premiere_utilisation'");
        _bd.Executer("INSERT INTO parametre VALUES ('debut_cotisations', '2017-01-01')");
        _bd.Executer("DROP TABLE annee_avant");
        _bd.Executer("PRAGMA user_version = 2");
        var s = Services.SurPlace(new BaseDeDonnees(_bd.Chemin), President, () => _maintenant);
        Assert.Equal(new DateOnly(2026, 12, 1), s.Admins.LireParametres().PremiereUtilisation);
        Assert.Equal(1, s.Membres.Lister(false).Count);
        Assert.Equal(0m, s.Caisse.LireSolde().EnCaisse);
    }

    [Fact]
    public void Les_montants_en_francs_guineens_sont_compris()
    {
        Assert.Equal(50_000m, Montant.Lire("50 000"));
        Assert.Equal(50_000m, Montant.Lire(Montant.Nombre(50_000m)));
        foreach (var texte in new[] { "50.000", "50,000", "-5", "abc", "" }) Refuse(() => Montant.Lire(texte));
    }

    // ---------- Rôles, comptes et journal ----------

    [Fact]
    public void Toute_methode_qui_modifie_est_reservee()
    {
        string[] lecture = ["Lister", "Lire", "Chercher", "Doublons"];
        foreach (var m in Services.Interfaces.SelectMany(i => i.GetMethods()))
        {
            var reservee = m.GetCustomAttributes(typeof(ReserveAttribute), false).Length > 0;
            if (reservee == lecture.Any(l => m.Name.StartsWith(l, StringComparison.Ordinal))) throw new Exception($"{m.Name} : attribut [Reserve] à vérifier");
        }
    }

    [Fact]
    public void Chaque_role_a_ses_droits()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        var (tresorier, secretaire) = (Pour(Role.Tresorier), Pour(Role.Secretaire));
        tresorier.Cotisations.Verser(awa.Id, 2026, 12, 1_000m, new(2026, 12, 6), "Comptant");
        secretaire.Reunions.AjouterPoint(Reunion(12).Id, "Accueil", 5);
        Refuse(() => secretaire.Cotisations.Verser(awa.Id, 2026, 12, 1_000m, new(2026, 12, 6), "Comptant"));
        Refuse(() => tresorier.Membres.MarquerDepart(awa.Id));
        Refuse(() => tresorier.Membres.Enregistrer(awa));
        tresorier.Membres.ModifierCotisation(awa.Id, 60_000m);
        Assert.Equal(60_000m, _s.Cotisations.ListerMois(2026, 12).Single().Du);
        Refuse(() => tresorier.Admins.Sauvegarder());
        Assert.Equal(1, tresorier.Membres.Lister(false).Count);
    }

    [Fact]
    public void La_connexion_verifie_le_code_et_le_mot_de_passe()
    {
        var c = new ConnexionSurPlace(_bd, () => _maintenant, "CODE123");
        Refuse(() => c.CreerPremierCompte("faux", "Admin1", "Premier Admin", "exemple-test-1"));
        var session = c.CreerPremierCompte("CODE123", "Admin1", "Premier Admin", "exemple-test-1");
        Assert.Equal(Role.President, c.Retrouver(session.Jeton)!.Role);
        Refuse(() => c.CreerPremierCompte("CODE123", "Intrus", "Intrus", "exemple-test-1"));
        Assert.Equal("Admin1", c.Connecter("admin1", "exemple-test-1").Admin.Identifiant);
        for (var i = 0; i < 5; i++) Refuse(() => c.Connecter("admin1", "mauvais"));
        Refuse(() => c.Connecter("admin1", "exemple-test-1")); // bloqué une minute
        _maintenant = _maintenant.AddSeconds(61);
        c.Connecter("admin1", "exemple-test-1");
        _maintenant = _maintenant.AddHours(13);
        Assert.Null(c.Retrouver(session.Jeton));
    }

    [Fact]
    public void Desactiver_un_compte_ferme_sa_session()
    {
        var c = new ConnexionSurPlace(_bd, () => _maintenant);
        var moi = Services.SurPlace(_bd, c.CreerPremierCompte("", "a", "A", "exemple-test-1").Admin, () => _maintenant);
        moi.Admins.Creer("b", "B", Role.Tresorier, "exemple-test-2");
        var b = c.Connecter("b", "exemple-test-2");
        moi.Admins.Modifier(b.Admin.Id, Role.Tresorier, false);
        Assert.Null(c.Retrouver(b.Jeton));
        Refuse(() => c.Connecter("b", "exemple-test-2"));
        Refuse(() => moi.Admins.Modifier(moi.Moi.Id, Role.Secretaire, true));
        Refuse(() => moi.Admins.Creer("c", "C", Role.Secretaire, "court"));
    }

    [Fact]
    public void La_page_d_un_membre_ne_montre_que_ses_donnees()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        var binta = Inscrire("Binta", new(2026, 12, 1));
        _s.Cotisations.Verser(awa.Id, 2026, 12, 10_000m, new(2026, 12, 6), "Comptant");
        _s.Cotisations.Verser(binta.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        var ancien = _s.Membres.CreerLien(awa.Id);
        var lien = _s.Membres.CreerLien(awa.Id);
        Assert.Null(EspaceMembre.Lire(_bd, ancien, () => _maintenant)); // un nouveau lien remplace l'ancien
        Assert.Null(EspaceMembre.Lire(_bd, "", () => _maintenant));
        var page = EspaceMembre.Lire(_bd, lien, () => _maintenant)!;
        Assert.Equal("Awa Diallo", page.NomComplet);
        Assert.Equal(40_000m, page.Compte.Single().Reste);
        Assert.Equal(10_000m, page.Versements.Single().Montant);
        _s.Membres.SupprimerLien(awa.Id);
        Assert.Null(EspaceMembre.Lire(_bd, lien, () => _maintenant));
    }

    [Fact]
    public void Le_rapport_annuel_se_produit_pour_toutes_les_annees()
    {
        Inscrire("Awa", new(2026, 1, 1));
        _s.Reunions.Terminer(Reunion(12).Id);
        foreach (var annee in new[] { 2017, 2026 }) Assert.Equal("%PDF", Encoding.ASCII.GetString(DocumentsReunion.RapportAnnuel(_s, annee), 0, 4));
        Refuse(() => DocumentsReunion.RapportAnnuel(_s, 2030));
    }

    [Fact]
    public void Le_journal_dit_qui_a_fait_quoi()
    {
        Inscrire("Awa", new(2026, 12, 1));
        var entree = _s.Admins.LireJournal("inscription").Single();
        Assert.Equal("La Présidence", entree.Auteur);
        Assert.Equal("D00001 Awa Diallo", entree.Detail);
    }

    [Fact]
    public void Une_sauvegarde_se_restaure_et_un_faux_fichier_est_refuse()
    {
        new ConnexionSurPlace(_bd, () => _maintenant).CreerPremierCompte("", "a", "A", "exemple-test-1");
        Inscrire("Awa", new(2026, 12, 1));
        var copie = _s.Admins.Sauvegarder();
        Inscrire("Binta", new(2026, 12, 1));
        Refuse(() => _s.Admins.Restaurer(Encoding.UTF8.GetBytes("pas une base")));
        Assert.Equal(2, _s.Membres.Lister(true).Count);
        _s.Admins.Restaurer(copie);
        Assert.Equal("Awa", _s.Membres.Lister(true).Single().Prenom);
        Assert.Equal(1, Directory.GetFiles(_bd.DossierSauvegardes, "avant-restauration-*.db").Length);
    }

    // ---------- Rappels ----------

    [Fact]
    public void Les_numeros_sont_mis_au_format_international()
    {
        Assert.Equal("224620112233", Texte.NumeroInternational("620 11 22 33", "Guinée"));
        Assert.Equal("224620112233", Texte.NumeroInternational("+224 620 11 22 33", "Canada"));
        Assert.Equal("224620112233", Texte.NumeroInternational("00224620112233", ""));
        Assert.Equal("18195550100", Texte.NumeroInternational("(819) 555-0100", "Canada"));
        Assert.Null(Texte.NumeroInternational("620112233", "France"));
    }
    // ---------- Version 4 ----------

    [Fact]
    public void Un_vote_compte_les_membres_en_ligne_et_la_salle()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var binta = Inscrire("Binta", new(2026, 1, 1), nom: "Barry");
        var (lienAwa, lienBinta) = (_s.Membres.CreerLien(awa.Id), _s.Membres.CreerLien(binta.Id));
        var decembre = Reunion(12);
        var point = _s.Reunions.AjouterPoint(decembre.Id, "Achat de chaises", 10);
        Refuse(() => Pour(Role.Tresorier).Reunions.OuvrirVote(point, ""));
        var vote = Pour(Role.Secretaire).Reunions.OuvrirVote(point, "");
        Assert.Equal("Achat de chaises", _s.Reunions.ListerVotes(decembre.Id).Single().Question);

        var page = EspaceMembre.Lire(_bd, lienAwa, () => _maintenant)!;
        Assert.Null(page.Votes.Single().MonChoix);
        EspaceMembre.Voter(_bd, lienAwa, vote, ChoixVote.Contre, () => _maintenant);
        EspaceMembre.Voter(_bd, lienAwa, vote, ChoixVote.Pour, () => _maintenant); // on peut changer d'avis
        EspaceMembre.Voter(_bd, lienBinta, vote, ChoixVote.Abstention, () => _maintenant);
        Assert.Equal(ChoixVote.Pour, EspaceMembre.Lire(_bd, lienAwa, () => _maintenant)!.Votes.Single().MonChoix);
        Refuse(() => EspaceMembre.Voter(_bd, "faux", vote, ChoixVote.Pour, () => _maintenant));
        Assert.DoesNotContain(_s.Admins.LireJournal("Vote en ligne"), j => j.Detail.Contains("pour")); // vote secret

        _s.Reunions.CompterSalle(vote, 3, 4, 0);
        _s.Reunions.FermerVote(vote);
        var v = _s.Reunions.ListerVotes(decembre.Id).Single();
        Assert.Equal((4, 4, 1, 9), (v.Pour, v.Contre, v.Abstention, v.Votants));
        Assert.Equal("Égalité", v.Resultat);
        Refuse(() => EspaceMembre.Voter(_bd, lienBinta, vote, ChoixVote.Pour, () => _maintenant));
        Assert.Empty(EspaceMembre.Lire(_bd, lienBinta, () => _maintenant)!.Votes);
        Assert.NotEmpty(DocumentsReunion.ProcesVerbal(_s.Admins.LireParametres(), decembre,
            _s.Reunions.ListerPresences(decembre.Id), _s.Reunions.ListerPoints(decembre.Id), _s.Reunions.ListerVotes(decembre.Id)));

        _s.Reunions.SupprimerPoint(point); // les votes du point partent avec lui
        Assert.Empty(_s.Reunions.ListerVotes(decembre.Id));
    }

    [Fact]
    public void L_emargement_par_qr_ne_marche_que_le_jour_meme_avec_un_code_recent()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var lien = _s.Membres.CreerLien(awa.Id);
        Refuse(() => EspaceMembre.CodeEmargement(_bd, () => _maintenant)); // pas de réunion aujourd'hui
        _maintenant = new(2027, 1, 3, 8, 40, 0);
        var code = EspaceMembre.CodeEmargement(_bd, () => _maintenant);
        Assert.Equal(16, code.Length);
        Refuse(() => EspaceMembre.Emarger(_bd, lien, "0000000000000000", () => _maintenant));
        Refuse(() => EspaceMembre.Emarger(_bd, "faux", code, () => _maintenant));
        _maintenant = _maintenant.AddSeconds(EspaceMembre.DureeCode); // le code précédent vaut encore
        Assert.Contains("présence est notée", EspaceMembre.Emarger(_bd, lien, code, () => _maintenant));
        Assert.Contains("déjà notée", EspaceMembre.Emarger(_bd, lien, code, () => _maintenant));
        Assert.Equal(StatutPresence.Present, _s.Reunions.ListerPresences(Reunion(1, 2027).Id).Single().Statut);
        _maintenant = _maintenant.AddSeconds(2 * EspaceMembre.DureeCode);
        Refuse(() => EspaceMembre.Emarger(_bd, lien, code, () => _maintenant)); // trop vieux
        Assert.NotEqual(code, EspaceMembre.CodeEmargement(_bd, () => _maintenant));
    }

    [Fact]
    public void La_prevision_suit_le_rythme_des_paiements_et_des_depenses()
    {
        Suivre(new(2026, 1, 1));
        _maintenant = new(2026, 10, 15, 12, 0, 0);
        var awa = Inscrire("Awa", new(2026, 1, 1));
        Inscrire("Binta", new(2026, 1, 1), nom: "Barry"); // ne paie rien : la moitié des cotisations rentre
        _s.Cotisations.VerserPeriode(awa.Id, new(2026, 1, 1), new(2026, 9, 1), new(2026, 9, 30), "Comptant");
        _s.Caisse.Ajouter(new(2026, 3, 10), false, "Location de salle", 90_000m); // 10 000 par mois en moyenne
        _s.Caisse.AjouterDepensePrevue(2026, 12, "Fête de fin d'année", 30_000m);
        Refuse(() => _s.Caisse.AjouterDepensePrevue(2025, 12, "Trop tard", 1m));
        Refuse(() => Pour(Role.Secretaire).Caisse.AjouterDepensePrevue(2026, 12, "Rôle", 1m));

        var p = _s.Caisse.LirePrevision();
        Assert.Equal(360_000m, p.SoldeActuel);
        Assert.Equal(0.5, p.TauxPaiement, 3);
        Assert.Equal(150_000m, p.CotisationsAVenir); // octobre à décembre : 3 × 100 000 × 50 %
        Assert.Equal(20_000m, p.DepensesHabituellesAVenir); // novembre et décembre
        Assert.Equal(30_000m, p.DepensesPrevuesAVenir);
        Assert.Equal(460_000m, p.SoldeFinAnnee);
        Assert.Equal(9, p.MoisObserves);
        Assert.Equal(12, p.Mois.Count);
        Assert.Equal((12, 460_000m, true), (p.Mois[^1].Mois, p.Mois[^1].Solde, p.Mois[^1].Prevu));
        Assert.False(p.Mois.Single(m => m.Mois == 10).Prevu);

        _s.Caisse.SupprimerDepensePrevue(p.DepensesPrevues.Single().Id);
        Assert.Equal(490_000m, _s.Caisse.LirePrevision().SoldeFinAnnee);
    }

    [Fact]
    public void Une_facture_se_joint_a_une_operation()
    {
        _s.Caisse.Ajouter(new(2026, 12, 10), false, "Boissons", 25_000m);
        var id = _s.Caisse.Lister(2026).Single().Id;
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3];
        Refuse(() => _s.Caisse.JoindrePiece(id, new PieceJointe("image/png", jpeg))); // le contenu ne correspond pas
        Refuse(() => _s.Caisse.JoindrePiece(id, new PieceJointe("text/html", "<html>"u8.ToArray())));
        Refuse(() => Pour(Role.Secretaire).Caisse.JoindrePiece(id, new PieceJointe("image/jpeg", jpeg)));
        Assert.Null(_s.Caisse.LirePiece(id));
        Pour(Role.Tresorier).Caisse.JoindrePiece(id, new PieceJointe("image/jpeg", jpeg));
        Assert.True(_s.Caisse.Lister(2026).Single().APiece);
        Assert.Equal(jpeg, _s.Caisse.LirePiece(id)!.Donnees);
        _s.Caisse.SupprimerPiece(id);
        Assert.False(_s.Caisse.Lister(2026).Single().APiece);
    }

    [Fact]
    public void Les_copies_hors_du_serveur_sont_chiffrees()
    {
        var copie = _bd.Copier();
        var chiffre = Coffre.Chiffrer(copie, "une phrase assez longue");
        Assert.True(Coffre.EstChiffre(chiffre));
        Assert.Equal(copie, Coffre.Dechiffrer(chiffre, "une phrase assez longue"));
        Refuse(() => Coffre.Dechiffrer(chiffre, "mauvaise phrase"));
        Refuse(() => _bd.Restaurer(chiffre, _maintenant)); // ce serveur n'a pas la phrase
    }

    [Fact]
    public void Une_notification_ne_se_lit_qu_avec_la_cle_de_l_appareil()
    {
        using var appareil = System.Security.Cryptography.ECDiffieHellman.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        var auth = System.Security.Cryptography.RandomNumberGenerator.GetBytes(16);
        var message = Encoding.UTF8.GetBytes("Réunion demain à 8 h 30");
        var corps = Push.Chiffrer(message, Push.ClePublique(appareil.ExportParameters(false)), auth);
        Assert.Equal(message, Push.Dechiffrer(corps, appareil, auth));
        Assert.Equal(Push.DepuisBase64Url(Push.Base64Url(auth)), auth);
    }

    [Fact]
    public void Un_membre_sans_whatsapp_est_retenu()
    {
        var m = Fiche("Awa");
        m.SansWhatsapp = true;
        var id = _s.Membres.Enregistrer(m).Id;
        Assert.True(_s.Membres.Lister(false).Single(x => x.Id == id).SansWhatsapp);
    }
    // ---------- Version 5 ----------

    [Fact]
    public void Une_absence_non_excusee_donne_une_amende_que_le_tresorier_encaisse()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var binta = Inscrire("Binta", new(2026, 1, 1), nom: "Barry");
        _s.Admins.EnregistrerParametres(_s.Admins.LireParametres() with { AmendeAbsence = 5_000m, AmendeRetard = 2_000m });
        var novembre = Reunion(11);
        _s.Reunions.DefinirPresence(novembre.Id, awa.Id, StatutPresence.Present, "");
        _s.Reunions.Terminer(novembre.Id); // Binta, sans présence saisie, est comptée absente
        var amende = _s.Caisse.ListerAmendes(0).Single();
        Assert.Equal((binta.Id, 5_000m, true), (amende.MembreId, amende.Montant, amende.Due));

        // Présence corrigée : l'amende non payée tombe.
        _s.Reunions.Rouvrir(novembre.Id);
        _s.Reunions.DefinirPresence(novembre.Id, binta.Id, StatutPresence.Excuse, "Malade");
        _s.Reunions.Terminer(novembre.Id);
        Assert.True(_s.Caisse.ListerAmendes(binta.Id).Single().Annulee);

        _s.Caisse.AjouterAmende(binta.Id, new(2026, 12, 1), "Retard de cotisation", 2_000m);
        var retard = _s.Caisse.ListerAmendes(binta.Id).First(a => a.Due);
        Refuse(() => Pour(Role.Secretaire).Caisse.PayerAmende(retard.Id, new(2026, 12, 20), "Comptant"));
        var avant = _s.Caisse.LireSolde().EnCaisse;
        Pour(Role.Tresorier).Caisse.PayerAmende(retard.Id, new(2026, 12, 20), "Comptant");
        Assert.Equal(avant + 2_000m, _s.Caisse.LireSolde().EnCaisse);
        Refuse(() => _s.Caisse.PayerAmende(retard.Id, new(2026, 12, 20), "Comptant"));
        var operation = _s.Caisse.Lister(2026).Single(o => o.Categorie == Categories.Amendes);
        Refuse(() => _s.Caisse.Annuler(operation.Id)); // se corrige depuis le dossier du membre
        _s.Caisse.AnnulerAmende(retard.Id);
        Assert.Equal(avant, _s.Caisse.LireSolde().EnCaisse);
    }

    [Fact]
    public void Un_pret_se_rembourse_selon_son_echeancier()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        _s.Caisse.Ajouter(new(2026, 12, 1), true, "Solde", 1_000_000m);
        var id = _s.Caisse.AccorderPret(awa.Id, new(2026, 12, 5), 100_000m, 3, "Frais de scolarité");
        var p = _s.Caisse.ListerPrets(awa.Id).Single();
        Assert.Equal(900_000m, _s.Caisse.LireSolde().EnCaisse);
        Assert.Equal(new[] { 33_333m, 33_333m, 33_334m }, p.Echeancier.Select(e => e.Montant).ToArray());
        Assert.Equal((2027, 1), (p.Echeancier[0].Annee, p.Echeancier[0].Mois));
        _s.Caisse.Rembourser(id, new(2026, 12, 20), 40_000m);
        p = _s.Caisse.ListerPrets(awa.Id).Single();
        Assert.Equal(60_000m, p.Reste);
        Assert.True(p.Echeancier[0].Reglee);
        Assert.Equal(6_667m, p.Echeancier[1].Paye);
        Refuse(() => _s.Caisse.Rembourser(id, new(2026, 12, 20), 70_000m)); // plus que le reste
        Refuse(() => _s.Caisse.AnnulerPret(id)); // déjà des remboursements
        Assert.Equal(940_000m, _s.Caisse.LireSolde().EnCaisse);
        var lien = _s.Membres.CreerLien(awa.Id);
        Assert.Equal(60_000m, EspaceMembre.Lire(_bd, lien, () => _maintenant)!.Prets.Single().Reste);
    }

    [Fact]
    public void Le_budget_compare_le_prevu_et_le_depense_par_categorie()
    {
        _s.Caisse.AjouterOperation(new(2026, 12, 2), false, "Boissons", 30_000m, "Fêtes et cérémonies");
        _s.Caisse.AjouterOperation(new(2026, 12, 3), false, "Chaises", 50_000m, "");
        _s.Caisse.FixerBudget(2026, "Fêtes et cérémonies", 100_000m);
        _s.Caisse.Classer(_s.Caisse.Lister(2026).Single(o => o.Libelle == "Chaises").Id, "Matériel");
        var b = _s.Caisse.ListerBudget(2026);
        var fetes = b.Single(l => l.Categorie == "Fêtes et cérémonies");
        Assert.Equal((100_000m, 30_000m, 70_000m), (fetes.Prevu, fetes.Depense, fetes.Reste));
        Assert.Equal(50_000m, b.Single(l => l.Categorie == "Matériel").Depense);
        _s.Caisse.FixerBudget(2026, "Fêtes et cérémonies", 0);
        Assert.Equal(0m, _s.Caisse.ListerBudget(2026).Single(l => l.Categorie == "Fêtes et cérémonies").Prevu);
        Refuse(() => Pour(Role.Secretaire).Caisse.FixerBudget(2026, "Matériel", 1m));
    }

    [Fact]
    public void Les_membres_lisent_les_documents_du_groupe()
    {
        var awa = Inscrire("Awa", new(2026, 1, 1));
        var lien = _s.Membres.CreerLien(awa.Id);
        byte[] pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 1, 2];
        Refuse(() => Pour(Role.Tresorier).Admins.AjouterDocument("Statuts", new PieceJointe("application/pdf", pdf)));
        Pour(Role.Secretaire).Admins.AjouterDocument("Statuts", new PieceJointe("application/pdf", pdf));
        var doc = EspaceMembre.Lire(_bd, lien, () => _maintenant)!.Documents.Single();
        Assert.Equal("Statuts", doc.Titre);
        Assert.Equal(pdf, EspaceMembre.Document(_bd, lien, doc.Id, () => _maintenant)!.Donnees);
        Assert.Null(EspaceMembre.Document(_bd, "faux", doc.Id, () => _maintenant));
    }

    [Fact]
    public void Les_codes_a_6_chiffres_suivent_la_norme()
    {
        // Exemple de la RFC 6238 (secret « 12345678901234567890 », 59 secondes après 1970).
        Assert.Equal("287082", Totp.Code("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", 1));
        Assert.Equal("081804", Totp.Code("GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ", 37037036));
        Assert.Equal(32, Totp.NouveauSecret().Length);
    }

    [Fact]
    public void La_double_authentification_demande_le_code_a_la_connexion()
    {
        var connexion = new ConnexionSurPlace(_bd, () => _maintenant);
        _s.Admins.Creer("tres", "Trésorière", Role.Tresorier, "mot-de-passe-long");
        var compte = connexion.Connecter("tres", "mot-de-passe-long").Admin;
        var s = Services.SurPlace(_bd, compte, () => _maintenant);
        var adresse = s.Admins.PreparerDoubleAuthentification();
        var secret = System.Web.HttpUtility.ParseQueryString(new Uri(adresse).Query)["secret"]!;
        Refuse(() => s.Admins.ActiverDoubleAuthentification("000000"));
        s.Admins.ActiverDoubleAuthentification(Totp.Code(secret, Totp.Compteur(_maintenant)));
        Assert.True(_s.Admins.Lister().Single(a => a.Identifiant == "tres").DoubleAuthentification);

        Assert.Throws<ErreurCodeRequis>(() => connexion.Connecter("tres", "mot-de-passe-long"));
        _maintenant = _maintenant.AddSeconds(30);
        var code = Totp.Code(secret, Totp.Compteur(_maintenant));
        Assert.Equal("Trésorière", connexion.ConnecterAvecCode("tres", "mot-de-passe-long", code).Admin.NomComplet);
        Refuse(() => connexion.ConnecterAvecCode("tres", "mot-de-passe-long", code)); // un code ne sert qu'une fois
        Refuse(() => connexion.ConnecterAvecCode("tres", "mauvais-mot-de-passe", Totp.Code(secret, Totp.Compteur(_maintenant) + 1)));

        _s.Admins.RetirerDoubleAuthentification(compte.Id); // téléphone perdu : le président la retire
        Assert.Equal("Trésorière", connexion.Connecter("tres", "mot-de-passe-long").Admin.NomComplet);
    }

    // ---------- Version 6 ----------

    [Fact]
    public void Une_collecte_entre_dans_la_caisse_et_suit_chaque_membre()
    {
        var (awa, binta) = (Inscrire("Awa", new(2026, 1, 1)), Inscrire("Binta", new(2026, 1, 1)));
        var avant = _s.Caisse.LireSolde().EnCaisse;
        var id = _s.Caisse.CreerCollecte("Décès du père d'Awa", "Soutien à la famille", new(2026, 12, 18), 20_000m, new(2026, 12, 31));
        _s.Caisse.Donner(id, binta.Id, new(2026, 12, 19), 20_000m, "Orange Money", "PP261219.1");
        Refuse(() => _s.Caisse.Donner(id, awa.Id, new(2026, 12, 19), 10_000m, "Orange Money", "pp261219.1")); // même référence
        Refuse(() => _s.Caisse.Donner(id, awa.Id, new(2026, 12, 17), 10_000m, "Comptant", "")); // avant la collecte
        _s.Caisse.Donner(id, awa.Id, new(2026, 12, 20), 5_000m, "Comptant", "");
        Assert.Equal(avant + 25_000m, _s.Caisse.LireSolde().EnCaisse);
        var k = _s.Caisse.ListerCollectes().Single();
        Assert.Equal((25_000m, 2, 2, 40_000m), (k.Recu, k.Donateurs, k.Membres, k.Attendu));
        Assert.Equal(15_000m, _s.Caisse.LireCollecte(id).Single(l => l.MembreId == awa.Id).Reste);
        Assert.Contains(_s.Caisse.Lister(2026), o => o.Categorie == Categories.Collectes && o.Montant == 5_000m);
        Refuse(() => _s.Caisse.AnnulerCollecte(id)); // elle a reçu des dons

        var don = _s.Caisse.ListerDons(id).Single(d => d.MembreId == awa.Id);
        _s.Caisse.AnnulerDon(don.Id);
        Assert.Equal(avant + 20_000m, _s.Caisse.LireSolde().EnCaisse);
        _s.Caisse.CloturerCollecte(id, true);
        Refuse(() => _s.Caisse.Donner(id, awa.Id, new(2026, 12, 20), 5_000m, "Comptant", ""));
        Refuse(() => Pour(Role.Secretaire).Caisse.CreerCollecte("Mariage", "", new(2026, 12, 20), 0m, null));

        // La page du membre montre les collectes ouvertes seulement.
        _s.Caisse.CreerCollecte("Naissance chez Binta", "", new(2026, 12, 20), 0m, null);
        var jeton = _s.Membres.CreerLien(awa.Id);
        var page = EspaceMembre.Lire(_bd, jeton, () => _maintenant)!;
        Assert.Equal("Naissance chez Binta", Assert.Single(page.Collectes).Titre);
    }

    [Fact]
    public void Une_reference_de_paiement_ne_sert_qu_une_fois()
    {
        var awa = Inscrire("Awa", new(2026, 11, 1));
        var faits = _s.Cotisations.EncaisserPeriode(awa.Id, new(2026, 11, 1), new(2026, 11, 1), new(2026, 12, 6), "Orange Money", " MP241206.0912.C55 ");
        Assert.Equal("MP241206.0912.C55", faits.Single().Reference);
        Refuse(() => _s.Cotisations.EncaisserPeriode(awa.Id, new(2026, 12, 1), new(2026, 12, 1), new(2026, 12, 6), "Orange Money", "mp241206.0912.c55"));
        _s.Cotisations.AnnulerVersement(faits[0].Id); // annulé : la référence peut resservir
        _s.Cotisations.EncaisserPeriode(awa.Id, new(2026, 11, 1), new(2026, 11, 1), new(2026, 12, 6), "Orange Money", "MP241206.0912.C55");
        // Le reçu est téléchargeable par le membre, dans sa langue.
        var m = _s.Membres.Lister(false).Single();
        m.Langue = "en";
        _s.Membres.Enregistrer(m);
        var jeton = _s.Membres.CreerLien(awa.Id);
        var v = EspaceMembre.Lire(_bd, jeton, () => _maintenant)!.Versements.Single();
        Assert.Equal("MP241206.0912.C55", v.Reference);
        var pdf = Encoding.Latin1.GetString(EspaceMembre.Recu(_bd, jeton, v.Id, () => _maintenant)!);
        Assert.StartsWith("%PDF", pdf);
        Assert.Null(EspaceMembre.Recu(_bd, "mauvais", v.Id, () => _maintenant));
        Assert.Equal("en", EspaceMembre.Lire(_bd, jeton, () => _maintenant)!.Langue);
    }

    [Fact]
    public void Seule_une_inscription_sans_historique_peut_etre_supprimee()
    {
        var (erreur, payeur) = (Inscrire("Erreur", new(2026, 12, 1)), Inscrire("Payeur", new(2026, 12, 1), nom: "Bah"));
        _s.Reunions.DefinirPresence(Reunion(12).Id, erreur.Id, StatutPresence.Present, ""); // réunion pas encore terminée
        _s.Cotisations.Verser(payeur.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        Assert.Equal("", _s.Membres.LireBlocageSuppression(erreur.Id));
        Assert.Contains("paiements", _s.Membres.LireBlocageSuppression(payeur.Id));
        Refuse(() => _s.Membres.SupprimerInscription(payeur.Id));
        Refuse(() => Pour(Role.Tresorier).Membres.SupprimerInscription(erreur.Id));
        _s.Membres.SupprimerInscription(erreur.Id);
        Assert.Equal("Payeur", _s.Membres.Lister(true).Single().Prenom);
        Assert.Contains(_s.Admins.LireJournal(""), j => j.Action == "Inscription supprimée");
    }

    [Fact]
    public void Le_verificateur_voit_tout_mais_ne_modifie_rien()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        var v = Pour(Role.Verificateur);
        Assert.Single(v.Membres.Lister(false));
        Assert.NotNull(v.Caisse.LireSolde());
        Assert.Empty(v.Caisse.ListerCollectes());
        Refuse(() => v.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant"));
        Refuse(() => v.Membres.Enregistrer(awa));
        Refuse(() => v.Reunions.AjouterPoint(Reunion(12).Id, "Accueil", 5));
        Refuse(() => v.Admins.PublierAnnonce("Bonjour", "", null));
        Assert.StartsWith("%PDF", Encoding.Latin1.GetString(DocumentsReunion.RapportTresorier(v)));
    }

    [Fact]
    public void Les_annonces_s_affichent_jusqu_a_leur_date_de_fin()
    {
        var awa = Inscrire("Awa", new(2026, 12, 1));
        Refuse(() => _s.Admins.PublierAnnonce("", "texte", null));
        Refuse(() => _s.Admins.PublierAnnonce("Passée", "", new(2026, 12, 1)));
        var id = _s.Admins.PublierAnnonce("Nouveau lieu", "La réunion de janvier a lieu chez Awa.", new(2026, 12, 31));
        _s.Admins.PublierAnnonce("Permanente", "", null);
        var jeton = _s.Membres.CreerLien(awa.Id);
        Assert.Equal(2, EspaceMembre.Lire(_bd, jeton, () => _maintenant)!.Annonces.Count);
        _maintenant = new(2027, 1, 2, 9, 0, 0);
        Assert.Equal("Permanente", Assert.Single(EspaceMembre.Lire(_bd, jeton, () => _maintenant)!.Annonces).Titre);
        _s.Admins.RetirerAnnonce(id);
        Assert.Equal(2, _s.Admins.ListerAnnonces(true).Count);
        Assert.Single(_s.Admins.ListerAnnonces(false));
    }

    [Fact]
    public void Un_nouveau_titulaire_termine_le_mandat_precedent()
    {
        var (awa, binta) = (Inscrire("Awa", new(2026, 1, 1)), Inscrire("Binta", new(2026, 1, 1), nom: "Bah"));
        _s.Admins.AjouterMandat("Trésorier", awa.Id, "", new(2024, 1, 7), null);
        _s.Admins.AjouterMandat("Président", 0, "Elhadj Barry", new(2024, 1, 7), null);
        _s.Admins.AjouterMandat("Trésorier", binta.Id, "", new(2026, 12, 6), null);
        var mandats = _s.Admins.ListerMandats();
        Assert.Equal(["Président", "Trésorier"], mandats.Where(m => m.EnCours).Select(m => m.Poste));
        Assert.Equal((awa.NomComplet, new DateOnly(2026, 12, 5)), mandats.Where(m => !m.EnCours).Select(m => (m.Nom, m.Fin!.Value)).Single());
        Refuse(() => _s.Admins.AjouterMandat("", awa.Id, "", new(2026, 12, 6), null));
        Refuse(() => _s.Admins.AjouterMandat("Secrétaire", 0, "", new(2026, 12, 6), null));

        _s.Admins.PreparerElection(Reunion(12).Id, [new("Président", awa.Id), new("Président", binta.Id), new("Secrétaire", binta.Id)]);
        var points = _s.Reunions.ListerPoints(Reunion(12).Id);
        Assert.Equal(2, points.Count);
        var votes = _s.Reunions.ListerVotes(Reunion(12).Id);
        Assert.Equal(3, votes.Count);
        Assert.Contains(votes, v => v.Question == $"Élire {binta.NomComplet} comme secrétaire ?");
    }

    [Fact]
    public void Les_documents_existent_en_anglais()
    {
        var en = Langue.Anglais;
        Assert.Equal("Contribution receipt no. 000042", en.T("Reçu de cotisation n° {0}", "000042"));
        Assert.Equal("Reçu de cotisation n° 000042", Langue.Francais.T("Reçu de cotisation n° {0}", "000042"));
        Assert.Equal("Sunday 3 January 2027", en.DateLongue(new(2027, 1, 3)));
        Assert.Equal("Texte inconnu", en.T("Texte inconnu"));
        var awa = Inscrire("Awa", new(2026, 12, 1));
        _s.Cotisations.Verser(awa.Id, 2026, 12, 50_000m, new(2026, 12, 6), "Comptant");
        foreach (var langue in new[] { "fr", "en" })
        {
            Assert.StartsWith("%PDF", Encoding.Latin1.GetString(DocumentsReunion.RapportAnnuel(_s, 2026, langue)));
            Assert.StartsWith("%PDF", Encoding.Latin1.GetString(DocumentsReunion.RapportTresorier(_s, langue)));
            Assert.True(DocumentsReunion.ClasseurAnnee(_s, 2026, langue).Length > 1000);
        }
    }
}
