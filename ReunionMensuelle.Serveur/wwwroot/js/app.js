// Démarrage : connexion, menu et passage d'un écran à l'autre.
import * as N from './noyau.js';
import { accueil, journal, administrateurs, parametres } from './general.js';
import { membres, inscription, dossier } from './membres.js';
import { reunions, points, assiduite, chercherPoints } from './reunions.js';
import { cotisations, caisse } from './argent.js';
import { bureau } from './bureau.js';
import { demandes, compterDemandes } from './demandes.js';
import { seance, encaisserRapide } from './seance.js';
import { aideDeLaPage, visiteGuidee } from './aide.js';
import { tableauDeBord } from './tableau.js';
const { h, api, bouton, champ, session, Role } = N;

const MENU = [
  ['accueil', 'Accueil', accueil], ['tableau', 'Tableau de bord', tableauDeBord], ['seance', 'Réunion en cours', seance],
  ['membres', 'Membres', (p, id) => id ? dossier(p, id) : membres(p)], ['demandes', 'Demandes des membres', demandes], ['reunions', 'Réunions', reunions],
  ['points', 'Points et décisions', points], ['cotisations', 'Cotisations', cotisations], ['caisse', 'Caisse', caisse], ['assiduite', 'Assiduité', assiduite],
  ['bureau', 'Annonces et bureau', bureau],
  ['journal', 'Journal', journal], ['administrateurs', 'Administrateurs', administrateurs], ['parametres', 'Paramètres', parametres]
];
/** Le menu en quatre groupes : on trouve plus vite, et un groupe qu'on n'utilise pas reste replié. */
const GROUPES = [
  ['reunion', 'Réunion', ['seance', 'reunions', 'points', 'assiduite']],
  ['argent', 'Argent', ['cotisations', 'caisse']],
  ['membres', 'Membres', ['membres', 'demandes', 'bureau']],
  ['reglages', 'Réglages', ['administrateurs', 'journal', 'parametres']]
];
const racine = document.getElementById('application');
let passage = 0;

N.definirRelecture(async () => {
  session.parametres = await api.Admin.LireParametres();
  document.querySelectorAll('.nom-groupe, .pied strong').forEach(e => { e.textContent = session.parametres.nomGroupe; });
});

async function demarrer() {
  try {
    session.moi = await N.moi();
    await N.relireParametres();
    session.essai = await fetch('api/groupe').then(r => r.json()).then(g => !!g.essai, () => false);
    charpente();
    await afficher();
    ecouter();
    if (!N.push.actif()) N.essayer(rappelReunion); // abonné : le serveur envoie déjà le rappel
    N.push.rafraichir().catch(() => {});
    if (N.saisiesEnAttente().length && !N.reseau.horsLigne) envoyerSaisies();
  } catch (e) {
    if (e instanceof N.SessionFinie) await connexion();
    else racine.replaceChildren(h('main.porte', h('h1', 'Réunion mensuelle'), h('p', e.message), bouton('Réessayer', demarrer, { genre: 'principal' })));
  }
}

// ---------- Connexion ----------

async function connexion(message) {
  session.moi = null;
  flux?.close();
  flux = null;
  passage++;
  document.querySelectorAll('dialog').forEach(d => d.remove());
  const premier = await api.Connexion.PremierLancement();
  const infos = await fetch('api/groupe').then(r => r.json()).catch(() => ({ nomGroupe: 'Réunion mensuelle' }));
  const groupe = infos.nomGroupe;
  const code = champ('Code d\'installation du serveur', {}, { aide: 'Il a été choisi à l\'installation, ou s\'affiche dans la fenêtre du serveur.' });
  const nom = champ('Nom complet', { autocomplete: 'name' });
  const identifiant = champ('Identifiant', { autocomplete: 'username', autocapitalize: 'none', spellcheck: 'false' });
  const p1 = champ(premier ? 'Mot de passe (10 caractères au minimum)' : 'Mot de passe', { type: 'password', autocomplete: premier ? 'new-password' : 'current-password' });
  const p2 = champ('Confirmer le mot de passe', { type: 'password', autocomplete: 'new-password' });
  const codeVerif = champ('Code de l\'application d\'authentification', { inputmode: 'numeric', autocomplete: 'one-time-code', maxlength: 8 },
    { aide: 'Ouvrez l\'application d\'authentification de votre téléphone et écrivez le code à 6 chiffres.' });
  codeVerif.el.hidden = true;
  const erreur = h('p.erreur', { role: 'alert' }, message ?? '');
  const envoyer = h('button.principal', { type: 'submit' }, premier ? 'Créer le compte du président' : 'Se connecter');
  const formulaire = h('form', {
    onsubmit: async e => {
      e.preventDefault();
      envoyer.disabled = true;
      erreur.textContent = '';
      try {
        if (premier) {
          if (p1.valeur !== p2.valeur) throw new N.Erreur('Les deux mots de passe sont différents.');
          await api.Connexion.CreerPremierCompte(code.valeur, identifiant.valeur, nom.valeur, p1.valeur);
        } else if (!codeVerif.el.hidden) await api.Connexion.ConnecterAvecCode(identifiant.valeur, p1.valeur, codeVerif.valeur);
        else await api.Connexion.Connecter(identifiant.valeur, p1.valeur);
        await demarrer();
      } catch (x) {
        erreur.textContent = x.message;
        envoyer.disabled = false;
        if (x.codeRequis) { codeVerif.el.hidden = false; codeVerif.champ.focus(); }
      }
    }
  }, premier && [code.el, nom.el], identifiant.el, p1.el, premier && p2.el, codeVerif.el, erreur, envoyer);
  racine.replaceChildren(h('div.entree', h('div.langue-entree', choixLangue()), h('main.porte', h('img.logo', { src: 'img/logo.svg', alt: '' }), h('h1', groupe),
    infos.essai && h('p.note-essai', h('strong', 'Site d\'essai.'), ' Les membres et les montants sont fictifs : entraînez-vous librement, rien n\'arrive sur le vrai site.'),
    h('p', premier ? (infos.essai ? 'Créez votre compte avec le code d\'installation du serveur (le même que pour le vrai site).' : 'Créez le compte du président pour commencer.') : 'Connectez-vous avec votre compte administrateur.'), formulaire), N.piedDePage(groupe)));
  (premier ? code : identifiant).champ.focus();
}

window.addEventListener('session-finie', e => N.essayer(() => connexion(e.detail)));

// ---------- Menu et écrans ----------

function charpente() {
  const basculer = h('button.ouvrir-menu', { type: 'button', 'aria-expanded': 'false', onclick: () => ouvrir(!document.body.classList.contains('menu-ouvert')) }, 'Menu');
  const ouvrir = oui => { document.body.classList.toggle('menu-ouvert', oui); basculer.setAttribute('aria-expanded', String(oui)); basculer.textContent = oui ? 'Fermer' : 'Menu'; };
  racine.replaceChildren(
    h('a.evitement', { href: '#page', onclick: e => { e.preventDefault(); document.getElementById('page').focus(); } }, 'Aller au contenu'),
    h('header.entete-site',
      h('div.tissu', { 'aria-hidden': 'true' }),
      h('div.barre',
        h('a.marque', { href: '#/accueil', onclick: () => ouvrir(false) }, h('img', { src: 'img/logo-clair.svg', alt: '' }),
          h('span.titres', h('strong.nom-groupe', session.parametres.nomGroupe), h('span', 'Réunion mensuelle depuis 2017'))),
        recherche(), rebours(), horloge(), reglagesAffichage(), choixLangue(), basculer)),
    h('aside',
      h('nav', { 'aria-label': 'Menu principal', onclick: e => { if (e.target.closest('a')) ouvrir(false); } },
        h('a', { href: '#/accueil', 'data-cle': 'accueil' }, 'Accueil'), h('a', { href: '#/tableau', 'data-cle': 'tableau' }, 'Tableau de bord'), GROUPES.map(groupeDuMenu)),
      h('div.compte-menu', h('p', h('strong', session.moi.nomComplet), h('span', N.NOMS_ROLES[session.moi.role])),
        bouton('Se déconnecter', async () => {
          const reste = N.saisiesEnAttente().length;
          if (reste && !await N.confirmer('Des saisies ne sont pas encore envoyées', `${reste} saisie(s) faite(s) sans Internet attendent la connexion. Si vous vous déconnectez maintenant, elles seront perdues.`, 'Se déconnecter quand même', 'danger')) return;
          ouvrir(false); await N.seDeconnecter(); localStorage.removeItem('saisies-hors-ligne'); location.hash = ''; await connexion();
        }))),
    h('div.colonne', session.essai && bandeauEssai(), bandeau, h('main', { id: 'page', tabindex: -1 }), N.piedDePage(session.parametres.nomGroupe)),
    // Sur téléphone : les écrans les plus utilisés en bas, à portée du pouce.
    h('nav.barre-bas', { 'aria-label': 'Raccourcis' },
      [['accueil', 'Accueil', '⌂'], ['seance', 'Réunion', '◎'], ['cotisations', 'Argent', '¤'], ['membres', 'Membres', '☺']].map(([cle, t, icone]) =>
        h('a', { href: '#/' + cle, 'data-cle': cle }, h('span.icone', { 'aria-hidden': 'true' }, icone), h('span', t), h('span.pastille', { hidden: true }))),
      h('button', { type: 'button', onclick: () => ouvrir(!document.body.classList.contains('menu-ouvert')) }, h('span.icone', { 'aria-hidden': 'true' }, '☰'), h('span', 'Menu'))));
  majBandeau();
  // Le menu de côté commence sous l'en-tête, dont la hauteur change avec la largeur de l'écran.
  const entete = racine.querySelector('.entete-site');
  new ResizeObserver(() => document.documentElement.style.setProperty('--haut', `${entete.offsetHeight}px`)).observe(entete);
}

function groupeDuMenu([id, titre, cles]) {
  const liens = cles.filter(c => c !== 'administrateurs' || session.moi.role === Role.President).map(c => MENU.find(m => m[0] === c))
    .map(([cle, t]) => h('a', { href: '#/' + cle, 'data-cle': cle }, h('span', t), h('span.pastille', { hidden: true })));
  let ouvert = true;
  try { ouvert = (localStorage.getItem('menu-' + id) ?? (id === 'reglages' && session.moi.role === Role.Verificateur ? 'non' : 'oui')) === 'oui'; } catch { /* navigation privée */ }
  const liste = h('div.liens-groupe', { id: 'groupe-' + id, hidden: !ouvert }, liens);
  const titreBouton = h('button.titre-groupe', {
    type: 'button', 'aria-expanded': String(ouvert), 'aria-controls': 'groupe-' + id, onclick: () => {
      const oui = liste.hidden;
      liste.hidden = !oui;
      titreBouton.setAttribute('aria-expanded', String(oui));
      try { localStorage.setItem('menu-' + id, oui ? 'oui' : 'non'); } catch { /* navigation privée */ }
    }
  }, h('span', titre), h('span.pastille', { hidden: true }));
  return h('div.groupe-menu', { 'data-groupe': id }, titreBouton, liste);
}

/** Petits chiffres dans le menu : ce qui attend une réponse (demandes des membres, inscriptions à valider). */
let derniersCompteurs = 0;
async function majPastilles() {
  if (!session.moi || Date.now() - derniersCompteurs < 15000) return;
  derniersCompteurs = Date.now();
  try {
    const [d, inscriptions] = await Promise.all([compterDemandes(), N.aRole(Role.Secretaire) ? api.Membre.ListerInscriptions() : []]);
    const parCle = { demandes: (N.aRole(Role.Tresorier) ? d.paiements : 0) + (N.aRole(Role.Secretaire) ? d.absences + d.corrections : 0), membres: inscriptions.length };
    const total = parCle.demandes + parCle.membres;
    document.querySelectorAll('[data-cle] .pastille').forEach(p => {
      const cle = p.parentElement.dataset.cle, n = cle === 'membres' && p.closest('.barre-bas') ? total : parCle[cle] ?? 0;
      p.hidden = !n; p.textContent = String(n);
    });
    const groupe = document.querySelector('[data-groupe="membres"] .titre-groupe .pastille');
    if (groupe) { groupe.hidden = !total; groupe.textContent = String(total); }
  } catch { /* sans réseau : on garde les derniers chiffres */ }
}

// ---------- Sans Internet ----------

const bandeau = h('div.hors-ligne', { role: 'status', hidden: true });

/** Site d'essai : rappel permanent que les données sont fictives, et retour au premier jour. */
function bandeauEssai() {
  return h('div.bandeau-essai', { role: 'note' },
    h('p', h('strong', 'Site d\'essai'), ' — membres et montants fictifs. La réunion a lieu aujourd\'hui : entraînez-vous librement, rien n\'arrive sur le vrai site.'),
    N.aRole(Role.Secretaire) && bouton('Recommencer l\'essai', async () => {
      if (!await N.confirmer('Recommencer l\'essai ?', 'Tout ce qui a été fait sur le site d\'essai est effacé, et les membres d\'exemple reviennent. Les comptes du bureau sont gardés. Le vrai site n\'est pas touché.', 'Recommencer', 'danger')) return;
      await api.Admin.RecommencerEssai();
      N.annoncer('Le site d\'essai est comme au premier jour.');
      N.rafraichir();
    }));
}

function majBandeau() {
  const file = N.saisiesEnAttente().length, { horsLigne, donneesDu } = N.reseau;
  bandeau.hidden = !horsLigne && !file;
  document.body.classList.toggle('sans-reseau', horsLigne);
  if (bandeau.hidden) return;
  const saisies = file ? `${file} saisie${file > 1 ? 's' : ''} en attente d'envoi.` : '';
  const quand = donneesDu ? new Date(donneesDu).toLocaleString(N.locale, { day: 'numeric', month: 'long', hour: 'numeric', minute: '2-digit' }) : null;
  bandeau.replaceChildren(horsLigne
    ? h('p', h('strong', 'Pas d\'Internet. '), quand ? `Données du ${quand}. ` : '', saisies || 'Présences, points débattus et paiements restent possibles : ils seront envoyés au retour de la connexion.')
    : h('p', saisies, ' '), !horsLigne || file ? bouton(horsLigne ? 'Réessayer' : 'Envoyer maintenant', envoyerSaisies) : '');
}
N.reseau.ecouteurs.add(majBandeau);

async function envoyerSaisies() {
  try {
    const avant = N.saisiesEnAttente().length;
    const refusees = await N.synchroniser();
    if (refusees.length) N.informer(`Le serveur a refusé ces saisies faites sans Internet :\n${refusees.join('\n')}`, 'Saisies non enregistrées');
    else if (avant) N.annoncer(`Les ${avant} saisie${avant > 1 ? 's' : ''} faite${avant > 1 ? 's' : ''} sans Internet ${avant > 1 ? 'sont envoyées' : 'est envoyée'}.`);
    if (session.moi) relireDesQuePossible();
  } catch (e) {
    if (e instanceof N.SessionFinie) N.montrerErreur(e); // reconnexion, puis envoi
  }
}

window.addEventListener('online', () => { if (session.moi) envoyerSaisies(); });
// Le navigateur ne voit pas toujours le retour du réseau : on vérifie de temps en temps.
setInterval(() => { if (session.moi && (N.reseau.horsLigne || N.saisiesEnAttente().length)) envoyerSaisies(); }, 30000);

// ---------- Mises à jour en direct ----------

let flux = null, enAttente = false;

/** Écoute les modifications faites sur les autres appareils et relit l'écran. */
function ecouter() {
  flux?.close();
  flux = new EventSource('api/evenements');
  flux.onmessage = e => {
    const m = JSON.parse(e.data);
    if (/^Réunion/.test(m.action)) relireProchaine();
    if (m.auteurId === session.moi?.id) return; // l'écran a déjà été relu après sa propre action
    const texte = `${m.action}${m.detail ? ' : ' + m.detail : ''}`;
    N.annoncer(`${m.auteur}. ${texte}`);
    N.notifier(`${m.auteur}, ${session.parametres.nomGroupe}`, texte);
    if (m.action === 'Paramètres modifiés') N.relireParametres();
    relireDesQuePossible();
  };
  // Erreur durable (session expirée) : on vérifie, ce qui ramène à la connexion si besoin.
  flux.onerror = () => {
    if (flux?.readyState === EventSource.CLOSED) setTimeout(() => N.essayer(async () => { await N.moi(); if (session.moi) ecouter(); }), 5000);
  };
}

/** Ne relit pas pendant une saisie ou une fenêtre ouverte : on réessaie un peu plus tard. */
function relireDesQuePossible() {
  if (enAttente) return;
  enAttente = true;
  const essai = () => {
    if (!session.moi) { enAttente = false; return; }
    if (document.querySelector('dialog') || N.saisieEnCours() || document.activeElement?.matches?.('#page input, #page textarea, #page select')) return setTimeout(essai, 2000);
    enAttente = false;
    afficher({ garder: true });
  };
  setTimeout(essai, 300);
}

/** La veille et le jour de la réunion, un rappel une fois par jour et par appareil. */
async function rappelReunion() {
  const r = await api.Reunion.LireProchaine(), dans = N.jours(N.aujourdhui(), r.date);
  if (dans > 1) return;
  const cle = `rappel-${N.aujourdhui()}`;
  try { if (localStorage.getItem(cle)) return; localStorage.setItem(cle, '1'); } catch { /* navigation privée */ }
  const texte = `Réunion ${dans === 0 ? 'aujourd\'hui' : 'demain'}, ${N.dateLongue(r.date)}, de 8 h 30 à 10 h.${r.lieu ? ' Lieu : ' + r.lieu + '.' : ''}`;
  N.annoncer(texte);
  N.notifier(session.parametres.nomGroupe, texte, true);
}

// ---------- Horloge et langue (en-tête) ----------

let minuterieHorloge = null;

/** Heure de Guinée (celle des réunions), à la seconde ; et l'heure de l'appareil quand elle est différente. */
function horloge() {
  const guinee = h('strong.heure'), ici = h('span.ici');
  const deux = n => String(n).padStart(2, '0');
  const maj = () => {
    const d = new Date();
    guinee.textContent = `${deux(d.getUTCHours())}:${deux(d.getUTCMinutes())}:${deux(d.getUTCSeconds())}`;
    const local = d.getTimezoneOffset() ? `Ici ${deux(d.getHours())}:${deux(d.getMinutes())}` : '';
    if (ici.textContent !== local && !(N.langue === 'en' && ici.textContent === local.replace('Ici', 'Here'))) ici.textContent = local;
  };
  maj();
  clearInterval(minuterieHorloge);
  minuterieHorloge = setInterval(maj, 1000);
  return h('div.horloge', { role: 'timer', 'aria-label': 'Heure de Guinée' }, h('span.etiquette', 'Heure de Guinée'), guinee, ici);
}

// ---------- Compte à rebours jusqu'à la prochaine réunion ----------

let prochaine = null, minuterieRebours = null;
const etiquetteRebours = h('span.rebours', { role: 'status' });

async function relireProchaine() {
  try { prochaine = await api.Reunion.LireProchaine(); } catch { /* sans réseau : on garde la dernière connue */ }
  majRebours();
}

/** « Réunion dans 3 jours », « Réunion demain », « Réunion aujourd'hui à 8 h 30 », puis « Réunion en cours » jusqu'à 10 h (heure de Guinée). */
function majRebours() {
  if (!prochaine) { etiquetteRebours.hidden = true; return; }
  const maintenant = new Date(), jour = maintenant.toISOString().slice(0, 10);
  const minutes = maintenant.getUTCHours() * 60 + maintenant.getUTCMinutes();
  const dans = N.jours(jour, prochaine.date);
  let texte = dans > 1 ? `Réunion dans ${dans} jours` : dans === 1 ? 'Réunion demain' : 'Réunion aujourd\'hui à 8 h 30';
  // Site d'essai : la réunion dure toute la journée.
  const enCours = dans === 0 && (session.essai || (minutes >= 8 * 60 + 30 && minutes < 10 * 60));
  if (enCours) texte = session.essai ? 'Réunion d\'essai en cours' : 'Réunion en cours';
  if (dans < 0 || (dans === 0 && minutes >= 10 * 60 && !session.essai)) { relireProchaine(); return; } // la suivante prend le relais
  etiquetteRebours.hidden = false;
  etiquetteRebours.classList.toggle('en-cours', enCours);
  if (etiquetteRebours.dataset.fr !== texte) { etiquetteRebours.dataset.fr = texte; etiquetteRebours.textContent = texte; }
}

function rebours() {
  relireProchaine();
  clearInterval(minuterieRebours);
  minuterieRebours = setInterval(() => { majRebours(); if (new Date().getUTCMinutes() % 10 === 0 && new Date().getUTCSeconds() === 0) relireProchaine(); }, 1000);
  return etiquetteRebours;
}

// ---------- Mode sombre et taille du texte ----------

const NOMS_TAILLES = { normal: 'normale', grand: 'grande', 'tres-grand': 'très grande' };

function reglagesAffichage() {
  const sombre = h('button', { type: 'button', onclick: () => N.changerAffichage('theme', N.estSombre() ? 'clair' : 'sombre') }, N.iconeLune());
  const taille = h('button', { type: 'button', onclick: () => N.changerAffichage('taille', N.TAILLES[(N.TAILLES.indexOf(N.affichage.taille) + 1) % N.TAILLES.length]) }, 'A+');
  const maj = () => {
    sombre.setAttribute('aria-pressed', String(N.estSombre()));
    sombre.setAttribute('aria-label', 'Mode sombre');
    sombre.title = 'Mode sombre';
    taille.setAttribute('aria-label', `Taille du texte : ${NOMS_TAILLES[N.affichage.taille]}`);
    taille.title = `Taille du texte : ${NOMS_TAILLES[N.affichage.taille]}`;
  };
  maj();
  document.addEventListener('affichage', maj);
  return h('div.reglages-entete', sombre, taille);
}

/** Français ou anglais : la page se recharge dans l'autre langue. */
function choixLangue() {
  const bouton_ = (code, nom) => h('button', { type: 'button', lang: code, 'aria-pressed': String(N.langue === code), title: nom, translate: 'no',
    onclick: () => { if (N.langue !== code) N.changerLangue(code); } }, code.toUpperCase());
  return h('div.langue', { role: 'group', 'aria-label': 'Langue' }, bouton_('fr', 'Français'), bouton_('en', 'English'));
}

// ---------- Recherche dans le menu ----------

function recherche() {
  let membres = null;
  const resultats = h('ul.resultats', { hidden: true });
  const champ = h('input', { type: 'search', placeholder: 'Chercher un membre, un point…', 'aria-label': 'Rechercher partout : membres, points et décisions', autocomplete: 'off' });
  const fermer = () => { resultats.hidden = true; };
  const ouvrir = action => { fermer(); champ.value = ''; document.body.classList.remove('menu-ouvert'); action(); };
  const charger = async () => { membres ??= await api.Membre.Lister(true); };
  champ.addEventListener('focus', () => N.essayer(charger));
  champ.addEventListener('input', () => N.essayer(async () => {
    await charger();
    const t = champ.value.trim();
    if (!t) return fermer();
    const trouves = membres.filter(m => N.contient([m.code, m.nomComplet, m.telephone.replace(/\D/g, '')].join(' '), t)).slice(0, 6);
    resultats.replaceChildren(
      // Chaque membre trouvé propose tout de suite ses actions : encaisser, écrire sur WhatsApp, ouvrir le dossier.
      ...trouves.map(m => h('li.membre-trouve', h('a', { href: `#/membres/${m.id}`, onclick: () => ouvrir(() => {}) }, h('strong', m.nomComplet), h('span', m.code + (m.dateDepart ? ', ancien membre' : ''))),
        h('span.actions-trouve',
          !m.dateDepart && N.aRole(Role.Tresorier) && h('button', { type: 'button', onclick: () => ouvrir(() => N.essayer(() => encaisserRapide(m))) }, 'Encaisser'),
          !m.dateDepart && !m.sansWhatsapp && h('button', { type: 'button', onclick: () => ouvrir(() => N.essayer(() => N.whatsapp(m.telephone, m.pays, `Bonjour ${m.prenom},\n\n`))) }, 'WhatsApp'),
          h('a.petit', { href: `#/membres/${m.id}`, onclick: () => ouvrir(() => {}) }, 'Dossier')))),
      h('li', h('a', { href: '#/points', onclick: e => { e.preventDefault(); ouvrir(() => chercherPoints(t)); } }, h('strong', `Chercher « ${t} »`), h('span', 'dans les points et décisions'))));
    resultats.hidden = false;
  }));
  champ.addEventListener('keydown', e => {
    if (e.key === 'Escape') fermer();
    if (e.key === 'ArrowDown' && !resultats.hidden) { e.preventDefault(); resultats.querySelector('a, button')?.focus(); }
    if (e.key === 'Enter') { e.preventDefault(); resultats.querySelector('a')?.click(); }
  });
  resultats.addEventListener('keydown', e => {
    const liens = [...resultats.querySelectorAll('a, button')], i = liens.indexOf(document.activeElement);
    if (e.key === 'ArrowDown') { e.preventDefault(); liens[Math.min(i + 1, liens.length - 1)]?.focus(); }
    if (e.key === 'ArrowUp') { e.preventDefault(); (i <= 0 ? champ : liens[i - 1]).focus(); }
    if (e.key === 'Escape') { fermer(); champ.focus(); }
  });
  const bloc = h('div.recherche-menu', { role: 'search' }, champ, resultats);
  bloc.addEventListener('focusout', e => { if (!bloc.contains(e.relatedTarget)) setTimeout(fermer, 150); });
  // Une inscription faite ailleurs apparaît à la prochaine recherche.
  window.addEventListener('hashchange', () => { membres = null; });
  return bloc;
}

async function afficher({ garder = false } = {}) {
  if (!session.moi) return;
  const ceci = ++passage;
  const [, cle = '', id] = location.hash.split('/');
  const entree = MENU.find(m => m[0] === cle) ?? (cle === 'inscription' ? ['membres', 'Inscrire un membre', inscription] : MENU[0]);
  const groupeCourant = GROUPES.find(g => g[2].includes(entree[0]))?.[0];
  document.querySelectorAll('aside nav a, nav.barre-bas a').forEach(a => {
    const actif = a.dataset.cle === entree[0] || (a.closest('.barre-bas') && GROUPES.find(g => g[2].includes(a.dataset.cle))?.[0] === groupeCourant && groupeCourant);
    if (actif) a.setAttribute('aria-current', 'page'); else a.removeAttribute('aria-current');
  });
  // Le groupe de la page ouverte se déplie, pour qu'on voie où l'on est.
  const liste = document.getElementById('groupe-' + groupeCourant);
  if (liste?.hidden) { liste.hidden = false; liste.previousElementSibling?.setAttribute('aria-expanded', 'true'); }
  document.title = `${entree[1]}, ${session.parametres.nomGroupe}`;
  const principal = document.getElementById('page');
  principal.setAttribute('aria-busy', 'true');
  const page = h('div.page');
  try {
    await entree[2](page, id ? Number(id) : undefined);
  } catch (e) {
    if (e instanceof N.SessionFinie) { if (ceci === passage) N.montrerErreur(e); return; }
    if (!(e instanceof N.Erreur)) console.error(e);
    page.replaceChildren(h('h1', entree[1]), h('p.erreur', e instanceof N.Erreur ? e.message : 'Cet écran n\'a pas pu s\'afficher.'), bouton('Réessayer', () => afficher()));
  }
  if (ceci !== passage) return; // la personne est déjà passée à un autre écran
  const position = window.scrollY;
  if (!garder) page.classList.add('apparait');
  // Une relecture garde ouverts les volets (« details ») que la personne avait ouverts.
  if (garder) {
    const ouverts = [...principal.querySelectorAll('details')].map(d => d.open), volets = page.querySelectorAll('details');
    if (ouverts.length === volets.length) volets.forEach((d, i) => { d.open = ouverts[i]; });
  }
  // Le bouton « ? » de chaque page ouvre une aide courte sur ce qu'on peut y faire.
  page.querySelector('header.titre, section.prochaine')?.append(aideDeLaPage(entree[0]));
  principal.replaceChildren(page);
  principal.removeAttribute('aria-busy');
  majPastilles();
  if (!garder) visiteGuidee();
  if (!garder) N.animerChiffres(page);
  relireProchaine(); // une réunion a pu être déplacée ou terminée
  window.scrollTo(0, garder ? position : 0);
}

N.definirRafraichissement(() => afficher({ garder: true }));
window.addEventListener('hashchange', () => afficher());
// Un autre administrateur a pu changer les données : on relit en revenant sur l'application, sauf pendant une saisie.
let quitte = 0;
document.addEventListener('visibilitychange', () => {
  if (document.hidden) quitte = Date.now();
  else if (session.moi && Date.now() - quitte > 60000 && !document.querySelector('dialog') && !N.saisieEnCours()) afficher({ garder: true });
});
if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').catch(() => {});
demarrer();
