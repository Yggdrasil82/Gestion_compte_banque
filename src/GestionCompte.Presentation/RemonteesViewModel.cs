using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace GestionCompte.Presentation;

/// <summary>
/// Onglet « Remontées » (2.22.0, repris de FiberFox, remplace le formulaire Google) : signaler un bug ou proposer une
/// amélioration avec une capture d'écran (zones sensibles noircies à la souris), puis suivre les remontées de tout le
/// monde : statut, réponse, modification, suppression. Liste relue à l'ouverture, toutes les 10 minutes et sur « Actualiser ».
/// </summary>
public sealed partial class RemonteesViewModel : ObservableObject
{
    public static readonly IReadOnlyList<string> Filtres = ["Ouvertes", "Toutes", "Bugs", "Améliorations", "Faites"];

    private readonly ApparenceViewModel _apparence;
    private readonly IDialogues _dialogues;
    private readonly ServiceRemontees _service;
    private readonly string _version;
    private IReadOnlyList<Remontee> _toutes = Array.Empty<Remontee>();
    private (string Ecran, byte[]? Image)? _ecranQuitte;
    private bool _actualisationLancee;

    public RemonteesViewModel(ApparenceViewModel apparence, IDialogues dialogues, string version, ServiceRemontees? service = null)
    {
        _apparence = apparence;
        _dialogues = dialogues;
        _version = version;
        _service = service ?? new ServiceRemontees(RemonteesIntegre.Jeton);
        _auteur = apparence.AuteurRemontees;
        Zones.CollectionChanged += (_, _) => OnPropertyChanged(nameof(TexteZones));
    }

    /// <summary>Le jeton des remontées est intégré à cette version.</summary>
    public bool Disponible => _service.Disponible;

    public bool Indisponible => !Disponible;

    // ---------------- Nouvelle remontée ----------------

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(TypeTexte))] private bool _estBug = true;

    public bool EstAmelioration
    {
        get => !EstBug;
        set => EstBug = !value;
    }

    partial void OnEstBugChanged(bool value) => OnPropertyChanged(nameof(EstAmelioration));

    private string TypeTexte => EstBug ? "Bug" : "Amélioration";

    /// <summary>Écrans proposés (noms de la barre de gauche).</summary>
    public static readonly IReadOnlyList<string> Ecrans =
    [
        "Mois", "Prévisionnel", "Aide au budget", "Bilan", "Crédits", "Prêts", "Bourse", "Impôts", "Documents", "Mail",
        "Achats", "Lettres", "Assistant", "Vue d'ensemble", "Import d'un relevé", "Configuration", "Aide (manuel)",
        "Démarrage", "Google Drive", "Autre",
    ];

    [ObservableProperty] private string _ecran = "Mois";

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(EnvoyerCommand))] private string _titre = "";

    [ObservableProperty] private string _description = "";

    [ObservableProperty] private string _auteur;

    partial void OnAuteurChanged(string value) => _apparence.AuteurRemontees = value;

    /// <summary>Capture d'origine (PNG ou JPEG) ; null = pas de capture.</summary>
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(ACapture), nameof(SansCapture), nameof(TexteZones))] private byte[]? _capture;

    public bool ACapture => Capture is not null;

    public bool SansCapture => Capture is null;

    /// <summary>Zones noircies (dessinées à la souris dans la vue).</summary>
    public ObservableCollection<ZoneMasquee> Zones { get; } = new();

    public string TexteZones => Capture is null ? ""
        : Zones.Count == 0 ? "⚠ Aucune zone noircie : tracez un rectangle à la souris sur les montants ou les noms à cacher."
        : $"{Zones.Count} zone{(Zones.Count > 1 ? "s" : "")} noircie{(Zones.Count > 1 ? "s" : "")} (clic droit sur une zone pour la retirer).";

    public bool EcranQuitteDisponible => _ecranQuitte?.Image is not null;

    public string TexteEcranQuitte => _ecranQuitte is { Image: not null } e ? $"Capturer l'écran « {e.Ecran} »" : "Capturer l'écran quitté";

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(EnvoyerCommand))] private bool _envoiEnCours;

    [ObservableProperty] private string _etatEnvoi = "";

    /// <summary>Appelé juste avant d'ouvrir l'onglet : l'écran quitté et son image servent de capture.</summary>
    public void NoterEcranQuitte(string ecran, byte[]? image)
    {
        _ecranQuitte = (ecran, image);
        if (Titre.Length == 0 && Description.Length == 0 && Capture is null && Ecrans.Contains(ecran))
            Ecran = ecran;
        OnPropertyChanged(nameof(EcranQuitteDisponible));
        OnPropertyChanged(nameof(TexteEcranQuitte));
    }

    [RelayCommand]
    private void PrendreEcranQuitte()
    {
        if (_ecranQuitte is not { Image: { } image } e)
            return;
        DefinirCapture(image);
        if (Ecrans.Contains(e.Ecran))
            Ecran = e.Ecran;
    }

    [RelayCommand]
    private void CollerCapture()
    {
        if (_dialogues.ImagePressePapiers() is { } image)
            DefinirCapture(image);
        else
            _dialogues.Erreur("Le presse-papiers ne contient pas d'image. Faites une capture (Windows + Maj + S), puis réessayez.");
    }

    [RelayCommand]
    private void ChoisirCapture()
    {
        if (_dialogues.ChoisirImage() is not { } chemin)
            return;
        try
        {
            DefinirCapture(File.ReadAllBytes(chemin));
        }
        catch (IOException e)
        {
            _dialogues.Erreur($"L'image n'a pas pu être lue : {e.Message}");
        }
    }

    public void DefinirCapture(byte[] image)
    {
        Zones.Clear();
        Capture = image;
    }

    [RelayCommand]
    private void RetirerCapture()
    {
        Zones.Clear();
        Capture = null;
    }

    [RelayCommand]
    private void EffacerZones() => Zones.Clear();

    private bool PeutEnvoyer() => Disponible && !EnvoiEnCours && Titre.Trim().Length > 0;

    [RelayCommand(CanExecute = nameof(PeutEnvoyer))]
    private async Task Envoyer()
    {
        if (Capture is not null && Zones.Count == 0 && !_dialogues.Confirmer("Remontée",
                "Aucune zone n'est noircie sur la capture : les montants et les noms visibles seront lus par les personnes qui ont accès aux remontées.\n\nEnvoyer quand même ?"))
            return;
        EnvoiEnCours = true;
        EtatEnvoi = "Envoi en cours…";
        try
        {
            var image = Capture is null ? null : _dialogues.PreparerCapture(Capture, Zones.ToList());
            var (numero, complete) = await _service.EnvoyerAsync(TypeTexte, Ecran, Titre, Description, Auteur, _version, image);
            EtatEnvoi = complete ? $"Remontée n°{numero} envoyée ✓ Merci !" : $"Remontée n°{numero} envoyée, mais la capture n'a pas pu être jointe en entier.";
            Titre = "";
            Description = "";
            RetirerCapture();
            await ActualiserAsync();
            MarquerVues();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            EtatEnvoi = "";
            _dialogues.Erreur($"La remontée n'a pas pu être envoyée : {e.Message}\n\nVotre texte est gardé : réessayez plus tard.");
        }
        finally
        {
            EnvoiEnCours = false;
        }
    }

    // ---------------- Liste ----------------

    [ObservableProperty] private string _filtre = "Ouvertes";

    partial void OnFiltreChanged(string value) => Filtrer();

    public IReadOnlyList<Remontee> Liste { get; private set; } = Array.Empty<Remontee>();

    public bool Vide => Liste.Count == 0;

    public string TexteVide => _toutes.Count == 0 ? "Aucune remontée pour l'instant." : "Aucune remontée pour ce filtre.";

    [ObservableProperty] private string _etat = "";

    [ObservableProperty] [NotifyCanExecuteChangedFor(nameof(ActualiserCommand))] private bool _enCours;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(TitreNavigation))] private int _nombreNouvelles;

    public string TitreNavigation => NombreNouvelles > 0 ? $"Remontées ({NombreNouvelles})" : "Remontées";

    private bool PeutActualiser() => Disponible && !EnCours;

    [RelayCommand(CanExecute = nameof(PeutActualiser))]
    public async Task ActualiserAsync()
    {
        if (!Disponible || EnCours)
            return;
        EnCours = true;
        Etat = "Lecture des remontées…";
        try
        {
            Afficher(await _service.ListerAsync());
            Etat = $"{_toutes.Count} remontée{(_toutes.Count > 1 ? "s" : "")}, lues à {DateTime.Now:HH:mm}.";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            Etat = $"Les remontées n'ont pas pu être lues : {e.Message}";
        }
        finally
        {
            EnCours = false;
        }
    }

    /// <summary>Relecture toutes les 10 minutes (lancée une fois, à l'affichage de la fenêtre).</summary>
    public async Task ActualiserRegulierementAsync()
    {
        if (_actualisationLancee || !Disponible)
            return;
        _actualisationLancee = true;
        await ActualiserAsync();
        using var minuteur = new PeriodicTimer(TimeSpan.FromMinutes(10));
        while (await minuteur.WaitForNextTickAsync())
            await ActualiserAsync();
    }

    /// <summary>Remontées déjà lues (captures d'écran avec des exemples, tests).</summary>
    public void Afficher(IReadOnlyList<Remontee> remontees)
    {
        var numero = Selection?.Numero;
        _toutes = remontees.OrderByDescending(r => r.Le).ToList();
        NombreNouvelles = _toutes.Count(EstNouvelle);
        Filtrer();
        Selection = Liste.FirstOrDefault(r => r.Numero == numero);
    }

    /// <summary>Créée ou modifiée depuis la dernière ouverture de l'onglet.</summary>
    public bool EstNouvelle(Remontee r) => _apparence.RemonteesVuesJusquA is not { } vu || r.ModifieeLe > vu;

    private void Filtrer()
    {
        Liste = Filtre switch
        {
            "Toutes" => _toutes,
            "Bugs" => _toutes.Where(r => r.EstBug && r.Statut is "recue" or "encours").ToList(),
            "Améliorations" => _toutes.Where(r => !r.EstBug && r.Statut is "recue" or "encours").ToList(),
            "Faites" => _toutes.Where(r => r.Statut is "faite" or "refusee").ToList(),
            _ => _toutes.Where(r => r.Statut is "recue" or "encours").ToList(),
        };
        OnPropertyChanged(nameof(Liste));
        OnPropertyChanged(nameof(Vide));
        OnPropertyChanged(nameof(TexteVide));
    }

    /// <summary>Onglet ouvert : tout ce qui est affiché est désormais vu.</summary>
    public void MarquerVues()
    {
        if (_toutes.Count > 0)
            _apparence.RemonteesVuesJusquA = new[] { DateTime.Now, _toutes.Max(r => r.ModifieeLe) }.Max();
        NombreNouvelles = 0;
    }

    // ---------------- Remontée choisie ----------------

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ASelection), nameof(SansSelection))]
    [NotifyCanExecuteChangedFor(nameof(ChangerStatutCommand), nameof(RepondreCommand), nameof(ModifierCommand), nameof(SupprimerCommand))]
    private Remontee? _selection;

    public bool ASelection => Selection is not null;

    public bool SansSelection => Selection is null;

    [ObservableProperty] private byte[]? _captureSelection;

    [ObservableProperty] private string _etatCapture = "";

    [ObservableProperty] private string _reponseSaisie = "";

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(PasEnEdition))] private bool _enEdition;

    public bool PasEnEdition => !EnEdition;

    [ObservableProperty] private string _titreEdition = "";

    [ObservableProperty] private string _descriptionEdition = "";

    async partial void OnSelectionChanged(Remontee? value)
    {
        EnEdition = false;
        ReponseSaisie = value?.Reponse ?? "";
        CaptureSelection = null;
        EtatCapture = "";
        if (value is not { AUneCapture: true })
            return;
        EtatCapture = "Chargement de la capture…";
        try
        {
            var image = await _service.CaptureAsync(value);
            if (Selection?.Numero != value.Numero)
                return;
            CaptureSelection = image;
            EtatCapture = image is null ? "Capture incomplète sur GitHub." : "";
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            if (Selection?.Numero == value.Numero)
                EtatCapture = $"Capture non lue : {e.Message}";
        }
    }

    private bool PeutAgir() => Selection is not null && !EnCours;

    /// <summary>Paramètre : « encours », « faite », « refusee » ou « recue » (rouvrir).</summary>
    [RelayCommand(CanExecute = nameof(PeutAgir))]
    private Task ChangerStatut(string statut) =>
        Agir(r => _service.MettreAJourAsync(r, statut, ReponseSaisie, Auteur), $"Statut « {ServiceRemontees.LibelleStatut(statut)} » enregistré.");

    [RelayCommand(CanExecute = nameof(PeutAgir))]
    private Task Repondre() =>
        Agir(r => _service.MettreAJourAsync(r, r.Statut, ReponseSaisie, Auteur), "Réponse enregistrée.");

    [RelayCommand(CanExecute = nameof(PeutAgir))]
    private void Modifier()
    {
        if (Selection is not { } r)
            return;
        TitreEdition = r.Titre;
        DescriptionEdition = r.Description;
        EnEdition = true;
    }

    [RelayCommand]
    private void AnnulerEdition() => EnEdition = false;

    [RelayCommand]
    private Task EnregistrerEdition()
    {
        if (TitreEdition.Trim().Length == 0)
        {
            _dialogues.Erreur("Le titre ne peut pas être vide.");
            return Task.CompletedTask;
        }
        return Agir(r => _service.ModifierAsync(r, TitreEdition, DescriptionEdition), "Remontée modifiée.");
    }

    [RelayCommand(CanExecute = nameof(PeutAgir))]
    private Task Supprimer()
    {
        if (Selection is not { } r || !_dialogues.Confirmer("Supprimer la remontée", $"Supprimer la remontée n°{r.Numero} « {r.Titre} » ?"))
            return Task.CompletedTask;
        return Agir(x => _service.SupprimerAsync(x), $"Remontée n°{r.Numero} supprimée.");
    }

    private async Task Agir(Func<Remontee, Task> action, string message)
    {
        if (Selection is not { } r)
            return;
        try
        {
            await action(r);
            EnEdition = false;
            await ActualiserAsync();
            MarquerVues();
            Etat = message + " " + Etat;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or InvalidOperationException
                                       or FormatException or System.Text.Json.JsonException)
        {
            _dialogues.Erreur($"La remontée n°{r.Numero} n'a pas pu être mise à jour : {e.Message}");
        }
    }
}
