using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GestionCompte.Presentation;

namespace GestionCompte.App;

/// <summary>Zone montrée par la visite guidée : l'élément, son titre et son texte.</summary>
public sealed record ZoneVisite(FrameworkElement Element, string Titre, string Texte);

/// <summary>
/// Visite guidée (2.24.0, reprise de FiberFox) : les cartes visibles de l'écran sont montrées l'une après
/// l'autre, après une carte de présentation. Une carte est reconnue à son style « Carte » et à son titre
/// (style « TitreCarte ») ; son texte vient de <see cref="GuideModules"/>. Une zone sans titre peut être
/// nommée en XAML avec <c>local:Visite.Titre</c> (et <c>local:Visite.Texte</c>).
/// Lancée seulement par le bouton « Visite guidée ».
/// </summary>
public static class Visite
{
    public static readonly DependencyProperty TitreProperty =
        DependencyProperty.RegisterAttached("Titre", typeof(string), typeof(Visite), new PropertyMetadata(null));
    public static readonly DependencyProperty TexteProperty =
        DependencyProperty.RegisterAttached("Texte", typeof(string), typeof(Visite), new PropertyMetadata(null));

    public static string? GetTitre(DependencyObject o) => (string?)o.GetValue(TitreProperty);
    public static void SetTitre(DependencyObject o, string? v) => o.SetValue(TitreProperty, v);
    public static string? GetTexte(DependencyObject o) => (string?)o.GetValue(TexteProperty);
    public static void SetTexte(DependencyObject o, string? v) => o.SetValue(TexteProperty, v);

    /// <summary>Zones visibles de l'écran, dans l'ordre de l'écran, qui ont un texte.</summary>
    public static List<ZoneVisite> Zones(FrameworkElement racine, string ecran)
    {
        var carte = racine.TryFindResource("Carte") as Style;
        var titreCarte = racine.TryFindResource("TitreCarte") as Style;
        var entete = racine.TryFindResource("Entete");
        var trouves = new List<ZoneVisite>();
        var titresVus = new HashSet<string>();

        void Parcourir(DependencyObject o)
        {
            if (o is FrameworkElement fe)
            {
                // Visibility plutôt que IsVisible : les captures rendent l'écran sans l'afficher.
                if (fe.Visibility != Visibility.Visible)
                    return;
                if (fe.ActualWidth > 4 && fe.ActualHeight > 4)
                {
                    string? titre = GetTitre(fe);
                    if (titre is null && fe is Border b)
                    {
                        if (carte is not null && ReferenceEquals(b.Style, carte))
                            titre = TitreDe(b, carte, titreCarte);
                        else if (entete is not null && ReferenceEquals(b.Background, entete))
                            titre = GuideModules.Bandeau;
                    }
                    if (!string.IsNullOrWhiteSpace(titre))
                    {
                        var texte = GetTexte(fe) ?? GuideModules.Texte(ecran, titre);
                        // Une même carte en double (deux vues l'une sur l'autre) n'est montrée qu'une fois.
                        if (!string.IsNullOrWhiteSpace(texte) && titresVus.Add(titre))
                            trouves.Add(new ZoneVisite(fe, titre.Trim(), texte));
                    }
                }
            }
            if (o is Visual)
            {
                var n = VisualTreeHelper.GetChildrenCount(o);
                for (var i = 0; i < n; i++)
                    Parcourir(VisualTreeHelper.GetChild(o, i));
            }
        }

        Parcourir(racine);
        return trouves;
    }

    /// <summary>Titre de la carte : premier texte au style « TitreCarte » qui n'est pas dans une autre carte.</summary>
    private static string? TitreDe(Border carteBord, Style carte, Style? titreCarte)
    {
        if (titreCarte is null)
            return null;
        string? trouve = null;

        void Chercher(DependencyObject o)
        {
            if (trouve is not null)
                return;
            var n = VisualTreeHelper.GetChildrenCount(o);
            for (var i = 0; i < n && trouve is null; i++)
            {
                var enfant = VisualTreeHelper.GetChild(o, i);
                if (enfant is Border b && ReferenceEquals(b.Style, carte))
                    continue; // carte imbriquée : son titre est le sien
                if (enfant is TextBlock t && ReferenceEquals(t.Style, titreCarte) && t.Visibility == Visibility.Visible && !string.IsNullOrWhiteSpace(t.Text))
                {
                    trouve = t.Text;
                    return;
                }
                Chercher(enfant);
            }
        }

        Chercher(carteBord);
        return trouve;
    }
}

/// <summary>
/// Calque de la visite guidée, posé sur toute la fenêtre : fond assombri sauf la zone montrée (cadre de
/// couleur), carte avec titre, texte, n / N, Précédent / Suivant / Terminer et « Passer la visite ».
/// Échap ferme, ← → et Entrée changent d'étape. Aucune animation.
/// </summary>
public sealed class CalqueVisite : Grid
{
    private readonly Canvas _canvas = new();
    private readonly System.Windows.Shapes.Path _voile = new() { Fill = new SolidColorBrush(Color.FromArgb(0x99, 0x0F, 0x17, 0x2A)) };
    private readonly Rectangle _cadre = new() { StrokeThickness = 3, RadiusX = 10, RadiusY = 10, IsHitTestVisible = false };
    private readonly Border _carte = new() { CornerRadius = new CornerRadius(12), Padding = new Thickness(18, 14, 18, 12), Width = 400, BorderThickness = new Thickness(1) };
    private readonly TextBlock _titre = new() { FontSize = 15, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock _texte = new() { FontSize = 13, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 12), LineHeight = 19 };
    private readonly TextBlock _compte = new() { FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _precedent = new() { Content = "‹ Précédent", Padding = new Thickness(10, 4, 10, 4) };
    private readonly Button _suivant = new() { Content = "Suivant ›", Padding = new Thickness(12, 4, 12, 4), Margin = new Thickness(0) };
    private readonly Button _passer = new() { Content = "Passer la visite", Padding = new Thickness(8, 4, 8, 4) };

    private List<ZoneVisite> _zones = new();
    private string _ecran = "";
    private int _etape;

    public CalqueVisite()
    {
        Visibility = Visibility.Collapsed;
        Panel.SetZIndex(this, 900);
        Background = Brushes.Transparent; // bloque les clics derrière
        Focusable = true;

        _cadre.SetResourceReference(Shape.StrokeProperty, "Accent1");
        _carte.SetResourceReference(Border.BackgroundProperty, "FondCarte");
        _carte.SetResourceReference(Border.BorderBrushProperty, "Bordure");
        _carte.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Opacity = 0.35 };
        _titre.SetResourceReference(TextBlock.ForegroundProperty, "Texte");
        _texte.SetResourceReference(TextBlock.ForegroundProperty, "Texte");
        _compte.SetResourceReference(TextBlock.ForegroundProperty, "TexteDiscret");
        _suivant.SetResourceReference(StyleProperty, "BoutonPrincipal");

        var pied = new DockPanel { LastChildFill = false };
        DockPanel.SetDock(_compte, Dock.Left);
        pied.Children.Add(_compte);
        var boutons = new StackPanel { Orientation = Orientation.Horizontal };
        DockPanel.SetDock(boutons, Dock.Right);
        boutons.Children.Add(_passer);
        boutons.Children.Add(_precedent);
        boutons.Children.Add(_suivant);
        pied.Children.Add(boutons);

        var contenu = new StackPanel();
        contenu.Children.Add(_titre);
        contenu.Children.Add(_texte);
        contenu.Children.Add(pied);
        _carte.Child = contenu;

        _canvas.Children.Add(_voile);
        _canvas.Children.Add(_cadre);
        _canvas.Children.Add(_carte);
        Children.Add(_canvas);

        _precedent.Click += (_, _) => Aller(_etape - 1);
        _suivant.Click += (_, _) => Aller(_etape + 1);
        _passer.Click += (_, _) => Fermer();
        SizeChanged += (_, _) => { if (IsVisible) Placer(); };
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { Fermer(); e.Handled = true; }
            else if (e.Key is Key.Right or Key.Enter) { Aller(_etape + 1); e.Handled = true; }
            else if (e.Key == Key.Left) { Aller(_etape - 1); e.Handled = true; }
        };
    }

    /// <summary>Lance la visite de l'écran affiché.</summary>
    public void Demarrer(FrameworkElement ecran, string nomEcran)
    {
        _ecran = nomEcran;
        _zones = Visite.Zones(ecran, nomEcran);
        Visibility = Visibility.Visible;
        Aller(0);
        Dispatcher.BeginInvoke(new Action(() => Keyboard.Focus(_suivant)), System.Windows.Threading.DispatcherPriority.Input);
    }

    /// <summary>Nombre d'étapes (présentation comprise), pour les captures.</summary>
    public int Total => _zones.Count + 1;

    /// <summary>Va à une étape (0 : présentation), pour les captures.</summary>
    public void Aller(int etape)
    {
        if (etape < 0)
            return;
        if (etape >= Total)
        {
            Fermer();
            return;
        }
        _etape = etape;
        if (_etape > 0)
        {
            var zone = _zones[_etape - 1];
            zone.Element.BringIntoView();
            _titre.Text = zone.Titre;
            _texte.Text = zone.Texte;
        }
        else
        {
            _titre.Text = "🎓 " + _ecran;
            var presentation = GuideModules.Presentation(_ecran);
            _texte.Text = (presentation is null ? "" : presentation + "\n\n")
                + (_zones.Count == 0
                    ? "Pas d'autre étape pour cet écran : passez la souris sur les boutons pour voir à quoi ils servent."
                    : $"Suivez les {_zones.Count} étapes pour découvrir chaque zone. Astuce : passez la souris sur un bouton pour voir à quoi il sert.");
        }
        _compte.Text = $"{_etape + 1} / {Total}";
        _precedent.IsEnabled = _etape > 0;
        _suivant.Content = _etape == Total - 1 ? "Terminer" : "Suivant ›";
        // Placement après le défilement éventuel (BringIntoView).
        Dispatcher.BeginInvoke(new Action(Placer), System.Windows.Threading.DispatcherPriority.Loaded);
    }

    /// <summary>Va à la zone de ce titre (captures) ; faux si elle n'est pas dans la visite.</summary>
    public bool AllerA(string titre)
    {
        var index = _zones.FindIndex(z => z.Titre == titre);
        if (index < 0)
            return false;
        Aller(index + 1);
        return true;
    }

    /// <summary>Titres des zones de la visite en cours (captures, journal).</summary>
    public IReadOnlyList<string> Titres => _zones.Select(z => z.Titre).ToList();

    public void Fermer() => Visibility = Visibility.Collapsed;

    private void Placer()
    {
        var largeur = ActualWidth;
        var hauteur = ActualHeight;
        if (largeur <= 0 || hauteur <= 0)
            return;
        Rect? zone = null;
        if (_etape > 0)
        {
            var element = _zones[_etape - 1].Element;
            if (element.Visibility == Visibility.Visible && element.ActualWidth > 0)
            {
                try
                {
                    var r = element.TransformToVisual(this).TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
                    r.Inflate(4, 4);
                    r.Intersect(new Rect(0, 0, largeur, hauteur));
                    if (!r.IsEmpty && r.Width > 0 && r.Height > 0)
                        zone = r;
                }
                catch (InvalidOperationException)
                {
                    // Élément sorti de la fenêtre : carte au centre.
                }
            }
        }

        var tout = new RectangleGeometry(new Rect(0, 0, largeur, hauteur));
        _voile.Data = zone is Rect z
            ? new CombinedGeometry(GeometryCombineMode.Exclude, tout, new RectangleGeometry(z, 10, 10))
            : tout;
        _cadre.Visibility = zone is null ? Visibility.Collapsed : Visibility.Visible;
        if (zone is Rect c)
        {
            Canvas.SetLeft(_cadre, c.X);
            Canvas.SetTop(_cadre, c.Y);
            _cadre.Width = c.Width;
            _cadre.Height = c.Height;
        }

        _carte.Measure(new Size(_carte.Width, double.PositiveInfinity));
        var lc = _carte.Width;
        var hc = _carte.DesiredSize.Height;
        double x, y;
        if (zone is Rect zz)
        {
            // Sous la zone si la place le permet, sinon au-dessus, sinon à droite / gauche, sinon dedans.
            if (zz.Bottom + 12 + hc <= hauteur) { x = zz.X; y = zz.Bottom + 12; }
            else if (zz.Y - 12 - hc >= 0) { x = zz.X; y = zz.Y - 12 - hc; }
            else if (zz.Right + 12 + lc <= largeur) { x = zz.Right + 12; y = zz.Y; }
            else if (zz.X - 12 - lc >= 0) { x = zz.X - 12 - lc; y = zz.Y; }
            else { x = zz.X + 16; y = zz.Y + 16; }
        }
        else
        {
            x = (largeur - lc) / 2;
            y = (hauteur - hc) / 2;
        }
        Canvas.SetLeft(_carte, Math.Max(8, Math.Min(x, largeur - lc - 8)));
        Canvas.SetTop(_carte, Math.Max(8, Math.Min(y, hauteur - hc - 8)));
    }
}
