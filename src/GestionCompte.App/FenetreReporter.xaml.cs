using System.Windows;
using GestionCompte.Core.Modeles;
using GestionCompte.Presentation;

namespace GestionCompte.App;

/// <summary>Choix du mois suivant vers lequel reporter une opération pas encore passée (depuis la 2.21).</summary>
public partial class FenetreReporter : Window
{
    public FenetreReporter(string libelle, string moisActuel, IReadOnlyList<PeriodeMois> moisSuivants)
    {
        InitializeComponent();
        Message.Text = $"Reporter « {libelle} » de {moisActuel} vers :";
        ListeMois.ItemsSource = moisSuivants;
        ListeMois.SelectedIndex = 0;
    }

    public PeriodeMois? Choix => ListeMois.SelectedItem as PeriodeMois?;

    private void Valider(object sender, RoutedEventArgs e) => DialogResult = Choix is not null;

    /// <summary>Reporte l'opération sélectionnée du mois affiché par <paramref name="source"/>, après choix du mois.</summary>
    public static void Ouvrir(FrameworkElement source)
    {
        if (source.DataContext is not MoisViewModel mois)
            return;
        if (mois.Operations.Selection is not { } operation)
        {
            new Dialogues().Information("Reporter une opération", "Sélectionnez d'abord l'opération à reporter.");
            return;
        }
        var suivants = mois.MoisSuivants;
        if (suivants.Count == 0)
        {
            new Dialogues().Information("Reporter une opération",
                $"Aucun mois après {mois.Periode.Libelle} n'est encore créé. Créez d'abord le mois suivant, puis reportez l'opération.");
            return;
        }
        var fenetre = new FenetreReporter(operation.Modele.Libelle, mois.Periode.Libelle, suivants) { Owner = GetWindow(source) };
        if (fenetre.ShowDialog() == true && fenetre.Choix is { } cible)
            mois.ReporterOperation(operation, cible);
    }
}
