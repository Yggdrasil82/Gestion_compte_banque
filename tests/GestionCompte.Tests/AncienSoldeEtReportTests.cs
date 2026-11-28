using GestionCompte.Core;
using GestionCompte.Core.Calculs;
using GestionCompte.Core.Modeles;
using GestionCompte.Data;
using GestionCompte.Presentation;

namespace GestionCompte.Tests;

/// <summary>2.21 : ancien solde corrigé à la main et report d'une opération dans un mois suivant.</summary>
public sealed class AncienSoldeEtReportTests : IDisposable
{
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), "GestionCompteTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dossier))
            Directory.Delete(_dossier, recursive: true);
    }

    private static (CompteBancaire Compte, MoisBudget Octobre, MoisBudget Novembre, MoisBudget Decembre) TroisMois()
    {
        var compte = new CompteBancaire(DonneesExcel.ConfigurationOctobre2026());
        return (compte, compte.CreerMoisSuivant(), compte.CreerMoisSuivant(), compte.CreerMoisSuivant());
    }

    [Fact]
    public void AncienSoldeCorrige_RemplaceLeCalculEtLesMoisSuivantsEnRepartent()
    {
        var (compte, octobre, novembre, decembre) = TroisMois();
        var calculeNovembre = compte.Calculer(novembre.Periode).AncienSolde;
        var finNovembreAvant = compte.Calculer(novembre.Periode).SoldeFinPrevisionnel;
        var ancienDecembreAvant = compte.Calculer(decembre.Periode).AncienSolde;

        novembre.AncienSoldeCorrige = calculeNovembre - 12.40m;

        var resultat = compte.Calculer(novembre.Periode);
        Assert.Equal(calculeNovembre - 12.40m, resultat.AncienSolde);
        Assert.Equal(calculeNovembre, resultat.AncienSoldeCalcule);
        Assert.True(resultat.AncienSoldeEstCorrige);
        Assert.Equal(finNovembreAvant - 12.40m, resultat.SoldeFinPrevisionnel);
        Assert.Equal(ancienDecembreAvant - 12.40m, compte.Calculer(decembre.Periode).AncienSolde);
        Assert.False(compte.Calculer(octobre.Periode).AncienSoldeEstCorrige);

        var prevision = Previsionnel.Calculer(compte, 12, 0, novembre.Periode).Mois.Single(m => m.Periode == novembre.Periode);
        Assert.Equal(calculeNovembre - 12.40m, prevision.AncienSolde);
    }

    [Fact]
    public void AncienSoldeCorrige_EstEnregistreEtRelu()
    {
        var (compte, _, novembre, _) = TroisMois();
        novembre.AncienSoldeCorrige = 170.65m;
        var depot = new DepotSqlite(Path.Combine(_dossier, "compte.db"));

        depot.Enregistrer(compte);
        var relu = depot.Charger()!;

        Assert.Equal(170.65m, relu.Trouver(novembre.Periode)!.AncienSoldeCorrige);
        Assert.Null(relu.Mois[0].AncienSoldeCorrige);
    }

    [Fact]
    public void VueMois_CorrigerPuisRevenirAuCalcul()
    {
        var (compte, _, novembre, _) = TroisMois();
        var modifications = 0;
        var vue = new MoisViewModel(compte, novembre, () => modifications++);
        var calcule = vue.AncienSolde;

        vue.CorrigerAncienSolde(100m);
        Assert.Equal(100m, vue.AncienSolde);
        Assert.True(vue.AncienSoldeEstCorrige);
        Assert.Equal(calcule, vue.AncienSoldeCalcule);
        Assert.Contains("corrigé", vue.InfoAncienSolde);

        vue.CorrigerAncienSolde(null);
        Assert.Equal(calcule, vue.AncienSolde);
        Assert.False(vue.AncienSoldeEstCorrige);
        Assert.Null(novembre.AncienSoldeCorrige);
        Assert.Equal(2, modifications);
    }

    [Fact]
    public void ReporterOperation_LaDeplaceDansLeMoisChoisiNonPointee()
    {
        var (compte, _, novembre, decembre) = TroisMois();
        var operation = new Operation("Chèque pas encaissé", debit: 80m) { Pointee = true, CategorieOperation = "Agen" };
        novembre.Operations.Add(operation);
        var finNovembre = compte.Calculer(novembre.Periode).SoldeFinPrevisionnel;
        var nbDecembre = decembre.Operations.Count;
        var modifications = 0;
        var vue = new MoisViewModel(compte, novembre, () => modifications++);

        Assert.Equal(new[] { decembre.Periode }, vue.MoisSuivants);
        vue.ReporterOperation(vue.Operations.Elements.Single(o => o.Modele == operation), decembre.Periode);

        Assert.DoesNotContain(operation, novembre.Operations);
        Assert.Same(operation, decembre.Operations[^1]);
        Assert.Equal(nbDecembre + 1, decembre.Operations.Count);
        Assert.False(operation.Pointee);
        Assert.Equal("Agen", operation.CategorieOperation);
        Assert.Equal(80m, operation.Debit);
        Assert.True(modifications > 0);
        Assert.Equal(finNovembre + 80m, compte.Calculer(novembre.Periode).SoldeFinPrevisionnel);
    }

    [Fact]
    public void ReporterOperation_RefuseUnMoisPrecedent()
    {
        var (compte, octobre, novembre, _) = TroisMois();
        var vue = new MoisViewModel(compte, novembre, () => { });

        Assert.Throws<ArgumentException>(() => vue.ReporterOperation(vue.Operations.Elements[0], octobre.Periode));
        Assert.Empty(new MoisViewModel(compte, compte.Mois[^1], () => { }).MoisSuivants);
    }
}
