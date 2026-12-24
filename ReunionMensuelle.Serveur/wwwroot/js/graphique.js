// Graphique à barres en SVG : une barre, deux barres côte à côte, ou une barre et un repère gris.
import * as N from './noyau.js';
const { h, nombre } = N;

const NS = 'http://www.w3.org/2000/svg';
function s(nom, attributs, ...enfants) {
  const el = document.createElementNS(NS, nom);
  for (const [cle, valeur] of Object.entries(attributs)) el.setAttribute(cle, valeur);
  el.append(...enfants);
  return el;
}

function pasRond(etendue) {
  if (etendue <= 0) return 25;
  const brut = etendue / 4, puissance = 10 ** Math.floor(Math.log10(brut)), f = brut / puissance;
  return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * puissance;
}

/**
 * donnees : [{ libelle, titre, valeur, seconde?, cible?, lignes: [texte, …] }]
 * options : titre, legende [[couleur, texte]], maximum, suffixe, hauteur
 */
export function graphique(donnees, { titre, legende, maximum, suffixe = '', hauteur = 250, ouvrir, aide }) {
  let premier = true;
  const bulle = h('div.bulle', { hidden: true });
  const zone = h('div.zone-graphique', bulle);
  const figure = h('figure.graphique', h('figcaption', titre),
    legende && h('div.legende', legende.map(([genre, texte]) => h('span', h('i.' + genre), texte))),
    ouvrir && h('p.aide.consigne', aide ?? 'Cliquez sur une barre pour voir le détail.'), zone);

  function dessiner() {
    const W = zone.clientWidth;
    if (W < 120) return;
    zone.querySelector('svg')?.remove();
    const max = maximum ?? Math.max(0, ...donnees.flatMap(d => [d.valeur, d.seconde ?? 0, d.cible ?? 0]));
    const min = Math.min(0, ...donnees.map(d => d.valeur));
    const pas = pasRond(max - min), bas = Math.floor(min / pas), n = Math.max(1, Math.ceil(max / pas) - bas);
    const abrege = v => Math.abs(v) >= 1e6 ? `${nombre(v / 1e6)} M` : nombre(v);
    const reperes = Array.from({ length: n + 1 }, (_, i) => pas * (bas + i));
    const G = Math.max(...reperes.map(v => abrege(v).length + suffixe.length)) * 7.4 + 14, H = 22, B = 26;
    const y = v => hauteur - B - (v - pas * bas) / (pas * n) * (hauteur - H - B);
    const colonne = (W - G - 4) / donnees.length;
    const svg = s('svg', { class: premier && !N.moinsDeMouvement() ? 'pousse' + (ouvrir ? ' ouvrable' : '') : ouvrir ? 'ouvrable' : '', width: W, height: hauteur, role: ouvrir ? 'group' : 'img', 'aria-label': `${titre}. ${donnees.map(d => `${d.titre} : ${d.lignes.join(', ')}`).join('. ')}` });

    for (const v of reperes) {
      svg.append(s('line', { x1: G, x2: W, y1: y(v), y2: y(v), class: v === 0 ? 'zero' : 'grille' }),
        s('text', { x: G - 8, y: y(v) + 4, 'text-anchor': 'end' }, abrege(v) + suffixe));
    }

    const barre = (x, l, v, genre) => {
      if (!v) return '';
      const a = y(Math.max(v, 0)), b = y(Math.min(v, 0)), r = Math.min(4, l / 2, b - a);
      return s('path', { class: genre, d: v > 0
        ? `M${x},${b}V${a + r}q0,${-r} ${r},${-r}h${l - 2 * r}q${r},0 ${r},${r}V${b}z`
        : `M${x},${a}H${x + l}V${b}H${x}z` });
    };

    // Les étiquettes se raréfient quand les colonnes sont étroites.
    const saut = Math.ceil(44 / colonne);
    const sommet = Math.max(...donnees.map(d => d.valeur));
    donnees.forEach((d, i) => {
      const c = G + colonne * (i + .5), groupe = s('g', { tabindex: 0, 'aria-label': `${d.titre} : ${d.lignes.join(', ')}` });
      if (d.seconde !== undefined) {
        const l = Math.min(20, colonne * .32);
        groupe.append(barre(c - l - 1, l, d.valeur, 'b1'), barre(c + 1, l, d.seconde, 'b2'));
      } else {
        const l = Math.min(30, colonne * .55);
        groupe.append(barre(c - l / 2, l, d.valeur, d.genre ?? 'b1'));
        if (d.cible) groupe.append(s('line', { x1: c - l / 2 - 4, x2: c + l / 2 + 4, y1: y(d.cible), y2: y(d.cible), class: 'cible' }));
        if (d.valeur === sommet && sommet > 0 && !svg.querySelector('.sommet')) {
          const t = d.lignes[0].replace(/^.* : /, ''), demi = t.length * 3.8;
          groupe.append(s('text', { class: 'sommet', 'text-anchor': 'middle', x: Math.min(Math.max(c, G + demi), W - demi), y: (d.cible > d.valeur && y(d.valeur) - y(d.cible) < 22 ? y(d.cible) : y(d.valeur)) - 6 }, t));
        }
      }
      groupe.append(s('rect', { x: G + colonne * i, y: 0, width: colonne, height: hauteur, class: 'cible-souris' }));
      if (i % saut === 0) groupe.append(s('text', { x: c, y: hauteur - 8, 'text-anchor': 'middle' }, d.libelle));
      const montrer = () => {
        bulle.replaceChildren(h('strong', d.titre), ...d.lignes.map(t => h('span', t)));
        bulle.hidden = false;
        const l = bulle.offsetWidth;
        bulle.style.left = `${Math.max(0, c + colonne / 2 + l <= W ? c + colonne / 2 : c - colonne / 2 - l)}px`;
      };
      const cacher = () => { bulle.hidden = true; };
      for (const e of ['pointerenter', 'focus']) groupe.addEventListener(e, montrer);
      const lancer = () => N.essayer(() => ouvrir(d, i));
      groupe.addEventListener('click', () => ouvrir ? lancer() : montrer());
      groupe.addEventListener('keydown', e => { if (ouvrir && (e.key === 'Enter' || e.key === ' ')) { e.preventDefault(); lancer(); } });
      if (ouvrir) groupe.setAttribute('role', 'button');
      for (const e of ['pointerleave', 'blur']) groupe.addEventListener(e, cacher);
      svg.append(groupe);
    });
    zone.prepend(svg);
    premier = false;
  }
  let largeur = 0;
  new ResizeObserver(() => { if (zone.clientWidth !== largeur) { largeur = zone.clientWidth; dessiner(); } }).observe(zone);
  return figure;
}

export const LEGENDE_COTISATIONS = [['b1', 'Collecté'], ['cible', 'Attendu']];
export const LEGENDE_CAISSE = [['b1', 'Reçu'], ['b2', 'Dépensé']];
