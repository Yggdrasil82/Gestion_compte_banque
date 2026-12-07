using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionCompte.Core;
using GestionCompte.Core.Calculs;
using GestionCompte.Core.Modeles;

namespace GestionCompte.Presentation;

/// <summary>Une cause probable affichée, avec le bouton pour aller au mois concerné.</summary>
public sealed record CauseEcartVm(CauseEcart Cause, Action<PeriodeMois> AllerAuMois)
{
    public string Titre => Cause.Titre;
    public string Detail => Cause.Detail;
    public bool Explique => Cause.Explique;
    public string Etiquette => Cause.Explique ? "Explique l'écart" : "À vérifier";
    public bool AUnMois => Cause.Mois is not null;
    public string TexteMois => Cause.Mois is { } m ? $"Voir {m.Libelle}" : "";
    public IRelayCommand Aller => new RelayCommand(() => { if (Cause.Mois is { } m) AllerAuMois(m); });
}

/// <summary>Une ligne de l'historique des vérifications.</summary>
public sealed record LigneHistoriqueSolde(VerificationSolde Verification)
{
    public string Le => Verification.Le.ToString("dd/MM/yyyy HH:mm", Montants.Francais);
    public string DateSolde => Verification.DateSolde.ToString("dd/MM/yyyy", Montants.Francais);
    public string Banque => Montants.Formater(Verification.SoldeBanque) + " €";
    public string Appli => Montants.Formater(Verification.SoldeAppli) + " €";
    public string Ecart => Verification.Ecart == 0 ? "✓ 0,00 €" : Montants.Formater(Verification.Ecart) + " €";
    public bool Concorde => Verification.Ecart == 0;
    public string Origine => Verification.Origine == "OFX" ? "Relevé OFX" : "Saisi";
}

/// <summary>
/// Écran « Vérifier le solde » : solde de l'extrait de compte comparé au solde pointé de l'application,
/// causes probables d'un écart et historique des vérifications.
/// </summary>
public sealed partial class VerificationSoldeViewModel : ObservableObject
{
    /// <summary>Vérifications gardées dans l'historique.</summary>
    public const int HistoriqueMax = 50;

    private readonly CompteBancaire _compte;
    private readonly Action _enregistrer;
    private readonly Action<PeriodeMois> _allerAuMois;
    private readonly Func<DateTime> _maintenant;

    public VerificationSoldeViewModel(CompteBancaire compte, Action enregistrer, Action<PeriodeMois> allerAuMois, DateOnly dateParDefaut,
        Func<DateTime>? maintenant = null)
    {
        _compte = compte;
        _enregistrer = enregistrer;
        _allerAuMois = allerAuMois;
        _maintenant = maintenant ?? (() => DateTime.Now);
        _dateSolde = dateParDefaut.ToDateTime(TimeOnly.MinValue);
        MajHistorique();
    }

    /// <summary>Solde de l'extrait de compte, tel que saisi.</summary>
    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(VerifierCommand))] private string _soldeSaisi = "";

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(VerifierCommand))] private DateTime? _dateSolde;

    [ObservableProperty] private string _erreur = "";

    /// <summary>Résultat de la dernière vérification, ou null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AResultat), nameof(TexteBanque), nameof(TexteAppli), nameof(TexteEcart), nameof(Concorde),
        nameof(Differe), nameof(TexteResultat), nameof(TexteCausesAbsentes))]
    private ResultatVerification? _resultat;

    public ObservableCollection<CauseEcartVm> Causes { get; } = new();

    public ObservableCollection<LigneHistoriqueSolde> Historique { get; } = new();

    public bool AHistorique => Historique.Count > 0;

    public bool AResultat => Resultat is not null;
    public bool Concorde => Resultat is { Concorde: true };
    public bool Differe => Resultat is { Concorde: false };
    public string TexteBanque => Resultat is null ? "" : Montants.Formater(Resultat.SoldeBanque) + " €";
    public string TexteAppli => Resultat is null ? "" : Montants.Formater(Resultat.SoldeAppli) + " €";
    public string TexteEcart => Resultat is null ? "" : (Resultat.Ecart > 0 ? "+" : "") + Montants.Formater(Resultat.Ecart) + " €";

    public string TexteResultat => Resultat switch
    {
        null => "",
        { Concorde: true } => $"✓ Le solde pointé correspond à l'extrait du {Resultat.DateSolde:dd/MM/yyyy}.",
        { Ecart: > 0 } => $"La banque a {Montants.Formater(Resultat.Ecart)} € de plus que l'application au {Resultat.DateSolde:dd/MM/yyyy}.",
        _ => $"La banque a {Montants.Formater(-Resultat.Ecart)} € de moins que l'application au {Resultat.DateSolde:dd/MM/yyyy}.",
    };

    public string TexteCausesAbsentes => Differe && Causes.Count == 0
        ? "Aucune cause évidente trouvée. Comparez les opérations pointées de l'extrait ligne par ligne, en commençant par le mois où l'écart est apparu (voir l'historique)."
        : "";

    /// <summary>Vérifie avec le solde d'un relevé OFX qui vient d'être importé (enregistré dans l'historique).</summary>
    public ResultatVerification VerifierReleve(decimal soldeBanque, DateOnly date)
    {
        SoldeSaisi = Montants.Formater(soldeBanque);
        DateSolde = date.ToDateTime(TimeOnly.MinValue);
        return Lancer(soldeBanque, date, "OFX");
    }

    private bool PeutVerifier() => DateSolde is not null && !string.IsNullOrWhiteSpace(SoldeSaisi);

    [RelayCommand(CanExecute = nameof(PeutVerifier))]
    private void Verifier()
    {
        if (!Montants.TryLire(SoldeSaisi, out var solde))
        {
            Erreur = "Montant illisible : tapez le solde de l'extrait, par exemple 1 234,56 ou -45,20.";
            return;
        }
        Lancer(solde, DateOnly.FromDateTime(DateSolde!.Value), "Saisi");
    }

    private ResultatVerification Lancer(decimal solde, DateOnly date, string origine)
    {
        Erreur = "";
        var resultat = VerificateurSolde.Verifier(_compte, solde, date);
        Causes.Clear();
        foreach (var cause in resultat.Causes)
            Causes.Add(new CauseEcartVm(cause, _allerAuMois));
        Resultat = resultat;

        _compte.VerificationsSolde.Add(new VerificationSolde(_maintenant(), date, solde, resultat.SoldeAppli, origine));
        if (_compte.VerificationsSolde.Count > HistoriqueMax)
            _compte.VerificationsSolde.RemoveRange(0, _compte.VerificationsSolde.Count - HistoriqueMax);
        _enregistrer();
        MajHistorique();
        return resultat;
    }

    private void MajHistorique()
    {
        Historique.Clear();
        foreach (var v in _compte.VerificationsSolde.AsEnumerable().Reverse())
            Historique.Add(new LigneHistoriqueSolde(v));
        OnPropertyChanged(nameof(AHistorique));
    }
}
