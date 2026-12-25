# Organisation Scrum du projet

Le projet suit le Guide Scrum. Le dossier de projet complet (PDF) détaille chaque sprint ; cette page résume ce qui sert au quotidien.

## Équipe Scrum

| Rôle | Qui | Responsabilité |
|---|---|---|
| Product Owner | Un membre du bureau désigné par le groupe (le président ou son représentant) | Porte le Product Goal, ordonne le backlog, accepte ou refuse l'incrément |
| Scrum Master | Ibrahima Diallo (à confier à un autre membre du bureau dès que possible) | Fait respecter Scrum, anime les événements, lève les obstacles |
| Developer | Ibrahima Diallo | Planifie le sprint, programme, teste, documente |

**Product Goal** : le bureau du groupe Thierno Samba tient toute la vie du groupe (membres, réunions, cotisations, caisse, solidarité) dans un seul outil, sur ses appareils, sans papier, et chaque membre suit sa situation sur son téléphone.

## Où trouver quoi sur GitHub

- **Product Backlog** : les [issues](https://github.com/Ibrahime22/reunion-mensuelle/issues) étiquetées `user story`, avec leurs critères d'acceptation, leurs tâches et leur estimation en points.
- **Sprints** : les [jalons](https://github.com/Ibrahime22/reunion-mensuelle/milestones?state=all). Chaque jalon porte le Sprint Goal et la date de fin.
- **Incréments** : les [versions publiées](https://github.com/Ibrahime22/reunion-mensuelle/releases).
- **Definition of Done** vérifiée automatiquement en partie par les [tests GitHub Actions](https://github.com/Ibrahime22/reunion-mensuelle/actions).

## Sprints

| Sprint | Dates | Sprint Goal | Incrément |
|---|---|---|---|
| 1 à 6 | 2026 | Du premier logiciel Windows à la version 6.0 (reconstitués à partir des versions livrées) | v1 à v6.0 |
| 6 bis | déc. 2026 | Une personne invitée s'inscrit elle-même depuis son téléphone et chaque membre a son compte | v6.1 |
| 6 ter | déc. 2026 | Le membre fait seul, depuis son téléphone, ce qui demandait d'appeler le bureau (payer, prévenir d'une absence, corriger sa fiche, retrouver ses documents) | v6.2 |
| 7 | 28 déc. 2026 – 8 janv. 2027 | Le bureau tient la réunion du 3 janvier 2027 avec le logiciel en ligne, sans papier | Logiciel en ligne |
| 8 | 11 – 22 janv. 2027 | Chaque membre actif suit sa situation depuis son téléphone, et le logiciel tient la charge d'une réunion complète | v6.3 |
| 9 | 25 janv. – 5 févr. 2027 | La réunion tient dans ses 90 minutes, les absents sont informés le jour même, la version Windows fait tout ce que fait le site | v6.4 |

## Événements (sprints de deux semaines)

| Événement | Durée maximale | Quand |
|---|---|---|
| Sprint Planning | 4 h | Premier lundi du sprint |
| Daily Scrum | 15 min | Chaque jour ouvré, même heure |
| Sprint Review | 2 h | Dernier vendredi du sprint |
| Sprint Retrospective | 1 h 30 | Après la revue |
| Product Backlog Refinement | 10 % du temps au plus | Pendant le sprint |

## Definition of Ready

- La user story est écrite et comprise par le Product Owner et le Developer.
- Elle a des critères d'acceptation vérifiables.
- Elle est estimée et tient dans un sprint (13 points au plus ; sinon, on la découpe).
- Les données ou accès nécessaires sont disponibles.

## Definition of Done

| Domaine | Critère |
|---|---|
| Fonction | Tous les critères d'acceptation sont satisfaits. |
| Règles | Les tests des règles passent tous ; une nouvelle règle a son test. |
| Parcours | Le parcours dans le navigateur passe en tailles ordinateur, iPad et téléphone, sans erreur dans la console. |
| Sécurité | Chaque nouvelle action est réservée au bon rôle et vérifiée par le serveur ; elle est écrite dans le journal si elle modifie des données. |
| Langues | Les nouveaux textes existent en français et en anglais. |
| Windows | La version Windows compile et son test d'écrans passe. |
| Documentation | Le README, le guide PDF et la vidéo concernée sont mis à jour. |
| Livraison | Le paquet de la version est créé et s'installe avec `mettre-a-jour.sh`. |
