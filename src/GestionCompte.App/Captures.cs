using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using GestionCompte.Core;
using GestionCompte.Core.Achats;
using GestionCompte.Core.Calculs;
using GestionCompte.Core.Modeles;
using GestionCompte.Core.Lettres;
using GestionCompte.Core.Documents;
using GestionCompte.Core.Mail;
using GestionCompte.Data;
using GestionCompte.Data.Achats;
using GestionCompte.Data.Lettres;
using GestionCompte.Data.Documents;
using GestionCompte.Data.Mail;
using GestionCompte.Presentation;

namespace GestionCompte.App;

/// <summary>
/// Ouvre l'application sur des données d'exemple, enregistre une image PNG de chaque écran et de chaque apparence, puis quitte.
/// Utilisé par GitHub Actions (option « --captures dossier ») pour montrer l'interface sans PC Windows.
/// </summary>
internal static class Captures
{
    private const double Largeur = 1400;
    private const double Hauteur = 880;

    /// <summary>L'aide au budget est longue : elle est capturée en entier sur une image plus haute.</summary>
    private const double HauteurAide = 1260;

    /// <summary>Le module Crédits : comparaison, tableau d'amortissement et calcul inverse.</summary>
    private const double HauteurCredits = 1380;

    /// <summary>Le bilan : chiffres clés, graphique, pistes et tous les postes.</summary>
    private const double HauteurBilan = 1420;

    /// <summary>La configuration aussi : toutes ses cartes sur une seule image.</summary>
    private const double HauteurConfiguration = 3250;

    /// <summary>Mail : rédaction, carnet d'adresses et historique.</summary>
    private const double HauteurMail = 960;

    /// <summary>Module Prêts : liste, paliers, conditions, tableau d'amortissement et remboursement anticipé.</summary>
    private const double HauteurPrets = 2000;

    /// <summary>Module Bourse : chiffres clés, titres et opérations importées.</summary>
    private const double HauteurBourse = 4150;

    /// <summary>Module Impôts : revenus, déclaration 2044, foyer, détail du calcul et pistes.</summary>
    private const double HauteurImpots = 2650;

    /// <summary>Mois en entier (virements liés : toutes les opérations visibles).</summary>
    private const double HauteurMoisComplet = 1500;

    public static void Lancer(App app, string dossier)
    {
        dossier = Path.GetFullPath(dossier);
        Directory.CreateDirectory(dossier);
        var fichierErreur = Path.Combine(dossier, "erreur.txt");

        app.DispatcherUnhandledException += (_, e) =>
        {
            File.WriteAllText(fichierErreur, e.Exception.ToString());
            e.Handled = true;
            app.Shutdown(3);
        };

        // Sécurité : ne jamais bloquer le serveur de compilation.
        var delaiMaximum = new DispatcherTimer { Interval = TimeSpan.FromSeconds(180) };
        delaiMaximum.Tick += (_, _) =>
        {
            File.WriteAllText(fichierErreur, "Délai dépassé pendant les captures.");
            app.Shutdown(2);
        };
        delaiMaximum.Start();

        // Deux comptes d'exemple : le compte courant et un livret.
        var dossierDemo = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"gestioncompte-demo-{Guid.NewGuid():N}")).FullName;
        var registre = RegistreComptes.Charger(dossierDemo);
        var demo = ConfigurationParDefaut.CreerDemo();
        // Dernier relevé importé (affiché sous « Importer un relevé »).
        demo.DerniereOperationImportee = new DateOnly(2026, 11, 12);
        demo.DateDernierImport = new DateOnly(2026, 11, 14);
        new DepotSqlite(registre.Chemin(registre.Actif)).Enregistrer(demo);
        new DepotSqlite(registre.Chemin(registre.Ajouter("Livret A"))).Enregistrer(ConfigurationParDefaut.CreerDemoLivret());
        CreerCarnetDemo(dossierDemo);
        CreerAchatsDemo(dossierDemo);
        CreerLettresDemo(dossierDemo);
        // Serveur d'envoi d'exemple (jamais utilisé : aucune connexion pendant les captures).
        var secrets = new SecretsEnMemoire();
        secrets.Ecrire(MailViewModel.SecretSmtp, System.Text.Json.JsonSerializer.Serialize(
            new ReglagesSmtp("smtp.orange.fr", 465, SecuriteSmtp.Ssl, "prenom.nom@exemple.fr", "", "Prénom Nom")));
        secrets.Ecrire(MailViewModel.SecretSmtpMotDePasse, "demo");
        // Clés d'IA fictives (aucune IA n'est appelée) : les cases « IA utilisées » des modules s'affichent.
        secrets.Ecrire(ServicesIA.SecretGemini, "demo");
        secrets.Ecrire(ServicesIA.SecretGroq, "demo");
        secrets.Ecrire(ServicesIA.SecretMistral, "demo");
        secrets.Ecrire("ia-module-achats-sans", "Mistral");
        var vm = new MainViewModel(registre, new Dialogues(), new DateTime(2026, 11, 15), null, secrets);
        // Stockage des données : sur ce PC (réglage Google Drive dans un dossier temporaire, rien n'est envoyé).
        var dossierPC = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"gestioncompte-pc-{Guid.NewGuid():N}")).FullName;
        const string DossierLocalDemo = @"C:\Users\Prénom\Documents\GestionCompte";
        vm.DonneesDrive = new DonneesDriveViewModel(vm.Google, new Dialogues(), new DemarrageDrive(dossierPC, null), null,
            dossierDemo, DossierLocalDemo, secrets, secrets, null);
        // Une carte réduite dans la Configuration, pour montrer le repli.
        vm.Apparence.ReduireCarte("Mises à jour", true);
        vm.Apparence.Changee += (_, _) => Themes.Appliquer(app, vm.Apparence.Ambiance, vm.Apparence.Sombre);
        Themes.Appliquer(app, vm.Apparence.Ambiance, vm.Apparence.Sombre);

        // Le contenu de la fenêtre est rendu hors écran, à taille fixe :
        // l'écran du serveur de compilation est trop petit pour la fenêtre réelle.
        var fenetre = new MainWindow();
        var contenu = (UIElement)fenetre.Content;
        fenetre.Content = null;
        var hote = new Border { Child = contenu, DataContext = vm, Width = Largeur, Height = Hauteur };
        // Le contenu reste rattaché à la fenêtre (jamais affichée) pour recevoir les changements de couleurs.
        fenetre.Content = hote;
        hote.SetResourceReference(Border.BackgroundProperty, "Fond");
        hote.SetResourceReference(TextElement.ForegroundProperty, "Texte");
        TextElement.SetFontFamily(hote, new FontFamily("Segoe UI"));
        TextElement.SetFontSize(hote, 13);

        var etapes = new (string Nom, Ambiance Ambiance, bool Sombre, int Onglet, bool MoisPrecedent)[]
        {
            ("1-mois-ocean", Ambiance.Ocean, false, MainViewModel.OngletMois, false),
            ("2-mois-ocean-sombre", Ambiance.Ocean, true, MainViewModel.OngletMois, false),
            ("3-mois-pastel", Ambiance.Pastel, false, MainViewModel.OngletMois, false),
            ("4-mois-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletMois, false),
            ("5-mois-nuit-octobre", Ambiance.Nuit, false, MainViewModel.OngletMois, true),
            ("6-previsionnel-ocean", Ambiance.Ocean, false, MainViewModel.OngletPrevisionnel, false),
            ("7-previsionnel-nuit", Ambiance.Nuit, false, MainViewModel.OngletPrevisionnel, false),
            ("8-previsionnel-pastel", Ambiance.Pastel, false, MainViewModel.OngletPrevisionnel, false),
            ("9-configuration-ocean", Ambiance.Ocean, false, MainViewModel.OngletConfiguration, false),
            ("10-aide-ocean", Ambiance.Ocean, false, MainViewModel.OngletAide, false),
            ("11-aide-nuit", Ambiance.Nuit, false, MainViewModel.OngletAide, false),
            ("12-import-ocean", Ambiance.Ocean, false, MainViewModel.OngletImport, false),
            ("13-import-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletImport, false),
            ("14-ensemble-ocean", Ambiance.Ocean, false, MainViewModel.OngletEnsemble, false),
            ("15-credits-ocean", Ambiance.Ocean, false, MainViewModel.OngletCredits, false),
            ("16-credits-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletCredits, false),
        };

        // Aperçu d'import sur un relevé d'exemple (rien n'est validé).
        var dossierReleve = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), $"gestioncompte-{Guid.NewGuid():N}")).FullName;
        var releve = Path.Combine(dossierReleve, "releve-decembre-2026.ofx");
        File.WriteAllText(releve, ConfigurationParDefaut.ReleveDemo());
        vm.OuvrirImport(releve);

        double? hauteurSpeciale = null;

        async Task Capturer((string Nom, Ambiance Ambiance, bool Sombre, int Onglet, bool MoisPrecedent) etape)
        {
            vm.Apparence.Ambiance = etape.Ambiance;
            vm.Apparence.ModeSombre = etape.Sombre;
            vm.OngletSelectionne = etape.Onglet;
            if (etape.MoisPrecedent)
                vm.MoisPrecedentCommand.Execute(null);

            var hauteur = hauteurSpeciale ?? etape.Onglet switch
            {
                MainViewModel.OngletAide => HauteurAide,
                MainViewModel.OngletCredits => HauteurCredits,
                MainViewModel.OngletBilan => HauteurBilan,
                MainViewModel.OngletConfiguration => HauteurConfiguration,
                MainViewModel.OngletMail => HauteurMail,
                MainViewModel.OngletAchats => HauteurMail,
                MainViewModel.OngletLettres => HauteurMail,
                MainViewModel.OngletAssistant => HauteurMail,
                MainViewModel.OngletPrets => HauteurPrets,
                MainViewModel.OngletBourse => HauteurBourse,
                MainViewModel.OngletImpots => HauteurImpots,
                _ => Hauteur,
            };
            hote.Height = hauteur;
            await MettreEnPage(hote, hauteur);
            Enregistrer(hote, Path.Combine(dossier, etape.Nom + ".png"), hauteur);

            if (etape.MoisPrecedent)
                vm.MoisSuivantCommand.Execute(null);
        }

        app.Dispatcher.InvokeAsync(async () =>
        {
            // Écran d'accueil (état final de l'animation du canard).
            var accueil = new LogoAnime();
            accueil.AfficherFin();
            accueil.Measure(new Size(accueil.Width, accueil.Height));
            accueil.Arrange(new Rect(0, 0, accueil.Width, accueil.Height));
            accueil.UpdateLayout();
            await Task.Delay(250);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            var imageAccueil = new RenderTargetBitmap((int)accueil.Width, (int)accueil.Height, 96, 96, PixelFormats.Pbgra32);
            imageAccueil.Render(accueil);
            var encodeurAccueil = new PngBitmapEncoder();
            encodeurAccueil.Frames.Add(BitmapFrame.Create(imageAccueil));
            using (var flux = File.Create(Path.Combine(dossier, "00-accueil.png")))
                encodeurAccueil.Save(flux);

            foreach (var etape in etapes)
                await Capturer(etape);

            // Prêts : le prêt lissé, avant le dernier palier (seule la durée peut baisser)…
            vm.Prets.Liste.Selection = vm.Prets.Liste.Elements[0];
            vm.OngletSelectionne = MainViewModel.OngletPrets;
            vm.Prets.Selection!.Rafraichir(); // le tableau se place sur le mois en cours
            await Capturer(("31-prets-ocean", Ambiance.Ocean, false, MainViewModel.OngletPrets, false));
            // … puis sans cette règle, pour comparer les deux options.
            vm.Prets.Selection!.DureeSeuleAvantDernierPalier = false;
            vm.Prets.MontantAnticipe = 30000m;
            vm.Prets.Selection.Rafraichir();
            await Capturer(("32-prets-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletPrets, false));

            // Virement lié : du compte principal vers le livret, puis son double (un crédit) dans le livret.
            vm.OngletSelectionne = MainViewModel.OngletMois;
            vm.MoisCourant!.Operations.Selection = vm.MoisCourant.Operations.Elements.FirstOrDefault();
            vm.MoisCourant.Operations.AjouterCommand.Execute(null);
            var virement = vm.MoisCourant.Operations.Selection!;
            virement.Libelle = "Virement vers le livret";
            virement.Debit = 200m;
            virement.CompteLie = "Livret A";
            hauteurSpeciale = HauteurMoisComplet;
            await Capturer(("33-virement-lie-ocean", Ambiance.Ocean, false, MainViewModel.OngletMois, false));
            vm.CompteActif = "Livret A";
            await Capturer(("34-virement-lie-livret-pastel", Ambiance.Pastel, false, MainViewModel.OngletMois, false));
            vm.CompteActif = RegistreComptes.NomPrincipal;
            hauteurSpeciale = null;

            // Aide : le manuel intégré, puis une recherche.
            vm.ManuelUtilisation.Selection = vm.ManuelUtilisation.Chapitres.FirstOrDefault(c => c.Titre.EndsWith("Mois"));
            await Capturer(("35-aide-manuel-ocean", Ambiance.Ocean, false, MainViewModel.OngletManuel, false));
            vm.ManuelUtilisation.Recherche = "virement";
            await Capturer(("36-aide-recherche-nuit", Ambiance.Nuit, false, MainViewModel.OngletManuel, false));
            vm.ManuelUtilisation.Recherche = "";

            // Bourse : l'écran vide (comment faire l'export), puis un compte « Trade Republic » d'exemple (export et cours inventés).
            await Capturer(("38-bourse-vide-ocean", Ambiance.Ocean, false, MainViewModel.OngletBourse, false));
            // Une vente sur le compte-titres dans l'année, pour montrer la flat tax prévue.
            var demoBourse = ConfigurationParDefaut.CreerDemoBourse();
            demoBourse.Portefeuille.Ajouter(new[]
            {
                new Core.Bourse.OperationBourse("demo-14", new DateTime(2026, 9, 15, 10, 0, 0), Core.Bourse.EnveloppeBourse.CompteTitres,
                    Core.Bourse.TypeOperationBourse.Vente, "iShares Core MSCI World", "IE00B4L5Y983", "FUND", -5, 106m, 530m, -1m, 0m, "Vente"),
                // Un titre acheté puis entièrement vendu (carte « Titres vendus »).
                new Core.Bourse.OperationBourse("demo-15", new DateTime(2025, 4, 7, 10, 0, 0), Core.Bourse.EnveloppeBourse.CompteTitres,
                    Core.Bourse.TypeOperationBourse.Achat, "Schneider Electric", "FR0000121972", "STOCK", 3, 198m, -594m, -1m, -1.78m, "Achat"),
                new Core.Bourse.OperationBourse("demo-16", new DateTime(2025, 7, 21, 10, 0, 0), Core.Bourse.EnveloppeBourse.CompteTitres,
                    Core.Bourse.TypeOperationBourse.Vente, "Schneider Electric", "FR0000121972", "STOCK", -3, 221m, 663m, -1m, 0m, "Vente"),
            });
            // Secteurs et idées d'investissement (cours inventés).
            demoBourse.Portefeuille.Secteurs["IE00B4L5Y983"] = "ETF monde";
            demoBourse.Portefeuille.Secteurs["FR0011871128"] = "ETF États-Unis";
            demoBourse.Portefeuille.Secteurs["FR0000120271"] = "Pétrole et gaz";
            demoBourse.Portefeuille.Secteurs["FR0000120073"] = "Industrie";
            demoBourse.Portefeuille.Idees.AddRange(new[]
            {
                new Core.Bourse.IdeeInvestissement("Sanofi", "Pharmaceutique", "FR0000120578", "Attendre un repli", 92.40m, new DateTime(2026, 11, 13), "SAN.PA"),
                new Core.Bourse.IdeeInvestissement("ASML", "Semi-conducteurs", "NL0010273215", "Leader des machines de gravure", 651.20m, new DateTime(2026, 11, 13), "ASML.AS"),
                new Core.Bourse.IdeeInvestissement("Siemens Energy", "Énergie", null, "À regarder après les résultats"),
            });
            new DepotSqlite(registre.Chemin(registre.Ajouter("Trade Republic"))).Enregistrer(demoBourse);
            vm.CompteActif = "Trade Republic";
            vm.Bourse.Statut = "16 opérations importées.";
            // Simulateur d'achat : 5 actions Air Liquide au dernier cours, revendues 200 € (exemple inventé).
            vm.Bourse.Simulateur.Titre = "Air Liquide";
            vm.Bourse.Simulateur.Quantite = 5;
            vm.Bourse.Simulateur.PrixVente = 200m;
            vm.Bourse.Simulateur.Ttf = true;
            // Veille marchés : point inventé (scores, textes et liens d'exemple), détail des facteurs déplié.
            vm.Veille.Afficher(VeilleMarches.Lire("""
                {
                  "date": "2026-11-09", "score": 48, "scorePrecedent": 41, "tendance": "hausse",
                  "resume": "Exemple : doutes sur le coût de l'intelligence artificielle, taux stables, pétrole en repli.",
                  "facteurs": [
                    { "nom": "Technologie et IA", "score": 66, "tendance": "hausse", "explication": "Exemple : valorisations élevées et dépenses lourdes dans les centres de données.",
                      "sources": [ { "titre": "Article d'exemple (presse économique)", "url": "https://exemple.fr/article-1" } ] },
                    { "nom": "Taux et banques centrales", "score": 38, "tendance": "stable", "explication": "Exemple : pas de changement de taux attendu ce mois-ci.",
                      "sources": [ { "titre": "Dépêche d'exemple", "url": "https://exemple.fr/article-2" } ] },
                    { "nom": "Énergie et matières premières", "score": 24, "tendance": "baisse", "explication": "Exemple : le pétrole recule, les stocks sont confortables.", "sources": [] }
                  ],
                  "secteurs": [
                    { "nom": "Industrie", "score": 63, "tendance": "hausse" },
                    { "nom": "Pétrole et gaz", "score": 24, "tendance": "baisse" }
                  ]
                }
                """));
            vm.Veille.DetailOuvert = true;
            vm.PartageFortunix.AfficherExemple("Portefeuille « Trade Republic » partagé le 09/11/2026 à 18:42, dans Google Drive, dossier « Mon Budget - Données ».");
            await Capturer(("39-bourse-ocean", Ambiance.Ocean, false, MainViewModel.OngletBourse, false));
            vm.Bourse.Filtre = 2;
            await Capturer(("40-bourse-pea-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletBourse, false));
            vm.Bourse.Filtre = 0;
            await Capturer(("41-ensemble-bourse-ocean", Ambiance.Ocean, false, MainViewModel.OngletEnsemble, false));
            vm.CompteActif = RegistreComptes.NomPrincipal;

            // Impôts : tous les comptes d'exemple, un foyer et des loyers inventés.
            vm.Impots.Situation = 1;
            vm.Impots.Enfants = 1;
            vm.Impots.TauxPrelevement = 6.2m;
            vm.Impots.VersementsPer = 1500m;
            vm.Impots.AjouterRevenuCommand.Execute(null);
            vm.Impots.RevenusManuels[^1].Libelle = "Loyer studio (autre banque)";
            vm.Impots.RevenusManuels[^1].Montant = 7800m;
            vm.Impots.AjouterRevenuCommand.Execute(null);
            vm.Impots.RevenusManuels[^1].Libelle = "Location meublée";
            vm.Impots.RevenusManuels[^1].IndexType = (int)Core.Impots.TypeRevenuFiscal.LoyerMeuble;
            vm.Impots.RevenusManuels[^1].Montant = 5400m;
            vm.Impots.AjouterRevenuCommand.Execute(null);
            vm.Impots.RevenusManuels[^1].Libelle = "Job d'été";
            vm.Impots.RevenusManuels[^1].IndexType = (int)Core.Impots.TypeRevenuFiscal.Salaire;
            vm.Impots.RevenusManuels[^1].Personne = Core.Impots.PersonnesFoyer.Toutes[2];
            vm.Impots.RevenusManuels[^1].Montant = 2400m;
            // Déclaration 2044 : un studio loué vide, ses charges et deux factures de travaux (montants inventés).
            vm.Impots.AjouterLogementCommand.Execute(null);
            var studio = vm.Impots.Logements[^1];
            studio.Nom = "Studio rue des Lilas";
            studio.TaxeFonciere = 640m;
            studio.Assurance = 165m;
            studio.AutresCharges = 310m;
            studio.InteretsEmprunt = 1480m;
            studio.AjouterTravauxCommand.Execute(null);
            studio.Travaux[^1].Date = new DateTime(vm.Impots.Annee, 3, 14);
            studio.Travaux[^1].Entreprise = "Artisan peintre";
            studio.Travaux[^1].Description = "Peinture du séjour";
            studio.Travaux[^1].Montant = 2000m;
            studio.AjouterTravauxCommand.Execute(null);
            studio.Travaux[^1].Date = new DateTime(vm.Impots.Annee, 5, 11);
            studio.Travaux[^1].Entreprise = "Carrelage du Sud";
            studio.Travaux[^1].Description = "Carrelage de la salle d'eau";
            studio.Travaux[^1].Montant = 1500m;
            vm.Impots.Regime = 1;
            await Capturer(("46-impots-ocean", Ambiance.Ocean, false, MainViewModel.OngletImpots, false));
            await Capturer(("47-impots-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletImpots, false));

            // Vue épurée du mois, puis son panneau « Personnaliser » (réglages non enregistrés pendant les captures).
            vm.Apparence.VueMoisEpuree = true;
            hauteurSpeciale = HauteurMoisComplet;
            await Capturer(("50-mois-epure-ocean", Ambiance.Ocean, false, MainViewModel.OngletMois, false));
            vm.Apparence.DispositionMois.EnEdition = true;
            await Capturer(("51-mois-epure-personnaliser-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletMois, false));
            vm.Apparence.DispositionMois.EnEdition = false;
            vm.Apparence.VueMoisEpuree = false;
            hauteurSpeciale = null;

            // 2.21 : ancien solde corrigé à la main (décalage avec la banque), sa fenêtre, et le report d'une opération.
            if (vm.MoisCourant is { } moisCorrige)
            {
                var calcule = moisCorrige.AncienSolde;
                moisCorrige.CorrigerAncienSolde(calcule - 12.40m);
                await Capturer(("52-mois-ancien-solde-corrige-ocean", Ambiance.Ocean, false, MainViewModel.OngletMois, false));
                await CapturerFenetre(new FenetreAncienSolde(moisCorrige.Periode.Libelle, moisCorrige.AncienSolde, calcule, corrige: true),
                    Path.Combine(dossier, "53-ancien-solde.png"));
                moisCorrige.CorrigerAncienSolde(null);
                var suivants = new[] { moisCorrige.Periode.Suivant(), moisCorrige.Periode.Suivant().Suivant() };
                await CapturerFenetre(new FenetreReporter("Chèque Garage Martin", moisCorrige.Periode.Libelle, suivants),
                    Path.Combine(dossier, "54-reporter-operation.png"));
            }

            // Bilan : sur un troisième compte d'exemple qui a presque deux ans de mois.
            new DepotSqlite(registre.Chemin(registre.Ajouter("Compte joint"))).Enregistrer(ConfigurationParDefaut.CreerDemoHistorique());
            vm.CompteActif = "Compte joint";
            await Capturer(("17-bilan-ocean", Ambiance.Ocean, false, MainViewModel.OngletBilan, false));
            vm.Bilan.Selection = vm.Bilan.Choix[0];
            await Capturer(("18-bilan-12-mois-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletBilan, false));

            // Documents : un coffre d'exemple (faux fichiers), dont un document protégé et des échéances proches.
            await vm.Documents.Chargement;
            await CreerCoffreDemo(vm.Documents.DossierLocal);
            await vm.Documents.ActualiserCommand.ExecuteAsync(null);
            vm.Documents.Selection = vm.Documents.Documents.FirstOrDefault(d => d.Nom == "Assurance voiture");
            await Capturer(("19-documents-ocean", Ambiance.Ocean, false, MainViewModel.OngletDocuments, false));
            vm.Documents.Selection = vm.Documents.Documents.FirstOrDefault(d => d.Protege);
            await Capturer(("20-documents-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletDocuments, false));

            // Mail : un mail prêt à partir avec un document du coffre et le bilan en pièces jointes.
            vm.Mail.ModeSmtp = true;
            vm.Mail.Destinataires = "contact@assurance-exemple.fr";
            vm.Mail.Corps = "Bonjour,\n\nVeuillez trouver ci-joint mon attestation d'assurance et le bilan de mon budget.\n\nCordialement,\nPrénom Nom";
            await vm.Mail.JoindreDocumentAsync(vm.Documents.Tous.First(d => d.Nom == "Assurance voiture"));
            vm.Mail.JoindreBilanPdf();
            vm.Mail.Objet = "Attestation d'assurance voiture";
            vm.Mail.ContactSelectionne = vm.Mail.Contacts.FirstOrDefault();
            await Capturer(("21-mail-ocean", Ambiance.Ocean, false, MainViewModel.OngletMail, false));
            vm.Mail.ModeGmail = true;
            await Capturer(("22-mail-gmail-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletMail, false));

            // Achats : offres d'exemple (aucune IA n'est appelée pendant les captures) et prix suivis.
            vm.Achats.Recherche = "Aspirateur balai sans fil X200";
            vm.Achats.Offres = OffresDemo().Select(o => new OffreViewModel(o)).ToList();
            vm.Achats.Resume = "5 offres (Gemini : 5), la moins chère : 219,99 € chez Boulanger.";
            await Capturer(("23-achats-ocean", Ambiance.Ocean, false, MainViewModel.OngletAchats, false));
            await Capturer(("24-achats-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletAchats, false));

            // Lettres : deux versions d'exemple (aucune IA n'est appelée), la première gardée.
            vm.Lettres.ModeleChoisi = ModeleLettre.Liste[0];
            vm.Lettres.Champs[0].Valeur = "Box Internet Exemple";
            vm.Lettres.Champs[1].Valeur = "123456789";
            vm.Lettres.Champs[2].Valeur = "31 décembre 2026";
            vm.Lettres.Champs[3].Valeur = "déménagement";
            vm.Lettres.Versions = new[]
            {
                new VersionLettreViewModel("Gemini", "Résiliation de mon abonnement internet – contrat n° 123456789", LettreDemo, null),
                new VersionLettreViewModel("Groq", "Demande de résiliation – abonnement n° 123456789",
                    "Madame, Monsieur,\n\nPar la présente, je vous demande de bien vouloir résilier mon abonnement internet (contrat n° 123456789) à compter du 31 décembre 2026, en raison de mon déménagement.\n\nJe vous remercie de m'adresser une confirmation écrite de cette résiliation.\n\nJe vous prie d'agréer, Madame, Monsieur, mes salutations distinguées.", null),
            };
            vm.Lettres.ChoisirVersionCommand.Execute(vm.Lettres.Versions[0]);
            vm.Lettres.Destinataire = "Box Internet Exemple\nService résiliation\nTSA 12345\n75000 Paris";
            vm.Lettres.Statut = "Version de Gemini gardée : relisez-la, complétez le destinataire, puis exportez-la ou envoyez-la.";
            await Capturer(("25-lettres-ocean", Ambiance.Ocean, false, MainViewModel.OngletLettres, false));
            await Capturer(("26-lettres-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletLettres, false));

            // Assistant : conversation d'exemple sur le compte joint (aucune IA n'est appelée).
            vm.Assistant.Conversation.Add(new MessageAssistantViewModel("Vous", "Où puis-je faire des économies ?", deVous: true));
            vm.Assistant.Conversation.Add(new MessageAssistantViewModel("Gemini",
                "D'après vos chiffres, trois pistes :\n• Carburant : l'enveloppe est dépassée ce mois-ci ; regrouper les trajets ou comparer les stations peut faire gagner 15 à 20 € par mois.\n• Abonnements : vérifiez ceux que vous utilisez peu (plateformes, mobile).\n• Courses : vous êtes sous le budget, gardez ce rythme et virez la différence sur votre épargne.", deVous: false));
            vm.Assistant.Conversation.Add(new MessageAssistantViewModel("Groq",
                "Votre taux d'épargne est correct. Le poste le plus élevé après le loyer est l'alimentation : fixer une liste et un jour de courses par semaine aide souvent à réduire de 5 à 10 %. Pensez aussi à renégocier votre assurance habitation à l'échéance.", deVous: false));
            await Capturer(("27-assistant-ocean", Ambiance.Ocean, false, MainViewModel.OngletAssistant, false));
            await Capturer(("28-assistant-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletAssistant, false));

            // Crédits : taux du moment d'exemple (aucune IA n'est appelée) et alerte d'usure.
            vm.CompteActif = vm.NomsComptes[0];
            if (vm.Credits.Selection is null)
                vm.Credits.Liste.AjouterCommand.Execute(null);
            vm.Credits.Selection!.Type = CreditsViewModel.NomsTypes[0];
            vm.Credits.Selection.TauxAnnuel = 5.8m;
            vm.Credits.TauxTrouves = TauxDemo().Select(t => new TauxMarcheViewModel(t)).ToList();
            vm.Credits.CategorieCherchee = vm.Credits.CategorieSelection;
            vm.Credits.Usure = 5.87m;
            vm.Credits.StatutTaux = "Moyennes trouvées sur internet, à vérifier sur les sources : ce ne sont pas des offres de banque.";
            await Capturer(("29-credits-taux-ocean", Ambiance.Ocean, false, MainViewModel.OngletCredits, false));
            vm.Credits.ReprendreTauxCommand.Execute(vm.Credits.TauxTrouves[0]);
            await Capturer(("30-credits-taux-pastel-sombre", Ambiance.Pastel, true, MainViewModel.OngletCredits, false));

            // Mises à jour : la carte de la Configuration, puis la fenêtre qui annonce une nouvelle version (exemple).
            vm.Apparence.Ambiance = Ambiance.Ocean;
            vm.Apparence.ModeSombre = false;
            var annonce = new FenetreMiseAJour("2.8.1", "2.8.0",
                "Version 2.8.1\n- Exemple : liste des mois plus rapide\n- Exemple : correction de l'import d'un relevé\n\n" +
                "Version 2.8.0\n- Mises à jour automatiques\n- Nouveautés affichées avant l'installation");
            var contenuAnnonce = (FrameworkElement)annonce.Content;
            annonce.Content = null;
            var hoteAnnonce = new Border { Child = contenuAnnonce, Width = annonce.Width, Height = annonce.Height };
            annonce.Content = hoteAnnonce;
            hoteAnnonce.SetResourceReference(Border.BackgroundProperty, "Fond");
            hoteAnnonce.SetResourceReference(TextElement.ForegroundProperty, "Texte");
            TextElement.SetFontFamily(hoteAnnonce, new FontFamily("Segoe UI"));
            TextElement.SetFontSize(hoteAnnonce, 13);
            for (var passe = 0; passe < 3; passe++)
            {
                hoteAnnonce.Measure(new Size(annonce.Width, annonce.Height));
                hoteAnnonce.Arrange(new Rect(0, 0, annonce.Width, annonce.Height));
                hoteAnnonce.UpdateLayout();
                await Task.Delay(250);
                await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            }
            var imageAnnonce = new RenderTargetBitmap((int)annonce.Width, (int)annonce.Height, 96, 96, PixelFormats.Pbgra32);
            imageAnnonce.Render(hoteAnnonce);
            var encodeurAnnonce = new PngBitmapEncoder();
            encodeurAnnonce.Frames.Add(BitmapFrame.Create(imageAnnonce));
            using (var flux = File.Create(Path.Combine(dossier, "37-mise-a-jour.png")))
                encodeurAnnonce.Save(flux);

            // Google Drive : la fenêtre d'ouverture (compte d'exemple, rien n'est envoyé), puis la carte de la configuration.
            var connexionDemo = new SecretsEnMemoire();
            connexionDemo.Ecrire(CompteGoogle.SecretJeton, "demo");
            connexionDemo.Ecrire(CompteGoogle.SecretAdresse, "prenom.nom@exemple.fr");
            var demarrageDemo = new DemarrageDrive(dossierPC, null);
            var ouverture = new OuvertureDriveViewModel(new CompteGoogle(connexionDemo, new Dialogues()), new Dialogues(), demarrageDemo,
                Path.Combine(dossierPC, "session"), "PC-SALON") { Confiance = true };
            await CapturerFenetre(new FenetreOuvertureDrive(ouverture), Path.Combine(dossier, "42-ouverture-drive.png"));
            var sessionDemo = new SessionDrive(dossierDemo,
                new GestionCompte.Data.Nuage.CoffreDonnees(new StockageDossier(Path.Combine(dossierPC, "drive-demo"))),
                false, "demo", "PC-SALON", () => new DateTime(2026, 11, 15, 9, 41, 0));
            vm.DonneesDrive = new DonneesDriveViewModel(vm.Google, new Dialogues(), demarrageDemo, sessionDemo,
                dossierDemo, DossierLocalDemo, secrets, connexionDemo, null) { Confiance = true };
            await Capturer(("43-configuration-drive-ocean", Ambiance.Ocean, false, MainViewModel.OngletConfiguration, false));

            // Modules propres au compte : Bourse remontée en tête, Assistant masqué.
            for (var i = 0; i < 8; i++)
                vm.Apparence.Deplacer("Bourse", -1);
            vm.Apparence.ModuleAssistant = false;
            await Capturer(("44-configuration-modules-ocean", Ambiance.Ocean, false, MainViewModel.OngletConfiguration, false));
            vm.Apparence.Reinitialiser();

            // Remontées (exemples inventés) : formulaire avec une capture aux montants noircis, liste et réponse.
            var le = new DateTime(2026, 11, 14, 20, 12, 0);
            vm.Apparence.RemonteesVuesJusquA = new DateTime(2026, 11, 13);
            vm.Remontees.Afficher(new[]
            {
                new Remontee(12, "Bug", "Mois", "Le solde prévu ne se met pas à jour après un report", "J'ai reporté une opération au mois suivant : le solde de fin de mois reste l'ancien tant que je ne change pas de mois.",
                    "Romain", "2.21.0", le, le, "encours", 0, "Reproduit, correction prévue dans la prochaine version.", "Claude"),
                new Remontee(11, "Amélioration", "Bilan", "Graphique des dépenses par catégorie sur l'année", "Un graphique en barres par catégorie, mois par mois, dans le Bilan.",
                    "Julie", "2.21.0", le.AddDays(-2), le.AddDays(-2), "recue", 0, "", ""),
                new Remontee(9, "Amélioration", "Documents", "Rappel la veille d'une échéance de document", "Une notification la veille de l'échéance d'un contrat.",
                    "Julie", "2.20.2", le.AddDays(-9), le.AddDays(-5), "faite", 0, "Fait dans la 2.21.0.", "Romain"),
            });
            vm.Remontees.Filtre = "Toutes";
            vm.Remontees.Selection = vm.Remontees.Liste[0];
            vm.Remontees.EstBug = false;
            vm.Remontees.Ecran = "Prévisionnel";
            vm.Remontees.Auteur = "Julie";
            vm.Remontees.Titre = "Pouvoir figer un mois du prévisionnel";
            vm.Remontees.Description = "Une fois le mois passé, garder les montants prévus tels qu'ils étaient pour comparer avec le réel.";
            vm.Remontees.DefinirCapture(ImageExempleRemontee());
            vm.Remontees.Zones.Add(new ZoneMasquee(0.62, 0.30, 0.30, 0.10));
            vm.Remontees.Zones.Add(new ZoneMasquee(0.62, 0.55, 0.30, 0.10));
            await Capturer(("55-remontees-ocean", Ambiance.Ocean, false, MainViewModel.OngletRemontees, false));
            await Capturer(("56-remontees-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletRemontees, false));
            vm.Remontees.RetirerCaptureCommand.Execute(null);
            vm.Remontees.Titre = "";
            vm.Remontees.Description = "";

            // Vérification du solde (2.23.0) : une vérification d'octobre qui concorde, puis un écart expliqué par une opération non pointée.
            var copieDemo = ConfigurationParDefaut.CreerDemo();
            var finOctobre = new DateOnly(2026, 10, 31);
            var dateExtrait = new DateOnly(2026, 11, 12);
            var nonPointee = copieDemo.Trouver(new PeriodeMois(2026, 11))?.Operations.FirstOrDefault(o => !o.Pointee && o.Debit > 0);
            vm.VerifierSoldeCommand.Execute(null);
            vm.Verification!.SoldeSaisi = Montants.Formater(VerificateurSolde.SoldePointeA(copieDemo, finOctobre));
            vm.Verification.DateSolde = finOctobre.ToDateTime(TimeOnly.MinValue);
            vm.Verification.VerifierCommand.Execute(null);
            vm.Verification.SoldeSaisi = Montants.Formater(VerificateurSolde.SoldePointeA(copieDemo, dateExtrait) - (nonPointee?.Debit ?? 12.34m));
            vm.Verification.DateSolde = dateExtrait.ToDateTime(TimeOnly.MinValue);
            vm.Verification.VerifierCommand.Execute(null);
            await Capturer(("57-verification-solde-ocean", Ambiance.Ocean, false, MainViewModel.OngletVerification, false));
            await Capturer(("58-verification-solde-nuit-sombre", Ambiance.Nuit, true, MainViewModel.OngletVerification, false));

            // Visite guidée et aide de l'écran (2.24.0) : présentation, puis une zone montrée.
            async Task CapturerVisite(string nom, Ambiance ambiance, bool sombre, int onglet, string? zone)
            {
                vm.Apparence.Ambiance = ambiance;
                vm.Apparence.ModeSombre = sombre;
                vm.OngletSelectionne = onglet;
                hote.Height = Hauteur;
                await MettreEnPage(hote, Hauteur);
                var calque = fenetre.LancerVisite(MainViewModel.NomOnglet(onglet));
                Console.WriteLine($"Visite {MainViewModel.NomOnglet(onglet)} : {string.Join(" | ", calque.Titres)}");
                if (zone is not null && !calque.AllerA(zone))
                    calque.Aller(Math.Min(1, calque.Total - 1));
                await MettreEnPage(hote, Hauteur);
                Enregistrer(hote, Path.Combine(dossier, nom + ".png"), Hauteur);
                calque.Fermer();
            }
            await CapturerVisite("59-visite-mois-presentation", Ambiance.Ocean, false, MainViewModel.OngletMois, null);
            await CapturerVisite("60-visite-mois-operations", Ambiance.Ocean, false, MainViewModel.OngletMois, "Opérations");
            await CapturerVisite("61-visite-mois-bandeau-sombre", Ambiance.Nuit, true, MainViewModel.OngletMois, GuideModules.Bandeau);
            await CapturerVisite("62-visite-previsionnel-pastel", Ambiance.Pastel, false, MainViewModel.OngletPrevisionnel, "Opérations ponctuelles prévues");
            await CapturerVisite("63-visite-aide-budget", Ambiance.Ocean, false, MainViewModel.OngletAide, "Répartition 50 / 30 / 20");
            vm.OngletSelectionne = MainViewModel.OngletPrevisionnel;
            vm.AideEcranCommand.Execute(null);
            await Capturer(("64-aide-ecran-previsionnel", Ambiance.Ocean, false, MainViewModel.OngletManuel, false));

            // Barre de gauche réduite aux icônes, thème Outils ouvert.
            vm.Apparence.BasculerBarreCommand.Execute(null);
            await Capturer(("48-barre-reduite-ocean", Ambiance.Ocean, false, MainViewModel.OngletAchats, false));
            vm.Apparence.BasculerBarreCommand.Execute(null);

            // « Appliquer la configuration » : montants modifiés à la main, à décocher pour les garder (exemples inventés).
            await CapturerFenetre(new FenetreChoix("Appliquer la configuration",
                "Ces montants de Novembre 2026 diffèrent de la configuration. Décochez ceux à garder :",
                new[]
                {
                    "Charge « Électricité » : 92,40 € → 85,00 €",
                    "Charge « Téléphone » : 19,99 € → 24,99 €",
                    "Enveloppe « Courses » : 450,00 € → 400,00 €",
                },
                coches: true, "Lignes ajoutées : Enveloppe « Cadeaux ».", "Appliquer") { Width = 560 },
                Path.Combine(dossier, "49-appliquer-configuration.png"));

            // Calculatrice (2.26.0) : deux calculs dans l'historique et un en cours.
            var calculatrice = new CalculatriceViewModel { Copier = _ => { } };
            foreach (var calcul in new[] { "45,90+12", "1 250-20%", "3*19,99" })
            {
                calculatrice.Expression = calcul;
                calculatrice.EgalCommand.Execute(null);
            }
            calculatrice.Expression = "(820+64,50)/2";
            await CapturerFenetre(new FenetreCalculatrice(calculatrice), Path.Combine(dossier, "65-calculatrice.png"));

            Directory.Delete(dossierDemo, true);
            Directory.Delete(dossierReleve, true);
            Directory.Delete(dossierPC, true);
            app.Shutdown(0);
        });
    }

    /// <summary>Capture le contenu d'une fenêtre (jamais affichée), à sa largeur et à la hauteur de son contenu.</summary>
    /// <summary>Fausse capture d'écran (remontées) : lignes et montants inventés.</summary>
    private static byte[] ImageExempleRemontee()
    {
        var dessin = new DrawingVisual();
        using (var c = dessin.RenderOpen())
        {
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(243, 246, 251)), null, new Rect(0, 0, 800, 450));
            c.DrawRectangle(new SolidColorBrush(Color.FromRgb(30, 136, 229)), null, new Rect(0, 0, 800, 60));
            var police = new Typeface("Segoe UI");
            var lignes = new[] { "Loyer", "Électricité", "Courses", "Assurance auto" };
            for (var i = 0; i < lignes.Length; i++)
            {
                var y = 110 + i * 80;
                c.DrawRoundedRectangle(Brushes.White, new Pen(new SolidColorBrush(Color.FromRgb(227, 232, 240)), 1), new Rect(30, y, 740, 60), 8, 8);
                c.DrawText(new FormattedText(lignes[i], System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), FlowDirection.LeftToRight,
                    police, 22, Brushes.Black, 1), new Point(50, y + 15));
                c.DrawText(new FormattedText($"{(i + 3) * 137},00 €", System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), FlowDirection.LeftToRight,
                    police, 22, Brushes.Black, 1), new Point(560, y + 15));
            }
        }
        var rendu = new RenderTargetBitmap(800, 450, 96, 96, PixelFormats.Pbgra32);
        rendu.Render(dessin);
        var encodeur = new PngBitmapEncoder();
        encodeur.Frames.Add(BitmapFrame.Create(rendu));
        using var flux = new MemoryStream();
        encodeur.Save(flux);
        return flux.ToArray();
    }

    private static async Task CapturerFenetre(Window fenetre, string chemin)
    {
        var contenu = (FrameworkElement)fenetre.Content;
        fenetre.Content = null;
        var hote = new Border { Child = contenu, Width = fenetre.Width, DataContext = fenetre.DataContext };
        fenetre.Content = hote;
        hote.SetResourceReference(Border.BackgroundProperty, "Fond");
        hote.SetResourceReference(TextElement.ForegroundProperty, "Texte");
        TextElement.SetFontFamily(hote, new FontFamily("Segoe UI"));
        TextElement.SetFontSize(hote, 13);
        var hauteur = 0.0;
        // La mise en page passe en dernier : un texte modifié pendant l'attente
        // serait sinon dessiné dans l'ancienne largeur (montants coupés à droite).
        for (var passe = 0; passe < 3; passe++)
        {
            await Task.Delay(250);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            hote.Measure(new Size(fenetre.Width, double.PositiveInfinity));
            hauteur = Math.Ceiling(hote.DesiredSize.Height);
            hote.Arrange(new Rect(0, 0, fenetre.Width, hauteur));
            hote.UpdateLayout();
        }
        var image = new RenderTargetBitmap((int)fenetre.Width, (int)hauteur, 96, 96, PixelFormats.Pbgra32);
        image.Render(hote);
        var encodeur = new PngBitmapEncoder();
        encodeur.Frames.Add(BitmapFrame.Create(image));
        using var flux = File.Create(chemin);
        encodeur.Save(flux);
    }

    private const string LettreDemo =
        "Madame, Monsieur,\n\nJe vous informe par la présente de ma décision de résilier mon abonnement internet, contrat n° 123456789, avec effet au 31 décembre 2026, en raison de mon déménagement.\n\n" +
        "Je vous remercie de bien vouloir procéder à la clôture de mon compte à cette date et de m'indiquer les modalités de restitution du matériel.\n\n" +
        "Dans l'attente de votre confirmation, je vous prie d'agréer, Madame, Monsieur, l'expression de mes salutations distinguées.";

    /// <summary>Coordonnées fictives et une lettre déjà gardée.</summary>
    private static void CreerLettresDemo(string dossier)
    {
        var fichier = new FichierLettres(dossier);
        fichier.Charger();
        fichier.Coordonnees.Nom = "Camille Martin";
        fichier.Coordonnees.Adresse = "12 rue des Exemples\n69000 Lyon";
        fichier.Coordonnees.Telephone = "06 00 00 00 00";
        fichier.Coordonnees.Email = "camille.martin@exemple.fr";
        fichier.Coordonnees.Ville = "Lyon";
        fichier.Lettres.Add(new Lettre
        {
            Date = new DateTime(2026, 10, 3),
            Modele = "Contestation de frais bancaires",
            Destinataire = "Banque Exemple\nAgence centrale",
            Objet = "Contestation de frais d'incident",
            Corps = "Madame, Monsieur,\n\n…",
        });
        fichier.Enregistrer();
    }

    private static IEnumerable<Core.Calculs.TauxMarche> TauxDemo()
    {
        var gemini = new Core.Calculs.TauxMarche { Source = "Gemini", Bas = 3.05m, Moyen = 3.40m, Haut = 3.90m, Usure = 5.87m, Assurance = 0.28m, Periode = "novembre 2026" };
        gemini.Liens.Add(new Core.Calculs.SourceTaux("Courtier exemple", "https://www.courtier-exemple.fr/barometre"));
        gemini.Liens.Add(new Core.Calculs.SourceTaux("Taux d'usure (exemple)", "https://www.exemple.fr/taux-usure"));
        yield return gemini;
        // Exemple de réponse de mémoire (recherche refusée par la clé) : pas de sources, taux indicatifs.
        yield return new Core.Calculs.TauxMarche { Source = "Groq", Bas = 3.15m, Moyen = 3.50m, Haut = 4.00m, Usure = 5.87m, Assurance = 0.30m, Periode = "novembre 2026", SansRecherche = true };
    }

    private static void CreerAchatsDemo(string dossier)
    {
        var fichier = new FichierAchats(dossier);
        var aujourdhui = DateTime.Today;
        ProduitSuivi Produit(string nom, string adresse, decimal? cible, params decimal[] prix)
        {
            var produit = new ProduitSuivi { Nom = nom, Adresse = adresse, PrixCible = cible };
            for (var i = 0; i < prix.Length; i++)
                produit.Noter(new RelevePrix { Date = aujourdhui.AddDays(i - prix.Length + 1), Prix = prix[i] });
            return produit;
        }
        fichier.Produits.Add(Produit("Aspirateur balai sans fil X200 (Boulanger)", "https://www.boulanger.com/ref/exemple-x200", 230m, 259.99m, 239.99m, 219.99m));
        fichier.Produits.Add(Produit("Lave-linge 9 kg classe A (Darty)", "https://www.darty.com/nav/achat/exemple-lave-linge", 450m, 499m, 499m));
        fichier.Produits.Add(Produit("Vélo électrique ville (Decathlon)", "https://www.decathlon.fr/p/exemple-velo", null, 1299m, 1349m));
        fichier.Enregistrer();
    }

    private static IEnumerable<OffreTrouvee> OffresDemo()
    {
        OffreTrouvee Offre(string site, decimal prix, string adresse, VerificationOffre verification, string? remarque, params SourceOffre[] sources)
        {
            var offre = new OffreTrouvee { Site = site, Titre = "Aspirateur balai sans fil X200", Prix = prix, Adresse = adresse, Verification = verification, Remarque = remarque };
            offre.Sources.UnionWith(sources);
            return offre;
        }
        yield return Offre("Boulanger", 219.99m, "https://www.boulanger.com/ref/exemple-x200", VerificationOffre.Verifie, "Livraison gratuite, retrait en magasin", SourceOffre.Gemini);
        yield return Offre("Cdiscount", 224.90m, "https://www.cdiscount.com/exemple-x200", VerificationOffre.Corrige, "Vendu par un vendeur partenaire", SourceOffre.Gemini);
        yield return Offre("Fnac", 229.99m, "https://www.fnac.com/exemple-x200", VerificationOffre.Verifie, null, SourceOffre.Gemini);
        yield return Offre("Amazon", 234.00m, "https://www.amazon.fr/dp/EXEMPLE", VerificationOffre.AVerifier, "Prix non relu (site protégé)", SourceOffre.Gemini);
        yield return Offre("Darty", 249.99m, "https://www.darty.com/exemple-x200", VerificationOffre.Verifie, "Garantie 2 ans + extension possible", SourceOffre.Gemini);
    }

    private static void CreerCarnetDemo(string dossier)
    {
        var carnet = new CarnetMail(dossier);
        carnet.Contacts.AddRange(new[]
        {
            new Contact { Nom = "Assurance auto (exemple)", Email = "contact@assurance-exemple.fr", Notes = "Contrat voiture n° 0000-DEMO" },
            new Contact { Nom = "Agence immobilière (exemple)", Email = "gestion@agence-exemple.fr", Notes = "Bail de l'appartement" },
            new Contact { Nom = "Conseiller bancaire (exemple)", Email = "conseiller@banque-exemple.fr", Notes = "Agence du centre" },
            new Contact { Nom = "Mutuelle (exemple)", Email = "adherents@mutuelle-exemple.fr", Source = SourceContact.Google },
            new Contact { Nom = "Camille", Email = "camille@exemple.fr", Source = SourceContact.Google },
        });
        carnet.NoterEnvoi(new EnvoiMail
        {
            Date = new DateTime(2026, 10, 2, 9, 15, 0), Compte = "prenom.nom@exemple.fr", Destinataires = { "conseiller@banque-exemple.fr" },
            Objet = "Demande de RIB", Reussi = false, Erreur = "Le serveur d'envoi n'a pas répondu.",
        });
        carnet.NoterEnvoi(new EnvoiMail
        {
            Date = new DateTime(2026, 10, 2, 9, 20, 0), Compte = "prenom.nom@exemple.fr", Destinataires = { "conseiller@banque-exemple.fr" },
            Objet = "Demande de RIB", Reussi = true,
        });
        carnet.NoterEnvoi(new EnvoiMail
        {
            Date = new DateTime(2026, 11, 3, 18, 42, 0), Compte = "prenom.nom@exemple.fr", Destinataires = { "gestion@agence-exemple.fr" },
            Objet = "Attestation d'assurance habitation", PiecesJointes = { "attestation-habitation.pdf" }, Reussi = true,
        });
        carnet.Enregistrer();
    }

    private static async Task CreerCoffreDemo(string dossier)
    {
        var coffre = new CoffreDocuments(new StockageDossier(dossier), 1_000);
        await coffre.ChargerAsync();
        await coffre.ConfigurerProtectionAsync("capture-demo");
        var documents = new (string Nom, CategorieDocument Categorie, string Fichier, int Taille, DateOnly? Date, DateOnly? Echeance, string? Charge, bool Protege)[]
        {
            ("Carte d'identité", CategorieDocument.Identite, "cni-recto-verso.pdf", 412_000, new(2019, 3, 2), new(2034, 3, 2), null, true),
            ("Passeport", CategorieDocument.Identite, "passeport.jpg", 1_830_000, new(2016, 11, 10), new(2026, 11, 10), null, true),
            ("RIB compte courant", CategorieDocument.Banque, "rib.pdf", 48_000, new(2024, 1, 15), null, null, false),
            ("Bail de l'appartement", CategorieDocument.Logement, "bail.pdf", 2_600_000, new(2022, 9, 1), null, null, false),
            ("Assurance voiture", CategorieDocument.Vehicule, "attestation-assurance.pdf", 156_000, new(2025, 11, 27), new(2026, 11, 27), "Assurance Voiture", false),
            ("Contrôle technique", CategorieDocument.Vehicule, "controle-technique.pdf", 230_000, new(2024, 12, 20), new(2026, 12, 20), null, false),
            ("Attestation mutuelle", CategorieDocument.Sante, "mutuelle-2026.pdf", 95_000, new(2026, 1, 5), new(2027, 1, 1), null, false),
            ("Avis d'impôt 2026", CategorieDocument.Impots, "avis-impot-2026.pdf", 310_000, new(2026, 8, 28), null, null, false),
            ("Facture lave-linge", CategorieDocument.Garanties, "facture-lave-linge.pdf", 120_000, new(2025, 6, 12), new(2027, 6, 12), null, false),
        };
        foreach (var d in documents)
        {
            var document = await coffre.AjouterAsync(new DocumentImportant
            {
                Nom = d.Nom, Categorie = d.Categorie, NomFichier = d.Fichier, Date = d.Date, Echeance = d.Echeance, Charge = d.Charge,
                RappelJours = d.Categorie == CategorieDocument.Vehicule ? 45 : 30,
                Notes = d.Nom == "Assurance voiture" ? "Contrat n° 0000-DEMO, renouvellement automatique" : "",
            }, new byte[d.Taille]);
            if (d.Protege)
                await coffre.ProtegerAsync(document, true);
        }
    }

    private static async Task MettreEnPage(FrameworkElement element, double hauteur)
    {
        // La mise en page passe en dernier, juste avant la capture (voir CapturerFenetre).
        for (var passe = 0; passe < 3; passe++)
        {
            await Task.Delay(250);
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            element.Measure(new Size(Largeur, hauteur));
            element.Arrange(new Rect(0, 0, Largeur, hauteur));
            element.UpdateLayout();
        }
    }

    private static void Enregistrer(FrameworkElement element, string chemin, double hauteur)
    {
        var image = new RenderTargetBitmap((int)Largeur, (int)hauteur, 96, 96, PixelFormats.Pbgra32);
        image.Render(element);

        var encodeur = new PngBitmapEncoder();
        encodeur.Frames.Add(BitmapFrame.Create(image));
        using var flux = File.Create(chemin);
        encodeur.Save(flux);
    }
}
