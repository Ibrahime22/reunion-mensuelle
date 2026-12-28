// Version 6.5 : tableau de bord du président. La santé du groupe sur une page : argent, présences, membres à surveiller.
import * as N from './noyau.js';
import { graphique, LEGENDE_COTISATIONS } from './graphique.js';
import { message } from './messages.js';
const { h, api, tableau, etat, argent, session } = N;

const pourcent = (a, b) => b > 0 ? Math.round(100 * a / b) : null;

export async function tableauDeBord(page) {
  const jour = N.aujourdhui(), ici = N.annee(jour);
  const { seuilAbsences, premiereUtilisation, nomGroupe } = session.parametres;
  const debut = Math.max(2017, N.annee(premiereUtilisation));
  const annees = Array.from({ length: ici - debut + 1 }, (_, i) => debut + i);
  const [bilans, solde, membres, assiduite, retards, totauxParAnnee, tauxAvant, tauxIci, sansWa] = await Promise.all([
    api.Caisse.ListerAnnees(), api.Caisse.LireSolde(), api.Membre.Lister(false), api.Reunion.ListerAssiduite(), api.Cotisation.ListerRetards(),
    Promise.all(annees.map(a => api.Cotisation.ListerTotaux(a))), api.Reunion.ListerTaux(ici - 1), api.Reunion.ListerTaux(ici), N.sansWhatsapp()]);

  // Cotisations : collecté et attendu, par année du logiciel.
  const cotisations = annees.map((a, i) => ({ annee: a, collecte: totauxParAnnee[i].reduce((t, x) => t + x.collecte, 0), attendu: totauxParAnnee[i].reduce((t, x) => t + x.attendu, 0) }));
  const cetteAnnee = cotisations.at(-1);
  // Présences : les 12 dernières réunions terminées.
  const reunions = [...tauxAvant.map(t => ({ ...t, annee: ici - 1 })), ...tauxIci.map(t => ({ ...t, annee: ici }))].filter(t => t.total > 0).slice(-12);
  const presence = reunions.length ? Math.round(100 * reunions.reduce((t, r) => t + r.presents, 0) / reunions.reduce((t, r) => t + r.total, 0)) : null;
  const nouveaux = membres.filter(m => N.annee(m.dateInscription) === ici).length;

  // Membres à surveiller : absences de suite, assiduité faible ou cotisations en retard de 3 mois et plus.
  const parMembre = new Map();
  const fiche = id => parMembre.get(id) ?? parMembre.set(id, { raisons: [], gravite: 0 }).get(id);
  for (const l of assiduite) {
    if (l.niveau === 0 && !(l.taux !== null && l.total >= 4 && l.taux < .5)) continue;
    const f = Object.assign(fiche(l.membreId), { membreId: l.membreId, code: l.code, nomComplet: l.nomComplet, telephone: l.telephone, pays: l.pays, assiduite: l });
    if (l.niveau === 2) { f.raisons.push(etat('Ne vient plus', 'mal')); f.gravite += 3; }
    else if (l.niveau === 1) { f.raisons.push(etat('Absences de suite', 'moyen')); f.gravite += 2; }
    else { f.raisons.push(etat('Vient peu', 'moyen')); f.gravite += 1; }
  }
  for (const r of retards.filter(r => r.nombreMois >= 3)) {
    const f = Object.assign(fiche(r.membreId), { membreId: r.membreId, code: r.code, nomComplet: r.nomComplet, telephone: r.telephone, pays: r.pays, retard: r });
    f.raisons.push(etat(`${r.nombreMois} mois de retard`, r.nombreMois >= 6 ? 'mal' : 'moyen'));
    f.gravite += r.nombreMois >= 6 ? 3 : 2;
  }
  const aSurveiller = [...parMembre.values()].sort((a, b) => b.gravite - a.gravite || a.nomComplet.localeCompare(b.nomComplet, 'fr'));

  const tuile = (titre, valeur, note, genre = '') => h('div.tuile' + (genre ? '.' + genre : ''), h('p.etiquette-tuile', titre), h('p.valeur-tuile', valeur), note && h('p.note-tuile', note));

  page.append(
    h('header.titre', h('h1', 'Tableau de bord'), h('div.boutons.gauche', N.bouton('Imprimer', () => window.print()))),
    h('p.aide', `La santé du groupe en un coup d'œil, mise à jour à chaque ouverture. Seuil d'absences : ${seuilAbsences} réunions de suite.`),
    h('div.tuiles',
      tuile('Somme totale de la réunion', argent(solde.enCaisse), bilans.length > 1 ? variation(bilans) : ''),
      tuile(`Cotisations ${ici}`, cetteAnnee && cetteAnnee.attendu ? `${pourcent(cetteAnnee.collecte, cetteAnnee.attendu)} %` : '–',
        cetteAnnee ? `${argent(cetteAnnee.collecte)} sur ${argent(cetteAnnee.attendu)} attendus` : '', cetteAnnee && pourcent(cetteAnnee.collecte, cetteAnnee.attendu) < 70 ? 'alerte' : ''),
      tuile('Présence moyenne', presence === null ? '–' : `${presence} %`, reunions.length ? `sur les ${reunions.length} dernières réunions` : 'Aucune réunion terminée', presence !== null && presence < 60 ? 'alerte' : ''),
      tuile('Membres actifs', String(membres.length), nouveaux ? `dont ${nouveaux} ${nouveaux > 1 ? 'inscrits' : 'inscrit'} en ${ici}` : `aucune nouvelle inscription en ${ici}`),
      tuile('À surveiller', String(aSurveiller.length), aSurveiller.length ? 'membres : absences ou retards' : 'Tout le monde suit', aSurveiller.length ? 'alerte' : '')),
    h('div.cote',
      graphique(bilans.map(b => ({ libelle: String(b.annee).slice(2), titre: String(b.annee), valeur: b.solde,
        lignes: [`En caisse fin ${b.annee} : ${argent(b.solde)}`, `Reçu : ${argent(b.collecteAvant + b.entreesLogiciel)}`, `Dépensé : ${argent(b.depensesAvant + b.depensesLogiciel)}`] })),
      { titre: 'Somme en caisse à la fin de chaque année', hauteur: 280 }),
      graphique(reunions.map(r => {
        const p = pourcent(r.presents, r.total);
        return { libelle: N.MOIS_COURTS[r.mois - 1], titre: N.moisAnnee(r.annee, r.mois), valeur: p, genre: p < 60 ? 'b2' : 'b1', lignes: [`${p} %`, `${r.presents} présents sur ${r.total}`] };
      }), { titre: 'Présence aux 12 dernières réunions', maximum: 100, suffixe: ' %', hauteur: 280 })),
    cotisations.length > 0 && graphique(cotisations.map(c => ({ libelle: String(c.annee), titre: String(c.annee), valeur: c.collecte, cible: c.attendu,
      lignes: [`Collecté : ${argent(c.collecte)}`, `Attendu : ${argent(c.attendu)}`, c.attendu ? `${pourcent(c.collecte, c.attendu)} % des cotisations` : ''].filter(Boolean) })),
    { titre: 'Cotisations collectées et attendues, par année', legende: LEGENDE_COTISATIONS, hauteur: 260 }),
    h('section', h('h2', 'Membres à surveiller'),
      h('p.aide', `Absences de suite (au-delà de ${seuilAbsences}), moins d'une présence sur deux, ou 3 mois de cotisation en retard et plus. Un mot gentil suffit souvent.`),
      tableau([
        { t: 'Membre', v: f => h('a', { href: `#/membres/${f.membreId}` }, f.nomComplet), tri: f => f.nomComplet },
        { t: 'Pourquoi', tri: f => -f.gravite, v: f => h('span.raisons', f.raisons) },
        { t: 'Absences de suite', d: true, v: f => f.assiduite ? String(f.assiduite.absencesConsecutives) : '–', tri: f => f.assiduite?.absencesConsecutives ?? 0 },
        { t: 'Présence', d: true, s: true, v: f => f.assiduite?.taux != null ? `${Math.round(f.assiduite.taux * 100)} %` : '–', tri: f => f.assiduite?.taux ?? 1 },
        { t: 'Retard', d: true, v: f => f.retard ? argent(f.retard.montant) : '–', tri: f => f.retard?.montant ?? 0 },
        { t: '', tri: false, v: f => f.telephone && N.boutonRappel({ ...f, id: f.membreId }, sansWa,
          f.retard ? message('rappel', N.langueDe(f.membreId), { nom: f.nomComplet, montant: argent(f.retard.montant), mois: f.retard.nombreMois, groupe: nomGroupe })
            : message('absences', N.langueDe(f.membreId), { nom: f.nomComplet, groupe: nomGroupe }), 'Écrire par') }
      ], aSurveiller, { vide: 'Aucun membre à surveiller : tout le monde vient et paie.' })));
}

/** Évolution de la caisse depuis la fin de l'année dernière. */
function variation(bilans) {
  const [avant, ici] = bilans.slice(-2);
  const d = ici.solde - avant.solde;
  return d === 0 ? `Comme fin ${avant.annee}` : `${d > 0 ? '+' : '−'} ${argent(Math.abs(d))} depuis fin ${avant.annee}`;
}
