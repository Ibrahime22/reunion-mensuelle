// Membres : liste, inscription, fiche et dossier complet.
import * as N from './noyau.js';
import { message } from './messages.js';
const { h, api, bouton, champ, tableau, etat, argent, annoncer, confirmer, session, aRole, Role } = N;

const memoire = { recherche: '', anciens: false };

export async function membres(page) {
  const peutInscrire = aRole(Role.Secretaire);
  const [liste, attente] = await Promise.all([api.Membre.Lister(memoire.anciens), peutInscrire ? api.Membre.ListerInscriptions() : []]);
  const resultats = h('div');
  const compte = h('p.aide');
  const recherche = h('input', {
    type: 'search', value: memoire.recherche, placeholder: 'Identifiant, nom, numéro, quartier…', 'aria-label': 'Rechercher un membre',
    oninput: () => { memoire.recherche = recherche.value; filtrer(); }
  });

  function filtrer() {
    const trouves = liste.filter(m => N.contient([m.code, m.nomComplet, m.nomPere, m.telephone, m.telephone.replace(/\D/g, ''), m.quartier, m.commune, m.pays].join(' '), memoire.recherche));
    compte.textContent = `${trouves.length} ${trouves.length > 1 ? 'membres' : 'membre'}`;
    resultats.replaceChildren(tableau([
      { t: '', tri: false, v: m => N.photoMembre(m) },
      { t: 'Identifiant', v: m => h('span.code', m.code) },
      { t: 'Nom', v: m => h('a', { href: `#/membres/${m.id}` }, `${m.nom} ${m.prenom}`) },
      { t: 'Numéro', v: m => m.telephone },
      { t: 'Quartier', v: m => m.quartier },
      { t: 'Commune', v: m => m.commune },
      { t: 'Pays', s: true, v: m => m.pays },
      { t: 'Cotisation', d: true, v: m => argent(m.cotisationMensuelle) },
      ...(memoire.anciens ? [{ t: 'Situation', v: m => m.dateDepart ? etat('Parti', 'neutre') : etat('Actif', 'bien') }] : [])
    ], trouves, {
      ouvrir: m => { location.hash = `#/membres/${m.id}`; },
      vide: liste.length ? 'Aucun membre ne correspond à cette recherche.' : 'Aucun membre inscrit. Commencez par « Inscrire un membre ».'
    }));
  }
  filtrer();

  page.append(
    h('header.titre', h('h1', 'Membres'), peutInscrire && h('div.boutons.gauche', bouton('Inviter à s\'inscrire', inviter),
      h('a.bouton.principal', { href: '#/inscription' }, 'Inscrire un membre'))),
    attente.length > 0 ? inscriptionsEnAttente(attente, liste) : '',
    h('div.outils', recherche, h('label.case', h('input', {
      type: 'checkbox', checked: memoire.anciens, onchange: e => { memoire.anciens = e.target.checked; N.rafraichir(); }
    }), 'Inclure les anciens')),
    resultats, compte);
}

/** Formulaire commun à l'inscription et à la modification. */
function fiche(m) {
  const nouveau = !m.id;
  const c = {
    nom: champ('Nom', { value: m.nom, required: true }),
    prenom: champ('Prénom', { value: m.prenom, required: true }),
    nomPere: champ(nouveau ? 'Nom du père' : 'Nom du père (conseillé)', { value: m.nomPere ?? '', required: nouveau, maxlength: 120 },
      { aide: 'Distingue deux membres qui portent le même nom.' }),
    telephone: champ('Numéro de téléphone', { value: m.telephone, type: 'tel', required: true }),
    quartier: champ('Quartier', { value: m.quartier, required: true }),
    commune: champ('Commune', { value: m.commune, required: true }),
    pays: champ('Pays', { value: m.pays, required: true }),
    courriel: champ('Courriel (facultatif)', { value: m.courriel, type: 'email' }),
    dateInscription: champ('Date d\'inscription', { value: m.dateInscription, type: 'date', min: '2017-01-01', max: N.aujourdhui(), required: true }),
    cotisation: champ(`Cotisation mensuelle (${session.parametres.devise})`, { value: nouveau ? '' : N.nombre(m.cotisationMensuelle), inputmode: 'numeric', required: true },
      { aide: nouveau ? 'Le montant propre à ce membre. Écrivez 0 s\'il est exempté.' : 'Un nouveau montant vaut à partir du mois en cours.' })
  };
  const sansWhatsapp = h('input', { type: 'checkbox', checked: !!m.sansWhatsapp });
  const langue = champ('Langue des messages', { value: m.langue ?? 'fr' }, { choix: [['fr', 'Français'], ['en', 'Anglais']], aide: 'Rappels, invitations, reçus et sa page personnelle.' });
  return {
    el: h('div', h('div.formulaire', Object.values(c).map(x => x.el), langue.el), h('label.case', sansWhatsapp, 'N\'a pas WhatsApp : les rappels lui sont envoyés par SMS')),
    lire() {
      if (!c.cotisation.valeur.trim()) throw new N.Erreur('Écrivez le montant de la cotisation mensuelle de ce membre (0 s\'il est exempté).');
      if (!c.dateInscription.valeur) throw new N.Erreur('Choisissez la date d\'inscription.');
      if (nouveau && !c.nomPere.valeur.trim()) throw new N.Erreur('Écrivez le nom du père : il distingue deux membres qui portent le même nom.');
      return {
        id: m.id ?? 0, nom: c.nom.valeur, prenom: c.prenom.valeur, nomPere: c.nomPere.valeur, telephone: c.telephone.valeur, courriel: c.courriel.valeur,
        quartier: c.quartier.valeur, commune: c.commune.valeur, pays: c.pays.valeur, dateInscription: c.dateInscription.valeur,
        cotisationMensuelle: N.lireMontant(c.cotisation.valeur), sansWhatsapp: sansWhatsapp.checked, langue: langue.valeur
      };
    }
  };
}

export async function inscription(page) {
  const f = fiche({ pays: 'Guinée', dateInscription: N.aujourdhui() });
  page.append(
    h('header.titre', h('h1', 'Inscrire un membre')),
    h('p.aide', 'L\'identifiant (première lettre du nom et 5 chiffres) est attribué à l\'enregistrement.'),
    f.el,
    h('div.boutons', h('a.bouton', { href: '#/membres' }, 'Retour à la liste'), bouton('Inscrire', async () => {
      const m = f.lire();
      const doublons = await api.Membre.Doublons(0, m.prenom, m.nom, m.telephone);
      if (doublons.length && !await confirmer('Déjà inscrit ?', 'Un membre a déjà ce nom ou ce numéro :\n'
        + doublons.slice(0, 5).map(d => `${d.code}  ${d.nomComplet}, ${d.telephone}${d.dateDepart ? ' (ancien membre)' : ''}`).join('\n'), 'Inscrire quand même')) return;
      const inscrit = await api.Membre.Enregistrer(m);
      annoncer(`${inscrit.nomComplet} est inscrit avec l'identifiant ${inscrit.code}.`);
      N.rafraichir(); // formulaire vide pour la personne suivante
    }, { genre: 'principal' })));
}

const dossierMemoire = {};

export async function dossier(page, id) {
  const [tous, compte, versements, presences, amendes, prets] = await Promise.all([
    api.Membre.Lister(true), api.Cotisation.LireCompte(id), api.Cotisation.ListerVersements(id), api.Membre.LirePresences(id),
    api.Caisse.ListerAmendes(id), api.Caisse.ListerPrets(id)]);
  const m = tous.find(x => x.id === id);
  if (!m) throw new N.Erreur('Ce membre n\'existe plus.');
  const dus = compte.filter(l => l.reste > 0);
  const encaisse = aRole(Role.Tresorier), modifie = aRole(Role.Secretaire);

  page.append(
    h('a.retour', { href: '#/membres' }, 'Tous les membres'),
    h('header.titre.avec-photo', h('div.photo-dossier', N.photoMembre(m, 'grande'), modifie && h('div.boutons-photo',
      bouton(m.aPhoto ? 'Changer la photo' : 'Ajouter une photo', async () => {
        const fichier = await N.choisirPhoto();
        if (!fichier) return;
        await api.Membre.ChangerPhoto(m.id, await N.reduirePhoto(fichier));
        annoncer('La photo est enregistrée.'); N.rafraichir();
      }),
      m.aPhoto && bouton('Retirer', async () => {
        if (!await confirmer('Retirer la photo ?', `La photo de ${m.nomComplet} sera supprimée.`, 'Retirer la photo', 'danger')) return;
        await api.Membre.SupprimerPhoto(m.id); N.rafraichir();
      }))),
      h('div.identite', h('h1', m.nomComplet), m.nomPere && h('p.aide', `Fils ou fille de ${m.nomPere}`),
        h('p.aide', h('span.code', m.code), `, ${m.telephone}, ${m.quartier}, ${m.commune}, ${m.pays}`),
        h('p.aide', `Inscription : ${N.dateLongue(m.dateInscription)}`, m.dateDepart && `. Départ : ${N.dateLongue(m.dateDepart)}`),
        !m.dateDepart && h('p.aide', m.aCompte ? etat('Compte activé', 'bien') : etat('Compte pas encore activé', 'neutre')))),
    h('dl.registre',
      h('div', h('dt', 'Cotisation mensuelle'), h('dd', argent(m.cotisationMensuelle))),
      h('div', h('dt', 'Reste à payer'), h('dd' + (dus.length ? '.mal' : ''), dus.length ? `${argent(dus.reduce((t, l) => t + l.reste, 0))} (${dus.length} mois)` : 'À jour')),
      h('div', h('dt', 'Total payé'), h('dd', argent(compte.reduce((t, l) => t + l.paye, 0)))),
      h('div', h('dt', 'Présences'), h('dd', `${presences.filter(p => p.statut === N.Presence.Present).length} sur ${presences.length}`)),
      amendes.some(a => a.due) && h('div', h('dt', 'Amendes dues'), h('dd.mal', argent(amendes.filter(a => a.due).reduce((t, a) => t + a.montant, 0)))),
      prets.some(p => p.reste > 0) && h('div', h('dt', 'Prêt à rembourser'), h('dd', argent(prets.reduce((t, p) => t + p.reste, 0))))),
    N.onglets([
      ['Cotisations', () => h('div', encaisse && reglerPeriode(m, dus), tableau([
        { t: 'Mois', v: l => N.MOIS[l.mois - 1] + ' ' + l.annee },
        { t: 'À payer', d: true, v: l => argent(l.du) },
        { t: 'Payé', d: true, v: l => argent(l.paye) },
        { t: 'Situation', v: l => etatCotisation(l.statut) }
      ], [...compte].reverse(), { vide: 'Aucune cotisation due pour le moment.' }))],
      ['Versements', () => tableau([
        { t: 'Date', v: v => v.date },
        { t: 'Pour le mois', v: v => N.MOIS[v.mois - 1] + ' ' + v.annee },
        { t: 'Montant', d: true, v: v => argent(v.montant) },
        { t: 'Mode', v: v => v.mode },
        { t: 'Référence', s: true, v: v => v.reference },
        { t: 'Encaissé par', s: true, v: v => v.auteur },
        { t: 'État', v: v => v.annule ? etat('Annulé', 'mal') : etat('Valide', 'bien') },
        { t: '', v: v => v.annule ? '' : [bouton('Reçu', () => recu(m, [v])), encaisse && bouton('Annuler', async () => {
          if (!await confirmer('Annuler ce versement ?', `${argent(v.montant)} pour ${N.moisAnnee(v.annee, v.mois)}.\nIl restera visible dans le dossier, mais ne comptera plus.`, 'Annuler le versement', 'danger')) return;
          await api.Cotisation.AnnulerVersement(v.id);
          N.rafraichir();
        })] }
      ], versements, { vide: 'Aucun versement.' })],
      ['Présences', () => tableau([
        { t: 'Réunion', v: p => N.dateLongue(p.date) },
        { t: 'Présence', v: p => [etat('Absent', 'mal'), etat('Présent', 'bien'), etat('Excusé', 'moyen')][p.statut] },
        { t: 'Motif', v: p => p.motif }
      ], presences, { vide: 'Aucune réunion terminée depuis son inscription.' })],
      [`Amendes (${amendes.filter(a => a.due).length})`, () => ongletAmendes(m, amendes, encaisse)],
      [`Prêts (${prets.filter(p => p.reste > 0).length})`, () => ongletPrets(m, prets, encaisse)],
      ...(!m.dateDepart && (modifie || encaisse) ? [['Accès du membre', () => pageDuMembre(m)]] : []),
      ...(modifie || encaisse ? [['Modifier la fiche', () => modifie ? modifier(m) : cotisationSeule(m)]] : [])
    ], dossierMemoire));
}

// ---------- Amendes ----------

export const etatAmende = a => a.annulee ? etat('Annulée', 'neutre') : a.payeeLe ? etat('Payée', 'bien') : etat('Due', 'mal');

/** Encaisse une amende : date et mode demandés dans une petite fenêtre. */
export async function payerAmende(a) {
  const date = champ('Payée le', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui() });
  const mode = champ('Mode', {}, { choix: N.MODES.map(x => [x, x]) });
  if (!await N.formulaire('Encaisser l\'amende', [h('p', `${a.nomComplet} : ${a.motif}, ${argent(a.montant)}.`), date.el, mode.el], 'Encaisser')) return;
  await api.Caisse.PayerAmende(a.id, date.valeur, mode.valeur);
  annoncer(`Amende de ${argent(a.montant)} encaissée.`);
  N.rafraichir();
}

export async function annulerAmende(a) {
  if (!await confirmer('Annuler cette amende ?', `${a.motif}, ${argent(a.montant)}.${a.payeeLe ? '\nElle a été payée : l\'argent sort aussi de la caisse.' : ''}`, 'Annuler l\'amende', 'danger')) return;
  await api.Caisse.AnnulerAmende(a.id);
  N.rafraichir();
}

function ongletAmendes(m, amendes, encaisse) {
  const { amendeRetard } = session.parametres;
  const motif = champ('Motif', { placeholder: 'Retard de cotisation' }), montant = champ(`Montant (${session.parametres.devise})`, { inputmode: 'numeric', value: amendeRetard ? N.nombre(amendeRetard) : '' });
  return h('div',
    encaisse && !m.dateDepart && h('section.bloc', h('h2', 'Donner une amende'), h('div.ligne', motif.el, montant.el, bouton('Ajouter l\'amende', async () => {
      await api.Caisse.AjouterAmende(m.id, N.aujourdhui(), motif.valeur, N.lireMontant(montant.valeur)); annoncer('L\'amende est ajoutée.'); N.rafraichir();
    }, { genre: 'principal' }))),
    tableau([
      { t: 'Date', v: a => a.date }, { t: 'Motif', v: a => a.motif }, { t: 'Montant', d: true, v: a => argent(a.montant) },
      { t: 'État', v: etatAmende }, { t: 'Payée le', s: true, v: a => a.payeeLe ?? '' },
      { t: '', tri: false, v: a => encaisse && !a.annulee && [a.due && bouton('Encaisser', () => payerAmende(a), { genre: 'principal' }), bouton('Annuler', () => annulerAmende(a))] }
    ], amendes, { vide: session.parametres.amendeAbsence ? 'Aucune amende.' : 'Aucune amende. Le montant des amendes se règle dans Paramètres.' }));
}

// ---------- Prêts ----------

function ongletPrets(m, prets, encaisse) {
  const montant = champ(`Montant prêté (${session.parametres.devise})`, { inputmode: 'numeric' });
  const mois = champ('Remboursé en (mois)', { value: '6', inputmode: 'numeric' });
  const date = champ('Date du prêt', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui() });
  const motif = champ('Motif', { placeholder: 'Frais de scolarité' });
  const pret = p => {
    const prochaine = p.echeancier.find(e => !e.reglee);
    const verse = champ('Montant remboursé', { inputmode: 'numeric', value: prochaine ? N.nombre(prochaine.montant - prochaine.paye) : '' });
    const le = champ('Le', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui(), min: p.date });
    return h('section.bloc.pret',
      h('header.entete-pret', h('h2', `${argent(p.montant)} le ${p.date}`), p.annule ? etat('Annulé', 'neutre') : p.solde ? etat('Remboursé', 'bien') : etat(`Reste ${argent(p.reste)}`, 'moyen')),
      h('p.aide', `${p.motif}. Remboursement en ${p.nombreMois} mois${prochaine && !p.annule ? `, prochaine échéance : ${N.moisAnnee(prochaine.annee, prochaine.mois)}, ${argent(prochaine.montant - prochaine.paye)}` : ''}.`),
      tableau([
        { t: 'Échéance', tri: e => e.annee * 100 + e.mois, v: e => `${N.MOIS[e.mois - 1]} ${e.annee}` },
        { t: 'À rembourser', d: true, v: e => argent(e.montant) }, { t: 'Remboursé', d: true, v: e => argent(e.paye) },
        { t: 'Situation', v: e => e.reglee ? etat('Réglée', 'bien') : e.paye > 0 ? etat('Partielle', 'moyen') : `${e.annee}-${String(e.mois).padStart(2, '0')}` < N.aujourdhui().slice(0, 7) ? etat('En retard', 'mal') : etat('À venir', 'neutre') }
      ], p.echeancier),
      encaisse && !p.annule && !p.solde && h('div.ligne', verse.el, le.el, bouton('Enregistrer le remboursement', async () => {
        await api.Caisse.Rembourser(p.id, le.valeur, N.lireMontant(verse.valeur)); annoncer('Le remboursement est enregistré.'); N.rafraichir();
      }, { genre: 'principal' }),
        p.remboursements.length === 0 && bouton('Annuler le prêt', async () => {
          if (!await confirmer('Annuler ce prêt ?', `${argent(p.montant)} retournent dans la caisse.`, 'Annuler le prêt', 'danger')) return;
          await api.Caisse.AnnulerPret(p.id); N.rafraichir();
        })));
  };
  return h('div',
    encaisse && !m.dateDepart && h('details.bloc', h('summary', 'Accorder un prêt'), h('div.ligne', montant.el, mois.el, date.el, motif.el),
      h('p.aide', 'L\'argent prêté sort de la caisse. Les échéances commencent le mois suivant.'),
      h('div.boutons.gauche', bouton('Accorder le prêt', async () => {
        const n = Number(mois.valeur);
        if (!Number.isInteger(n)) throw new N.Erreur('Écrivez le nombre de mois, par exemple 6.');
        await api.Caisse.AccorderPret(m.id, date.valeur, N.lireMontant(montant.valeur), n, motif.valeur); annoncer('Le prêt est enregistré.'); N.rafraichir();
      }, { genre: 'principal' }))),
    prets.length ? prets.map(pret) : h('p.vide', 'Aucun prêt.'));
}

export const etatCotisation = s => etat(s, { 'Payée': 'bien', 'Partielle': 'moyen', 'Non payée': 'mal' }[s] ?? 'neutre');

const recu = (m, versements) => N.document_(`recu/${m.id}?versements=${versements.map(v => v.id).join(',')}`, `recu-${String(versements[0].id).padStart(6, '0')}-${m.code}.pdf`);

function reglerPeriode(m, dus) {
  const ici = N.aujourdhui().slice(0, 7), debut = session.parametres.premiereUtilisation.slice(0, 7);
  const premier = dus[0] ? `${dus[0].annee}-${String(dus[0].mois).padStart(2, '0')}` : ici;
  // Deux listes plutôt qu'un champ « mois », que Safari et Firefox sur ordinateur ne proposent pas.
  const choix = [];
  for (let [a, x] = debut.split('-').map(Number); `${a}-${String(x).padStart(2, '0')}` <= `${Number(ici.slice(0, 4)) + 2}-${ici.slice(5)}`; x === 12 ? (a++, x = 1) : x++)
    choix.push([`${a}-${String(x).padStart(2, '0')}`, `${N.MOIS[x - 1]} ${a}`]);
  const de = champ('Du mois de', { value: premier }, { choix }), a = champ('Au mois de', { value: ici }, { choix });
  const date = champ('Payé le', { type: 'date', value: N.aujourdhui(), max: N.aujourdhui() });
  const mode = champ('Mode', {}, { choix: N.MODES.map(x => [x, x]) });
  const reference = champ('Référence (facultatif)', { placeholder: 'Ex. : PP241223.1530.A12345', maxlength: 60 });
  const montrer = () => { reference.el.hidden = mode.valeur === 'Comptant'; };
  mode.champ.addEventListener('change', montrer); montrer();
  return h('section.bloc', h('h2', 'Encaisser un ou plusieurs mois complets'), h('div.ligne', de.el, a.el, date.el, mode.el, reference.el,
    bouton('Encaisser', async () => {
      const faits = await api.Cotisation.EncaisserPeriode(m.id, de.valeur + '-01', a.valeur + '-01', date.valeur, mode.valeur, mode.valeur === 'Comptant' ? '' : reference.valeur);
      const total = argent(faits.reduce((t, v) => t + v.montant, 0));
      if (await confirmer('Paiement enregistré', `${total} pour ${faits.length} mois.`, 'Créer le reçu')) await recu(m, faits);
      N.rafraichir();
    }, { genre: 'principal' })),
    h('p.aide', 'Pour Orange Money ou Mobile Money, recopiez la référence de la transaction (dans le SMS de confirmation) : une même référence ne peut pas être encaissée deux fois.'));
}

function modifier(m) {
  const f = fiche(m);
  const suppression = h('div');
  // Seulement pour une personne inscrite par erreur : sans paiement, présence, amende, prêt, don ni vote.
  N.essayer(async () => {
    if (await api.Membre.LireBlocageSuppression(m.id)) return;
    suppression.replaceChildren(h('section.bloc.attention', h('h2', 'Inscrit par erreur ?'),
      h('p.aide', `${m.nomComplet} n'a encore aucun historique : son inscription peut être supprimée. Le journal garde la trace de la suppression.`),
      h('div.boutons.gauche', bouton('Supprimer l\'inscription', async () => {
        if (!await confirmer('Supprimer cette inscription ?', `${m.code} ${m.nomComplet} disparaîtra de la liste des membres. À faire seulement pour une inscription faite par erreur.`, 'Supprimer l\'inscription', 'danger')) return;
        await api.Membre.SupprimerInscription(m.id);
        annoncer(`L'inscription de ${m.nomComplet} est supprimée.`);
        location.hash = '#/membres';
      }, { genre: 'danger' }))));
  });
  return h('div', f.el, suppression, h('div.boutons',
    m.dateDepart
      ? bouton('Réintégrer le membre', async () => { await api.Membre.Reintegrer(m.id); annoncer(`${m.nomComplet} est de nouveau membre.`); N.rafraichir(); })
      : bouton('Marquer comme parti', async () => {
        if (!await confirmer(`${m.nomComplet} quitte le groupe ?`, 'Ses présences et ses cotisations passées sont conservées.', 'Marquer comme parti', 'danger')) return;
        await api.Membre.MarquerDepart(m.id);
        N.rafraichir();
      }),
    bouton('Enregistrer', async () => { await api.Membre.Enregistrer(f.lire()); annoncer('La fiche est enregistrée.'); N.rafraichir(); }, { genre: 'principal' })));
}

/** Espace du membre : lien d'activation, compte et mot de passe. Le code du lien est après le # : il ne passe jamais dans les journaux du serveur. */
function pageDuMembre(m) {
  const resultat = h('div');
  const adresse = new URL('membre.html', document.baseURI).href;
  const envoyer = (texte, libelle = 'Envoyer') => m.sansWhatsapp
    ? bouton(`${libelle} par SMS`, () => N.sms([m], texte), { genre: 'principal' })
    : bouton(`${libelle} par WhatsApp`, () => N.whatsapp(m.telephone, m.pays, texte), { genre: 'principal' });
  const copier = (valeur, quoi) => bouton(`Copier ${quoi}`, async () => {
    try { await navigator.clipboard.writeText(valeur); } catch { throw new N.Erreur('Le navigateur a refusé la copie. Sélectionnez le texte et copiez-le.'); }
    annoncer('C\'est copié.');
  });
  return h('div',
    h('section.bloc', h('h2', m.aCompte ? 'Compte activé' : 'Compte pas encore activé'),
      h('p', m.aCompte
        ? `${m.nomComplet} se connecte à son espace avec son identifiant ${m.code} et le mot de passe qu'il a choisi, depuis n'importe quel téléphone.`
        : `${m.nomComplet} n'a pas encore choisi de mot de passe. Envoyez-lui son lien personnel : en l'ouvrant, il crée son mot de passe, puis il se connecte avec son identifiant ${m.code}.`),
      h('p.aide', 'Dans son espace, il voit ses cotisations, ses présences, les annonces, les collectes et les documents ; il vote, émarge par code QR, déclare ses paiements Orange Money et prévient de ses absences. Ses autres demandes passent par le bureau.')),
    h('div.boutons.gauche',
      bouton(m.aCompte ? 'Créer un nouveau lien' : 'Créer le lien d\'activation', async () => {
        const lien = `${adresse}#${await api.Membre.CreerLien(m.id)}`;
        const texte = message('lien', m.langue, { nom: m.nomComplet, groupe: session.parametres.nomGroupe, lien, code: m.code });
        resultat.replaceChildren(h('section.bloc', h('h2', 'Lien à envoyer'), h('input', { value: lien, readonly: true, 'aria-label': 'Lien personnel', onfocus: e => e.target.select() }),
          h('p.aide', 'Envoyez-le maintenant : il ne sera plus affiché. L\'ancien lien, s\'il y en avait un, ne fonctionne plus.'),
          h('div.boutons.gauche', envoyer(texte), copier(lien, 'le lien'))));
      }, { genre: 'principal' }),
      aRole(Role.President) && bouton('Donner un nouveau mot de passe', async () => {
        if (!await confirmer('Nouveau mot de passe ?', `${m.nomComplet} recevra un mot de passe provisoire. Ses téléphones déjà connectés seront déconnectés ; il choisira ensuite son propre mot de passe.`, 'Créer le mot de passe')) return;
        const motDePasse = await api.Membre.ReinitialiserMotDePasse(m.id);
        const texte = message('motDePasse', m.langue, { nom: m.nomComplet, groupe: session.parametres.nomGroupe, code: m.code, motDePasse, lien: adresse });
        resultat.replaceChildren(h('section.bloc', h('h2', 'Mot de passe provisoire'),
          h('dl.registre', h('div', h('dt', 'Identifiant'), h('dd.code', m.code)), h('div', h('dt', 'Mot de passe'), h('dd.code', { translate: 'no' }, motDePasse))),
          h('p.aide', 'Donnez-le-lui maintenant (en personne, par WhatsApp ou par SMS) : il ne sera plus affiché.'),
          h('div.boutons.gauche', envoyer(texte), copier(motDePasse, 'le mot de passe'))));
      }),
      bouton('Fermer le lien personnel', async () => {
        if (!await confirmer('Fermer le lien ?', 'Le lien déjà envoyé ne fonctionnera plus. Son mot de passe, s\'il en a un, continue de fonctionner.', 'Fermer le lien', 'danger')) return;
        await api.Membre.SupprimerLien(m.id);
        resultat.replaceChildren();
        annoncer('Le lien est fermé.');
      })),
    !aRole(Role.President) && h('p.aide', 'Mot de passe oublié ? Seul le président peut lui en donner un nouveau.'),
    resultat);
}

// ---------- Inscription par lien ----------

/** Crée un lien d'inscription et l'envoie par WhatsApp ou par SMS à la personne invitée. */
async function inviter() {
  const nom = champ('Nom de la personne (facultatif)', { autocomplete: 'off' });
  const telephone = champ('Numéro de téléphone', { type: 'tel', placeholder: '+224 6xx xx xx xx' });
  const langue = champ('Langue du message', { value: 'fr' }, { choix: [['fr', 'Français'], ['en', 'Anglais']] });
  const sansWa = h('input', { type: 'checkbox' });
  if (!await N.formulaire('Inviter à s\'inscrire', [
    h('p.aide', 'La personne reçoit un lien sur son téléphone. Elle remplit elle-même sa fiche (avec le nom de son père et sa photo), choisit son mot de passe et reçoit tout de suite son identifiant. Son inscription attend ensuite votre validation.'),
    nom.el, telephone.el, langue.el, h('label.case', sansWa, 'N\'a pas WhatsApp : envoyer par SMS')], 'Créer le lien')) return;
  const invitation = await api.Membre.Inviter(nom.valeur, telephone.valeur);
  const lien = `${new URL('membre.html', document.baseURI)}#i=${invitation.lien}`;
  const texte = message('inscription', langue.valeur, { nom: nom.valeur.trim(), groupe: session.parametres.nomGroupe, lien });
  const personne = { id: 0, nomComplet: nom.valeur.trim() || invitation.telephone, telephone: invitation.telephone, pays: 'Guinée' };
  await N.fenetre('Lien d\'inscription', [
    h('p', `Lien valable jusqu'au ${N.dateLongue(invitation.expire)}, pour une seule inscription.`),
    h('input', { value: lien, readonly: true, 'aria-label': 'Lien d\'inscription', onfocus: e => e.target.select() }),
    h('p.aide', 'Envoyez-le maintenant : il ne sera plus affiché.')
  ], fermer => [
    h('button', { type: 'button', onclick: async () => { try { await navigator.clipboard.writeText(texte); annoncer('Le message est copié.'); } catch { /* copie refusée */ } } }, 'Copier le message'),
    sansWa.checked
      ? h('button.principal', { type: 'button', onclick: () => N.essayer(async () => { await N.sms([personne], texte); fermer(true); }) }, 'Envoyer par SMS')
      : h('button.principal', { type: 'button', onclick: () => N.essayer(async () => { N.whatsapp(personne.telephone, personne.pays, texte); fermer(true); }) }, 'Envoyer par WhatsApp')
  ]);
}

/** Inscriptions faites par les personnes elles-mêmes, à accepter ou refuser. */
function inscriptionsEnAttente(attente, membresActuels) {
  // Montant proposé : la cotisation la plus fréquente parmi les membres actifs.
  const frequences = new Map();
  for (const m of membresActuels.filter(x => !x.dateDepart)) frequences.set(m.cotisationMensuelle, (frequences.get(m.cotisationMensuelle) ?? 0) + 1);
  const habituelle = [...frequences].sort((a, b) => b[1] - a[1])[0]?.[0] ?? 0;
  return h('section.bloc.attention.inscriptions', h('h2', attente.length > 1 ? `Inscriptions à valider (${attente.length})` : 'Inscription à valider'),
    h('p.aide', 'Ces personnes se sont inscrites avec le lien reçu sur leur téléphone. Vérifiez qu\'elles font bien partie du groupe avant d\'accepter.'),
    h('ul.liste-inscriptions', attente.map(i => h('li',
      N.vignette(i.nomComplet, i.aPhoto ? `photos/inscription/${i.id}` : '', 'moyenne'),
      h('div.qui-inscrit', h('strong', i.nomComplet), h('span', `Fils ou fille de ${i.nomPere}`),
        h('span.aide', h('span.code', i.code), `, ${i.telephone}, ${i.quartier}, ${i.commune}, ${i.pays}${i.courriel ? ', ' + i.courriel : ''}`),
        h('span.aide', `Inscrit le ${N.heure(i.quand)}${i.langue === 'en' ? ', messages en anglais' : ''}${i.sansWhatsapp ? ', pas de WhatsApp' : ''}`)),
      h('div.boutons.gauche',
        bouton('Accepter', async () => {
          const doublons = await api.Membre.Doublons(0, i.prenom, i.nom, i.telephone);
          const cotisation = champ(`Cotisation mensuelle (${session.parametres.devise})`, { value: N.nombre(habituelle), inputmode: 'numeric' }, { aide: 'Écrivez 0 s\'il est exempté.' });
          if (!await N.formulaire(`Accepter l'inscription de ${i.nomComplet} ?`, [
            h('p', `Identifiant ${i.code}. Il pourra se connecter tout de suite avec le mot de passe qu'il a choisi.`),
            doublons.length > 0 && h('p.mal', 'Attention, même nom qu\'un membre déjà inscrit : ', doublons.slice(0, 3).map(d => `${d.code} ${d.nomComplet}${d.nomPere ? ` (fils/fille de ${d.nomPere})` : ''}`).join(', '), '.'),
            cotisation.el], 'Accepter l\'inscription')) return;
          const m = await api.Membre.AccepterInscription(i.id, N.lireMontant(cotisation.valeur));
          annoncer(`${m.nomComplet} est membre, avec l'identifiant ${m.code}.`);
          N.rafraichir();
        }, { genre: 'principal' }),
        bouton('Refuser', async () => {
          const motif = champ('Motif (facultatif)', { placeholder: 'Personne inconnue du bureau' });
          if (!await N.formulaire(`Refuser l'inscription de ${i.nomComplet} ?`, [h('p', 'Son identifiant et son mot de passe ne fonctionneront pas.'), motif.el], 'Refuser l\'inscription')) return;
          await api.Membre.RefuserInscription(i.id, motif.valeur);
          N.rafraichir();
        }))))));
}

function cotisationSeule(m) {
  const c = champ(`Cotisation mensuelle (${session.parametres.devise})`, { value: N.nombre(m.cotisationMensuelle), inputmode: 'numeric' }, { aide: 'Le nouveau montant vaut à partir du mois en cours.' });
  return h('div', h('div.formulaire', c.el), h('div.boutons', bouton('Enregistrer la cotisation', async () => {
    await api.Membre.ModifierCotisation(m.id, N.lireMontant(c.valeur));
    annoncer('La cotisation est enregistrée.');
    N.rafraichir();
  }, { genre: 'principal' })));
}
