// Langue de l'interface (français par défaut, ou anglais), gardée sur l'appareil.
import { traduireLaPage } from './anglais.js';

export const langue = (() => { try { return localStorage.getItem('langue') === 'en' ? 'en' : 'fr'; } catch { return 'fr'; } })();
export const locale = langue === 'en' ? 'en-CA' : 'fr-CA';

/** Change de langue : la page se recharge, dans la nouvelle langue. */
export function changerLangue(l) {
  try { localStorage.setItem('langue', l); } catch { /* navigation privée : la langue ne sera pas gardée */ }
  location.reload();
}

document.documentElement.lang = langue;
if (langue === 'en') traduireLaPage();

// ---------- Affichage : mode sombre et taille du texte, gardés sur l'appareil ----------

const lire = (cle, defaut) => { try { return localStorage.getItem(cle) ?? defaut; } catch { return defaut; } };
export const affichage = { theme: lire('theme', 'auto'), taille: lire('taille', 'normal') };
const sombreAppareil = matchMedia('(prefers-color-scheme: dark)');

export function appliquerAffichage() {
  const sombre = affichage.theme === 'sombre' || (affichage.theme === 'auto' && sombreAppareil.matches);
  document.documentElement.dataset.theme = sombre ? 'sombre' : 'clair';
  document.documentElement.dataset.taille = affichage.taille;
  document.querySelector('meta[name=theme-color]')?.setAttribute('content', sombre ? '#14243D' : '#1E3B62');
  document.dispatchEvent(new Event('affichage'));
}

export function changerAffichage(cle, valeur) {
  affichage[cle] = valeur;
  try { localStorage.setItem(cle, valeur); } catch { /* navigation privée */ }
  appliquerAffichage();
}

export const estSombre = () => document.documentElement.dataset.theme === 'sombre';
export const TAILLES = ['normal', 'grand', 'tres-grand'];

sombreAppareil.addEventListener('change', appliquerAffichage);
appliquerAffichage();
