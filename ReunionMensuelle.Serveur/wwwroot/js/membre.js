// Espace personnel d'un membre. On y entre avec son identifiant et son mot de passe, ou avec le lien secret reçu
// sur WhatsApp (le code est après le # de l'adresse). Un lien « #i=… » ouvre le formulaire d'inscription.
import * as N from './noyau.js';
const { h, etat, argent } = N;
const page = document.getElementById('page');

// Le lien est gardé sur le téléphone du membre : il sert à l'émargement par code QR et à rouvrir la page.
const CLE = 'lien-membre';
const lienGarde = () => { try { return localStorage.getItem(CLE); } catch { return null; } };
const garder = code => { try { localStorage.setItem(CLE, code); } catch { /* navigation privée */ } };
const oublier = () => { try { localStorage.removeItem(CLE); } catch { /* rien */ } };
let code = '';

// Site d'essai : un rappel en haut de la page, pour ne pas confondre avec le vrai site.
fetch('api/groupe').then(r => r.json()).then(g => {
  if (g.essai) document.body.prepend(h('div.bandeau-essai', { role: 'note' }, h('p', h('strong', 'Site d\'essai'), ' — données fictives, rien n\'arrive sur le vrai site.')));
}).catch(() => {});

const envoyer = (chemin, corps) => fetch(chemin, { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(corps) });
const horsLigne = reessayer => page.replaceChildren(h('h1', 'Page non chargée'), h('p', 'Vérifiez votre connexion Internet.'), h('button.principal', { type: 'button', onclick: reessayer }, 'Réessayer'));

async function charger() {
  const ancre = location.hash.slice(1);
  if (ancre.startsWith('e=')) return emarger(ancre.slice(2));
  if (ancre.startsWith('i=')) return inscrire(ancre.slice(2));
  code = ancre || lienGarde() || '';
  if (!code) return connexion();
  let reponse;
  try {
    reponse = await envoyer('api/espace-membre', { code });
  } catch {
    return horsLigne(charger);
  }
  if (!reponse.ok) {
    if (reponse.status === 404 && code === lienGarde()) oublier();
    if (reponse.status === 404 && !ancre) return connexion('Votre session est terminée. Reconnectez-vous.');
    return page.replaceChildren(h('h1', 'Ce lien ne fonctionne pas'), h('p', reponse.status === 404
      ? 'Il a été remplacé ou fermé. Connectez-vous avec votre identifiant et votre mot de passe, ou demandez un nouveau lien au secrétaire.' : 'Réessayez dans une minute.'),
      reponse.status === 404 && h('button.principal', { type: 'button', onclick: () => { history.replaceState(null, '', location.pathname); connexion(); } }, 'Se connecter'));
  }
  garder(code);
  afficher(await reponse.json());
}

const entete = () => h('header', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' })));
const identifiantGarde = () => { try { return localStorage.getItem('identifiant') ?? ''; } catch { return ''; } };
const garderIdentifiant = v => { try { localStorage.setItem('identifiant', v); } catch { /* navigation privée */ } };

/** Champ simple avec son étiquette (la page du membre n'utilise pas les fenêtres de l'administration). */
function entree(etiquette, attributs = {}, aide) {
  const id = 'm-' + Math.random().toString(36).slice(2, 9);
  const el = attributs.choix
    ? h('select', { id, name: attributs.name }, attributs.choix.map(([v, t]) => h('option', { value: v, selected: v === attributs.value }, t)))
    : h('input', { id, ...attributs });
  return { el, bloc: h('div.champ', h('label', { for: id }, etiquette), el, aide && h('p.aide', aide)) };
}

const erreurDe = async reponse => (await reponse.json().catch(() => null))?.message
  ?? (reponse.status === 429 ? 'Trop d\'essais. Attendez une minute avant de recommencer.' : 'Réessayez dans une minute.');

/** Connexion avec l'identifiant (D00042) et le mot de passe. */
function connexion(avis) {
  const identifiant = entree('Identifiant', { name: 'username', autocomplete: 'username', autocapitalize: 'characters', spellcheck: 'false', placeholder: 'Ex. : D00042', value: identifiantGarde(), required: true });
  const motDePasse = entree('Mot de passe', { name: 'password', type: 'password', autocomplete: 'current-password', required: true });
  const message = h('p.mal', { role: 'alert' }, avis ?? '');
  const valider = h('button.principal', { type: 'submit' }, 'Se connecter');
  const formulaire = h('form', { onsubmit: async e => {
    e.preventDefault();
    valider.disabled = true; message.textContent = '';
    try {
      const reponse = await envoyer('api/membre/connexion', { identifiant: identifiant.el.value.trim(), motDePasse: motDePasse.el.value });
      if (!reponse.ok) { message.textContent = await erreurDe(reponse); return; }
      const { jeton } = await reponse.json();
      garderIdentifiant(identifiant.el.value.trim().toUpperCase());
      code = jeton; garder(jeton);
      history.replaceState(null, '', location.pathname);
      await charger();
    } catch {
      message.textContent = 'Pas de connexion Internet. Réessayez.';
    } finally { valider.disabled = false; }
  } }, identifiant.bloc, motDePasse.bloc, message, valider);
  page.replaceChildren(h('div.carte-entree', entete(), h('h1', 'Mon espace membre'),
    h('p', 'Connectez-vous avec votre identifiant (par exemple D00042) et votre mot de passe.'), formulaire,
    h('p.aide', 'Pas encore de mot de passe ? Ouvrez le lien personnel reçu sur WhatsApp ou par SMS : il vous permet de le créer.'),
    h('p.aide', 'Mot de passe oublié ? Demandez-en un nouveau au président.')));
  (identifiant.el.value ? motDePasse.el : identifiant.el).focus();
}

/** Formulaire d'inscription, ouvert depuis le lien d'invitation reçu par téléphone. */
async function inscrire(jeton) {
  page.replaceChildren(h('p', 'Chargement…'));
  let reponse;
  try { reponse = await envoyer('api/invitation', { code: jeton }); } catch { return horsLigne(() => inscrire(jeton)); }
  if (!reponse.ok) return page.replaceChildren(h('div.carte-entree', entete(), h('h1', 'Lien d\'inscription non valable'),
    h('p', reponse.status === 404 ? 'Ce lien a déjà servi, ou il est trop ancien. Demandez un nouveau lien au secrétaire.' : 'Réessayez dans une minute.'),
    h('button', { type: 'button', onclick: () => { history.replaceState(null, '', location.pathname); connexion(); } }, 'Déjà inscrit ? Se connecter')));
  const invitation = await reponse.json();
  // Le nom de famille vient en dernier : « Mamadou Aliou Diallo » → prénom « Mamadou Aliou », nom « Diallo ».
  const mots = (invitation.nom || '').trim().split(/\s+/), nomFamille = mots.length > 1 ? mots.pop() : '', prenom = mots.join(' ');
  const c = {
    prenom: entree('Prénom', { autocomplete: 'given-name', value: invitation.nom ? prenom : '', required: true, maxlength: 80 }),
    nom: entree('Nom', { autocomplete: 'family-name', value: nomFamille, required: true, maxlength: 80 }),
    nomPere: entree('Nom du père', { required: true, maxlength: 120 }, 'Prénom et nom de votre père : il distingue deux membres qui portent le même nom.'),
    pays: entree('Pays où vous vivez', { autocomplete: 'off', value: 'Guinée', required: true }, 'Choisissez dans la liste, ou écrivez votre pays.'),
    telephone: entree('Numéro de téléphone', { type: 'tel', autocomplete: 'tel', value: invitation.telephone, required: true }),
    quartier: entree('Quartier', { required: true }),
    commune: entree('Commune', { required: true }),
    courriel: entree('Courriel (facultatif)', { type: 'email', autocomplete: 'email' }),
    langue: entree('Langue des messages', { choix: [['fr', 'Français'], ['en', 'Anglais']], value: N.langue === 'en' ? 'en' : 'fr' })
  };
  N.relierPays({ pays: c.pays.el, telephone: c.telephone.el, quartier: c.quartier.el, commune: c.commune.el });
  const sansWhatsapp = h('input', { type: 'checkbox' });
  let photo = null;
  const apercu = h('span.apercu-photo', N.vignette('?', '', 'moyenne'));
  const boutonPhoto = h('button', { type: 'button', onclick: async () => {
    const fichier = await N.choisirPhoto();
    if (!fichier) return;
    try {
      photo = await N.reduirePhoto(fichier);
      apercu.replaceChildren(h('img.vignette.moyenne', { src: `data:image/jpeg;base64,${photo}`, alt: '' }));
      boutonPhoto.textContent = 'Changer la photo';
    } catch (e) { message.textContent = e.message; }
  } }, 'Ajouter ma photo');
  const mdp = entree('Mot de passe (8 caractères au minimum)', { type: 'password', autocomplete: 'new-password', minlength: 8, required: true });
  const confirmation = entree('Confirmer le mot de passe', { type: 'password', autocomplete: 'new-password', required: true });
  const message = h('p.mal', { role: 'alert' });
  const valider = h('button.principal', { type: 'submit' }, 'Envoyer mon inscription');
  const formulaire = h('form', { onsubmit: async e => {
    e.preventDefault();
    message.textContent = '';
    if (mdp.el.value !== confirmation.el.value) { message.textContent = 'Les deux mots de passe sont différents.'; return; }
    valider.disabled = true;
    try {
      const v = k => c[k].el.value;
      const r = await envoyer('api/inscription', { jeton, demande: {
        prenom: v('prenom'), nom: v('nom'), nomPere: v('nomPere'), telephone: v('telephone'), courriel: v('courriel'), quartier: v('quartier'),
        commune: v('commune'), pays: v('pays'), langue: v('langue'), sansWhatsapp: sansWhatsapp.checked, motDePasse: mdp.el.value, photo } });
      if (!r.ok) { message.textContent = await erreurDe(r); return; }
      const { code: identifiant } = await r.json();
      garderIdentifiant(identifiant);
      history.replaceState(null, '', location.pathname);
      page.replaceChildren(h('div.carte-entree', entete(), h('h1', 'Inscription envoyée'),
        h('p', 'Votre identifiant :'), h('p.identifiant-donne', { translate: 'no' }, identifiant),
        h('p', 'Notez-le bien : avec votre mot de passe, il vous permet de vous connecter à votre espace depuis n\'importe quel téléphone.'),
        h('section.situation.moyen', h('strong', 'Inscription à valider'), h('p', 'Le secrétaire va vérifier votre inscription. Dès qu\'elle sera acceptée, vous pourrez vous connecter.')),
        h('button.principal', { type: 'button', onclick: () => connexion() }, 'Aller à la connexion')));
    } catch {
      message.textContent = 'Pas de connexion Internet. Réessayez.';
    } finally { valider.disabled = false; }
  } },
    c.prenom.bloc, c.nom.bloc, c.nomPere.bloc, c.telephone.bloc, c.quartier.bloc, c.commune.bloc, c.pays.bloc, c.courriel.bloc, c.langue.bloc,
    h('label.case', sansWhatsapp, 'Je n\'ai pas WhatsApp : m\'écrire par SMS'),
    h('div.champ', h('span.etiquette', 'Photo (facultatif)'), h('div.apercu-photo', apercu, boutonPhoto), h('p.aide', 'Une photo de votre visage aide le bureau à vous reconnaître.')),
    mdp.bloc, confirmation.bloc, message, valider);
  page.replaceChildren(h('div.carte-entree', entete(), h('h1', `S'inscrire à ${invitation.nomGroupe}`),
    h('p', 'Remplissez votre fiche et choisissez votre mot de passe. Votre identifiant vous sera donné tout de suite.'), formulaire));
}

async function seDeconnecter() {
  try { await envoyer('api/membre/deconnexion', { code }); } catch { /* le jeton est oublié quand même */ }
  oublier(); code = '';
  history.replaceState(null, '', location.pathname);
  connexion();
}

/** Créer, choisir ou changer son mot de passe. */
function monCompte(d) {
  const nouveau = entree(d.aCompte && !d.motDePasseProvisoire ? 'Nouveau mot de passe' : 'Mot de passe (8 caractères au minimum)', { type: 'password', autocomplete: 'new-password', minlength: 8, required: true });
  const confirmation = entree('Confirmer le mot de passe', { type: 'password', autocomplete: 'new-password', required: true });
  const actuel = entree('Mot de passe actuel', { type: 'password', autocomplete: 'current-password', required: true });
  const message = h('p', { role: 'status' });
  const demanderActuel = d.aCompte && !d.motDePasseProvisoire;
  const form = h('form', { onsubmit: async e => {
    e.preventDefault();
    if (nouveau.el.value !== confirmation.el.value) { message.className = 'mal'; message.textContent = 'Les deux mots de passe sont différents.'; return; }
    let r;
    try { r = await envoyer('api/membre/mot-de-passe', { code, actuel: demanderActuel ? actuel.el.value : '', nouveau: nouveau.el.value }); } catch { message.className = 'mal'; message.textContent = 'Pas de connexion Internet. Réessayez.'; return; }
    const texte = r.ok ? (await r.json()).message : await erreurDe(r);
    if (!r.ok) { message.className = 'mal'; message.textContent = texte; return; }
    garderIdentifiant(d.code);
    await charger();
    const annonce = h('p.annonce', { role: 'status' }, texte);
    document.body.append(annonce);
    setTimeout(() => annonce.remove(), 6000);
  } }, h('input', { type: 'text', name: 'username', autocomplete: 'username', value: d.code, hidden: true, readonly: true }),
    demanderActuel && actuel.bloc, nouveau.bloc, confirmation.bloc, message,
    h('button.principal', { type: 'submit' }, demanderActuel ? 'Changer mon mot de passe' : 'Enregistrer mon mot de passe'));
  if (!d.aCompte) return h('section.situation.moyen', h('strong', 'Créez votre mot de passe'),
    h('p', `Avec votre identifiant ${d.code} et ce mot de passe, vous pourrez vous connecter à votre espace depuis n'importe quel téléphone.`), form);
  if (d.motDePasseProvisoire) return h('section.situation.moyen', h('strong', 'Choisissez votre propre mot de passe'),
    h('p', 'Vous êtes connecté avec un mot de passe provisoire donné par le président. Remplacez-le par un mot de passe que vous seul connaissez.'), form);
  return h('section', h('h2', 'Mon compte'), h('p', `Identifiant : ${d.code}. Vous vous connectez avec ce numéro et votre mot de passe.`),
    h('details', h('summary', 'Changer mon mot de passe'), form));
}

/** Le membre change sa photo depuis son téléphone. */
async function changerPhoto() {
  const fichier = await N.choisirPhoto();
  if (!fichier) return;
  let r;
  try {
    r = await envoyer('api/membre/photo', { code, image: await N.reduirePhoto(fichier) });
  } catch (e) {
    return alert(e instanceof N.Erreur ? e.message : 'Photo non envoyée : vérifiez votre connexion Internet.');
  }
  if (!r.ok) return alert(await erreurDe(r));
  await charger();
}

/** Le membre a scanné le code QR affiché dans la salle. */
async function emarger(jeton) {
  // Le code QR ne sert qu'une fois : on le retire de l'adresse.
  history.replaceState(null, '', location.pathname);
  code = lienGarde() ?? '';
  if (!code) return page.replaceChildren(h('header', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' }))), h('h1', 'Émargement'),
    h('p', 'Ce téléphone ne vous connaît pas encore. Connectez-vous à votre espace (identifiant et mot de passe) ou ouvrez une fois votre lien personnel, puis scannez à nouveau le code affiché dans la salle.'),
    h('button.principal', { type: 'button', onclick: () => connexion() }, 'Se connecter'));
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
  const dues = d.amendes.filter(a => a.due), reglees = d.amendes.filter(a => !a.annulee && a.payeeLe), prets = d.prets.filter(p => p.reste > 0);
  if (!dues.length && !reglees.length && !prets.length) return '';
  const total = dues.reduce((t, a) => t + a.montant, 0);
  return h('section.amendes-membre', h('h2', dues.length ? 'Amendes à régler' : prets.length ? 'Amendes et prêt' : 'Amendes'),
    dues.length > 0 && h('div.situation.mal', h('strong', `Total à régler : ${argent(total)}`),
      h('p', 'À payer au trésorier, en espèces ou par Orange Money', d.numeroPaiement ? [' au ', h('strong.numero', { translate: 'no' }, d.numeroPaiement)] : '', '. Il la marque payée ; elle disparaît alors de cette liste.')),
    dues.length > 0 && h('ul.releve', dues.map(a => h('li', h('span', a.motif, h('small', `Le ${N.dateLongue(a.date)}`)), h('strong', argent(a.montant))))),
    reglees.length > 0 && h('details', h('summary', `Amendes réglées (${reglees.length})`),
      h('ul.releve', reglees.map(a => h('li', h('span', a.motif, h('small', `Réglée le ${N.dateLongue(a.payeeLe)}`)), h('span', argent(a.montant)))))),
    prets.map(p => {
      const e = p.echeancier.find(x => !x.reglee);
      return h('div.situation', h('strong', `Prêt : reste ${argent(p.reste)} sur ${argent(p.montant)}`),
        e && h('p', `Prochaine échéance : ${mois(e)}, ${argent(e.montant - e.paye)}.`));
    }));
}

/** Carte de l'accueil : les amendes à régler, pour que le membre les voie tout de suite. */
function carteAmendes(d) {
  const dues = (d.amendes ?? []).filter(a => a.due);
  if (!dues.length) return '';
  return h('section.carte.mal', h('p.etiquette-carte', 'Mes amendes'), h('p.chiffre', argent(dues.reduce((t, a) => t + a.montant, 0))),
    h('p', dues.length > 1 ? `${dues.length} amendes à régler` : `Amende à régler : ${dues[0].motif}`),
    h('p.aide', 'À payer au trésorier.'),
    h('button', { type: 'button', onclick: () => changerOnglet('cotisations') }, 'Voir le détail'));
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

// ---------- Espace en onglets (version 6.2) ----------

/** Icônes de la barre d'onglets (dessins fixes, écrits ici). */
const ICONES = {
  accueil: '<path d="M3 10.5 12 3l9 7.5V20a1 1 0 0 1-1 1h-5v-6H9v6H4a1 1 0 0 1-1-1z"/>',
  cotisations: '<rect x="2.5" y="5" width="19" height="14" rx="2"/><path d="M2.5 10h19M6.5 15h4"/>',
  reunions: '<rect x="3" y="4.5" width="18" height="16" rx="2"/><path d="M3 9.5h18M8 2.5v4M16 2.5v4"/>',
  documents: '<path d="M6 2.5h8l5 5V21a.5.5 0 0 1-.5.5h-12A.5.5 0 0 1 6 21z"/><path d="M14 2.5V8h5M9 13h7M9 17h7"/>',
  profil: '<circle cx="12" cy="8" r="4"/><path d="M4 21c1-4 4.5-6 8-6s7 2 8 6"/>'
};
const icone = nom => { const s = h('span.icone', { 'aria-hidden': 'true' }); s.innerHTML = `<svg viewBox="0 0 24 24" width="24" height="24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round">${ICONES[nom]}</svg>`; return s; };
const ONGLETS = [['accueil', 'Accueil'], ['cotisations', 'Cotisations'], ['reunions', 'Réunions'], ['documents', 'Documents'], ['profil', 'Profil']];
let onglet = (() => { try { return sessionStorage.getItem('onglet') || 'accueil'; } catch { return 'accueil'; } })();
let donnees = null;
let barre = null, contenu = null;

const annonce = (texte, duree = 5000) => { const a = h('p.annonce', { role: 'status' }, texte); document.body.append(a); setTimeout(() => a.remove(), duree); };

/** Envoie une demande au serveur ; erreur lisible si elle est refusée. */
async function poster(chemin, corps) {
  let reponse;
  try { reponse = await envoyer(chemin, { code, ...corps }); } catch { throw new N.Erreur('Pas de connexion Internet. Réessayez.'); }
  if (!reponse.ok) throw new N.Erreur(await erreurDe(reponse));
  return reponse;
}

/** Bouton qui fait une action, puis recharge l'espace ; l'erreur s'affiche sous le bouton. */
function action(texte, faire, genre = '') {
  const message = h('span.mal', { role: 'alert' });
  const b = h('button' + (genre ? '.' + genre : ''), { type: 'button', onclick: async () => {
    b.disabled = true; message.textContent = '';
    try { const m = await faire(); await charger(); if (m) annonce(m); }
    catch (e) { message.textContent = e.message; }
    finally { b.disabled = false; }
  } }, texte);
  return h('span.action', b, message);
}

/** Petit formulaire : champs, bouton d'envoi, message d'erreur. */
function formulaireMembre(champs, texteBouton, envoyerFormulaire) {
  const message = h('p.mal', { role: 'alert' });
  const bouton = h('button.principal', { type: 'submit' }, texteBouton);
  return h('form.formulaire-membre', { onsubmit: async e => {
    e.preventDefault();
    bouton.disabled = true; message.textContent = '';
    try { const m = await envoyerFormulaire(); await charger(); if (m) annonce(m); }
    catch (err) { message.textContent = err.message; }
    finally { bouton.disabled = false; }
  } }, champs, message, bouton);
}

async function telecharger(chemin, corps, nom) {
  const reponse = await poster(chemin, corps);
  N.remettre(await reponse.blob(), nom);
}

const statutDemande = (statut, motif) => [etat('En attente', 'moyen'), etat('Acceptée', 'bien'), etat('Refusée', 'mal')][statut] ?? '';

function afficher(d) {
  // Première visite sur ce téléphone : la page s'ouvre dans la langue choisie dans la fiche du membre.
  const langueChoisie = (() => { try { return localStorage.getItem('langue'); } catch { return 'fr'; } })();
  if (!langueChoisie && d.langue === 'en' && N.langue !== 'en') return N.changerLangue('en');
  N.session.parametres = { devise: d.devise };
  document.title = `${d.nomComplet}, ${d.nomGroupe}`;
  donnees = d;
  if (!ONGLETS.some(([id]) => id === onglet)) onglet = 'accueil';
  if (!history.state?.onglet) history.replaceState({ onglet }, '', location.href);
  barre = h('nav.barre-onglets', { 'aria-label': 'Sections de mon espace' }, ONGLETS.map(([id, nom]) =>
    h('button', { type: 'button', 'data-onglet': id, 'aria-current': id === onglet ? 'page' : 'false', onclick: () => changerOnglet(id) }, icone(id), h('span', nom))));
  contenu = h('div.contenu-onglet', { tabindex: '-1' });
  page.classList.add('avec-onglets');
  page.replaceChildren(
    h('header.entete-membre', h('div.marque', h('img', { src: 'img/logo.svg', alt: '' }), h('p.aide', d.nomGroupe)),
      h('button.qui-suis-je', { type: 'button', onclick: () => changerOnglet('profil'), 'aria-label': 'Mon profil' },
        N.vignette(d.nomComplet, d.photo), h('span', h('strong', d.nomComplet), h('small', d.code)))),
    barre, contenu);
  rendreOnglet();
}

function changerOnglet(id, historique = true) {
  onglet = id;
  try { sessionStorage.setItem('onglet', id); } catch { /* navigation privée */ }
  if (historique) history.pushState({ onglet: id }, '', location.href);
  barre?.querySelectorAll('button').forEach(b => b.setAttribute('aria-current', b.dataset.onglet === id ? 'page' : 'false'));
  rendreOnglet();
  window.scrollTo(0, 0);
  contenu?.focus({ preventScroll: true });
}
window.addEventListener('popstate', e => { if (donnees && e.state?.onglet) changerOnglet(e.state.onglet, false); });

function rendreOnglet() {
  const d = donnees;
  const vue = { accueil, cotisations, reunions, documentsOnglet, profil }[onglet === 'documents' ? 'documentsOnglet' : onglet] ?? accueil;
  contenu.replaceChildren(...vue(d).flat().filter(x => x !== '' && x !== false && x != null));
}

const moisDe = l => `${N.MOIS[l.mois - 1]} ${l.annee}`;
const moisIso = iso => { const [a, m] = iso.split('-').map(Number); return N.moisAnnee(a, m); };
const periode = (de, a) => de === a ? moisIso(de) : `${moisIso(de)} à ${moisIso(a)}`;
const resteDu = d => d.compte.filter(l => l.reste > 0);
const reunionDe = (d, l) => d.datesReunions?.[`${l.annee}-${String(l.mois).padStart(2, '0')}`];

// ---------- Accueil ----------

function joursAvant(date) {
  const jours = Math.round((new Date(date + 'T08:30:00Z') - Date.now()) / 86400000);
  return jours <= 0 ? 'Aujourd\'hui' : jours === 1 ? 'Demain' : `Dans ${jours} jours`;
}

function accueil(d) {
  const dus = resteDu(d), reste = dus.reduce((t, l) => t + l.reste, 0);
  const prochaine = d.reunionsAVenir?.[0];
  const enAttente = [
    ...(d.paiementsDeclares ?? []).filter(x => x.statut === 0).map(x => `Paiement de ${argent(x.montant)} (${x.operateur === 'Comptant' ? 'en espèces' : x.operateur}) : en attente de confirmation`),
    ...(d.reunionsAVenir ?? []).filter(r => r.monAbsence?.statut === 0).map(r => `Absence du ${N.dateLongue(r.date)} : en attente de réponse`),
    ...(d.correction?.statut === 0 ? ['Correction de vos coordonnées : en attente'] : [])
  ];
  return [
    h('h1.titre-onglet', `Bonjour ${d.nomComplet.split(' ')[0]}`),
    !d.aCompte || d.motDePasseProvisoire ? monCompte(d) : '',
    dernierPaiement(d),
    h('div.cartes-accueil',
      reste
        ? h('section.carte.mal', h('p.etiquette-carte', 'Mes cotisations'), h('p.chiffre', argent(reste)),
          h('p', dus.length > 3 ? `En retard de ${dus.length} mois` : `À payer : ${dus.map(moisDe).join(', ')}`),
          h('button.principal', { type: 'button', onclick: () => changerOnglet('cotisations') }, 'Payer ma cotisation'))
        : h('section.carte.bien', h('p.etiquette-carte', 'Mes cotisations'), h('p.chiffre', 'À jour'),
          d.payeJusquA ? h('p', h('strong', `Payé d'avance jusqu'à la réunion du ${N.dateLongue(d.payeJusquA)}`)) : '',
          h('p', `Cotisation mensuelle : ${argent(d.cotisationMensuelle)}`),
          h('button', { type: 'button', onclick: () => changerOnglet('cotisations') }, 'Voir mes cotisations')),
      carteAmendes(d),
      h('section.carte', h('p.etiquette-carte', 'Prochaine réunion'), h('p.chiffre', joursAvant(d.prochaineReunion)),
        h('p', `${N.dateLongue(d.prochaineReunion)}, de 8 h 30 à 10 h (heure de Guinée)`), N.heureLocale(d.prochaineReunion) && h('p.aide', N.heureLocale(d.prochaineReunion)),
        d.lieu && h('p', `Lieu : ${d.lieu}`),
        prochaine?.monAbsence ? h('p', 'Mon absence : ', statutDemande(prochaine.monAbsence.statut))
          : h('button', { type: 'button', onclick: () => changerOnglet('reunions') }, 'Je ne pourrai pas venir'))),
    votes(d.votes),
    enAttente.length > 0 && h('section', h('h2', 'Mes demandes en cours'), h('ul.liste', enAttente.map(t => h('li', t)))),
    annonces(d.annonces),
    collectes(d.collectes),
    installer(true)
  ];
}

/** Le dernier paiement reçu (30 derniers jours), avec son reçu : le membre n'a plus à le demander au trésorier. */
function dernierPaiement(d) {
  const tous = d.versements ?? [];
  const v = [...tous].sort((a, b) => b.date.localeCompare(a.date) || b.id - a.id)[0];
  if (!v || (Date.now() - new Date(v.date + 'T12:00:00Z')) / 86400000 > 30) return '';
  const lot = tous.filter(x => x.date === v.date && x.mode === v.mode && (x.reference ?? '') === (v.reference ?? ''));
  return h('section.paiement-recu', h('p', h('strong', 'Paiement reçu'), ` le ${N.dateLongue(v.date)} : ${argent(lot.reduce((t, x) => t + x.montant, 0))}`,
    lot.length > 1 ? ` pour ${lot.length} mois` : ` pour ${moisDe(v).toLowerCase()}`, '. Merci !'),
    h('button', { type: 'button', onclick: () => telechargerRecu(v) }, 'Télécharger le reçu'));
}

// ---------- Cotisations ----------

function cotisations(d) {
  const dus = resteDu(d), reste = dus.reduce((t, l) => t + l.reste, 0);
  return [
    h('h1.titre-onglet', 'Mes cotisations'),
    reste ? h('section.situation.mal', h('strong', `Reste à payer : ${argent(reste)}`), h('p', dus.length > 4 ? `Pour ${dus.length} mois.` : `Pour ${dus.map(moisDe).join(', ')}.`))
      : h('section.situation', h('strong', 'Vos cotisations sont à jour'),
        d.payeJusquA && h('p', `Payé d'avance jusqu'à la réunion du ${N.dateLongue(d.payeJusquA)}.`),
        h('p', `Cotisation mensuelle : ${argent(d.cotisationMensuelle)}`)),
    amendesEtPrets(d, moisDe),
    d.cotisationMensuelle > 0 ? payer(d) : '',
    paiementsDeclares(d.paiementsDeclares ?? []),
    releve('Mois de cotisation', [...d.compte].reverse().map(l => h('li', h('span', moisDe(l), h('small', `${argent(l.paye)} payés sur ${argent(l.du)}${reunionDe(d, l) ? `, réunion du ${N.dateLongue(reunionDe(d, l))}` : ''}`)),
      etat(l.statut, { 'Payée': 'bien', 'Partielle': 'moyen', 'Non payée': 'mal' }[l.statut] ?? 'neutre'))), 'Aucune cotisation due pour le moment.'),
    releve('Mes versements', d.versements.map(v => h('li', h('span', moisDe(v), h('small', `Reçu le ${v.date}, ${v.mode}${v.reference ? ` (${v.reference})` : ''}`)),
      h('span.droite', h('strong', argent(v.montant)), h('button.lien', { type: 'button', onclick: () => telechargerRecu(v) }, 'Reçu')))), 'Aucun versement enregistré.'),
    releveAnnuel(d)
  ];
}

/** Déclarer un paiement (Orange Money, Mobile Money ou espèces) : le trésorier n'a plus qu'à le confirmer. */
function payer(d) {
  const nombre = entree('Nombre de mois', { choix: [...Array.from({ length: 12 }, (_, i) => [String(i + 1), i === 0 ? '1 mois' : `${i + 1} mois`]), ['18', '18 mois'], ['24', '24 mois']], value: String(Math.max(1, Math.min(12, resteDu(d).length || 1))) });
  const operateur = entree('Comment avez-vous payé ?', { choix: [['Orange Money', 'Orange Money'], ['Mobile Money', 'Mobile Money'], ['Comptant', 'En espèces (comptant)']], value: 'Orange Money' });
  const reference = entree('Référence de la transaction', { autocomplete: 'off', spellcheck: 'false', autocapitalize: 'characters', maxlength: 60, required: true },
    'Elle est dans le SMS de confirmation reçu après le paiement.');
  const remisA = entree('Remis à (facultatif)', { autocomplete: 'off', maxlength: 60, placeholder: 'Le trésorier, ou un autre membre du bureau' },
    'La personne du bureau à qui vous avez donné l\'argent.');
  const date = entree('Date du paiement', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui(), required: true });
  const apercu = h('p.apercu-paiement', { 'aria-live': 'polite' });
  const etapes = h('ol.etapes');
  const especes = () => operateur.el.value === 'Comptant';
  const adapter = () => {
    reference.bloc.hidden = especes(); reference.el.required = !especes();
    remisA.bloc.hidden = !especes();
    etapes.replaceChildren(...(especes()
      ? [h('li', 'Remettez l\'argent au trésorier (ou à un membre du bureau), à la réunion ou en main propre.'),
        h('li', 'Déclarez-le ici : le trésorier le confirme quand il l\'a bien reçu.'),
        h('li', 'Votre reçu apparaît ensuite dans « Mes versements ».')]
      : [h('li', d.numeroPaiement ? ['Envoyez le montant au ', h('strong.numero', { translate: 'no' }, d.numeroPaiement), '.'] : 'Envoyez le montant au trésorier (demandez-lui son numéro).'),
        h('li', 'Écrivez ici la référence reçue par SMS.'),
        h('li', 'Le trésorier vérifie le paiement ; votre reçu apparaît ensuite dans « Mes versements ».')]));
  };
  const calculer = async () => {
    try {
      const r = await (await poster('api/espace-membre/paiement/calcul', { nombreMois: Number(nombre.el.value) })).json();
      apercu.replaceChildren(h('strong', argent(r.montant)), ` pour ${periode(r.premier, r.dernier)}`,
        r.reunionPremier && r.reunionPremier !== r.reunionDernier ? h('small', `Réunions du ${N.dateLongue(r.reunionPremier)} au ${N.dateLongue(r.reunionDernier)}.`)
          : r.reunionPremier ? h('small', `Réunion du ${N.dateLongue(r.reunionPremier)}.`) : '');
    } catch (e) { apercu.textContent = e.message; }
  };
  nombre.el.addEventListener('change', calculer);
  operateur.el.addEventListener('change', adapter);
  adapter();
  calculer();
  return h('section.payer', h('h2', 'Payer ma cotisation'), h('p.aide', 'Par Orange Money, Mobile Money ou en espèces.'), etapes,
    formulaireMembre([nombre.bloc, apercu, operateur.bloc, reference.bloc, remisA.bloc, date.bloc], 'Déclarer mon paiement', async () => {
      const r = await (await poster('api/espace-membre/paiement', { nombreMois: Number(nombre.el.value), operateur: operateur.el.value,
        reference: especes() ? remisA.el.value : reference.el.value, date: date.el.value })).json();
      return r.message;
    }));
}

/** « Orange Money PP12.34 », ou « En espèces, remis à … ». */
const moyen = x => x.operateur === 'Comptant' ? (x.reference ? `En espèces, remis à ${x.reference}` : 'En espèces') : `${x.operateur} ${x.reference}`;

function paiementsDeclares(liste) {
  if (!liste.length) return '';
  return h('section', h('h2', 'Mes paiements déclarés'), h('ul.releve', liste.map(x => h('li',
    h('span', `${argent(x.montant)} pour ${periode(x.premierMois, x.dernierMois)}`, h('small', `${moyen(x)}, le ${N.dateLongue(x.date)}`), x.statut === 2 && x.motif && h('small.mal', x.motif)),
    h('span.droite', statutDemande(x.statut), x.statut === 0 && action('Retirer', async () => { await poster('api/espace-membre/paiement/annuler', { id: x.id }); return 'Votre déclaration est retirée.'; }, 'lien'))))));
}

function releveAnnuel(d) {
  const premiere = Number((d.dateInscription ?? '2017').slice(0, 4)), actuelle = Number(N.aujourdhui().slice(0, 4));
  const annees = Array.from({ length: actuelle - Math.max(premiere, 2017) + 1 }, (_, i) => String(actuelle - i));
  const annee = entree('Année', { choix: annees.map(a => [a, a]), value: annees[0] });
  const message = h('span.mal', { role: 'alert' });
  return h('section', h('h2', 'Relevé annuel'), h('p', 'Le relevé de vos cotisations et de vos versements d\'une année, en PDF. Il sert d\'attestation de paiement.'),
    h('div.ligne-releve', annee.bloc, h('button', { type: 'button', onclick: async () => {
      message.textContent = '';
      try { await telecharger('api/espace-membre/releve', { id: Number(annee.el.value) }, `releve-cotisations-${annee.el.value}.pdf`); } catch (e) { message.textContent = e.message; }
    } }, 'Télécharger le relevé')), message);
}

// ---------- Réunions ----------

function reunions(d) {
  return [
    h('h1.titre-onglet', 'Réunions'),
    h('section', h('h2', 'Prochaine réunion'), h('p', `${N.dateLongue(d.prochaineReunion)}, de 8 h 30 à 10 h (heure de Guinée).${d.lieu ? ` Lieu : ${d.lieu}.` : ''}`),
      N.heureLocale(d.prochaineReunion) && h('p.aide', N.heureLocale(d.prochaineReunion)),
      d.ordreDuJour.length > 0 && [h('h3', 'Ordre du jour'), h('ul.liste', d.ordreDuJour.map(t => h('li', t)))],
      h('button', { type: 'button', onclick: ajouterAgenda }, 'Ajouter les réunions à mon agenda'),
      h('p.aide', 'Les réunions de l\'année entrent dans le calendrier de votre téléphone, avec un rappel la veille.')),
    reunionsAVenir(d.reunionsAVenir ?? []),
    reunionsPassees(d.reunionsPassees ?? []),
    releve('Mes présences', d.presences.map(p => h('li', h('span', N.dateLongue(p.date), p.motif && h('small', p.motif)), [etat('Absent', 'mal'), etat('Présent', 'bien'), etat('Excusé', 'moyen')][p.statut])), 'Aucune réunion terminée depuis votre inscription.')
  ];
}

async function ajouterAgenda() {
  try { await telecharger('api/espace-membre/agenda', {}, 'reunions.ics'); annonce('Ouvrez le fichier téléchargé pour ajouter les réunions à votre agenda.'); }
  catch (e) { alert(e.message); }
}

/** Prévenir d'une absence : le secrétaire l'accepte (absence excusée) ou non. */
function reunionsAVenir(liste) {
  if (!liste.length) return '';
  return h('section', h('h2', 'Prévenir d\'une absence'), h('p.aide', 'Vous ne pourrez pas venir ? Prévenez le secrétaire à l\'avance : votre absence sera excusée s\'il l\'accepte.'),
    h('ul.reunions-a-venir', liste.map(r => {
      const a = r.monAbsence;
      const zone = h('div');
      const ouvrir = () => {
        const motif = entree('Raison de votre absence', { maxlength: 200, required: true, placeholder: 'Voyage, maladie, travail…', value: a?.statut === 2 ? '' : a?.motif ?? '' });
        zone.replaceChildren(formulaireMembre([motif.bloc], 'Prévenir le secrétaire', async () =>
          (await (await poster('api/espace-membre/absence', { reunionId: r.id, motif: motif.el.value })).json()).message));
        motif.el.focus();
      };
      return h('li', h('div.qui-reunion', h('strong', N.dateLongue(r.date)), r.lieu && h('small', `Lieu : ${r.lieu}`),
        a && h('small', `Raison donnée : ${a.motif}`), a?.statut === 2 && a.reponse && h('small.mal', `Réponse : ${a.reponse}`)),
        h('div.droite', a ? statutDemande(a.statut) : '',
          !a || a.statut === 2 ? h('button', { type: 'button', onclick: ouvrir }, 'Je ne pourrai pas venir') : '',
          a?.statut === 0 ? action('Retirer', async () => { await poster('api/espace-membre/absence/annuler', { reunionId: r.id, motif: '' }); return 'Votre annonce d\'absence est retirée.'; }, 'lien') : ''),
        zone);
    })));
}

function reunionsPassees(liste) {
  if (!liste.length) return '';
  return h('section', h('h2', 'Réunions passées et décisions'), liste.map(r => h('details.reunion-passee',
    h('summary', h('strong', N.dateLongue(r.date)), h('small', r.decisions.length ? (r.decisions.length > 1 ? `${r.decisions.length} décisions` : '1 décision') : 'Aucune décision')),
    r.lieu && h('p.aide', `Lieu : ${r.lieu}`),
    r.decisions.length > 0 && h('ul.decisions', r.decisions.map(x => h('li', h('strong', x.point), h('p', x.decision),
      h('small', [x.responsable && `Responsable : ${x.responsable}`, x.echeance && `Échéance : ${N.dateLongue(x.echeance)}`].filter(Boolean).join('. ')), x.fait ? etat('Fait', 'bien') : ''))),
    h('button', { type: 'button', onclick: async e => { try { await telecharger('api/espace-membre/pv', { id: r.id }, `proces-verbal-${r.date}.pdf`); } catch (err) { alert(err.message); } } }, 'Procès-verbal (PDF)'))));
}

// ---------- Documents ----------

function documentsOnglet(d) {
  return [
    h('h1.titre-onglet', 'Documents'),
    documents(d.documents),
    releveAnnuel(d),
    (d.reunionsPassees ?? []).length > 0 && h('section', h('h2', 'Procès-verbaux'), h('ul.releve', d.reunionsPassees.map(r => h('li', h('span', N.dateLongue(r.date)),
      h('button.lien', { type: 'button', onclick: async () => { try { await telecharger('api/espace-membre/pv', { id: r.id }, `proces-verbal-${r.date}.pdf`); } catch (err) { alert(err.message); } } }, 'Télécharger'))))),
    bureau(d.bureau),
    !d.documents.length && !(d.reunionsPassees ?? []).length ? h('p.vide', 'Le secrétaire n\'a pas encore ajouté de document.') : ''
  ];
}

// ---------- Profil ----------

function profil(d) {
  const c = d.coordonnees;
  return [
    h('h1.titre-onglet', 'Mon profil'),
    h('section.membre-entete', h('div.photo-membre', N.vignette(d.nomComplet, d.photo, 'grande'),
      h('button', { type: 'button', onclick: changerPhoto }, d.photo ? 'Changer ma photo' : 'Ajouter ma photo')),
      h('div', h('h2', d.nomComplet), d.nomPere && h('p.aide', `Fils ou fille de ${d.nomPere}`), h('p.aide', `Identifiant ${d.code}`),
        d.dateInscription && h('p.aide', `Membre depuis le ${N.dateLongue(d.dateInscription)}`))),
    c && mesCoordonnees(d, c),
    monCompte(d),
    notificationsMembre(),
    d.aCompte ? mesAppareils(d) : '',
    installer(false),
    h('section.boutons-profil',
      d.connecte ? h('button', { type: 'button', onclick: seDeconnecter }, 'Se déconnecter')
        : h('p.aide', 'Ce téléphone garde votre lien pour l\'émargement par code QR. ', h('button.lien', { type: 'button', onclick: () => {
          oublier(); history.replaceState(null, '', location.pathname); connexion();
        } }, 'Oublier ce téléphone'))),
    h('p.aide', 'Une erreur ? Prévenez le secrétaire ou le trésorier. Votre espace est personnel : ne partagez pas votre mot de passe.')
  ];
}

function mesCoordonnees(d, c) {
  const demande = d.correction;
  const zone = h('div');
  const ligne = (t, v) => h('div', h('dt', t), h('dd', v || '—'));
  const ouvrir = () => {
    const ch = {
      pays: entree('Pays où vous vivez', { autocomplete: 'off', value: c.pays, required: true }),
      telephone: entree('Téléphone', { type: 'tel', autocomplete: 'tel', value: c.telephone, required: true }),
      courriel: entree('Courriel (facultatif)', { type: 'email', autocomplete: 'email', value: c.courriel }),
      quartier: entree('Quartier', { value: c.quartier, required: true }),
      commune: entree('Commune', { value: c.commune, required: true }),
      langue: entree('Langue des messages', { choix: [['fr', 'Français'], ['en', 'Anglais']], value: c.langue })
    };
    N.relierPays({ pays: ch.pays.el, telephone: ch.telephone.el, quartier: ch.quartier.el, commune: ch.commune.el });
    const sansWa = h('input', { type: 'checkbox', checked: c.sansWhatsapp });
    zone.replaceChildren(formulaireMembre([...Object.values(ch).map(x => x.bloc), h('label.case', sansWa, 'Je n\'ai pas WhatsApp : m\'écrire par SMS'),
      h('p.aide', 'Le secrétaire vérifie votre demande avant de mettre votre fiche à jour.')], 'Envoyer la demande', async () => {
      const v = k => ch[k].el.value;
      const r = await poster('api/espace-membre/correction', { coordonnees: { telephone: v('telephone'), courriel: v('courriel'), quartier: v('quartier'), commune: v('commune'), pays: v('pays'), langue: v('langue'), sansWhatsapp: sansWa.checked } });
      return (await r.json()).message;
    }));
    ch.telephone.el.focus();
  };
  return h('section', h('h2', 'Mes coordonnées'),
    h('dl.fiche-coordonnees', ligne('Téléphone', c.telephone), ligne('Courriel', c.courriel), ligne('Quartier', c.quartier), ligne(N.estGuinee(c.pays) ? 'Commune' : 'Ville', c.commune), ligne('Pays', c.pays),
      ligne('Messages', `${c.langue === 'en' ? 'En anglais' : 'En français'}, ${c.sansWhatsapp ? 'par SMS' : 'sur WhatsApp'}`)),
    demande?.statut === 0
      ? h('div.situation.moyen', h('strong', 'Correction en attente'), h('p', `Nouveau téléphone : ${demande.nouvelles.telephone}, ${demande.nouvelles.quartier}, ${demande.nouvelles.commune}, ${demande.nouvelles.pays}.`),
        action('Retirer ma demande', async () => { await poster('api/espace-membre/correction/annuler', {}); return 'Votre demande est retirée.'; }))
      : [demande?.statut === 2 && h('p.mal', `Votre dernière demande n'a pas été acceptée${demande.motif ? ` : ${demande.motif}` : '.'}`),
        h('button', { type: 'button', onclick: ouvrir }, 'Demander une correction')],
    zone);
}

/** Notifications sur ce téléphone : vote ouvert, annonce, rappel de réunion, paiement confirmé. */
function notificationsMembre() {
  const section = h('section', h('h2', 'Notifications'));
  if (!('serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window)) {
    section.append(h('p.aide', /iPhone|iPad/.test(navigator.userAgent)
      ? 'Sur iPhone, installez d\'abord votre espace sur l\'écran d\'accueil (voir plus bas), puis ouvrez-le depuis son icône pour activer les notifications.'
      : 'Ce navigateur ne permet pas les notifications.'));
    return section;
  }
  const etatTexte = h('p'), message = h('p.mal', { role: 'alert' });
  const bouton = h('button.principal', { type: 'button' });
  const afficherEtat = actif => {
    etatTexte.textContent = actif ? 'Activées sur ce téléphone : vote ouvert, nouvelle annonce, rappel de réunion, paiement confirmé.'
      : 'Recevez sur ce téléphone les votes ouverts, les annonces, le rappel de réunion et la confirmation de vos paiements.';
    bouton.textContent = actif ? 'Désactiver les notifications' : 'Activer les notifications';
    bouton.className = actif ? '' : 'principal';
    bouton.onclick = async () => {
      bouton.disabled = true; message.textContent = '';
      try { actif ? await desactiverNotifications() : await activerNotifications(); afficherEtat(!actif); }
      catch (e) { message.textContent = e.message; }
      finally { bouton.disabled = false; }
    };
  };
  afficherEtat(false);
  (async () => {
    try {
      const a = await (await navigator.serviceWorker.ready).pushManager.getSubscription();
      if (!a) return;
      const r = await envoyer('api/membre/notifications/etat', { code, endpoint: a.endpoint, p256dh: '', auth: '' });
      if (r.ok && (await r.json()).abonne) afficherEtat(true);
    } catch { /* état inconnu : le bouton propose d'activer */ }
  })();
  section.append(etatTexte, bouton, message);
  return section;
}

async function activerNotifications() {
  if (await Notification.requestPermission() !== 'granted')
    throw new N.Erreur('Les notifications sont refusées. Autorisez-les pour ce site dans les réglages du téléphone, puis réessayez.');
  const { cle } = await (await fetch('api/membre/notifications')).json();
  const cleServeur = Uint8Array.from(atob(cle.replace(/-/g, '+').replace(/_/g, '/') + '='.repeat((4 - cle.length % 4) % 4)), x => x.charCodeAt(0));
  const enregistrement = await navigator.serviceWorker.ready;
  let a = await enregistrement.pushManager.getSubscription();
  const memeCle = a?.options?.applicationServerKey && new Uint8Array(a.options.applicationServerKey).every((o, i) => o === cleServeur[i]);
  if (a && !memeCle) { await a.unsubscribe(); a = null; }
  a ??= await enregistrement.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: cleServeur });
  const j = a.toJSON();
  await poster('api/membre/notifications/abonner', { endpoint: j.endpoint, p256dh: j.keys.p256dh, auth: j.keys.auth });
}

async function desactiverNotifications() {
  const a = await (await navigator.serviceWorker.ready).pushManager.getSubscription();
  if (!a) return;
  await envoyer('api/membre/notifications/desabonner', { code, endpoint: a.endpoint, p256dh: '', auth: '' }).catch(() => {});
  await a.unsubscribe();
}

/** Où le membre est connecté ; en cas de téléphone perdu, tout fermer. */
function mesAppareils(d) {
  const liste = h('ul.releve', h('li', 'Chargement…'));
  const section = h('section', h('h2', 'Mes appareils connectés'), liste);
  (async () => {
    try {
      const appareils = await (await poster('api/espace-membre/appareils', {})).json();
      liste.replaceChildren(...(appareils.length ? appareils.map(a => h('li', h('span', a.appareil, h('small', `Connecté le ${N.heure(a.depuis)}, dernière visite ${N.heure(a.derniereVisite)}`)),
        a.celuiCi ? etat('Ce téléphone', 'bien') : action('Déconnecter', async () => { await poster('api/espace-membre/appareils/deconnecter', { id: a.id }); return 'Cet appareil est déconnecté.'; }, 'lien')))
        : [h('li', 'Aucun appareil connecté avec votre mot de passe.')]));
    } catch (e) { liste.replaceChildren(h('li', e.message)); }
  })();
  section.append(h('p.aide', 'Téléphone perdu ou volé ? Déconnectez tous vos appareils : il faudra votre mot de passe pour revenir, et votre lien personnel ne fonctionnera plus.'),
    h('button.danger', { type: 'button', onclick: async () => {
      if (!confirm('Déconnecter tous vos appareils, y compris celui-ci ?')) return;
      try { await poster('api/espace-membre/appareils/tous', {}); } catch (e) { return alert(e.message); }
      oublier(); code = ''; history.replaceState(null, '', location.pathname);
      connexion('Tous vos appareils sont déconnectés. Reconnectez-vous avec votre mot de passe.');
    } }, 'Se déconnecter partout'));
  return section;
}

// ---------- Application sur l'écran d'accueil ----------

let invitationInstallation = null;
window.addEventListener('beforeinstallprompt', e => { e.preventDefault(); invitationInstallation = e; if (donnees) rendreOnglet(); });
window.addEventListener('appinstalled', () => { invitationInstallation = null; if (donnees) rendreOnglet(); });
const estInstallee = () => matchMedia('(display-mode: standalone)').matches || navigator.standalone === true;
const installationMasquee = () => { try { return localStorage.getItem('installation-masquee') === '1'; } catch { return false; } };

/** Ajouter « Mon espace » sur l'écran d'accueil, comme une application. */
function installer(bandeau) {
  if (estInstallee() || (bandeau && installationMasquee())) return '';
  const ios = /iPhone|iPad|iPod/.test(navigator.userAgent);
  if (!invitationInstallation && !ios) return bandeau ? '' : h('section', h('h2', 'Application'), h('p.aide', 'Dans le menu du navigateur, choisissez « Installer l\'application » ou « Ajouter à l\'écran d\'accueil » pour retrouver votre espace avec une icône.'));
  const contenuInstallation = ios
    ? h('p', 'Touchez le bouton Partager ', h('span.symbole', { 'aria-hidden': 'true' }, '⎋'), ' en bas de Safari, puis « Sur l\'écran d\'accueil ».')
    : h('button.principal', { type: 'button', onclick: async () => { const e = invitationInstallation; invitationInstallation = null; await e.prompt(); await e.userChoice.catch(() => null); rendreOnglet(); } }, 'Installer l\'application');
  return h('section.installer' + (bandeau ? '.bandeau-installer' : ''), h('h2', 'Mon espace sur l\'écran d\'accueil'),
    h('p', 'Retrouvez votre espace avec l\'icône Thierno Samba, comme une application, sans chercher le lien.'), contenuInstallation,
    bandeau && h('button.lien', { type: 'button', onclick: () => { try { localStorage.setItem('installation-masquee', '1'); } catch { /* rien */ } rendreOnglet(); } }, 'Plus tard'));
}

// Français ou anglais, en haut à droite.
const sombre = h('button', { type: 'button', title: 'Mode sombre', 'aria-label': 'Mode sombre', onclick: () => N.changerAffichage('theme', N.estSombre() ? 'clair' : 'sombre') }, N.iconeLune());
const plusGrand = h('button', { type: 'button', title: 'Taille du texte', 'aria-label': 'Taille du texte', onclick: () => N.changerAffichage('taille', N.TAILLES[(N.TAILLES.indexOf(N.affichage.taille) + 1) % N.TAILLES.length]) }, 'A+');
const majReglages = () => sombre.setAttribute('aria-pressed', String(N.estSombre()));
majReglages();
document.addEventListener('affichage', majReglages);
document.body.prepend(h('div.langue-entree.membre-reglages', sombre, plusGrand, h('div.langue', { role: 'group', 'aria-label': 'Langue' }, [['fr', 'Français'], ['en', 'English']].map(([code, nom]) =>
  h('button', { type: 'button', lang: code, title: nom, translate: 'no', 'aria-pressed': String(N.langue === code), onclick: () => { if (N.langue !== code) N.changerLangue(code); } }, code.toUpperCase())))));

if ('serviceWorker' in navigator) navigator.serviceWorker.register('sw.js').catch(() => {});
window.addEventListener('hashchange', charger);
charger();
document.addEventListener('visibilitychange', () => { if (!document.hidden && code && !location.hash.startsWith('#e=')) charger(); });
