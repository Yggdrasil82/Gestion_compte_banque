using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using GestionCompte.Presentation;
using Microsoft.Win32;

namespace GestionCompte.App;

/// <summary>Remontées : capture de la fenêtre, presse-papiers, image choisie, zones noircies et JPEG réduit.</summary>
public sealed partial class Dialogues
{
    private const int CaptureMaxOctets = 220_000;

    public byte[]? CapturerFenetre()
    {
        if (Fenetre?.Content is not FrameworkElement contenu || contenu.ActualWidth < 1 || contenu.ActualHeight < 1)
            return null;
        try
        {
            var dpi = VisualTreeHelper.GetDpi(contenu);
            var rendu = new RenderTargetBitmap((int)(contenu.ActualWidth * dpi.DpiScaleX), (int)(contenu.ActualHeight * dpi.DpiScaleY),
                dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            rendu.Render(contenu);
            return Png(rendu);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or OutOfMemoryException)
        {
            return null;
        }
    }

    public byte[]? ImagePressePapiers()
    {
        try
        {
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } image)
                return Png(image);
            if (Clipboard.ContainsFileDropList())
                foreach (var chemin in Clipboard.GetFileDropList())
                    if (chemin is not null && EstImage(chemin))
                        return File.ReadAllBytes(chemin);
        }
        catch (Exception e) when (e is System.Runtime.InteropServices.COMException or IOException or NotSupportedException)
        {
            // Presse-papiers occupé ou image illisible.
        }
        return null;
    }

    private static bool EstImage(string chemin) =>
        Path.GetExtension(chemin).ToLowerInvariant() is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif";

    public string? ChoisirImage()
    {
        var dialogue = new OpenFileDialog
        {
            Title = "Joindre une image",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Tous les fichiers (*.*)|*.*",
            CheckFileExists = true,
        };
        return dialogue.ShowDialog(Fenetre) == true ? dialogue.FileName : null;
    }

    public byte[] PreparerCapture(byte[] image, IReadOnlyList<ZoneMasquee> zones) => Preparer(image, zones);

    /// <summary>Zones peintes en noir, puis JPEG : côté 1 600 px au plus, qualité baissée jusqu'à 220 Ko.</summary>
    public static byte[] Preparer(byte[] image, IReadOnlyList<ZoneMasquee> zones)
    {
        var source = Decoder(image);
        var largeur = source.PixelWidth;
        var hauteur = source.PixelHeight;
        var dessin = new DrawingVisual();
        using (var contexte = dessin.RenderOpen())
        {
            contexte.DrawImage(source, new Rect(0, 0, largeur, hauteur));
            foreach (var z in zones)
                contexte.DrawRectangle(Brushes.Black, null, new Rect(z.X * largeur, z.Y * hauteur, z.Largeur * largeur, z.Hauteur * hauteur));
        }
        var rendu = new RenderTargetBitmap(largeur, hauteur, 96, 96, PixelFormats.Pbgra32);
        rendu.Render(dessin);
        rendu.Freeze();

        var cote = 1600.0;
        var qualite = 80;
        var octets = Array.Empty<byte>();
        for (var essai = 0; essai < 8; essai++)
        {
            var echelle = Math.Min(1.0, cote / Math.Max(largeur, hauteur));
            BitmapSource reduite = echelle < 1.0 ? new TransformedBitmap(rendu, new ScaleTransform(echelle, echelle)) : rendu;
            var encodeur = new JpegBitmapEncoder { QualityLevel = qualite };
            encodeur.Frames.Add(BitmapFrame.Create(reduite));
            using var flux = new MemoryStream();
            encodeur.Save(flux);
            octets = flux.ToArray();
            if (octets.Length <= CaptureMaxOctets)
                break;
            if (qualite > 55)
                qualite -= 10;
            else
                cote *= 0.8;
        }
        return octets;
    }

    public static BitmapSource Decoder(byte[] image)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = new MemoryStream(image);
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] Png(BitmapSource image)
    {
        var encodeur = new PngBitmapEncoder();
        encodeur.Frames.Add(BitmapFrame.Create(image));
        using var flux = new MemoryStream();
        encodeur.Save(flux);
        return flux.ToArray();
    }
}
