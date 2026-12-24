using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using ReunionMensuelle.Core;
using ReunionMensuelle.VuesModeles;

namespace ReunionMensuelle.Vues;

/// <summary>
/// Graphique à barres simple, avec une deuxième barre ou un trait gris facultatif pour comparer.
/// Le détail d'une barre s'affiche au survol. Dessiné sans bibliothèque externe.
/// </summary>
public sealed class GraphiqueBarres : FrameworkElement
{
    public static readonly DependencyProperty DonneesProperty = DependencyProperty.Register(
        nameof(Donnees), typeof(IReadOnlyList<Barre>), typeof(GraphiqueBarres),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register(
        nameof(Maximum), typeof(double), typeof(GraphiqueBarres),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SuffixeProperty = DependencyProperty.Register(
        nameof(Suffixe), typeof(string), typeof(GraphiqueBarres),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly Brush Barre = Figer("#296BB1");
    private static readonly Brush SecondeBarre = Figer("#E0662A");
    private static readonly Pen LigneZero = new(Figer("#8A8A8A"), 1);
    private static readonly Brush BarreSurvol = Figer("#1F5590");
    private static readonly Brush Encre = Figer("#191919");
    private static readonly Brush EncreDouce = Figer("#666666");
    private static readonly Pen Grille = new(Figer("#E7E7E7"), 1);
    private static readonly Pen Attendu = new(Figer("#8A8A8A"), 2);
    private static readonly Pen Cadre = new(Figer("#C9CED6"), 1);
    private static readonly Typeface Police = new("Segoe UI");
    private static readonly Typeface PoliceGrasse = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    private const double Haut = 26, Bas = 26, Droite = 6;
    private double _gauche = 60;
    private int _survol = -1;

    static GraphiqueBarres()
    {
        Grille.Freeze();
        LigneZero.Freeze();
        Attendu.Freeze();
        Cadre.Freeze();
    }

    public IReadOnlyList<Barre>? Donnees
    {
        get => (IReadOnlyList<Barre>?)GetValue(DonneesProperty);
        set => SetValue(DonneesProperty, value);
    }

    /// <summary>Haut de l'échelle ; 0 = calculé d'après les données.</summary>
    public double Maximum
    {
        get => (double)GetValue(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    /// <summary>Texte ajouté aux nombres de l'échelle, par exemple « % ».</summary>
    public string Suffixe
    {
        get => (string)GetValue(SuffixeProperty);
        set => SetValue(SuffixeProperty, value);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var n = Donnees?.Count ?? 0;
        var x = e.GetPosition(this).X - _gauche;
        var largeur = ActualWidth - _gauche - Droite;
        Survoler(n == 0 || x < 0 || x >= largeur ? -1 : (int)(x / (largeur / n)));
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Survoler(-1);
    }

    private void Survoler(int index)
    {
        if (index == _survol) return;
        _survol = index;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Fond transparent : sans lui, le survol ne serait détecté que sur les barres.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        var donnees = Donnees;
        if (donnees is null || donnees.Count == 0 || ActualWidth < 200 || ActualHeight < 100) return;

        var maximum = Maximum > 0 ? Maximum : Math.Max(0, donnees.Max(t => Math.Max(t.Valeur, Math.Max(t.Cible ?? 0, t.Seconde ?? 0))));
        var minimum = Math.Min(0, donnees.Min(t => t.Valeur)); // un solde peut être négatif
        var pas = PasRond(maximum - minimum);
        var bas = (int)Math.Floor(minimum / pas);
        var graduations = Math.Max(1, (int)Math.Ceiling(maximum / pas) - bas);
        var (plancher, etendue) = (pas * bas, pas * graduations);

        var libelles = Enumerable.Range(0, graduations + 1).Select(i => Texte(Montant.Nombre((decimal)(plancher + pas * i)) + Suffixe, 12, EncreDouce)).ToList();
        _gauche = Math.Max(40, libelles.Max(l => l.Width) + 12);

        var zone = new Rect(_gauche, Haut, ActualWidth - _gauche - Droite, ActualHeight - Haut - Bas);
        double Y(double v) => zone.Bottom - (v - plancher) / etendue * zone.Height;

        for (var i = 0; i <= graduations; i++)
        {
            var y = Math.Round(Y(plancher + pas * i)) + 0.5;
            dc.DrawLine(bas < 0 && i == -bas ? LigneZero : Grille, new Point(zone.Left, y), new Point(zone.Right, y));
            dc.DrawText(libelles[i], new Point(_gauche - 10 - libelles[i].Width, y - libelles[i].Height / 2));
        }

        var colonne = zone.Width / donnees.Count;
        var largeur = Math.Min(30, colonne * 0.55);
        var sommet = donnees.Max(t => t.Valeur);
        var sommetEcrit = false;

        for (var i = 0; i < donnees.Count; i++)
        {
            var t = donnees[i];
            var centre = zone.Left + colonne * (i + 0.5);

            if (t.Seconde is { } seconde)
            {
                // Deux barres côte à côte, séparées de 2 pixels.
                var demi = Math.Min(22, colonne * 0.32);
                DessinerBarre(dc, i == _survol ? BarreSurvol : Barre, centre - demi - 1, demi, t.Valeur, Y);
                DessinerBarre(dc, SecondeBarre, centre + 1, demi, seconde, Y);
            }
            else
            {
                DessinerBarre(dc, i == _survol ? BarreSurvol : Barre, centre - largeur / 2, largeur, t.Valeur, Y);
            }
            if (t.Cible > 0)
            {
                var y = Y(t.Cible.Value);
                dc.DrawLine(Attendu, new Point(centre - largeur / 2 - 5, y), new Point(centre + largeur / 2 + 5, y));
            }

            var nom = Texte(t.Libelle, 12, i == _survol ? Encre : EncreDouce);
            dc.DrawText(nom, new Point(centre - nom.Width / 2, zone.Bottom + 6));

            // Seule la plus haute barre porte son montant ; les autres s'affichent au survol et dans le tableau.
            if (!sommetEcrit && _survol < 0 && t.Seconde is null && sommet > 0 && t.Valeur == sommet)
            {
                sommetEcrit = true;
                var valeur = Texte(t.ValeurTexte, 12, Encre, PoliceGrasse);
                dc.DrawText(valeur, new Point(
                    Math.Clamp(centre - valeur.Width / 2, zone.Left, Math.Max(zone.Left, zone.Right - valeur.Width)),
                    Y(Math.Max(t.Valeur, t.Cible ?? 0)) - valeur.Height - 4));
            }
        }

        if (_survol >= 0 && _survol < donnees.Count)
            DessinerBulle(dc, donnees[_survol], zone, zone.Left + colonne * (_survol + 0.5), colonne);
    }

    private void DessinerBulle(DrawingContext dc, Barre t, Rect zone, double centre, double colonne)
    {
        FormattedText[] lignes =
        [
            Texte(t.Titre, 12, EncreDouce),
            Texte(t.ValeurTexte, 13, Encre, PoliceGrasse),
            Texte(t.Detail, 12, EncreDouce)
        ];
        var largeur = lignes.Max(l => l.Width) + 20;
        var hauteur = lignes.Sum(l => l.Height) + 14;
        // À droite de la barre survolée, ou à gauche s'il n'y a plus de place.
        var x = centre + colonne / 2 + largeur <= zone.Right ? centre + colonne / 2 : centre - colonne / 2 - largeur;
        dc.DrawRoundedRectangle(Brushes.White, Cadre, new Rect(Math.Max(0, x), 4, largeur, hauteur), 4, 4);
        var y = 11.0;
        foreach (var l in lignes)
        {
            dc.DrawText(l, new Point(Math.Max(0, x) + 10, y));
            y += l.Height;
        }
    }

    private static void DessinerBarre(DrawingContext dc, Brush couleur, double x, double largeur, double valeur, Func<double, double> y)
    {
        if (valeur > 0) dc.DrawGeometry(couleur, null, BarreArrondie(x, y(valeur), largeur, y(0) - y(valeur)));
        else if (valeur < 0) dc.DrawRectangle(couleur, null, new Rect(x, y(0), largeur, y(valeur) - y(0)));
    }

    private static StreamGeometry BarreArrondie(double x, double y, double largeur, double hauteur)
    {
        var r = Math.Min(4, Math.Min(largeur / 2, hauteur));
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(new Point(x, y + hauteur), true, true);
            c.LineTo(new Point(x, y + r), false, false);
            c.ArcTo(new Point(x + r, y), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            c.LineTo(new Point(x + largeur - r, y), false, false);
            c.ArcTo(new Point(x + largeur, y + r), new Size(r, r), 0, false, SweepDirection.Clockwise, false, false);
            c.LineTo(new Point(x + largeur, y + hauteur), false, false);
        }
        g.Freeze();
        return g;
    }

    /// <summary>Pas de graduation lisible (1, 2 ou 5 × 10ⁿ) donnant environ 4 lignes.</summary>
    private static double PasRond(double maximum)
    {
        if (maximum <= 0) return 25;
        var brut = maximum / 4;
        var puissance = Math.Pow(10, Math.Floor(Math.Log10(brut)));
        var facteur = brut / puissance;
        var pas = (facteur <= 1 ? 1 : facteur <= 2 ? 2 : facteur <= 5 ? 5 : 10) * puissance;
        return pas;
    }

    private FormattedText Texte(string texte, double taille, Brush couleur, Typeface? police = null) =>
        new(texte, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, police ?? Police, taille, couleur,
            VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static SolidColorBrush Figer(string couleur)
    {
        var pinceau = new SolidColorBrush((Color)ColorConverter.ConvertFromString(couleur));
        pinceau.Freeze();
        return pinceau;
    }
}
