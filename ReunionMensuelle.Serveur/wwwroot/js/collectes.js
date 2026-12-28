// Collectes ponctuelles : une somme demandée à tous les membres pour un décès, un mariage, une naissance…
import * as N from './noyau.js';
import { message, somme } from './messages.js';
const { h, api, bouton, champ, tableau, etat, argent, annoncer, confirmer, session } = N;

const memoire = { collecte: null };

const etatCollecte = k => k.annulee ? etat('Annulée', 'neutre') : k.cloturee ? etat('Close', 'bien') : etat('Ouverte', 'moyen');

/** Onglet « Collectes » de la caisse : la liste, puis le détail de la collecte choisie. */
export function ongletCollectes(ecrit) {
  const bloc = h('div');
  bloc.replaceChildren(h('p.aide', '…'));
  N.essayer(async () => {
    const collectes = await api.Caisse.ListerCollectes();
    const choisie = collectes.find(k => k.id === memoire.collecte);
    bloc.replaceChildren(choisie ? await detail(choisie, ecrit) : liste(collectes, ecrit));
  });
  return bloc;
}

function liste(collectes, ecrit) {
  const ouvrir = k => { memoire.collecte = k.id; N.rafraichir(); };
  return h('div',
    h('div.outils', h('p.aide', 'Une collecte demande une somme à tous les membres pour un événement : décès, mariage, naissance, maladie… Chaque don entre dans la caisse. L\'aide remise ensuite s\'enregistre comme une dépense, catégorie « Aides aux membres ».'),
      ecrit && bouton('Nouvelle collecte', () => nouvelle(), { genre: 'principal' })),
    tableau([
      { t: 'Date', v: k => k.date },
      { t: 'Collecte', v: k => h('a', { href: '#/caisse', onclick: e => { e.preventDefault(); ouvrir(k); } }, k.titre) },
      { t: 'Demandé par membre', d: true, tri: k => k.montantParMembre, v: k => k.montantParMembre ? argent(k.montantParMembre) : 'Libre' },
      { t: 'Reçu', d: true, tri: k => k.recu, v: k => argent(k.recu) },
      { t: 'Donateurs', d: true, tri: k => k.donateurs, v: k => `${k.donateurs} sur ${k.membres}` },
      { t: 'État', v: etatCollecte }
    ], collectes, { ouvrir, vide: 'Aucune collecte pour le moment.' }));
}

async function nouvelle() {
  const titre = champ('Titre', { placeholder: 'Baptême chez Boubacar Diallo', maxlength: 120 });
  const motif = champ('Message aux membres (facultatif)', { type: 'multiligne', rows: 3, placeholder: 'La levée du corps aura lieu…' });
  const montant = champ(`Montant demandé à chaque membre (${session.parametres.devise})`, { inputmode: 'numeric', placeholder: '0 = chacun donne ce qu\'il veut' });
  const date = champ('Début', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui() });
  const echeance = champ('Date limite (facultatif)', { type: 'date', min: N.aujourdhui() });
  if (!await N.formulaire('Nouvelle collecte', [titre.el, motif.el, montant.el, h('div.ligne', date.el, echeance.el)], 'Ouvrir la collecte')) return;
  const id = await api.Caisse.CreerCollecte(titre.valeur, motif.valeur, date.valeur, N.lireMontant(montant.valeur || '0'), echeance.valeur || null);
  memoire.collecte = id;
  annoncer('La collecte est ouverte. Prévenez les membres avec les boutons « Prévenir ».');
  N.rafraichir();
}

async function detail(k, ecrit) {
  const [lignes, dons, sansWa] = await Promise.all([api.Caisse.LireCollecte(k.id), api.Caisse.ListerDons(k.id), N.sansWhatsapp()]);
  const devise = session.parametres.devise;
  const texte = l => message('collecte', l.langue, {
    nom: l.nomComplet, groupe: session.parametres.nomGroupe, titre: k.titre, motif: k.motif,
    demande: k.montantParMembre ? somme(k.montantParMembre, devise) : '', donne: l.donne ? somme(l.donne, devise) : '', echeance: k.echeance
  });
  const restants = lignes.filter(l => k.montantParMembre ? l.reste > 0 : l.donne === 0);
  const ouverte = !k.cloturee && !k.annulee;

  return h('div',
    h('button.lien-retour', { type: 'button', onclick: () => { memoire.collecte = null; N.rafraichir(); } }, 'Toutes les collectes'),
    h('header.entete-pret', h('h2', k.titre), etatCollecte(k)),
    k.motif && h('p', k.motif),
    h('p.aide', `Ouverte le ${N.dateLongue(k.date)}${k.echeance ? `, date limite : ${N.dateLongue(k.echeance)}` : ''}. ${k.montantParMembre ? `${argent(k.montantParMembre)} demandés à chaque membre.` : 'Chacun donne ce qu\'il veut.'}`),
    h('dl.registre',
      h('div', h('dt', 'Reçu'), h('dd', argent(k.recu))),
      k.montantParMembre > 0 && h('div', h('dt', 'Attendu'), h('dd', argent(k.attendu))),
      h('div', h('dt', 'Donateurs'), h('dd', `${k.donateurs} sur ${k.membres}`))),
    ecrit && h('div.boutons.gauche',
      ouverte && restants.some(l => l.sansWhatsapp) && bouton(`SMS à ceux qui n'ont pas encore donné (${restants.filter(l => l.sansWhatsapp).length})`, async () => {
        for (const langue of ['fr', 'en']) {
          const groupe = restants.filter(l => l.sansWhatsapp && l.langue === langue);
          if (groupe.length) await N.sms(groupe.map(l => ({ ...l, id: l.membreId })),
            message('collecte', langue, { nom: langue === 'en' ? 'everyone' : 'à tous', groupe: session.parametres.nomGroupe, titre: k.titre, motif: k.motif,
              demande: k.montantParMembre ? somme(k.montantParMembre, devise) : '', echeance: k.echeance }));
        }
      }),
      ouverte && bouton('Clore la collecte', async () => {
        if (!await confirmer('Clore cette collecte ?', `${argent(k.recu)} reçus de ${k.donateurs} membres. On ne pourra plus ajouter de don, sauf en la rouvrant.`, 'Clore')) return;
        await api.Caisse.CloturerCollecte(k.id, true); annoncer('La collecte est close.'); N.rafraichir();
      }),
      k.cloturee && !k.annulee && bouton('Rouvrir', async () => { await api.Caisse.CloturerCollecte(k.id, false); N.rafraichir(); }),
      !k.annulee && k.recu === 0 && bouton('Annuler la collecte', async () => {
        if (!await confirmer('Annuler cette collecte ?', 'Elle restera visible, barrée.', 'Annuler la collecte', 'danger')) return;
        await api.Caisse.AnnulerCollecte(k.id); N.rafraichir();
      }),
      bouton('Feuille de la collecte (PDF)', () => N.document_(`collecte/${k.id}`, `collecte-${k.id}.pdf`))),
    h('h2.sous-titre', 'Membres'),
    tableau([
      { t: 'Identifiant', v: l => h('span.code', l.code) },
      { t: 'Membre', v: l => h('a', { href: `#/membres/${l.membreId}` }, l.nomComplet) },
      ...(k.montantParMembre ? [{ t: 'Demandé', d: true, v: l => argent(l.attendu) }] : []),
      { t: 'Donné', d: true, tri: l => l.donne, v: l => l.donne ? argent(l.donne) : '–' },
      { t: 'Situation', tri: l => l.donne, v: l => k.montantParMembre ? (l.reste === 0 ? etat('A donné', 'bien') : l.donne ? etat(`Reste ${argent(l.reste)}`, 'moyen') : etat('Pas encore', 'mal')) : l.donne ? etat('A donné', 'bien') : etat('Pas encore', 'neutre') },
      { t: '', tri: false, v: l => ecrit && ouverte && [
        bouton('Encaisser', () => donner(k, l), { genre: 'principal' }),
        (k.montantParMembre ? l.reste > 0 : !l.donne) && N.boutonRappel({ ...l, id: l.membreId }, sansWa, texte(l), 'Prévenir')] }
    ], lignes),
    h('h2.sous-titre', `Dons reçus (${dons.filter(d => !d.annule).length})`),
    tableau([
      { t: 'Date', v: d => d.date }, { t: 'Membre', v: d => d.nomComplet }, { t: 'Montant', d: true, v: d => argent(d.montant) },
      { t: 'Mode', v: d => d.mode }, { t: 'Référence', s: true, v: d => d.reference }, { t: 'Encaissé par', s: true, v: d => d.auteur },
      { t: 'État', v: d => d.annule ? etat('Annulé', 'mal') : etat('Valide', 'bien') },
      { t: '', tri: false, v: d => ecrit && !d.annule && bouton('Annuler', async () => {
        if (!await confirmer('Annuler ce don ?', `${d.nomComplet} : ${argent(d.montant)}. L'argent sort de la caisse ; le don reste visible, barré.`, 'Annuler le don', 'danger')) return;
        await api.Caisse.AnnulerDon(d.id); N.rafraichir();
      }) }
    ], dons, { vide: 'Aucun don pour le moment.' }));
}

async function donner(k, l) {
  const montant = champ(`Montant (${session.parametres.devise})`, { inputmode: 'numeric', value: k.montantParMembre && l.reste ? N.nombre(l.reste) : '' });
  const date = champ('Reçu le', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui(), min: k.date });
  const mode = champ('Mode', {}, { choix: N.MODES.map(x => [x, x]) });
  const reference = champ('Référence (Orange Money…)', { maxlength: 60 });
  if (!await N.formulaire('Encaisser un don', [h('p', `${l.nomComplet}, collecte « ${k.titre} ».`), montant.el, h('div.ligne', date.el, mode.el), reference.el], 'Encaisser')) return;
  await api.Caisse.Donner(k.id, l.membreId, date.valeur, N.lireMontant(montant.valeur), mode.valeur, reference.valeur);
  annoncer(`Don de ${argent(N.lireMontant(montant.valeur))} encaissé.`, ['Annuler', async () => {
    const don = (await api.Caisse.ListerDons(k.id)).filter(d => d.membreId === l.membreId && !d.annule).sort((a, b) => b.id - a.id)[0];
    if (don) { await api.Caisse.AnnulerDon(don.id); annoncer('Le don est annulé.'); N.rafraichir(); }
  }]);
  N.rafraichir();
}
