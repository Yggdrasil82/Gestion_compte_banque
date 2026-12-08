using GestionCompte.Presentation;

namespace GestionCompte.Tests;

public class GuideModulesTests
{
    private static readonly int[] Onglets = Enumerable.Range(0, 19).ToArray();

    [Fact]
    public void ChaqueEcranAUnePresentation()
    {
        foreach (var onglet in Onglets)
            Assert.NotNull(GuideModules.Presentation(MainViewModel.NomOnglet(onglet)));
    }

    [Fact]
    public void LeChapitreDuManuelExistePourChaqueEcran()
    {
        var titres = Manuel.Charger().Select(c => c.Titre.Trim()).ToList();
        foreach (var onglet in Onglets)
        {
            var numero = MainViewModel.ChapitreManuel(onglet);
            if (onglet == MainViewModel.OngletManuel)
            {
                Assert.Equal(0, numero);
                continue;
            }
            Assert.True(numero > 0, MainViewModel.NomOnglet(onglet));
            Assert.Contains(titres, t => t.StartsWith(numero + ".", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void LesChapitresCorrespondentAuxEcrans()
    {
        var titres = Manuel.Charger().Select(c => c.Titre.Trim()).ToList();
        string Titre(int onglet) => titres.First(t => t.StartsWith(MainViewModel.ChapitreManuel(onglet) + ".", StringComparison.Ordinal));
        Assert.Contains("Mois", Titre(MainViewModel.OngletMois));
        Assert.Contains("Bourse", Titre(MainViewModel.OngletBourse));
        Assert.Contains("Impôts", Titre(MainViewModel.OngletImpots));
        Assert.Contains("Configuration", Titre(MainViewModel.OngletConfiguration));
        Assert.Contains("Remontées", Titre(MainViewModel.OngletRemontees));
        Assert.Contains("relevé", Titre(MainViewModel.OngletVerification));
    }

    [Fact]
    public void UnTitrePropreAUnEcranPasseAvantLeTitreCommun()
    {
        Assert.Contains("réservé", GuideModules.Texte("Mois", "Enveloppes"));
        Assert.Contains("catégorie", GuideModules.Texte("Configuration", "Enveloppes"));
        Assert.Contains("Pointé", GuideModules.Texte("Mois", "Opérations "));
        Assert.Null(GuideModules.Texte("Mois", "Carte inconnue"));
    }
}
