using GestionCompte.Core;
using GestionCompte.Core.Calculs;
using GestionCompte.Core.Modeles;
using GestionCompte.Data;

namespace GestionCompte.Tests;

public class VerificationSoldeTests
{
    private static readonly DateOnly FinNovembre = new(2026, 11, 30);

    /// <summary>Compte sans modèle (aucune charge générée) : octobre et novembre, solde de départ 1 000 €.</summary>
    private static (CompteBancaire Compte, MoisBudget Octobre, MoisBudget Novembre) Compte()
    {
        var compte = new CompteBancaire(new ConfigurationBudget { PremierMois = new PeriodeMois(2026, 10), SoldeInitial = 1000m });
        var octobre = compte.CreerMoisSuivant();
        var novembre = compte.CreerMoisSuivant();
        octobre.Operations.Add(new Operation("Loyer", debit: 600m) { Pointee = true });
        novembre.Operations.Add(new Operation("Salaire", credit: 2000m) { Pointee = true });
        novembre.Operations.Add(new Operation("Courses", debit: 150m) { Pointee = true });
        return (compte, octobre, novembre);
    }

    [Fact]
    public void Concorde_sans_cause()
    {
        var (compte, _, _) = Compte();
        var r = VerificateurSolde.Verifier(compte, 2250m, FinNovembre);
        Assert.Equal(2250m, r.SoldeAppli);
        Assert.True(r.Concorde);
        Assert.Empty(r.Causes);
    }

    [Fact]
    public void Trouve_une_operation_non_pointee_du_montant_de_l_ecart()
    {
        var (compte, _, novembre) = Compte();
        novembre.Operations.Add(new Operation("Électricité", debit: 87.40m));
        var r = VerificateurSolde.Verifier(compte, 2162.60m, FinNovembre);
        Assert.Equal(-87.40m, r.Ecart);
        var cause = r.Causes[0];
        Assert.Equal(GenreCause.NonPointee, cause.Genre);
        Assert.True(cause.Explique);
        Assert.Contains("Électricité", cause.Titre);
    }

    [Fact]
    public void Trouve_un_doublon()
    {
        var (compte, _, novembre) = Compte();
        novembre.Operations.Add(new Operation("Courses", debit: 150m) { Pointee = true });
        var r = VerificateurSolde.Verifier(compte, 2250m, FinNovembre);
        Assert.Equal(150m, r.Ecart);
        Assert.Contains(r.Causes, c => c.Genre == GenreCause.Doublon && c.Explique);
    }

    [Fact]
    public void Trouve_un_montant_change_apres_import()
    {
        var (compte, _, novembre) = Compte();
        novembre.Operations.Add(new Operation("Carburant", debit: 49.50m)
        {
            Pointee = true,
            Trace = new TraceImport(DateTime.Now, new DateOnly(2026, 11, 12), "CB TOTAL", -45.90m),
        });
        var r = VerificateurSolde.Verifier(compte, 2204.10m, FinNovembre);
        Assert.Equal(3.60m, r.Ecart);
        Assert.Contains(r.Causes, c => c.Genre == GenreCause.MontantDifferent && c.Explique);
    }

    [Fact]
    public void Trouve_un_sens_inverse_et_une_combinaison()
    {
        var (compte, octobre, novembre) = Compte();
        novembre.Operations.Add(new Operation("Remboursement", debit: 20m) { Pointee = true });
        var inverse = VerificateurSolde.Verifier(compte, 2270m, FinNovembre);
        Assert.Contains(inverse.Causes, c => c.Genre == GenreCause.SensInverse && c.Explique);

        var (compte2, octobre2, novembre2) = Compte();
        octobre2.Operations.Add(new Operation("Assurance", debit: 30m));
        novembre2.Operations.Add(new Operation("Téléphone", debit: 19.99m));
        novembre2.Operations.Add(new Operation("Divers", debit: 5m));
        var combinaison = VerificateurSolde.Verifier(compte2, 2200.01m, FinNovembre);
        Assert.Contains(combinaison.Causes, c => c.Genre == GenreCause.Combinaison && c.Detail.Contains("Assurance") && c.Detail.Contains("Téléphone"));
    }

    [Fact]
    public void Ligne_importee_comptee_selon_sa_date_sur_le_releve()
    {
        var (compte, _, novembre) = Compte();
        novembre.Operations.Add(new Operation("Restaurant", debit: 40m)
        {
            Pointee = true,
            Trace = new TraceImport(DateTime.Now, new DateOnly(2026, 11, 29), "CB RESTO", -40m),
        });
        var r = VerificateurSolde.Verifier(compte, 2250m, new DateOnly(2026, 11, 28));
        Assert.True(r.Concorde);
        Assert.Equal(1, r.PointeesApres);
    }

    [Fact]
    public void Inversion_de_chiffres_signalee()
    {
        var (compte, _, _) = Compte();
        var r = VerificateurSolde.Verifier(compte, 2250m - 3.60m, FinNovembre);
        Assert.Contains(r.Causes, c => c.Genre == GenreCause.InversionChiffres);
    }

    [Fact]
    public void Historique_enregistre_avec_le_compte()
    {
        var dossier = Path.Combine(Path.GetTempPath(), "GestionCompteTests", Guid.NewGuid().ToString("N"));
        try
        {
            var depot = new DepotSqlite(Path.Combine(dossier, "compte.db"));
            var (compte, _, _) = Compte();
            compte.VerificationsSolde.Add(new VerificationSolde(new DateTime(2026, 12, 7, 22, 0, 0), FinNovembre, 2240m, 2250m, "OFX"));
            depot.Enregistrer(compte);
            var relu = depot.Charger()!;
            var v = Assert.Single(relu.VerificationsSolde);
            Assert.Equal(-10m, v.Ecart);
            Assert.Equal("OFX", v.Origine);
        }
        finally
        {
            if (Directory.Exists(dossier))
                Directory.Delete(dossier, true);
        }
    }
}

public class VerificationSoldeViewModelTests
{
    [Fact]
    public void Verifier_affiche_les_causes_et_garde_l_historique()
    {
        var compte = new CompteBancaire(new ConfigurationBudget { PremierMois = new PeriodeMois(2026, 11), SoldeInitial = 500m });
        var novembre = compte.CreerMoisSuivant();
        novembre.Operations.Add(new Operation("Électricité", debit: 87.40m));
        var enregistrements = 0;
        PeriodeMois? vu = null;
        var vm = new Presentation.VerificationSoldeViewModel(compte, () => enregistrements++, p => vu = p, new DateOnly(2026, 11, 30));

        vm.SoldeSaisi = "412,60";
        vm.VerifierCommand.Execute(null);

        Assert.True(vm.Differe);
        Assert.Equal("-87,40 €", vm.TexteEcart);
        var cause = Assert.Single(vm.Causes);
        cause.Aller.Execute(null);
        Assert.Equal(new PeriodeMois(2026, 11), vu);
        Assert.Equal(1, enregistrements);
        Assert.Single(vm.Historique);
        Assert.Equal("Saisi", compte.VerificationsSolde[0].Origine);

        vm.SoldeSaisi = "abc";
        vm.VerifierCommand.Execute(null);
        Assert.NotEmpty(vm.Erreur);
    }
}
