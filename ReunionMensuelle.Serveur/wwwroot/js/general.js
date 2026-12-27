// Tableau de bord, journal, administrateurs et paramètres.
import * as N from './noyau.js';
import qrcode from './vendeur/qrcode.js';
import { graphique, LEGENDE_COTISATIONS } from './graphique.js';
import { barresCotisations, allerAuMois } from './argent.js';
import { compterDemandes } from './demandes.js';
const { h, api, bouton, champ, tableau, etat, argent, annoncer, confirmer, session, Role } = N;

export async function accueil(page) {
  const jour = N.aujourdhui(), a = N.annee(jour), m = N.moisDe(jour);
  const [prochaine, membres, totaux, solde, assiduite, decisions, demandes] = await Promise.all([
    api.Reunion.LireProchaine(), api.Membre.Lister(false), api.Cotisation.ListerTotaux(a), api.Caisse.LireSolde(), api.Reunion.ListerAssiduite(), api.Reunion.ChercherPoints('', true), compterDemandes()]);
  const dans = N.jours(jour, prochaine.date), ceMois = totaux[m - 1];
  const aTraiter = [[demandes.paiements, 'paiement à confirmer', 'paiements à confirmer'], [demandes.absences, 'absence annoncée', 'absences annoncées'], [demandes.corrections, 'correction de coordonnées', 'corrections de coordonnées']]
    .filter(([n]) => n).map(([n, un, plusieurs]) => `${n} ${n > 1 ? plusieurs : un}`);
  const alertes = [
    ...(aTraiter.length ? [h('li', h('a', { href: '#/demandes' }, 'Demandes des membres'), ` : ${aTraiter.join(', ')}`)] : []),
    ...assiduite.filter(x => x.niveau === 2).map(x => h('li', h('a', { href: `#/membres/${x.membreId}` }, x.nomComplet), ` : ${x.absencesConsecutives} absences de suite`)),
    ...decisions.filter(d => d.point.echeance && d.point.echeance < jour).map(d => h('li', h('a', { href: '#/points' }, d.point.titre), ` : décision prévue le ${N.dateLongue(d.point.echeance)}`))];

  const annee = champ('Année', { value: String(a) }, { choix: Array.from({ length: a - 2016 }, (_, i) => [String(a - i), String(a - i)]) });

  page.append(
    h('section.prochaine', h('div', h('h1', `Prochaine réunion : ${N.dateLongue(prochaine.date)}`),
      h('p', `De 8 h 30 à 10 h, heure de Guinée, ${dans === 0 ? 'aujourd\'hui' : dans === 1 ? 'demain' : `dans ${dans} jours`}.${prochaine.lieu ? ` Lieu : ${prochaine.lieu}.` : ''}`)),
      h('a.bouton', { href: `#/reunions/${prochaine.id}` }, 'Préparer l\'ordre du jour')),
    h('dl.registre',
      h('div', h('dt', 'Somme totale de la réunion'), h('dd', argent(solde.enCaisse))),
      h('div', h('dt', `Cotisations de ${N.moisAnnee(a, m)}`), h('dd', argent(ceMois.collecte)), h('dd.note', `sur ${argent(ceMois.attendu)} attendus`)),
      h('div', h('dt', 'Membres actifs'), h('dd', String(membres.length)))),
    h('div.cote',
      graphique(barresCotisations(totaux), { titre: `Cotisations de ${a}, mois par mois`, legende: LEGENDE_COTISATIONS, hauteur: 280,
        ouvrir: (_, i) => allerAuMois(a, i + 1), aide: 'Cliquez sur un mois pour voir qui a payé.' }),
      h('section', h('h2', 'À suivre'), alertes.length ? h('ul.suivre', alertes) : h('p.vide', 'Aucune absence prolongée ni décision en retard.'),
        h('section.rapport', h('h2', 'Rapport du trésorier'), h('p.aide', 'Une page à lire en début de réunion : la caisse, ce qui a bougé depuis la dernière réunion, les retards, les amendes, les prêts et les collectes.'),
          h('div.boutons.gauche', bouton('Créer le rapport du trésorier', () => N.document_('rapport-tresorier', `rapport-tresorier-${prochaine.date}.pdf`), { genre: 'principal' }))),
        h('section.rapport', h('h2', 'Rapport annuel'), h('p.aide', 'Argent, présences et décisions, à présenter aux membres.'), h('div.ligne', annee.el,
          bouton('Créer le PDF', () => N.document_(`rapport/${annee.valeur}`, `rapport-${annee.valeur}.pdf`)))))));
}

const memoireJournal = { recherche: '' };

export async function journal(page) {
  const lignes = await api.Admin.LireJournal(memoireJournal.recherche);
  const recherche = h('input', { type: 'search', value: memoireJournal.recherche, placeholder: 'Personne, action, identifiant…', 'aria-label': 'Rechercher dans le journal' });
  recherche.addEventListener('change', () => { memoireJournal.recherche = recherche.value; N.rafraichir(); });
  page.append(h('header.titre', h('h1', 'Journal des actions')), h('div.outils', recherche),
    tableau([
      { t: 'Date et heure', v: l => N.heure(l.quand) }, { t: 'Par', v: l => l.auteur }, { t: 'Action', v: l => h('strong', l.action) }, { t: 'Détail', v: l => l.detail }
    ], lignes, { vide: 'Aucune action ne correspond à cette recherche.' }),
    h('p.aide', 'Les 500 actions les plus récentes, à l\'heure de Guinée.'));
}

const ROLES = [['0', 'Président : tous les droits'], ['1', 'Trésorier : cotisations et caisse'], ['2', 'Secrétaire : membres et réunions'], ['3', 'Vérificateur des comptes : voit tout, ne modifie rien']];
const motDePasse = (titre, nouveau = true) => champ(titre, { type: 'password', autocomplete: nouveau ? 'new-password' : 'current-password' });
const verifier = (a, b) => { if (a.valeur !== b.valeur) throw new N.Erreur('Les deux mots de passe sont différents.'); return a.valeur; };

/** Même règle que Comptes.IdentifiantPropose du serveur : « prénom.nom » sans accents, puis un chiffre s'il est pris. */
function identifiantPropose(m, existants) {
  const propre = t => N.simplifier(t).replace(/[^a-z0-9 -]/g, '').trim().replace(/\s+/g, '-').replace(/^-+|-+$/g, '');
  const base = [propre(m.prenom.split(/\s+/)[0] ?? ''), propre(m.nom)].filter(Boolean).join('.') || m.code.toLowerCase();
  const pris = new Set(existants.map(x => x.toLowerCase()));
  let id = base;
  for (let n = 2; pris.has(id); n++) id = base + n;
  return id;
}

export async function administrateurs(page) {
  const [comptes, membresInscrits] = await Promise.all([api.Admin.Lister(), api.Membre.Lister(false)]);
  // Un membre déjà inscrit peut recevoir n'importe quel rôle : son nom et un identifiant sont remplis pour lui.
  const choixMembre = champ('Membre déjà inscrit (facultatif)', { value: '' }, {
    choix: [['', 'Choisir un membre…'], ...[...membresInscrits].sort((a, b) => a.nomComplet.localeCompare(b.nomComplet, 'fr'))
      .map(m => [String(m.id), `${m.nomComplet} (${m.code})`])],
    aide: 'Le nom et l\'identifiant se remplissent ; vous pouvez les changer.'
  });
  const nom = champ('Nom complet'), identifiant = champ('Identifiant de connexion', { autocapitalize: 'none' }), role = champ('Rôle', { value: '2' }, { choix: ROLES });
  const p1 = motDePasse('Mot de passe (10 caractères au minimum)'), p2 = motDePasse('Confirmer le mot de passe');
  choixMembre.champ.addEventListener('change', () => {
    const m = membresInscrits.find(x => String(x.id) === choixMembre.valeur);
    if (!m) return;
    nom.valeur = m.nomComplet;
    identifiant.valeur = identifiantPropose(m, comptes.map(a => a.identifiant));
  });

  const compte = a => {
    const moi = a.id === session.moi.id;
    const r = champ('Rôle', { value: String(a.role), disabled: moi }, { choix: ROLES });
    const actif = h('input', { type: 'checkbox', checked: a.actif, disabled: moi });
    const n1 = motDePasse('Nouveau mot de passe'), n2 = motDePasse('Confirmer');
    return h('details.compte', h('summary', h('span', h('strong', a.nomComplet), ` (${a.identifiant})`), h('span', N.NOMS_ROLES[a.role], ' ', a.actif ? etat('Actif', 'bien') : etat('Désactivé', 'neutre'),
        ' ', a.doubleAuthentification ? etat('Code à 6 chiffres', 'bien') : a.role !== Role.Secretaire && etat('Sans code à 6 chiffres', 'moyen'))),
      moi ? h('p.aide', 'C\'est votre compte. Votre mot de passe et la double authentification se règlent dans Paramètres.') : [
        a.doubleAuthentification && h('div.boutons.gauche', bouton('Retirer la double authentification', async () => {
          if (!await confirmer('Retirer la double authentification ?', `${a.nomComplet} pourra se connecter avec son seul mot de passe, puis la réactiver avec un nouveau téléphone.`, 'Retirer', 'danger')) return;
          await api.Admin.RetirerDoubleAuthentification(a.id); annoncer('La double authentification est retirée.'); N.rafraichir();
        })),
        h('div.ligne', r.el, h('label.case', actif, 'Accès actif'), bouton('Enregistrer les droits', async () => {
          await api.Admin.Modifier(a.id, Number(r.valeur), actif.checked); annoncer('Les droits sont enregistrés.'); N.rafraichir();
        }, { genre: 'principal' })),
        h('div.ligne', n1.el, n2.el, bouton('Changer son mot de passe', async () => {
          await api.Admin.ReinitialiserMotDePasse(a.id, verifier(n1, n2)); annoncer(`Le mot de passe de ${a.nomComplet} est changé.`); n1.valeur = n2.valeur = '';
        }))]);
  };

  page.append(h('header.titre', h('h1', 'Administrateurs')), h('div.comptes', comptes.map(compte)),
    h('section.bloc', h('h2', 'Ajouter un administrateur'), h('p.aide', 'Président, trésorier, secrétaire ou vérificateur : choisissez un membre déjà inscrit, ou écrivez le nom d\'une autre personne.'),
      h('div.formulaire', choixMembre.el, nom.el, identifiant.el, role.el, p1.el, p2.el),
      h('div.boutons', bouton('Ajouter', async () => {
        await api.Admin.Creer(identifiant.valeur, nom.valeur, Number(role.valeur), verifier(p1, p2)); annoncer(`${nom.valeur} peut maintenant se connecter.`); N.rafraichir();
      }, { genre: 'principal' }))));
}

function notifications() {
  const bloc = h('div');
  const afficher = async () => {
    if (!N.push.possible()) return bloc.replaceChildren(h('p', 'Ce navigateur ne propose pas les notifications. Sur iPad et iPhone, installez d\'abord l\'application sur l\'écran d\'accueil (iPadOS 16.4 ou plus), puis ouvrez-la depuis son icône.'));
    const abonne = N.push.actif() && await N.push.abonnement().catch(() => null);
    bloc.replaceChildren(
      h('p', 'Une alerte arrive quand un autre administrateur enregistre un paiement, une présence ou une modification, et la veille et le matin de chaque réunion. Elle arrive même quand l\'application est fermée.'),
      Notification.permission === 'denied' ? h('p', etat('Refusées', 'mal'), ' : autorisez les notifications de ce site dans les réglages du navigateur, puis revenez ici.')
        : abonne ? h('div.boutons.gauche', h('p', etat('Activées sur cet appareil', 'bien')), bouton('Désactiver sur cet appareil', async () => { await N.push.desactiver(); annoncer('Les notifications sont désactivées sur cet appareil.'); afficher(); }))
          : h('div.boutons.gauche', bouton('Activer les notifications', async () => { await N.push.activer(); annoncer('Les notifications sont activées sur cet appareil.'); afficher(); }, { genre: 'principal' })));
  };
  N.essayer(afficher);
  return bloc;
}

/** Mode sombre et taille du texte, propres à cet appareil. */
function affichageAppareil() {
  const theme = champ('Couleurs', { value: N.affichage.theme, onchange: () => N.changerAffichage('theme', theme.valeur) },
    { choix: [['auto', 'Comme l\'appareil (clair le jour, sombre le soir si l\'appareil le fait)'], ['clair', 'Clair'], ['sombre', 'Sombre']] });
  const taille = champ('Taille du texte', { value: N.affichage.taille, onchange: () => N.changerAffichage('taille', taille.valeur) },
    { choix: [['normal', 'Normale'], ['grand', 'Grande'], ['tres-grand', 'Très grande']] });
  return h('div', h('p.aide', 'Les boutons lune et A+ de l\'en-tête font la même chose.'), h('div.formulaire', theme.el, taille.el));
}

/** Code QR (SVG) d'un texte, par exemple une adresse otpauth://. */
export function codeQr(texte, etiquette) {
  const q = qrcode(0, 'M'); q.addData(texte); q.make();
  const n = q.getModuleCount(), marge = 4, cotes = [];
  for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (q.isDark(y, x)) cotes.push(`M${x + marge} ${y + marge}h1v1h-1z`);
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  svg.setAttribute('viewBox', `0 0 ${n + 2 * marge} ${n + 2 * marge}`);
  svg.setAttribute('shape-rendering', 'crispEdges');
  svg.innerHTML = `<rect width="100%" height="100%" fill="#fff"/><path fill="#1E3B62" d="${cotes.join('')}"/>`;
  return h('div.qr', { role: 'img', 'aria-label': etiquette }, svg);
}

/** Double authentification : un code à 6 chiffres de l'application du téléphone, en plus du mot de passe. */
function doubleAuthentification() {
  const bloc = h('div');
  const afficher = () => {
    const actif = session.moi.doubleAuthentification, sensible = session.moi.role !== Role.Secretaire;
    if (actif) {
      const mdp = motDePasse('Mot de passe actuel', false);
      return bloc.replaceChildren(h('p', etat('Activée', 'bien'), ' À chaque connexion, le site demande le code de votre application d\'authentification.'),
        h('details', h('summary', 'Retirer la double authentification'), h('div.ligne', mdp.el, bouton('Retirer', async () => {
          await api.Admin.DesactiverDoubleAuthentification(mdp.valeur); session.moi = await N.moi(); annoncer('La double authentification est retirée.'); afficher();
        }, { genre: 'danger' }))));
    }
    bloc.replaceChildren(
      h('p', sensible ? 'Fortement conseillée pour le président et le trésorier, qui touchent à l\'argent : même si quelqu\'un découvre votre mot de passe, il ne pourra pas se connecter sans votre téléphone.'
        : 'En plus du mot de passe, la connexion demandera un code à 6 chiffres donné par une application de votre téléphone.'),
      h('div.boutons.gauche', bouton('Activer la double authentification', async () => {
        const adresse = await api.Admin.PreparerDoubleAuthentification();
        const secret = new URL(adresse).searchParams.get('secret');
        const code = champ('Code affiché par l\'application', { inputmode: 'numeric', autocomplete: 'one-time-code', maxlength: 8 });
        bloc.replaceChildren(
          h('ol.etapes', h('li', 'Installez une application d\'authentification sur votre téléphone : Google Authenticator, Microsoft Authenticator ou 2FAS (gratuites).'),
            h('li', 'Dans l\'application, ajoutez un compte en scannant ce code QR.'),
            h('li', 'Écrivez ci-dessous le code à 6 chiffres que l\'application affiche.')),
          codeQr(adresse, 'Code QR de la double authentification'),
          h('p.aide', 'Pas d\'appareil photo ? Saisissez cette clé dans l\'application : ', h('span.code.cle', secret.match(/.{1,4}/g).join(' '))),
          h('div.ligne', code.el, bouton('Activer', async () => {
            await api.Admin.ActiverDoubleAuthentification(code.valeur); session.moi = await N.moi();
            annoncer('La double authentification est activée.'); afficher();
          }, { genre: 'principal' }), bouton('Annuler', () => afficher())));
      }, { genre: sensible ? 'principal' : '' })));
  };
  afficher();
  return bloc;
}

const TYPES_DOCUMENT = { 'application/pdf': 'PDF', 'image/jpeg': 'Photo', 'image/png': 'Image' };

/** Statuts, règlement intérieur… : chaque membre les voit sur sa page personnelle. */
function documents() {
  const bloc = h('div'), ecrit = N.aRole(Role.Secretaire);
  const titre = champ('Titre du document', { placeholder: 'Règlement intérieur' });
  const fichier = h('input', { type: 'file', accept: 'application/pdf,image/*', hidden: true });
  fichier.addEventListener('change', () => N.essayer(async () => {
    const f = fichier.files[0];
    fichier.value = '';
    if (!f) return;
    if (f.size > 10 * 1024 * 1024) throw new N.Erreur('Ce fichier dépasse 10 Mo.');
    if (!titre.valeur.trim()) throw new N.Erreur('Écrivez d\'abord le titre du document.');
    const url = await new Promise((ok, non) => { const l = new FileReader(); l.onload = () => ok(l.result); l.onerror = non; l.readAsDataURL(f); });
    await api.Admin.AjouterDocument(titre.valeur, { type: f.type === 'image/jpg' ? 'image/jpeg' : f.type, donnees: url.slice(url.indexOf(',') + 1) });
    annoncer(`« ${titre.valeur} » est ajouté. Les membres le voient sur leur page.`);
    titre.valeur = '';
    charger();
  }));
  const charger = () => N.essayer(async () => {
    const liste = await api.Admin.ListerDocuments();
    bloc.replaceChildren(
      h('p.aide', 'Chaque membre voit ces documents sur sa page personnelle et peut les ouvrir.'),
      tableau([
        { t: 'Document', v: d => h('a', { href: `documents/document/${d.id}`, target: '_blank', rel: 'noopener' }, d.titre) },
        { t: 'Type', v: d => TYPES_DOCUMENT[d.type] ?? d.type },
        { t: 'Ajouté le', v: d => d.date },
        { t: 'Taille', d: true, v: d => `${Math.max(1, Math.round(d.taille / 1024))} Ko` },
        { t: '', tri: false, v: d => ecrit && bouton('Retirer', async () => {
          if (!await confirmer('Retirer ce document ?', `« ${d.titre} » ne sera plus visible par les membres.`, 'Retirer', 'danger')) return;
          await api.Admin.SupprimerDocument(d.id); charger();
        }) }
      ], liste, { vide: 'Aucun document. Ajoutez les statuts et le règlement intérieur du groupe.' }),
      ecrit && h('div.ligne', titre.el, fichier, bouton('Choisir le fichier (PDF ou photo)', () => fichier.click(), { genre: 'principal' })));
  });
  charger();
  return bloc;
}

/** Copie chiffrée de chaque nuit, hors du serveur. */
function copieExterne(president) {
  const bloc = h('div');
  const afficher = e => bloc.replaceChildren(
    e.configuree
      ? h('p', `Chaque nuit, une copie chiffrée des données part vers ${e.destinations}. Même si le serveur tombe en panne, rien n'est perdu.`)
      : h('p', etat('Pas encore réglée', 'moyen'), ' La personne qui gère le serveur doit indiquer une phrase secrète et un lieu de stockage (voir le fichier README, « Copie hors du serveur »).'),
    e.quand && h('p', 'Dernière copie : ', etat(e.reussie ? 'Réussie' : 'Échec', e.reussie ? 'bien' : 'mal'), ` le ${N.heure(e.quand)}. ${e.message}`),
    president && e.configuree && h('div.boutons.gauche', bouton('Faire une copie maintenant', async () => {
      const r = await N.demander('api/sauvegarde-externe', {});
      afficher(r);
      if (!r.reussie) throw new N.Erreur(r.message);
      annoncer('La copie est envoyée hors du serveur.');
    })));
  N.essayer(async () => afficher(await N.demander('api/sauvegarde-externe')));
  return bloc;
}

/** Pour le président : version, démarrage, dernière copie et alertes envoyées quand quelque chose ne va pas. */
function etatServeur() {
  const bloc = h('div');
  N.essayer(async () => {
    const e = await N.demander('api/etat-serveur');
    bloc.replaceChildren(
      h('dl.registre',
        h('div', h('dt', 'Version'), h('dd', e.version || '–')),
        h('div', h('dt', 'En marche depuis'), h('dd', N.heure(e.demarrage))),
        h('div', h('dt', 'Copie hors du serveur'), h('dd', e.derniereCopieReussie === null ? etat('Non réglée', 'moyen') : !e.derniereCopie ? etat('Pas encore faite', 'moyen') : e.derniereCopieReussie ? etat('Réussie', 'bien') : etat('Échec', 'mal')))),
      h('p', 'Si la copie de nuit échoue, si aucune copie n\'est faite depuis 36 heures, si la sauvegarde quotidienne échoue ou si le serveur redémarre, le président est prévenu par une notification sur ses appareils',
        e.alerteCourriel ? ' et par courriel.' : '. Le courriel n\'est pas réglé (ALERTE_COURRIEL et SMTP_… dans le fichier .env du serveur, voir le README).'),
      e.message && h('p.aide', `Dernière alerte : ${e.message}`),
      h('div.boutons.gauche', bouton('Envoyer une alerte d\'essai', async () => {
        await N.demander('api/etat-serveur/essai', {});
        annoncer('Alerte d\'essai envoyée. Elle arrive sur les appareils où les notifications sont activées.');
      })));
  });
  return bloc;
}

export async function parametres(page) {
  const p = session.parametres, president = session.moi.role === Role.President;
  const actuel = motDePasse('Mot de passe actuel', false), n1 = motDePasse('Nouveau mot de passe (10 caractères au minimum)'), n2 = motDePasse('Confirmer le nouveau mot de passe');
  page.append(h('header.titre', h('h1', 'Paramètres')),
    h('section.bloc', h('h2', 'Installer sur cet appareil'), h('p', 'L\'application s\'ouvre ensuite avec sa propre icône, sans passer par le navigateur.'),
      h('ul.liste', h('li', h('strong', 'Windows'), ' : dans Edge ou Chrome, cliquez sur l\'icône d\'installation à droite de l\'adresse, puis sur Installer.'),
        h('li', h('strong', 'iPad et iPhone'), ' : dans Safari, touchez Partager, puis « Sur l\'écran d\'accueil ».'),
        h('li', h('strong', 'Mac'), ' : dans Safari, menu Fichier, « Ajouter au Dock ». Dans Chrome, comme sous Windows.')),
      N.installation.possible && bouton('Installer l\'application', () => N.installation.demander(), { genre: 'principal' })),
    h('section.bloc', h('h2', 'Notifications sur cet appareil'), notifications()),
    h('section.bloc', h('h2', 'Copie hors du serveur'), copieExterne(president)),
    h('section.bloc', h('h2', 'Affichage sur cet appareil'), affichageAppareil()),
    h('section.bloc', h('h2', 'Double authentification'), doubleAuthentification()),
    h('section.bloc', h('h2', 'Documents du groupe'), documents()),
    h('section.bloc', h('h2', 'Mon mot de passe'), h('div.formulaire', actuel.el, n1.el, n2.el), h('div.boutons', bouton('Changer mon mot de passe', async () => {
      await api.Admin.ChangerMonMotDePasse(actuel.valeur, verifier(n1, n2)); annoncer('Votre mot de passe est changé.'); actuel.valeur = n1.valeur = n2.valeur = '';
    }, { genre: 'principal' }))));
  if (!president) return;

  const nom = champ('Nom du groupe', { value: p.nomGroupe }), devise = champ('Devise', { value: p.devise });
  const seuil = champ('Signaler un membre après plus de … absences de suite', { value: String(p.seuilAbsences), type: 'number', min: 1, max: 24 });
  const amendeAbsence = champ(`Amende pour une absence non excusée (${p.devise})`, { value: N.nombre(p.amendeAbsence ?? 0), inputmode: 'numeric' },
    { aide: 'Donnée automatiquement à la fin de chaque réunion. Écrivez 0 s\'il n\'y en a pas.' });
  const amendeRetard = champ(`Amende pour un retard de cotisation (${p.devise})`, { value: N.nombre(p.amendeRetard ?? 0), inputmode: 'numeric' },
    { aide: 'Proposée par le bouton « Amende » de la liste des retards. 0 : pas d\'amende.' });
  const numeroPaiement = champ('Numéro Orange Money ou Mobile Money du trésorier', { value: p.numeroPaiement ?? '', type: 'tel', maxlength: 120, placeholder: '+224 6xx xx xx xx' },
    { aide: 'Montré aux membres dans leur espace pour payer leurs cotisations. Laissez vide pour ne pas l\'afficher.' });
  const premiere = champ('Première utilisation du logiciel', { type: 'date', value: p.premiereUtilisation, min: '2017-01-01', max: N.aujourdhui() },
    { aide: 'Les cotisations sont suivies à partir de ce mois. Il ne change plus une fois de l\'argent enregistré.' });
  const fichier = h('input', { type: 'file', accept: '.db,.chiffre', hidden: true });
  fichier.addEventListener('change', () => N.essayer(async () => {
    const f = fichier.files[0];
    fichier.value = '';
    if (!f || !await confirmer('Remplacer toutes les données ?', `Toutes les données actuelles seront remplacées par « ${f.name} », pour tous les administrateurs.\nUne copie de l'état actuel est gardée sur le serveur.`, 'Restaurer', 'danger')) return;
    const url = await new Promise((ok, non) => { const l = new FileReader(); l.onload = () => ok(l.result); l.onerror = non; l.readAsDataURL(f); });
    await api.Admin.Restaurer(url.slice(url.indexOf(',') + 1));
    throw new N.SessionFinie('La sauvegarde est restaurée. Reconnectez-vous avec un compte de cette sauvegarde.');
  }));
  page.append(
    h('section.bloc', h('h2', 'État du serveur'), etatServeur()),
    h('section.bloc', h('h2', 'Groupe'), h('div.formulaire', nom.el, devise.el, seuil.el, premiere.el, amendeAbsence.el, amendeRetard.el, numeroPaiement.el), h('div.boutons', bouton('Enregistrer les paramètres', async () => {
      if (!premiere.valeur) throw new N.Erreur('Choisissez la date de première utilisation.');
      await api.Admin.EnregistrerParametres({ nomGroupe: nom.valeur, devise: devise.valeur, seuilAbsences: Number(seuil.valeur), premiereUtilisation: premiere.valeur,
        amendeAbsence: N.lireMontant(amendeAbsence.valeur || '0'), amendeRetard: N.lireMontant(amendeRetard.valeur || '0'), numeroPaiement: numeroPaiement.valeur.trim() });
      annoncer('Les paramètres sont enregistrés.');
      await N.relireParametres();
      N.rafraichir();
    }, { genre: 'principal' }))),
    h('section.bloc', h('h2', 'Sauvegarde'), h('p', 'Le serveur fait une copie chaque jour. Téléchargez-en aussi une de temps en temps et gardez-la ailleurs, sur une clé USB par exemple. Ce fichier n\'est pas chiffré : gardez-le en lieu sûr. Une copie chiffrée (fichier .chiffre) se restaure aussi, si le serveur a la même phrase secrète.'),
      h('div.boutons.gauche', bouton('Télécharger une sauvegarde', async () => {
        const donnees = await api.Admin.Sauvegarder();
        N.remettre(new Blob([Uint8Array.from(atob(donnees), c => c.charCodeAt(0))], { type: 'application/octet-stream' }), `sauvegarde-reunion-${N.aujourdhui()}.db`);
      }), bouton('Restaurer une sauvegarde', () => fichier.click()), fichier)));
}
