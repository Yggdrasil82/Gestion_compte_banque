using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using GestionCompte.Presentation;

namespace GestionCompte.App.Vues;

/// <summary>Remontées : rectangles noircis tracés à la souris sur la capture (clic droit pour en retirer un), Ctrl+V.</summary>
public partial class VueRemontees : UserControl
{
    private Point? _debut;
    private Rectangle? _enCours;
    private RemonteesViewModel? _vm;

    public VueRemontees()
    {
        InitializeComponent();
        DataContextChanged += (_, _) => Brancher(DataContext as RemonteesViewModel);
        CanvasZones.SizeChanged += (_, _) => Redessiner();
        PreviewKeyDown += Touche;
    }

    private void Brancher(RemonteesViewModel? vm)
    {
        if (_vm is not null)
            _vm.Zones.CollectionChanged -= ZonesChangees;
        _vm = vm;
        if (_vm is not null)
            _vm.Zones.CollectionChanged += ZonesChangees;
        Redessiner();
    }

    private void ZonesChangees(object? sender, NotifyCollectionChangedEventArgs e) => Redessiner();

    /// <summary>Ctrl+V hors d'une zone de texte : image du presse-papiers.</summary>
    private void Touche(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && e.OriginalSource is not TextBox
            && _vm?.CollerCaptureCommand.CanExecute(null) == true)
        {
            _vm.CollerCaptureCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Redessiner()
    {
        CanvasZones.Children.Clear();
        if (_vm is null || CanvasZones.ActualWidth < 1 || CanvasZones.ActualHeight < 1)
            return;
        foreach (var zone in _vm.Zones)
        {
            var rectangle = new Rectangle
            {
                Fill = Brushes.Black,
                Width = zone.Largeur * CanvasZones.ActualWidth,
                Height = zone.Hauteur * CanvasZones.ActualHeight,
                Tag = zone,
                Cursor = Cursors.Hand,
                ToolTip = "Clic droit pour retirer cette zone",
            };
            rectangle.MouseRightButtonUp += (_, e) =>
            {
                _vm?.Zones.Remove(zone);
                e.Handled = true;
            };
            Canvas.SetLeft(rectangle, zone.X * CanvasZones.ActualWidth);
            Canvas.SetTop(rectangle, zone.Y * CanvasZones.ActualHeight);
            CanvasZones.Children.Add(rectangle);
        }
    }

    private void Zones_Debut(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Rectangle)
            return;
        _debut = e.GetPosition(CanvasZones);
        _enCours = new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0)), Stroke = Brushes.Black, StrokeThickness = 1 };
        Canvas.SetLeft(_enCours, _debut.Value.X);
        Canvas.SetTop(_enCours, _debut.Value.Y);
        CanvasZones.Children.Add(_enCours);
        CanvasZones.CaptureMouse();
        e.Handled = true;
    }

    private void Zones_Deplacement(object sender, MouseEventArgs e)
    {
        if (_debut is not { } debut || _enCours is null)
            return;
        var p = Borner(e.GetPosition(CanvasZones));
        Canvas.SetLeft(_enCours, Math.Min(p.X, debut.X));
        Canvas.SetTop(_enCours, Math.Min(p.Y, debut.Y));
        _enCours.Width = Math.Abs(p.X - debut.X);
        _enCours.Height = Math.Abs(p.Y - debut.Y);
    }

    private void Zones_Fin(object sender, MouseButtonEventArgs e)
    {
        if (_debut is not { } debut)
            return;
        CanvasZones.ReleaseMouseCapture();
        var p = Borner(e.GetPosition(CanvasZones));
        _debut = null;
        _enCours = null;
        double l = CanvasZones.ActualWidth, h = CanvasZones.ActualHeight;
        var largeur = Math.Abs(p.X - debut.X);
        var hauteur = Math.Abs(p.Y - debut.Y);
        if (_vm is not null && largeur >= 4 && hauteur >= 4 && l > 0 && h > 0)
            _vm.Zones.Add(new ZoneMasquee(Math.Min(p.X, debut.X) / l, Math.Min(p.Y, debut.Y) / h, largeur / l, hauteur / h));
        else
            Redessiner();
    }

    private Point Borner(Point p) =>
        new(Math.Clamp(p.X, 0, CanvasZones.ActualWidth), Math.Clamp(p.Y, 0, CanvasZones.ActualHeight));

    /// <summary>Capture d'une remontée en grand (fichier temporaire ouvert avec la visionneuse de Windows).</summary>
    private void Capture_Ouvrir(object sender, MouseButtonEventArgs e)
    {
        if (_vm?.CaptureSelection is not { } image || _vm.Selection is not { } r)
            return;
        try
        {
            var chemin = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"remontee-{r.Numero}.jpg");
            File.WriteAllBytes(chemin, image);
            new Dialogues().OuvrirFichier(chemin);
        }
        catch (IOException)
        {
            // Fichier occupé : tant pis.
        }
    }
}

/// <summary>Octets d'une image (PNG, JPEG) → image affichable ; null si illisible.</summary>
public sealed class ImageOctetsConvertisseur : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not byte[] { Length: > 0 } octets)
            return null;
        try
        {
            return Dialogues.Decoder(octets);
        }
        catch (Exception e) when (e is NotSupportedException or IOException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => Binding.DoNothing;
}
