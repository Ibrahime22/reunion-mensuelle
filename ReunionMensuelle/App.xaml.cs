using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using ReunionMensuelle.Core;
using ReunionMensuelle.Vues;
using ReunionMensuelle.VuesModeles;

namespace ReunionMensuelle;

public partial class App : Application
{
    private ServeurDistant? _serveur;
    private BaseDeDonnees? _surPlace;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = Calendrier.Culture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = Calendrier.Culture;
        FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Calendrier.Culture.Name)));

        var dialogue = new DialogueWindows();
        DispatcherUnhandledException += (_, args) =>
        {
            dialogue.Erreur("Une erreur inattendue s'est produite. Votre dernière action n'a peut-être pas été enregistrée.\n\n"
                + args.Exception.Message);
            args.Handled = true;
        };

        // Connexion, puis fenêtre principale ; « Se déconnecter » ramène à la connexion.
        while (true)
        {
            var vm = new ConnexionVM(Reglages.LireAdresse() ?? "", Joindre);
            // Une adresse déjà choisie est utilisée sans la redemander.
            if (Reglages.LireAdresse() is not null) vm.Joindre();
            var connexion = new ConnexionFenetre(vm);
            connexion.ShowDialog();
            if (connexion.Ouverts is not { } services) break;
            Reglages.EcrireAdresse(vm.Adresse.Trim());

            var principale = new MainWindow(new PrincipalVM(services, dialogue));
            principale.ShowDialog();
            _serveur?.Fermer();
            if (!principale.Deconnexion) break;
        }

        try
        {
            _surPlace?.SauvegarderAujourdhui(DateOnly.FromDateTime(DateTime.Now), remplacer: true);
        }
        catch (Exception ex)
        {
            dialogue.Erreur("La sauvegarde automatique a échoué : " + ex.Message);
        }
        Shutdown();
    }

    private Acces Joindre(string adresse)
    {
        _serveur?.Dispose();
        (_serveur, _surPlace) = (null, null);
        if (adresse != "")
        {
            _serveur = new ServeurDistant(adresse, occupe => Mouse.OverrideCursor = occupe ? Cursors.Wait : null);
            return new Acces(_serveur.Connexion, _serveur.Ouvrir, true);
        }
        try
        {
            var bd = _surPlace = new BaseDeDonnees(BaseDeDonnees.CheminParDefaut);
            return new Acces(new ConnexionSurPlace(bd, () => DateTime.Now), s => Services.SurPlace(bd, s.Admin, () => DateTime.Now), false);
        }
        catch (Exception ex) when (ex is not ErreurMetier)
        {
            throw new ErreurMetier($"Impossible d'ouvrir les données : {BaseDeDonnees.CheminParDefaut}. {ex.Message}");
        }
    }

    /// <summary>Enregistre le champ en cours de saisie, par exemple avant de fermer la fenêtre.</summary>
    public static void ValiderSaisieEnCours()
    {
        if (Keyboard.FocusedElement is TextBox champ)
            champ.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
    }
}

/// <summary>
/// Adresse du serveur : celle choisie par l'utilisateur, sinon celle du fichier « serveur.txt »
/// livré à côté du logiciel. Une adresse vide désigne cet ordinateur ; null = rien n'est encore choisi.
/// </summary>
public static class Reglages
{
    private static readonly string Fichier = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ReunionMensuelle", "serveur.txt");

    public static string? LireAdresse()
    {
        foreach (var chemin in new[] { Fichier, Path.Combine(AppContext.BaseDirectory, "serveur.txt") })
            if (File.Exists(chemin)) return File.ReadAllText(chemin).Trim();
        return null;
    }

    public static void EcrireAdresse(string adresse)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Fichier)!);
        File.WriteAllText(Fichier, adresse);
    }
}

public sealed class DialogueWindows : IDialogue
{
    private const string Titre = "Réunion mensuelle";

    private static Window? Active => Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive);

    public void Erreur(string message) => Afficher(message, MessageBoxButton.OK, MessageBoxImage.Warning);

    public void Information(string message) => Afficher(message, MessageBoxButton.OK, MessageBoxImage.Information);

    public bool Confirmer(string question) =>
        Afficher(question, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public bool EnregistrerFichier(string nomPropose, byte[] contenu, bool ouvrir)
    {
        var extension = Path.GetExtension(nomPropose);
        var boite = new SaveFileDialog { FileName = nomPropose, DefaultExt = extension, Filter = $"Fichier {extension}|*{extension}" };
        if (boite.ShowDialog(Active) != true) return false;
        try
        {
            File.WriteAllBytes(boite.FileName, contenu);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Le fichier n'a pas pu être enregistré. S'il est ouvert dans un autre logiciel, fermez-le. " + e.Message);
        }
        if (ouvrir) OuvrirLien(boite.FileName);
        return true;
    }

    public byte[]? ChoisirFichier(string extension)
    {
        var boite = new OpenFileDialog { Filter = $"Fichier .{extension}|*.{extension}" };
        if (boite.ShowDialog(Active) != true) return null;
        try
        {
            return File.ReadAllBytes(boite.FileName);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ErreurMetier("Le fichier n'a pas pu être lu. " + e.Message);
        }
    }

    public void OuvrirLien(string lien)
    {
        try
        {
            Process.Start(new ProcessStartInfo(lien) { UseShellExecute = true });
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException)
        {
            throw new ErreurMetier("Aucun logiciel n'est installé sur cet ordinateur pour ouvrir cet élément.");
        }
    }

    public void Copier(string texte)
    {
        try
        {
            Clipboard.SetText(texte);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            throw new ErreurMetier("Le presse-papiers est occupé par un autre logiciel. Réessayez.");
        }
    }

    public void OuvrirDossier(DossierVM dossier) => new DossierFenetre(dossier) { Owner = Active }.ShowDialog();

    /// <summary>Photo de profil : réduite à 480 pixels au plus et enregistrée en JPEG, comme sur le site.</summary>
    public byte[]? ChoisirPhoto()
    {
        var boite = new OpenFileDialog { Filter = "Photos|*.jpg;*.jpeg;*.png;*.webp;*.bmp;*.heic" };
        if (boite.ShowDialog(Active) != true) return null;
        try
        {
            var source = new System.Windows.Media.Imaging.BitmapImage();
            source.BeginInit();
            source.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            source.UriSource = new Uri(boite.FileName);
            source.EndInit();
            var echelle = Math.Min(1.0, 480.0 / Math.Max(source.PixelWidth, source.PixelHeight));
            var reduite = new System.Windows.Media.Imaging.TransformedBitmap(source, new System.Windows.Media.ScaleTransform(echelle, echelle));
            var jpeg = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 85 };
            jpeg.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(reduite));
            using var flux = new MemoryStream();
            jpeg.Save(flux);
            return flux.ToArray();
        }
        catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException or ArgumentException)
        {
            throw new ErreurMetier("Cette photo ne peut pas être lue. Essayez une photo JPEG ou PNG. " + e.Message);
        }
    }

    private static MessageBoxResult Afficher(string texte, MessageBoxButton boutons, MessageBoxImage image) => Active is { } fenetre
        ? MessageBox.Show(fenetre, texte, Titre, boutons, image)
        : MessageBox.Show(texte, Titre, boutons, image);
}
