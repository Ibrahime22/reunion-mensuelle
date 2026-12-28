# Thierno Samba : réunion mensuelle, version 6.0

Gestion d'un groupe qui se réunit le premier dimanche de chaque mois, de 8 h 30 à 10 h (heure de Guinée), depuis 2017.

L'application est un **site web** : la même pour iPad, Mac, Windows et téléphone. Elle peut aussi s'installer sur chaque appareil avec sa propre icône.

## 1. Essayer sur un Mac ou un PC

1. Installez le **SDK .NET 10** : https://dotnet.microsoft.com/download (sur Mac, choisissez Arm64 pour une puce Apple M1 ou plus récente, x64 pour un Mac Intel).
2. Décompressez ce dossier, ouvrez le Terminal et allez dans le dossier : tapez `cd `, glissez le dossier dans la fenêtre, puis Entrée.
3. Lancez :

   ```
   dotnet run --project ReunionMensuelle.Serveur
   ```

4. Ouvrez http://localhost:5080 dans le navigateur.
5. Copiez le **code d'installation** affiché dans le Terminal, et créez le compte du président.

Pour l'ouvrir aussi depuis un téléphone ou une tablette du même Wi-Fi (émargement par code QR, vote, page des membres) :

   ```
   dotnet run --project ReunionMensuelle.Serveur -- --urls http://0.0.0.0:5080
   ```

   puis ouvrez http://ADRESSE-DU-MAC:5080 sur le Mac et sur le téléphone (adresse du Mac : `ipconfig getifaddr en0` dans le Terminal).

Pour arrêter : Ctrl + C dans le Terminal. Les données d'essai sont dans le dossier `donnees` ; supprimez-le pour repartir de zéro.

## 2. Mettre en ligne

Il faut un petit serveur Linux (1 Go de mémoire suffit), Docker, et un nom de domaine qui pointe vers son adresse IP.

**En une commande** (serveur Ubuntu neuf) : envoyez le zip et `installer-serveur.sh` sur le serveur, puis lancez `bash installer-serveur.sh votre-domaine.com ReunionMensuelle-v6.2.0.zip`. Le script installe Docker, ouvre les ports 80 et 443, crée `.env` avec un code d'installation tiré au hasard, démarre le site en HTTPS et affiche le code à saisir.

**À la main** :

1. Copiez ce dossier sur le serveur.
2. Copiez `exemple.env` sous le nom `.env`, puis écrivez votre domaine et un long code d'installation.
3. Lancez `docker compose up -d --build`, avec les ports 80 et 443 ouverts. Le certificat HTTPS est obtenu tout seul.
4. Ouvrez `https://votre-domaine` et créez **tout de suite** le compte du président.

### Mettre à jour le serveur (une seule commande)

Copiez le zip de la nouvelle version sur le serveur, puis, dans le dossier du serveur (celui qui contient `.env`) :

```
chmod +x mettre-a-jour.sh
./mettre-a-jour.sh ~/ReunionMensuelle-v6.0.0.zip
```

Le script sauvegarde d'abord la base (copie dans `sauvegardes-maj/`), garde l'ancienne version, installe la nouvelle sans toucher au fichier `.env`, reconstruit, puis vérifie que le site répond. Si le site ne répond pas, il remet l'ancienne version tout seul. Pour la toute première fois (passage de la 5 à la 6), copiez d'abord `mettre-a-jour.sh` depuis le zip dans le dossier du serveur.

### Copie chiffrée hors du serveur (fortement conseillé)

Chaque nuit, entre 2 h et 5 h (heure de Guinée), le serveur peut chiffrer la base et l'envoyer dans un stockage à part. Pour la régler, dans le dossier du serveur :

```
bash regler-copie.sh
```

Le script demande la phrase secrète (à noter sur papier), le stockage (Oracle Object Storage conseillé : gratuit jusqu'à 20 Go ; ou tout stockage compatible S3), le bucket et les deux clés, les écrit dans `.env`, redémarre le site et envoie aussitôt une première copie pour vérifier. Avec Oracle : créez un bucket privé dans le compartiment racine, puis une « clé secrète client » (Profil › Clés secrètes client) ; l'espace de noms (namespace) est affiché sur la page du bucket.

### Site d'essai

Le site d'essai démarre avec le vrai site, à l'adresse `https://essai.votre-domaine` (DuckDNS envoie aussi ce sous-domaine vers le serveur). Il a sa propre base, des membres fictifs, et la réunion du mois y a lieu chaque jour, toute la journée. Le premier compte se crée avec le même code d'installation que le vrai site. Rien n'y est envoyé hors du serveur (pas de copie de nuit, pas de rappels, pas d'alertes).

### Alertes au président

Le président est prévenu (notification sur ses appareils où les notifications sont activées) si la copie de nuit échoue, si aucune copie n'est faite hors du serveur depuis 36 heures, si la sauvegarde quotidienne échoue ou si le serveur redémarre. Pour recevoir aussi un courriel, remplissez `ALERTE_COURRIEL` et les réglages `SMTP_…` dans `.env` (avec Gmail : `smtp.gmail.com`, port 587, et un « mot de passe d'application » créé dans le compte Google), puis relancez `docker compose up -d`. Paramètres, « État du serveur », montre la version, la dernière copie et la dernière alerte, avec un bouton d'essai.

## 3. Installer sur les appareils

| Appareil | Comment |
|---|---|
| Windows | Dans Edge ou Chrome, icône d'installation à droite de l'adresse, puis Installer |
| iPad, iPhone | Dans Safari, Partager, puis « Sur l'écran d'accueil » |
| Mac | Dans Safari, Fichier, « Ajouter au Dock » |

**Mises à jour** : remplacez les fichiers sur le serveur, puis relancez `docker compose up -d --build`. Tous les appareils ont la nouvelle version au chargement suivant. Les données restent dans le volume `donnees`.

## Page personnelle des membres

Dans le dossier d'un membre, onglet « Page du membre », créez un lien et envoyez-le-lui par WhatsApp. Il voit ses cotisations, ses versements et ses présences, sans compte et sans rien pouvoir modifier. Toute personne qui a le lien peut voir la page : en cas de doute, créez un nouveau lien, l'ancien cesse de fonctionner.

## Écrans vivants

- Ce qu'un administrateur enregistre apparaît tout de suite sur les autres appareils ouverts, avec une petite annonce en bas de l'écran. Si quelqu'un est en train d'écrire, l'écran attend qu'il ait fini.
- Notifications : dans Paramètres, « Activer les notifications ». L'appareil prévient alors des modifications faites par les autres et rappelle la réunion la veille et le jour même. Sur iPad, il faut d'abord installer le site sur l'écran d'accueil (iPadOS 16.4 ou plus). Les notifications arrivent tant que le site est ouvert, même en arrière-plan.
- Un clic sur une barre de graphique ouvre le détail du mois, de l'année ou de la réunion. Un clic sur un titre de colonne trie le tableau.
- La recherche en haut du menu trouve un membre par identifiant, nom ou numéro, ou cherche le texte dans les points et décisions.

## Nouveautés de la version 6.0

- **Collectes ponctuelles** (Caisse, onglet Collectes) : une somme demandée à tous les membres pour un décès, un mariage, une naissance… Suivi de qui a donné, rappels WhatsApp ou SMS, feuille PDF. Chaque don entre dans la caisse.
- **Orange Money et Mobile Money** : la référence de la transaction est notée avec le paiement, et refusée si elle a déjà servi. Le membre télécharge son reçu depuis sa page.
- **Annonces aux membres** (page « Annonces et bureau ») : affichées en haut de la page de chaque membre jusqu'à une date, et faciles à copier dans le groupe WhatsApp.
- **Rapport du trésorier** (Accueil) : une page PDF à lire en début de réunion.
- **Bureau** : postes et mandats, actuels et passés, affichés sur la page des membres ; préparation d'une élection avec le vote en ligne.
- **Vérificateur des comptes** : un rôle qui voit tout et ne modifie rien.
- **Inscription par erreur** : supprimable tant que le membre n'a aucun historique.
- **Alertes au président** et **mise à jour en une commande** (voir « Mettre en ligne »).
- **Anglais** : PDF, Excel et messages aux membres dans la langue choisie (langue de l'écran pour les documents, langue de la fiche du membre pour ses messages, son reçu et sa page).
- **Version Windows** : amendes, prêts, référence de paiement, budget, collectes, documents, annonces et bureau.

## Nouveautés de la version 5.0

- **Compte à rebours** dans l'en-tête : « Réunion dans 3 jours », « Réunion demain », puis « Réunion en cours » de 8 h 30 à 10 h (heure de Guinée).
- **Mode sombre et taille du texte** : boutons lune et A+ de l'en-tête (et sur la page des membres), ou Paramètres, « Affichage sur cet appareil ». Le mode « Comme l'appareil » suit le réglage du téléphone ou de l'ordinateur.
- **Amendes** : le président fixe les montants dans Paramètres. Une amende d'absence est donnée automatiquement à chaque absence non excusée quand la réunion est terminée (et retirée si la présence est corrigée). Une amende de retard se donne depuis la liste des retards. Le trésorier l'encaisse depuis le dossier du membre ou Caisse, « Amendes et prêts » : l'argent entre dans la caisse.
- **Prêts aux membres** : dossier du membre, onglet « Prêts ». L'argent sort de la caisse ; l'échéancier (échéances égales à partir du mois suivant) et chaque remboursement sont suivis. Le membre voit son prêt sur sa page.
- **Budget par activité** : chaque opération a une catégorie (fêtes, aides, matériel…). Caisse, onglet « Budget » : budget prévu, dépensé et reste pour chaque catégorie.
- **Documents du groupe** : Paramètres, « Documents du groupe » (secrétaire ou président). Chaque membre les ouvre depuis sa page personnelle.
- **Double authentification** : Paramètres, « Double authentification ». Un code à 6 chiffres d'une application (Google Authenticator, Microsoft Authenticator, 2FAS) est demandé en plus du mot de passe. Fortement conseillée au président et au trésorier. Téléphone perdu : le président la retire dans Administrateurs ; pour le président lui-même, la commande `depanner` du serveur la retire aussi.

## Nouveautés de la version 4.1

- **Notifications même application fermée** : Paramètres, « Activer les notifications ». Le serveur prévient chaque appareil abonné des modifications des autres, et rappelle la réunion la veille (18 h) et le matin (7 h). Il faut que le site soit en ligne en HTTPS. Sur iPad : installer d'abord l'application sur l'écran d'accueil.
- **Copie hors du serveur** : chaque nuit entre 2 h et 5 h, une copie chiffrée part vers un stockage S3 (Backblaze B2, Cloudflare R2…) et/ou un dossier (`SAUVEGARDE_DOSSIER`). Réglages dans `.env` (voir `exemple.env`). Le président voit l'état dans Paramètres et peut lancer une copie. Une copie `.chiffre` se restaure dans Paramètres si le serveur a la même phrase. Sans serveur : `dotnet ReunionMensuelle.Serveur.dll dechiffrer copie.db.chiffre reunion.db` (avec `SAUVEGARDE_PHRASE`).
- **Logo dans les PDF** : procès-verbal, reçus et rapport annuel. La version Windows a aussi les couleurs et le logo.
- **Sans Internet** : le site s'ouvre avec les dernières données vues sur l'appareil. Présences, points débattus, paiements, dépenses et voix d'un vote sont gardés et envoyés tout seuls au retour de la connexion, jamais en double.
- **Émargement par code QR** : le jour de la réunion, bouton « Émargement par code QR ». Chaque membre scanne avec l'appareil photo de son téléphone (après avoir ouvert une fois son lien personnel). Le code change toutes les 30 secondes.
- **Vote en ligne** : dans un point débattu, « Faire voter sur ce point ». Les membres votent depuis leur page personnelle (vote secret, modifiable tant qu'il est ouvert) ; les voix de la salle s'ajoutent à main levée. Le résultat figure au procès-verbal.
- **Factures** : dans Caisse, « Joindre » une photo ou un PDF à chaque opération (photo réduite automatiquement).
- **SMS** : case « N'a pas WhatsApp » dans la fiche du membre. Ses rappels partent par SMS (Orange ou Twilio si réglé, sinon l'application Messages de l'appareil).
- **Prévision** : Caisse, onglet « Prévision » : somme prévue fin décembre au rythme actuel, et dépenses exceptionnelles à prévoir.

## Rôles

| Rôle | Peut modifier |
|---|---|
| Président | Tout, dont les comptes, les paramètres et la restauration |
| Trésorier | Cotisations et caisse, montant de la cotisation de chaque membre, liens des pages personnelles |
| Secrétaire | Membres, réunions, points et décisions, liens des pages personnelles, annonces, bureau, documents |
| Vérificateur des comptes | Rien : il consulte tout (caisse, cotisations, journal) pour contrôler les comptes |

Chacun peut consulter le reste. Le serveur vérifie le rôle à chaque action.

## Règles appliquées

- **Identifiant** : première lettre du nom + 5 chiffres (ex. `D00042`). Il ne change jamais.
- **« Ne vient plus »** : plus de 3 absences de suite (réglable). Une absence excusée ne s'ajoute pas à la série, mais seule une présence la remet à zéro.
- **Cotisation** : montant propre à chaque membre, écrit à l'inscription. Due à partir de la première utilisation du logiciel. Un nouveau montant vaut à partir du mois en cours.
- **Années précédentes** : total collecté et total dépensé de chaque année depuis 2017. Pour l'année de la première utilisation, seulement les mois d'avant.
- **Somme totale** : années précédentes + cotisations + autres entrées - dépenses, mise à jour à chaque opération.
- **Versement et opération** : jamais effacés, seulement annulés.

## Sauvegardes et dépannage

- Le serveur garde une copie par jour pendant 60 jours, dans `/donnees/sauvegardes`. Ces copies sont sur le même serveur : **téléchargez-en aussi une régulièrement** (Paramètres, Télécharger une sauvegarde).
- Passer de l'essai à la mise en ligne : téléchargez une sauvegarde de l'essai, puis restaurez-la sur le site en ligne.
- Mot de passe du président perdu : `docker compose run --rm reunion depanner identifiant`
- Les données ne sont pas chiffrées sur le disque du serveur : limitez l'accès au serveur et aux sauvegardes.

## Structure du code

| Projet | Contenu |
|---|---|
| `ReunionMensuelle.Core` | Règles, base SQLite, documents PDF et Excel |
| `ReunionMensuelle.Serveur` | Serveur ASP.NET Core et site (`wwwroot`, JavaScript sans étape de construction) |
| `ReunionMensuelle.Tests` | Tests xUnit : `dotnet test ReunionMensuelle.Tests` |
| `ReunionMensuelle` | Ancien logiciel WPF pour Windows, facultatif. Il fonctionne avec le même serveur (`publier.ps1`), mais sans la page des membres ni le rapport annuel |

La police Atkinson Hyperlegible Next est sous licence libre (`wwwroot/police/LICENCE.txt`).
