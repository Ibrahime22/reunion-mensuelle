# Historique des versions

## 6.0.0 — décembre 2026

### Nouveautés de la version 6.0

- **Collectes de solidarité** (décès, mariage, naissance) : montant suggéré, dons, feuille PDF
- **Référence Orange Money / Mobile Money** sur chaque versement, refusée si elle a déjà servi ; le membre télécharge son reçu
- **Annonces** sur la page des membres
- **Rapport du trésorier** d'une page avant chaque réunion
- **Bureau** : mandats, préparation d'une élection avec vote par candidat
- **Vérificateur des comptes** : nouveau rôle en lecture seule
- **Suppression d'une inscription faite par erreur** (sans paiement, présence ni vote)
- **Alertes au président** : redémarrage du serveur, copie de nuit en échec
- **Mise à jour en une commande** (`mettre-a-jour.sh`) avec copie de sécurité et retour arrière automatique
- **Anglais** pour les PDF, l'Excel et les messages envoyés aux membres
- **Version Windows (WPF)** au niveau du site

### Installer

1. Télécharger `ReunionMensuelle-v6.0.0.zip` ci-dessous.
2. Suivre [docs/INSTALLATION.md](https://github.com/Ibrahime22/reunion-mensuelle/blob/main/docs/INSTALLATION.md) (Docker, HTTPS, sauvegardes).
3. Mise à jour d'une installation existante : `./mettre-a-jour.sh ReunionMensuelle-v6.0.0.zip`

### Qualité

- 50 tests des règles (xUnit), exécutés automatiquement par GitHub Actions
- 66 étapes de parcours dans le navigateur (Playwright) en tailles ordinateur, iPad et téléphone

## Versions précédentes

- **5.0** : compte à rebours, mode sombre, prêts, amendes, budget, documents, double authentification
- **4.0** : notifications, copie de nuit, hors ligne, émargement QR, vote, factures, SMS, prévision, anglais
- **3.0** : site pour iPad, Mac, Windows et téléphone ; page des membres ; mise à jour en direct
- **2.0** : serveur, rôles, journal, caisse, reçus, procès-verbal, Excel, sauvegardes
- **1.0** : logiciel Windows (WPF) : membres, cotisations, présences
