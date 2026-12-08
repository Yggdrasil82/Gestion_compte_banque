using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace GestionCompte.App;

/// <summary>
/// Bulles d'aide (2.24.0, reprise de FiberFox) : un bouton sans info-bulle en reçoit une d'après son texte,
/// quand ce texte est connu. Les boutons qui ont déjà leur info-bulle ne sont pas touchés.
/// </summary>
public static class Bulles
{
    /// <summary>Texte du bouton → info-bulle.</summary>
    public static readonly IReadOnlyDictionary<string, string> Textes = new Dictionary<string, string>
    {
        // Barre de gauche
        ["Importer un relevé…"] = "Choisir un relevé OFX ou QIF téléchargé sur le site de la banque, voir l'aperçu, puis pointer les opérations",
        ["Vérifier le solde…"] = "Comparer le solde d'un extrait de compte au solde pointé et trouver la cause d'un écart",
        ["Enregistrer une copie…"] = "Sauvegarder le compte ouvert dans un fichier",
        ["Restaurer une sauvegarde…"] = "Reprendre le compte ouvert depuis une sauvegarde (le contenu actuel est remplacé)",
        ["Ouvrir le dossier"] = "Ouvrir dans l'Explorateur le dossier où sont rangées les données",
        ["Réinitialiser…"] = "Effacer les mois, ou tout, pour repartir de zéro (une confirmation est demandée)",

        // Mois
        ["Ajouter une opération"] = "Ajouter une ligne d'opération au mois affiché",
        ["Ajouter"] = "Ajouter une ligne",
        ["Personnaliser"] = "Déplacer ou masquer les modules de l'écran et choisir les colonnes affichées",
        ["Revenir à l'affichage d'origine"] = "Remettre les modules, les chiffres et les colonnes comme au départ",
        ["Terminé"] = "Fermer le réglage de l'écran",

        // Import et vérification
        ["Valider l'import"] = "Enregistrer les lignes cochées dans les mois choisis",
        ["Vérifier"] = "Comparer le solde de l'extrait au solde pointé à la même date",

        // Aide au budget
        ["Appliquer à la configuration…"] = "Reporter les montants simulés dans la configuration (une confirmation est demandée)",
        ["Réinitialiser"] = "Revenir aux montants actuels",

        // Assistant
        ["Demander"] = "Envoyer la question aux IA cochées",
        ["Actualiser le résumé"] = "Recalculer le résumé chiffré envoyé avec la question",

        // Achats
        ["Ajouter un site…"] = "Ajouter un site à la liste ouverte par « Ouvrir sur les sites »",
        ["Liste d'origine"] = "Remettre la liste des sites proposée au départ",
        ["Prix cible…"] = "Choisir le prix en dessous duquel l'achat devient intéressant",
        ["Prévoir l'achat"] = "Ajouter la dépense au prévisionnel",
        ["Suivre le prix"] = "Ajouter le produit aux prix suivis, avec son historique",

        // Bourse
        ["Importer l'export de Trade Republic"] = "Choisir le fichier .csv « Export des transactions » de Trade Republic ; seules les nouvelles opérations sont ajoutées",
        ["Partager avec Fortunix"] = "Partager le portefeuille avec l'application Fortunix, dans un fichier chiffré par mot de passe",
        ["Régler la veille"] = "Indiquer le dépôt GitHub de la veille marchés et sa clé en lecture seule",
        ["Tout afficher"] = "Retirer le filtre et afficher toutes les opérations",

        // Configuration
        ["Changer le mot de passe…"] = "Choisir un nouveau mot de passe ; la clé de secours reste la même",
        ["Connecter…"] = "Connecter le compte Google (Drive, envoi de mails, contacts)",
        ["Déconnecter"] = "Déconnecter le compte Google de ce PC",
        ["Préparer une clé USB…"] = "Copier l'application sur une clé USB : elle ouvrira vos données de Google Drive sur n'importe quel PC",
        ["Rechercher une mise à jour"] = "Vérifier s'il existe une nouvelle version ; vos données ne sont pas touchées",
        ["Remettre les données sur ce PC…"] = "Recopier les données de Google Drive sur ce PC (l'ancien contenu est renommé, pas effacé)",
        ["Retirer"] = "Retirer la clé de ce PC",
        ["Saisir la clé…"] = "Coller la clé gratuite de cette IA ; elle est chiffrée par Windows",
        ["Stocker mes données dans Google Drive…"] = "Mettre les données dans Google Drive, chiffrées avec votre mot de passe",

        // Crédits
        ["Ajouter au prévisionnel"] = "Ajouter les échéances de la simulation au prévisionnel",
        ["Créer la simulation"] = "Créer une simulation avec ce montant",

        // Documents
        ["Supprimer"] = "Supprimer l'élément choisi (une confirmation est demandée)",
        ["Verrouiller"] = "Refermer le document protégé : le mot de passe sera redemandé",

        // Lettres
        ["Enregistrer en PDF"] = "Enregistrer la lettre en PDF",
        ["Enregistrer en Word"] = "Enregistrer la lettre en document Word",
        ["Garder cette version"] = "Reprendre cette version dans la lettre",
        ["Garder dans « Mes lettres »"] = "Garder la lettre pour la retrouver plus tard",
        ["Reprendre"] = "Rouvrir cet élément pour le réutiliser",

        // Mail
        ["Ajouter…"] = "Ajouter un contact au carnet d'adresses",
        ["Autre fichier…"] = "Joindre un fichier du PC",
        ["Connecter le compte Google…"] = "Connecter le compte Google pour envoyer avec Gmail",
        ["Envoyer"] = "Envoyer le mail",
        ["Modifier…"] = "Modifier le contact choisi",
        ["Régler le serveur d'envoi…"] = "Régler une autre messagerie (Orange, Free…) pour envoyer sans Gmail",
        ["Vider"] = "Tout effacer (une confirmation est demandée)",

        // Remontées
        ["Annuler"] = "Abandonner sans enregistrer",
        ["Envoyer la remontée"] = "Envoyer le bug ou l'amélioration, avec la capture si elle est jointe",
        ["↺ Rouvrir"] = "Remettre la remontée en cours",
        ["⏳ En cours"] = "Marquer la remontée comme en cours",
        ["⛔ Pas retenue"] = "Marquer la remontée comme pas retenue",
        ["✅ Faite"] = "Marquer la remontée comme faite",
        ["✏ Modifier"] = "Modifier le titre et la description",
        ["✓ Enregistrer"] = "Enregistrer les modifications",
        ["✕ Retirer la capture"] = "Ne plus joindre de capture",
        ["💬 Enregistrer la réponse"] = "Enregistrer la réponse à la remontée",
        ["📁 Fichier…"] = "Joindre une image du PC",
        ["🗑 Supprimer"] = "Supprimer la remontée (une confirmation est demandée)",
        ["🧽 Effacer les zones"] = "Retirer les rectangles noirs tracés sur la capture",
    };

    /// <summary>Branche les bulles sur tous les boutons de l'application (au démarrage).</summary>
    public static void Activer() =>
        EventManager.RegisterClassHandler(typeof(ButtonBase), FrameworkElement.LoadedEvent, new RoutedEventHandler(Charge));

    private static void Charge(object sender, RoutedEventArgs e)
    {
        if (sender is not ButtonBase bouton || bouton.ToolTip is not null)
            return;
        var texte = TexteDe(bouton);
        if (texte is not null && Textes.TryGetValue(texte, out var bulle) && bulle != texte)
            bouton.ToolTip = bulle;
    }

    /// <summary>Texte affiché sur le bouton (hors icône).</summary>
    public static string? TexteDe(ButtonBase bouton)
    {
        if (bouton.Content is string s)
            return s.Trim();
        var icone = bouton.TryFindResource("Icone") as Style;
        string? trouve = null;
        void Chercher(DependencyObject o)
        {
            var n = VisualTreeHelper.GetChildrenCount(o);
            for (var i = 0; i < n && trouve is null; i++)
            {
                var enfant = VisualTreeHelper.GetChild(o, i);
                if (enfant is TextBlock t && !ReferenceEquals(t.Style, icone) && !string.IsNullOrWhiteSpace(t.Text))
                {
                    trouve = t.Text.Trim();
                    return;
                }
                Chercher(enfant);
            }
        }
        Chercher(bouton);
        return trouve;
    }
}
