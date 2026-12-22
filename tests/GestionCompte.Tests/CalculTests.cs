using GestionCompte.Core;

namespace GestionCompte.Tests;

/// <summary>Calculatrice et calculs tapés dans les cases de montant.</summary>
public sealed class CalculTests
{
    [Theory]
    [InlineData("45,90+12", "57.90")]
    [InlineData("1 234,56 + 0,44", "1235.00")]
    [InlineData("3*19,99", "59.97")]
    [InlineData("3×19,99", "59.97")]
    [InlineData("100/4", "25")]
    [InlineData("10÷4", "2.5")]
    [InlineData("2+3*4", "14")]
    [InlineData("(2+3)*4", "20")]
    [InlineData("-5+2", "-3")]
    [InlineData("2*-3", "-6")]
    [InlineData("100+20%", "120")]
    [InlineData("100-20%", "80")]
    [InlineData("200*15%", "30")]
    [InlineData("15%", "0.15")]
    [InlineData("12.5+0.5", "13.0")]
    [InlineData("1.234,50*2", "2469.00")]
    [InlineData("50 €", "50")]
    public void Evaluer_CalculsValides(string texte, string attendu) =>
        Assert.Equal(decimal.Parse(attendu, System.Globalization.CultureInfo.InvariantCulture), Calcul.Evaluer(texte));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("2+")]
    [InlineData("(2+3")]
    [InlineData("2+3)")]
    [InlineData("5/0")]
    [InlineData("5/(2-2)")]
    public void Evaluer_Invalide_Null(string texte) => Assert.Null(Calcul.Evaluer(texte));

    [Fact]
    public void Montants_TryLire_AccepteUnCalcul()
    {
        Assert.True(Montants.TryLire("45,90+12", out var somme));
        Assert.Equal(57.90m, somme);
        Assert.True(Montants.TryLire("10/3", out var tiers));
        Assert.Equal(3.33m, tiers);
        Assert.True(Montants.TryLire("-3", out var negatif));
        Assert.Equal(-3m, negatif);
        Assert.False(Montants.TryLire("12+abc", out _));
    }

    [Theory]
    [InlineData("12,50", false)]
    [InlineData("-3", false)]
    [InlineData("+50", false)]
    [InlineData("45+12", true)]
    [InlineData("-5+2", true)]
    [InlineData("20%", true)]
    public void EstUnCalcul(string texte, bool attendu) => Assert.Equal(attendu, Calcul.EstUnCalcul(texte));
}

public sealed class CalculatriceViewModelTests
{
    [Fact]
    public void Touches_Egal_Historique_Copier()
    {
        string? copie = null;
        var vm = new GestionCompte.Presentation.CalculatriceViewModel { Copier = t => copie = t };
        foreach (var t in new[] { "4", "5", ",", "9", "+", "1", "2" })
            vm.ToucheCommand.Execute(t);
        Assert.Equal("45,9+12", vm.Expression);
        Assert.Equal("= 57,90", vm.Apercu);

        vm.EgalCommand.Execute(null);
        Assert.Equal("57,90", vm.Expression);
        var ligne = Assert.Single(vm.Historique);
        Assert.Equal(("45,9+12", 57.9m), (ligne.Expression, ligne.Resultat));

        vm.ToucheCommand.Execute("/3");
        vm.CopierResultatCommand.Execute(null);
        Assert.Equal("19,30", copie);

        vm.EffacerCommand.Execute(null);
        vm.ToucheCommand.Execute("5/0");
        Assert.False(vm.Valide);
        vm.EgalCommand.Execute(null);
        Assert.Contains("division par zéro", vm.Message);

        vm.ReprendreCommand.Execute(ligne);
        Assert.Equal("45,9+12", vm.Expression);
        Assert.Equal("1/3 → 0,333333", "1/3 → " + GestionCompte.Presentation.CalculatriceViewModel.Formater(1m / 3m));
    }
}
