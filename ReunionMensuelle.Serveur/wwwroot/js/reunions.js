// Réunions, points débattus, décisions et assiduité.
import * as N from './noyau.js';
import { graphique } from './graphique.js';
import qrcode from './vendeur/qrcode.js';
import { message, bilingue } from './messages.js';
import { encaisserRapide, apresReunion } from './seance.js';
const { h, api, bouton, champ, tableau, etat, annoncer, confirmer, session, aRole, Role, Presence, Statut } = N;

const HORAIRE = '8 h 30 à 10 h', DUREE = 90;
const memoire = { annee: null, onglet: 0, moisVoulu: null };

/** Ouvre la réunion d'un mois (depuis un graphique). */
export function allerAReunion(annee, mois) {
  Object.assign(memoire, { annee, moisVoulu: mois, onglet: 0 });
  if (location.hash === '#/reunions') N.rafraichir(); else location.hash = '#/reunions';
}

/** Ouvre la recherche dans les points (depuis la recherche du menu). */
export function chercherPoints(texte) {
  Object.assign(memoirePoints, { recherche: texte, aFaire: false });
  if (location.hash === '#/points') N.rafraichir(); else location.hash = '#/points';
}
const NOM_STATUT = ['Planifiée', 'Terminée', 'Annulée'], GENRE_STATUT = ['neutre', 'bien', 'mal'];

export async function reunions(page, id) {
  const jour = N.aujourdhui();
  memoire.annee ??= N.annee(jour);
  let liste = await api.Reunion.ListerAnnee(memoire.annee);
  // Par défaut : la réunion du mois si elle est passée et encore ouverte, sinon la prochaine, sinon la première de l'année.
  const voulu = memoire.moisVoulu;
  memoire.moisVoulu = null;
  const choisie = liste.find(r => r.id === id) ?? liste.find(r => r.mois === voulu)
    ?? liste.find(r => r.statut === Statut.Planifiee && r.date <= jour && r.date.slice(0, 7) === jour.slice(0, 7))
    ?? liste.find(r => r.date >= jour) ?? (memoire.annee === N.annee(jour) ? liste.at(-1) : liste[0]);

  const changerAnnee = a => { memoire.annee = a; if (location.hash === '#/reunions') N.rafraichir(); else location.hash = '#/reunions'; };
  page.append(
    h('header.titre', h('h1', 'Réunions'), N.choixAnnee(memoire.annee, 2017, N.annee(jour) + 2, changerAnnee)),
    h('nav.mois', { 'aria-label': 'Réunions de l\'année' }, liste.map(r => h('a', {
      href: `#/reunions/${r.id}`, 'aria-current': r.id === choisie.id ? 'true' : null
    }, h('strong', N.MOIS_COURTS[r.mois - 1]), h('span', `dim. ${Number(r.date.slice(8))}`.replace('dim.', new Intl.DateTimeFormat(N.locale, { weekday: 'short', timeZone: 'UTC' }).format(new Date(r.date + 'T00:00:00Z')))),
      h('small.' + GENRE_STATUT[r.statut], NOM_STATUT[r.statut])))));
  await detail(page, choisie, jour);
}

async function detail(page, r, jour) {
  const ecrit = aRole(Role.Secretaire), saisie = ecrit && r.statut !== Statut.Annulee;
  const [presences, points, votes, membresActifs] = await Promise.all([api.Reunion.ListerPresences(r.id), api.Reunion.ListerPoints(r.id), api.Reunion.ListerVotes(r.id), api.Membre.Lister(false)]);
  const apres = message => { if (message) annoncer(message); N.rafraichir(); };

  // Pour le groupe WhatsApp : en français, et aussi en anglais si un membre a choisi l'anglais dans sa fiche.
  const valeursInvitation = () => ({ groupe: session.parametres.nomGroupe, date: r.date, lieu: r.lieu,
    ordre: points.map(p => `- ${p.titre}${p.minutes ? ` (${p.minutes} min)` : ''}`).join('\n') });
  const invitation = () => membresActifs.some(m => m.langue === 'en') ? bilingue('invitation', valeursInvitation()) : message('invitation', 'fr', valeursInvitation());

  const lieu = champ('Lieu', { value: r.lieu, disabled: !ecrit, onchange: () => N.essayer(async () => { await api.Reunion.DefinirLieu(r.id, lieu.valeur); r.lieu = lieu.valeur; annoncer('Le lieu est enregistré.'); }) });
  const date = champ('Date', { type: 'date', value: r.date, min: r.date.slice(0, 8) + '01', max: new Date(Date.UTC(r.annee, r.mois, 0)).toISOString().slice(0, 10) });

  page.append(h('section.reunion',
    h('header', h('div', h('h2', `Réunion du ${N.dateLongue(r.date)}`), h('p.aide', `${HORAIRE} (1 h 30). `, etat(NOM_STATUT[r.statut], GENRE_STATUT[r.statut]))),
      ecrit && h('div.boutons',
        r.statut === Statut.Planifiee && bouton('Annuler la réunion', async () => {
          if (!await confirmer('Annuler cette réunion ?', 'Elle ne comptera pas dans les absences.\nPour changer seulement le jour, utilisez « Déplacer ».', 'Annuler la réunion', 'danger')) return;
          await api.Reunion.Annuler(r.id); apres();
        }),
        r.statut !== Statut.Planifiee && bouton('Rouvrir la réunion', async () => { await api.Reunion.Rouvrir(r.id); apres(); }),
        r.statut === Statut.Planifiee && r.date <= jour && bouton('Terminer la réunion', async () => {
          const reste = presences.filter(p => p.statut === null).length;
          if (!await confirmer('Terminer cette réunion ?', reste ? `Membres sans présence saisie : ${reste}. Ils seront comptés absents.` : 'Toutes les présences sont saisies.', 'Terminer la réunion')) return;
          await api.Reunion.Terminer(r.id); apres(); await apresReunion(r);
        }, { genre: 'principal' }))),
    h('div.ligne', lieu.el, ecrit && r.statut === Statut.Planifiee && [date.el, bouton('Déplacer', async () => {
      if (date.valeur === r.date) throw new N.Erreur('Choisissez d\'abord la nouvelle date.');
      await api.Reunion.Deplacer(r.id, date.valeur); apres('La réunion est déplacée.');
    })]),
    h('div.boutons.gauche',
      r.statut === Statut.Planifiee && r.date <= jour && h('a.bouton.principal', { href: '#/seance' }, 'Réunion en cours, pas à pas'),
      ecrit && r.statut === Statut.Planifiee && boutonQr(r, jour),
      bouton('Rapport complet (PDF)', () => N.document_(`rapport-reunion/${r.id}`, `rapport-reunion-${r.date}.pdf`)),
      bouton('Procès-verbal (PDF)', () => N.document_(`proces-verbal/${r.id}`, `proces-verbal-${r.date}.pdf`)),
      bouton('Copier l\'invitation', async () => {
        try { await navigator.clipboard.writeText(invitation()); } catch { throw new N.Erreur('Le navigateur a refusé la copie. Utilisez l\'invitation par courriel.'); }
        annoncer('L\'invitation est copiée. Collez-la dans votre groupe WhatsApp.');
      }),
      bouton('SMS aux membres sans WhatsApp', async () => {
        const destinataires = (await api.Membre.Lister(false)).filter(m => m.sansWhatsapp);
        if (!destinataires.length) throw new N.Erreur('Aucun membre n\'est marqué « N\'a pas WhatsApp » dans sa fiche.');
        // Un SMS par langue : chacun reçoit le message dans la langue de sa fiche.
        for (const l of ['fr', 'en']) {
          const groupe = destinataires.filter(m => (m.langue ?? 'fr') === l);
          if (groupe.length) await N.sms(groupe, message('invitationSms', l, { groupe: session.parametres.nomGroupe, date: r.date, lieu: r.lieu }));
        }
      }),
      bouton('Invitation par courriel', async () => {
        const adresses = [...new Set((await api.Membre.Lister(false)).map(m => m.courriel).filter(Boolean))];
        if (!adresses.length) throw new N.Erreur('Aucun membre n\'a d\'adresse courriel dans sa fiche.');
        // Copie cachée : les membres ne voient pas les adresses des autres.
        location.href = `mailto:?bcc=${adresses.map(encodeURIComponent).join(',')}&subject=${encodeURIComponent(`Réunion du ${N.dateLongue(r.date)}`)}&body=${encodeURIComponent(invitation())}`;
      })),
    N.onglets([
      [`Présences (${presences.length})`, () => ongletPresences(r, presences, saisie, apres, new Set(membresActifs.filter(m => m.aPhoto).map(m => m.id)), membresActifs)],
      [`Points débattus (${points.length})`, () => ongletPoints(r, points, votes, saisie, apres)]
    ], memoire)));
}

export function ongletPresences(r, presences, saisie, apres, avecPhoto = new Set(), membres = null) {
  const bilan = h('p.bilan', { role: 'status' });
  const compter = () => {
    const n = s => presences.filter(p => p.statut === s).length, reste = n(null);
    bilan.textContent = `Présents : ${n(Presence.Present)}   Absents : ${n(Presence.Absent)}   Excusés : ${n(Presence.Excuse)}` + (reste ? `   À saisir : ${reste}` : '');
  };
  compter();
  const ligne = p => {
    const enFile = fileDAttente();
    const motif = h('input', { value: p.motif, placeholder: 'Motif', 'aria-label': `Motif de l'absence de ${p.nomComplet}`, onchange: () => enregistrer(p.statut, motif.value) });
    const choix = [['Présent', Presence.Present, 'bien'], ['Absent', Presence.Absent, 'mal'], ['Excusé', Presence.Excuse, 'moyen']].map(([t, s, genre]) =>
      h('button.' + genre, { type: 'button', disabled: !saisie, onclick: () => { if (p.statut !== s) enregistrer(s, motif.value); } }, t));
    const afficher = () => {
      choix.forEach((b, i) => b.setAttribute('aria-pressed', String(p.statut === [Presence.Present, Presence.Absent, Presence.Excuse][i])));
      motif.disabled = !saisie || p.statut === null || p.statut === Presence.Present;
      if (p.statut === Presence.Present) motif.value = p.motif = '';
    };
    // Affiché tout de suite, puis remis comme avant si le serveur refuse.
    const enregistrer = async (statut, texte) => {
      const avant = { ...p };
      Object.assign(p, { statut, motif: texte }); afficher(); compter();
      if (!await enFile(() => N.essayer(() => api.Reunion.DefinirPresence(r.id, p.membreId, statut, texte)))) { Object.assign(p, avant); motif.value = avant.motif; afficher(); compter(); }
    };
    afficher();
    // La photo aide à reconnaître la personne au moment de l'émargement.
    // Le trésorier encaisse sans quitter la liste : c'est souvent au moment de l'émargement que l'argent est remis.
    const fiche = fiches?.get(p.membreId);
    return h('li', N.vignette(p.nomComplet, avecPhoto.has(p.membreId) ? `photos/membre/${p.membreId}` : ''), h('span.qui', h('a', { href: `#/membres/${p.membreId}` }, p.nomComplet), h('span.code', p.code)), h('div.choix', { role: 'group', 'aria-label': `Présence de ${p.nomComplet}` }, choix), motif,
      encaisse && fiche && bouton('Encaisser', () => encaisserRapide(fiche, () => N.rafraichir()), { titre: `Encaisser la cotisation de ${p.nomComplet}` }));
  };
  const fiches = membres ? new Map(membres.map(m => [m.id, m])) : null, encaisse = aRole(Role.Tresorier) && r.statut !== Statut.Annulee;
  return h('div', h('div.outils', bilan, saisie && bouton('Marquer les autres présents', async () => { await api.Reunion.MarquerResteCommePresent(r.id); apres(); })),
    presences.length ? h('ul.presences', presences.map(ligne)) : h('p.vide', 'Personne n\'était encore membre à cette date.'));
}

/** Enregistre l'un après l'autre : deux champs modifiés vite de suite ne s'écrasent pas. */
function fileDAttente() {
  let derniere = Promise.resolve();
  return action => (derniere = derniere.then(action, action));
}

const minutes = texte => { const m = Number(texte); if (!Number.isInteger(m) || texte.trim() === '') throw new N.Erreur('Écrivez la durée en minutes, par exemple 10.'); return m; };

export function ongletPoints(r, points, votes, saisie, apres) {
  const duree = h('p.bilan');
  const calculer = () => {
    const total = points.reduce((t, p) => t + p.minutes, 0), ecart = DUREE - total;
    duree.textContent = `Durée prévue : ${total} min sur ${DUREE}, ` + (ecart < 0 ? `dépassement de ${-ecart} min` : `reste ${ecart} min`);
    duree.classList.toggle('mal', ecart < 0);
  };
  calculer();
  const sujet = champ('Nouveau point', { placeholder: 'Sujet à débattre' }), temps = champ('Minutes', { value: '10', inputmode: 'numeric' });
  const ajouter = async () => { await api.Reunion.AjouterPoint(r.id, sujet.valeur, minutes(temps.valeur)); apres(); };
  sujet.champ.addEventListener('keydown', e => { if (e.key === 'Enter') N.essayer(ajouter); });

  const point = p => {
    const enFile = fileDAttente();
    // La modification part toujours de la dernière version enregistrée du point.
    const enregistrer = modification => enFile(() => N.essayer(async () => {
      const nouveau = { ...p, ...modification() };
      await api.Reunion.ModifierPoint(nouveau);
      Object.assign(p, nouveau);
    }));
    const lie = (titre, cle, attributs = {}, lire = v => v, ecrire = v => v) => {
      const c = champ(titre, {
        ...attributs, value: ecrire(p[cle]), disabled: !saisie, onchange: async () => {
          const saisie = c.valeur;
          const ok = await enregistrer(() => ({ [cle]: lire(saisie) }));
          if (!ok) c.valeur = ecrire(p[cle]);
          calculer();
        }
      });
      return c.el;
    };
    const fait = h('input', { type: 'checkbox', checked: p.fait, disabled: !saisie, onchange: async () => {
      const coche = fait.checked;
      if (!await enregistrer(() => ({ fait: coche }))) fait.checked = p.fait;
    } });
    return h('li.point',
      h('div.ligne', lie('Sujet', 'titre'), h('div.court', lie('Minutes', 'minutes', { inputmode: 'numeric' }, minutes, String)),
        saisie && bouton('Supprimer', async () => {
          if (!await confirmer('Supprimer ce point ?', `« ${p.titre} »\nCette action est définitive.`, 'Supprimer', 'danger')) return;
          await api.Reunion.SupprimerPoint(p.id); apres();
        })),
      h('div.deux', lie('Discussion', 'discussion', { type: 'multiligne', rows: 3 }), lie('Décision prise', 'decision', { type: 'multiligne', rows: 3 })),
      h('div.ligne', lie('Responsable', 'responsable'), lie('Échéance', 'echeance', { type: 'date' }, v => v || null, v => v ?? ''), h('label.case', fait, 'Décision faite')),
      blocVotes(p, votes.filter(v => v.pointId === p.id), saisie && r.statut === Statut.Planifiee, apres));
  };
  return h('div', duree, points.length ? h('ol.points', points.map(point)) : h('p.vide', 'Aucun point pour cette réunion.'),
    saisie && h('section.bloc', h('div.ligne', sujet.el, h('div.court', temps.el), bouton('Ajouter le point', ajouter, { genre: 'principal' }))));
}

// ---------- Votes ----------

const nombreVoix = (titre, valeur) => champ(titre, { value: String(valeur), inputmode: 'numeric' });

function blocVotes(p, votes, saisie, apres) {
  if (!votes.length && !saisie) return '';
  const question = champ('Question du vote', { placeholder: p.titre });
  const vote = v => {
    const pour = nombreVoix('Pour', v.pourSalle), contre = nombreVoix('Contre', v.contreSalle), abst = nombreVoix('Abstention', v.abstentionSalle);
    const lire = c => { const n = Number(c.valeur); if (!Number.isInteger(n) || n < 0) throw new N.Erreur('Écrivez un nombre de voix (0 ou plus).'); return n; };
    const enLigne = v.pourEnLigne + v.contreEnLigne + v.abstentionEnLigne;
    return h('li.vote',
      h('div.entete-vote', h('strong', v.question), etat(v.ouvert ? 'Vote ouvert' : 'Vote fermé', v.ouvert ? 'moyen' : 'neutre'), !v.ouvert && etat(v.resultat, { 'Adopté': 'bien', 'Rejeté': 'mal' }[v.resultat] ?? 'neutre')),
      h('p.resultat-vote', h('span', h('b', String(v.pour)), ' pour'), h('span', h('b', String(v.contre)), ' contre'), h('span', h('b', String(v.abstention)), ' abstention'),
        h('small', `${v.votants} votant${v.votants > 1 ? 's' : ''}, dont ${enLigne} en ligne`)),
      v.ouvert && h('p.aide', 'Les membres votent depuis leur page personnelle (lien WhatsApp). Le résultat se met à jour tout seul.'),
      saisie && h('details', h('summary', 'Voix de la salle et réglages'),
        h('div.ligne', h('div.court', pour.el), h('div.court', contre.el), h('div.court', abst.el),
          bouton('Enregistrer les voix', async () => { await api.Reunion.CompterSalle(v.id, lire(pour), lire(contre), lire(abst)); apres('Les voix de la salle sont enregistrées.'); })),
        h('div.boutons.gauche',
          v.ouvert ? bouton('Fermer le vote', async () => { await api.Reunion.FermerVote(v.id); apres('Le vote est fermé. Le résultat figure au procès-verbal.'); }, { genre: 'principal' })
            : bouton('Rouvrir le vote', async () => { await api.Reunion.RouvrirVote(v.id); apres(); }),
          bouton('Supprimer le vote', async () => {
            if (!await confirmer('Supprimer ce vote ?', `« ${v.question} »\nLes voix déjà données sont effacées.`, 'Supprimer', 'danger')) return;
            await api.Reunion.SupprimerVote(v.id); apres();
          }))));
  };
  return h('div.votes', votes.length > 0 && h('ul.liste-votes', votes.map(vote)),
    saisie && h('details.nouveau-vote', h('summary', votes.length ? 'Faire un autre vote sur ce point' : 'Faire voter sur ce point'),
      h('div.ligne', question.el, bouton('Ouvrir un vote', async () => {
        await api.Reunion.OuvrirVote(p.id, question.valeur); apres('Le vote est ouvert : les membres peuvent voter depuis leur page personnelle.');
      }))));
}

// ---------- Émargement par code QR ----------

/**
 * Le code QR ne s'ouvre que le jour de la réunion : un code scanné la veille, ou de chez soi, ne doit pas noter une présence.
 * Avant, le bouton reste visible mais grisé, avec le jour où il s'ouvrira.
 */
export function boutonQr(r, jour) {
  if (r.date === jour) return bouton('Émargement par code QR', () => emargement(r), { genre: 'principal' });
  if (r.date < jour) return '';
  return h('span.qr-plus-tard', bouton('Émargement par code QR', () => {}, { desactive: true }),
    h('small.aide', `Le code QR s'affichera le jour de la réunion, ${N.dateLongue(r.date)}.`));
}


/** Plein écran : un code QR qui change toutes les 30 secondes, et le nombre de présents qui monte. */
export async function emargement(r) {
  const image = h('div.qr', { role: 'img', 'aria-label': 'Code QR d\'émargement' });
  const compte = h('p.compte-presents', { role: 'status' });
  const erreur = h('p.erreur', { role: 'alert' });
  let minuterie = null;
  const dessiner = texte => {
    const q = qrcode(0, 'M'); q.addData(texte); q.make();
    const n = q.getModuleCount(), marge = 4, cotes = [];
    for (let y = 0; y < n; y++) for (let x = 0; x < n; x++) if (q.isDark(y, x)) cotes.push(`M${x + marge} ${y + marge}h1v1h-1z`);
    const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    svg.setAttribute('viewBox', `0 0 ${n + 2 * marge} ${n + 2 * marge}`);
    svg.setAttribute('shape-rendering', 'crispEdges');
    svg.innerHTML = `<rect width="100%" height="100%" fill="#fff"/><path fill="#1E3B62" d="${cotes.join('')}"/>`;
    image.replaceChildren(svg);
  };
  const actualiser = async () => {
    try {
      const [{ code, duree }, presences] = await Promise.all([N.demander('api/emargement'), api.Reunion.ListerPresences(r.id)]);
      const base = location.href.split('#')[0].replace(/index\.html$/, '');
      dessiner(`${base}membre.html#e=${code}`);
      const presents = presences.filter(p => p.statut === Presence.Present).length;
      compte.textContent = `Présents : ${presents} sur ${presences.length}`;
      erreur.textContent = '';
      clearTimeout(minuterie);
      minuterie = setTimeout(actualiser, Math.max(5, duree / 2) * 1000);
    } catch (e) {
      erreur.textContent = e.message;
      minuterie = setTimeout(actualiser, 10000);
    }
  };
  const d = h('dialog.emargement', { 'aria-label': 'Émargement par code QR' },
    h('h2', `Réunion du ${N.dateLongue(r.date)}`),
    h('p', 'Scannez ce code avec l\'appareil photo de votre téléphone. Votre présence est notée tout de suite.'),
    image, compte, erreur,
    h('p.aide', 'Il faut avoir ouvert une fois sur ce téléphone son lien personnel reçu sur WhatsApp. Le code change toutes les 30 secondes : une photo envoyée à quelqu\'un d\'absent ne marche pas.'),
    h('div.boutons', h('button.principal', { type: 'button', onclick: () => d.close() }, 'Fermer')));
  d.addEventListener('close', () => { clearTimeout(minuterie); d.remove(); N.rafraichir(); });
  document.body.append(d);
  d.showModal();
  await actualiser();
}

// ---------- Points et décisions de toutes les réunions ----------

const memoirePoints = { recherche: '', aFaire: true };

export async function points(page) {
  const jour = N.aujourdhui();
  const lignes = await api.Reunion.ChercherPoints(memoirePoints.recherche, memoirePoints.aFaire);
  const recherche = h('input', { type: 'search', value: memoirePoints.recherche, placeholder: 'Sujet, décision, responsable…', 'aria-label': 'Rechercher dans les points' });
  const chercher = () => { memoirePoints.recherche = recherche.value; N.rafraichir(); };
  recherche.addEventListener('change', chercher);
  const suivi = p => !p.decision ? '' : p.fait ? etat('Fait', 'bien') : p.echeance && p.echeance < jour ? etat('En retard', 'mal') : etat('À faire', 'moyen');
  page.append(h('header.titre', h('h1', 'Points et décisions')),
    h('div.outils', recherche, h('label.case', h('input', {
      type: 'checkbox', checked: memoirePoints.aFaire, onchange: e => { memoirePoints.aFaire = e.target.checked; chercher(); }
    }), 'Seulement les décisions à faire')),
    tableau([
      { t: 'Réunion', v: l => h('a', { href: `#/reunions/${l.point.reunionId}`, onclick: () => { memoire.annee = N.annee(l.dateReunion); memoire.onglet = 1; } }, l.dateReunion) },
      { t: 'Sujet', v: l => h('strong', l.point.titre) },
      { t: 'Discussion', s: true, v: l => l.point.discussion },
      { t: 'Décision', v: l => l.point.decision },
      { t: 'Responsable', v: l => l.point.responsable },
      { t: 'Échéance', v: l => l.point.echeance },
      { t: 'Suivi', v: l => suivi(l.point) },
      { t: '', v: l => aRole(Role.Secretaire) && l.point.decision && !l.point.fait && bouton('Marquer fait', async () => { await api.Reunion.ModifierPoint({ ...l.point, fait: true }); N.rafraichir(); }) }
    ], lignes, { vide: memoirePoints.aFaire ? 'Aucune décision à faire.' : 'Aucun point ne correspond à cette recherche.' }));
}

// ---------- Assiduité ----------

const memoireAssiduite = { annee: null, seulement: false };

export async function assiduite(page) {
  const ici = N.annee(N.aujourdhui());
  memoireAssiduite.annee ??= ici;
  const [lignes, taux, sansWa] = await Promise.all([api.Reunion.ListerAssiduite(), api.Reunion.ListerTaux(memoireAssiduite.annee), N.sansWhatsapp()]);
  const partis = lignes.filter(l => l.niveau === 2);
  const { seuilAbsences, nomGroupe } = session.parametres;
  page.append(h('header.titre', h('h1', 'Assiduité')), N.onglets([
    ['Par membre', () => h('div',
      h('div.outils', h('p.aide', `« Ne vient plus » : plus de ${seuilAbsences} réunions manquées de suite sans excuse. Membres concernés : ${partis.length}.`),
        h('label.case', h('input', { type: 'checkbox', checked: memoireAssiduite.seulement, onchange: e => { memoireAssiduite.seulement = e.target.checked; N.rafraichir(); } }), 'Seulement ceux qui ne viennent plus')),
      tableau([
        { t: 'Identifiant', v: l => h('span.code', l.code) },
        { t: 'Membre', v: l => h('a', { href: `#/membres/${l.membreId}` }, l.nomComplet) },
        { t: 'Situation', v: l => [etat('Régulier', 'bien'), etat('À surveiller', 'moyen'), etat('Ne vient plus', 'mal')][l.niveau] },
        { t: 'Absences de suite', d: true, v: l => String(l.absencesConsecutives) },
        { t: 'Présent', d: true, s: true, v: l => String(l.presents) },
        { t: 'Absent', d: true, s: true, v: l => String(l.absents) },
        { t: 'Excusé', d: true, s: true, v: l => String(l.excuses) },
        { t: 'Taux', d: true, v: l => l.taux === null ? '–' : `${Math.round(l.taux * 100)} %` },
        { t: 'Dernière présence', v: l => l.dernierePresence ?? '–' },
        { t: '', tri: false, v: l => N.boutonRappel({ ...l, id: l.membreId }, sansWa, message('absences', N.langueDe(l.membreId), { nom: l.nomComplet, groupe: nomGroupe }), 'Écrire par') }
      ], memoireAssiduite.seulement ? partis : lignes, { vide: memoireAssiduite.seulement ? 'Aucun membre dans cette situation.' : 'Aucun membre inscrit.' }))],
    ['Évolution des présences', () => h('div', N.choixAnnee(memoireAssiduite.annee, 2017, ici, a => { memoireAssiduite.annee = a; N.rafraichir(); }),
      graphique(N.MOIS.map((nom, i) => {
        const t = taux.find(x => x.mois === i + 1), p = t ? Math.round(100 * t.presents / t.total) : 0;
        return { libelle: N.MOIS_COURTS[i], titre: nom, valeur: p, lignes: t ? [`${p} %`, `${t.presents} présents sur ${t.total}`] : ['Pas de réunion terminée'] };
      }), { titre: `Part des membres présents à chaque réunion de ${memoireAssiduite.annee}`, maximum: 100, suffixe: ' %', hauteur: 320,
        ouvrir: (_, i) => allerAReunion(memoireAssiduite.annee, i + 1), aide: 'Cliquez sur un mois pour ouvrir sa réunion.' }))]
  ], memoireAssiduite));
}
