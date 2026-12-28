// Outils communs : appels au serveur, construction de la page, formats, fenêtres.
import { langue, locale, changerLangue, affichage, changerAffichage, estSombre, TAILLES } from './langue.js';
export { langue, locale, changerLangue, affichage, changerAffichage, estSombre, TAILLES };

export const Role = { President: 0, Tresorier: 1, Secretaire: 2, Verificateur: 3 };
export const NOMS_ROLES = ['Président', 'Trésorier', 'Secrétaire', 'Vérificateur des comptes'];
export const Presence = { Absent: 0, Present: 1, Excuse: 2 };
export const Statut = { Planifiee: 0, Terminee: 1, Annulee: 2 };
export const MODES = ['Comptant', 'Orange Money', 'Mobile Money', 'Virement', 'Autre'];

/** Personne connectée et réglages du groupe, partagés par tous les écrans. */
export const session = { moi: null, parametres: null };
export const aRole = role => session.moi?.role === Role.President || session.moi?.role === role;

// ---------- Serveur ----------

export class Erreur extends Error {}
export class SessionFinie extends Erreur {}
/** Pas de réseau : le serveur n'a pas été joint. */
export class ReseauCoupe extends Erreur {}
/** Saisie gardée sur l'appareil, envoyée au retour d'Internet. Ce n'est pas une erreur pour la personne. */
export class MisEnAttente extends Erreur {}

export async function echanger(chemin, options) {
  let reponse;
  try {
    reponse = await fetch(chemin, { credentials: 'same-origin', signal: AbortSignal.timeout(40000), ...options });
  } catch {
    throw new ReseauCoupe('Le serveur ne répond pas. Vérifiez la connexion Internet, puis regardez si votre action est enregistrée avant de la refaire.');
  }
  if (reponse.ok) return reponse;
  if (reponse.status === 401) throw new SessionFinie('Votre session a expiré. Reconnectez-vous.');
  if (reponse.status === 422) {
    const j = await reponse.json();
    throw Object.assign(new Erreur(j.message), { codeRequis: !!j.codeRequis });
  }
  if (reponse.status === 426) throw new Erreur('Une nouvelle version est en ligne. Rechargez la page.');
  if (reponse.status === 429) throw new Erreur('Trop d\'essais. Attendez une minute avant de recommencer.');
  throw new Erreur(`Le serveur a répondu par une erreur (${reponse.status}). Réessayez plus tard.`);
}

const ENTETES = { 'Content-Type': 'application/json', 'X-Reunion-Version': '9', 'X-Reunion-Web': '1' };

// ---------- Sans Internet ----------
// Les lectures réussies sont gardées sur l'appareil et resservies sans réseau. Quelques saisies
// (présences, points, paiements, dépenses, voix d'un vote) sont gardées dans une file et envoyées au retour
// d'Internet, chacune avec une clé : le serveur ne fait jamais deux fois la même.

const LECTURE = /^(Lister|Lire|Chercher|Doublons)/;
const EN_FILE = {
  'Reunion.DefinirPresence': 'Présence', 'Reunion.MarquerResteCommePresent': 'Présences', 'Reunion.ModifierPoint': 'Point débattu',
  'Reunion.CompterSalle': 'Voix de la salle', 'Cotisation.Verser': 'Paiement', 'Cotisation.VerserPeriode': 'Paiement de plusieurs mois', 'Cotisation.EncaisserPeriode': 'Paiement',
  'Caisse.Donner': 'Don à une collecte',
  'Caisse.Ajouter': 'Opération de caisse', 'Caisse.AjouterOperation': 'Opération de caisse'
};
const CACHE = 'lectures-v1', FILE = 'saisies-hors-ligne';

/** État affiché par app.js : hors ligne depuis…, saisies en attente. */
export const reseau = { horsLigne: false, donneesDu: null, ecouteurs: new Set() };
const prevenir = () => reseau.ecouteurs.forEach(f => f());

const lireFile = () => { try { return JSON.parse(localStorage.getItem(FILE) ?? '[]'); } catch { return []; } };
const ecrireFile = file => { try { localStorage.setItem(FILE, JSON.stringify(file)); } catch { /* stockage plein ou interdit */ } prevenir(); };
export const saisiesEnAttente = () => lireFile();

function passer(horsLigne, donneesDu = null) {
  if (reseau.horsLigne === horsLigne && !donneesDu) return;
  Object.assign(reseau, { horsLigne, donneesDu: horsLigne ? (donneesDu ?? reseau.donneesDu) : null });
  prevenir();
}

const cleCache = (chemin, corps) => new Request(`${location.origin}/hors-ligne/${chemin}?${encodeURIComponent(corps)}`);

async function garder(chemin, corps, texte) {
  try {
    const cache = await caches.open(CACHE);
    await cache.put(cleCache(chemin, corps), new Response(texte, { headers: { 'X-Quand': String(Date.now()) } }));
  } catch { /* navigateur sans cache (navigation privée) */ }
}

async function relire(chemin, corps) {
  try {
    const r = await (await caches.open(CACHE)).match(cleCache(chemin, corps));
    return r ? { texte: await r.text(), quand: Number(r.headers.get('X-Quand')) } : null;
  } catch { return null; }
}

/** Efface ce qui est gardé sur l'appareil (à la déconnexion : l'appareil peut être partagé). */
export async function oublierAppareil() {
  try { await caches.delete(CACHE); localStorage.removeItem('moi'); localStorage.removeItem('parametres'); } catch { /* rien à effacer */ }
}

const nouvelleCle = () => crypto.randomUUID?.() ?? Array.from(crypto.getRandomValues(new Uint8Array(16)), o => o.toString(16).padStart(2, '0')).join('');

let envoiEnCours = null;
/** Envoie les saisies gardées, dans l'ordre. Renvoie les messages des saisies refusées par le serveur. */
export function synchroniser() {
  envoiEnCours ??= (async () => {
    const refusees = [];
    try {
      // D'abord vérifier que le serveur répond (et que la session est encore ouverte).
      try { await echanger('api/moi'); } catch (e) { if (e instanceof ReseauCoupe) passer(true); throw e; }
      for (const s of lireFile()) {
        try {
          await echanger(s.chemin, { method: 'POST', headers: { ...ENTETES, 'X-Reunion-Cle': s.cle }, body: s.corps });
        } catch (e) {
          if (e instanceof ReseauCoupe || e instanceof SessionFinie) { if (e instanceof ReseauCoupe) passer(true); throw e; }
          refusees.push(`${s.libelle} du ${heure(new Date(s.quand).toISOString())} : ${e.message}`);
        }
        ecrireFile(lireFile().filter(x => x.cle !== s.cle));
      }
      passer(false);
      return refusees;
    } finally {
      envoiEnCours = null;
    }
  })();
  return envoiEnCours;
}

/** api.Membre.Lister(false) appelle IMembreService.Lister(false) sur le serveur. */
export const api = new Proxy({}, {
  get: (_, service) => new Proxy({}, {
    get: (_, methode) => async (...valeurs) => {
      const contrat = service === 'Connexion' ? 'IConnexion' : `I${service}Service`;
      const chemin = `api/${contrat}/${methode}`, corps = JSON.stringify(valeurs), lecture = LECTURE.test(methode);
      let reponse;
      try {
        reponse = await echanger(chemin, { method: 'POST', headers: ENTETES, body: corps });
      } catch (e) {
        if (!(e instanceof ReseauCoupe) || service === 'Connexion') throw e;
        if (lecture) {
          const garde = await relire(chemin, corps);
          if (garde) { passer(true, garde.quand); return garde.texte ? JSON.parse(garde.texte) : null; }
          passer(true);
          throw new ReseauCoupe('Pas d\'Internet, et cet écran n\'a pas encore été ouvert sur cet appareil. Réessayez au retour de la connexion.');
        }
        const libelle = EN_FILE[`${service}.${methode}`];
        if (!libelle) { passer(true); throw new ReseauCoupe('Pas d\'Internet : cette action doit attendre le retour de la connexion.'); }
        ecrireFile([...lireFile(), { cle: nouvelleCle(), chemin, corps, libelle, quand: Date.now() }]);
        passer(true);
        throw new MisEnAttente(`Pas d'Internet : ${libelle.toLowerCase()} gardé sur cet appareil. Il sera envoyé tout seul au retour de la connexion.`);
      }
      const texte = await reponse.text();
      if (lecture) garder(chemin, corps, texte);
      if (reseau.horsLigne) synchroniser().catch(() => {});
      return texte ? JSON.parse(texte) : null;
    }
  })
});

/** Personne connectée ; sans réseau, la dernière connue sur cet appareil. */
export async function moi() {
  try {
    const m = await (await echanger('api/moi')).json();
    try { localStorage.setItem('moi', JSON.stringify(m)); } catch { /* navigation privée */ }
    return m;
  } catch (e) {
    const garde = (() => { try { return JSON.parse(localStorage.getItem('moi')); } catch { return null; } })();
    if (e instanceof ReseauCoupe && garde) { passer(true); return garde; }
    throw e;
  }
}
export const seDeconnecter = async () => { await echanger('api/deconnexion', { method: 'POST' }); await oublierAppareil(); };

/** Appel JSON hors du protocole commun (notifications, émargement, SMS…). */
export async function demander(chemin, valeur) {
  const reponse = await echanger(chemin, valeur === undefined ? {} : { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(valeur) });
  const texte = await reponse.text();
  return texte ? JSON.parse(texte) : null;
}

/** Télécharge un document produit par le serveur (PDF, Excel). */
export async function document_(chemin, nom) {
  // Le document suit la langue de l'écran (français ou anglais).
  const avecLangue = `${chemin}${chemin.includes('?') ? '&' : '?'}langue=${langue}`;
  remettre(await (await echanger('documents/' + avecLangue)).blob(), nom);
}

export function remettre(blob, nom) {
  const lien = h('a', { href: URL.createObjectURL(blob), download: nom });
  document.body.append(lien);
  lien.click();
  lien.remove();
  setTimeout(() => URL.revokeObjectURL(lien.href), 60000);
}

// ---------- Construction de la page ----------

/** h('div.classe', { attributs, onclick }, ...enfants). Le texte est toujours inséré comme texte, jamais comme HTML. */
export function h(selecteur, ...reste) {
  const [balise, ...classes] = selecteur.split('.');
  const el = document.createElement(balise);
  if (classes.length) el.className = classes.join(' ');
  const attributs = reste[0] && typeof reste[0] === 'object' && !(reste[0] instanceof Node) && !Array.isArray(reste[0]) ? reste.shift() : {};
  for (const [cle, valeur] of Object.entries(attributs)) {
    if (valeur === undefined || valeur === null || valeur === false) continue;
    if (cle.startsWith('on')) el.addEventListener(cle.slice(2), valeur);
    else if (['value', 'checked', 'disabled', 'open'].includes(cle)) el[cle] = valeur;
    else el.setAttribute(cle, valeur === true ? '' : valeur);
  }
  el.append(...reste.flat(3).filter(x => x !== null && x !== undefined && x !== false && x !== ''));
  return el;
}

/** Bouton qui se bloque pendant l'échange avec le serveur et montre l'erreur s'il y en a une. */
export function bouton(texte, action, { genre = '', desactive = false, titre } = {}) {
  const el = h('button' + (genre ? '.' + genre : ''), { type: 'button', disabled: desactive, title: titre, 'aria-label': titre }, texte);
  el.addEventListener('click', () => essayer(action, el));
  return el;
}

export async function essayer(action, el) {
  if (el) { el.disabled = true; el.classList.add('occupe'); }
  try {
    await action();
    return true;
  } catch (e) {
    if (e instanceof MisEnAttente) { annoncer(e.message); return true; }
    montrerErreur(e);
    return false;
  } finally {
    if (el) { el.disabled = false; el.classList.remove('occupe'); }
  }
}

export function montrerErreur(e) {
  if (e instanceof SessionFinie) return window.dispatchEvent(new CustomEvent('session-finie', { detail: e.message }));
  if (!(e instanceof Erreur)) console.error(e);
  informer(e instanceof Erreur ? e.message : 'Une erreur inattendue s\'est produite. Rechargez la page et vérifiez votre dernière action.', 'Action non effectuée');
}

let numero = 0;

/** Champ avec son étiquette. Renvoie un objet { el, champ, valeur }. */
export function champ(etiquette, attributs = {}, { aide, choix } = {}) {
  const id = 'c' + ++numero;
  const { value, ...autres } = attributs;
  const entree = choix
    ? h('select', { id, ...autres }, choix.map(([v, t]) => h('option', { value: v }, t)))
    : h(attributs.type === 'multiligne' ? 'textarea' : 'input', { id, autocomplete: 'off', ...autres, type: attributs.type === 'multiligne' ? null : attributs.type ?? 'text' });
  if (value !== undefined && value !== null) entree.value = value;
  return {
    champ: entree,
    get valeur() { return entree.value; },
    set valeur(v) { entree.value = v; },
    el: h('div.champ', h('label', { for: id }, etiquette), entree, aide && h('p.aide', aide))
  };
}

// Ordre de tri choisi pour chaque tableau, gardé pendant les mises à jour en direct.
const tris = new Map();

/**
 * Tableau. colonnes : { t: titre, v: ligne => contenu, d: à droite, s: secondaire (masquée sur iPad en portrait),
 * tri: ligne => valeur de tri, ou false pour une colonne qu'on ne trie pas }. Un clic sur un titre trie la colonne.
 * Sur un téléphone, chaque ligne devient une fiche.
 */
export function tableau(colonnes, lignes, { vide = 'Rien à afficher.', legende, ouvrir } = {}) {
  if (!lignes.length) return h('p.vide', vide);
  const cle = colonnes.map(c => c.t).join('|');
  const tri = tris.get(cle) ?? { col: -1, sens: 1 };
  const triable = c => c.t && c.tri !== false;
  const valeur = (c, l) => {
    if (c.tri) return c.tri(l);
    const v = c.v(l), t = (v instanceof Node ? v.textContent : typeof v === 'string' ? v : '').trim();
    if (!c.d) return simplifier(t);
    const n = Number(t.replace(/[^\d,-]/g, '').replace(',', '.'));
    return t === '' || t === '–' || Number.isNaN(n) ? -Infinity : n;
  };
  const ligne = l => h('tr' + (ouvrir ? '.ouvrable' : ''), ouvrir ? { onclick: e => { if (!e.target.closest('button,a,input,select')) ouvrir(l); } } : {},
    colonnes.map(c => h('td' + (c.d ? '.droite' : '') + (c.s ? '.secondaire' : '') + (c.t ? '' : '.actions'), { 'data-titre': c.t }, c.v(l))));
  const corps = h('tbody');
  const tetes = colonnes.map((c, i) => h('th' + (c.d ? '.droite' : '') + (c.s ? '.secondaire' : ''), { scope: 'col' },
    triable(c) ? h('button.tri', { type: 'button', onclick: () => { tri.sens = tri.col === i ? -tri.sens : 1; tri.col = i; tris.set(cle, tri); rendre(); } }, c.t) : c.t));
  function rendre() {
    let ordre = lignes;
    if (tri.col >= 0 && colonnes[tri.col]) {
      const c = colonnes[tri.col];
      ordre = lignes.map(l => [valeur(c, l), l]).sort((a, b) => (a[0] < b[0] ? -1 : a[0] > b[0] ? 1 : 0) * tri.sens).map(x => x[1]);
    }
    corps.replaceChildren(...ordre.map(ligne));
    tetes.forEach((th, i) => { if (triable(colonnes[i])) th.setAttribute('aria-sort', i === tri.col ? (tri.sens > 0 ? 'ascending' : 'descending') : 'none'); });
  }
  rendre();
  return h('div.defile', h('table', legende && h('caption', legende), h('thead', h('tr', tetes)), corps));
}

export const etat = (texte, genre) => h('span.etat.' + genre, texte);

/** Onglets. definitions : [titre, () => contenu]. L'onglet choisi est gardé dans memoire.onglet. */
export function onglets(definitions, memoire) {
  const contenu = h('div.contenu-onglet', { role: 'tabpanel' });
  const boutons = definitions.map(([titre], i) => h('button', { type: 'button', role: 'tab', onclick: () => choisir(i) }, titre));
  function choisir(i) {
    memoire.onglet = i;
    boutons.forEach((b, j) => b.setAttribute('aria-selected', String(i === j)));
    contenu.replaceChildren(definitions[i][1]());
  }
  choisir(Math.min(memoire.onglet ?? 0, definitions.length - 1));
  return h('div.onglets', h('div.barre-onglets', { role: 'tablist' }, boutons), contenu);
}

export function choixAnnee(annee, min, max, changer) {
  return h('div.annee',
    bouton('‹', () => changer(annee - 1), { desactive: annee <= min, titre: 'Année précédente' }),
    h('strong', String(annee)),
    bouton('›', () => changer(annee + 1), { desactive: annee >= max, titre: 'Année suivante' }));
}

// ---------- Fenêtres ----------

export function fenetre(titre, contenu, boutons, large) {
  return new Promise(resoudre => {
    const d = h('dialog' + (large ? '.large' : ''), { 'aria-label': titre }, h('h2', titre), contenu, h('div.boutons', boutons(v => { d.close(); resoudre(v); })));
    d.addEventListener('cancel', () => resoudre(false));
    d.addEventListener('close', () => d.remove());
    document.body.append(d);
    d.showModal();
  });
}

const paragraphes = texte => texte.split('\n').filter(Boolean).map(t => h('p', t));

export const informer = (texte, titre = 'Information') =>
  fenetre(titre, paragraphes(texte), fermer => [h('button.principal', { type: 'button', onclick: () => fermer(true) }, 'Fermer')]);

export const confirmer = (titre, texte, oui, genre = 'principal') =>
  fenetre(titre, paragraphes(texte), fermer => [
    h('button', { type: 'button', onclick: () => fermer(false) }, 'Retour'),
    h('button.' + genre, { type: 'button', onclick: () => fermer(true) }, oui)]);

/** Petite lune (mode sombre), dessinée en SVG : le caractère ◐ manque dans certaines polices. */
export function iconeLune() {
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', '0 0 24 24'); svg.setAttribute('width', '18'); svg.setAttribute('height', '18'); svg.setAttribute('aria-hidden', 'true');
  svg.innerHTML = '<path fill="currentColor" d="M20.5 14.6A8.5 8.5 0 0 1 9.4 3.5a8.5 8.5 0 1 0 11.1 11.1Z"/>';
  return svg;
}

/** Fenêtre à plusieurs choix : renvoie la clé du bouton touché, ou false pour « Plus tard ». */
export const choisir = (titre, texte, choix, plusTard = 'Plus tard') =>
  fenetre(titre, paragraphes(texte), fermer => [
    h('button', { type: 'button', onclick: () => fermer(false) }, plusTard),
    ...choix.map(([cle, t], i) => h('button' + (i === 0 ? '.principal' : ''), { type: 'button', onclick: () => fermer(cle) }, t))]);

/** Petite fenêtre avec des champs : renvoie true si la personne valide. */
export const formulaire = (titre, contenu, oui) =>
  fenetre(titre, contenu, fermer => [
    h('button', { type: 'button', onclick: () => fermer(false) }, 'Retour'),
    h('button.principal', { type: 'button', onclick: () => fermer(true) }, oui)]);

let messageCourant;
/** Court message de réussite, en bas de l'écran. */
/**
 * Petit message en bas de l'écran. Avec une action (« Annuler », « Reçu »…), un bouton est ajouté
 * et le message reste 10 secondes : on peut revenir sur ce qu'on vient de faire sans confirmation préalable.
 */
export function annoncer(texte, ...actions) {
  messageCourant?.remove();
  const boutons = actions.filter(Boolean).map(([titre, faire]) => h('button.lien-annonce', { type: 'button', onclick: () => { m.remove(); essayer(faire); } }, titre));
  const m = messageCourant = h('div.annonce' + (boutons.length ? '.avec-action' : ''), { role: 'status' }, h('span', texte), ...boutons);
  document.body.append(m);
  setTimeout(() => m.remove(), boutons.length ? 10000 : 5000);
}

/**
 * Partage un document (rapport, reçu) : sur téléphone et tablette, la feuille de partage s'ouvre (WhatsApp, Messages, courriel…) ;
 * sur ordinateur, le fichier est téléchargé, puis WhatsApp s'ouvre avec le texte, pour joindre le fichier à la main.
 */
export async function partagerDocument(chemin, nom, texte) {
  const avecLangue = `${chemin}${chemin.includes('?') ? '&' : '?'}langue=${langue}`;
  const blob = await (await echanger('documents/' + avecLangue)).blob();
  const fichier = new File([blob], nom, { type: blob.type || 'application/pdf' });
  if (navigator.canShare?.({ files: [fichier] })) {
    try { await navigator.share({ files: [fichier], title: nom, text: texte }); return; }
    catch (e) { if (e?.name === 'AbortError') return; }
  }
  remettre(blob, nom);
  window.open(`https://wa.me/?text=${encodeURIComponent(texte.replace(/\u00A0/g, ' '))}`, '_blank', 'noopener');
  annoncer('Le PDF est téléchargé : joignez-le au message WhatsApp qui vient de s\'ouvrir.');
}

// ---------- Dates et montants ----------

const nombres = new Intl.NumberFormat('fr-CA', { maximumFractionDigits: 2 });
export const nombre = v => nombres.format(v);
export const argent = v => `${nombre(v)}\u00A0${session.parametres.devise}`;

/** Même règle que le serveur : « 50 000 » oui, « 50.000 » non, car on ne sait pas si c'est 50 ou 50 000. */
export function lireMontant(texte) {
  const propre = String(texte).replace(/\s/g, '').replace(',', '.');
  if (!/^\d+(\.\d+)?$/.test(propre)) throw new Erreur('Le montant n\'est pas valide. Exemple : 50 000.');
  if (/\.\d{3,}$/.test(propre)) throw new Erreur('Écrivez les milliers sans point ni virgule. Exemple : 50 000 ou 50000.');
  return Number(propre);
}

// Toutes les dates suivent l'heure de Guinée (UTC), comme le serveur.
export const aujourdhui = () => new Date().toISOString().slice(0, 10);
const enDate = iso => new Date(iso + 'T00:00:00Z');
const format = options => new Intl.DateTimeFormat(locale, { timeZone: 'UTC', ...options });
const longue = format({ weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
export const dateLongue = iso => langue === 'fr' ? longue.format(enDate(iso)).replace(/ 1 /, ' 1er ') : longue.format(enDate(iso));
export const jours = (de, a) => Math.round((enDate(a) - enDate(de)) / 86400000);
const mois = Array.from({ length: 12 }, (_, i) => format({ month: 'long' }).format(new Date(Date.UTC(2020, i, 1))));
export const MOIS = mois.map(m => m[0].toUpperCase() + m.slice(1));
export const MOIS_COURTS = langue === 'fr' ? ['janv.', 'févr.', 'mars', 'avr.', 'mai', 'juin', 'juil.', 'août', 'sept.', 'oct.', 'nov.', 'déc.']
  : ['Jan.', 'Feb.', 'Mar.', 'Apr.', 'May', 'June', 'July', 'Aug.', 'Sept.', 'Oct.', 'Nov.', 'Dec.'];
export const moisAnnee = (annee, m) => `${langue === 'fr' ? mois[m - 1] : MOIS[m - 1]} ${annee}`;
export const annee = iso => Number(iso.slice(0, 4));
export const moisDe = iso => Number(iso.slice(5, 7));
export const heure = texte => texte.replace('T', ' ').slice(0, 16);

export const simplifier = t => t.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase();
export const contient = (texte, recherche) => simplifier(recherche).split(/\s+/).every(mot => simplifier(texte).includes(mot));

// ---------- Messages ----------

// ---------- Pays et indicatifs (même liste que ListePays du serveur) ----------

export const PAYS = [['Guinée', '224'], ['Sénégal', '221'], ['Mali', '223'], ['Côte d\'Ivoire', '225'], ['Sierra Leone', '232'], ['Liberia', '231'],
  ['Guinée-Bissau', '245'], ['Gambie', '220'], ['Mauritanie', '222'], ['Burkina Faso', '226'], ['Niger', '227'], ['Ghana', '233'], ['Nigeria', '234'],
  ['Cameroun', '237'], ['Gabon', '241'], ['Congo', '242'], ['RD Congo', '243'], ['Angola', '244'], ['Maroc', '212'], ['Algérie', '213'], ['Tunisie', '216'],
  ['Égypte', '20'], ['Afrique du Sud', '27'], ['France', '33'], ['Belgique', '32'], ['Suisse', '41'], ['Luxembourg', '352'], ['Allemagne', '49'],
  ['Pays-Bas', '31'], ['Espagne', '34'], ['Portugal', '351'], ['Italie', '39'], ['Royaume-Uni', '44'], ['Irlande', '353'], ['Suède', '46'], ['Norvège', '47'],
  ['Danemark', '45'], ['Russie', '7'], ['Turquie', '90'], ['Canada', '1'], ['États-Unis', '1'], ['Brésil', '55'], ['Arabie saoudite', '966'],
  ['Émirats arabes unis', '971'], ['Qatar', '974'], ['Koweït', '965'], ['Chine', '86'], ['Inde', '91'], ['Malaisie', '60'], ['Japon', '81'], ['Australie', '61']];
const AUTRES_NOMS = { 'guinee conakry': 'Guinée', 'guinea': 'Guinée', 'usa': 'États-Unis', 'etats unis': 'États-Unis', 'united states': 'États-Unis',
  'cote divoire': 'Côte d\'Ivoire', 'rdc': 'RD Congo', 'angleterre': 'Royaume-Uni', 'united kingdom': 'Royaume-Uni', 'germany': 'Allemagne', 'spain': 'Espagne',
  'belgium': 'Belgique', 'switzerland': 'Suisse', 'netherlands': 'Pays-Bas', 'italy': 'Italie', 'morocco': 'Maroc', 'senegal': 'Sénégal' };
/** [nom, indicatif] du pays reconnu, ou undefined. */
export const trouverPays = nom => {
  const p = simplifier(nom ?? '').trim().replace(/\s+/g, ' ');
  return PAYS.find(([n]) => simplifier(n) === p) ?? PAYS.find(([n]) => n === AUTRES_NOMS[p]);
};
export const estGuinee = nom => !String(nom ?? '').trim() || trouverPays(nom)?.[0] === 'Guinée';

/** Numéro international sans « + », ou null (même règle que Texte.NumeroInternational du serveur). */
function numeroInternational(telephone, pays) {
  const c = telephone.replace(/\D/g, ''), brut = telephone.trim();
  if (brut.startsWith('+')) return c.length >= 8 && c.length <= 15 ? c : null;
  if (brut.startsWith('00')) return c.length >= 10 && c.length <= 17 ? c.slice(2) : null;
  if (estGuinee(pays)) return c.length === 9 ? '224' + c : c.length === 12 && c.startsWith('224') ? c : null;
  const indicatif = trouverPays(pays)?.[1];
  if (!indicatif) return null;
  if (indicatif === '1') return c.length === 10 ? '1' + c : c.length === 11 && c[0] === '1' ? c : null;
  if (c.startsWith(indicatif) && c.length - indicatif.length >= 8 && c.length - indicatif.length <= 11) return c;
  const local = c.replace(/^0+/, '');
  return local.length >= 7 && local.length <= 11 && indicatif.length + local.length <= 15 ? indicatif + local : null;
}

/**
 * Relie les champs Pays, Téléphone, Quartier et Commune d'un formulaire : liste des pays, indicatif proposé dans le numéro,
 * et hors de Guinée, « Ville » à la place de « Commune » et quartier facultatif. Les champs sont des éléments <input> et leur <label>.
 */
export function relierPays({ pays, telephone, quartier, commune }) {
  const liste = 'pays-' + Math.random().toString(36).slice(2);
  pays.setAttribute('list', liste);
  pays.after(h('datalist', { id: liste }, PAYS.map(([n, i]) => h('option', { value: n }, `+${i}`))));
  const etiquette = el => el.labels?.[0] ?? el.closest('.champ, label')?.querySelector('label, span');
  const texte = (el, t) => { const l = etiquette(el); if (l) l.textContent = t; };
  const mettreAJour = () => {
    const guinee = estGuinee(pays.value);
    texte(quartier, guinee ? 'Quartier' : 'Quartier (facultatif)');
    texte(commune, guinee ? 'Commune' : 'Ville');
    quartier.required = guinee;
    commune.placeholder = guinee ? 'Ex. : Ratoma' : 'Ex. : Paris, Montréal, Dakar';
    const indicatif = trouverPays(pays.value)?.[1];
    if (indicatif && !guinee) {
      const actuel = telephone.value.trim();
      if (!actuel || /^\+\d{1,3}\s?$/.test(actuel)) telephone.value = `+${indicatif} `;
    }
    telephone.placeholder = guinee ? '+224 6xx xx xx xx' : indicatif ? `+${indicatif} …` : 'Avec l\'indicatif du pays, ex. : +33 6 12 34 56 78';
  };
  pays.addEventListener('change', mettreAJour);
  pays.addEventListener('input', () => { if (trouverPays(pays.value)) mettreAJour(); });
  mettreAJour();
}

/** Heure de la réunion (8 h 30 en Guinée, donc UTC) à l'heure de l'appareil, ou '' si c'est la même heure. */
export function heureLocale(dateIso) {
  const debut = new Date(dateIso + 'T08:30:00Z');
  if (debut.getTimezoneOffset() === 0) return '';
  const heure = new Intl.DateTimeFormat(locale, { hour: 'numeric', minute: '2-digit' }).format(debut);
  const jour = new Intl.DateTimeFormat(locale, { timeZone: 'UTC', day: 'numeric' }).format(debut) !== String(debut.getDate())
    ? ` (${new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long' }).format(debut)})` : '';
  return langue === 'fr' ? `Chez vous : ${heure.replace(':', ' h ')}${jour}` : `Your time: ${heure}${jour}`;
}

/** Ouvre WhatsApp avec un message déjà écrit. La personne le relit et l'envoie elle-même. */
export function whatsapp(telephone, pays, message) {
  const numero = numeroInternational(telephone, pays);
  if (!numero) throw new Erreur('Ajoutez l\'indicatif du pays au numéro de ce membre, par exemple +224 ou +33.');
  window.open(`https://wa.me/${numero}?text=${encodeURIComponent(message.replace(/\u00A0/g, ' '))}`, '_blank', 'noopener');
}

/** Membres qui n'ont pas WhatsApp : leurs rappels partent par SMS. */
export async function sansWhatsapp() {
  const liste = await api.Membre.Lister(false);
  for (const m of liste) languesMembres.set(m.id, m.langue);
  return new Set(liste.filter(m => m.sansWhatsapp).map(m => m.id));
}

/** Langue des messages de chaque membre (remplie par sansWhatsapp()). */
export const languesMembres = new Map();
export const langueDe = id => languesMembres.get(id) ?? 'fr';

/** Bouton de rappel : WhatsApp, ou SMS pour un membre qui n'a pas WhatsApp. */
export const boutonRappel = (membre, sansWa, texte, libelle = 'Rappel') => sansWa.has(membre.id)
  ? bouton(`${libelle} SMS`, () => sms([membre], texte), { titre: `Écrire à ${membre.nomComplet} par SMS` })
  : bouton(`${libelle} WhatsApp`, () => whatsapp(membre.telephone, membre.pays, texte), { titre: `Écrire à ${membre.nomComplet} sur WhatsApp` });

/**
 * SMS à des membres ({ id, nomComplet, telephone, pays }). Avec un service SMS réglé sur le serveur, il les envoie
 * après confirmation ; sinon, l'application Messages de l'appareil s'ouvre avec les numéros et le texte.
 */
export async function sms(membres, texte) {
  texte = texte.replace(/\u00A0/g, ' ').trim();
  const avec = membres.filter(m => numeroInternational(m.telephone, m.pays)), sans = membres.filter(m => !numeroInternational(m.telephone, m.pays));
  if (!avec.length) throw new Erreur(membres.length ? 'Ajoutez l\'indicatif du pays au numéro, par exemple +224 ou +33.' : 'Aucun membre n\'est marqué « N\'a pas WhatsApp » dans sa fiche.');
  const oublies = sans.length ? `\n\nSans numéro complet (pas de SMS) : ${sans.map(m => m.nomComplet).join(', ')}.` : '';
  const { fournisseur } = await demander('api/sms');
  if (fournisseur) {
    if (texte.length > 480) throw new Erreur(`Ce message fait ${texte.length} caractères : un SMS groupé en accepte 480. Raccourcissez-le.`);
    if (!await confirmer('Envoyer par SMS ?', `${avec.length} SMS envoyés par ${fournisseur} à : ${avec.map(m => m.nomComplet).join(', ')}.\n\nMessage :\n${texte}${oublies}`, `Envoyer ${avec.length} SMS`)) return;
    const r = await demander('api/sms', { membres: avec.map(m => m.id), texte });
    if (r.nonEnvoyes.length) informer(`${r.envoyes} SMS envoyés.\nNon envoyés : ${r.nonEnvoyes.join(', ')}. Vérifiez leur numéro, ou écrivez-leur autrement.`, 'SMS');
    else annoncer(`${r.envoyes} SMS envoyé${r.envoyes > 1 ? 's' : ''}.`);
    return;
  }
  const numeros = avec.map(m => '+' + numeroInternational(m.telephone, m.pays));
  const apple = /iPad|iPhone|Macintosh/.test(navigator.userAgent);
  const lien = apple ? `sms:/open?addresses=${numeros.join(',')}&body=${encodeURIComponent(texte)}` : `sms:${numeros.join(',')}?body=${encodeURIComponent(texte)}`;
  await fenetre('Envoyer par SMS', [
    h('p', `Aucun service SMS n'est réglé sur le serveur : l'application Messages de cet appareil va s'ouvrir avec ${avec.length > 1 ? 'les numéros' : 'le numéro'} et le message. Relisez, puis envoyez.`),
    h('p', h('strong', 'Numéros : '), numeros.join(', ')),
    h('textarea', { readonly: true, rows: 6, 'aria-label': 'Message' }, texte),
    oublies && h('p.aide', oublies.trim())
  ], fermer => [
    h('button', { type: 'button', onclick: async () => { try { await navigator.clipboard.writeText(texte); annoncer('Le message est copié.'); } catch { /* copie refusée */ } } }, 'Copier le message'),
    h('a.bouton.principal', { href: lien, onclick: () => setTimeout(() => fermer(true), 300) }, 'Ouvrir Messages')
  ]);
}

// ---------- Photos de profil ----------

/**
 * Réduit une photo choisie sur l'appareil (480 pixels au plus, JPEG) et la renvoie en base64, prête à envoyer.
 * Les photos de téléphone font plusieurs Mo : réduites, elles se chargent vite même avec une connexion faible.
 */
export async function reduirePhoto(fichier, cote = 480) {
  if (!fichier) throw new Erreur('Choisissez une photo.');
  if (!/^image\//.test(fichier.type)) throw new Erreur('Ce fichier n\'est pas une photo.');
  let image;
  try { image = await createImageBitmap(fichier, { imageOrientation: 'from-image' }); } catch { throw new Erreur('Cette photo ne peut pas être lue. Essayez une photo JPEG ou PNG.'); }
  const echelle = Math.min(1, cote / Math.max(image.width, image.height));
  const toile = document.createElement('canvas');
  toile.width = Math.round(image.width * echelle); toile.height = Math.round(image.height * echelle);
  const ctx = toile.getContext('2d');
  ctx.fillStyle = '#fff'; ctx.fillRect(0, 0, toile.width, toile.height);
  ctx.drawImage(image, 0, 0, toile.width, toile.height);
  const blob = await new Promise(ok => toile.toBlob(ok, 'image/jpeg', 0.85));
  const octets = new Uint8Array(await blob.arrayBuffer());
  let binaire = '';
  for (let i = 0; i < octets.length; i += 0x8000) binaire += String.fromCharCode(...octets.subarray(i, i + 0x8000));
  return btoa(binaire);
}

/** Choisir une photo (galerie ou appareil photo) ; renvoie le fichier ou null. */
export const choisirPhoto = () => new Promise(ok => {
  const entree = h('input', { type: 'file', accept: 'image/*', hidden: true });
  entree.addEventListener('change', () => { ok(entree.files[0] ?? null); entree.remove(); });
  document.body.append(entree);
  entree.click();
});

/** Photo d'un membre, ou ses initiales s'il n'en a pas. adresse : chemin de l'image (vide = initiales). */
export function vignette(nomComplet, adresse, taille = '') {
  const initiales = nomComplet.split(/\s+/).filter(Boolean).slice(0, 2).map(x => x[0]).join('').toUpperCase();
  return adresse
    ? h('img.vignette' + (taille ? '.' + taille : ''), { src: adresse, alt: '', loading: 'lazy', decoding: 'async' })
    : h('span.vignette' + (taille ? '.' + taille : ''), { 'aria-hidden': 'true' }, initiales);
}
export const photoMembre = (m, taille) => vignette(m.nomComplet, m.aPhoto ? `photos/membre/${m.id}` : '', taille);

/** Pied de page commun : logo, nom du groupe et année. */
export const piedDePage = nom => h('footer.pied', h('img', { src: 'img/logo.svg', alt: '' }),
  h('p', h('strong', nom), h('span', `Réunion mensuelle depuis 2017. Premier dimanche du mois, de 8 h 30 à 10 h.`)));

// ---------- Animations (jamais si l'appareil demande moins de mouvement) ----------

export const moinsDeMouvement = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

/** Fait monter les chiffres clés de 0 à leur valeur, une seule fois à l'ouverture d'un écran. */
export function animerChiffres(racine) {
  if (moinsDeMouvement()) return;
  for (const el of racine.querySelectorAll('.registre dd:not(.note)')) {
    const texte = el.textContent, m = texte.match(/^(-?[\d\s\u00A0\u202F]+)(.*)$/);
    const fin = m ? Number(m[1].replace(/\D/g, '')) * (m[1].trim().startsWith('-') ? -1 : 1) : NaN;
    if (!Number.isFinite(fin) || Math.abs(fin) < 10) continue;
    const debut = performance.now();
    const pas = t => {
      const p = Math.min(1, (t - debut) / 700), v = Math.round(fin * (1 - (1 - p) ** 3));
      el.textContent = p < 1 ? nombre(v) + texte.slice(m[1].trimEnd().length) : texte;
      if (p < 1) requestAnimationFrame(pas);
    };
    requestAnimationFrame(pas);
  }
}

// ---------- Notifications sur l'appareil ----------

export const notificationsPossibles = () => 'Notification' in window;

/** Alerte système, seulement quand l'application n'est pas à l'écran et que la personne l'a autorisée. */
export async function notifier(titre, texte, toujours = false) {
  // Abonné : le serveur envoie déjà la notification, même application fermée.
  if (push.actif() || !notificationsPossibles() || Notification.permission !== 'granted' || (!document.hidden && !toujours)) return;
  const options = { body: texte, icon: 'img/icone-192.png', badge: 'img/icone-192.png', tag: titre };
  try {
    const enregistrement = await navigator.serviceWorker?.getRegistration();
    if (enregistrement) await enregistrement.showNotification(titre, options);
    else new Notification(titre, options);
  } catch { /* l'appareil refuse : le message reste visible dans l'application */ }
}

/** Notifications envoyées par le serveur (Web Push), qui arrivent même quand l'application est fermée. */
export const push = {
  possible: () => 'serviceWorker' in navigator && 'PushManager' in window && notificationsPossibles(),
  actif: () => { try { return localStorage.getItem('push') === '1'; } catch { return false; } },
  async abonnement() { return (await navigator.serviceWorker.ready).pushManager.getSubscription(); },
  async activer() {
    if (await Notification.requestPermission() !== 'granted')
      throw new Erreur('Les notifications sont refusées. Autorisez-les pour ce site dans les réglages du navigateur, puis réessayez.');
    const { cle } = await demander('api/notifications');
    const cleServeur = Uint8Array.from(atob(cle.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - cle.length % 4) % 4)), c => c.charCodeAt(0));
    const enregistrement = await navigator.serviceWorker.ready;
    let a = await enregistrement.pushManager.getSubscription();
    // Abonnement fait pour un autre serveur (réinstallation) : on le refait.
    const memeCle = a?.options?.applicationServerKey && new Uint8Array(a.options.applicationServerKey).every((o, i) => o === cleServeur[i]);
    if (a && !memeCle) { await a.unsubscribe(); a = null; }
    a ??= await enregistrement.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: cleServeur });
    await this.envoyer(a);
  },
  async envoyer(a) {
    const j = a.toJSON();
    await demander('api/notifications/abonner', { endpoint: j.endpoint, p256dh: j.keys.p256dh, auth: j.keys.auth });
    try { localStorage.setItem('push', '1'); } catch { /* navigation privée */ }
  },
  async desactiver() {
    const a = await this.abonnement();
    if (a) { await demander('api/notifications/desabonner', { endpoint: a.endpoint, p256dh: '', auth: '' }).catch(() => {}); await a.unsubscribe(); }
    try { localStorage.removeItem('push'); } catch { /* rien */ }
  },
  /** Au démarrage : redonne l'abonnement au serveur (utile après une restauration). */
  async rafraichir() {
    if (!this.possible() || !this.actif()) return;
    const a = await this.abonnement();
    if (a) await this.envoyer(a); else localStorage.removeItem('push');
  }
};

// ---------- Lien avec app.js ----------

let rafraichissement = () => {}, relecture = async () => {};
export const definirRafraichissement = f => { rafraichissement = f; };
export const definirRelecture = f => { relecture = f; };
/** Relit l'écran affiché, sans changer la position de défilement. */
export const rafraichir = () => rafraichissement();
export const relireParametres = () => relecture();

/** Vrai si un champ de l'écran contient une saisie qui n'est pas encore enregistrée. */
export const saisieEnCours = () => [...document.querySelectorAll('#page input:not([type=search]):not([type=checkbox]), #page textarea')].some(c => c.value !== c.dataset.initial && c.dataset.initial !== undefined);
document.addEventListener('focusin', e => { if (e.target.matches?.('#page input, #page textarea') && e.target.dataset.initial === undefined) e.target.dataset.initial = e.target.value; });

/** Installation proposée par Chrome et Edge ; Safari passe par son propre menu. */
export const installation = { possible: null, async demander() { await this.possible.prompt(); this.possible = null; } };
window.addEventListener('beforeinstallprompt', e => { e.preventDefault(); installation.possible = e; });
