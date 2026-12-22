using System.Globalization;

namespace GestionCompte.Core;

/// <summary>Affichage et saisie des montants en euros, au format français.</summary>
public static class Montants
{
    public static readonly CultureInfo Francais = CultureInfo.GetCultureInfo("fr-FR");

    /// <summary>Ex. 1234.5 → « 1 234,50 ».</summary>
    public static string Formater(decimal montant) => montant.ToString("N2", Francais);

    /// <summary>
    /// Lit un montant saisi : « 12,50 », « 12.50 », « 1 234,56 € », « -3 »…
    /// Le dernier séparateur (virgule ou point) est pris comme séparateur décimal.
    /// Une saisie vide vaut 0. Un calcul (« 45,90+12 ») donne son résultat, arrondi au centime.
    /// </summary>
    public static bool TryLire(string? texte, out decimal montant)
    {
        montant = 0m;
        if (string.IsNullOrWhiteSpace(texte))
            return true;

        var nettoye = new string(texte.Where(c => !char.IsWhiteSpace(c) && c != '€').ToArray());
        if (nettoye.Length == 0)
            return false;

        var dernierSeparateur = nettoye.LastIndexOfAny(new[] { ',', '.' });
        if (dernierSeparateur >= 0)
        {
            var entier = nettoye[..dernierSeparateur].Replace(",", "").Replace(".", "");
            nettoye = entier + "." + nettoye[(dernierSeparateur + 1)..];
        }

        if (decimal.TryParse(nettoye, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out montant))
            return true;

        // Calcul tapé dans la case (« 45,90+12 », « 3*19,99 », « 80-10% ») : son résultat, arrondi au centime.
        if (Calcul.EstUnCalcul(texte) && Calcul.Evaluer(texte) is { } resultat)
        {
            montant = Math.Round(resultat, 2, MidpointRounding.AwayFromZero);
            return true;
        }
        montant = 0m;
        return false;
    }
}
