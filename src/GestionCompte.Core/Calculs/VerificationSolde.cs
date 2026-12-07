using GestionCompte.Core.Modeles;

namespace GestionCompte.Core.Calculs;

/// <summary>Une vérification du solde pointé, gardée dans l'historique du compte.</summary>
/// <param name="Le">Jour et heure de la vérification.</param>
/// <param name="DateSolde">Date du solde de l'extrait de compte.</param>
/// <param name="Origine">« OFX » (solde lu dans le relevé) ou « Saisi » (tapé à la main).</param>
public sealed record VerificationSolde(DateTime Le, DateOnly DateSolde, decimal SoldeBanque, decimal SoldeAppli, string Origine)
{
    /// <summary>Solde banque − solde pointé de l'application (0 = tout correspond).</summary>
    public decimal Ecart => SoldeBanque - SoldeAppli;
}

public enum GenreCause
{
    NonPointee,
    Doublon,
    MontantDifferent,
    SensInverse,
    Combinaison,
    PointeeApres,
    InversionChiffres,
}

/// <summary>Cause probable d'un écart.</summary>
/// <param name="Explique">La cause explique l'écart à elle seule (montant exact).</param>
/// <param name="Mois">Mois de l'opération concernée, pour y aller.</param>
public sealed record CauseEcart(GenreCause Genre, string Titre, string Detail, bool Explique, PeriodeMois? Mois);

/// <summary>Résultat d'une vérification : soldes, écart et causes probables (les plus sûres d'abord).</summary>
public sealed record ResultatVerification(DateOnly DateSolde, decimal SoldeBanque, decimal SoldeAppli, IReadOnlyList<CauseEcart> Causes,
    int PointeesApres)
{
    public decimal Ecart => SoldeBanque - SoldeAppli;
    public bool Concorde => Ecart == 0;
}

/// <summary>
/// Compare le solde d'un extrait de compte au solde pointé de l'application et cherche d'où vient l'écart.
/// </summary>
public static class VerificateurSolde
{
    /// <summary>Nombre d'opérations non pointées examinées pour les combinaisons (les plus récentes).</summary>
    public const int CandidatsCombinaison = 40;

    /// <summary>Mois examinés avant celui de l'extrait pour les causes (opérations non pointées, doublons…).</summary>
    public const int MoisExamines = 3;

    private sealed record Element(MoisBudget Mois, string Libelle, decimal Montant, bool Pointe, TraceImport? Trace, bool EstRevenu)
    {
        public DateOnly? Date => Trace?.DateReleve;
    }

    /// <summary>
    /// Solde pointé à une date : solde de départ + revenus reçus + opérations pointées des mois jusqu'à celui de la date.
    /// Une ligne importée compte selon sa date sur le relevé (rangée dans le mois suivant ou datée après l'extrait).
    /// </summary>
    public static decimal SoldePointeA(CompteBancaire compte, DateOnly date) =>
        compte.Configuration.SoldeInitial + Elements(compte).Where(e => e.Pointe && Compte(e, date)).Sum(e => e.Montant);

    public static ResultatVerification Verifier(CompteBancaire compte, decimal soldeBanque, DateOnly date)
    {
        ArgumentNullException.ThrowIfNull(compte);
        var elements = Elements(compte).ToList();
        var soldeAppli = compte.Configuration.SoldeInitial + elements.Where(e => e.Pointe && Compte(e, date)).Sum(e => e.Montant);
        var ecart = soldeBanque - soldeAppli;
        var periode = new PeriodeMois(date.Year, date.Month);
        var apres = elements.Count(e => e.Pointe && e.Date is { } d && d > date && e.Mois.Periode <= periode);
        if (ecart == 0)
            return new ResultatVerification(date, soldeBanque, soldeAppli, Array.Empty<CauseEcart>(), apres);

        var debut = periode;
        for (var i = 0; i < MoisExamines; i++)
            debut = debut.Precedent();
        var proches = elements.Where(e => e.Mois.Periode >= debut && e.Mois.Periode <= periode).ToList();
        var causes = new List<CauseEcart>();

        // 1. Non pointée du montant de l'écart : la banque l'a passée, pas l'application.
        foreach (var e in proches.Where(e => !e.Pointe && e.Montant == ecart))
            causes.Add(new CauseEcart(GenreCause.NonPointee, $"« {e.Libelle} » n'est pas pointée",
                $"{e.Mois.Periode.Libelle} : {Signe(e.Montant)} €, exactement l'écart. Si la banque l'a passée avant le {date:dd/MM/yyyy}, cochez-la.",
                true, e.Mois.Periode));

        // 2. Pointée deux fois : même montant, même mois (ou même ligne de relevé).
        var doublons = proches.Where(e => e.Pointe && Compte(e, date))
            .GroupBy(e => (e.Mois.Periode, e.Montant))
            .Where(g => g.Count() > 1)
            .ToList();
        foreach (var g in doublons)
        {
            var explique = -g.Key.Montant == ecart;
            var noms = string.Join(" et ", g.Select(e => $"« {e.Libelle} »").Distinct());
            if (!explique && !MemeLibelle(g))
                continue;
            causes.Add(new CauseEcart(GenreCause.Doublon, $"Pointée deux fois ? {noms}",
                $"{g.Key.Periode.Libelle} : {g.Count()} × {Signe(g.Key.Montant)} €." +
                (explique ? " En retirer une explique l'écart." : " Vérifiez qu'il ne s'agit pas de la même opération."),
                explique, g.Key.Periode));
        }

        // 3. Montant changé à la main après l'import (différent de la ligne du relevé).
        var differences = elements.Where(e => e.Pointe && Compte(e, date) && e.Trace is { } t && t.Montant != e.Montant).ToList();
        var totalDifferences = differences.Sum(e => e.Trace!.Montant - e.Montant);
        foreach (var e in differences)
        {
            var delta = e.Trace!.Montant - e.Montant;
            causes.Add(new CauseEcart(GenreCause.MontantDifferent, $"« {e.Libelle} » : montant différent du relevé",
                $"{e.Mois.Periode.Libelle} : {Signe(e.Montant)} € dans l'application, {Signe(e.Trace.Montant)} € sur le relevé ({e.Trace.LibelleBanque}).",
                delta == ecart || (differences.Count > 1 && totalDifferences == ecart), e.Mois.Periode));
        }

        // 4. Débit saisi en crédit (ou l'inverse) : l'écart vaut le double du montant.
        foreach (var e in proches.Where(e => e.Pointe && Compte(e, date) && !e.EstRevenu && -2 * e.Montant == ecart))
            causes.Add(new CauseEcart(GenreCause.SensInverse, $"« {e.Libelle} » dans le mauvais sens ?",
                $"{e.Mois.Periode.Libelle} : {Signe(e.Montant)} €. Saisie en {(e.Montant > 0 ? "crédit" : "débit")} au lieu d'un " +
                $"{(e.Montant > 0 ? "débit" : "crédit")}, elle fait un écart de {Signe(ecart)} €.", true, e.Mois.Periode));

        // 5. Deux ou trois non pointées dont la somme fait l'écart.
        if (!causes.Any(c => c.Explique))
            causes.AddRange(Combinaisons(proches.Where(e => !e.Pointe).Reverse().Take(CandidatsCombinaison).ToList(), ecart));

        // 6. Inversion de deux chiffres (45,90 tapé 49,50) : l'écart en centimes est un multiple de 9.
        if (!causes.Any(c => c.Explique) && decimal.Round(ecart * 100) % 9 == 0)
            causes.Add(new CauseEcart(GenreCause.InversionChiffres, "Deux chiffres inversés ?",
                $"L'écart de {Signe(ecart)} € est un multiple de 9 : c'est souvent un montant tapé avec deux chiffres inversés " +
                "(par exemple 45,90 au lieu de 49,50). Comparez les montants saisis à la main avec l'extrait.", false, null));

        if (apres > 0)
            causes.Add(new CauseEcart(GenreCause.PointeeApres, $"{apres} opération(s) du relevé datée(s) après le {date:dd/MM/yyyy}",
                "Elles sont pointées mais ne comptent pas dans ce solde (la banque ne les avait pas encore passées).", false, periode));

        var ordonnees = causes.OrderByDescending(c => c.Explique).ToList();
        return new ResultatVerification(date, soldeBanque, soldeAppli, ordonnees, apres);
    }

    private static IEnumerable<CauseEcart> Combinaisons(List<Element> candidats, decimal ecart)
    {
        var trouvees = 0;
        for (var i = 0; i < candidats.Count && trouvees < 3; i++)
        for (var j = i + 1; j < candidats.Count && trouvees < 3; j++)
        {
            if (candidats[i].Montant + candidats[j].Montant == ecart)
            {
                trouvees++;
                yield return Combinaison(new[] { candidats[i], candidats[j] }, ecart);
                continue;
            }
            for (var k = j + 1; k < candidats.Count && trouvees < 3; k++)
            {
                if (candidats[i].Montant + candidats[j].Montant + candidats[k].Montant != ecart)
                    continue;
                trouvees++;
                yield return Combinaison(new[] { candidats[i], candidats[j], candidats[k] }, ecart);
            }
        }
    }

    private static CauseEcart Combinaison(Element[] elements, decimal ecart) =>
        new(GenreCause.Combinaison, $"{elements.Length} opérations non pointées font l'écart",
            string.Join(" + ", elements.Select(e => $"« {e.Libelle} » ({e.Mois.Periode.Libelle}, {Signe(e.Montant)} €)")) +
            $" = {Signe(ecart)} €. Si la banque les a passées, cochez-les.",
            true, elements[0].Mois.Periode);

    private static bool MemeLibelle(IEnumerable<Element> groupe) =>
        groupe.Select(e => e.Libelle.Trim().ToUpperInvariant()).Distinct().Count() == 1;

    /// <summary>L'élément compte dans le solde à cette date : selon sa date sur le relevé s'il a été importé, sinon selon son mois.</summary>
    private static bool Compte(Element e, DateOnly date) =>
        e.Date is { } d ? d <= date : e.Mois.Periode <= new PeriodeMois(date.Year, date.Month);

    private static IEnumerable<Element> Elements(CompteBancaire compte) =>
        compte.Mois.SelectMany(m =>
            m.Revenus.Select(r => new Element(m, r.Nom, r.Montant, r.Recu, r.Trace, true))
                .Concat(m.Operations.Select(o => new Element(m, o.Libelle, o.Credit - o.Debit, o.Pointee, o.Trace, false))));

    private static string Signe(decimal montant) => (montant > 0 ? "+" : montant < 0 ? "−" : "") + Montants.Formater(Math.Abs(montant));
}
