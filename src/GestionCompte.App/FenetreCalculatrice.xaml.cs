using System.Windows;
using System.Windows.Input;
using GestionCompte.Presentation;

namespace GestionCompte.App;

/// <summary>Calculatrice flottante (2.26.0) : reste au-dessus de l'application pendant qu'on travaille.</summary>
public partial class FenetreCalculatrice : Window
{
    public FenetreCalculatrice(CalculatriceViewModel calculatrice)
    {
        InitializeComponent();
        calculatrice.Copier ??= texte => Clipboard.SetText(texte);
        DataContext = calculatrice;
        Activated += (_, _) => FocaliserSaisie();
    }

    /// <summary>Curseur à la fin du calcul, prêt pour la saisie au clavier.</summary>
    public void FocaliserSaisie()
    {
        Saisie.Focus();
        Saisie.CaretIndex = Saisie.Text.Length;
    }

    private void Saisie_KeyDown(object sender, KeyEventArgs e)
    {
        if (DataContext is not CalculatriceViewModel vm)
            return;
        if (e.Key == Key.Enter)
        {
            vm.EgalCommand.Execute(null);
            Saisie.CaretIndex = Saisie.Text.Length;
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (vm.Expression.Length == 0)
                Hide();
            else
                vm.EffacerCommand.Execute(null);
            e.Handled = true;
        }
    }

    /// <summary>Fermer la fenêtre la cache seulement : le calcul et l'historique restent pour la prochaine ouverture.</summary>
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        if (Owner is { IsVisible: true })
        {
            e.Cancel = true;
            Hide();
        }
        base.OnClosing(e);
    }
}
