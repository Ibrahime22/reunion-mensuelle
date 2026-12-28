// Demandes envoyées par les membres depuis leur espace : paiements à confirmer, absences annoncées, corrections de coordonnées.
import * as N from './noyau.js';
const { h, api, bouton, champ, argent, annoncer, aRole, Role } = N;

const periode = (de, a) => {
  const m = iso => N.moisAnnee(Number(iso.slice(0, 4)), Number(iso.slice(5, 7)));
  return de === a ? m(de) : `${m(de)} à ${m(a)}`;
};

/** Combien de demandes attendent une réponse (pour l'accueil). */
export async function compterDemandes() {
  const [p, a, c] = await Promise.all([api.Cotisation.ListerPaiementsDeclares(), api.Reunion.ListerAbsencesAnnoncees(), api.Membre.ListerCorrections()]);
  return { paiements: p.length, absences: a.length, corrections: c.length, total: p.length + a.length + c.length };
}

async function refuser(titre, texte, faire) {
  const motif = champ('Motif (le membre le verra)', { maxlength: 200, required: true });
  if (!await N.formulaire(titre, [h('p', texte), motif.el], 'Refuser')) return;
  if (!motif.valeur.trim()) throw new N.Erreur('Écrivez le motif du refus : le membre le verra dans son espace.');
  await faire(motif.valeur.trim());
  N.rafraichir();
}

export async function demandes(page) {
  const [paiements, absences, corrections, membres] = await Promise.all([
    api.Cotisation.ListerPaiementsDeclares(), api.Reunion.ListerAbsencesAnnoncees(), api.Membre.ListerCorrections(), api.Membre.Lister(true)]);
  const tresorier = aRole(Role.Tresorier), secretaire = aRole(Role.Secretaire);
  const fiche = new Map(membres.map(m => [m.id, m]));
  const qui = x => h('div.qui-inscrit', h('a', { href: `#/membres/${x.membreId}` }, h('strong', x.nomComplet)), h('span.aide', h('span.code', x.code), `, envoyé le ${N.heure(x.quand)}`));
  const vide = t => h('p.vide', t);

  page.append(
    h('header.titre', h('h1', 'Demandes des membres')),
    h('p.aide', 'Les membres envoient ces demandes depuis leur espace. Ils voient votre réponse dans leur espace et reçoivent une notification s\'ils les ont activées.'),

    h('section.bloc', h('h2', paiements.length ? `Paiements à confirmer (${paiements.length})` : 'Paiements à confirmer'),
      h('p.aide', 'Vérifiez sur le téléphone du trésorier que le paiement est bien arrivé (même montant, même référence) avant de confirmer ; pour un paiement en espèces, que l\'argent a bien été remis. La confirmation enregistre les versements et le reçu.'),
      paiements.length ? h('ul.liste-demandes', paiements.map(p => h('li', qui(p),
        h('div', h('strong', argent(p.montant)), h('span', ` pour ${periode(p.premierMois, p.dernierMois)}`),
          p.operateur === 'Comptant'
            ? h('p.aide', h('strong', 'En espèces'), p.reference ? `, remis à ${p.reference}` : '', `, le ${N.dateLongue(p.date)}`)
            : h('p.aide', `${p.operateur}, référence `, h('span.code', { translate: 'no' }, p.reference), `, payé le ${N.dateLongue(p.date)}`)),
        tresorier ? h('div.boutons.gauche',
          bouton('Confirmer le paiement', async () => {
            if (!await N.confirmer(`Confirmer le paiement de ${p.nomComplet} ?`, p.operateur === 'Comptant'
              ? `${argent(p.montant)} reçus en espèces${p.reference ? ` (remis à ${p.reference})` : ''} pour ${periode(p.premierMois, p.dernierMois)}. Confirmez seulement si l'argent a bien été remis.`
              : `${argent(p.montant)} reçus par ${p.operateur} (référence ${p.reference}) pour ${periode(p.premierMois, p.dernierMois)}.`, 'Confirmer le paiement')) return;
            await api.Cotisation.ConfirmerPaiement(p.id);
            annoncer(`Paiement de ${p.nomComplet} enregistré.`);
            N.rafraichir();
          }, { genre: 'principal' }),
          bouton('Refuser', () => refuser(`Refuser le paiement de ${p.nomComplet} ?`, p.operateur === 'Comptant' ? `${argent(p.montant)} en espèces.` : `${argent(p.montant)}, référence ${p.reference}.`, m => api.Cotisation.RefuserPaiement(p.id, m))))
          : h('p.aide', 'Le trésorier confirme les paiements.'))))
        : vide('Aucun paiement à confirmer.')),

    h('section.bloc', h('h2', absences.length ? `Absences annoncées (${absences.length})` : 'Absences annoncées'),
      absences.length ? h('ul.liste-demandes', absences.map(a => h('li', qui(a),
        h('div', h('strong', `Réunion du ${N.dateLongue(a.dateReunion)}`), h('p', a.motif)),
        secretaire ? h('div.boutons.gauche',
          bouton('Excuser l\'absence', async () => {
            await api.Reunion.AccepterAbsence(a.id);
            annoncer(`${a.nomComplet} sera noté absent excusé.`);
            N.rafraichir();
          }, { genre: 'principal' }),
          bouton('Refuser', () => refuser(`Refuser l'absence de ${a.nomComplet} ?`, `Réunion du ${N.dateLongue(a.dateReunion)} : ${a.motif}`, m => api.Reunion.RefuserAbsence(a.id, m))))
          : h('p.aide', 'Le secrétaire répond aux absences.'))))
        : vide('Aucune absence annoncée.')),

    h('section.bloc', h('h2', corrections.length ? `Corrections de coordonnées (${corrections.length})` : 'Corrections de coordonnées'),
      corrections.length ? h('ul.liste-demandes', corrections.map(c => {
        const m = fiche.get(c.membreId), n = c.nouvelles;
        const lignes = [['Téléphone', m?.telephone, n.telephone], ['Courriel', m?.courriel, n.courriel], ['Quartier', m?.quartier, n.quartier], ['Commune', m?.commune, n.commune],
          ['Pays', m?.pays, n.pays], ['Langue', m?.langue === 'en' ? 'Anglais' : 'Français', n.langue === 'en' ? 'Anglais' : 'Français'],
          ['WhatsApp', m?.sansWhatsapp ? 'Non' : 'Oui', n.sansWhatsapp ? 'Non' : 'Oui']].filter(([, avant, apres]) => (avant ?? '') !== (apres ?? ''));
        return h('li', qui(c),
          h('table.changements', h('thead', h('tr', h('th', ''), h('th', 'Actuellement'), h('th', 'Demandé'))),
            h('tbody', lignes.map(([t, avant, apres]) => h('tr', h('th', t), h('td', avant || '—'), h('td', h('strong', apres || '—')))))),
          secretaire ? h('div.boutons.gauche',
            bouton('Mettre la fiche à jour', async () => {
              await api.Membre.AccepterCorrection(c.id);
              annoncer(`La fiche de ${c.nomComplet} est à jour.`);
              N.rafraichir();
            }, { genre: 'principal' }),
            bouton('Refuser', () => refuser(`Refuser la correction de ${c.nomComplet} ?`, 'Sa fiche ne changera pas.', m => api.Membre.RefuserCorrection(c.id, m))))
            : h('p.aide', 'Le secrétaire met les fiches à jour.'));
      })) : vide('Aucune correction demandée.')));
}
