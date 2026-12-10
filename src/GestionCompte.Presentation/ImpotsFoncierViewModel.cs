using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GestionCompte.Core;
using GestionCompte.Core.Calculs;
using GestionCompte.Core.Impots;
using GestionCompte.Core.Modeles;

namespace GestionCompte.Presentation;

/// <summary>
/// Sous-partie « Revenus fonciers (2044) » du module Impôts : logements loués vides, charges et travaux déductibles,
/// comparaison du micro-foncier et du régime réel.
/// </summary>
public sealed partial class ImpotsViewModel
{
    public const string AucunPret = "(aucun prêt, saisie à la main)";

    public static readonly IReadOnlyList<string> NomsRegimes = new[] { "Micro-foncier (30 % retirés des loyers)", "Régime réel (déclaration 2044)" };

    /// <summary>Intérêts et assurance de l'année de chaque prêt du module « Prêts » (« Compte › Prêt »).</summary>
    private Dictionary<string, decimal> _interetsPrets = new();

    public ObservableCollection<LogementViewModel> Logements { get; } = new();

    public IReadOnlyList<string> Regimes => NomsRegimes;

    /// <summary>Prêts proposés pour reprendre les intérêts de l'année.</summary>
    public IReadOnlyList<string> NomsPrets { get; private set; } = new[] { AucunPret };

    public bool AvecLogements => Logements.Count > 0;

    public int Regime
    {
        get => Foyer.RegimeReelFoncier ? 1 : 0;
        set => Modifier(() => Foyer.RegimeReelFoncier = value == 1);
    }

    public decimal DeficitsAnterieurs
    {
        get => Foyer.DeficitsFonciersAnterieurs;
        set => Modifier(() => Foyer.DeficitsFonciersAnterieurs = Math.Max(0, value));
    }

    [ObservableProperty] private ResultatFoncier? _foncier;

    [ObservableProperty] private EstimationImpot? _estimationMicro;

    [ObservableProperty] private EstimationImpot? _estimationReel;

    /// <summary>Le micro-foncier n'est possible que sous le plafond des loyers (15 000 €).</summary>
    public bool MicroPossible => Foncier is null || Foncier.Loyers <= _fichier.Parametres.PlafondMicroFoncier;

    /// <summary>Loyers « location vide » des revenus (comptes et revenus ajoutés à la main), repris par les logements sans loyers saisis.</summary>
    public decimal LoyersDesComptes =>
        Lignes.Where(l => l.Type == TypeRevenuFiscal.LoyerNu).Sum(l => l.MontantRetenu)
        + RevenusManuels.Where(r => r.Type == TypeRevenuFiscal.LoyerNu).Sum(r => r.Montant);

    public string TexteMicro => EstimationMicro is null ? "" : MicroPossible
        ? $"{Montants.Formater(EstimationMicro.Total)} €"
        : "impossible";

    public string TexteReel => EstimationReel is null ? "" : $"{Montants.Formater(EstimationReel.Total)} €";

    /// <summary>Conclusion du comparatif.</summary>
    public string TexteComparatif
    {
        get
        {
            if (EstimationMicro is null || EstimationReel is null || Foncier is null)
                return "";
            if (!MicroPossible)
                return $"Loyers au-dessus de {Montants.Formater(_fichier.Parametres.PlafondMicroFoncier)} € : le régime réel est obligatoire.";
            var ecart = EstimationMicro.Total - EstimationReel.Total;
            if (Math.Abs(ecart) < 1)
                return "Les deux régimes reviennent au même cette année.";
            var conseil = ecart > 0
                ? $"Le régime réel est le plus avantageux : environ {Montants.Formater(ecart)} € de moins sur l'année (impôt et prélèvements sociaux)."
                : $"Le micro-foncier est le plus avantageux : environ {Montants.Formater(-ecart)} € de moins sur l'année (impôt et prélèvements sociaux).";
            return conseil + " L'option pour le réel engage pour 3 ans (tacitement renouvelée ensuite).";
        }
    }

    public bool ReelConseille => EstimationMicro is not null && EstimationReel is not null && (!MicroPossible || EstimationReel.Total < EstimationMicro.Total);

    /// <summary>Le régime choisi n'est pas le plus avantageux (ou le micro est choisi alors que le réel est obligatoire).</summary>
    public bool RegimeAChanger => AvecLogements && EstimationMicro is not null && EstimationReel is not null &&
        (Foyer.RegimeReelFoncier ? MicroPossible && EstimationMicro.Total + 1 < EstimationReel.Total : !MicroPossible || EstimationReel.Total + 1 < EstimationMicro.Total);

    /// <summary>Lignes du calcul de la déclaration 2044.</summary>
    public IReadOnlyList<LigneDetailImpot> DetailFoncier
    {
        get
        {
            var f = Foncier;
            if (f is null)
                return Array.Empty<LigneDetailImpot>();
            var lignes = new List<LigneDetailImpot>();
            void Ajouter(string libelle, decimal montant, bool important = false) => lignes.Add(new LigneDetailImpot(libelle, montant, important));
            Ajouter("Loyers perçus (ligne 215)", f.Loyers, true);
            Ajouter($"Frais de gestion : forfait de {Montants.Formater(_fichier.Parametres.FraisGestionFoncier)} € par logement (ligne 222)", -f.FraisGestion);
            if (f.Assurance > 0)
                Ajouter("Assurances (ligne 223)", -f.Assurance);
            if (f.Travaux > 0)
                Ajouter("Travaux de réparation et d'entretien (ligne 224)", -f.Travaux);
            if (f.TaxeFonciere > 0)
                Ajouter("Taxe foncière (ligne 227)", -f.TaxeFonciere);
            if (f.AutresCharges > 0)
                Ajouter("Autres charges (lignes 221, 229…)", -f.AutresCharges);
            if (f.Interets > 0)
                Ajouter("Intérêts et assurance de l'emprunt (ligne 250)", -f.Interets);
            Ajouter(f.Resultat >= 0 ? "Revenu foncier" : "Déficit foncier", f.Resultat, true);
            if (f.AnterieursUtilises > 0)
                Ajouter("Déficits des années passées déduits", -f.AnterieursUtilises);
            if (f.Resultat >= 0)
                Ajouter("Revenu foncier imposable", f.Imposable, true);
            if (f.DeficitImputable > 0)
                Ajouter("Déficit déduit de vos autres revenus", f.DeficitImputable);
            if (f.DeficitReportable > 0)
                Ajouter("Déficit à reporter (10 ans, sur les loyers)", f.DeficitReportable);
            return lignes;
        }
    }

    /// <summary>Relit les prêts de tous les comptes (intérêts et assurance de l'année).</summary>
    private void ActualiserPrets(IReadOnlyList<(string Nom, CompteBancaire Compte)> comptes)
    {
        _interetsPrets = new Dictionary<string, decimal>();
        foreach (var (nom, compte) in comptes)
            foreach (var pret in compte.Prets)
            {
                var cle = $"{nom} › {pret.Nom}";
                if (_interetsPrets.ContainsKey(cle))
                    continue;
                _interetsPrets[cle] = Math.Round(CalculPret.Tableau(pret).Where(e => e.Periode.Annee == _annee)
                    .Sum(e => e.Interets + e.Assurance), 2, MidpointRounding.AwayFromZero);
            }
        NomsPrets = new[] { AucunPret }.Concat(_interetsPrets.Keys).ToList();
        OnPropertyChanged(nameof(NomsPrets));
    }

    /// <summary>Intérêts et assurance de l'année d'un prêt, ou null s'il n'existe pas (plus).</summary>
    internal decimal? InteretsDuPret(string? pret) =>
        pret is not null && _interetsPrets.TryGetValue(pret, out var interets) ? interets : null;

    private void ChargerLogements()
    {
        Logements.Clear();
        foreach (var logement in _fichier.Logements)
            Logements.Add(new LogementViewModel(this, logement));
        OnPropertyChanged(nameof(AvecLogements));
    }

    /// <summary>Régime réel des logements saisis, ou null sans logement.</summary>
    private ResultatFoncier? CalculerFoncier()
    {
        if (Logements.Count == 0)
            return null;
        var loyers = CalculFoncier.RepartirLoyers(Logements.Select(l => l.Modele.Loyers).ToList(), LoyersDesComptes);
        for (var i = 0; i < Logements.Count; i++)
            Logements[i].LoyersRetenus = loyers[i];
        return CalculFoncier.Reel(_fichier.Parametres, Logements.Select(l => l.VersFiscal()), Foyer.DeficitsFonciersAnterieurs);
    }

    /// <summary>Compare les deux régimes (appelé par <see cref="Recalculer"/>).</summary>
    private void ComparerRegimes(IReadOnlyList<RevenuFiscal> revenus)
    {
        if (Foncier is null)
        {
            EstimationMicro = null;
            EstimationReel = null;
        }
        else
        {
            var micro = Foyer.Copier();
            micro.RegimeReelFoncier = false;
            var reel = Foyer.Copier();
            reel.RegimeReelFoncier = true;
            EstimationMicro = CalculImpot.Calculer(_fichier.Parametres, micro, revenus, PlusValues, Foncier);
            EstimationReel = CalculImpot.Calculer(_fichier.Parametres, reel, revenus, PlusValues, Foncier);
        }
        foreach (var nom in new[]
                 {
                     nameof(Regime), nameof(DeficitsAnterieurs), nameof(MicroPossible), nameof(LoyersDesComptes), nameof(TexteMicro),
                     nameof(TexteReel), nameof(TexteComparatif), nameof(ReelConseille), nameof(RegimeAChanger), nameof(DetailFoncier),
                     nameof(AvecLogements),
                 })
            OnPropertyChanged(nom);
    }

    internal void LogementModifie() => LigneModifiee();

    [RelayCommand]
    private void AjouterLogement()
    {
        var modele = new LogementLoue { Nom = $"Logement {Logements.Count + 1}" };
        Logements.Add(new LogementViewModel(this, modele));
        LigneModifiee();
    }

    [RelayCommand]
    private void RetirerLogement(LogementViewModel? logement)
    {
        if (logement is null || !Logements.Remove(logement))
            return;
        LigneModifiee();
    }
}

/// <summary>Un logement loué vide : loyers, charges et travaux de l'année.</summary>
public sealed partial class LogementViewModel : ObservableObject
{
    private readonly ImpotsViewModel _module;

    public LogementViewModel(ImpotsViewModel module, LogementLoue modele)
    {
        _module = module;
        Modele = modele;
        foreach (var travaux in modele.Travaux)
            Travaux.Add(new TravauxViewModel(this, travaux));
    }

    public LogementLoue Modele { get; }

    public ObservableCollection<TravauxViewModel> Travaux { get; } = new();

    public string Nom
    {
        get => Modele.Nom;
        set => Changer(() => Modele.Nom = value ?? "");
    }

    /// <summary>Loyers saisis ; vide = loyers « location vide » des comptes.</summary>
    public decimal? Loyers
    {
        get => Modele.Loyers;
        set => Changer(() => Modele.Loyers = value is >= 0 ? value : null);
    }

    public decimal TaxeFonciere
    {
        get => Modele.TaxeFonciere;
        set => Changer(() => Modele.TaxeFonciere = Math.Max(0, value));
    }

    public decimal Assurance
    {
        get => Modele.Assurance;
        set => Changer(() => Modele.Assurance = Math.Max(0, value));
    }

    public decimal AutresCharges
    {
        get => Modele.AutresCharges;
        set => Changer(() => Modele.AutresCharges = Math.Max(0, value));
    }

    /// <summary>Intérêts saisis ; vide = intérêts et assurance de l'année du prêt choisi.</summary>
    public decimal? InteretsEmprunt
    {
        get => Modele.InteretsEmprunt;
        set => Changer(() => Modele.InteretsEmprunt = value is >= 0 ? value : null);
    }

    /// <summary>Prêt choisi dans la liste (ou « aucun »).</summary>
    public string Pret
    {
        get => Modele.Pret is { } pret && _module.NomsPrets.Contains(pret) ? pret : ImpotsViewModel.AucunPret;
        set => Changer(() => Modele.Pret = value is null || value == ImpotsViewModel.AucunPret ? null : value);
    }

    /// <summary>Loyers pris dans le calcul (saisis, ou part des loyers des comptes).</summary>
    [ObservableProperty] private decimal _loyersRetenus;

    partial void OnLoyersRetenusChanged(decimal value) => OnPropertyChanged(nameof(TexteLoyers));

    public string TexteLoyers => Modele.Loyers is null
        ? $"repris des comptes : {Montants.Formater(LoyersRetenus)} €"
        : "saisis à la main";

    public decimal InteretsRetenus => Modele.InteretsEmprunt ?? _module.InteretsDuPret(Modele.Pret) ?? 0m;

    public string TexteInterets => Modele.InteretsEmprunt is not null
        ? "saisis à la main"
        : _module.InteretsDuPret(Modele.Pret) is { } interets
            ? $"prêt {_module.Annee} : {Montants.Formater(interets)} € (intérêts et assurance)"
            : "choisissez le prêt ou saisissez le montant";

    /// <summary>Travaux payés dans l'année estimée (ou sans date).</summary>
    public decimal TotalTravaux => Modele.Travaux.Where(t => t.Date is null || t.Date.Value.Year == _module.Annee).Sum(t => Math.Max(0, t.Montant));

    internal int Annee => _module.Annee;

    /// <summary>Après la relecture des prêts.</summary>
    internal void ActualiserPret()
    {
        OnPropertyChanged(nameof(Pret));
        OnPropertyChanged(nameof(InteretsRetenus));
        OnPropertyChanged(nameof(TexteInterets));
    }

    public LogementFiscal VersFiscal() =>
        new(Modele.Nom, LoyersRetenus, Modele.TaxeFonciere, Modele.Assurance, Modele.AutresCharges, TotalTravaux, InteretsRetenus);

    [RelayCommand]
    private void AjouterTravaux()
    {
        var travaux = new TravauxLogement { Date = new DateOnly(_module.Annee, 1, 1) };
        if (DateTime.Today.Year == _module.Annee)
            travaux.Date = DateOnly.FromDateTime(DateTime.Today);
        Modele.Travaux.Add(travaux);
        Travaux.Add(new TravauxViewModel(this, travaux));
        TravauxModifies();
    }

    [RelayCommand]
    private void RetirerTravaux(TravauxViewModel? travaux)
    {
        if (travaux is null || !Travaux.Remove(travaux))
            return;
        Modele.Travaux.Remove(travaux.Modele);
        TravauxModifies();
    }

    internal void TravauxModifies()
    {
        OnPropertyChanged(nameof(TotalTravaux));
        _module.LogementModifie();
    }

    private void Changer(Action changement, [System.Runtime.CompilerServices.CallerMemberName] string? propriete = null)
    {
        changement();
        OnPropertyChanged(propriete);
        OnPropertyChanged(nameof(TexteLoyers));
        OnPropertyChanged(nameof(InteretsRetenus));
        OnPropertyChanged(nameof(TexteInterets));
        _module.LogementModifie();
    }
}

/// <summary>Une ligne de travaux (date, artisan ou magasin, description, montant).</summary>
public sealed class TravauxViewModel : ObservableObject
{
    private readonly LogementViewModel _logement;

    public TravauxViewModel(LogementViewModel logement, TravauxLogement modele)
    {
        _logement = logement;
        Modele = modele;
    }

    public TravauxLogement Modele { get; }

    public DateTime? Date
    {
        get => Modele.Date?.ToDateTime(TimeOnly.MinValue);
        set
        {
            Modele.Date = value is null ? null : DateOnly.FromDateTime(value.Value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(AutreAnnee));
            _logement.TravauxModifies();
        }
    }

    public string Entreprise
    {
        get => Modele.Entreprise;
        set { Modele.Entreprise = value ?? ""; OnPropertyChanged(); _logement.TravauxModifies(); }
    }

    public string Description
    {
        get => Modele.Description;
        set { Modele.Description = value ?? ""; OnPropertyChanged(); _logement.TravauxModifies(); }
    }

    public decimal Montant
    {
        get => Modele.Montant;
        set { Modele.Montant = Math.Max(0, value); OnPropertyChanged(); _logement.TravauxModifies(); }
    }

    /// <summary>Payés une autre année : pas comptés dans l'estimation de cette année.</summary>
    public bool AutreAnnee => Modele.Date is { } date && date.Year != _logement.Annee;
}
