// Service worker : le site s'ouvre sans Internet, et les notifications arrivent même application fermée.
// Les fichiers du site sont toujours demandés d'abord au serveur (dernière version), puis pris dans la copie
// gardée sur l'appareil si le réseau ne répond pas.
const SITE = 'site-v14';
const FICHIERS = [
  './', 'index.html', 'membre.html', 'style.css', 'manifest.webmanifest', 'manifest-membre.webmanifest',
  'js/app.js', 'js/noyau.js', 'js/general.js', 'js/membres.js', 'js/reunions.js', 'js/argent.js', 'js/graphique.js', 'js/membre.js', 'js/messages.js', 'js/collectes.js', 'js/bureau.js', 'js/demandes.js', 'js/seance.js', 'js/aide.js', 'js/tableau.js',
  'js/vendeur/qrcode.js', 'js/langue.js', 'js/anglais.js', 'img/logo.svg', 'img/logo-clair.svg', 'img/tissu.svg', 'img/icone-192.png',
  'police/atkinson.woff2', 'police/atkinson-ext.woff2'
];

self.addEventListener('install', e => e.waitUntil((async () => {
  const cache = await caches.open(SITE);
  // Un fichier absent ne doit pas empêcher l'installation.
  await Promise.all(FICHIERS.map(f => cache.add(new Request(f, { cache: 'no-cache' })).catch(() => {})));
  await self.skipWaiting();
})()));

self.addEventListener('activate', e => e.waitUntil((async () => {
  for (const nom of await caches.keys()) if (nom.startsWith('site-') && nom !== SITE) await caches.delete(nom);
  await self.clients.claim();
})()));

self.addEventListener('fetch', e => {
  const url = new URL(e.request.url);
  // Les données (api, documents) sont gérées par la page ; seuls les fichiers du site passent ici.
  if (e.request.method !== 'GET' || url.origin !== location.origin || /^\/(api|documents|hors-ligne)\//.test(url.pathname)) return;
  e.respondWith((async () => {
    const cache = await caches.open(SITE);
    try {
      const reponse = await fetch(e.request, { signal: AbortSignal.timeout(6000) });
      if (reponse.ok) cache.put(e.request, reponse.clone());
      return reponse;
    } catch {
      return (await cache.match(e.request, { ignoreSearch: true }))
        ?? (e.request.mode === 'navigate' ? await cache.match(url.pathname.endsWith('membre.html') ? 'membre.html' : 'index.html') : undefined)
        ?? Response.error();
    }
  })());
});

self.addEventListener('push', e => {
  let m = { titre: 'Thierno Samba', texte: '' };
  try { m = { ...m, ...e.data.json() }; } catch { /* message vide */ }
  e.waitUntil(self.registration.showNotification(m.titre, {
    body: m.texte, icon: 'img/icone-192.png', badge: 'img/icone-192.png', tag: /^(Réunion|Meeting)/.test(m.texte) ? 'rappel' : undefined,
    // Notifications des membres : un clic ouvre leur espace (et non l'administration).
    data: { url: m.url || './' }
  }));
});

self.addEventListener('notificationclick', e => {
  e.notification.close();
  const url = new URL(e.notification.data?.url || './', self.registration.scope).href;
  const espaceMembre = url.includes('membre.html');
  e.waitUntil(self.clients.matchAll({ type: 'window' }).then(fenetres => {
    const ouverte = fenetres.find(f => f.url.includes('membre.html') === espaceMembre);
    return ouverte ? ouverte.focus() : self.clients.openWindow(url);
  }));
});
