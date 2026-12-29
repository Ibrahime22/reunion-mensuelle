# Historique des versions

## 6.5.2 — décembre 2026

- **Tableau de bord** : les grands montants des tuiles (somme totale de la réunion) ne sont plus coupés au milieu du mot « GNF » sur un écran d'ordinateur portable

## 6.5.1 — décembre 2026

- **Paiement en espèces déclaré par le membre** : dans « Payer ma cotisation », le membre choisit Orange Money, Mobile Money ou « En espèces (comptant) » ; pour les espèces, pas de référence, seulement à qui l'argent a été remis (facultatif). Le trésorier confirme quand il a bien reçu l'argent ; le versement est enregistré « Comptant » avec son reçu
- **Amendes visibles par le membre** : carte rouge « Mes amendes » sur l'accueil de son espace, détail et total en haut de « Mes cotisations », amendes réglées gardées en historique, notification dès qu'une amende est ajoutée (à la main ou à la fin de la réunion pour une absence non excusée)

## 6.5.0 — décembre 2026

- **Site d'essai** (`https://essai.votre-domaine`) : membres fictifs, réunion du mois chaque jour et toute la journée, données à part du vrai site ; bandeau « Site d'essai » partout et bouton « Recommencer l'essai » (les comptes du bureau sont gardés)
- **Paiement reçu** : le membre reçoit une notification dès qu'un paiement est encaissé par le bureau (après 2 minutes, pour qu'« Annuler » l'arrête) ; le dernier paiement et son reçu s'affichent en haut de son espace ; bouton WhatsApp (ou SMS) dans le message de confirmation pour le prévenir aussi
- **Tableau de bord du président** : caisse et évolution, part des cotisations reçues, présence moyenne, membres actifs, graphiques sur plusieurs années, membres à surveiller avec un bouton pour leur écrire ; imprimable
- **Copie hors du serveur en quelques questions** : `regler-copie.sh` écrit les réglages (Oracle Object Storage ou autre stockage S3) et envoie une première copie pour vérifier ; commande `copie-externe` du serveur

## 6.4.1 — décembre 2026

- **Envoyer les liens d'activation à tous les membres** : un clic crée le lien personnel de chaque membre qui n'a pas encore de mot de passe (par exemple après une inscription depuis Excel), puis les messages WhatsApp ou SMS sont prêts l'un après l'autre, dans la langue de chacun. Le bouton est dans Membres, proposé juste après un import Excel, et rappelé dans « À faire » pour le secrétaire.

## 6.4.0 — décembre 2026

Plus fluide et plus simple à prendre en main :

- **Réunion en cours, pas à pas** : un seul écran en quatre étapes (émargement, encaissements, points et votes, clôture), ouvert depuis l'accueil le jour de la réunion
- **Encaisser depuis la liste de présence** et depuis la recherche : le paiement s'ouvre dans une petite fenêtre (mois en retard ou paiement d'avance, avec les dates des réunions couvertes)
- **Rapport partagé à la fin de la réunion** : « Terminer la réunion » propose de partager le rapport complet (feuille de partage du téléphone, ou WhatsApp sur ordinateur)
- **Accueil « À faire »** selon le rôle : paiements Orange Money à confirmer, inscriptions à valider, absences annoncées, corrections, décisions en retard, retards à relancer
- **Relance des retards en série** : les messages WhatsApp ou SMS prêts l'un après l'autre, dans la langue de chaque membre
- **Recherche qui agit** : Encaisser, WhatsApp ou Dossier directement depuis les résultats
- **« Annuler » après une action** (paiement, opération de caisse, don) pendant 10 secondes, au lieu d'une confirmation avant
- **Menu en quatre groupes** (Réunion, Argent, Membres, Réglages), repliables, avec un chiffre pour ce qui attend une réponse
- **Téléphone** : barre en bas pour le bureau, gros boutons faciles à toucher
- **Visite guidée** à la première connexion de chaque administrateur, et **aide « ? »** sur chaque page
- Version Windows : « À faire » sur le tableau de bord, « Encaisser » dans la liste de présence

### Qualité

- 64 tests des règles (xUnit)
- 113 étapes de parcours dans le navigateur (Playwright)

## 6.3.0 — décembre 2026

- **Inscription depuis Excel** : modèle à télécharger avec exactement les champs du formulaire, réimport avec vérification de chaque ligne (champs obligatoires, doublons, dates, montants) ; les lignes correctes sont inscrites d'un coup, les autres sont signalées. Fichiers .xlsx (Excel, LibreOffice, Google Sheets) et .csv
- **Paiement d'avance** : durées toutes prêtes (1 à 24 mois, toute l'année suivante), date de chaque réunion couverte à l'écran et sur le reçu, « payé jusqu'à la réunion du … » dans l'espace du membre
- **Membres à l'extérieur du pays** : liste de 51 pays avec indicatif ajouté au numéro (WhatsApp et SMS), ville au lieu de commune, quartier facultatif, heure de la réunion à l'heure locale du membre, filtre « À l'extérieur du pays »
- **Rapport complet de chaque réunion** (PDF) : présences, absents et motifs, cotisations encaissées ce jour-là (dont l'avance), cotisations du mois et retards, amendes, dons, autres dépenses, caisse avant et après, points, décisions et votes, signatures
- **Liste des membres imprimable** (PDF ou Excel) : présences, absences excusées ou non, taux de présence et assiduité (régulier 80 % et plus, irrégulier, souvent absent), par année ou depuis le début
- **Liste des membres dans l'ordre d'inscription** : les premiers inscrits en haut, le dernier en bas (écran, PDF, Excel, version Windows)
- **Un membre déjà inscrit peut devenir administrateur** (président, trésorier, secrétaire, vérificateur) : son nom et un identifiant sont remplis
- Version Windows au même niveau ; protocole 9

### Qualité

- 64 tests des règles (xUnit)
- 105 étapes de parcours dans le navigateur (Playwright)

## 6.2.0 — décembre 2026

### Espace du membre, version professionnelle

- **Onglets** Accueil, Cotisations, Réunions, Documents, Profil, avec barre en bas de l'écran sur téléphone
- **Accueil** : à jour ou montant en retard, prochaine réunion, vote en cours, demandes en attente, annonces
- **Paiement Orange Money / Mobile Money déclaré** par le membre, confirmé ou refusé par le trésorier (reçu automatique)
- **Absence annoncée** à l'avance, excusée ou refusée par le secrétaire
- **Correction de coordonnées** demandée par le membre, validée par le secrétaire (ancien et nouveau côte à côte)
- **Agenda** (.ics, rappel la veille), **relevé annuel PDF**, **procès-verbaux et décisions** lisibles par les membres
- **Notifications au membre** : vote ouvert, annonce, rappel de réunion, réponses du bureau
- **Application installable** sur l'écran d'accueil (Android, iPhone)
- **Mes appareils connectés** et **Se déconnecter partout**
- Nouvelle page **Demandes des membres** pour le bureau ; version Windows au même niveau

### Qualité

- 59 tests des règles (xUnit)
- 95 étapes de parcours dans le navigateur (Playwright)

## 6.1.0 — décembre 2026

- **Inscription par lien** envoyé par WhatsApp ou SMS, validée par le bureau ; identifiant attribué automatiquement
- **Comptes des membres** : identifiant + mot de passe choisi par le membre ; mot de passe provisoire donné par le président
- **Photo de profil** et **nom du père**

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
