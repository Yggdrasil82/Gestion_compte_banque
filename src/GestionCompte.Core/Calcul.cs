using System.Globalization;

namespace GestionCompte.Core;

/// <summary>
/// Calcul tapé par l'utilisateur (calculatrice, case de montant) : + − × ÷, parenthèses et pourcentages, nombres au format
/// français (« 1 234,56 », « 12.5 »). « 100 + 20 % » vaut 120 et « 100 − 20 % » vaut 80, comme sur une calculatrice ;
/// « 200 × 15 % » vaut 30 et « 15 % » seul vaut 0,15.
/// </summary>
public static class Calcul
{
    /// <summary>Résultat du calcul, ou null si le texte n'est pas un calcul valide (ou divise par zéro).</summary>
    public static decimal? Evaluer(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte))
            return null;
        try
        {
            var lecteur = new Lecteur(texte);
            var (valeur, _) = lecteur.Somme();
            return lecteur.Fini ? valeur : null;
        }
        catch (Exception e) when (e is FormatException or DivideByZeroException or OverflowException)
        {
            return null;
        }
    }

    /// <summary>Le texte contient une opération (pas seulement un nombre, éventuellement signé).</summary>
    public static bool EstUnCalcul(string? texte)
    {
        if (string.IsNullOrWhiteSpace(texte))
            return false;
        var corps = texte.Trim().TrimStart('+', '-', '−');
        return corps.IndexOfAny(new[] { '+', '-', '−', '*', '×', 'x', 'X', '/', '÷', ':', '(', ')', '%' }) >= 0;
    }

    private sealed class Lecteur
    {
        private readonly string _texte;
        private int _position;

        public Lecteur(string texte) =>
            _texte = new string(texte.Where(c => !char.IsWhiteSpace(c) && c != '€' && c != '\u202F' && c != '\u00A0').ToArray());

        public bool Fini => _position >= _texte.Length;

        private char? Courant => _position < _texte.Length ? _texte[_position] : null;

        /// <summary>Addition et soustraction ; un terme en % s'applique au total de gauche.</summary>
        public (decimal Valeur, bool Pourcent) Somme()
        {
            var (gauche, pourcent) = Produit();
            while (Courant is '+' or '-' or '−')
            {
                var moins = Courant != '+';
                _position++;
                var (droite, droitePourcent) = Produit();
                if (droitePourcent)
                    droite = gauche * droite;
                gauche = moins ? gauche - droite : gauche + droite;
                pourcent = false;
            }
            return (gauche, pourcent);
        }

        private (decimal Valeur, bool Pourcent) Produit()
        {
            var (gauche, pourcent) = Facteur();
            while (Courant is '*' or '×' or 'x' or 'X' or '/' or '÷' or ':')
            {
                var diviser = Courant is '/' or '÷' or ':';
                _position++;
                var (droite, _) = Facteur();
                if (diviser && droite == 0)
                    throw new DivideByZeroException();
                gauche = diviser ? gauche / droite : gauche * droite;
                pourcent = false;
            }
            return (gauche, pourcent);
        }

        /// <summary>Nombre ou parenthèse, avec un signe devant et un % derrière (valeur déjà divisée par 100).</summary>
        private (decimal Valeur, bool Pourcent) Facteur()
        {
            if (Courant is '+' or '-' or '−')
            {
                var moins = Courant != '+';
                _position++;
                var (v, p) = Facteur();
                return (moins ? -v : v, p);
            }

            decimal valeur;
            if (Courant == '(')
            {
                _position++;
                (valeur, _) = Somme();
                if (Courant != ')')
                    throw new FormatException("Parenthèse non fermée.");
                _position++;
            }
            else
                valeur = Nombre();

            if (Courant == '%')
            {
                _position++;
                return (valeur / 100m, true);
            }
            return (valeur, false);
        }

        /// <summary>« 1234,56 », « 1.234,56 », « 12.5 » : le dernier séparateur est la virgule décimale.</summary>
        private decimal Nombre()
        {
            var debut = _position;
            while (Courant is { } c && (char.IsDigit(c) || c is ',' or '.'))
                _position++;
            var brut = _texte[debut.._position];
            if (brut.Length == 0 || !brut.Any(char.IsDigit))
                throw new FormatException("Nombre attendu.");
            var dernier = brut.LastIndexOfAny(new[] { ',', '.' });
            var normal = dernier < 0 ? brut : brut[..dernier].Replace(",", "").Replace(".", "") + "." + brut[(dernier + 1)..];
            return decimal.Parse(normal, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
        }
    }
}
