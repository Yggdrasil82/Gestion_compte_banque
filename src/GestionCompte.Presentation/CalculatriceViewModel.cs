using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionCompte.Core;

namespace GestionCompte.Presentation;

/// <summary>Un calcul de l'historique : « 45,90 + 12 = 57,90 ».</summary>
public sealed record LigneCalcul(string Expression, decimal Resultat)
{
    public string TexteResultat => CalculatriceViewModel.Formater(Resultat);
}

/// <summary>
/// Calculatrice (2.26.0) : fenêtre flottante ouverte par le bouton du haut ou Ctrl+K. Le calcul se tape au clavier ou avec
/// les touches ; le résultat s'affiche pendant la saisie, « = » le garde dans l'historique de la session.
/// </summary>
public sealed partial class CalculatriceViewModel : ObservableObject
{
    public const int TailleHistorique = 20;

    /// <summary>Texte à copier dans le presse-papiers (fourni par l'application Windows).</summary>
    public Action<string>? Copier { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Apercu), nameof(Valide))]
    private string _expression = "";

    public ObservableCollection<LigneCalcul> Historique { get; } = new();

    /// <summary>Résultat du calcul en cours, ou null s'il n'est pas (encore) valide.</summary>
    public decimal? Resultat => Calcul.Evaluer(Expression);

    public bool Valide => Resultat is not null;

    /// <summary>Résultat affiché sous la saisie pendant qu'on tape.</summary>
    public string Apercu => string.IsNullOrWhiteSpace(Expression) ? "0" : Resultat is { } r ? "= " + Formater(r) : "…";

    [ObservableProperty] private string _message = "";

    /// <summary>« 1 234,56 » (jusqu'à 6 décimales si le résultat n'est pas un nombre de centimes).</summary>
    public static string Formater(decimal valeur)
    {
        var arrondi = Math.Round(valeur, 6, MidpointRounding.AwayFromZero);
        return arrondi == Math.Round(arrondi, 2) ? Montants.Formater(arrondi) : arrondi.ToString("#,##0.######", Montants.Francais);
    }

    /// <summary>Touche de la calculatrice : chiffre, virgule, opération, parenthèse ou %.</summary>
    [RelayCommand]
    private void Touche(string? touche)
    {
        if (string.IsNullOrEmpty(touche))
            return;
        Message = "";
        Expression += touche;
    }

    [RelayCommand]
    private void Effacer()
    {
        Expression = "";
        Message = "";
    }

    [RelayCommand]
    private void Retour()
    {
        if (Expression.Length > 0)
            Expression = Expression[..^1];
    }

    /// <summary>« = » : le calcul va dans l'historique et son résultat devient le début du calcul suivant.</summary>
    [RelayCommand]
    private void Egal()
    {
        if (Resultat is not { } resultat)
        {
            Message = string.IsNullOrWhiteSpace(Expression) ? "" : "Calcul incomplet ou division par zéro.";
            return;
        }
        if (Calcul.EstUnCalcul(Expression))
        {
            Historique.Insert(0, new LigneCalcul(Expression.Trim(), resultat));
            while (Historique.Count > TailleHistorique)
                Historique.RemoveAt(Historique.Count - 1);
        }
        Expression = Formater(resultat);
        Message = "";
    }

    /// <summary>Copie le résultat (« 1 234,56 »), prêt à coller dans une case de montant.</summary>
    [RelayCommand]
    private void CopierResultat()
    {
        if (Resultat is not { } resultat)
            return;
        var texte = Montants.Formater(Math.Round(resultat, 2, MidpointRounding.AwayFromZero));
        Copier?.Invoke(texte);
        Message = $"{texte} copié : collez-le dans un montant (Ctrl+V).";
    }

    /// <summary>Reprend un calcul de l'historique.</summary>
    [RelayCommand]
    private void Reprendre(LigneCalcul? ligne)
    {
        if (ligne is null)
            return;
        Expression = ligne.Expression;
        Message = "";
    }
}
