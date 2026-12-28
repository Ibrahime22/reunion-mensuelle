// Messages envoyés aux membres (WhatsApp, SMS, courriel), dans la langue choisie dans la fiche de chaque membre.
// Ces textes ne passent pas par la traduction de l'écran : ils suivent la langue du membre, pas celle de l'administrateur.

const formats = {
  fr: new Intl.DateTimeFormat('fr-FR', { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' }),
  en: new Intl.DateTimeFormat('en-GB', { timeZone: 'UTC', weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
};
const nombres = new Intl.NumberFormat('fr-CA', { maximumFractionDigits: 2 });

/** Date longue dans la langue du message (« dimanche 3 janvier 2027 », « Sunday 3 January 2027 »). */
export const dateDans = (langue, iso) => {
  const t = formats[langue === 'en' ? 'en' : 'fr'].format(new Date(iso + 'T00:00:00Z'));
  return langue === 'en' ? t : t.replace(/ 1 /, ' 1er ');
};
export const somme = (v, devise) => `${nombres.format(v)} ${devise}`;

const MODELES = {
  rappel: {
    fr: v => `Bonjour ${v.nom},\n\nSauf erreur de notre part, il reste ${v.montant} de cotisation à régler (${v.mois} mois). Si vous avez déjà payé, dites-le-nous pour corriger.\n\nMerci, ${v.groupe}`,
    en: v => `Hello ${v.nom},\n\nUnless we are mistaken, ${v.montant} of contributions remain to be paid (${v.mois} month${v.mois > 1 ? 's' : ''}). If you have already paid, please tell us so we can correct it.\n\nThank you, ${v.groupe}`
  },
  absences: {
    fr: v => `Bonjour ${v.nom},\n\nNous ne vous avons pas vu aux dernières réunions. Nous espérons que tout va bien et serions heureux de vous revoir.\n\n${v.groupe}`,
    en: v => `Hello ${v.nom},\n\nWe have not seen you at the last meetings. We hope all is well and would be happy to see you again.\n\n${v.groupe}`
  },
  lien: {
    fr: v => `Bonjour ${v.nom},\n\nVoici votre espace personnel (${v.groupe}). Vous y verrez vos cotisations, vos présences, les annonces et les collectes :\n${v.lien}\n\nOuvrez-le, puis créez votre mot de passe : vous pourrez ensuite vous connecter depuis n'importe quel téléphone avec votre identifiant ${v.code}.\n\nCe lien est personnel, ne le partagez pas.`,
    en: v => `Hello ${v.nom},\n\nHere is your personal space (${v.groupe}). You will find your contributions, your attendance, announcements and collections:\n${v.lien}\n\nOpen it, then create your password: you will then be able to sign in from any phone with your ID ${v.code}.\n\nThis link is personal, please do not share it.`
  },
  inscription: {
    fr: v => `Bonjour${v.nom ? ' ' + v.nom : ''},\n\nVous êtes invité(e) à vous inscrire à ${v.groupe}. Remplissez votre fiche (avec le nom de votre père et, si vous voulez, votre photo) et choisissez votre mot de passe :\n${v.lien}\n\nVotre identifiant vous sera donné tout de suite. Le lien sert une seule fois, pendant 30 jours.`,
    en: v => `Hello${v.nom ? ' ' + v.nom : ''},\n\nYou are invited to join ${v.groupe}. Fill in your details (including your father's name and, if you wish, your photo) and choose your password:\n${v.lien}\n\nYou will get your member ID straight away. The link works once, for 30 days.`
  },
  recu: {
    fr: v => `Bonjour ${v.nom},\n\nNous avons bien reçu votre paiement de ${v.montant} (${v.mois} mois${v.jusqua ? `, jusqu'à la réunion du ${v.jusqua}` : ''}). Merci !\n\nVotre reçu est dans votre espace :\n${v.lien}\n\n${v.groupe}`,
    en: v => `Hello ${v.nom},\n\nWe have received your payment of ${v.montant} (${v.mois} month${v.mois > 1 ? 's' : ''}). Thank you!\n\nYour receipt is in your space:\n${v.lien}\n\n${v.groupe}`
  },
  motDePasse: {
    fr: v => `Bonjour ${v.nom},\n\nVoici votre nouveau mot de passe provisoire pour votre espace ${v.groupe} :\n\nIdentifiant : ${v.code}\nMot de passe : ${v.motDePasse}\n\nConnectez-vous ici, puis choisissez votre propre mot de passe :\n${v.lien}`,
    en: v => `Hello ${v.nom},\n\nHere is your new temporary password for your ${v.groupe} space:\n\nID: ${v.code}\nPassword: ${v.motDePasse}\n\nSign in here, then choose your own password:\n${v.lien}`
  },
  collecte: {
    fr: v => `Bonjour ${v.nom},\n\n${v.groupe} organise une collecte : ${v.titre}.${v.motif ? `\n${v.motif}` : ''}\n\n${v.demande ? `Montant demandé à chaque membre : ${v.demande}.` : 'Chacun donne ce qu\'il peut.'}${v.donne ? ` Vous avez déjà donné ${v.donne}, merci.` : ''}${v.echeance ? `\nDate limite : ${v.echeance}.` : ''}\n\nMerci pour votre soutien.`,
    en: v => `Hello ${v.nom},\n\n${v.groupe} is organising a collection: ${v.titre}.${v.motif ? `\n${v.motif}` : ''}\n\n${v.demande ? `Amount requested from each member: ${v.demande}.` : 'Everyone gives what they can.'}${v.donne ? ` You have already given ${v.donne}, thank you.` : ''}${v.echeance ? `\nDeadline: ${v.echeance}.` : ''}\n\nThank you for your support.`
  },
  invitation: {
    fr: v => `Bonjour,\n\nLa réunion (${v.groupe}) aura lieu le ${v.date}, de 8 h 30 à 10 h (heure de Guinée).${v.lieu ? `\nLieu : ${v.lieu}` : ''}${v.ordre ? `\n\nOrdre du jour :\n${v.ordre}` : ''}\n\nMerci de prévenir en cas d'absence.`,
    en: v => `Hello,\n\nThe meeting (${v.groupe}) will take place on ${v.date}, from 8:30 to 10:00 a.m. (Guinea time).${v.lieu ? `\nPlace: ${v.lieu}` : ''}${v.ordre ? `\n\nAgenda:\n${v.ordre}` : ''}\n\nPlease let us know if you cannot come.`
  },
  invitationSms: {
    fr: v => `${v.groupe} : réunion le ${v.date}, de 8 h 30 à 10 h (heure de Guinée).${v.lieu ? ` Lieu : ${v.lieu}.` : ''} Merci de prévenir en cas d'absence.`,
    en: v => `${v.groupe}: meeting on ${v.date}, 8:30 to 10:00 a.m. (Guinea time).${v.lieu ? ` Place: ${v.lieu}.` : ''} Please tell us if you cannot come.`
  },
  annonce: {
    fr: v => `${v.groupe} : ${v.titre}\n\n${v.texte}`,
    en: v => `${v.groupe}: ${v.titre}\n\n${v.texte}`
  }
};

/** Texte d'un message dans la langue « fr » ou « en ». Les dates (v.date, v.echeance) sont données en AAAA-MM-JJ. */
export function message(cle, langue, v) {
  const l = langue === 'en' ? 'en' : 'fr';
  const valeurs = { ...v };
  for (const k of ['date', 'echeance']) if (valeurs[k] && /^\d{4}-\d{2}-\d{2}$/.test(valeurs[k])) valeurs[k] = dateDans(l, valeurs[k]);
  return MODELES[cle][l](valeurs);
}

/** Les deux versions l'une sous l'autre, pour un message collé dans un groupe où les deux langues sont parlées. */
export const bilingue = (cle, v) => `${message(cle, 'fr', v)}\n\n— English —\n\n${message(cle, 'en', v)}`;
