// Annonces aux membres et bureau du groupe (mandats, élections).
import * as N from './noyau.js';
import { message, bilingue } from './messages.js';
const { h, api, bouton, champ, tableau, etat, annoncer, confirmer, session, aRole, Role } = N;

const memoire = { onglet: 0 };
const POSTES = ['Président', 'Vice-président', 'Trésorier', 'Trésorier adjoint', 'Secrétaire', 'Secrétaire adjoint', 'Vérificateur des comptes', 'Chargé de communication'];

export async function bureau(page) {
  const ecrit = aRole(Role.Secretaire);
  const [annonces, mandats, membres] = await Promise.all([api.Admin.ListerAnnonces(true), api.Admin.ListerMandats(), api.Membre.Lister(false)]);
  page.append(
    h('header.titre', h('h1', 'Annonces et bureau')),
    N.onglets([
      [`Annonces (${annonces.filter(a => visible(a)).length})`, () => ongletAnnonces(annonces, membres, ecrit)],
      ['Bureau', () => ongletBureau(mandats, membres, ecrit)]
    ], memoire));
}

const visible = a => !a.retiree && (!a.jusquau || a.jusquau >= N.aujourdhui());

function ongletAnnonces(annonces, membres, ecrit) {
  const titre = champ('Titre', { placeholder: 'Changement de lieu pour janvier', maxlength: 120 });
  const texte = champ('Message', { type: 'multiligne', rows: 4, maxlength: 2000 });
  const fin = champ('Afficher jusqu\'au (facultatif)', { type: 'date', min: N.aujourdhui() });
  const pourWhatsapp = a => {
    const v = { groupe: session.parametres.nomGroupe, titre: a.titre, texte: a.texte };
    return membres.some(m => m.langue === 'en') ? bilingue('annonce', v) : message('annonce', 'fr', v);
  };
  return h('div',
    h('p.aide', 'Une annonce s\'affiche en haut de la page personnelle de chaque membre, jusqu\'à la date choisie. Pour la faire connaître tout de suite, copiez-la dans le groupe WhatsApp.'),
    ecrit && h('section.bloc', h('h2', 'Nouvelle annonce'), titre.el, texte.el, h('div.ligne', fin.el,
      bouton('Publier', async () => {
        await api.Admin.PublierAnnonce(titre.valeur, texte.valeur, fin.valeur || null);
        annoncer('L\'annonce est publiée sur la page des membres.');
        N.rafraichir();
      }, { genre: 'principal' }))),
    annonces.length ? annonces.map(a => h('article.bloc.annonce-bureau',
      h('header.entete-pret', h('h2', a.titre), a.retiree ? etat('Retirée', 'neutre') : visible(a) ? etat('Affichée', 'bien') : etat('Terminée', 'neutre')),
      h('p.aide', `Publiée le ${N.dateLongue(a.date)} par ${a.auteur}${a.jusquau ? `, affichée jusqu'au ${N.dateLongue(a.jusquau)}` : ''}.`),
      a.texte && a.texte.split('\n').map(l => h('p', l)),
      visible(a) && h('div.boutons.gauche',
        bouton('Copier pour WhatsApp', async () => {
          try { await navigator.clipboard.writeText(pourWhatsapp(a)); } catch { throw new N.Erreur('Le navigateur a refusé la copie.'); }
          annoncer('L\'annonce est copiée. Collez-la dans le groupe WhatsApp.');
        }),
        ecrit && bouton('Retirer', async () => {
          if (!await confirmer('Retirer cette annonce ?', 'Elle ne sera plus affichée sur la page des membres.', 'Retirer', 'danger')) return;
          await api.Admin.RetirerAnnonce(a.id); N.rafraichir();
        })))) : h('p.vide', 'Aucune annonce.'));
}

function ongletBureau(mandats, membres, ecrit) {
  const actuels = mandats.filter(m => !m.fin), passes = mandats.filter(m => m.fin);
  const choixMembres = [['', 'Choisir…'], ...membres.map(m => [String(m.id), `${m.nomComplet} (${m.code})`])];
  const poste = champ('Poste', { list: 'postes-bureau', placeholder: 'Trésorier' });
  const qui = champ('Membre', {}, { choix: choixMembres });
  const debut = champ('Depuis le', { type: 'date', value: N.aujourdhui() });
  return h('div', h('datalist', { id: 'postes-bureau' }, POSTES.map(p => h('option', { value: p }))),
    h('p.aide', 'Le bureau actuel s\'affiche aussi sur la page personnelle des membres. Les comptes du logiciel (Administrateurs) restent à part : un nouveau trésorier a besoin de son propre compte.'),
    h('h2.sous-titre', 'Bureau actuel'),
    tableau([
      { t: 'Poste', v: m => h('strong', m.poste) }, { t: 'Nom', v: m => m.membreId ? h('a', { href: `#/membres/${m.membreId}` }, m.nom) : m.nom },
      { t: 'Depuis', v: m => N.dateLongue(m.debut) },
      { t: '', tri: false, v: m => ecrit && [bouton('Fin du mandat', async () => {
        const fin = champ('Dernier jour', { type: 'date', value: N.aujourdhui(), min: m.debut });
        if (!await N.formulaire('Fin du mandat', [h('p', `${m.poste} : ${m.nom}.`), fin.el], 'Enregistrer')) return;
        await api.Admin.TerminerMandat(m.id, fin.valeur); N.rafraichir();
      }), bouton('Supprimer', async () => {
        if (!await confirmer('Supprimer ce mandat ?', 'À faire seulement pour une erreur de saisie. Pour un changement de titulaire, ajoutez simplement le nouveau.', 'Supprimer', 'danger')) return;
        await api.Admin.SupprimerMandat(m.id); N.rafraichir();
      })] }
    ], actuels, { vide: 'Le bureau n\'est pas encore enregistré.' }),
    ecrit && h('section.bloc', h('h2', 'Enregistrer un mandat'), h('div.ligne', poste.el, qui.el, debut.el, bouton('Enregistrer', async () => {
      await api.Admin.AjouterMandat(poste.valeur, Number(qui.valeur || 0), '', debut.valeur, null);
      annoncer('Le mandat est enregistré. Le titulaire précédent de ce poste termine son mandat la veille.'); N.rafraichir();
    }, { genre: 'principal' }))),
    ecrit && election(membres, choixMembres),
    h('h2.sous-titre', 'Anciens mandats'),
    tableau([
      { t: 'Poste', v: m => m.poste }, { t: 'Nom', v: m => m.nom },
      { t: 'Du', v: m => m.debut }, { t: 'Au', v: m => m.fin }
    ], passes, { vide: 'Aucun ancien mandat enregistré.' }));
}

function election(membres, choixMembres) {
  const lignes = h('div');
  const candidatures = [];
  const ajouter = () => {
    const poste = champ('Poste', { list: 'postes-bureau', placeholder: 'Président' }), qui = champ('Candidat', {}, { choix: choixMembres });
    candidatures.push({ poste, qui });
    lignes.append(h('div.ligne', poste.el, qui.el));
  };
  ajouter();
  return h('details.bloc', h('summary', 'Préparer une élection'),
    h('p.aide', 'Ajoute à la prochaine réunion un point par poste, avec un vote pour chaque candidat. Les membres votent sur leur téléphone, la salle à main levée. Après le vote, enregistrez le mandat de la personne élue ci-dessus.'),
    lignes,
    h('div.boutons.gauche', bouton('Ajouter un candidat', () => ajouter()),
      bouton('Ajouter l\'élection à la prochaine réunion', async () => {
        const liste = candidatures.filter(c => c.qui.valeur).map(c => ({ poste: c.poste.valeur.trim(), membreId: Number(c.qui.valeur) }));
        if (!liste.length) throw new N.Erreur('Choisissez au moins un candidat.');
        const prochaine = await api.Reunion.LireProchaine();
        if (!await confirmer('Préparer l\'élection ?', `${liste.length} candidature${liste.length > 1 ? 's' : ''}, ajoutée${liste.length > 1 ? 's' : ''} à la réunion du ${N.dateLongue(prochaine.date)}. Les votes s'ouvrent tout de suite sur la page des membres.`, 'Préparer l\'élection')) return;
        await api.Admin.PreparerElection(prochaine.id, liste);
        annoncer('L\'élection est ajoutée à l\'ordre du jour de la prochaine réunion.');
        location.hash = `#/reunions/${prochaine.id}`;
      }, { genre: 'principal' })));
}
