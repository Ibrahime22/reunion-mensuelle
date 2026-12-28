// Cotisations et caisse.
import * as N from './noyau.js';
import { relancerRetards } from './seance.js';
import { graphique, LEGENDE_COTISATIONS, LEGENDE_CAISSE } from './graphique.js';
import { etatCotisation, payerAmende, etatAmende } from './membres.js';
import { message, somme } from './messages.js';
import { ongletCollectes } from './collectes.js';

/** Catégories proposées (on peut en écrire d'autres) ; les mêmes que Categories.Proposees du serveur. */
export const CATEGORIES = ['Fêtes et cérémonies', 'Aides aux membres', 'Matériel', 'Location de salle', 'Transport', 'Communication', 'Prêts', 'Remboursements de prêts', 'Amendes', 'Collectes', 'Dons reçus', 'Autre'];
const listeCategories = id => h('datalist', { id }, CATEGORIES.map(c => h('option', { value: c })));
const { h, api, bouton, champ, tableau, etat, argent, annoncer, confirmer, session, aRole, Role } = N;

const premiereAnnee = () => N.annee(session.parametres.premiereUtilisation);
const memoire = { annee: null, mois: null, recherche: '', date: null, mode: N.MODES[0] };

/** Ouvre la liste des paiements d'un mois (depuis un graphique). */
export function allerAuMois(annee, mois) {
  Object.assign(memoire, { annee, mois, onglet: 0 });
  if (location.hash === '#/cotisations') N.rafraichir(); else location.hash = '#/cotisations';
}

export const barresCotisations = totaux => totaux.map(t => ({
  libelle: N.MOIS_COURTS[t.mois - 1], titre: N.MOIS[t.mois - 1], valeur: t.collecte, cible: t.attendu,
  lignes: [`Collecté : ${argent(t.collecte)}`, `Attendu : ${argent(t.attendu)}`]
}));

export async function cotisations(page) {
  const jour = N.aujourdhui(), ecrit = aRole(Role.Tresorier);
  memoire.annee ??= N.annee(jour);
  memoire.mois ??= N.moisDe(jour);
  memoire.date ??= jour;
  const [lignes, totaux, retards, sansWa] = await Promise.all([
    api.Cotisation.ListerMois(memoire.annee, memoire.mois), api.Cotisation.ListerTotaux(memoire.annee), api.Cotisation.ListerRetards(), N.sansWhatsapp()]);
  const total = totaux[memoire.mois - 1];

  const paiements = () => {
    const resultats = h('div');
    const mois = champ('Mois', { value: String(memoire.mois), onchange: () => { memoire.mois = Number(mois.valeur); N.rafraichir(); } }, { choix: N.MOIS.map((m, i) => [String(i + 1), `${m} ${memoire.annee}`]) });
    const recherche = champ('Rechercher', { type: 'search', value: memoire.recherche, placeholder: 'Identifiant ou nom', oninput: () => { memoire.recherche = recherche.valeur; filtrer(); } });
    const date = champ('Payé le', { type: 'date', value: memoire.date, max: jour, onchange: () => { memoire.date = date.valeur; } });
    const mode = champ('Mode', { value: memoire.mode, onchange: () => { memoire.mode = mode.valeur; } }, { choix: N.MODES.map(x => [x, x]) });
    const encaisser = l => {
      if (!ecrit || l.reste === 0) return '';
      const montant = h('input', { value: N.nombre(l.reste), inputmode: 'numeric', 'aria-label': `Montant versé par ${l.nomComplet}` });
      return h('span.encaisser', montant, bouton('Encaisser', async () => {
        if (!date.valeur) throw new N.Erreur('Choisissez la date du paiement.');
        const v = await api.Cotisation.Verser(l.membreId, memoire.annee, memoire.mois, N.lireMontant(montant.value), date.valeur, mode.valeur);
        annoncer(`${argent(v.montant)} encaissés pour ${l.nomComplet}.`, ['Annuler', async () => {
          await api.Cotisation.AnnulerVersement(v.id); annoncer(`Le paiement de ${l.nomComplet} est annulé.`); N.rafraichir();
        }]);
        N.rafraichir();
      }));
    };
    const filtrer = () => resultats.replaceChildren(tableau([
      { t: 'Identifiant', s: true, v: l => h('span.code', l.code) },
      { t: 'Membre', v: l => h('a', { href: `#/membres/${l.membreId}` }, l.nomComplet) },
      { t: 'À payer', d: true, v: l => argent(l.du) },
      { t: 'Payé', d: true, v: l => argent(l.paye) },
      { t: 'Reste', d: true, s: true, v: l => l.reste ? argent(l.reste) : '–' },
      { t: 'Situation', v: l => etatCotisation(l.statut) },
      { t: '', v: encaisser }
    ], lignes.filter(l => N.contient(`${l.code} ${l.nomComplet}`, memoire.recherche)), {
      vide: lignes.length ? 'Aucun membre ne correspond à cette recherche.' : 'Aucune cotisation due pour ce mois.'
    }));
    filtrer();
    return h('div', h('div.ligne', mois.el, recherche.el, ecrit && [date.el, mode.el]),
      h('dl.registre',
        h('div', h('dt', 'Somme cotisée'), h('dd', argent(total.collecte))),
        h('div', h('dt', 'Somme attendue'), h('dd', argent(total.attendu))),
        h('div', h('dt', 'Reste à recevoir'), h('dd', argent(lignes.reduce((t, l) => t + l.reste, 0))))),
      resultats);
  };

  page.append(
    h('header.titre', h('h1', 'Cotisations'), h('div.boutons', bouton('Exporter l\'année (Excel)', () => N.document_(`classeur/${memoire.annee}`, `reunion-${memoire.annee}.xlsx`)),
      N.choixAnnee(memoire.annee, premiereAnnee(), N.annee(jour) + 2, a => { memoire.annee = a; N.rafraichir(); }))),
    N.onglets([
      ['Paiements du mois', paiements],
      ['Graphique de l\'année', () => h('div.cote',
        graphique(barresCotisations(totaux), { titre: `Somme cotisée par mois en ${memoire.annee} : ${argent(totaux.reduce((t, x) => t + x.collecte, 0))}`, legende: LEGENDE_COTISATIONS, hauteur: 340,
          ouvrir: (_, i) => allerAuMois(memoire.annee, i + 1), aide: 'Cliquez sur un mois pour voir qui a payé.' }),
        tableau([
          { t: 'Mois', v: t => N.MOIS[t.mois - 1] }, { t: 'Collecté', d: true, v: t => argent(t.collecte) }, { t: 'Attendu', d: true, v: t => argent(t.attendu) }
        ], totaux))],
      [`Retards (${retards.length})`, () => h('div',
        h('p.aide', retards.length ? `Total à recevoir : ${argent(retards.reduce((t, r) => t + r.montant, 0))}. « Rappel WhatsApp » ouvre un message déjà écrit : relisez-le, puis envoyez-le. Pour un membre sans WhatsApp, le rappel part par SMS.` : 'Tous les membres sont à jour.'),
        retards.length > 1 && h('div.boutons.gauche', bouton(`Relancer les ${retards.length} retards, l'un après l'autre`, relancerRetards, { genre: 'principal' })),
        retards.length ? tableau([
          { t: 'Identifiant', v: r => h('span.code', r.code) },
          { t: 'Membre', v: r => h('a', { href: `#/membres/${r.membreId}` }, r.nomComplet) },
          { t: 'Numéro', v: r => r.telephone },
          { t: 'Mois en retard', d: true, v: r => String(r.nombreMois) },
          { t: 'Reste à payer', d: true, v: r => argent(r.montant) },
          { t: 'Amende', tri: false, v: r => ecrit && session.parametres.amendeRetard > 0 && bouton(`Amende ${argent(session.parametres.amendeRetard)}`, async () => {
            if (!await confirmer('Donner une amende de retard ?', `${r.nomComplet} : ${argent(session.parametres.amendeRetard)} pour ${r.nombreMois} mois de retard.`, 'Donner l\'amende')) return;
            await api.Caisse.AjouterAmende(r.membreId, N.aujourdhui(), `Retard de cotisation (${r.nombreMois} mois)`, session.parametres.amendeRetard);
            annoncer('L\'amende est ajoutée au compte du membre.');
          }) },
          { t: '', tri: false, v: r => N.boutonRappel({ ...r, id: r.membreId }, sansWa,
            message('rappel', N.langueDe(r.membreId), { nom: r.nomComplet, montant: somme(r.montant, session.parametres.devise), mois: r.nombreMois, groupe: session.parametres.nomGroupe })) }
        ], retards) : '')]
    ], memoire));
}

// ---------- Budget par catégorie ----------

async function chargerDans(bloc, produire) {
  bloc.replaceChildren(h('p.aide', '…'));
  await N.essayer(async () => bloc.replaceChildren(await produire()));
}

function ongletBudget(annee, ecrit, navigation) {
  const bloc = h('div');
  chargerDans(bloc, async () => {
    const lignes = await api.Caisse.ListerBudget(annee);
    const total = lignes.reduce((t, l) => ({ prevu: t.prevu + l.prevu, depense: t.depense + l.depense }), { prevu: 0, depense: 0 });
    const categorie = champ('Catégorie', { list: 'categories-budget', placeholder: 'Fêtes et cérémonies' });
    const montant = champ(`Budget de l'année (${session.parametres.devise})`, { inputmode: 'numeric' });
    const jauge = l => {
      if (!l.prevu) return '';
      const p = Math.round(l.depense / l.prevu * 100);
      // La largeur passe par le style de l'élément (le site interdit les styles écrits dans la page).
      const barre = h('i' + (p > 100 ? '.depasse' : p > 85 ? '.presque' : ''));
      barre.style.width = `${Math.min(100, p)}%`;
      return h('span.jauge', { role: 'img', 'aria-label': `${p} % du budget utilisé` }, h('span.piste', barre), h('b', `${p} %`));
    };
    return h('div', listeCategories('categories-budget'),
      h('div.outils', h('p.aide', 'Prévoyez ce que chaque activité peut coûter dans l\'année. Les dépenses sont rangées par la catégorie choisie dans « Opérations ».'), navigation()),
      h('dl.registre',
        h('div', h('dt', 'Budget prévu'), h('dd', argent(total.prevu))),
        h('div', h('dt', 'Dépensé'), h('dd', argent(total.depense))),
        h('div', h('dt', 'Reste du budget'), h('dd' + (total.prevu - total.depense < 0 ? '.mal' : ''), argent(total.prevu - total.depense)))),
      tableau([
        { t: 'Catégorie', tri: l => l.categorie, v: l => l.categorie || h('em', 'À classer') },
        { t: 'Budget prévu', d: true, tri: l => l.prevu, v: l => ecrit && l.categorie ? h('input.montant-budget', {
          value: l.prevu ? N.nombre(l.prevu) : '', inputmode: 'numeric', 'aria-label': `Budget prévu : ${l.categorie}`,
          onchange: e => N.essayer(async () => { await api.Caisse.FixerBudget(annee, l.categorie, N.lireMontant(e.target.value || '0')); annoncer('Le budget est enregistré.'); N.rafraichir(); })
        }) : argent(l.prevu) },
        { t: 'Dépensé', d: true, tri: l => l.depense, v: l => argent(l.depense) },
        { t: 'Reste', d: true, tri: l => l.reste, v: l => l.prevu ? h('span' + (l.reste < 0 ? '.mal' : ''), argent(l.reste)) : '–' },
        { t: 'Utilisé', tri: l => l.part ?? -1, v: jauge }
      ], lignes, { vide: `Aucun budget ni dépense en ${annee}.` }),
      ecrit && h('section.bloc', h('h2', 'Ajouter un budget'), h('div.ligne', categorie.el, montant.el, bouton('Enregistrer', async () => {
        await api.Caisse.FixerBudget(annee, categorie.valeur, N.lireMontant(montant.valeur)); annoncer('Le budget est enregistré.'); N.rafraichir();
      }, { genre: 'principal' }))));
  });
  return bloc;
}

// ---------- Amendes et prêts de tous les membres ----------

function ongletAmendesPrets(ecrit) {
  const bloc = h('div');
  chargerDans(bloc, async () => {
    const [amendes, prets] = await Promise.all([api.Caisse.ListerAmendes(0), api.Caisse.ListerPrets(0)]);
    const dues = amendes.filter(a => a.due), enCours = prets.filter(p => p.reste > 0);
    const membre = (id, nom) => h('a', { href: `#/membres/${id}` }, nom);
    return h('div',
      h('dl.registre',
        h('div', h('dt', 'Amendes dues'), h('dd', argent(dues.reduce((t, a) => t + a.montant, 0)))),
        h('div', h('dt', 'Amendes payées'), h('dd', argent(amendes.filter(a => a.payeeLe && !a.annulee).reduce((t, a) => t + a.montant, 0)))),
        h('div', h('dt', 'Prêts à rembourser'), h('dd', argent(enCours.reduce((t, p) => t + p.reste, 0))))),
      h('h2.sous-titre', `Amendes dues (${dues.length})`),
      tableau([
        { t: 'Membre', v: a => membre(a.membreId, a.nomComplet) }, { t: 'Date', v: a => a.date }, { t: 'Motif', v: a => a.motif },
        { t: 'Montant', d: true, v: a => argent(a.montant) }, { t: 'État', v: etatAmende },
        { t: '', tri: false, v: a => ecrit && bouton('Encaisser', () => payerAmende(a), { genre: 'principal' }) }
      ], dues, { vide: session.parametres.amendeAbsence || session.parametres.amendeRetard ? 'Aucune amende due.' : 'Aucune amende due. Le montant des amendes se règle dans Paramètres (président).' }),
      h('h2.sous-titre', `Prêts en cours (${enCours.length})`),
      tableau([
        { t: 'Membre', v: p => membre(p.membreId, p.nomComplet) }, { t: 'Prêté le', v: p => p.date }, { t: 'Montant', d: true, v: p => argent(p.montant) },
        { t: 'Reste', d: true, v: p => argent(p.reste) },
        { t: 'Prochaine échéance', v: p => { const e = p.echeancier.find(x => !x.reglee); if (!e) return ''; const retard = `${e.annee}-${String(e.mois).padStart(2, '0')}` < N.aujourdhui().slice(0, 7);
          return [`${N.moisAnnee(e.annee, e.mois)}, ${argent(e.montant - e.paye)} `, retard && etat('En retard', 'mal')]; } }
      ], enCours, { vide: 'Aucun prêt en cours. Un prêt s\'accorde depuis le dossier du membre, onglet « Prêts ».' }));
  });
  return bloc;
}

// ---------- Caisse ----------

const lireFichier = f => new Promise((ok, non) => { const l = new FileReader(); l.onload = () => ok(l.result); l.onerror = non; l.readAsDataURL(f); });

/** Photo réduite à 1600 pixels au plus (JPEG) : assez nette pour lire une facture, et légère. */
async function photoReduite(fichier) {
  const image = new Image();
  image.src = await lireFichier(fichier);
  await image.decode().catch(() => { throw new N.Erreur('Cette image ne peut pas être lue. Choisissez une photo JPEG ou PNG.'); });
  const echelle = Math.min(1, 1600 / Math.max(image.naturalWidth, image.naturalHeight));
  const toile = h('canvas', { width: Math.round(image.naturalWidth * echelle), height: Math.round(image.naturalHeight * echelle) });
  toile.getContext('2d').drawImage(image, 0, 0, toile.width, toile.height);
  const url = toile.toDataURL('image/jpeg', 0.82);
  return { type: 'image/jpeg', donnees: url.slice(url.indexOf(',') + 1) };
}

/** Facture d'une opération : la voir, en joindre une (photo ou PDF), la retirer. */
function facture(o, ecrit) {
  const choix = h('input', { type: 'file', accept: 'image/*,application/pdf', hidden: true });
  choix.addEventListener('change', () => N.essayer(async () => {
    const f = choix.files[0];
    choix.value = '';
    if (!f) return;
    let piece;
    if (f.type === 'application/pdf') {
      if (f.size > 5 * 1024 * 1024) throw new N.Erreur('Ce PDF dépasse 5 Mo.');
      const url = await lireFichier(f);
      piece = { type: 'application/pdf', donnees: url.slice(url.indexOf(',') + 1) };
    } else piece = await photoReduite(f);
    await api.Caisse.JoindrePiece(o.id, piece);
    annoncer(`La facture est jointe à « ${o.libelle} ».`);
    N.rafraichir();
  }));
  return h('span.facture',
    o.aPiece && h('a', { href: `documents/piece/${o.id}`, target: '_blank', rel: 'noopener' }, 'Voir'),
    ecrit && !o.annule && [choix, bouton(o.aPiece ? 'Remplacer' : 'Joindre', () => choix.click(), { titre: `Photo ou PDF de la facture : ${o.libelle}` }),
      o.aPiece && bouton('Retirer', async () => {
        if (!await confirmer('Retirer la facture ?', `La photo jointe à « ${o.libelle} » sera effacée.`, 'Retirer', 'danger')) return;
        await api.Caisse.SupprimerPiece(o.id); N.rafraichir();
      })]);
}

const memoireCaisse = { annee: null };

export async function caisse(page) {
  const jour = N.aujourdhui(), ecrit = aRole(Role.Tresorier);
  memoireCaisse.annee ??= N.annee(jour);
  const a = memoireCaisse.annee;
  const [solde, operations, annees, mois, prevision] = await Promise.all([
    api.Caisse.LireSolde(), api.Caisse.Lister(a), api.Caisse.ListerAnnees(), api.Caisse.ListerMois(a), api.Caisse.LirePrevision()]);
  const premiere = session.parametres.premiereUtilisation;
  const navigation = () => N.choixAnnee(a, premiereAnnee(), N.annee(jour), x => { memoireCaisse.annee = x; N.rafraichir(); });

  const ongletOperations = () => {
    const type = champ('Type', {}, { choix: [['0', 'Dépense'], ['1', 'Entrée d\'argent']] });
    const date = champ('Date', { type: 'date', value: jour, min: premiere, max: jour });
    const libelle = champ('Libellé', { placeholder: 'Location de la salle' });
    const montant = champ(`Montant (${session.parametres.devise})`, { inputmode: 'numeric' });
    const categorie = champ('Catégorie', { list: 'categories-caisse', placeholder: 'Fêtes et cérémonies' });
    return h('div', listeCategories('categories-caisse'),
      ecrit && h('section.bloc', h('h2', 'Nouvelle opération'), h('div.ligne', type.el, date.el, libelle.el, categorie.el, montant.el, bouton('Ajouter', async () => {
        const texte = libelle.valeur.trim(), annee = N.annee(date.valeur);
        await api.Caisse.AjouterOperation(date.valeur, type.valeur === '1', libelle.valeur, N.lireMontant(montant.valeur), categorie.valeur);
        annoncer('L\'opération est ajoutée. Pour une dépense, joignez la photo de la facture dans la liste.', ['Annuler', async () => {
          const derniere = (await api.Caisse.Lister(annee)).filter(o => o.libelle === texte && !o.annule).sort((a, b) => b.id - a.id)[0];
          if (!derniere) throw new N.Erreur('L\'opération est introuvable : annulez-la dans la liste.');
          await api.Caisse.Annuler(derniere.id); annoncer('L\'opération est annulée.'); N.rafraichir();
        }]);
        memoireCaisse.annee = N.annee(date.valeur);
        N.rafraichir();
      }, { genre: 'principal' }))),
      h('div.outils', h('p.aide', 'Dépenses et entrées autres que les cotisations.'), navigation()),
      tableau([
        { t: 'Date', v: o => o.date },
        { t: 'Libellé', v: o => o.libelle },
        { t: 'Catégorie', s: true, tri: o => o.categorie, v: o => !ecrit || o.annule || o.origine ? o.categorie : h('input.categorie', {
          value: o.categorie, list: 'categories-caisse', placeholder: 'À classer', 'aria-label': `Catégorie : ${o.libelle}`,
          onchange: e => N.essayer(async () => { await api.Caisse.Classer(o.id, e.target.value); annoncer('La catégorie est enregistrée.'); })
        }) },
        { t: 'Entrée', d: true, v: o => o.estEntree ? argent(o.montant) : '' },
        { t: 'Dépense', d: true, v: o => o.estEntree ? '' : argent(o.montant) },
        { t: 'Enregistré par', s: true, v: o => o.auteur },
        { t: 'État', v: o => o.annule ? etat('Annulée', 'mal') : etat('Valide', 'bien') },
        { t: 'Facture', tri: o => o.aPiece ? 1 : 0, v: o => facture(o, ecrit) },
        { t: '', v: o => ecrit && !o.annule && bouton('Annuler', async () => {
          if (!await confirmer('Annuler cette opération ?', `« ${o.libelle} », ${argent(o.montant)}.\nElle restera visible, mais ne comptera plus.`, 'Annuler l\'opération', 'danger')) return;
          await api.Caisse.Annuler(o.id);
          N.rafraichir();
        }) }
      ], operations, { vide: `Aucune opération en ${a}.` }));
  };

  const ongletPrevision = () => {
    const p = prevision, moisFin = `fin décembre ${p.annee}`;
    const ici = N.moisDe(jour);
    const choixMois = [];
    for (let x = ici; x <= ici + 11; x++) { const an = p.annee + Math.floor((x - 1) / 12), m = (x - 1) % 12 + 1; choixMois.push([`${an}-${m}`, `${N.MOIS[m - 1]} ${an}`]); }
    const quand = champ('Mois', {}, { choix: choixMois }), libelle = champ('Dépense prévue', { placeholder: 'Fête de fin d\'année' });
    const montant = champ(`Montant (${session.parametres.devise})`, { inputmode: 'numeric' });
    const barresPrevues = p.mois.map(m => ({
      libelle: N.MOIS_COURTS[m.mois - 1], titre: `${N.MOIS[m.mois - 1]} ${p.annee}${m.prevu ? ' (prévu)' : ''}`, valeur: m.solde, genre: m.prevu ? 'b3' : 'b1',
      lignes: [`${m.prevu ? 'Somme prévue' : 'Somme totale'} : ${argent(m.solde)}`]
    }));
    return h('div',
      h('dl.registre',
        h('div', h('dt', 'Somme totale aujourd\'hui'), h('dd', argent(p.soldeActuel))),
        h('div', h('dt', 'Cotisations encore attendues'), h('dd', argent(p.cotisationsAVenir))),
        h('div', h('dt', 'Dépenses habituelles à venir'), h('dd', argent(p.depensesHabituellesAVenir))),
        h('div', h('dt', 'Dépenses prévues'), h('dd', argent(p.depensesPrevuesAVenir))),
        h('div.fort', h('dt', `Somme prévue ${moisFin}`), h('dd', argent(p.soldeFinAnnee)))),
      h('p.aide', p.moisObserves
        ? `Calcul au rythme des ${p.moisObserves} derniers mois : ${Math.round(p.tauxPaiement * 100)} % des cotisations dues ont été payées, `
          + `les dépenses habituelles font ${argent(Math.round(p.depensesHabituellesAVenir / Math.max(1, 12 - ici)) || 0)} par mois en moyenne`
          + (p.autresEntreesAVenir ? `, et les autres entrées ${argent(Math.round(p.autresEntreesAVenir / Math.max(1, 12 - ici)))}` : '') + '. Ajoutez ci-dessous les grosses dépenses déjà connues.'
        : 'Le logiciel n\'a pas encore un mois complet d\'historique cette année : la prévision compte toutes les cotisations dues et seulement les dépenses prévues ci-dessous.'),
      graphique(barresPrevues, { titre: `Somme totale de la réunion, mois par mois, jusqu'à ${moisFin}`, legende: [['b1', 'Réel'], ['b3', 'Prévu']], hauteur: 300 }),
      h('section.bloc', h('h2', 'Dépenses exceptionnelles prévues'), h('p.aide', 'En plus des dépenses habituelles : un achat, une fête, une aide à un membre…'),
        tableau([
          { t: 'Mois', tri: d => d.annee * 100 + d.mois, v: d => `${N.MOIS[d.mois - 1]} ${d.annee}` },
          { t: 'Dépense', v: d => d.libelle },
          { t: 'Montant', d: true, v: d => argent(d.montant) },
          { t: '', tri: false, v: d => ecrit && bouton('Retirer', async () => { await api.Caisse.SupprimerDepensePrevue(d.id); N.rafraichir(); }) }
        ], p.depensesPrevues, { vide: 'Aucune dépense exceptionnelle prévue.' }),
        ecrit && h('div.ligne', quand.el, libelle.el, montant.el, bouton('Ajouter', async () => {
          const [an, m] = quand.valeur.split('-').map(Number);
          await api.Caisse.AjouterDepensePrevue(an, m, libelle.valeur, N.lireMontant(montant.valeur));
          annoncer('La dépense prévue est ajoutée.'); N.rafraichir();
        }, { genre: 'principal' }))));
  };

  const ongletAnnees = () => {
    const saisies = new Map();
    const case_ = (b, cle, titre) => {
      const v = b[cle];
      if (!b.saisiePossible || !ecrit) return argent(v);
      const el = h('input', { value: v ? N.nombre(v) : '', inputmode: 'numeric', 'aria-label': `${titre}, ${b.annee}` });
      saisies.set(`${b.annee}-${cle}`, el);
      return el;
    };
    const lire = (b, cle) => {
      const t = saisies.get(`${b.annee}-${cle}`).value.trim();
      try { return t ? N.lireMontant(t) : 0; } catch (e) { throw new N.Erreur(`Année ${b.annee} : ${e.message}`); }
    };
    return h('div',
      h('div.outils', h('p.aide', `Inscrivez ce qui a été collecté et dépensé avant ${N.moisAnnee(premiereAnnee(), N.moisDe(premiere))}, première utilisation du logiciel. La suite s'ajoute toute seule à chaque paiement et à chaque dépense.`),
        ecrit && bouton('Enregistrer les montants', async () => {
          const changements = annees.filter(b => b.saisiePossible)
            .map(b => ({ b, annee: b.annee, collecte: lire(b, 'collecteAvant'), depenses: lire(b, 'depensesAvant') }))
            .filter(x => x.collecte !== x.b.collecteAvant || x.depenses !== x.b.depensesAvant).map(({ b, ...x }) => x);
          if (!changements.length) throw new N.Erreur('Aucun montant n\'a changé.');
          await api.Caisse.EnregistrerAnnees(changements);
          annoncer('Les montants sont enregistrés.');
          N.rafraichir();
        }, { genre: 'principal' })),
      tableau([
        { t: 'Année', v: b => h('strong', String(b.annee)) },
        { t: 'Collecté avant le logiciel', d: true, tri: b => b.collecteAvant, v: b => case_(b, 'collecteAvant', 'Collecté avant le logiciel') },
        { t: 'Dépensé avant le logiciel', d: true, tri: b => b.depensesAvant, v: b => case_(b, 'depensesAvant', 'Dépensé avant le logiciel') },
        { t: 'Reçu dans le logiciel', d: true, s: true, v: b => argent(b.entreesLogiciel) },
        { t: 'Dépensé dans le logiciel', d: true, s: true, v: b => argent(b.depensesLogiciel) },
        { t: 'Somme totale en fin d\'année', d: true, v: b => h('strong', argent(b.solde)) }
      ], annees));
  };

  const barres = (liste, libelle, titre) => [
    liste.map(b => ({ libelle: libelle(b), titre: titre(b), valeur: b.entrees, seconde: b.depenses, lignes: [`Reçu : ${argent(b.entrees)}`, `Dépensé : ${argent(b.depenses)}`, `Somme totale : ${argent(b.solde)}`] })),
    liste.map(b => ({ libelle: libelle(b), titre: titre(b), valeur: b.solde, lignes: [argent(b.solde)] }))];
  const ongletGraphique = (liste, libelle, titre, t1, t2, ouvrir) => {
    const [flux, total] = barres(liste, libelle, titre);
    return h('div', graphique(flux, { titre: t1, legende: LEGENDE_CAISSE, ouvrir, aide: ouvrir && 'Cliquez sur une année pour voir ses mois.' }), graphique(total, { titre: t2, ouvrir, aide: ouvrir && 'Cliquez sur une année pour voir ses mois.' }));
  };

  page.append(
    h('header.titre', h('h1', 'Caisse')),
    h('dl.registre.total',
      h('div', h('dt', 'Somme totale de la réunion'), h('dd', argent(solde.enCaisse))),
      h('div', h('dt', 'Avant le logiciel'), h('dd', argent(solde.anneesAvant))),
      h('div', h('dt', 'Cotisations reçues'), h('dd', argent(solde.cotisations))),
      h('div', h('dt', 'Autres entrées'), h('dd', argent(solde.autresEntrees))),
      h('div', h('dt', 'Dépenses'), h('dd', argent(solde.depenses)))),
    N.onglets([
      ['Opérations', ongletOperations],
      ['Années précédentes', ongletAnnees],
      ['Prévision', ongletPrevision],
      ['Budget', () => ongletBudget(a, ecrit, navigation)],
      ['Amendes et prêts', () => ongletAmendesPrets(ecrit)],
      ['Collectes', () => ongletCollectes(ecrit)],
      ['Graphique par année', () => ongletGraphique(annees, b => String(b.annee), b => String(b.annee), 'Argent reçu et dépensé par année, depuis 2017', 'Somme totale de la réunion à la fin de chaque année',
        (_, i) => { const x = annees[i].annee; if (x < premiereAnnee()) throw new N.Erreur(`Le détail par mois commence en ${premiereAnnee()}, première utilisation du logiciel. Avant, seul le total de l'année est connu.`); Object.assign(memoireCaisse, { annee: x, onglet: 7 }); N.rafraichir(); })],
      ['Graphique par mois', () => h('div', navigation(),
        ongletGraphique(mois, b => N.MOIS_COURTS[b.mois - 1], b => `${N.MOIS[b.mois - 1]} ${a}`, `Argent reçu et dépensé par mois en ${a}`, `Somme totale de la réunion à la fin de chaque mois de ${a}`),
        tableau([
          { t: 'Mois', v: b => N.MOIS[b.mois - 1] }, { t: 'Reçu', d: true, v: b => argent(b.entrees) },
          { t: 'Dépensé', d: true, v: b => argent(b.depenses) }, { t: 'Somme totale', d: true, v: b => h('strong', argent(b.solde)) }
        ], mois))]
    ], memoireCaisse));
}
