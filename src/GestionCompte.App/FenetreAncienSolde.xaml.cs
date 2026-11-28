using System.Windows;
using GestionCompte.Core;
using GestionCompte.Presentation;

namespace GestionCompte.App;

/// <summary>Correction à la main de l'ancien solde d'un mois (décalage avec la banque), ou retour au calcul automatique.</summary>
public partial class FenetreAncienSolde : Window
{
    /// <param name="mois">Mois concerné, pour le message (ex. « novembre 2026 »).</param>
    /// <param name="actuel">Ancien solde affiché (corrigé ou calculé).</param>
    /// <param name="calcule">Ancien solde calculé à partir du mois précédent.</param>
    /// <param name="corrige">Vrai si l'ancien solde est déjà corrigé à la main.</param>
    public FenetreAncienSolde(string mois, decimal actuel, decimal calcule, bool corrige)
    {
        InitializeComponent();
        Message.Text = $"Ancien solde de {mois}, tel qu'il apparaît à la banque. "
                       + $"Le solde calculé (fin du mois précédent) est de {Montants.Formater(calcule)} €.";
        Saisie.Text = Montants.Formater(actuel);
        BoutonAuto.Visibility = corrige ? Visibility.Visible : Visibility.Collapsed;
        Loaded += (_, _) =>
        {
            Saisie.Focus();
            Saisie.SelectAll();
        };
    }

    /// <summary>Ouvre la fenêtre pour le mois affiché par <paramref name="source"/> et applique le choix.</summary>
    public static void Ouvrir(FrameworkElement source)
    {
        if (source.DataContext is not MoisViewModel mois)
            return;
        var fenetre = new FenetreAncienSolde(mois.Periode.Libelle, mois.AncienSolde, mois.AncienSoldeCalcule, mois.AncienSoldeEstCorrige)
        {
            Owner = GetWindow(source),
        };
        if (fenetre.ShowDialog() == true)
            mois.CorrigerAncienSolde(fenetre.Montant);
    }

    /// <summary>Montant saisi ; null pour revenir au calcul automatique.</summary>
    public decimal? Montant { get; private set; }

    private void Valider(object sender, RoutedEventArgs e)
    {
        var texte = Saisie.Text.Replace('−', '-').Replace("€", "").Trim();
        if (!Montants.TryLire(texte, out var montant))
        {
            Erreur.Visibility = Visibility.Visible;
            Saisie.Focus();
            Saisie.SelectAll();
            return;
        }
        Montant = montant;
        DialogResult = true;
    }

    private void RevenirAuCalcul(object sender, RoutedEventArgs e)
    {
        Montant = null;
        DialogResult = true;
    }
}
