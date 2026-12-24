// Page personnelle d'un membre : lecture seule, sans compte. Le code secret est après le # de l'adresse.
import * as N from './noyau.js';
const { h, etat, argent } = N;
const page = document.getElementById('page');

// Le lien est gardé sur le téléphone du membre : il sert à l'émargement par code QR et à rouvrir la page.
const CLE = 'lien-membre';
const lienGarde = () => { try { return localStorage.getItem(CLE); } catch { return null; } };
const garder = code => { try { localStorage.setItem(CLE, code); } catch { /* navigation privée */ } };
const oublier = () => { try { localStorage.removeItem(CLE); } catch { /* rien */ } };
let code = '';

const envoyer = (chemin, corps) => fetch(chemin, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(corps) });
const horsLigne = reessayer => page.replaceChildren(h('h1', 'Page non chargée'), h('p', 'Vérifiez votre connexion Internet.'), h('button.principal', { type: 'button', onclick: reessayer }, 'Réessayer'));

async function charger() {
  const ancre = location.hash.slice(1);
  if (ancre.startsWith('e=')) return emarger(ancre.slice(2));
  code = ancre || lienGarde() || '';
  if (!code) return page.replaceChildren(h('h1', 'Ouvrez votre lien personnel'), h('p', 'Utilisez le lien reçu sur WhatsApp ou par SMS. Il ouvre votre page, et ce téléphone s\'en souviendra.'));
  let reponse;
  try {
    reponse = await envoyer('api/espace-membre', { code });
  } catch {
    return horsLigne(charger);
  }
  if (!reponse.ok) {
    if (reponse.status === 404 && code === lienGarde()) oublier();
    return page.replaceChildren(h('h1', 'Ce lien ne fonctionne pas'), h('p', reponse.status === 404
      ? 'Il a été remplacé ou fermé. Demandez un nouveau lien au secrétaire ou au trésorier.' : 'Réessayez dans une minute.'));
  }
  garder(code);
  afficher(await reponse.json());
}

/** Le membre a scanné le code QR affiché dans la salle. */
async function emarger(jeton) {
  // Le code QR ne sert qu'une fois : on le retire de l'adresse.
  history.replaceState(null, '', location.pathname);
  code = lienGarde() ?? '';
  if (!code) return page.replaceChildren(h('header', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' }))), h('h1', 'Émargement'),
    h('p', 'Ce téléphone ne connaît pas encore votre lien personnel. Ouvrez une fois le lien reçu sur WhatsApp, puis scannez à nouveau le code affiché dans la salle.'));
  page.replaceChildren(h('h1', 'Émargement…'));
  let reponse;
  try {
    reponse = await envoyer('api/emargement', { code, jeton });
  } catch {
    return horsLigne(() => { history.replaceState(null, '', `${location.pathname}#e=${jeton}`); charger(); });
  }
  const r = await reponse.json().catch(() => ({ message: 'Réessayez dans une minute.' }));
  page.replaceChildren(h('header', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' }))),
    h('section.situation' + (reponse.ok ? '' : '.mal'), h('strong', reponse.ok ? 'Présence notée' : 'Présence non notée'), h('p', r.message)),
    h('button.principal', { type: 'button', onclick: charger }, 'Voir ma page'));
}

/** Amendes dues et prêt en cours, avec la prochaine échéance. */
function amendesEtPrets(d, mois) {
  const dues = d.amendes.filter(a => a.due), prets = d.prets.filter(p => p.reste > 0);
  if (!dues.length && !prets.length) return '';
  return h('section', h('h2', 'Amendes et prêt'),
    dues.length > 0 && h('ul.releve', dues.map(a => h('li', h('span', a.motif, h('small', `Le ${a.date}`)), h('strong', argent(a.montant))))),
    prets.map(p => {
      const e = p.echeancier.find(x => !x.reglee);
      return h('div.situation', h('strong', `Prêt : reste ${argent(p.reste)} sur ${argent(p.montant)}`),
        e && h('p', `Prochaine échéance : ${mois(e)}, ${argent(e.montant - e.paye)}.`));
    }));
}

/** Statuts, règlement intérieur… ajoutés par le secrétaire. */
function documents(liste) {
  if (!liste.length) return '';
  const ouvrir = async doc => {
    let reponse;
    try { reponse = await envoyer('api/espace-membre/document', { code, id: doc.id }); } catch { return alert('Document non chargé : vérifiez votre connexion Internet.'); }
    if (!reponse.ok) return alert('Ce document n\'est plus disponible.');
    const url = URL.createObjectURL(await reponse.blob());
    const lien = h('a', { href: url, download: `${doc.titre}.${doc.type === 'application/pdf' ? 'pdf' : doc.type === 'image/png' ? 'png' : 'jpg'}` });
    document.body.append(lien); lien.click(); lien.remove();
    setTimeout(() => URL.revokeObjectURL(url), 60000);
  };
  return h('section.documents-membre', h('h2', 'Documents du groupe'),
    h('ul.releve', liste.map(doc => h('li', h('button.lien', { type: 'button', onclick: () => ouvrir(doc) }, doc.titre), h('small', doc.date)))));
}

/** Messages du bureau, affichés en haut de la page. */
function annonces(liste) {
  if (!liste.length) return '';
  return h('section.annonces-membre', h('h2', liste.length > 1 ? 'Annonces' : 'Annonce'),
    liste.map(a => h('article.annonce-membre', h('h3', a.titre), a.texte && a.texte.split('\n').filter(Boolean).map(l => h('p', l)), h('small', `Publiée le ${N.dateLongue(a.date)}`))));
}

/** Collectes ouvertes : ce qui est demandé à chacun et ce que le membre a déjà donné. */
function collectes(liste) {
  if (!liste.length) return '';
  return h('section', h('h2', 'Collectes en cours'), liste.map(k => h('div.situation' + (k.demande && k.donne < k.demande ? '.moyen' : ''),
    h('strong', k.titre), k.motif && h('p', k.motif),
    h('p', k.demande ? `Demandé à chaque membre : ${argent(k.demande)}.` : 'Chacun donne ce qu\'il peut.',
      k.donne ? ` Vous avez donné ${argent(k.donne)}, merci.` : ' Vous n\'avez pas encore donné.', k.echeance ? ` Date limite : ${N.dateLongue(k.echeance)}.` : ''))));
}

/** Le bureau actuel du groupe. */
function bureau(liste) {
  if (!liste.length) return '';
  return h('section', h('h2', 'Le bureau'), h('ul.releve', liste.map(m => h('li', h('span', m.poste), h('strong', m.nom)))));
}

/** Reçu PDF d'un paiement, téléchargé sur le téléphone du membre. */
async function telechargerRecu(v) {
  let reponse;
  try { reponse = await envoyer('api/espace-membre/recu', { code, id: v.id }); } catch { return alert('Reçu non chargé : vérifiez votre connexion Internet.'); }
  if (!reponse.ok) return alert('Ce reçu n\'est plus disponible.');
  const url = URL.createObjectURL(await reponse.blob());
  const lien = h('a', { href: url, download: `recu-${String(v.id).padStart(6, '0')}.pdf` });
  document.body.append(lien); lien.click(); lien.remove();
  setTimeout(() => URL.revokeObjectURL(url), 60000);
}

async function voter(id, choix) {
  let reponse;
  try {
    reponse = await envoyer('api/vote', { code, vote: id, choix });
  } catch {
    return alert('Vote non envoyé : vérifiez votre connexion Internet.');
  }
  const r = await reponse.json().catch(() => ({ message: 'Réessayez dans une minute.' }));
  if (!reponse.ok) alert(r.message);
  await charger();
  const annonce = h('p.annonce', { role: 'status' }, r.message);
  document.body.append(annonce);
  setTimeout(() => annonce.remove(), 4000);
}

function votes(liste) {
  if (!liste.length) return '';
  const choix = [['Pour', 0, 'bien'], ['Contre', 1, 'mal'], ['Abstention', 2, 'moyen']];
  return h('section.votes-membre', h('h2', liste.length > 1 ? 'Votes en cours' : 'Vote en cours'),
    liste.map(v => h('div.vote-membre', h('p', h('strong', v.question), v.question !== v.titrePoint && h('small', v.titrePoint)),
      h('div.choix', { role: 'group', 'aria-label': `Votre vote : ${v.question}` }, choix.map(([t, n, genre]) =>
        h('button.' + genre, { type: 'button', 'aria-pressed': String(v.monChoix === n), onclick: () => voter(v.id, n) }, t))),
      h('p.aide', v.monChoix === null ? 'Vous n\'avez pas encore voté. Votre choix reste secret.' : 'Vous avez voté. Vous pouvez changer d\'avis tant que le vote est ouvert.'))));
}

function releve(titre, lignes, vide) {
  const liste = h('ul.releve', lignes.slice(0, 12));
  return h('section', h('h2', titre), lignes.length ? liste : h('p.vide', vide),
    lignes.length > 12 && h('button', { type: 'button', onclick: e => { liste.replaceChildren(...lignes); e.target.remove(); } }, `Tout voir (${lignes.length})`));
}

function afficher(d) {
  // Première visite sur ce téléphone : la page s'ouvre dans la langue choisie dans la fiche du membre.
  const langueChoisie = (() => { try { return localStorage.getItem('langue'); } catch { return 'fr'; } })();
  if (!langueChoisie && d.langue === 'en' && N.langue !== 'en') return N.changerLangue('en');
  N.session.parametres = { devise: d.devise };
  document.title = `${d.nomComplet}, ${d.nomGroupe}`;
  const dus = d.compte.filter(l => l.reste > 0), reste = dus.reduce((t, l) => t + l.reste, 0);
  const mois = l => `${N.MOIS[l.mois - 1]} ${l.annee}`;
  page.replaceChildren(
    h('header', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' }), h('p.aide', d.nomGroupe)), h('h1', d.nomComplet), h('p.aide', `Identifiant ${d.code}`)),
    annonces(d.annonces),
    votes(d.votes),
    reste ? h('section.situation.mal', h('strong', `Reste à payer : ${argent(reste)}`), h('p', dus.length > 4 ? `Pour ${dus.length} mois.` : `Pour ${dus.map(l => N.moisAnnee(l.annee, l.mois)).join(', ')}.`))
      : h('section.situation', h('strong', 'Vos cotisations sont à jour'), h('p', `Cotisation mensuelle : ${argent(d.cotisationMensuelle)}`)),
    h('section', h('h2', 'Prochaine réunion'), h('p', `${N.dateLongue(d.prochaineReunion)}, de 8 h 30 à 10 h (heure de Guinée).${d.lieu ? ` Lieu : ${d.lieu}.` : ''}`),
      d.ordreDuJour.length > 0 && h('ul.liste', d.ordreDuJour.map(t => h('li', t)))),
    collectes(d.collectes),
    amendesEtPrets(d, mois),
    releve('Mes cotisations', [...d.compte].reverse().map(l => h('li', h('span', mois(l), h('small', `${argent(l.paye)} payés sur ${argent(l.du)}`)),
      etat(l.statut, { 'Payée': 'bien', 'Partielle': 'moyen', 'Non payée': 'mal' }[l.statut] ?? 'neutre'))), 'Aucune cotisation due pour le moment.'),
    releve('Mes versements', d.versements.map(v => h('li', h('span', mois(v), h('small', `Reçu le ${v.date}, ${v.mode}${v.reference ? ` (${v.reference})` : ''}`)),
      h('span.droite', h('strong', argent(v.montant)), h('button.lien', { type: 'button', onclick: () => telechargerRecu(v) }, 'Reçu')))), 'Aucun versement enregistré.'),
    releve('Mes présences', d.presences.map(p => h('li', h('span', N.dateLongue(p.date), p.motif && h('small', p.motif)), [etat('Absent', 'mal'), etat('Présent', 'bien'), etat('Excusé', 'moyen')][p.statut])), 'Aucune réunion terminée depuis votre inscription.'),
    bureau(d.bureau),
    documents(d.documents),
    h('p.aide', 'Une erreur ? Prévenez le secrétaire ou le trésorier. Cette page est personnelle : ne partagez pas son adresse.'),
    h('p.aide', 'Ce téléphone garde votre lien pour l\'émargement par code QR. ', h('button.lien', { type: 'button', onclick: () => {
      oublier(); history.replaceState(null, '', location.pathname); page.replaceChildren(h('h1', 'Lien oublié'), h('p', 'Ce téléphone ne garde plus votre lien.'));
    } }, 'Oublier ce téléphone')));
}

// Français ou anglais, en haut à droite.
const sombre = h('button', { type: 'button', title: 'Mode sombre', 'aria-label': 'Mode sombre', onclick: () => N.changerAffichage('theme', N.estSombre() ? 'clair' : 'sombre') }, N.iconeLune());
const plusGrand = h('button', { type: 'button', title: 'Taille du texte', 'aria-label': 'Taille du texte', onclick: () => N.changerAffichage('taille', N.TAILLES[(N.TAILLES.indexOf(N.affichage.taille) + 1) % N.TAILLES.length]) }, 'A+');
const majReglages = () => sombre.setAttribute('aria-pressed', String(N.estSombre()));
majReglages();
document.addEventListener('affichage', majReglages);
document.body.prepend(h('div.langue-entree.membre-reglages', sombre, plusGrand, h('div.langue', { role: 'group', 'aria-label': 'Langue' }, [['fr', 'Français'], ['en', 'English']].map(([code, nom]) =>
  h('button', { type: 'button', lang: code, title: nom, translate: 'no', 'aria-pressed': String(N.langue === code), onclick: () => { if (N.langue !== code) N.changerLangue(code); } }, code.toUpperCase())))));

window.addEventListener('hashchange', charger);
charger();
document.addEventListener('visibilitychange', () => { if (!document.hidden && code && !location.hash.startsWith('#e=')) charger(); });
