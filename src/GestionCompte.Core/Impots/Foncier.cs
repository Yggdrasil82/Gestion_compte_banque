namespace GestionCompte.Core.Impots;

/// <summary>Une dépense de travaux d'un logement loué (réparation, entretien, amélioration).</summary>
public sealed class TravauxLogement
{
    public DateOnly? Date { get; set; }

    /// <summary>Artisan ou magasin.</summary>
    public string Entreprise { get; set; } = "";

    public string Description { get; set; } = "";

    public decimal Montant { get; set; }
}

/// <summary>
/// Un logement loué vide, pour la déclaration 2044 (régime réel) : loyers et charges déductibles de l'année.
/// </summary>
public sealed class LogementLoue
{
    public string Nom { get; set; } = "Logement";

    /// <summary>Loyers de l'année saisis ; null = loyers « location vide » des comptes (partagés entre les logements sans montant saisi).</summary>
    public decimal? Loyers { get; set; }

    /// <summary>Taxe foncière (sans la taxe d'enlèvement des ordures ménagères, non déductible).</summary>
    public decimal TaxeFonciere { get; set; }

    /// <summary>Assurance propriétaire non occupant, loyers impayés…</summary>
    public decimal Assurance { get; set; }

    /// <summary>Autres charges : copropriété non récupérable, honoraires de gestion ou d'agence, frais de procédure…</summary>
    public decimal AutresCharges { get; set; }

    /// <summary>Intérêts et assurance de l'emprunt saisis ; null = calculés à partir du prêt choisi.</summary>
    public decimal? InteretsEmprunt { get; set; }

    /// <summary>Prêt du module « Prêts » qui finance le logement (« Compte › Prêt »), ou null.</summary>
    public string? Pret { get; set; }

    public List<TravauxLogement> Travaux { get; set; } = new();
}

/// <summary>Montants d'un logement pour le calcul (loyers et intérêts déjà déterminés).</summary>
public sealed record LogementFiscal(string Nom, decimal Loyers, decimal TaxeFonciere, decimal Assurance, decimal AutresCharges,
    decimal Travaux, decimal Interets);

/// <summary>Résultat du régime réel (déclaration 2044) pour l'ensemble des logements loués vides du foyer.</summary>
/// <param name="FraisGestion">Forfait de 20 € par logement (frais de courrier, téléphone, déplacements…).</param>
/// <param name="Interets">Intérêts, assurance et frais de l'emprunt.</param>
/// <param name="Resultat">Loyers moins toutes les charges (négatif : déficit).</param>
/// <param name="Imposable">Revenu foncier imposable (0 en cas de déficit), après les déficits des années passées.</param>
/// <param name="DeficitImputable">Part du déficit déduite des autres revenus de l'année (10 700 € au plus, hors intérêts).</param>
/// <param name="DeficitReportable">Part du déficit reportée sur les loyers des 10 années suivantes.</param>
/// <param name="AnterieursUtilises">Déficits des années passées déduits cette année.</param>
public sealed record ResultatFoncier(
    decimal Loyers, decimal TaxeFonciere, decimal Assurance, decimal AutresCharges, decimal Travaux, decimal FraisGestion,
    decimal Interets, decimal Resultat, decimal Imposable, decimal DeficitImputable, decimal DeficitReportable, decimal AnterieursUtilises)
{
    /// <summary>Toutes les charges déduites (intérêts compris).</summary>
    public decimal Charges => TaxeFonciere + Assurance + AutresCharges + Travaux + FraisGestion + Interets;
}

/// <summary>Régime réel des revenus fonciers (notice de la déclaration 2044 et BOI-RFPI-BASE-30-20).</summary>
public static class CalculFoncier
{
    /// <summary>
    /// Loyers moins charges. Les loyers compensent d'abord les intérêts d'emprunt : la part du déficit due aux intérêts ne se reporte
    /// que sur les loyers des 10 années suivantes ; la part due aux autres charges se déduit du revenu global jusqu'au plafond.
    /// </summary>
    /// <param name="deficitsAnterieurs">Déficits fonciers des années passées pas encore utilisés.</param>
    public static ResultatFoncier Reel(ParametresImpot p, IEnumerable<LogementFiscal> logements, decimal deficitsAnterieurs = 0m)
    {
        ArgumentNullException.ThrowIfNull(p);
        var liste = logements.ToList();
        var loyers = liste.Sum(l => Math.Max(0, l.Loyers));
        var taxe = liste.Sum(l => Math.Max(0, l.TaxeFonciere));
        var assurance = liste.Sum(l => Math.Max(0, l.Assurance));
        var autres = liste.Sum(l => Math.Max(0, l.AutresCharges));
        var travaux = liste.Sum(l => Math.Max(0, l.Travaux));
        var gestion = liste.Count * Math.Max(0, p.FraisGestionFoncier);
        var interets = liste.Sum(l => Math.Max(0, l.Interets));
        var autresCharges = taxe + assurance + autres + travaux + gestion;

        var apresInterets = loyers - interets;
        var resultat = apresInterets - autresCharges;
        decimal imposable = 0, imputable = 0, reportable = 0, anterieurs = 0;
        if (resultat >= 0)
        {
            anterieurs = Math.Min(resultat, Math.Max(0, deficitsAnterieurs));
            imposable = resultat - anterieurs;
        }
        else
        {
            var deficitInterets = Math.Max(0, -apresInterets);
            var deficitAutres = -resultat - deficitInterets;
            imputable = Math.Min(deficitAutres, Math.Max(0, p.PlafondDeficitFoncier));
            reportable = deficitInterets + deficitAutres - imputable;
        }

        return new ResultatFoncier(loyers, taxe, assurance, autres, travaux, gestion, interets, resultat, imposable, imputable,
            reportable, anterieurs);
    }

    /// <summary>
    /// Loyers de chaque logement : le montant saisi, sinon une part égale des loyers des comptes qui restent
    /// (<paramref name="loyersComptes"/> moins les montants saisis).
    /// </summary>
    public static IReadOnlyList<decimal> RepartirLoyers(IReadOnlyList<decimal?> saisis, decimal loyersComptes)
    {
        var sansMontant = saisis.Count(s => s is null);
        var reste = Math.Max(0, loyersComptes - saisis.Sum(s => s ?? 0));
        var part = sansMontant == 0 ? 0 : Math.Round(reste / sansMontant, 2, MidpointRounding.AwayFromZero);
        return saisis.Select(s => s ?? part).ToList();
    }
}
