using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GestionCompte.Presentation;

/// <summary>Une remontée (bug ou amélioration), lue dans un ticket GitHub « Remontée : … ».</summary>
public sealed record Remontee(int Numero, string Type, string Ecran, string Titre, string Description, string Auteur,
    string Version, DateTime Le, DateTime ModifieeLe, string Statut, int Parties, string Reponse, string ReponduPar)
{
    public bool EstBug => Type == "Bug";

    public string LibelleStatut => ServiceRemontees.LibelleStatut(Statut);

    public string Entete
    {
        get
        {
            var morceaux = new List<string> { $"n°{Numero}", Le.ToString("dd/MM/yyyy à HH:mm", CultureInfo.GetCultureInfo("fr-FR")) };
            if (Auteur.Length > 0)
                morceaux.Add(Auteur);
            if (Ecran.Length > 0)
                morceaux.Add(Ecran);
            if (Version.Length > 0)
                morceaux.Add($"version {Version}");
            return string.Join(" · ", morceaux);
        }
    }

    public bool AUneCapture => Parties > 0;

    public bool AUneReponse => Reponse.Length > 0;

    public string EnteteReponse => ReponduPar.Length > 0 ? $"Réponse de {ReponduPar}" : "Réponse";
}

/// <summary>Zone noircie sur la capture, en proportion de l'image (0 à 1).</summary>
public sealed record ZoneMasquee(double X, double Y, double Largeur, double Hauteur);

/// <summary>Jeton GitHub des remontées, glissé chiffré dans l'exe par la compilation (secret JETON_REMONTEES).</summary>
public static class RemonteesIntegre
{
    /// <summary>Remplacé par la compilation GitHub (voir .github/workflows/build.yml).</summary>
    private const string Donnees = "__REMONTEES_INTEGRE__";

    private static readonly byte[] Cle = SHA256.HashData(Encoding.UTF8.GetBytes("Mon Budget - Remontées"));

    public static string? Jeton { get; } = Dechiffrer(Donnees);

    /// <summary>Même calcul que l'étape « Jeton des remontées » de la compilation.</summary>
    public static string Chiffrer(string jeton)
    {
        using var aes = Aes.Create();
        aes.Key = Cle;
        aes.GenerateIV();
        var chiffre = aes.EncryptCbc(Encoding.UTF8.GetBytes(jeton), aes.IV);
        return Convert.ToBase64String([.. aes.IV, .. chiffre]);
    }

    public static string? Dechiffrer(string donnees)
    {
        if (donnees.Length == 0 || donnees.StartsWith("__"))
            return null;
        try
        {
            var octets = Convert.FromBase64String(donnees);
            using var aes = Aes.Create();
            aes.Key = Cle;
            var jeton = Encoding.UTF8.GetString(aes.DecryptCbc(octets.AsSpan(16), octets.AsSpan(0, 16))).Trim();
            return jeton.Length > 0 ? jeton : null;
        }
        catch (Exception e) when (e is FormatException or CryptographicException or ArgumentException)
        {
            return null;
        }
    }
}

/// <summary>
/// Remontées (repris de FiberFox) : chaque remontée est un ticket du dépôt privé <see cref="Depot"/> :
/// titre « Remontée : Bug — titre », description puis bloc caché <c>&lt;!-- mon-budget-remontee {json} --&gt;</c>
/// (type, écran, titre, auteur, version, statut, parties, réponse). La capture (zones noircies) est un JPEG
/// découpé en commentaires <c>&lt;!-- mon-budget-capture i/n BASE64 --&gt;</c> (65 536 caractères au plus par
/// commentaire GitHub). Toutes les personnes voient tout et peuvent répondre, changer le statut, modifier ou supprimer.
/// </summary>
public sealed class ServiceRemontees
{
    public const string Depot = "Yggdrasil82/mon-budget-remontees";
    public const string Marqueur = "mon-budget-remontee";
    public const string MarqueurCapture = "mon-budget-capture";
    public const string PrefixeTitre = "Remontée : ";
    private const int TaillePartie = 60000;

    private static readonly Regex BlocRegex = new(@"<!--\s*" + Marqueur + @"\s*(\{.*?\})\s*-->", RegexOptions.Singleline);
    private static readonly Regex CaptureRegex = new(@"<!--\s*" + MarqueurCapture + @"\s+(\d+)/(\d+)\s+([A-Za-z0-9+/=\s]+?)\s*-->");

    private readonly HttpClient _http;
    private readonly string? _jeton;

    public ServiceRemontees(string? jeton, HttpClient? http = null)
    {
        _jeton = string.IsNullOrWhiteSpace(jeton) ? null : jeton.Trim();
        _http = http ?? Data.Reseau.Client(TimeSpan.FromSeconds(30));
    }

    public bool Disponible => _jeton is not null;

    private static string Issues => $"https://api.github.com/repos/{Depot}/issues";

    public static string LibelleStatut(string statut) => statut switch
    {
        "encours" => "En cours",
        "faite" => "Faite",
        "refusee" => "Pas retenue",
        _ => "Reçue",
    };

    /// <summary>Toutes les remontées (plus récentes d'abord).</summary>
    public async Task<IReadOnlyList<Remontee>> ListerAsync(CancellationToken annulation = default)
    {
        var liste = new List<Remontee>();
        for (var page = 1; page <= 20; page++)
        {
            var json = await LireAsync($"{Issues}?state=all&per_page=100&page={page}", annulation);
            var lues = LireListe(json, out var nombre);
            liste.AddRange(lues);
            if (nombre < 100)
                break;
        }
        return liste.OrderByDescending(r => r.Le).ToList();
    }

    /// <summary>Remontées d'une page de tickets GitHub (les autres tickets et les supprimées sont ignorés).</summary>
    public static IReadOnlyList<Remontee> LireListe(string json, out int nombreTickets)
    {
        using var document = JsonDocument.Parse(json);
        var tickets = document.RootElement.EnumerateArray().ToList();
        nombreTickets = tickets.Count;
        var liste = new List<Remontee>();
        foreach (var ticket in tickets)
            if (Lire(ticket) is { } remontee)
                liste.Add(remontee);
        return liste;
    }

    private static Remontee? Lire(JsonElement ticket)
    {
        if (ticket.TryGetProperty("pull_request", out _))
            return null;
        var titre = Texte(ticket, "title");
        if (!titre.StartsWith(PrefixeTitre, StringComparison.Ordinal))
            return null;
        var corps = Texte(ticket, "body");
        var bloc = BlocRegex.Match(corps);
        if (!bloc.Success)
            return null;
        try
        {
            using var donnees = JsonDocument.Parse(bloc.Groups[1].Value);
            var r = donnees.RootElement;
            var statut = Texte(r, "statut");
            if (statut == "supprimee")
                return null;
            var ferme = Texte(ticket, "state") == "closed";
            if (ferme && statut != "refusee")
                statut = "faite";
            else if (!ferme && statut is "faite" or "refusee")
                statut = "recue"; // rouvert à la main sur GitHub
            var parties = r.TryGetProperty("parties", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetInt32() : 0;
            var court = Texte(r, "titre");
            return new Remontee(ticket.GetProperty("number").GetInt32(), Texte(r, "type"), Texte(r, "ecran"),
                court.Length > 0 ? court : titre[PrefixeTitre.Length..], corps[..bloc.Index].Trim(), Texte(r, "auteur"),
                Texte(r, "version"), Date(ticket, "created_at"), Date(ticket, "updated_at"), statut, parties,
                Texte(r, "reponse"), Texte(r, "reponduPar"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string Texte(JsonElement e, string nom) =>
        e.TryGetProperty(nom, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static DateTime Date(JsonElement e, string nom) =>
        e.TryGetProperty(nom, out var v) && v.ValueKind == JsonValueKind.String && v.TryGetDateTime(out var d) ? d.ToLocalTime() : DateTime.MinValue;

    /// <summary>Corps d'un nouveau ticket : description puis bloc caché.</summary>
    public static string Corps(string description, string type, string ecran, string titre, string auteur, string version, int parties) =>
        description.Trim() + "\n\n<!-- " + Marqueur + "\n" + JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["type"] = type,
            ["ecran"] = ecran,
            ["titre"] = titre.Trim(),
            ["auteur"] = auteur.Trim(),
            ["version"] = version,
            ["statut"] = "recue",
            ["parties"] = parties,
            ["reponse"] = "",
            ["reponduPar"] = "",
        }) + "\n-->";

    /// <summary>Capture découpée en morceaux de commentaire.</summary>
    public static IReadOnlyList<string> Decouper(byte[] capture)
    {
        var b64 = Convert.ToBase64String(capture);
        var parties = new List<string>();
        for (var i = 0; i < b64.Length; i += TaillePartie)
            parties.Add(b64.Substring(i, Math.Min(TaillePartie, b64.Length - i)));
        return parties;
    }

    /// <summary>Envoie une remontée et sa capture (déjà masquée) ; renvoie son numéro et si la capture est complète.</summary>
    public async Task<(int Numero, bool CaptureComplete)> EnvoyerAsync(string type, string ecran, string titre, string description,
        string auteur, string version, byte[]? capture, CancellationToken annulation = default)
    {
        var parties = capture is { Length: > 0 } ? Decouper(capture) : Array.Empty<string>();
        var json = await EnvoyerJsonAsync(HttpMethod.Post, Issues, new Dictionary<string, object>
        {
            ["title"] = PrefixeTitre + type + " — " + titre.Trim(),
            ["body"] = Corps(description, type, ecran, titre, auteur, version, parties.Count),
        }, annulation);
        using var document = JsonDocument.Parse(json);
        var numero = document.RootElement.GetProperty("number").GetInt32();
        for (var i = 0; i < parties.Count; i++)
        {
            var texte = $"Capture d'écran, partie {i + 1} / {parties.Count} (lue par l'application).\n\n<!-- {MarqueurCapture} {i + 1}/{parties.Count}\n{parties[i]}\n-->";
            try
            {
                await EnvoyerJsonAsync(HttpMethod.Post, $"{Issues}/{numero}/comments", new Dictionary<string, object> { ["body"] = texte }, annulation);
            }
            catch (HttpRequestException)
            {
                return (numero, false);
            }
        }
        return (numero, true);
    }

    /// <summary>Capture recollée depuis les commentaires ; null si absente ou incomplète.</summary>
    public async Task<byte[]?> CaptureAsync(Remontee remontee, CancellationToken annulation = default)
    {
        if (remontee.Parties <= 0)
            return null;
        var morceaux = new Dictionary<int, string>();
        for (var page = 1; page <= 5 && morceaux.Count < remontee.Parties; page++)
        {
            var json = await LireAsync($"{Issues}/{remontee.Numero}/comments?per_page=100&page={page}", annulation);
            using var document = JsonDocument.Parse(json);
            var commentaires = document.RootElement.EnumerateArray().ToList();
            foreach (var commentaire in commentaires)
                foreach (var (numero, morceau) in MorceauxCapture(Texte(commentaire, "body")))
                    morceaux[numero] = morceau;
            if (commentaires.Count < 100)
                break;
        }
        return Recoller(morceaux, remontee.Parties);
    }

    public static IEnumerable<(int Numero, string Morceau)> MorceauxCapture(string commentaire)
    {
        foreach (Match m in CaptureRegex.Matches(commentaire))
            yield return (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Regex.Replace(m.Groups[3].Value, @"\s", ""));
    }

    public static byte[]? Recoller(IReadOnlyDictionary<int, string> morceaux, int parties)
    {
        if (parties <= 0 || Enumerable.Range(1, parties).Any(i => !morceaux.ContainsKey(i)))
            return null;
        try
        {
            return Convert.FromBase64String(string.Concat(Enumerable.Range(1, parties).Select(i => morceaux[i])));
        }
        catch (FormatException)
        {
            return null;
        }
    }

    /// <summary>Change le statut et la réponse (faite et pas retenue ferment le ticket).</summary>
    public Task MettreAJourAsync(Remontee remontee, string statut, string reponse, string auteur, CancellationToken annulation = default) =>
        PatcherAsync(remontee, d =>
        {
            d["statut"] = JsonSerializer.SerializeToElement(statut);
            var ancienne = d.TryGetValue("reponse", out var r) && r.ValueKind == JsonValueKind.String ? r.GetString() ?? "" : "";
            d["reponse"] = JsonSerializer.SerializeToElement(reponse.Trim());
            if (reponse.Trim() != ancienne.Trim())
                d["reponduPar"] = JsonSerializer.SerializeToElement(reponse.Trim().Length > 0 ? auteur.Trim() : "");
        }, null, null, statut is "faite" or "refusee" ? "closed" : "open", annulation);

    /// <summary>Nouveau titre et nouvelle description (capture et statut inchangés).</summary>
    public Task ModifierAsync(Remontee remontee, string titre, string description, CancellationToken annulation = default) =>
        PatcherAsync(remontee, d => d["titre"] = JsonSerializer.SerializeToElement(titre.Trim()), description.Trim(),
            PrefixeTitre + remontee.Type + " — " + titre.Trim(), null, annulation);

    /// <summary>Le jeton ne peut pas effacer un ticket : statut « supprimee » et ticket fermé (plus affiché).</summary>
    public Task SupprimerAsync(Remontee remontee, CancellationToken annulation = default) =>
        PatcherAsync(remontee, d => d["statut"] = JsonSerializer.SerializeToElement("supprimee"), null, null, "closed", annulation);

    /// <summary>Corps du ticket modifié : bloc relu sur GitHub, transformé, remis à sa place.</summary>
    public static string? Modifier(string corpsActuel, Action<Dictionary<string, JsonElement>> modifier, string? description)
    {
        var bloc = BlocRegex.Match(corpsActuel);
        if (!bloc.Success)
            return null;
        var donnees = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(bloc.Groups[1].Value) ?? new();
        modifier(donnees);
        var avant = description is null ? corpsActuel[..bloc.Index] : description + "\n\n";
        return avant + "<!-- " + Marqueur + "\n" + JsonSerializer.Serialize(donnees) + "\n-->" + corpsActuel[(bloc.Index + bloc.Length)..];
    }

    private async Task PatcherAsync(Remontee remontee, Action<Dictionary<string, JsonElement>> modifier, string? description,
        string? titreTicket, string? etat, CancellationToken annulation)
    {
        using var ticket = JsonDocument.Parse(await LireAsync($"{Issues}/{remontee.Numero}", annulation));
        var corps = Modifier(Texte(ticket.RootElement, "body"), modifier, description)
            ?? throw new FormatException("le ticket GitHub n'a plus le format d'une remontée.");
        var champs = new Dictionary<string, object> { ["body"] = corps };
        if (titreTicket is not null)
            champs["title"] = titreTicket;
        if (etat is not null)
            champs["state"] = etat;
        await EnvoyerJsonAsync(HttpMethod.Patch, $"{Issues}/{remontee.Numero}", champs, annulation);
    }

    private HttpRequestMessage Requete(HttpMethod methode, string adresse)
    {
        if (_jeton is null)
            throw new InvalidOperationException("Cette version ne peut pas envoyer de remontée (jeton absent).");
        var requete = new HttpRequestMessage(methode, adresse);
        requete.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _jeton);
        requete.Headers.UserAgent.Add(new ProductInfoHeaderValue("MonBudget", "1.0"));
        requete.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return requete;
    }

    private async Task<string> LireAsync(string adresse, CancellationToken annulation)
    {
        using var requete = Requete(HttpMethod.Get, adresse);
        using var reponse = await _http.SendAsync(requete, annulation);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadAsStringAsync(annulation);
    }

    private async Task<string> EnvoyerJsonAsync(HttpMethod methode, string adresse, object contenu, CancellationToken annulation)
    {
        using var requete = Requete(methode, adresse);
        requete.Content = JsonContent.Create(contenu);
        using var reponse = await _http.SendAsync(requete, annulation);
        await VerifierAsync(reponse);
        return await reponse.Content.ReadAsStringAsync(annulation);
    }

    private static Task VerifierAsync(HttpResponseMessage reponse)
    {
        if (reponse.IsSuccessStatusCode)
            return Task.CompletedTask;
        var code = (int)reponse.StatusCode;
        throw new HttpRequestException(code switch
        {
            401 => "GitHub refuse le jeton des remontées (expiré ou supprimé).",
            403 or 404 => $"GitHub refuse l'accès au dépôt des remontées (HTTP {code}).",
            _ => $"GitHub a répondu {code} ({reponse.ReasonPhrase}).",
        });
    }
}
