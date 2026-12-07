using System.Net;
using System.Text;
using System.Text.Json;
using GestionCompte.Presentation;

namespace GestionCompte.Tests;

public class RemonteesTests
{
    private static string Ticket(int numero, string corps, string etat = "open", string titre = "Remontée : Bug — Solde faux") =>
        JsonSerializer.Serialize(new
        {
            number = numero,
            title = titre,
            body = corps,
            state = etat,
            created_at = "2026-11-14T19:12:00Z",
            updated_at = "2026-11-15T08:00:00Z",
        });

    [Fact]
    public void Lit_les_remontees_et_ignore_les_autres_tickets()
    {
        var corps = ServiceRemontees.Corps("Le solde ne bouge pas.", "Bug", "Mois", "Solde faux", "Romain", "2.22.0", 2);
        var json = "[" + Ticket(3, corps) + "," + Ticket(4, "Autre ticket", titre: "Question") + "," +
                   Ticket(5, corps.Replace("\"recue\"", "\"supprimee\"")) + "]";

        var liste = ServiceRemontees.LireListe(json, out var nombre);

        Assert.Equal(3, nombre);
        var r = Assert.Single(liste);
        Assert.Equal(3, r.Numero);
        Assert.True(r.EstBug);
        Assert.Equal("Mois", r.Ecran);
        Assert.Equal("Solde faux", r.Titre);
        Assert.Equal("Le solde ne bouge pas.", r.Description);
        Assert.Equal("Romain", r.Auteur);
        Assert.Equal("recue", r.Statut);
        Assert.Equal(2, r.Parties);
    }

    [Fact]
    public void Ticket_ferme_sans_statut_refusee_est_fait()
    {
        var corps = ServiceRemontees.Corps("x", "Amélioration", "Bilan", "Graphique", "Julie", "2.22.0", 0);
        var r = Assert.Single(ServiceRemontees.LireListe("[" + Ticket(7, corps, "closed") + "]", out _));
        Assert.Equal("faite", r.Statut);
        Assert.Equal("Faite", r.LibelleStatut);
    }

    [Fact]
    public void Modifier_remplace_le_bloc_et_garde_la_suite()
    {
        var corps = ServiceRemontees.Corps("Avant", "Bug", "Mois", "Titre", "Romain", "2.22.0", 0) + "\n\nSuite";
        var nouveau = ServiceRemontees.Modifier(corps,
            d => d["reponse"] = JsonSerializer.SerializeToElement("Corrigé"), "Nouvelle description")!;

        Assert.StartsWith("Nouvelle description", nouveau);
        Assert.EndsWith("Suite", nouveau);
        var r = Assert.Single(ServiceRemontees.LireListe("[" + Ticket(1, nouveau) + "]", out _));
        Assert.Equal("Corrigé", r.Reponse);
        Assert.Equal("Nouvelle description", r.Description);
    }

    [Fact]
    public void Capture_decoupee_puis_recollee()
    {
        var octets = Enumerable.Range(0, 100_000).Select(i => (byte)(i % 251)).ToArray();
        var parties = ServiceRemontees.Decouper(octets);
        Assert.Equal(3, parties.Count);
        var morceaux = new Dictionary<int, string>();
        for (var i = 0; i < parties.Count; i++)
            foreach (var (n, m) in ServiceRemontees.MorceauxCapture($"texte\n\n<!-- {ServiceRemontees.MarqueurCapture} {i + 1}/{parties.Count}\n{parties[i]}\n-->"))
                morceaux[n] = m;

        Assert.Equal(octets, ServiceRemontees.Recoller(morceaux, parties.Count));
        morceaux.Remove(2);
        Assert.Null(ServiceRemontees.Recoller(morceaux, parties.Count));
    }

    [Fact]
    public void Jeton_chiffre_puis_dechiffre()
    {
        Assert.Equal("github_pat_exemple", RemonteesIntegre.Dechiffrer(RemonteesIntegre.Chiffrer("github_pat_exemple")));
        Assert.Null(RemonteesIntegre.Dechiffrer("__REMONTEES_INTEGRE__"));
        Assert.Null(RemonteesIntegre.Dechiffrer("pas du base64 !"));
    }

    private sealed class FauxGitHub(Func<HttpRequestMessage, string> repondre) : HttpMessageHandler
    {
        public List<(string Methode, string Adresse, string Corps)> Requetes { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var corps = requete.Content is null ? "" : await requete.Content.ReadAsStringAsync(annulation);
            Requetes.Add((requete.Method.Method, requete.RequestUri!.ToString(), corps));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(repondre(requete), Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task Envoi_cree_le_ticket_puis_les_morceaux_de_capture()
    {
        var github = new FauxGitHub(_ => "{\"number\": 42}");
        var service = new ServiceRemontees("jeton", new HttpClient(github));
        var capture = new byte[70_000];

        var (numero, complete) = await service.EnvoyerAsync("Bug", "Mois", "Titre", "Description", "Romain", "2.22.0", capture);

        Assert.Equal(42, numero);
        Assert.True(complete);
        Assert.Equal(3, github.Requetes.Count);
        Assert.EndsWith("/repos/Yggdrasil82/mon-budget-remontees/issues", github.Requetes[0].Adresse);
        Assert.Equal("Remontée : Bug — Titre", JsonDocument.Parse(github.Requetes[0].Corps).RootElement.GetProperty("title").GetString());
        Assert.EndsWith("/issues/42/comments", github.Requetes[1].Adresse);
    }

    [Fact]
    public async Task Sans_jeton_rien_n_est_disponible()
    {
        var vm = new RemonteesViewModel(new ApparenceViewModel(null), new Dialogues(), "2.22.0", new ServiceRemontees(null));
        Assert.False(vm.Disponible);
        await vm.ActualiserAsync();
        Assert.False(vm.EnvoyerCommand.CanExecute(null));
    }

    [Fact]
    public void Nouvelles_comptees_depuis_la_derniere_visite()
    {
        var apparence = new ApparenceViewModel(null) { RemonteesVuesJusquA = new DateTime(2026, 11, 14) };
        var vm = new RemonteesViewModel(apparence, new Dialogues(), "2.22.0", new ServiceRemontees(null));
        vm.Afficher(new[]
        {
            new Remontee(1, "Bug", "Mois", "A", "", "", "", new DateTime(2026, 11, 10), new DateTime(2026, 11, 15), "recue", 0, "", ""),
            new Remontee(2, "Bug", "Mois", "B", "", "", "", new DateTime(2026, 11, 10), new DateTime(2026, 11, 12), "faite", 0, "", ""),
        });
        Assert.Equal("Remontées (1)", vm.TitreNavigation);
        Assert.Single(vm.Liste); // filtre « Ouvertes »
        vm.MarquerVues();
        Assert.Equal("Remontées", vm.TitreNavigation);
    }

    private sealed class Dialogues : IDialogues
    {
        public bool Confirmer(string titre, string message) => true;
        public void Erreur(string message) => throw new InvalidOperationException(message);
        public string? ChoisirFichierSauvegarde(string nomParDefaut) => null;
        public string? ChoisirFichierExport(string nomParDefaut) => null;
        public string? ChoisirFichierARestaurer() => null;
        public string? ChoisirReleve() => null;
        public void OuvrirDossier(string dossier) { }
    }
}
