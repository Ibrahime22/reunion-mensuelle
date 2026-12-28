// Version 6.4 : réunion en cours pas à pas, encaissement rapide, relance des retards en série, rapport partagé, « À faire ».
import * as N from './noyau.js';
import { message, somme } from './messages.js';
import { ongletPresences, ongletPoints, boutonQr } from './reunions.js';
import { compterDemandes } from './demandes.js';
const { h, api, bouton, champ, argent, annoncer, confirmer, session, aRole, Role, Presence, Statut } = N;

const iso = l => `${l.annee}-${String(l.mois).padStart(2, '0')}`;
const plus = (texte, n) => { const [a, m] = texte.split('-').map(Number), t = a * 12 + m - 1 + n; return `${Math.floor(t / 12)}-${String(t % 12 + 1).padStart(2, '0')}`; };
const moisDe = texte => N.moisAnnee(Number(texte.slice(0, 4)), Number(texte.slice(5, 7)));

/** Date de la réunion de chaque mois (une réunion déplacée garde sa nouvelle date). */
const calendrier = new Map();
async function dateReunion(mois) {
  const annee = Number(mois.slice(0, 4));
  if (!calendrier.has(annee)) calendrier.set(annee, api.Reunion.ListerAnnee(annee).catch(() => []));
  return (await calendrier.get(annee)).find(r => r.date.slice(0, 7) === mois)?.date;
}

export const recu = (m, versements) =>
  N.document_(`recu/${m.id}?versements=${versements.map(v => v.id).join(',')}`, `recu-${String(versements[0].id).padStart(6, '0')}-${m.code}.pdf`);

/**
 * Message après un paiement : « Reçu » pour le PDF, « Annuler » pour revenir en arrière tout de suite
 * (erreur de membre ou de montant), sans fenêtre de confirmation avant d'encaisser.
 */
export async function annoncerPaiement(m, faits, apres = () => N.rafraichir()) {
  const total = argent(faits.reduce((t, v) => t + v.montant, 0));
  const dernier = faits.map(v => iso(v)).sort().at(-1);
  const jusqua = dernier ? await dateReunion(dernier) : null;
  // Le membre abonné reçoit aussi une notification « Paiement reçu » deux minutes après (sauf si on annule).
  const texte = message('recu', m.langue ?? 'fr', { nom: m.nomComplet, montant: somme(faits.reduce((t, v) => t + v.montant, 0), session.parametres.devise),
    mois: faits.length, jusqua: jusqua && N.dateLongue(jusqua), lien: new URL('membre.html', document.baseURI).href, groupe: session.parametres.nomGroupe });
  annoncer(`${total} encaissés pour ${m.nomComplet}${jusqua ? `, jusqu'à la réunion du ${N.dateLongue(jusqua)}` : ''}.`,
    ['Reçu', () => recu(m, faits)],
    m.telephone && [m.sansWhatsapp ? 'SMS' : 'WhatsApp', () => m.sansWhatsapp ? N.sms([m], texte) : N.whatsapp(m.telephone, m.pays, texte)],
    ['Annuler', async () => {
      for (const v of faits) await api.Cotisation.AnnulerVersement(v.id);
      annoncer(`Le paiement de ${m.nomComplet} est annulé.`);
      apres();
    }]);
  apres();
}

/** Encaisser un membre en quelques touches, d'où que l'on soit : liste de présence, recherche, réunion en cours. */
export async function encaisserRapide(m, apres) {
  if (!aRole(Role.Tresorier)) throw new N.Erreur('Seuls le trésorier et le président encaissent les cotisations.');
  const compte = await api.Cotisation.LireCompte(m.id);
  const ici = N.aujourdhui().slice(0, 7);
  const dus = compte.filter(l => l.reste > 0).sort((a, b) => iso(a).localeCompare(iso(b)));
  const payes = compte.filter(l => l.reste === 0 && l.paye > 0).map(iso).sort();
  const suivant = payes.length && payes.at(-1) >= ici ? plus(payes.at(-1), 1) : ici;
  const debut = dus.length ? iso(dus[0]) : suivant;
  const annee = Number(ici.slice(0, 4)) + 1;
  const choix = [
    ...(dus.length ? [['retard', dus.length === 1 ? `Le mois en retard (${argent(dus[0].reste)})` : `Les ${dus.length} mois en retard (${argent(dus.reduce((t, l) => t + l.reste, 0))})`]] : []),
    ['1', dus.length ? '1 mois' : `${moisDe(suivant)}`], ['2', '2 mois'], ['3', '3 mois'], ['6', '6 mois'], ['12', '12 mois'], [`a${annee}`, `Toute l'année ${annee}`]];
  const duree = champ('Combien de mois ?', { value: choix[0][0] }, { choix });
  const mode = champ('Mode', {}, { choix: N.MODES.map(x => [x, x]) });
  const reference = champ('Référence (facultatif)', { placeholder: 'Ex. : PP241223.1530.A12345', maxlength: 60 });
  const apercu = h('div.reunions-couvertes', { 'aria-live': 'polite' });
  const periode = () => {
    const v = duree.valeur;
    if (v === 'retard') return [debut, iso(dus.at(-1))];
    if (v.startsWith('a')) return [`${v.slice(1)}-01`, `${v.slice(1)}-12`];
    return [debut, plus(debut, Number(v) - 1)];
  };
  const montrer = async () => {
    reference.el.hidden = mode.valeur === 'Comptant';
    const [de, a] = periode();
    const mois = [];
    for (let x = de; x <= a && mois.length < 36; x = plus(x, 1)) mois.push(x);
    const montant = mois.reduce((t, x) => t + (compte.find(l => iso(l) === x)?.reste ?? (x > ici ? m.cotisationMensuelle : 0)), 0);
    const [d1, d2] = await Promise.all([dateReunion(de), dateReunion(a)]);
    apercu.replaceChildren(h('p', h('strong', argent(montant)), ` pour ${mois.length} ${mois.length > 1 ? 'réunions' : 'réunion'}`,
      d1 ? (mois.length > 1 ? `, de celle du ${N.dateLongue(d1)} à celle du ${N.dateLongue(d2)}.` : `, celle du ${N.dateLongue(d1)}.`) : '.'));
  };
  duree.champ.addEventListener('change', () => N.essayer(montrer));
  mode.champ.addEventListener('change', () => N.essayer(montrer));
  await montrer();
  if (!await N.formulaire(`Encaisser : ${m.nomComplet}`, [
    h('p.aide', h('span.code', m.code), dus.length ? `, ${dus.length} mois en retard.` : ', à jour : le paiement compte pour les réunions suivantes.'),
    duree.el, mode.el, reference.el, apercu], 'Encaisser')) return;
  const [de, a] = periode();
  const faits = await api.Cotisation.EncaisserPeriode(m.id, de + '-01', a + '-01', N.aujourdhui(), mode.valeur, mode.valeur === 'Comptant' ? '' : reference.valeur);
  await annoncerPaiement(m, faits, apres);
}

/** Les rappels de retard l'un après l'autre : chaque message est prêt, on l'envoie puis on passe au suivant. */
export async function relancerRetards() {
  const [retards, membres] = await Promise.all([api.Cotisation.ListerRetards(), api.Membre.Lister(false)]);
  if (!retards.length) { annoncer('Tous les membres sont à jour : personne à relancer.'); return; }
  const fiches = new Map(membres.map(m => [m.id, m]));
  let i = 0;
  const envoyes = new Set();
  const zone = h('div.relance', { 'aria-live': 'polite' });
  const texte = r => message('rappel', fiches.get(r.membreId)?.langue ?? 'fr',
    { nom: r.nomComplet, montant: somme(r.montant, session.parametres.devise), mois: r.nombreMois, groupe: session.parametres.nomGroupe });
  const afficher = () => {
    const r = retards[i], fiche = fiches.get(r.membreId) ?? {}, parSms = !!fiche.sansWhatsapp;
    const envoyer = bouton(parSms ? 'Envoyer par SMS' : 'Ouvrir WhatsApp', async () => {
      if (parSms) await N.sms([{ ...fiche, id: r.membreId }], texte(r));
      else N.whatsapp(r.telephone, r.pays, texte(r));
      envoyes.add(r.membreId);
      afficher();
    }, { genre: 'principal' });
    zone.replaceChildren(
      h('p.progression', `${i + 1} sur ${retards.length}`, envoyes.size ? ` · ${envoyes.size} ${envoyes.size > 1 ? 'envoyés' : 'envoyé'}` : ''),
      h('h3', r.nomComplet, ' ', h('span.code', r.code)),
      h('p', `${r.nombreMois} mois de retard, ${argent(r.montant)}`, envoyes.has(r.membreId) ? h('strong.bien', ' · message ouvert') : ''),
      h('pre.message-pret', texte(r)),
      h('div.boutons.gauche',
        i > 0 && bouton('Précédent', () => { i--; afficher(); }),
        envoyer,
        i < retards.length - 1 ? bouton('Suivant', () => { i++; afficher(); }) : h('span.aide', 'C\'était le dernier.')));
  };
  afficher();
  await N.fenetre('Relancer les retards', [h('p.aide', 'Pour chaque membre, le message est prêt dans sa langue. Ouvrez WhatsApp (ou envoyez le SMS), envoyez-le, puis revenez ici et touchez « Suivant ».'), zone],
    fermer => [h('button', { type: 'button', onclick: () => fermer(true) }, 'Fermer')], true);
  if (envoyes.size) annoncer(`${envoyes.size} ${envoyes.size > 1 ? 'rappels préparés' : 'rappel préparé'}.`);
}

/** Liens d'activation à tous les membres qui n'ont pas encore de mot de passe : un clic crée tous les liens, puis chaque message est prêt. */
export async function envoyerLiensActivation(liste = null) {
  liste ??= (await api.Membre.Lister(false)).filter(m => !m.aCompte && !m.dateDepart);
  if (!liste.length) { annoncer('Tous les membres ont déjà activé leur compte.'); return; }
  if (!await confirmer('Envoyer les liens d\'activation ?',
    `${liste.length} ${liste.length > 1 ? 'membres n\'ont' : 'membre n\'a'} pas encore de mot de passe. Le logiciel crée un lien personnel pour chacun, puis prépare les messages WhatsApp ou SMS l'un après l'autre, dans la langue de chacun.\n\nUn lien envoyé plus tôt et pas encore ouvert sera remplacé par le nouveau.`,
    `Créer ${liste.length} ${liste.length > 1 ? 'liens' : 'lien'}`)) return;
  const adresse = new URL('membre.html', document.baseURI).href;
  const liens = new Map();
  for (const m of liste) liens.set(m.id, `${adresse}#${await api.Membre.CreerLien(m.id)}`);
  const texte = m => message('lien', m.langue ?? 'fr', { nom: m.nomComplet, groupe: session.parametres.nomGroupe, lien: liens.get(m.id), code: m.code });
  let i = 0;
  const envoyes = new Set();
  const zone = h('div.relance', { 'aria-live': 'polite' });
  const afficher = () => {
    const m = liste[i], parSms = !!m.sansWhatsapp;
    const envoyer = bouton(parSms ? 'Envoyer par SMS' : 'Ouvrir WhatsApp', async () => {
      if (parSms) await N.sms([m], texte(m)); else N.whatsapp(m.telephone, m.pays, texte(m));
      envoyes.add(m.id);
      if (i < liste.length - 1) i++;
      afficher();
    }, { genre: 'principal' });
    zone.replaceChildren(
      h('p.progression', `${i + 1} sur ${liste.length}`, envoyes.size ? ` · ${envoyes.size} ${envoyes.size > 1 ? 'envoyés' : 'envoyé'}` : ''),
      h('h3', m.nomComplet, ' ', h('span.code', m.code)),
      h('p', m.telephone || 'Pas de numéro', envoyes.has(m.id) ? h('strong.bien', ' · message ouvert') : ''),
      h('pre.message-pret', texte(m)),
      h('div.boutons.gauche',
        i > 0 && bouton('Précédent', () => { i--; afficher(); }),
        envoyer,
        bouton('Copier le message', async () => {
          try { await navigator.clipboard.writeText(texte(m)); } catch { throw new N.Erreur('Le navigateur a refusé la copie. Sélectionnez le texte et copiez-le.'); }
          annoncer('C\'est copié.');
        }),
        i < liste.length - 1 ? bouton('Suivant', () => { i++; afficher(); }) : h('span.aide', 'C\'était le dernier.')));
  };
  afficher();
  await N.fenetre('Envoyer les liens d\'activation', [h('p.aide', 'Les liens sont créés. Pour chaque membre, touchez « Ouvrir WhatsApp », envoyez le message, puis revenez ici : le membre suivant s\'affiche. Chaque lien est personnel : ne l\'envoyez qu\'à son membre.'), zone],
    fermer => [h('button', { type: 'button', onclick: () => fermer(true) }, 'Fermer')], true);
  if (envoyes.size) annoncer(`${envoyes.size} ${envoyes.size > 1 ? 'liens envoyés' : 'lien envoyé'}.`);
  N.rafraichir();
}

/** Après « Terminer la réunion » : le rapport complet, prêt à partager au groupe WhatsApp. */
export async function apresReunion(r) {
  const presences = await api.Reunion.ListerPresences(r.id);
  const presents = presences.filter(p => p.statut === Presence.Present).length;
  const texte = `${session.parametres.nomGroupe} : rapport de la réunion du ${N.dateLongue(r.date)}. ${presents} présents sur ${presences.length}.`;
  const nom = `rapport-reunion-${r.date}.pdf`;
  const choix = await N.choisir('La réunion est terminée', `${presents} présents sur ${presences.length}. Le rapport complet est prêt : présences, argent du jour, caisse, décisions et votes.`,
    [['partager', 'Partager le rapport'], ['telecharger', 'Télécharger le PDF']], 'Plus tard');
  if (choix === 'partager') await N.partagerDocument(`rapport-reunion/${r.id}`, nom, texte);
  if (choix === 'telecharger') await N.document_(`rapport-reunion/${r.id}`, nom);
}

// ---------- Réunion en cours, étape par étape ----------

const ETAPES = ['Émargement', 'Encaissements', 'Points et votes', 'Clôture'];
const memoire = { etape: 0, reunion: null };

/** La réunion du jour (ou la dernière passée encore ouverte, ou la prochaine). */
async function reunionDuJour() {
  const jour = N.aujourdhui(), a = N.annee(jour);
  const liste = [...await api.Reunion.ListerAnnee(a - 1).catch(() => []), ...await api.Reunion.ListerAnnee(a)];
  return liste.find(r => r.date === jour && r.statut !== Statut.Annulee)
    ?? liste.filter(r => r.statut === Statut.Planifiee && r.date < jour).at(-1)
    ?? await api.Reunion.LireProchaine();
}

export async function seance(page) {
  const r = await reunionDuJour();
  if (memoire.reunion !== r.id) Object.assign(memoire, { reunion: r.id, etape: 0 });
  const jour = N.aujourdhui(), secretaire = aRole(Role.Secretaire), tresorier = aRole(Role.Tresorier);
  const saisie = secretaire && r.statut === Statut.Planifiee;
  const [presences, points, votes, membres, retards] = await Promise.all([api.Reunion.ListerPresences(r.id), api.Reunion.ListerPoints(r.id), api.Reunion.ListerVotes(r.id),
    api.Membre.Lister(false), api.Cotisation.ListerRetards()]);
  const avecPhoto = new Set(membres.filter(m => m.aPhoto).map(m => m.id));
  const apres = texte => { if (texte) annoncer(texte); N.rafraichir(); };
  const aller = i => { memoire.etape = i; N.rafraichir(); };

  const notes = presences.filter(p => p.statut !== null).length;
  const fait = [notes === presences.length && presences.length > 0, false, points.length > 0 && points.every(p => p.decision || p.discussion), r.statut === Statut.Terminee];
  const etat = r.statut === Statut.Terminee ? N.etat('Terminée', 'bien') : r.date === jour ? N.etat('Aujourd\'hui', 'moyen') : r.date > jour ? N.etat(`Dans ${N.jours(jour, r.date)} jours`, 'neutre') : N.etat('Pas encore terminée', 'mal');

  const contenu = [
    () => ongletPresences(r, presences, saisie, apres, avecPhoto, membres),
    () => encaissements(r, presences, retards, membres, tresorier),
    () => ongletPoints(r, points, votes, saisie, apres),
    () => cloture(r, presences, points, retards, secretaire)
  ][memoire.etape]();

  page.append(
    h('header.titre', h('div', h('h1', 'Réunion en cours'), h('p.aide', `${N.dateLongue(r.date)}, de 8 h 30 à 10 h${r.lieu ? `, ${r.lieu}` : ''}. `, etat)),
      h('div.boutons', h('a.bouton', { href: `#/reunions/${r.id}` }, 'Fiche complète de la réunion'),
        secretaire && r.statut === Statut.Planifiee && boutonQr(r, jour))),
    h('ol.etapes-seance', ETAPES.map((t, i) => h('li', h('button', {
      type: 'button', 'aria-current': i === memoire.etape ? 'step' : null, class: fait[i] ? 'faite' : '', onclick: () => aller(i)
    }, h('span.numero', fait[i] ? '✓' : String(i + 1)), h('span', t))))),
    h('section.etape', contenu),
    h('div.boutons.navigation-etapes',
      memoire.etape > 0 && bouton(`← ${ETAPES[memoire.etape - 1]}`, () => aller(memoire.etape - 1)),
      memoire.etape < ETAPES.length - 1 && bouton(`${ETAPES[memoire.etape + 1]} →`, () => aller(memoire.etape + 1), { genre: 'principal' })));
}

/** Étape 2 : les membres présents, avec ce qu'ils doivent ; « Encaisser » ouvre le paiement sans quitter la page. */
function encaissements(r, presences, retards, membres, tresorier) {
  const dette = new Map(retards.map(x => [x.membreId, x]));
  const fiche = new Map(membres.map(m => [m.id, m]));
  const presents = presences.filter(p => p.statut === Presence.Present);
  const autres = presences.filter(p => p.statut !== Presence.Present && dette.has(p.membreId));
  const ligne = p => {
    const d = dette.get(p.membreId), m = fiche.get(p.membreId);
    return h('li', N.vignette(p.nomComplet, m?.aPhoto ? `photos/membre/${p.membreId}` : ''),
      h('span.qui', h('a', { href: `#/membres/${p.membreId}` }, p.nomComplet), h('span.code', p.code)),
      d ? h('span.mal', `${d.nombreMois} mois de retard, ${argent(d.montant)}`) : h('span.bien', 'À jour'),
      tresorier && m && bouton(d ? 'Encaisser' : 'Payer d\'avance', () => encaisserRapide(m), { genre: d ? 'principal' : '' }));
  };
  const total = presents.reduce((t, p) => t + (dette.get(p.membreId)?.montant ?? 0), 0);
  return h('div',
    h('p.bilan', presents.length ? `${presents.length} présents · ${presents.filter(p => dette.has(p.membreId)).length} en retard · ${argent(total)} à recevoir des présents` : 'Notez d\'abord les présences (étape 1).'),
    !tresorier && h('p.aide', 'Seuls le trésorier et le président encaissent. Vous voyez ici qui est à jour.'),
    presents.length ? h('ul.presences.encaissements', presents.map(ligne)) : '',
    autres.length ? [h('h3', 'Absents en retard'), h('ul.presences.encaissements', autres.map(ligne))] : '');
}

/** Étape 4 : le bilan, puis « Terminer la réunion » et le rapport à partager. */
function cloture(r, presences, points, retards, secretaire) {
  const n = s => presences.filter(p => p.statut === s).length, reste = n(null);
  const sansDecision = points.filter(p => !p.decision).length;
  const lignes = [
    ['Présents', `${n(Presence.Present)} sur ${presences.length}`], ['Absents excusés', String(n(Presence.Excuse))], ['Absents', String(n(Presence.Absent))],
    reste ? ['Présences à noter', `${reste} (comptés absents à la clôture)`] : null,
    ['Points débattus', `${points.length}${sansDecision ? `, dont ${sansDecision} sans décision écrite` : ''}`],
    ['Membres en retard de cotisation', String(retards.length)]
  ].filter(Boolean);
  return h('div',
    h('dl.bilan-seance', lignes.map(([t, v]) => h('div', h('dt', t), h('dd', v)))),
    r.statut === Statut.Terminee
      ? h('div', h('p.bien', 'La réunion est terminée.'), h('div.boutons.gauche',
        bouton('Partager le rapport', () => N.partagerDocument(`rapport-reunion/${r.id}`, `rapport-reunion-${r.date}.pdf`,
          `${session.parametres.nomGroupe} : rapport de la réunion du ${N.dateLongue(r.date)}.`), { genre: 'principal' }),
        bouton('Télécharger le rapport (PDF)', () => N.document_(`rapport-reunion/${r.id}`, `rapport-reunion-${r.date}.pdf`)),
        bouton('Procès-verbal (PDF)', () => N.document_(`proces-verbal/${r.id}`, `proces-verbal-${r.date}.pdf`))))
      : secretaire && r.date <= N.aujourdhui()
        ? h('div.boutons.gauche', bouton('Terminer la réunion', async () => {
          if (reste && !await confirmer('Terminer la réunion ?', `${reste} ${reste > 1 ? 'membres n\'ont' : 'membre n\'a'} pas de présence notée : ils seront comptés absents.`, 'Terminer la réunion')) return;
          await api.Reunion.Terminer(r.id);
          N.rafraichir();
          await apresReunion(r);
        }, { genre: 'principal' }))
        : h('p.aide', r.date > N.aujourdhui() ? 'La réunion pourra être terminée le jour même.' : 'Le secrétaire ou le président termine la réunion.'));
}

// ---------- À faire (accueil) et compteurs du menu ----------

/** Ce qui attend chaque administrateur, selon son rôle. Chaque ligne mène au bon écran. */
export async function listeAFaire() {
  const jour = N.aujourdhui(), secretaire = aRole(Role.Secretaire), tresorier = aRole(Role.Tresorier);
  const [demandes, inscriptions, decisions, retards, prochaine, membres] = await Promise.all([
    compterDemandes(), secretaire ? api.Membre.ListerInscriptions() : [], api.Reunion.ChercherPoints('', true), api.Cotisation.ListerRetards(), api.Reunion.LireProchaine(),
    secretaire ? api.Membre.Lister(false) : []]);
  const items = [];
  const ajouter = (n, un, plusieurs, lien, action) => { if (n) items.push({ n, texte: n > 1 ? plusieurs : un, lien, action }); };
  if (prochaine.date === jour && aRole(Role.Secretaire)) items.push({ n: 0, texte: 'Réunion aujourd\'hui : ouvrir la réunion en cours', lien: '#/seance', urgent: true });
  if (tresorier) ajouter(demandes.paiements, 'paiement Orange Money à confirmer', 'paiements Orange Money à confirmer', '#/demandes');
  if (secretaire) {
    ajouter(inscriptions.length, 'inscription à valider', 'inscriptions à valider', '#/membres');
    ajouter(demandes.absences, 'absence annoncée à excuser', 'absences annoncées à excuser', '#/demandes');
    ajouter(demandes.corrections, 'correction de coordonnées à valider', 'corrections de coordonnées à valider', '#/demandes');
    const sansCompte = membres.filter(m => !m.aCompte && !m.dateDepart);
    ajouter(sansCompte.length, 'membre sans mot de passe (compte pas activé)', 'membres sans mot de passe (compte pas activé)', null, ['Envoyer les liens', () => envoyerLiensActivation(sansCompte)]);
  }
  ajouter(decisions.filter(d => d.point.echeance && d.point.echeance < jour).length, 'décision en retard', 'décisions en retard', '#/points');
  if (tresorier) ajouter(retards.length, 'membre en retard de cotisation', 'membres en retard de cotisation', null, ['Relancer', relancerRetards]);
  return { items, demandes, inscriptions: inscriptions.length };
}

export function blocAFaire({ items }) {
  return h('section.a-faire', h('h2', 'À faire'),
    items.length ? h('ul', items.map(x => h('li' + (x.urgent ? '.urgent' : ''),
      x.n ? h('span.compteur', String(x.n)) : h('span.compteur.point', '!'),
      x.lien ? h('a', { href: x.lien }, x.texte) : h('span', x.texte),
      x.action && bouton(x.action[0], x.action[1]))))
      : h('p.vide', 'Rien n\'attend : tout est à jour.'));
}
