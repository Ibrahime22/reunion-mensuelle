// Version 6.4 : aide courte sur chaque page (bouton « ? ») et visite guidée à la première connexion.
import * as N from './noyau.js';
const { h, session } = N;

/** Ce qu'on peut faire sur chaque page, en quelques lignes. */
const AIDES = {
  tableau: ['La santé du groupe sur une page : somme en caisse, part des cotisations reçues cette année, présence moyenne, membres actifs.',
    'Les graphiques montrent la caisse année par année, la présence aux 12 dernières réunions et les cotisations par année. « Membres à surveiller » liste ceux qui ne viennent plus ou ont 3 mois de retard et plus, avec un bouton pour leur écrire.'],
  accueil: ['« À faire » montre ce qui vous attend selon votre rôle : paiements à confirmer, inscriptions à valider, décisions en retard, retards à relancer. Chaque ligne mène au bon écran.',
    'Le jour de la réunion, une ligne « Réunion aujourd\'hui » ouvre la réunion en cours.',
    'Le graphique montre les cotisations de l\'année : touchez un mois pour voir qui a payé.'],
  seance: ['La réunion en cours vous guide en quatre étapes : émargement, encaissements, points et votes, clôture. Touchez une étape pour y aller, dans l\'ordre que vous voulez.',
    'Émargement : touchez Présent, Absent ou Excusé pour chaque membre, ou « Marquer les autres présents ». Le code QR permet aux membres d\'émarger eux-mêmes.',
    'Encaissements : la liste des présents montre qui est en retard ; « Encaisser » ouvre le paiement sans quitter la page. Après un paiement, « Annuler » reste proposé 10 secondes.',
    'Clôture : « Terminer la réunion » compte absents ceux qui ne sont pas notés, puis propose de partager le rapport complet au groupe WhatsApp.'],
  reunions: ['Choisissez le mois en haut. Le lieu et la date se changent ici ; « Annuler la réunion » la retire des absences.',
    'L\'onglet Présences sert à l\'émargement ; le trésorier peut y encaisser chaque membre. L\'onglet Points débattus garde l\'ordre du jour, les discussions, les décisions et les votes.',
    '« Rapport complet » et « Procès-verbal » donnent les PDF de la réunion ; « Copier l\'invitation » prépare le message pour le groupe WhatsApp.'],
  points: ['Tous les points débattus, avec leurs décisions. Cochez « À faire seulement » pour voir les décisions qui restent à faire, et cherchez un mot dans les discussions.'],
  assiduite: ['Les présences de chaque membre, et les absences de suite. Un membre absent trois fois de suite apparaît aussi dans « À faire » de l\'accueil.'],
  cotisations: ['« Paiements du mois » : qui a payé le mois choisi. « Retards » : ce qui reste à payer ; « Relancer les retards » prépare les messages WhatsApp ou SMS l\'un après l\'autre.',
    'Pour encaisser un membre, ouvrez son dossier, ou cherchez son nom en haut de l\'écran et touchez « Encaisser ».'],
  caisse: ['Toutes les entrées et dépenses du groupe, avec leur catégorie et la photo du reçu. Les onglets donnent aussi les amendes, les prêts, le budget et les collectes.',
    'La somme totale de la réunion est en haut de l\'accueil.'],
  membres: ['La liste est dans l\'ordre d\'inscription : les premiers inscrits en haut. Touchez un titre de colonne pour trier autrement.',
    '« Inscrire un membre » ouvre le formulaire ; « Inscrire depuis Excel » inscrit plusieurs membres d\'un coup ; « Inviter à s\'inscrire » envoie un lien par WhatsApp ou SMS.',
    '« Envoyer les liens d\'activation » crée d\'un coup le lien de tous les membres sans mot de passe (par exemple après un import Excel) et prépare les messages l\'un après l\'autre.',
    '« Imprimer la liste » donne le PDF ou le fichier Excel avec les présences et l\'assiduité de chacun.'],
  demandes: ['Ce que les membres demandent depuis leur espace : paiements Orange Money à confirmer, absences annoncées, corrections de coordonnées. Confirmez ou refusez ; le membre voit la réponse.'],
  bureau: ['Les annonces apparaissent en haut de l\'espace des membres. Le bureau garde les mandats actuels et passés, et prépare une élection.'],
  journal: ['Chaque action enregistrée, avec qui l\'a faite et quand (heure de Guinée). Cherchez un nom, une action ou un identifiant.'],
  administrateurs: ['Les comptes qui gèrent la réunion. Pour donner un rôle à un membre, choisissez-le dans « Membre déjà inscrit » : son nom et un identifiant se remplissent.'],
  parametres: ['Le nom du groupe, la devise, le numéro Orange Money du trésorier, les amendes, votre mot de passe, la double authentification et les sauvegardes.']
};

export function aideDeLaPage(cle) {
  const textes = AIDES[cle] ?? AIDES.accueil;
  return h('button.aide-page', {
    type: 'button', 'aria-label': 'Aide sur cette page', title: 'Aide sur cette page',
    onclick: () => N.fenetre('Aide sur cette page', textes.map(t => h('p', t)), fermer => [
      h('button', { type: 'button', onclick: () => { fermer(true); visiteGuidee(true); } }, 'Revoir la visite guidée'),
      h('button.principal', { type: 'button', onclick: () => fermer(true) }, 'Compris')])
  }, '?');
}

const ETAPES = [
  ['aside nav, .barre-bas', 'Bienvenue ! Le menu est rangé en quatre groupes : Réunion, Argent, Membres et Réglages. Touchez un titre pour le replier ou le déplier. Un petit chiffre signale ce qui attend une réponse.'],
  ['.recherche-menu', 'Cherchez un membre par son nom, son identifiant ou son numéro : depuis les résultats, vous pouvez l\'encaisser, lui écrire sur WhatsApp ou ouvrir son dossier.'],
  ['.a-faire', '« À faire » montre ce qui vous attend selon votre rôle. Chaque ligne mène au bon écran.'],
  ['[data-cle="seance"]', 'Le jour de la réunion, « Réunion en cours » vous guide pas à pas : émargement, encaissements, points et votes, puis clôture et rapport à partager.'],
  ['.aide-page', 'Sur chaque page, ce bouton « ? » explique ce qu\'on peut y faire. Vous pouvez y revoir cette visite.']
];

const cleVisite = () => `visite-${session.moi?.id}`;

/** Visite guidée : à la première connexion de chaque administrateur sur cet appareil, ou sur demande. */
export function visiteGuidee(forcer = false) {
  if (!session.moi || document.querySelector('.visite')) return;
  try { if (!forcer && (localStorage.getItem(cleVisite()) || localStorage.getItem('sans-visite'))) return; localStorage.setItem(cleVisite(), '1'); } catch { if (!forcer) return; }
  if (!forcer && !/^#\/(accueil)?$/.test(location.hash || '#/')) return;
  let i = 0, cible = null;
  const texte = h('p'), progression = h('span.progression');
  const suivant = h('button.principal', { type: 'button', onclick: () => aller(i + 1) });
  const bulle = h('div.visite', { role: 'dialog', 'aria-label': 'Visite guidée', 'aria-live': 'polite' }, progression, texte,
    h('div.boutons', h('button', { type: 'button', onclick: () => finir() }, 'Passer la visite'), suivant));
  const finir = () => { cible?.classList.remove('mis-en-avant'); bulle.remove(); window.removeEventListener('resize', placer); };
  const placer = () => {
    const r = cible?.getBoundingClientRect();
    const visible = r && r.width > 0 && r.height > 0 && r.bottom > 0 && r.top < innerHeight;
    bulle.classList.toggle('au-centre', !visible);
    if (!visible) { bulle.style.removeProperty('top'); bulle.style.removeProperty('left'); return; }
    const largeur = Math.min(340, innerWidth - 24);
    // Une cible haute (le menu de côté) : la bulle se met à sa droite ; sinon dessous, ou dessus s'il manque de place.
    if (r.height > innerHeight * .45 && r.right + largeur + 24 < innerWidth) {
      bulle.style.top = `${Math.max(12, r.top + 12)}px`;
      bulle.style.left = `${r.right + 12}px`;
      return;
    }
    const haut = r.bottom + 12 + 200 < innerHeight ? r.bottom + 12 : Math.max(12, r.top - 12 - bulle.offsetHeight);
    bulle.style.top = `${haut}px`;
    bulle.style.left = `${Math.min(Math.max(12, r.left), innerWidth - largeur - 12)}px`;
  };
  const aller = n => {
    if (n >= ETAPES.length) return finir();
    i = n;
    cible?.classList.remove('mis-en-avant');
    cible = [...document.querySelectorAll(ETAPES[i][0])].find(e => e.getBoundingClientRect().width > 0) ?? null;
    cible?.classList.add('mis-en-avant');
    cible?.scrollIntoView?.({ block: 'nearest' });
    progression.textContent = `${i + 1} sur ${ETAPES.length}`;
    texte.textContent = ETAPES[i][1];
    suivant.textContent = i === ETAPES.length - 1 ? 'Terminer' : 'Suivant';
    requestAnimationFrame(placer);
    suivant.focus();
  };
  document.body.append(bulle);
  window.addEventListener('resize', placer);
  aller(0);
}
