using System.Globalization;

namespace ReunionMensuelle.Core;

/// <summary>Textes des documents (PDF, Excel) et des messages, en français ou en anglais.</summary>
public sealed class Langue
{
    public static readonly Langue Francais = new("fr"), Anglais = new("en");
    public string Code { get; }
    public bool EstAnglais => Code == "en";
    private readonly CultureInfo _culture;

    private Langue(string code)
    {
        Code = code;
        _culture = CultureInfo.GetCultureInfo(code == "en" ? "en-GB" : "fr-FR");
    }

    public static Langue De(string? code) => code is "en" or "EN" ? Anglais : Francais;

    /// <summary>Traduit un texte français (avec des {0}, {1}… à remplir). Un texte inconnu reste en français.</summary>
    public string T(string francais, params object?[] valeurs)
    {
        var modele = EstAnglais && Dictionnaire.TryGetValue(francais, out var en) ? en : francais;
        return valeurs.Length == 0 ? modele : string.Format(CultureInfo.InvariantCulture, modele, valeurs);
    }

    public string NomMois(int mois) => EstAnglais ? _culture.DateTimeFormat.GetMonthName(mois) : Calendrier.NomMois(mois);
    public string MoisAnnee(int annee, int mois) => $"{NomMois(mois)} {annee}";
    public string DateLongue(DateOnly date) => EstAnglais ? date.ToString("dddd d MMMM yyyy", _culture) : Calendrier.DateLongue(date);
    public string Horaire => EstAnglais ? "8:30 to 10:00 a.m." : Calendrier.Horaire;

    private static readonly Dictionary<string, string> Dictionnaire = new()
    {
        // Version 6.3 : rapport de réunion, liste des membres, reçu d'avance
        ["Membres dans l'ordre d'inscription."] = "Members in order of registration.",
        ["Inscrit le"] = "Registered on",
        ["Abs."] = "Abs.",
        ["Absent"] = "Absent",
        ["Amendes ({0})"] = "Fines ({0})",
        ["Assiduité"] = "Regularity",
        ["Aucune autre opération ce jour-là."] = "No other transaction that day.",
        ["Aucune cotisation encaissée ce jour-là."] = "No dues recorded that day.",
        ["Autres entrées et dépenses du jour"] = "Other income and expenses of the day",
        ["Catégorie"] = "Category",
        ["Ce paiement couvre {0} réunions, de celle du {1} à celle du {2}."] = "This payment covers {0} meetings, from the one on {1} to the one on {2}.",
        ["Commune ou ville"] = "District or city",
        ["Cotisations du mois de {0}"] = "Dues for {0}",
        ["Cotisations encaissées le jour de la réunion"] = "Dues recorded on the meeting day",
        ["Courriel"] = "Email",
        ["Dons aux collectes ({0})"] = "Donations to collections ({0})",
        ["Dont {0} payés d'avance pour les réunions suivantes."] = "Including {0} paid in advance for the following meetings.",
        ["Due"] = "Due",
        ["Décisions à suivre ({0})"] = "Decisions to follow up ({0})",
        ["Dépensé ce jour-là"] = "Spent that day",
        ["En Guinée"] = "In Guinea",
        ["En résumé"] = "Summary",
        ["Exc."] = "Exc.",
        ["Excusé"] = "Excused",
        ["Irrégulier"] = "Irregular",
        ["Irréguliers (de 50 à 79 %)"] = "Irregular (50 to 79%)",
        ["Le trésorier"] = "The treasurer",
        ["Les membres ({0})"] = "Members ({0})",
        ["Lieu"] = "Location",
        ["Liste des membres inscrits"] = "Registered members",
        ["Liste des membres, {0}"] = "Member list, {0}",
        ["Membres attendus"] = "Expected members",
        ["Membres inscrits"] = "Registered members",
        ["Mois payés"] = "Months paid",
        ["Nom du père"] = "Father's name",
        ["Nombre"] = "Number",
        ["Pas encore de réunion"] = "No meeting yet",
        ["Pas encore notés"] = "Not yet recorded",
        ["Payée le {0}"] = "Paid on {0}",
        ["Prochaine réunion : {0}, {1}."] = "Next meeting: {0}, {1}.",
        ["Prés."] = "Pres.",
        ["Prés. : présent ; Exc. : absent excusé ; Abs. : absent sans excuse. Taux : part des réunions où le membre était présent."] = "Pres.: present; Exc.: excused absence; Abs.: unexcused absence. Rate: share of meetings the member attended.",
        ["Présence moyenne"] = "Average attendance",
        ["Présences"] = "Attendance",
        ["Présent"] = "Present",
        ["Période"] = "Period",
        ["Rapport de la réunion"] = "Meeting report",
        ["Rapport de la réunion du {0}, {1}"] = "Meeting report {0}, {1}",
        ["Rapport établi le {0} par {1}."] = "Report prepared on {0} by {1}.",
        ["Responsable"] = "Owner",
        ["Reçu ce jour-là"] = "Received that day",
        ["Régulier"] = "Regular",
        ["Réguliers (80 % de présence ou plus)"] = "Regular (80% attendance or more)",
        ["Résumé"] = "Summary",
        ["Réunion annulée."] = "Meeting cancelled.",
        ["Réunion terminée."] = "Meeting finished.",
        ["Réunions"] = "Meetings",
        ["Situation"] = "Status",
        ["Situation au {0}. Présences {1} ({2} réunions tenues)."] = "Status on {0}. Attendance {1} ({2} meetings held).",
        ["Somme avant la réunion"] = "Amount before the meeting",
        ["Somme à la fin de la réunion"] = "Amount at the end of the meeting",
        ["Souvent absent"] = "Often absent",
        ["Souvent absents (moins de 50 %)"] = "Often absent (under 50%)",
        ["Taux"] = "Rate",
        ["Taux de présence"] = "Attendance rate",
        ["Taux de présence (%)"] = "Attendance rate (%)",
        ["Total des cotisations du jour"] = "Total dues of the day",
        ["Valeur"] = "Value",
        ["depuis le début"] = "since the beginning",
        ["en {0}"] = "in {0}",
        ["{0} à {1} ({2} mois)"] = "{0} to {1} ({2} months)",
        ["À l'extérieur du pays"] = "Outside the country",
        ["Échéance"] = "Due date",
        // Relevé de cotisations (version 6.2)
        ["Relevé de cotisations {0}, {1}"] = "Contributions statement {0}, {1}",
        ["Relevé de cotisations {0}"] = "Contributions statement {0}",
        ["Membre : {0}, identifiant {1}"] = "Member: {0}, ID {1}",
        ["Fils ou fille de {0}"] = "Son or daughter of {0}",
        ["Membre depuis le {0}"] = "Member since {0}",
        ["Cotisation mensuelle : {0}"] = "Monthly contribution: {0}",
        ["Cotisations de l'année"] = "Contributions for the year",
        ["Aucune cotisation suivie par le logiciel pour cette année."] = "No contributions tracked by the software for this year.",
        ["Mois"] = "Month", ["Dû"] = "Due", ["Payé"] = "Paid", ["Reste"] = "Remaining", ["Mode"] = "Method", ["Date"] = "Date",
        ["Total dû : {0}. Total payé : {1}. Reste à payer : {2}."] = "Total due: {0}. Total paid: {1}. Remaining: {2}.",
        ["Versements reçus en {0}"] = "Payments received in {0}",
        ["Aucun versement reçu cette année."] = "No payments received this year.",
        ["Relevé établi le {0} par le logiciel du groupe, d'après les paiements enregistrés par le trésorier."] = "Statement issued on {0} by the group's software, based on payments recorded by the treasurer.",
        // Procès-verbal
        ["Procès-verbal, {0}, {1}"] = "Minutes, {0}, {1}",
        ["Procès-verbal de réunion"] = "Meeting minutes",
        ["Réunion du {0}, {1}"] = "Meeting of {0}, {1}",
        ["Lieu : {0}"] = "Place: {0}",
        ["Version provisoire : la réunion n'est pas encore terminée."] = "Draft: the meeting is not finished yet.",
        ["Aucun"] = "None",
        ["{0} (motif : {1})"] = "{0} (reason: {1})",
        ["Présents"] = "Present",
        ["Absents excusés"] = "Excused",
        ["Absents"] = "Absent",
        ["Points débattus ({0})"] = "Items discussed ({0})",
        ["Aucun point enregistré."] = "No item recorded.",
        ["Décision : {0}"] = "Decision: {0}",
        ["responsable : {0}"] = "in charge: {0}",
        ["échéance : {0}"] = "due: {0}",
        ["Suivi : {0}"] = "Follow-up: {0}", ["Suivi"] = "Follow-up", ["Adopté"] = "Adopted", ["Rejeté"] = "Rejected", ["Égalité"] = "Tie", ["Aucun vote"] = "No vote",
        ["Somme totale de la réunion"] = "Total group balance", ["Total des entrées"] = "Total income", ["Total des dépenses"] = "Total expenses",
        ["Vote : {0}"] = "Vote: {0}",
        [" Dont en ligne : pour {0}, contre {1}, abstention {2}."] = " Online: for {0}, against {1}, abstain {2}.",
        ["Le président"] = "The president",
        ["Le secrétaire"] = "The secretary",
        ["Signature :\u00A0"] = "Signature:\u00A0",
        // Reçu
        ["Reçu {0}, {1}"] = "Receipt {0}, {1}",
        ["Reçu de cotisation n° {0}"] = "Contribution receipt no. {0}",
        ["Reçu de : {0}, identifiant {1}"] = "Received from: {0}, ID {1}",
        ["Adresse : {0}"] = "Address: {0}",
        ["Date du paiement : {0}"] = "Payment date: {0}",
        ["Mode de paiement : {0}"] = "Payment method: {0}",
        ["Référence de la transaction : {0}"] = "Transaction reference: {0}",
        ["Mois de cotisation"] = "Month",
        ["Montant"] = "Amount",
        ["Total reçu : {0}"] = "Total received: {0}",
        ["Encaissé par : {0}"] = "Received by: {0}",
        ["Signature : ______________________________"] = "Signature: ______________________________",
        ["Comptant"] = "Cash", ["Virement"] = "Bank transfer", ["Autre"] = "Other",
        // Rapport annuel
        ["Rapport {0}, {1}"] = "Report {0}, {1}",
        ["Rapport de l'année {0}"] = "Annual report {0}",
        ["Année en cours : situation au {0}."] = "Current year: situation on {0}.",
        ["Argent de la réunion"] = "Group funds",
        ["Somme au début de l'année"] = "Balance at the start of the year",
        ["Argent reçu"] = "Money received",
        ["Argent dépensé"] = "Money spent",
        ["Somme totale aujourd'hui"] = "Total balance today",
        ["Somme à la fin de l'année"] = "Balance at the end of the year",
        ["Dont, avant l'utilisation du logiciel : {0} reçus et {1} dépensés."] = "Of which, before using the software: {0} received and {1} spent.",
        ["Mois par mois"] = "Month by month",
        ["Mois"] = "Month", ["Reçu"] = "Received", ["Dépensé"] = "Spent", ["Somme totale"] = "Balance",
        ["Dépenses et autres entrées"] = "Expenses and other income",
        ["Date"] = "Date", ["Libellé"] = "Description", ["Entrée"] = "Income", ["Dépense"] = "Expense",
        ["Présences aux réunions"] = "Meeting attendance",
        ["Aucune réunion terminée n'est enregistrée pour cette année."] = "No finished meeting is recorded for this year.",
        ["Réunion"] = "Meeting", ["Membres"] = "Members", ["Part"] = "Share",
        ["Réunions tenues : {0}. Présence moyenne : {1} %."] = "Meetings held: {0}. Average attendance: {1}%.",
        ["Décisions prises ({0})"] = "Decisions taken ({0})",
        ["Aucune décision n'est enregistrée pour cette année."] = "No decision is recorded for this year.",
        ["Sujet"] = "Subject", ["Décision"] = "Decision", ["Fait"] = "Done", ["À faire"] = "To do",
        ["{0} (responsable : {1})"] = "{0} (in charge: {1})",
        // Classeur Excel
        ["Cotisations {0}"] = "Contributions {0}",
        ["Identifiant"] = "ID", ["Membre"] = "Member", ["Dû"] = "Due", ["Payé"] = "Paid", ["Reste"] = "Remaining", ["Statut"] = "Status",
        ["Dernier paiement"] = "Last payment", ["Totaux par mois"] = "Totals by month", ["Attendu"] = "Expected", ["Collecté"] = "Collected",
        ["Caisse"] = "Funds", ["Type"] = "Type", ["Enregistré par"] = "Recorded by", ["Bilan par année"] = "Summary by year", ["Année"] = "Year",
        ["Entrées"] = "Income", ["Dépenses"] = "Expenses", ["Solde à la fin de l'année"] = "Year-end balance",
        ["Nom"] = "Last name", ["Prénom"] = "First name", ["Téléphone"] = "Phone", ["Quartier"] = "District", ["Commune"] = "Town",
        ["Pays"] = "Country", ["Inscription"] = "Joined", ["Départ"] = "Left", ["Cotisation"] = "Contribution",
        ["Payée"] = "Paid", ["Partielle"] = "Partial", ["Non payée"] = "Unpaid", ["Exempté"] = "Exempt", ["En avance"] = "In advance",
        ["Collectes"] = "Collections", ["Collecte"] = "Collection", ["Donné"] = "Given", ["Mode"] = "Method", ["Référence"] = "Reference",
        // Rapport du trésorier
        ["Rapport du trésorier, {0}, {1}"] = "Treasurer's report, {0}, {1}",
        ["Rapport du trésorier"] = "Treasurer's report",
        ["Pour la réunion du {0}. Situation au {1}."] = "For the meeting of {0}. Situation on {1}.",
        ["Depuis la dernière réunion ({0})"] = "Since the last meeting ({0})",
        ["Rien n'a été encaissé ni dépensé depuis la dernière réunion."] = "Nothing was received or spent since the last meeting.",
        ["Cotisations de {0}"] = "Contributions for {0}",
        ["{0} payées sur {1} attendus ({2} membres sur {3} à jour pour ce mois)."] = "{0} paid out of {1} expected ({2} of {3} members up to date for this month).",
        ["Membres en retard ({0})"] = "Members behind ({0})",
        ["Aucun membre n'est en retard."] = "No member is behind.",
        ["Mois en retard"] = "Months behind", ["Montant dû"] = "Amount due",
        ["Amendes non payées ({0})"] = "Unpaid fines ({0})", ["Motif"] = "Reason",
        ["Prêts en cours ({0})"] = "Loans outstanding ({0})", ["Prêté"] = "Lent", ["Remboursé"] = "Repaid",
        ["Collectes ouvertes ({0})"] = "Open collections ({0})", ["Demandé"] = "Requested", ["Donateurs"] = "Donors",
        ["{0} sur {1}"] = "{0} of {1}", ["Libre"] = "Free amount",
        ["Préparé par : {0}"] = "Prepared by: {0}",
        ["Ouverte le {0}."] = "Opened on {0}.", ["Date limite : {0}."] = "Deadline: {0}.", ["Chacun donne ce qu'il veut."] = "Everyone gives what they wish.",
        ["{0} demandés à chaque membre."] = "{0} requested from each member.", ["Reçu : {0}, de {1} membres sur {2}."] = "Received: {0}, from {1} of {2} members.",
    };
}
