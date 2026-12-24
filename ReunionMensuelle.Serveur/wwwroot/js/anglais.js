// Traduction anglaise. L'interface est écrite en français ; quand l'anglais est choisi, chaque texte affiché
// est remplacé par sa traduction (phrases fixes ci-dessous, puis phrases avec des nombres ou des noms).
// Les données (noms, libellés, discussions) et les messages envoyés aux membres restent tels quels.

const MOTS = {
  // ---------- Menu, en-tête, général ----------
  'Accueil': 'Home', 'Membres': 'Members', 'Réunions': 'Meetings', 'Points et décisions': 'Topics and decisions', 'Cotisations': 'Dues',
  'Caisse': 'Treasury', 'Assiduité': 'Attendance', 'Journal': 'Activity log', 'Administrateurs': 'Administrators', 'Paramètres': 'Settings',
  'Menu': 'Menu', 'Menu principal': 'Main menu', 'Aller au contenu': 'Skip to content', 'Se déconnecter': 'Sign out', 'Se connecter': 'Sign in',
  'Rechercher partout': 'Search everything', 'Rechercher partout : membres, points et décisions': 'Search everything: members, topics and decisions',
  'dans les points et décisions': 'in topics and decisions', 'Heure de Guinée': 'Guinea time', 'Ici': 'Here', 'Langue': 'Language',
  'Réunion mensuelle': 'Monthly meeting', 'Réunion mensuelle depuis 2017': 'Monthly meeting since 2017',
  'Réunion mensuelle depuis 2017. Premier dimanche du mois, de 8 h 30 à 10 h.': 'Monthly meeting since 2017. First Sunday of the month, 8:30 to 10:00 a.m.',
  'Président': 'President', 'Trésorier': 'Treasurer', 'Secrétaire': 'Secretary',
  'Président : tous les droits': 'President: full access', 'Trésorier : cotisations et caisse': 'Treasurer: dues and treasury', 'Secrétaire : membres et réunions': 'Secretary: members and meetings',
  'Fermer': 'Close', 'Retour': 'Back', 'Réessayer': 'Try again', 'Enregistrer': 'Save', 'Ajouter': 'Add', 'Supprimer': 'Delete', 'Retirer': 'Remove',
  'Remplacer': 'Replace', 'Voir': 'View', 'Joindre': 'Attach', 'Annuler': 'Cancel', 'Restaurer': 'Restore', 'Rechercher': 'Search', 'Information': 'Information',
  'Action non effectuée': 'Action not completed', 'Rien à afficher.': 'Nothing to show.', 'Année précédente': 'Previous year', 'Année suivante': 'Next year',
  'Cet écran n\'a pas pu s\'afficher.': 'This screen could not be displayed.', 'Détail': 'Details', 'Date': 'Date', 'Date et heure': 'Date and time',
  'Comptant': 'Cash', 'Virement': 'Bank transfer', 'Autre': 'Other', 'Guinée': 'Guinea', 'Fait': 'Done', 'Par': 'By',
  'Valide': 'Valid', 'Annulée': 'Cancelled', 'Annulé': 'Cancelled', 'Actif': 'Active', 'Désactivé': 'Disabled', 'Parti': 'Left',

  // ---------- Connexion ----------
  'Connexion': 'Sign in', 'Code d\'installation du serveur': 'Server installation code', 'Nom complet': 'Full name', 'Identifiant': 'Username',
  'Mot de passe': 'Password', 'Mot de passe (10 caractères au minimum)': 'Password (at least 10 characters)', 'Confirmer le mot de passe': 'Confirm password',
  'Créer le compte du président': 'Create the president\'s account', 'Créez le compte du président pour commencer.': 'Create the president\'s account to get started.',
  'Connectez-vous avec votre compte administrateur.': 'Sign in with your administrator account.',
  'Il a été choisi à l\'installation, ou s\'affiche dans la fenêtre du serveur.': 'It was chosen during installation, or is shown in the server window.',
  'Les deux mots de passe sont différents.': 'The two passwords do not match.',
  'Identifiant ou mot de passe incorrect.': 'Incorrect username or password.',

  // ---------- Accueil ----------
  'Prochaine réunion': 'Next meeting', 'Somme totale de la réunion': 'Group total', 'Membres actifs': 'Active members', 'À suivre': 'To follow up',
  'Somme cotisée': 'Dues collected', 'Somme attendue': 'Expected amount', 'Reste à recevoir': 'Still to receive', 'Rapport annuel': 'Annual report',
  'Argent, présences et décisions, à présenter aux membres.': 'Money, attendance and decisions, to present to members.', 'Créer le PDF': 'Create the PDF',
  'Aucune absence prolongée ni décision en retard.': 'No long absences or overdue decisions.', 'Préparer l\'ordre du jour': 'Prepare the agenda',
  'Pas de réunion terminée': 'No finished meeting', 'Pour le mois': 'For the month', 'À jour': 'Up to date', 'Marquer fait': 'Mark as done',

  // ---------- Membres ----------
  'Inscrire un membre': 'Register a member', 'Inscrire': 'Register', 'Inscrire quand même': 'Register anyway', 'Déjà inscrit ?': 'Already registered?',
  'Inclure les anciens': 'Include former members', 'Identifiant, nom, numéro, quartier…': 'ID, name, phone, neighbourhood…', 'Rechercher un membre': 'Search for a member',
  'Nom': 'Last name', 'Prénom': 'First name', 'Numéro': 'Phone', 'Numéro de téléphone': 'Phone number', 'Quartier': 'Neighbourhood', 'Commune': 'Commune', 'Pays': 'Country',
  'Courriel (facultatif)': 'Email (optional)', 'Date d\'inscription': 'Registration date', 'Cotisation': 'Dues', 'Cotisation mensuelle': 'Monthly dues',
  'Le montant propre à ce membre. Écrivez 0 s\'il est exempté.': 'This member\'s own amount. Enter 0 if exempt.',
  'Un nouveau montant vaut à partir du mois en cours.': 'A new amount applies from the current month.', 'Le nouveau montant vaut à partir du mois en cours.': 'The new amount applies from the current month.',
  'L\'identifiant (première lettre du nom et 5 chiffres) est attribué à l\'enregistrement.': 'The ID (first letter of the last name and 5 digits) is assigned when saving.',
  'N\'a pas WhatsApp : les rappels lui sont envoyés par SMS': 'Has no WhatsApp: reminders are sent by SMS',
  'Aucun membre inscrit.': 'No members registered.', 'Aucun membre inscrit. Commencez par « Inscrire un membre ».': 'No members registered. Start with “Register a member”.',
  'Aucun membre ne correspond à cette recherche.': 'No member matches this search.', 'Retour à la liste': 'Back to the list', 'Ce membre n\'existe plus.': 'This member no longer exists.',
  'Total payé': 'Total paid', 'Reste à payer': 'Balance due', 'Présences': 'Attendance', 'Versements': 'Payments', 'Page du membre': 'Member page', 'Modifier la fiche': 'Edit details',
  'Encaisser un ou plusieurs mois complets': 'Record one or more full months', 'Du mois de': 'From', 'Au mois de': 'To', 'Payé le': 'Paid on', 'Mode': 'Method',
  'Encaisser': 'Record payment', 'Paiement enregistré': 'Payment recorded', 'Créer le reçu': 'Create the receipt', 'Encaissé par': 'Recorded by', 'Pour le mois de': 'For the month of',
  'Annuler ce versement ?': 'Cancel this payment?', 'Annuler le versement': 'Cancel the payment', 'Aucun versement.': 'No payments.', 'Aucun versement enregistré.': 'No payments recorded.',
  'Aucune réunion terminée depuis son inscription.': 'No finished meeting since registration.', 'Enregistrer la cotisation': 'Save dues amount', 'La cotisation est enregistrée.': 'The dues amount is saved.',
  'La fiche est enregistrée.': 'The details are saved.', 'Marquer comme parti': 'Mark as left', 'Réintégrer le membre': 'Reinstate the member',
  'Ses présences et ses cotisations passées sont conservées.': 'Past attendance and dues are kept.',
  'Chaque membre peut voir sur son téléphone ses cotisations, ses versements et ses présences, sans rien pouvoir modifier. Le lien est personnel : toute personne qui l\'a peut voir cette page.':
    'Each member can see their dues, payments and attendance on their phone, without being able to change anything. The link is personal: anyone who has it can see this page.',
  'Créer un nouveau lien': 'Create a new link', 'Fermer la page du membre': 'Close the member page', 'Lien à envoyer': 'Link to send', 'Lien personnel': 'Personal link',
  'Envoyez-le maintenant : il ne sera plus affiché. L\'ancien lien, s\'il y en avait un, ne fonctionne plus.': 'Send it now: it will not be shown again. The old link, if any, no longer works.',
  'Envoyer par WhatsApp': 'Send by WhatsApp', 'Envoyer par SMS': 'Send by SMS', 'Copier le lien': 'Copy the link', 'Le lien est copié.': 'The link is copied.',
  'Fermer sa page ?': 'Close their page?', 'Le lien déjà envoyé ne fonctionnera plus.': 'The link already sent will stop working.', 'Fermer la page': 'Close the page', 'La page est fermée.': 'The page is closed.',
  'Le navigateur a refusé la copie. Sélectionnez le lien et copiez-le.': 'The browser refused to copy. Select the link and copy it.',

  // ---------- Réunions ----------
  'Réunions de l\'année': 'Meetings of the year', 'Planifiée': 'Planned', 'Terminée': 'Finished', 'Lieu': 'Venue', 'Déplacer': 'Move',
  'Annuler la réunion': 'Cancel the meeting', 'Rouvrir la réunion': 'Reopen the meeting', 'Terminer la réunion': 'Finish the meeting',
  'Annuler cette réunion ?': 'Cancel this meeting?', 'Terminer cette réunion ?': 'Finish this meeting?', 'Toutes les présences sont saisies.': 'All attendance is recorded.',
  'Elle ne comptera pas dans les absences.\nPour changer seulement le jour, utilisez « Déplacer ».': 'It will not count as an absence.\nTo change only the day, use “Move”.',
  'Choisissez d\'abord la nouvelle date.': 'Choose the new date first.', 'La réunion est déplacée.': 'The meeting is moved.', 'La réunion est terminée.': 'The meeting is finished.',
  'Le lieu est enregistré.': 'The venue is saved.', 'Procès-verbal (PDF)': 'Minutes (PDF)', 'Copier l\'invitation': 'Copy the invitation', 'Invitation par courriel': 'Invitation by email',
  'L\'invitation est copiée. Collez-la dans votre groupe WhatsApp.': 'The invitation is copied. Paste it into your WhatsApp group.',
  'Le navigateur a refusé la copie. Utilisez l\'invitation par courriel.': 'The browser refused to copy. Use the email invitation.',
  'Aucun membre n\'a d\'adresse courriel dans sa fiche.': 'No member has an email address.', 'SMS aux membres sans WhatsApp': 'SMS to members without WhatsApp',
  'Présent': 'Present', 'Absent': 'Absent', 'Excusé': 'Excused', 'Motif': 'Reason', 'Marquer les autres présents': 'Mark the others present',
  'Personne n\'était encore membre à cette date.': 'Nobody was a member yet on this date.',
  'Nouveau point': 'New topic', 'Sujet à débattre': 'Topic to discuss', 'Minutes': 'Minutes', 'Ajouter le point': 'Add the topic', 'Sujet': 'Topic',
  'Discussion': 'Discussion', 'Décision prise': 'Decision taken', 'Responsable': 'Person in charge', 'Échéance': 'Deadline', 'Décision faite': 'Decision done',
  'Supprimer ce point ?': 'Delete this topic?', 'Aucun point pour cette réunion.': 'No topics for this meeting.',
  'Écrivez la durée en minutes, par exemple 10.': 'Enter the duration in minutes, for example 10.',
  // Votes
  'Faire voter sur ce point': 'Hold a vote on this topic', 'Faire un autre vote sur ce point': 'Hold another vote on this topic', 'Question du vote': 'Vote question',
  'Ouvrir un vote': 'Open a vote', 'Vote ouvert': 'Vote open', 'Vote fermé': 'Vote closed', 'Adopté': 'Passed', 'Rejeté': 'Rejected', 'Égalité': 'Tie', 'Aucun vote': 'No votes',
  'pour': 'for', 'contre': 'against', 'abstention': 'abstention', 'Pour': 'For', 'Contre': 'Against', 'Abstention': 'Abstain',
  'Les membres votent depuis leur page personnelle (lien WhatsApp). Le résultat se met à jour tout seul.': 'Members vote from their personal page (WhatsApp link). The result updates automatically.',
  'Voix de la salle et réglages': 'Votes in the room and settings', 'Voix de la salle': 'Votes in the room', 'Enregistrer les voix': 'Save the votes',
  'Fermer le vote': 'Close the vote', 'Rouvrir le vote': 'Reopen the vote', 'Supprimer le vote': 'Delete the vote', 'Supprimer ce vote ?': 'Delete this vote?',
  'Le vote est ouvert : les membres peuvent voter depuis leur page personnelle.': 'The vote is open: members can vote from their personal page.',
  'Le vote est fermé. Le résultat figure au procès-verbal.': 'The vote is closed. The result appears in the minutes.',
  'Les voix de la salle sont enregistrées.': 'The votes in the room are saved.', 'Écrivez un nombre de voix (0 ou plus).': 'Enter a number of votes (0 or more).',
  // Émargement
  'Émargement par code QR': 'QR code sign-in', 'Code QR d\'émargement': 'Sign-in QR code', 'Émargement': 'Sign-in', 'Émargement…': 'Signing in…',
  'Scannez ce code avec l\'appareil photo de votre téléphone. Votre présence est notée tout de suite.': 'Scan this code with your phone\'s camera. Your attendance is recorded right away.',
  'Il faut avoir ouvert une fois sur ce téléphone son lien personnel reçu sur WhatsApp. Le code change toutes les 30 secondes : une photo envoyée à quelqu\'un d\'absent ne marche pas.':
    'The personal link received on WhatsApp must have been opened once on the phone. The code changes every 30 seconds: a photo sent to someone absent will not work.',
  // Points et décisions, assiduité
  'Seulement les décisions à faire': 'Only decisions to do', 'Rechercher dans les points': 'Search topics', 'Sujet, décision, responsable…': 'Topic, decision, person in charge…',
  'Réunion': 'Meeting', 'Décision': 'Decision', 'Suivi': 'Follow-up', 'En retard': 'Overdue', 'À faire': 'To do',
  'Aucune décision à faire.': 'No decisions to do.', 'Aucun point ne correspond à cette recherche.': 'No topic matches this search.',
  'Par membre': 'By member', 'Évolution des présences': 'Attendance over time', 'Seulement ceux qui ne viennent plus': 'Only those who no longer come',
  'Situation': 'Status', 'Régulier': 'Regular', 'À surveiller': 'To watch', 'Ne vient plus': 'No longer comes', 'Absences de suite': 'Absences in a row',
  'Taux': 'Rate', 'Dernière présence': 'Last attended', 'Aucun membre dans cette situation.': 'No member in this situation.', 'Tous les membres': 'All members',
  'Cliquez sur un mois pour ouvrir sa réunion.': 'Click a month to open its meeting.',

  // ---------- Cotisations ----------
  'Paiements du mois': 'Payments for the month', 'Graphique de l\'année': 'Chart of the year', 'Mois': 'Month', 'Identifiant ou nom': 'ID or name',
  'Membre': 'Member', 'À payer': 'Due', 'Payé': 'Paid', 'Reste': 'Remaining', 'Payée': 'Paid', 'Partielle': 'Partial', 'Non payée': 'Unpaid', 'Exempté': 'Exempt',
  'Choisissez la date du paiement.': 'Choose the payment date.', 'Aucune cotisation due pour ce mois.': 'No dues for this month.', 'Collecté': 'Collected', 'Attendu': 'Expected',
  'Cliquez sur un mois pour voir qui a payé.': 'Click a month to see who paid.', 'Mois en retard': 'Months overdue', 'Tous les membres sont à jour.': 'All members are up to date.',
  'Exporter l\'année (Excel)': 'Export the year (Excel)', 'Rappel': 'Reminder',

  // ---------- Caisse ----------
  'Avant le logiciel': 'Before the software', 'Cotisations reçues': 'Dues received', 'Autres entrées': 'Other income', 'Dépenses': 'Expenses',
  'Opérations': 'Transactions', 'Années précédentes': 'Previous years', 'Prévision': 'Forecast', 'Graphique par année': 'Chart by year', 'Graphique par mois': 'Chart by month',
  'Nouvelle opération': 'New transaction', 'Type': 'Type', 'Dépense': 'Expense', 'Entrée d\'argent': 'Income', 'Libellé': 'Description', 'Location de la salle': 'Hall rental',
  'Dépenses et entrées autres que les cotisations.': 'Expenses and income other than dues.', 'Entrée': 'Income', 'Enregistré par': 'Recorded by', 'État': 'Status', 'Facture': 'Invoice',
  'Annuler cette opération ?': 'Cancel this transaction?', 'Annuler l\'opération': 'Cancel the transaction',
  'L\'opération est ajoutée. Pour une dépense, joignez la photo de la facture dans la liste.': 'The transaction is added. For an expense, attach the invoice photo in the list.',
  'Retirer la facture ?': 'Remove the invoice?', 'Ce PDF dépasse 5 Mo.': 'This PDF is over 5 MB.', 'Cette image ne peut pas être lue. Choisissez une photo JPEG ou PNG.': 'This image cannot be read. Choose a JPEG or PNG photo.',
  'Année': 'Year', 'Collecté avant le logiciel': 'Collected before the software', 'Dépensé avant le logiciel': 'Spent before the software', 'Reçu dans le logiciel': 'Received in the software',
  'Dépensé dans le logiciel': 'Spent in the software', 'Somme totale en fin d\'année': 'Group total at year end', 'Enregistrer les montants': 'Save the amounts',
  'Les montants sont enregistrés.': 'The amounts are saved.', 'Aucun montant n\'a changé.': 'No amount has changed.',
  'Argent reçu et dépensé par année, depuis 2017': 'Money received and spent per year, since 2017', 'Somme totale de la réunion à la fin de chaque année': 'Group total at the end of each year',
  'Cliquez sur une année pour voir ses mois.': 'Click a year to see its months.', 'Cliquez sur une barre pour voir le détail.': 'Click a bar to see the details.',
  'Reçu': 'Received', 'Dépensé': 'Spent', 'Somme totale': 'Group total', 'Réel': 'Actual', 'Prévu': 'Forecast',
  'Somme totale aujourd\'hui': 'Group total today', 'Cotisations encore attendues': 'Dues still expected', 'Dépenses habituelles à venir': 'Regular expenses ahead', 'Dépenses prévues': 'Planned expenses',
  'Dépenses exceptionnelles prévues': 'Planned one-off expenses', 'En plus des dépenses habituelles : un achat, une fête, une aide à un membre…': 'On top of regular expenses: a purchase, a celebration, help for a member…',
  'Dépense prévue': 'Planned expense', 'Fête de fin d\'année': 'Year-end celebration', 'Aucune dépense exceptionnelle prévue.': 'No one-off expenses planned.', 'La dépense prévue est ajoutée.': 'The planned expense is added.',
  'Le logiciel n\'a pas encore un mois complet d\'historique cette année : la prévision compte toutes les cotisations dues et seulement les dépenses prévues ci-dessous.':
    'The software does not have a full month of history this year yet: the forecast counts all dues and only the planned expenses below.',

  // ---------- Journal, administrateurs, paramètres ----------
  'Journal des actions': 'Activity log', 'Rechercher dans le journal': 'Search the log', 'Personne, action, identifiant…': 'Person, action, ID…', 'Action': 'Action',
  'Les 500 actions les plus récentes, à l\'heure de Guinée.': 'The 500 most recent actions, in Guinea time.', 'Aucune action ne correspond à cette recherche.': 'No action matches this search.',
  'Ajouter un administrateur': 'Add an administrator', 'Identifiant de connexion': 'Username', 'Rôle': 'Role', 'Accès actif': 'Access enabled',
  'Enregistrer les droits': 'Save permissions', 'Les droits sont enregistrés.': 'Permissions are saved.', 'Nouveau mot de passe': 'New password', 'Confirmer': 'Confirm',
  'Changer son mot de passe': 'Change their password', 'C\'est votre compte. Votre mot de passe se change dans Paramètres.': 'This is your account. Change your password in Settings.',
  'Installer sur cet appareil': 'Install on this device', 'L\'application s\'ouvre ensuite avec sa propre icône, sans passer par le navigateur.': 'The app then opens with its own icon, without the browser.',
  'Windows': 'Windows', 'iPad et iPhone': 'iPad and iPhone', 'Mac': 'Mac', 'Installer l\'application': 'Install the app',
  ': dans Edge ou Chrome, cliquez sur l\'icône d\'installation à droite de l\'adresse, puis sur Installer.': ': in Edge or Chrome, click the install icon to the right of the address, then Install.',
  ': dans Safari, touchez Partager, puis « Sur l\'écran d\'accueil ».': ': in Safari, tap Share, then “Add to Home Screen”.',
  ': dans Safari, menu Fichier, « Ajouter au Dock ». Dans Chrome, comme sous Windows.': ': in Safari, File menu, “Add to Dock”. In Chrome, as on Windows.',
  'Notifications sur cet appareil': 'Notifications on this device', 'Activer les notifications': 'Turn on notifications', 'Activées sur cet appareil': 'On for this device',
  'Désactiver sur cet appareil': 'Turn off on this device', 'Refusées': 'Blocked',
  ': autorisez les notifications de ce site dans les réglages du navigateur, puis revenez ici.': ': allow notifications for this site in the browser settings, then come back here.',
  'Une alerte arrive quand un autre administrateur enregistre un paiement, une présence ou une modification, et la veille et le matin de chaque réunion. Elle arrive même quand l\'application est fermée.':
    'An alert arrives when another administrator records a payment, attendance or a change, and the day before and the morning of each meeting. It arrives even when the app is closed.',
  'Ce navigateur ne propose pas les notifications. Sur iPad et iPhone, installez d\'abord l\'application sur l\'écran d\'accueil (iPadOS 16.4 ou plus), puis ouvrez-la depuis son icône.':
    'This browser does not offer notifications. On iPad and iPhone, first install the app on the Home Screen (iPadOS 16.4 or later), then open it from its icon.',
  'Les notifications sont activées sur cet appareil.': 'Notifications are on for this device.', 'Les notifications sont désactivées sur cet appareil.': 'Notifications are off for this device.',
  'Les notifications sont refusées. Autorisez-les pour ce site dans les réglages du navigateur, puis réessayez.': 'Notifications are blocked. Allow them for this site in the browser settings, then try again.',
  'Copie hors du serveur': 'Off-server backup', 'Pas encore réglée': 'Not set up yet', 'Dernière copie : ': 'Last backup: ', 'Réussie': 'Succeeded', 'Échec': 'Failed',
  'La personne qui gère le serveur doit indiquer une phrase secrète et un lieu de stockage (voir le fichier README, « Copie hors du serveur »).':
    'The person who runs the server must set a secret passphrase and a storage location (see the README file, “Off-server backup”).',
  'Faire une copie maintenant': 'Back up now', 'La copie est envoyée hors du serveur.': 'The backup was sent off the server.',
  'Mon mot de passe': 'My password', 'Mot de passe actuel': 'Current password', 'Nouveau mot de passe (10 caractères au minimum)': 'New password (at least 10 characters)',
  'Confirmer le nouveau mot de passe': 'Confirm the new password', 'Changer mon mot de passe': 'Change my password', 'Votre mot de passe est changé.': 'Your password is changed.',
  'Groupe': 'Group', 'Nom du groupe': 'Group name', 'Devise': 'Currency', 'Signaler un membre après plus de … absences de suite': 'Flag a member after more than … absences in a row',
  'Première utilisation du logiciel': 'First use of the software', 'Les cotisations sont suivies à partir de ce mois. Il ne change plus une fois de l\'argent enregistré.': 'Dues are tracked from this month. It cannot change once money is recorded.',
  'Enregistrer les paramètres': 'Save settings', 'Les paramètres sont enregistrés.': 'Settings are saved.', 'Choisissez la date de première utilisation.': 'Choose the first-use date.',
  'Sauvegarde': 'Backup', 'Télécharger une sauvegarde': 'Download a backup', 'Restaurer une sauvegarde': 'Restore a backup', 'Remplacer toutes les données ?': 'Replace all data?',
  'Le serveur fait une copie chaque jour. Téléchargez-en aussi une de temps en temps et gardez-la ailleurs, sur une clé USB par exemple. Ce fichier n\'est pas chiffré : gardez-le en lieu sûr. Une copie chiffrée (fichier .chiffre) se restaure aussi, si le serveur a la même phrase secrète.':
    'The server makes a copy every day. Also download one from time to time and keep it elsewhere, on a USB stick for example. This file is not encrypted: keep it safe. An encrypted copy (.chiffre file) can also be restored if the server has the same passphrase.',
  'La sauvegarde est restaurée. Reconnectez-vous avec un compte de cette sauvegarde.': 'The backup is restored. Sign in again with an account from this backup.',

  // ---------- Sans Internet, SMS, erreurs du site ----------
  'Pas d\'Internet.': 'No Internet.', 'Envoyer maintenant': 'Send now', 'Saisies non enregistrées': 'Entries not saved',
  'Présences, points débattus et paiements restent possibles : ils seront envoyés au retour de la connexion.': 'Attendance, topics and payments are still possible: they will be sent when the connection returns.',
  'Des saisies ne sont pas encore envoyées': 'Some entries have not been sent yet', 'Se déconnecter quand même': 'Sign out anyway',
  'Pas d\'Internet : cette action doit attendre le retour de la connexion.': 'No Internet: this action must wait for the connection to return.',
  'Pas d\'Internet, et cet écran n\'a pas encore été ouvert sur cet appareil. Réessayez au retour de la connexion.': 'No Internet, and this screen has not been opened on this device yet. Try again when the connection returns.',
  'Présence': 'Attendance', 'Point débattu': 'Topic', 'Paiement': 'Payment', 'Paiement de plusieurs mois': 'Payment for several months', 'Opération de caisse': 'Treasury transaction',
  'Envoyer par SMS ?': 'Send by SMS?', 'Numéros : ': 'Numbers: ', 'Copier le message': 'Copy the message', 'Ouvrir Messages': 'Open Messages', 'Le message est copié.': 'The message is copied.', 'SMS': 'SMS',
  'Ajoutez l\'indicatif du pays au numéro, par exemple +224 ou +33.': 'Add the country code to the number, for example +224 or +33.',
  'Ajoutez l\'indicatif du pays au numéro de ce membre, par exemple +224 ou +33.': 'Add the country code to this member\'s number, for example +224 or +33.',
  'Aucun membre n\'est marqué « N\'a pas WhatsApp » dans sa fiche.': 'No member is marked “Has no WhatsApp”.',
  'Votre session a expiré. Reconnectez-vous.': 'Your session has expired. Sign in again.', 'Une nouvelle version est en ligne. Rechargez la page.': 'A new version is online. Reload the page.',
  'Trop d\'essais. Attendez une minute avant de recommencer.': 'Too many attempts. Wait a minute before trying again.',
  'Le serveur ne répond pas. Vérifiez la connexion Internet, puis regardez si votre action est enregistrée avant de la refaire.': 'The server is not responding. Check the Internet connection, then see whether your action was saved before redoing it.',
  'Une erreur inattendue s\'est produite. Rechargez la page et vérifiez votre dernière action.': 'An unexpected error occurred. Reload the page and check your last action.',
  'Le montant n\'est pas valide. Exemple : 50 000.': 'The amount is not valid. Example: 50 000.',
  'Écrivez les milliers sans point ni virgule. Exemple : 50 000 ou 50000.': 'Write thousands without a dot or comma. Example: 50 000 or 50000.',
  'Écrivez le montant de la cotisation mensuelle de ce membre (0 s\'il est exempté).': 'Enter this member\'s monthly dues (0 if exempt).',
  'Choisissez la date d\'inscription.': 'Choose the registration date.',

  // ---------- Page du membre ----------
  'Ce lien ne fonctionne pas': 'This link does not work', 'Il a été remplacé ou fermé. Demandez un nouveau lien au secrétaire ou au trésorier.': 'It was replaced or closed. Ask the secretary or treasurer for a new link.',
  'Réessayez dans une minute.': 'Try again in a minute.', 'Page non chargée': 'Page not loaded', 'Vérifiez votre connexion Internet.': 'Check your Internet connection.',
  'Ouvrez votre lien personnel': 'Open your personal link', 'Utilisez le lien reçu sur WhatsApp ou par SMS. Il ouvre votre page, et ce téléphone s\'en souviendra.': 'Use the link received by WhatsApp or SMS. It opens your page, and this phone will remember it.',
  'Ce téléphone ne connaît pas encore votre lien personnel. Ouvrez une fois le lien reçu sur WhatsApp, puis scannez à nouveau le code affiché dans la salle.': 'This phone does not know your personal link yet. Open the link received on WhatsApp once, then scan the code shown in the room again.',
  'Présence notée': 'Attendance recorded', 'Présence non notée': 'Attendance not recorded', 'Voir ma page': 'See my page', 'Vote en cours': 'Vote in progress', 'Votes en cours': 'Votes in progress',
  'Vous n\'avez pas encore voté. Votre choix reste secret.': 'You have not voted yet. Your choice stays secret.', 'Vous avez voté. Vous pouvez changer d\'avis tant que le vote est ouvert.': 'You have voted. You can change your mind while the vote is open.',
  'Vote non envoyé : vérifiez votre connexion Internet.': 'Vote not sent: check your Internet connection.', 'Vos cotisations sont à jour': 'Your dues are up to date',
  'Mes cotisations': 'My dues', 'Mes versements': 'My payments', 'Mes présences': 'My attendance', 'Aucune cotisation due pour le moment.': 'No dues for now.', 'Aucune réunion terminée depuis votre inscription.': 'No finished meeting since you registered.',
  'Une erreur ? Prévenez le secrétaire ou le trésorier. Cette page est personnelle : ne partagez pas son adresse.': 'A mistake? Tell the secretary or treasurer. This page is personal: do not share its address.',
  'Ce téléphone garde votre lien pour l\'émargement par code QR.': 'This phone keeps your link for QR code sign-in.', 'Oublier ce téléphone': 'Forget this phone',
  'Lien oublié': 'Link forgotten', 'Ce téléphone ne garde plus votre lien.': 'This phone no longer keeps your link.',

  // ---------- Messages du serveur ----------
  'Ce code a expiré. Scannez le code affiché maintenant dans la salle.': 'This code has expired. Scan the code shown in the room now.',
  'Ce compte n\'existe plus.': 'This account no longer exists.', 'Ce fichier dépasse 5 Mo. Prenez une photo moins grande.': 'This file is over 5 MB. Take a smaller photo.',
  'Ce fichier n\'est pas une sauvegarde chiffrée.': 'This file is not an encrypted backup.', 'Ce fichier n\'est pas une sauvegarde valide de ce logiciel. Rien n\'a été modifié.': 'This file is not a valid backup of this software. Nothing was changed.',
  'Ce lien ne fonctionne plus. Demandez un nouveau lien au secrétaire.': 'This link no longer works. Ask the secretary for a new link.',
  'Ce navigateur utilise un service de notifications inconnu.': 'This browser uses an unknown notification service.', 'Ce point n\'existe plus.': 'This topic no longer exists.',
  'Ce versement n\'existe plus ou il est annulé.': 'This payment no longer exists or was cancelled.', 'Ce versement n\'existe plus.': 'This payment no longer exists.',
  'Ce vote est fermé.': 'This vote is closed.', 'Ce vote n\'existe plus.': 'This vote no longer exists.', 'Cet identifiant est déjà utilisé.': 'This username is already used.',
  'Cet identifiant n\'existe pas.': 'This username does not exist.', 'Cette opération n\'existe plus.': 'This transaction no longer exists.', 'Cette personne a quitté le groupe.': 'This person has left the group.',
  'Cette personne n\'était pas membre à cette date.': 'This person was not a member on this date.', 'Cette réunion est annulée.': 'This meeting is cancelled.',
  'Cette réunion n\'a pas encore eu lieu : elle ne peut pas être terminée.': 'This meeting has not taken place yet: it cannot be finished.',
  'Cette réunion n\'a pas encore eu lieu. Seule une absence excusée peut être saisie d\'avance.': 'This meeting has not taken place yet. Only an excused absence can be entered in advance.',
  'Cette réunion n\'existe plus.': 'This meeting no longer exists.', 'Cette sauvegarde a été chiffrée avec une autre phrase secrète, ou le fichier est abîmé.': 'This backup was encrypted with another passphrase, or the file is damaged.',
  'Cette sauvegarde est chiffrée, mais ce serveur n\'a pas de phrase secrète (réglage SAUVEGARDE_PHRASE).': 'This backup is encrypted, but this server has no passphrase (SAUVEGARDE_PHRASE setting).',
  'Choisissez pour, contre ou abstention.': 'Choose for, against or abstain.', 'Choisissez un mois de cette année ou de l\'année prochaine.': 'Choose a month this year or next year.',
  'Choisissez un rôle.': 'Choose a role.', 'Choisissez une photo (JPEG ou PNG) ou un fichier PDF.': 'Choose a photo (JPEG or PNG) or a PDF file.',
  'Il n\'y a pas de rapport pour cette année.': 'There is no report for this year.', 'Il n\'y a rien à payer pour cette période.': 'There is nothing to pay for this period.',
  'L\'abonnement envoyé par le navigateur n\'est pas valide.': 'The subscription sent by the browser is not valid.', 'L\'adresse courriel n\'est pas valide.': 'The email address is not valid.',
  'L\'émargement n\'est possible que le jour de la réunion, tant qu\'elle n\'est pas terminée.': 'Sign-in is only possible on the day of the meeting, until it is finished.',
  'La copie hors du serveur n\'est pas réglée : il faut SAUVEGARDE_PHRASE et un stockage S3 ou SAUVEGARDE_DOSSIER.': 'Off-server backup is not set up: SAUVEGARDE_PHRASE and S3 storage or SAUVEGARDE_DOSSIER are needed.',
  'La cotisation ne peut pas être négative.': 'Dues cannot be negative.', 'La date d\'inscription ne peut pas être dans le futur.': 'The registration date cannot be in the future.',
  'La date ne peut pas être dans le futur.': 'The date cannot be in the future.', 'La durée prévue doit être entre 0 et 600 minutes.': 'The planned duration must be between 0 and 600 minutes.',
  'La nouvelle date doit rester dans le même mois, car il y a une réunion par mois.': 'The new date must stay in the same month, as there is one meeting per month.',
  'La première utilisation ne peut pas être dans le futur.': 'First use cannot be in the future.', 'La question est trop longue (300 caractères au plus).': 'The question is too long (300 characters at most).',
  'Le mois de première utilisation ne peut plus changer : de l\'argent est déjà enregistré.': 'The first-use month can no longer change: money is already recorded.',
  'Le montant doit être plus grand que zéro.': 'The amount must be greater than zero.', 'Le montant est trop élevé.': 'The amount is too high.',
  'Le montant versé doit être plus grand que zéro.': 'The amount paid must be greater than zero.', 'Le mot de passe actuel est incorrect.': 'The current password is incorrect.',
  'Le mot de passe est trop long.': 'The password is too long.', 'Le nom du groupe et la devise sont obligatoires.': 'The group name and currency are required.',
  'Le nom et l\'identifiant sont obligatoires.': 'The name and username are required.', 'Le numéro de téléphone est obligatoire (8 chiffres au minimum).': 'The phone number is required (at least 8 digits).',
  'Le premier mois doit être avant le dernier.': 'The first month must be before the last.', 'Le prénom et le nom sont obligatoires.': 'First and last names are required.',
  'Le quartier, la commune et le pays sont obligatoires.': 'Neighbourhood, commune and country are required.', 'Le seuil d\'absences doit être entre 1 et 24.': 'The absence threshold must be between 1 and 24.',
  'Le sujet du point ne peut pas être vide.': 'The topic cannot be empty.', 'Les montants ne peuvent pas être négatifs.': 'Amounts cannot be negative.',
  'Ouvrez d\'abord votre lien personnel reçu sur WhatsApp, puis scannez à nouveau le code.': 'First open your personal link received on WhatsApp, then scan the code again.',
  'Rouvrez d\'abord cette réunion pour y ajouter un vote.': 'Reopen this meeting first to add a vote.', 'Rouvrez d\'abord cette réunion.': 'Reopen this meeting first.',
  'Seule une réunion planifiée peut être déplacée.': 'Only a planned meeting can be moved.', 'Un administrateur existe déjà. Connectez-vous.': 'An administrator already exists. Sign in.',
  'Un paiement d\'avance est limité à 24 mois.': 'An advance payment is limited to 24 months.', 'Votre rôle ne permet pas cette action.': 'Your role does not allow this action.',
  'Votre session a expiré. Déconnectez-vous, puis reconnectez-vous.': 'Your session has expired. Sign out, then sign in again.',
  'Vous n\'étiez pas encore membre à la date de cette réunion.': 'You were not a member yet on the date of this meeting.',
  'Vous ne pouvez pas retirer vos propres droits. Demandez à un autre président.': 'You cannot remove your own permissions. Ask another president.',
  'Écrivez le nombre de voix de la salle (0 ou plus).': 'Enter the number of votes in the room (0 or more).', 'Écrivez le sujet du point avant de l\'ajouter.': 'Enter the topic before adding it.',
  'Écrivez à quoi correspond cette opération.': 'Describe what this transaction is for.', 'Écrivez à quoi servira cette dépense.': 'Describe what this expense is for.',
  'Aucun service SMS n\'est réglé sur le serveur.': 'No SMS service is set up on the server.', 'Le message doit faire entre 1 et 480 caractères.': 'The message must be between 1 and 480 characters.',
  'Choisissez entre 1 et 300 membres.': 'Choose between 1 and 300 members.',

  // ---------- Version 5 : rebours, affichage, amendes, prêts, budget, documents, double authentification ----------
  'Réunion demain': 'Meeting tomorrow', 'Réunion en cours': 'Meeting in progress', 'Réunion aujourd\'hui à 8 h 30': 'Meeting today at 8:30 a.m.',
  'Mode sombre': 'Dark mode', 'Taille du texte': 'Text size', 'Affichage sur cet appareil': 'Display on this device', 'Couleurs': 'Colours',
  'Comme l\'appareil (clair le jour, sombre le soir si l\'appareil le fait)': 'Same as the device (light by day, dark at night if the device does it)',
  'Clair': 'Light', 'Sombre': 'Dark', 'Normale': 'Normal', 'Grande': 'Large', 'Très grande': 'Very large',
  'Les boutons lune et A+ de l\'en-tête font la même chose.': 'The moon and A+ buttons in the header do the same.',
  'Amende': 'Fine', 'Amendes': 'Fines', 'Amendes dues': 'Fines due', 'Amendes payées': 'Fines paid', 'Amendes et prêts': 'Fines and loans', 'Amendes et prêt': 'Fines and loan',
  'Donner une amende': 'Give a fine', 'Ajouter l\'amende': 'Add the fine', 'Retard de cotisation': 'Late dues', 'Due': 'Due', 'Payée le': 'Paid on',
  'Encaisser l\'amende': 'Record the fine payment', 'Annuler cette amende ?': 'Cancel this fine?', 'Annuler l\'amende': 'Cancel the fine',
  'Aucune amende.': 'No fines.', 'Aucune amende due.': 'No fines due.', 'Aucune amende. Le montant des amendes se règle dans Paramètres.': 'No fines. Fine amounts are set in Settings.',
  'Aucune amende due. Le montant des amendes se règle dans Paramètres (président).': 'No fines due. Fine amounts are set in Settings (president).',
  'L\'amende est ajoutée.': 'The fine is added.', 'L\'amende est ajoutée au compte du membre.': 'The fine is added to the member\'s account.',
  'Donner une amende de retard ?': 'Give a late fine?', 'Donner l\'amende': 'Give the fine',
  'Donnée automatiquement à la fin de chaque réunion. Écrivez 0 s\'il n\'y en a pas.': 'Given automatically at the end of each meeting. Enter 0 if there is none.',
  'Proposée par le bouton « Amende » de la liste des retards. 0 : pas d\'amende.': 'Offered by the “Fine” button in the overdue list. 0: no fine.',
  'Prêts': 'Loans', 'Accorder un prêt': 'Grant a loan', 'Accorder le prêt': 'Grant the loan', 'Remboursé en (mois)': 'Repaid over (months)', 'Date du prêt': 'Loan date',
  'Frais de scolarité': 'School fees', 'L\'argent prêté sort de la caisse. Les échéances commencent le mois suivant.': 'The money lent leaves the treasury. Instalments start the following month.',
  'Le prêt est enregistré.': 'The loan is recorded.', 'À rembourser': 'To repay', 'Remboursé': 'Repaid', 'Réglée': 'Settled', 'À venir': 'Upcoming',
  'Montant remboursé': 'Amount repaid', 'Le': 'On', 'Enregistrer le remboursement': 'Record the repayment', 'Le remboursement est enregistré.': 'The repayment is recorded.',
  'Annuler le prêt': 'Cancel the loan', 'Annuler ce prêt ?': 'Cancel this loan?', 'Aucun prêt.': 'No loans.', 'Prêt à rembourser': 'Loan to repay', 'Prêts à rembourser': 'Loans to repay',
  'Prêté le': 'Lent on', 'Prochaine échéance': 'Next instalment', 'Aucun prêt en cours. Un prêt s\'accorde depuis le dossier du membre, onglet « Prêts ».': 'No current loans. A loan is granted from the member\'s file, “Loans” tab.',
  'Budget': 'Budget', 'Budget prévu': 'Planned budget', 'Reste du budget': 'Budget left', 'Utilisé': 'Used', 'Catégorie': 'Category', 'À classer': 'To classify',
  'Ajouter un budget': 'Add a budget', 'Le budget est enregistré.': 'The budget is saved.', 'La catégorie est enregistrée.': 'The category is saved.',
  'Prévoyez ce que chaque activité peut coûter dans l\'année. Les dépenses sont rangées par la catégorie choisie dans « Opérations ».': 'Plan what each activity may cost during the year. Expenses are grouped by the category chosen in “Transactions”.',
  'Fêtes et cérémonies': 'Celebrations and ceremonies', 'Aides aux membres': 'Help for members', 'Matériel': 'Equipment', 'Location de salle': 'Hall rental',
  'Transport': 'Transport', 'Communication': 'Communication', 'Remboursements de prêts': 'Loan repayments', 'Dons reçus': 'Donations received',
  'Documents du groupe': 'Group documents', 'Document': 'Document', 'Ajouté le': 'Added on', 'Taille': 'Size', 'Image': 'Image', 'Photo': 'Photo',
  'Titre du document': 'Document title', 'Règlement intérieur': 'Internal rules', 'Choisir le fichier (PDF ou photo)': 'Choose the file (PDF or photo)',
  'Chaque membre voit ces documents sur sa page personnelle et peut les ouvrir.': 'Each member sees these documents on their personal page and can open them.',
  'Aucun document. Ajoutez les statuts et le règlement intérieur du groupe.': 'No documents. Add the group\'s bylaws and internal rules.',
  'Retirer ce document ?': 'Remove this document?', 'Ce fichier dépasse 10 Mo.': 'This file is over 10 MB.', 'Écrivez d\'abord le titre du document.': 'Enter the document title first.',
  'Ce document n\'est plus disponible.': 'This document is no longer available.', 'Document non chargé : vérifiez votre connexion Internet.': 'Document not loaded: check your Internet connection.',
  'Double authentification': 'Two-step sign-in', 'Activer la double authentification': 'Turn on two-step sign-in', 'Activée': 'On', 'Activer': 'Turn on',
  'Retirer la double authentification': 'Remove two-step sign-in', 'Retirer la double authentification ?': 'Remove two-step sign-in?',
  'La double authentification est activée.': 'Two-step sign-in is on.', 'La double authentification est retirée.': 'Two-step sign-in is removed.',
  'Code à 6 chiffres': '6-digit code', 'Sans code à 6 chiffres': 'No 6-digit code', 'Code affiché par l\'application': 'Code shown by the app',
  'Code de l\'application d\'authentification': 'Authenticator app code', 'Code QR de la double authentification': 'Two-step sign-in QR code',
  'Ouvrez l\'application d\'authentification de votre téléphone et écrivez le code à 6 chiffres.': 'Open the authenticator app on your phone and enter the 6-digit code.',
  'À chaque connexion, le site demande le code de votre application d\'authentification.': 'At each sign-in, the site asks for the code from your authenticator app.',
  'Fortement conseillée pour le président et le trésorier, qui touchent à l\'argent : même si quelqu\'un découvre votre mot de passe, il ne pourra pas se connecter sans votre téléphone.':
    'Strongly recommended for the president and treasurer, who handle money: even if someone finds your password, they cannot sign in without your phone.',
  'En plus du mot de passe, la connexion demandera un code à 6 chiffres donné par une application de votre téléphone.': 'In addition to the password, sign-in will ask for a 6-digit code from an app on your phone.',
  'Installez une application d\'authentification sur votre téléphone : Google Authenticator, Microsoft Authenticator ou 2FAS (gratuites).': 'Install an authenticator app on your phone: Google Authenticator, Microsoft Authenticator or 2FAS (free).',
  'Dans l\'application, ajoutez un compte en scannant ce code QR.': 'In the app, add an account by scanning this QR code.',
  'Écrivez ci-dessous le code à 6 chiffres que l\'application affiche.': 'Enter below the 6-digit code shown by the app.',
  'Pas d\'appareil photo ? Saisissez cette clé dans l\'application :': 'No camera? Enter this key in the app:',
  'C\'est votre compte. Votre mot de passe et la double authentification se règlent dans Paramètres.': 'This is your account. Your password and two-step sign-in are set in Settings.',
  'Entrez le code à 6 chiffres de votre application d\'authentification.': 'Enter the 6-digit code from your authenticator app.',
  'Ce code n\'est pas bon, ou il a déjà servi. Attendez le code suivant de l\'application.': 'This code is wrong or was already used. Wait for the app\'s next code.',
  'Ce code n\'est pas bon. Vérifiez l\'heure du téléphone, puis écrivez le code affiché maintenant.': 'This code is wrong. Check the phone\'s time, then enter the code shown now.',
  'Écrivez le motif de l\'amende.': 'Enter the reason for the fine.', 'Cette amende n\'existe plus.': 'This fine no longer exists.', 'Cette amende est annulée.': 'This fine is cancelled.',
  'Cette amende est déjà payée.': 'This fine is already paid.', 'Ce prêt n\'existe plus.': 'This loan no longer exists.', 'Ce prêt est annulé.': 'This loan is cancelled.',
  'Le remboursement doit se faire en 1 à 60 mois.': 'Repayment must be over 1 to 60 months.', 'Un remboursement ne peut pas être avant le prêt.': 'A repayment cannot be before the loan.',
  'Ce prêt a déjà des remboursements : il ne peut plus être annulé.': 'This loan already has repayments: it can no longer be cancelled.',
  'Choisissez ou écrivez une catégorie.': 'Choose or enter a category.', 'Choisissez cette année ou l\'année prochaine.': 'Choose this year or next year.',
  'Le montant ne peut pas être négatif.': 'The amount cannot be negative.', 'Le nom de la catégorie est trop long (60 caractères au plus).': 'The category name is too long (60 characters at most).',
  'Écrivez le titre du document (120 caractères au plus).': 'Enter the document title (120 characters at most).', 'Le montant d\'une amende ne peut pas être négatif.': 'A fine amount cannot be negative.',
  'Écrivez le nombre de mois, par exemple 6.': 'Enter the number of months, for example 6.',

  // ---------- Actions du journal ----------
  'Inscription': 'Registration', 'Modification d\'un membre': 'Member edited', 'Cotisation modifiée': 'Dues changed', 'Départ': 'Left the group', 'Réintégration': 'Reinstated',
  'Versement': 'Payment', 'Versement annulé': 'Payment cancelled', 'Entrée d\'argent ': 'Income', 'Opération annulée': 'Transaction cancelled',
  'Point ajouté': 'Topic added', 'Point modifié': 'Topic edited', 'Point supprimé': 'Topic deleted', 'Réunion terminée': 'Meeting finished', 'Réunion annulée': 'Meeting cancelled',
  'Réunion rouverte': 'Meeting reopened', 'Réunion déplacée': 'Meeting moved', 'Lieu d\'une réunion': 'Meeting venue', 'Paramètres modifiés': 'Settings changed',
'Vote rouvert': 'Vote reopened', 'Vote supprimé': 'Vote deleted', 'Vote en ligne': 'Online vote', 'Facture jointe': 'Invoice attached',
  'Facture retirée': 'Invoice removed', 'Dépense prévue retirée': 'Planned expense removed', 'SMS envoyés': 'SMS sent', 'Années précédentes ': 'Previous years',
  'Connexion réussie': 'Signed in', 'Sauvegarde restaurée': 'Backup restored'
};

// Phrases avec des nombres ou des noms : [motif, remplacement]. $1, $2… reprennent les parties variables.
// ---------- Version 6 : collectes, référence des paiements, annonces, bureau, vérificateur, état du serveur ----------
const MOTS_V6 = {
  'Annonces et bureau': 'Announcements and board', 'Annonces': 'Announcements', 'Annonce': 'Announcement', 'Bureau': 'Board', 'Le bureau': 'The board',
  'Vérificateur des comptes': 'Auditor', 'Vérificateur des comptes : voit tout, ne modifie rien': 'Auditor: sees everything, changes nothing',
  'Langue des messages': 'Message language', 'Français': 'French', 'Anglais': 'English', 'Rappels, invitations, reçus et sa page personnelle.': 'Reminders, invitations, receipts and their personal page.',
  'Référence': 'Reference', 'Référence (facultatif)': 'Reference (optional)', 'Référence (Orange Money…)': 'Reference (Orange Money…)',
  'Pour Orange Money ou Mobile Money, recopiez la référence de la transaction (dans le SMS de confirmation) : une même référence ne peut pas être encaissée deux fois.':
    'For Orange Money or Mobile Money, copy the transaction reference (from the confirmation SMS): the same reference cannot be recorded twice.',
  'Inscrit par erreur ?': 'Registered by mistake?', 'Supprimer l\'inscription': 'Delete the registration', 'Supprimer cette inscription ?': 'Delete this registration?',
  'Rapport du trésorier': 'Treasurer\'s report', 'Créer le rapport du trésorier': 'Create the treasurer\'s report',
  'Une page à lire en début de réunion : la caisse, ce qui a bougé depuis la dernière réunion, les retards, les amendes, les prêts et les collectes.':
    'One page to read at the start of the meeting: the treasury, what changed since the last meeting, overdue dues, fines, loans and collections.',
  'Collectes': 'Collections', 'Collecte': 'Collection', 'Nouvelle collecte': 'New collection', 'Toutes les collectes': 'All collections', 'Ouvrir la collecte': 'Open the collection',
  'Aucune collecte pour le moment.': 'No collection yet.', 'Demandé par membre': 'Requested per member', 'Donateurs': 'Donors', 'Libre': 'Free amount',
  'Ouverte': 'Open', 'Close': 'Closed', 'Reçu': 'Received', 'Attendu': 'Expected', 'Demandé': 'Requested', 'Donné': 'Given', 'A donné': 'Has given', 'Pas encore': 'Not yet',
  'Titre': 'Title', 'Message aux membres (facultatif)': 'Message to members (optional)', 'Début': 'Start', 'Date limite (facultatif)': 'Deadline (optional)',
  'Clore la collecte': 'Close the collection', 'Clore cette collecte ?': 'Close this collection?', 'Clore': 'Close', 'Rouvrir': 'Reopen',
  'Annuler la collecte': 'Cancel the collection', 'Annuler cette collecte ?': 'Cancel this collection?', 'Elle restera visible, barrée.': 'It will stay visible, struck through.',
  'Feuille de la collecte (PDF)': 'Collection sheet (PDF)', 'Dons reçus': 'Donations received', 'Aucun don pour le moment.': 'No donation yet.',
  'Encaisser un don': 'Record a donation', 'Reçu le': 'Received on', 'Annuler ce don ?': 'Cancel this donation?', 'Annuler le don': 'Cancel the donation', 'Prévenir': 'Notify',
  'Prévenir WhatsApp': 'Notify on WhatsApp', 'Prévenir SMS': 'Notify by SMS',
  'Une collecte demande une somme à tous les membres pour un événement : décès, mariage, naissance, maladie… Chaque don entre dans la caisse. L\'aide remise ensuite s\'enregistre comme une dépense, catégorie « Aides aux membres ».':
    'A collection asks all members for money for an event: death, wedding, birth, illness… Each donation goes into the treasury. The help given afterwards is recorded as an expense, category “Help to members”.',
  'La collecte est ouverte. Prévenez les membres avec les boutons « Prévenir ».': 'The collection is open. Tell members with the “Notify” buttons.',
  'La collecte est close.': 'The collection is closed.', 'Chacun donne ce qu\'il veut.': 'Everyone gives what they wish.', 'Chacun donne ce qu\'il peut.': 'Everyone gives what they can.',
  'Nouvelle annonce': 'New announcement', 'Message': 'Message', 'Afficher jusqu\'au (facultatif)': 'Show until (optional)', 'Publier': 'Publish',
  'L\'annonce est publiée sur la page des membres.': 'The announcement is published on members\' pages.', 'Copier pour WhatsApp': 'Copy for WhatsApp',
  'L\'annonce est copiée. Collez-la dans le groupe WhatsApp.': 'The announcement is copied. Paste it into the WhatsApp group.',
  'Retirer cette annonce ?': 'Remove this announcement?', 'Elle ne sera plus affichée sur la page des membres.': 'It will no longer be shown on members\' pages.',
  'Affichée': 'Shown', 'Retirée': 'Removed', 'Terminée': 'Finished', 'Aucune annonce.': 'No announcement.',
  'Une annonce s\'affiche en haut de la page personnelle de chaque membre, jusqu\'à la date choisie. Pour la faire connaître tout de suite, copiez-la dans le groupe WhatsApp.':
    'An announcement is shown at the top of each member\'s personal page until the chosen date. To spread it right away, copy it into the WhatsApp group.',
  'Bureau actuel': 'Current board', 'Anciens mandats': 'Past terms', 'Poste': 'Position', 'Nom': 'Name', 'Depuis': 'Since', 'Du': 'From', 'Au': 'To',
  'Fin du mandat': 'End of term', 'Dernier jour': 'Last day', 'Supprimer ce mandat ?': 'Delete this term?', 'Enregistrer un mandat': 'Record a term', 'Depuis le': 'Since',
  'Le bureau n\'est pas encore enregistré.': 'The board is not recorded yet.', 'Aucun ancien mandat enregistré.': 'No past term recorded.', 'Choisir…': 'Choose…',
  'À faire seulement pour une erreur de saisie. Pour un changement de titulaire, ajoutez simplement le nouveau.': 'Only for a typing mistake. When someone new takes the position, just add them.',
  'Le mandat est enregistré. Le titulaire précédent de ce poste termine son mandat la veille.': 'The term is recorded. The previous holder\'s term ends the day before.',
  'Le bureau actuel s\'affiche aussi sur la page personnelle des membres. Les comptes du logiciel (Administrateurs) restent à part : un nouveau trésorier a besoin de son propre compte.':
    'The current board is also shown on members\' personal pages. Software accounts (Administrators) are separate: a new treasurer needs their own account.',
  'Préparer une élection': 'Prepare an election', 'Candidat': 'Candidate', 'Ajouter un candidat': 'Add a candidate', 'Ajouter l\'élection à la prochaine réunion': 'Add the election to the next meeting',
  'Préparer l\'élection ?': 'Prepare the election?', 'Préparer l\'élection': 'Prepare the election', 'Choisissez au moins un candidat.': 'Choose at least one candidate.',
  'L\'élection est ajoutée à l\'ordre du jour de la prochaine réunion.': 'The election is added to the agenda of the next meeting.',
  'Ajoute à la prochaine réunion un point par poste, avec un vote pour chaque candidat. Les membres votent sur leur téléphone, la salle à main levée. Après le vote, enregistrez le mandat de la personne élue ci-dessus.':
    'Adds one topic per position to the next meeting, with a vote for each candidate. Members vote on their phones, the room by show of hands. After the vote, record the elected person\'s term above.',
  'État du serveur': 'Server status', 'Version': 'Version', 'En marche depuis': 'Running since', 'Copie hors du serveur': 'Off-server copy', 'Non réglée': 'Not set up',
  'Réussie': 'Succeeded', 'Échec': 'Failed', 'Envoyer une alerte d\'essai': 'Send a test alert',
  'Si la copie de nuit échoue, si aucune copie n\'est faite depuis 36 heures, si la sauvegarde quotidienne échoue ou si le serveur redémarre, le président est prévenu par une notification sur ses appareils':
    'If the nightly copy fails, if no copy has been made for 36 hours, if the daily backup fails or if the server restarts, the president is alerted by a notification on their devices',
  ' et par courriel.': ' and by email.', '. Le courriel n\'est pas réglé (ALERTE_COURRIEL et SMTP_… dans le fichier .env du serveur, voir le README).': '. Email is not set up (ALERTE_COURRIEL and SMTP_… in the server\'s .env file, see the README).',
  'Alerte d\'essai envoyée. Elle arrive sur les appareils où les notifications sont activées.': 'Test alert sent. It arrives on devices where notifications are turned on.',
  'Pas encore faite': 'Not done yet', 'Collectes en cours': 'Current collections', 'Vous n\'avez pas encore donné.': 'You have not given yet.', 'Ce reçu n\'est plus disponible.': 'This receipt is no longer available.',
  'Reçu non chargé : vérifiez votre connexion Internet.': 'Receipt not loaded: check your Internet connection.',
  'Une même référence ne peut servir qu\'une fois.': 'A reference can be used only once.',
};

const MOTIFS = [
  [/^Amende pour une absence non excusée \((.+)\)$/, 'Fine for an unexcused absence ($1)'], [/^Amende pour un retard de cotisation \((.+)\)$/, 'Fine for late dues ($1)'],
  [/^Montant demandé à chaque membre \((.+)\)$/, 'Amount requested from each member ($1)'], [/^(.+) demandés à chaque membre\.$/, '$1 requested from each member.'],
  [/^Ouverte le (.+?)(?:, date limite : (.+))?\. (.+)$/, (_, a, b, c) => `Opened on ${a}${b ? `, deadline: ${b}` : ''}. ${traduire(c)}`],
  [/^SMS à ceux qui n'ont pas encore donné \((\d+)\)$/, 'SMS to those who have not given yet ($1)'], [/^Dons reçus \((\d+)\)$/, 'Donations received ($1)'],
  [/^Don de (.+) encaissé\.$/, 'Donation of $1 recorded.'], [/^(.+), collecte « (.+) »\.$/, '$1, collection “$2”.'],
  [/^(.+) reçus de (\d+) membres\. On ne pourra plus ajouter de don, sauf en la rouvrant\.$/, '$1 received from $2 members. No more donations can be added unless you reopen it.'],
  [/^(.+) : (.+)\. L'argent sort de la caisse ; le don reste visible, barré\.$/, '$1: $2. The money leaves the treasury; the donation stays visible, struck through.'],
  [/^Annonces \((\d+)\)$/, 'Announcements ($1)'], [/^Publiée le (.+?) par (.+?)(?:, affichée jusqu'au (.+))?\.$/, (_, a, b, c) => `Published on ${a} by ${b}${c ? `, shown until ${c}` : ''}.`],
  [/^Publiée le (.+)$/, 'Published on $1'], [/^(\d+) candidatures?, ajoutées? à la réunion du (.+)\. Les votes s'ouvrent tout de suite sur la page des membres\.$/, (_, n, d) => `${n} candidate${n === '1' ? '' : 's'}, added to the meeting of ${d}. Voting opens right away on members' pages.`],
  [/^Élection : (.+)$/, 'Election: $1'], [/^Élire (.+) comme (.+) \?$/, 'Elect $1 as $2?'],
  [/^Dernière alerte : (.+)$/, 'Last alert: $1'], [/^Demandé à chaque membre : (.+)\.$/, 'Requested from each member: $1.'],
  [/^ Vous avez donné (.+), merci\.$/, ' You gave $1, thank you.'], [/^ Date limite : (.+)\.$/, ' Deadline: $1.'], [/^Reçu le (\d{4}-\d\d-\d\d), (.+)$/, 'Received on $1, $2'],
  [/^(.+) n'a encore aucun historique : son inscription peut être supprimée\. Le journal garde la trace de la suppression\.$/, '$1 has no history yet: their registration can be deleted. The log keeps a record of the deletion.'],
  [/^(.+) disparaîtra de la liste des membres\. À faire seulement pour une inscription faite par erreur\.$/, '$1 will disappear from the member list. Only for a registration made by mistake.'],
  [/^L'inscription de (.+) est supprimée\.$/, 'The registration of $1 is deleted.'],
  [/^La référence (.+) est déjà enregistrée : ce paiement a sans doute déjà été encaissé\.$/, 'Reference $1 is already recorded: this payment has probably already been received.'],
  [/^(.+) ne peut pas être supprimé : (.+)\. Marquez-le plutôt comme parti\.$/, '$1 cannot be deleted: $2. Mark them as having left instead.'],
  [/^Prochaine réunion : (.+)$/, 'Next meeting: $1'],
  [/^Réunion du (.+)$/, 'Meeting of $1'],
  [/^Présents : (\d+) sur (\d+)$/, 'Present: $1 of $2'],
  [/^Présents : (\d+)\s+Absents : (\d+)\s+Excusés : (\d+)(?:\s+À saisir : (\d+))?$/, (_, a, b, c, d) => `Present: ${a}   Absent: ${b}   Excused: ${c}` + (d ? `   To record: ${d}` : '')],
  [/^Présences \((\d+)\)$/, 'Attendance ($1)'], [/^Points débattus \((\d+)\)$/, 'Topics ($1)'], [/^Retards \((\d+)\)$/, 'Overdue ($1)'],
  [/^Tout voir \((\d+)\)$/, 'See all ($1)'], [/^(\d+) membres?$/, (_, n) => `${n} member${n === '1' ? '' : 's'}`],
  [/^(\d+) présents sur (\d+)$/, '$1 present of $2'], [/^(\d+) sur (\d+)$/, '$1 of $2'],
  [/^Durée prévue : (\d+) min sur (\d+), dépassement de (\d+) min$/, 'Planned duration: $1 min of $2, $3 min over'],
  [/^Durée prévue : (\d+) min sur (\d+), reste (\d+) min$/, 'Planned duration: $1 min of $2, $3 min left'],
  [/^(.+) h 30 à 10 h \(1 h 30\)\.$/, '8:30 to 10:00 a.m. (1 h 30).'], [/^8 h 30 à 10 h \(1 h 30\)\.$/, '8:30 to 10:00 a.m. (1 h 30).'],
  [/^Membres sans présence saisie : (\d+)\. Ils seront comptés absents\.$/, 'Members without recorded attendance: $1. They will be counted absent.'],
  [/^« Ne vient plus » : plus de (\d+) réunions manquées de suite sans excuse\. Membres concernés : (\d+)\.$/, '“No longer comes”: more than $1 meetings missed in a row without excuse. Members concerned: $2.'],
  [/^Part des membres présents à chaque réunion de (\d+)$/, 'Share of members present at each meeting of $1'],
  [/^(\d+) votants?, dont (\d+) en ligne$/, (_, a, b) => `${a} voter${a === '1' ? '' : 's'}, ${b} online`],
  [/^« (.+) »\nLes voix déjà données sont effacées\.$/, '“$1”\nVotes already cast are erased.'],
  [/^« (.+) »\nCette action est définitive\.$/, '“$1”\nThis cannot be undone.'],
  [/^« (.+) », (.+)\.\nElle restera visible, mais ne comptera plus\.$/, '“$1”, $2.\nIt will stay visible but no longer count.'],
  [/^(.+) pour (.+)\.\nIl restera visible dans le dossier, mais ne comptera plus\.$/, '$1 for $2.\nIt will stay visible in the file but no longer count.'],
  [/^(.+) quitte le groupe \?$/, 'Is $1 leaving the group?'], [/^(.+) est de nouveau membre\.$/, '$1 is a member again.'],
  [/^(.+) est inscrit avec l'identifiant (.+)\.$/, '$1 is registered with ID $2.'], [/^(.+) peut maintenant se connecter\.$/, '$1 can now sign in.'],
  [/^Le mot de passe de (.+) est changé\.$/, '$1\'s password is changed.'], [/^(.+) encaissés pour (.+)\.$/, '$1 recorded for $2.'],
  [/^(.+) pour (\d+) mois\.$/, '$1 for $2 month(s).'], [/^Pour (\d+) mois\.$/, 'For $1 months.'], [/^Pour (.+)\.$/, 'For $1.'],
  [/^Reste à payer : (.+)$/, 'Balance due: $1'], [/^Cotisation mensuelle : (.+)$/, 'Monthly dues: $1'], [/^Cotisation mensuelle \((.+)\)$/, 'Monthly dues ($1)'],
  [/^Montant \((.+)\)$/, 'Amount ($1)'], [/^Montant versé par (.+)$/, 'Amount paid by $1'], [/^Motif de l'absence de (.+)$/, 'Reason for $1\'s absence'],
  [/^Présence de (.+)$/, 'Attendance of $1'], [/^Votre vote : (.+)$/, 'Your vote: $1'], [/^Identifiant (.+)$/, 'ID $1'],
  [/^Inscription : (.+)$/, 'Registered: $1'], [/^\. Départ : (.+)$/, '. Left: $1'], [/^Reçu le (.+), (.+)$/, (_, d, m) => `Received on ${d}, ${traduire(m)}`],
  [/^(.+) payés sur (.+)$/, '$1 paid of $2'], [/^Écrire à (.+) par SMS$/, 'Write to $1 by SMS'], [/^Écrire à (.+) sur WhatsApp$/, 'Write to $1 on WhatsApp'],
  [/^Rappel (SMS|WhatsApp)$/, 'Reminder $1'], [/^Écrire par (SMS|WhatsApp)$/, 'Write by $1'], [/^Chercher « (.+) »$/, 'Search “$1”'],
  [/^Photo ou PDF de la facture : (.+)$/, 'Photo or PDF of the invoice: $1'], [/^La facture est jointe à « (.+) »\.$/, 'The invoice is attached to “$1”.'],
  [/^La photo jointe à « (.+) » sera effacée\.$/, 'The photo attached to “$1” will be erased.'],
  [/^Somme cotisée par mois en (\d+) : (.+)$/, 'Dues collected per month in $1: $2'], [/^Cotisations de (.+), mois par mois$/, 'Dues for $1, month by month'],
  [/^Cotisations de (.+)$/, 'Dues for $1'], [/^Argent reçu et dépensé par mois en (\d+)$/, 'Money received and spent per month in $1'],
  [/^Somme totale de la réunion à la fin de chaque mois de (\d+)$/, 'Group total at the end of each month of $1'],
  [/^Somme totale de la réunion, mois par mois, jusqu'à fin décembre (\d+)$/, 'Group total, month by month, until the end of December $1'],
  [/^Somme prévue fin décembre (\d+)$/, 'Forecast total, end of December $1'], [/^Somme prévue : (.+)$/, 'Forecast total: $1'], [/^Somme totale : (.+)$/, 'Group total: $1'],
  [/^Reçu : (.+)$/, 'Received: $1'], [/^Dépensé : (.+)$/, 'Spent: $1'], [/^Collecté : (.+)$/, 'Collected: $1'], [/^Attendu : (.+)$/, 'Expected: $1'],
  [/^Total à recevoir : (.+?)\. « Rappel WhatsApp » ouvre un message déjà écrit : relisez-le, puis envoyez-le\. Pour un membre sans WhatsApp, le rappel part par SMS\.$/,
    'Total to receive: $1. “Reminder WhatsApp” opens a pre-written message: read it, then send it. For a member without WhatsApp, the reminder goes by SMS.'],
  [/^Calcul au rythme des (\d+) derniers mois : (\d+) % des cotisations dues ont été payées, les dépenses habituelles font (.+?) par mois en moyenne(?:, et les autres entrées (.+?))?\. Ajoutez ci-dessous les grosses dépenses déjà connues\.$/,
    (_, n, p, d, a) => `Based on the last ${n} months: ${p}% of dues were paid, regular expenses average ${d} per month${a ? `, and other income ${a}` : ''}. Add large expenses already known below.`],
  [/^Inscrivez ce qui a été collecté et dépensé avant (.+), première utilisation du logiciel\. La suite s'ajoute toute seule à chaque paiement et à chaque dépense\.$/,
    'Enter what was collected and spent before $1, the software\'s first use. After that, totals add up with each payment and expense.'],
  [/^Le détail par mois commence en (\d+), première utilisation du logiciel\. Avant, seul le total de l'année est connu\.$/, 'Monthly details start in $1, the software\'s first use. Before that, only the yearly total is known.'],
  [/^Aucune opération en (\d+)\.$/, 'No transactions in $1.'], [/^Année (\d+) : (.+)$/, (_, a, m) => `Year ${a}: ${traduire(m)}`],
  [/^(Collecté|Dépensé) avant le logiciel, (\d+)$/, (_, x, a) => `${x === 'Collecté' ? 'Collected' : 'Spent'} before the software, ${a}`],
  [/^Chaque nuit, une copie chiffrée des données part vers (.+)\. Même si le serveur tombe en panne, rien n'est perdu\.$/, (_, d) => `Every night, an encrypted copy of the data goes to ${d.replace('le dossier de sauvegarde externe', 'the external backup folder').replace(/le stockage /, 'the storage ').replace(' et ', ' and ')}. Even if the server breaks down, nothing is lost.`],
  [/^le stockage (.+)$/, 'the storage $1'], [/^le dossier de sauvegarde externe$/, 'the external backup folder'],
  [/^le (\d{4}-\d\d-\d\d \d\d:\d\d)\. (.*)$/, (_, q, m) => `on ${q}. ${traduire(m)}`],
  [/^Copie (.+) \((\d+) Ko\) envoyée : (.+)\.$/, (_, f, k, d) => `Backup ${f} (${k} KB) sent: ${d.replace('dossier externe', 'external folder')}.`],
  [/^Échec de la copie : (.+)$/, 'Backup failed: $1'],
  [/^Toutes les données actuelles seront remplacées par « (.+) », pour tous les administrateurs\.\nUne copie de l'état actuel est gardée sur le serveur\.$/, 'All current data will be replaced by “$1”, for all administrators.\nA copy of the current state is kept on the server.'],
  [/^Un membre a déjà ce nom ou ce numéro :\n([\s\S]*)$/, 'A member already has this name or number:\n$1'],
  [/^(\d+) saisies? en attente d'envoi\.$/, (_, n) => `${n} entr${n === '1' ? 'y' : 'ies'} waiting to be sent.`],
  [/^Données du (.+)\.$/, 'Data from $1.'],
  [/^Pas d'Internet : (.+) gardé sur cet appareil\. Il sera envoyé tout seul au retour de la connexion\.$/, (_, l) => `No Internet: ${traduire(l.charAt(0).toUpperCase() + l.slice(1)).toLowerCase()} kept on this device. It will be sent automatically when the connection returns.`],
  [/^Les (\d+) saisies? faites? sans Internet (?:sont envoyées|est envoyée)\.$/, (_, n) => `The ${n} entr${n === '1' ? 'y' : 'ies'} made offline ${n === '1' ? 'was' : 'were'} sent.`],
  [/^Le serveur a refusé ces saisies faites sans Internet :\n([\s\S]*)$/, 'The server refused these entries made offline:\n$1'],
  [/^(\d+) saisie\(s\) faite\(s\) sans Internet attendent la connexion\. Si vous vous déconnectez maintenant, elles seront perdues\.$/, '$1 entry(ies) made offline are waiting for the connection. If you sign out now, they will be lost.'],
  [/^Le serveur a répondu par une erreur \((\d+)\)\. Réessayez plus tard\.$/, 'The server returned an error ($1). Try again later.'],
  [/^Envoyer (\d+) SMS$/, 'Send $1 SMS'], [/^(\d+) SMS envoyés? \.?$/, '$1 SMS sent.'], [/^(\d+) SMS envoyés?\.$/, '$1 SMS sent.'],
  [/^(\d+) SMS envoyés par (.+?) à : ([\s\S]+)$/, '$1 SMS sent via $2 to: $3'],
  [/^Aucun service SMS n'est réglé sur le serveur : l'application Messages de cet appareil va s'ouvrir avec (?:les numéros|le numéro) et le message\. Relisez, puis envoyez\.$/,
    'No SMS service is set up on the server: this device\'s Messages app will open with the number(s) and the message. Read it, then send.'],
  [/^Ce message fait (\d+) caractères : un SMS groupé en accepte 480\. Raccourcissez-le\.$/, 'This message is $1 characters long: a group SMS allows 480. Shorten it.'],
  [/^Merci (.+), votre présence est notée\. Bonne réunion !$/, 'Thank you $1, your attendance is recorded. Have a good meeting!'],
  [/^(.+), votre présence était déjà notée\. Bonne réunion !$/, '$1, your attendance was already recorded. Have a good meeting!'],
  [/^Votre vote est enregistré : (pour|contre|abstention)\.$/, (_, c) => `Your vote is recorded: ${{ pour: 'for', contre: 'against', abstention: 'abstain' }[c]}.`],
  [/^Réunion (aujourd'hui|demain), (.+), de 8 h 30 à 10 h\.(.*)$/, (_, q, d, l) => `Meeting ${q === 'demain' ? 'tomorrow' : 'today'}, ${d}, 8:30 to 10:00 a.m.${l.replace(' Lieu : ', ' Venue: ')}`],
  [/^(.+), de 8 h 30 à 10 h \(heure de Guinée\)\.(?: Lieu : (.+)\.)?$/, (_, d, l) => `${d}, 8:30 to 10:00 a.m. (Guinea time).${l ? ` Venue: ${l}.` : ''}`],
  [/^De 8 h 30 à 10 h, heure de Guinée, (aujourd'hui|demain|dans (\d+) jours)\.?(.*)$/, (_, q, n, r) => `8:30 to 10:00 a.m., Guinea time, ${q === 'demain' ? 'tomorrow' : n ? `in ${n} days` : 'today'}.${r.replace(/Lieu : /, 'Venue: ')}`],
  [/^sur (.+) attendus$/, 'of $1 expected'],
  [/^: (\d+) absences de suite$/, ': $1 absences in a row'], [/^: décision prévue le (.+)$/, ': decision due on $1'],
  [/^Aucune cotisation n'est due par (.+) pour (.+)\.$/, 'No dues are owed by $1 for $2.'],
  [/^Choisissez une année entre (\d+) et (\d+)\.$/, 'Choose a year between $1 and $2.'],
  [/^L'année (\d+) est suivie par le logiciel : son total se calcule tout seul\.$/, 'The year $1 is tracked by the software: its total is calculated automatically.'],
  [/^La date d'inscription ne peut pas être avant (\d+)\.$/, 'The registration date cannot be before $1.'], [/^La première utilisation ne peut pas être avant (\d+)\.$/, 'First use cannot be before $1.'],
  [/^Le logiciel suit l'argent depuis (.+)\. Pour une date plus ancienne, inscrivez le total de l'année dans Caisse, « Années précédentes »\.$/, 'The software tracks money since $1. For an older date, enter the year\'s total in Treasury, “Previous years”.'],
  [/^Le mot de passe doit contenir au moins (\d+) caractères\.$/, 'The password must contain at least $1 characters.'],
  [/^Ici (\d\d:\d\d)$/, 'Here $1'], [/^Réunion dans (\d+) jours$/, 'Meeting in $1 days'],
  [/^Taille du texte : (normale|grande|très grande)$/, (_, t) => `Text size: ${{ normale: 'normal', grande: 'large', 'très grande': 'very large' }[t]}`],
  [/^Amendes \((\d+)\)$/, 'Fines ($1)'], [/^Prêts \((\d+)\)$/, 'Loans ($1)'], [/^Amendes dues \((\d+)\)$/, 'Fines due ($1)'], [/^Prêts en cours \((\d+)\)$/, 'Current loans ($1)'],
  [/^Amende (.+)$/, 'Fine $1'], [/^Amende de (.+) encaissée\.$/, 'Fine of $1 recorded.'], [/^Amende pour une absence non excusée \((.+)\)$/, 'Fine for an unexcused absence ($1)'],
  [/^Amende pour un retard de cotisation \((.+)\)$/, 'Fine for late dues ($1)'], [/^Absence non excusée, réunion du (.+)$/, 'Unexcused absence, meeting of $1'],
  [/^Retard de cotisation \((\d+) mois\)$/, 'Late dues ($1 months)'], [/^(.+) : (.+) pour (\d+) mois de retard\.$/, '$1: $2 for $3 months overdue.'],
  [/^Montant prêté \((.+)\)$/, 'Amount lent ($1)'], [/^Budget de l'année \((.+)\)$/, 'Budget for the year ($1)'], [/^Budget prévu : (.+)$/, 'Planned budget: $1'],
  [/^Catégorie : (.+)$/, 'Category: $1'], [/^(\d+) % du budget utilisé$/, '$1% of the budget used'], [/^Aucun budget ni dépense en (\d+)\.$/, 'No budget or expenses in $1.'],
  [/^Reste (.+)$/, 'Remaining $1'], [/^Prêt : reste (.+) sur (.+)$/, 'Loan: $1 left of $2'], [/^Prochaine échéance : (.+)\.$/, 'Next instalment: $1.'],
  [/^(.+) le (\d{4}-\d\d-\d\d)$/, '$1 on $2'], [/^Le (\d{4}-\d\d-\d\d)$/, 'On $1'], [/^(.+) retournent dans la caisse\.$/, '$1 go back into the treasury.'],
  [/^(.+)\. Remboursement en (\d+) mois(?:, prochaine échéance : (.+))?\.$/, (_, m, n, e) => `${traduire(m)}. Repaid over ${n} months${e ? `, next instalment: ${e}` : ''}.`],
  [/^(.+) pourra se connecter avec son seul mot de passe, puis la réactiver avec un nouveau téléphone\.$/, '$1 will be able to sign in with just a password, then turn it on again with a new phone.'],
  [/^« (.+) » ne sera plus visible par les membres\.$/, '“$1” will no longer be visible to members.'], [/^« (.+) » est ajouté\. Les membres le voient sur leur page\.$/, '“$1” is added. Members see it on their page.'],
  [/^(\d+) Ko$/, '$1 KB'], [/^Il ne reste que (.+) à rembourser\.$/, 'Only $1 is left to repay.'],
  [/^Ce fichier dépasse (\d+) Mo\. Prenez une photo moins grande, ou réduisez le PDF\.$/, 'This file is over $1 MB. Take a smaller photo, or reduce the PDF.'],
  [/^Cette opération vient d'(une amende|un prêt|un remboursement) : annulez-la depuis le dossier du membre\.$/, (_, o) => `This transaction comes from ${{ 'une amende': 'a fine', 'un prêt': 'a loan', 'un remboursement': 'a repayment' }[o]}: cancel it from the member's file.`],
  [/^([^:]+) : (.+), (\d[\d\s\u00A0]*\u00A0?[A-Z]{3})\.\n?(Elle a été payée : l'argent sort aussi de la caisse\.)?$/, (_, a, b, c, d) => `${a}: ${b}, ${c}.${d ? '\nIt was paid: the money also leaves the treasury.' : ''}`], [/^(\d+) %$/, '$1%'], [/^dim\. (\d+)$/, 'Sun. $1']
];

const DICTIONNAIRE = new Map(Object.entries({ ...MOTS, ...MOTS_V6 }).map(([fr, en]) => [fr.trim(), en]));

/** Traduit un texte affiché ; un texte inconnu (donnée, nom) reste tel quel. */
export function traduire(texte) {
  const m = /^(\s*)([\s\S]*?)(\s*)$/.exec(texte);
  const coeur = m[2];
  if (!coeur || !/[A-Za-zÀ-ÿ]/.test(coeur)) return texte;
  let r = DICTIONNAIRE.get(coeur);
  if (r === undefined) for (const [motif, remplacement] of MOTIFS) if (motif.test(coeur)) { r = coeur.replace(motif, remplacement); break; }
  return r === undefined ? texte : m[1] + r + m[3];
}

const ATTRIBUTS = ['placeholder', 'aria-label', 'title'];
// Les champs de saisie et les codes ne sont jamais traduits.
const A_EVITER = 'textarea, script, style, .code, [translate=no]';

function traduireNoeud(n) {
  if (n.nodeType === Node.TEXT_NODE) {
    if (n.parentElement?.closest(A_EVITER)) return;
    const t = traduire(n.data);
    if (t !== n.data) n.data = t;
    return;
  }
  if (n.nodeType !== Node.ELEMENT_NODE || n.closest(A_EVITER)) return;
  for (const el of [n, ...n.querySelectorAll('*')]) {
    if (el.closest(A_EVITER)) continue;
    for (const a of ATTRIBUTS) {
      const v = el.getAttribute(a);
      if (v) { const t = traduire(v); if (t !== v) el.setAttribute(a, t); }
    }
  }
  const parcours = document.createTreeWalker(n, NodeFilter.SHOW_TEXT);
  for (let t = parcours.nextNode(); t; t = parcours.nextNode()) traduireNoeud(t);
}

/** Traduit la page puis tout ce qui s'y ajoute. */
export function traduireLaPage() {
  traduireNoeud(document.documentElement);
  new MutationObserver(changements => {
    for (const c of changements) {
      if (c.type === 'childList') c.addedNodes.forEach(traduireNoeud);
      else if (c.type === 'characterData') traduireNoeud(c.target);
      else if (c.type === 'attributes') {
        const v = c.target.getAttribute(c.attributeName);
        if (v && !c.target.closest(A_EVITER)) { const t = traduire(v); if (t !== v) c.target.setAttribute(c.attributeName, t); }
      }
    }
  }).observe(document.documentElement, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ATTRIBUTS });
}
