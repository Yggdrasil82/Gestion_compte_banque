using GestionCompte.Core.Modeles;

namespace GestionCompte.Core.Calculs;

public enum TypeLigne
{
    Revenu,
    Enveloppe,
    Operation,
}

/// <summary>Une ligne du tableau d'un mois, avec son solde courant.</summary>
public sealed record LigneCalculee(TypeLigne Type, string Libelle, decimal Debit, decimal Credit, decimal Solde);

/// <param name="Reste">Partie du budget pas encore dépensée, jamais négative.</param>
public sealed record EtatEnveloppe(string Nom, decimal Budget, decimal Depense, decimal Reste)
{
    public bool Depassee => Depense > Budget;
}

public sealed record ResultatMois(
    PeriodeMois Periode,
    decimal AncienSolde,
    decimal TotalRevenus,
    IReadOnlyList<LigneCalculee> Lignes,
    IReadOnlyList<EtatEnveloppe> Enveloppes)
{
    /// <summary>Ancien solde calculé (fin du mois précédent), même quand il a été corrigé à la main.</summary>
    public decimal AncienSoldeCalcule { get; init; } = AncienSolde;

    /// <summary>Vrai quand l'ancien solde a été saisi à la main.</summary>
    public bool AncienSoldeEstCorrige { get; init; }

    /// <summary>Ancien solde + revenus (« Solde : » dans Excel).</summary>
    public decimal SoldeDepart => AncienSolde + TotalRevenus;

    /// <summary>Solde prévisionnel de fin de mois (cellule K5 d'Excel).</summary>
    public decimal SoldeFinPrevisionnel => Lignes.Count == 0 ? SoldeDepart : Lignes[^1].Solde;

    /// <summary>Reste des enveloppes pas encore dépensé, compté comme dépensé dans la fin de mois.</summary>
    public decimal ReserveEnveloppes => Enveloppes.Sum(e => e.Reste);

    /// <summary>Fin de mois si le reste des enveloppes n'est pas dépensé (seules les dépenses déjà saisies comptent).</summary>
    public decimal SoldeFinSansEnveloppes => SoldeFinPrevisionnel + ReserveEnveloppes;

    /// <summary>Solde pointé : ancien solde, revenus reçus et opérations pointées (ce qui est passé en banque).</summary>
    public decimal SoldePointe { get; init; }
}

/// <summary>Calcule les soldes d'un mois, comme le faisaient les formules du fichier Excel.</summary>
public static class CalculateurMois
{
    /// <param name="ancienSolde">Solde de fin du mois précédent ; remplacé par l'ancien solde corrigé du mois s'il y en a un.</param>
    public static ResultatMois Calculer(MoisBudget mois, decimal ancienSolde)
    {
        ArgumentNullException.ThrowIfNull(mois);

        var ancienSoldeCalcule = ancienSolde;
        ancienSolde = mois.AncienSoldeCorrige ?? ancienSolde;

        var lignes = new List<LigneCalculee>();
        var solde = ancienSolde;

        foreach (var revenu in mois.Revenus)
        {
            solde += revenu.Montant;
            lignes.Add(new LigneCalculee(TypeLigne.Revenu, revenu.Nom, 0m, revenu.Montant, solde));
        }

        // Une enveloppe réserve la partie de son budget pas encore dépensée ;
        // les dépenses déjà saisies sont débitées plus bas, dans les opérations.
        var enveloppes = mois.Enveloppes.Select(e => EtatDe(e, mois.Operations)).ToList();
        foreach (var enveloppe in enveloppes)
        {
            solde -= enveloppe.Reste;
            lignes.Add(new LigneCalculee(TypeLigne.Enveloppe, enveloppe.Nom, enveloppe.Reste, 0m, solde));
        }

        foreach (var operation in mois.Operations)
        {
            solde += operation.Credit - operation.Debit;
            lignes.Add(new LigneCalculee(TypeLigne.Operation, operation.Libelle, operation.Debit, operation.Credit, solde));
        }

        return new ResultatMois(mois.Periode, ancienSolde, mois.Revenus.Sum(r => r.Montant), lignes, enveloppes)
        {
            AncienSoldeCalcule = ancienSoldeCalcule,
            AncienSoldeEstCorrige = mois.AncienSoldeCorrige is not null,
            SoldePointe = ancienSolde + mois.Revenus.Where(r => r.Recu).Sum(r => r.Montant)
                          + mois.Operations.Where(o => o.Pointee).Sum(o => o.Credit - o.Debit),
        };
    }

    private static EtatEnveloppe EtatDe(LigneEnveloppe enveloppe, IEnumerable<Operation> operations)
    {
        var depense = operations
            .Where(o => MemeNom(o.Enveloppe, enveloppe.Nom))
            .Sum(o => o.Debit - o.Credit);

        return new EtatEnveloppe(enveloppe.Nom, enveloppe.Budget, depense, Math.Max(0m, enveloppe.Budget - depense));
    }

    /// <summary>Noms identiques, sans tenir compte des majuscules ni des espaces autour.</summary>
    public static bool MemeNom(string? a, string? b) =>
        a is not null && b is not null && string.Equals(a.Trim(), b.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
