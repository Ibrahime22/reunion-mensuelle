# Réunion mensuelle : logiciel de gestion d'une association

[![Tests](https://github.com/Ibrahime22/reunion-mensuelle/actions/workflows/tests.yml/badge.svg)](https://github.com/Ibrahime22/reunion-mensuelle/actions/workflows/tests.yml)
[![Version](https://img.shields.io/github/v/release/Ibrahime22/reunion-mensuelle?label=version)](https://github.com/Ibrahime22/reunion-mensuelle/releases/latest)
[![Licence MIT](https://img.shields.io/badge/licence-MIT-blue)](LICENSE)

**Français** · [English](README.en.md)

Logiciel complet pour gérer une association qui se réunit chaque mois : membres, réunions, cotisations, caisse, solidarité et information des membres. Il a été conçu pour un groupe guinéen (réunion le premier dimanche du mois, devise GNF, membres au pays et dans la diaspora) et fonctionne sur iPad, Mac, PC Windows et téléphone.

![Émargement par code QR et vote sur téléphone](docs/captures/demo.gif)

*Émargement par code QR, puis vote en direct depuis le téléphone des membres.*

![Accueil](docs/captures/accueil.jpg)

## Fonctionnalités

**Membres**
- Inscription avec identifiant unique (initiale du nom + 5 chiffres), cotisation propre à chaque membre, alerte de doublon
- Dossier complet : paiements, présences, amendes, prêts ; langue des messages (français ou anglais)
- Inscription par lien envoyé par WhatsApp ou SMS, validée par le bureau ; photo de profil et nom du père
- Compte de chaque membre (identifiant + mot de passe choisi), mot de passe provisoire donné par le président
- **Inscription de tous les membres depuis Excel** : modèle avec les champs du formulaire, chaque ligne vérifiée avant l'inscription
- **Membres à l'extérieur du pays** : liste des pays avec indicatif, ville, heure de la réunion à l'heure locale, filtre dédié
- **Liste imprimable des membres** (PDF ou Excel) avec présences, absences et assiduité (régulier, irrégulier, souvent absent)

**Espace du membre (téléphone)**
- Onglets Accueil, Cotisations, Réunions, Documents, Profil ; application installable sur l'écran d'accueil
- Paiement Orange Money, Mobile Money ou en espèces déclaré par le membre, confirmé par le trésorier, reçu automatique
- Amendes à régler affichées sur l'accueil du membre, avec notification
- Absence annoncée à l'avance, correction de coordonnées validée par le secrétaire
- Relevé annuel PDF, procès-verbaux et décisions, agenda .ics avec rappel la veille
- Notifications (vote, annonce, rappel, paiement confirmé), appareils connectés et « Se déconnecter partout »
- **Paiement reçu** : notification au membre dès que le trésorier encaisse (deux minutes plus tard, le temps d'un « Annuler »), reçu sur l'accueil de son espace

**Tableau de bord du président**
- Somme en caisse et son évolution, part des cotisations reçues, présence moyenne, membres actifs
- Graphiques : caisse année par année, présence aux 12 dernières réunions, cotisations par année
- **Membres à surveiller** (absences de suite, présence faible, 3 mois de retard et plus), avec un bouton pour leur écrire

**Site d'essai**
- Une copie à part (`https://essai.votre-domaine`), avec des membres fictifs et une réunion tous les jours, pour s'entraîner sans toucher aux vraies données ; « Recommencer l'essai » remet tout comme au premier jour

**Réunions**
- Réunions de l'année créées automatiquement, compte à rebours, heure de Guinée en direct
- Présences, absences excusées, alerte après plusieurs absences de suite
- **Réunion en cours, pas à pas** : émargement, encaissements, points et votes, clôture et rapport partagé
- Ordre du jour minuté, décisions avec responsable et échéance, procès-verbal PDF
- **Rapport complet de chaque réunion** (PDF) : présences, cotisations et dépenses du jour, caisse avant et après, décisions et votes
- Émargement par code QR (le code change toutes les 30 secondes)
- Vote secret en ligne depuis le téléphone, voix de la salle, élection du bureau

**Argent**
- Cotisations mois par mois, retards, rappels WhatsApp et SMS, reçus PDF
- **Paiement d'avance** (3, 6 mois, toute l'année, jusqu'à 24 mois) avec la date de chaque réunion couverte sur le reçu
- Référence Orange Money / Mobile Money, refusée si elle a déjà servi
- Caisse en temps réel, factures jointes, budget par catégorie, prévision de fin d'année
- Collectes de solidarité (décès, mariage, naissance), amendes, prêts avec échéancier
- Rapport du trésorier, rapport annuel (PDF) et classeur de l'année (Excel)

**Exploitation**
- 4 rôles : président, trésorier, secrétaire, vérificateur des comptes (lecture seule)
- Mise à jour en direct sur tous les écrans ouverts, notifications Web Push
- Mode hors ligne avec file de synchronisation sans doublon
- Copie chiffrée chaque nuit hors du serveur, alertes au président, mise à jour en une commande
- Interface, documents et messages en français et en anglais ; mode sombre ; texte agrandi

| Réunion et ordre du jour | Émargement par code QR |
|---|---|
| ![Réunion](docs/captures/reunion-points.jpg) | ![Code QR](docs/captures/emargement-qr.jpg) |
| **Collectes de solidarité** | **Graphique des cotisations** |
| ![Collectes](docs/captures/caisse-collectes.jpg) | ![Graphique](docs/captures/cotisations-graphique.jpg) |
| **Mode sombre** | **Interface en anglais** |
| ![Mode sombre](docs/captures/sombre.jpg) | ![Anglais](docs/captures/anglais.jpg) |

**Espace du membre sur téléphone** : accueil, paiement Orange Money, documents.

![Espace du membre](docs/captures/telephone.jpg)

*Les noms et montants des captures sont des données de démonstration.*

## Technologies

| Partie | Technologies |
|---|---|
| Serveur | C#, .NET 10, ASP.NET Core (minimal API), Server-Sent Events |
| Base de données | SQLite (Microsoft.Data.Sqlite) |
| Site web | JavaScript (modules ES, sans cadre), HTML, CSS, PWA (service worker) |
| Logiciel Windows | WPF (.NET 10), MVVM, XAML |
| Sécurité | Rôles vérifiés côté serveur, PBKDF2, TOTP (double authentification), cookies HttpOnly/SameSite, CSP, limitation des requêtes |
| Documents | Générateurs PDF et Excel écrits dans le projet |
| Tests | xUnit (50 tests des règles), Playwright (66 étapes de parcours) |
| Déploiement | Docker Compose, Caddy (HTTPS automatique), script Bash de mise à jour avec retour arrière |

Environ 13 700 lignes de code : 8 068 en C#, 3 389 en JavaScript, 1 890 en XAML, 323 en CSS.

## Architecture

```
Appareils (iPad, Mac, Windows, téléphones)          Membres (page personnelle)
                 │                                          │
                 └──────────────── HTTPS (Caddy) ───────────┘
                                     │
                   Serveur ASP.NET Core (.NET 10)
          API par rôle · temps réel · PDF/Excel · notifications
                                     │
            SQLite ─── copie chiffrée chaque nuit (S3 ou dossier)
```

| Projet | Contenu |
|---|---|
| `ReunionMensuelle.Core` | Modèles, règles métier, base de données, services, documents |
| `ReunionMensuelle.Serveur` | API, notifications, SMS, sauvegardes, alertes, site web (`wwwroot`) |
| `ReunionMensuelle` | Logiciel Windows (WPF) |
| `ReunionMensuelle.Tests` | Tests des règles |

## Démarrer

Avec le SDK .NET 10 :

```bash
dotnet run --project ReunionMensuelle.Serveur
```

Puis ouvrir http://localhost:5080 et créer le compte du président avec le code d'installation affiché dans le terminal.

Tests :

```bash
dotnet test ReunionMensuelle.Tests
```

Ils tournent aussi automatiquement sur GitHub à chaque envoi de code (Linux pour les règles et le serveur, Windows pour le logiciel WPF).

La dernière version prête à installer se télécharge dans [Releases](https://github.com/Ibrahime22/reunion-mensuelle/releases).

Installation sur un serveur (Docker, HTTPS, sauvegardes, alertes, mises à jour) : voir [docs/INSTALLATION.md](docs/INSTALLATION.md).

## Organisation du projet

Le projet suit Scrum : backlog, sprints et tâches sont dans l'onglet [Issues](https://github.com/Ibrahime22/reunion-mensuelle/issues) et les [jalons](https://github.com/Ibrahime22/reunion-mensuelle/milestones). Voir aussi [docs/SCRUM.md](docs/SCRUM.md).

## Licence

[MIT](LICENSE)

## Auteur

**Ibrahima Diallo**, développeur logiciel
[LinkedIn](https://www.linkedin.com/in/ibrahima-diallo-31b52b160) · [Portfolio](https://portfolio-ibrahima-diallo.vercel.app)
