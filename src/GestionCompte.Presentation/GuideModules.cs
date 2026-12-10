namespace GestionCompte.Presentation;

/// <summary>
/// Textes de la visite guidée de chaque écran (2.24.0) : une présentation de l'écran, puis un texte par
/// carte, retrouvée par son titre. Les cartes sans texte ne sont pas montrées.
/// </summary>
public static class GuideModules
{
    /// <summary>Titre donné à la barre colorée du haut de chaque écran.</summary>
    public const string Bandeau = "Barre du haut";

    /// <summary>Carte de présentation de chaque écran (nom de l'écran → texte).</summary>
    public static readonly IReadOnlyDictionary<string, string> Presentations = new Dictionary<string, string>
    {
        ["Mois"] = "L'écran principal : un mois à la fois, avec son solde calculé ligne par ligne. Vous y cochez les revenus reçus, suivez les enveloppes et pointez les opérations qui apparaissent sur le relevé.",
        ["Prévisionnel"] = "Les mois à venir simulés avec votre configuration et vos opérations prévues : solde de fin de mois, alerte découvert, point le plus bas et date d'atteinte de vos objectifs.",
        ["Aide au budget"] = "Des conseils calculés sur votre PC à partir de la configuration et des mois passés : alertes, règle 50 / 30 / 20, analyse des charges, enveloppes, objectifs et simulateur.",
        ["Configuration"] = "Les réglages du compte ouvert et du PC. Les montants saisis ici servent pour chaque nouveau mois. Un clic sur le titre d'une carte la réduit ou la rouvre.",
        ["Import d'un relevé"] = "L'aperçu d'un relevé OFX ou QIF avant de l'importer : chaque ligne est rapprochée d'une opération prévue, ajustée, ou ajoutée au mois. Rien n'est modifié avant « Importer ».",
        ["Vue d'ensemble"] = "Tous vos comptes réunis : solde de fin de mois de chacun, évolution, point le plus bas et total sur 12 mois.",
        ["Crédits"] = "Simuler et comparer des crédits (immobilier, auto, consommation), connaître les taux du moment, puis ajouter les échéances au prévisionnel.",
        ["Bilan"] = "Le bilan d'une année, ou des 12 derniers mois, comparé à la même période un an plus tôt, avec des pistes d'économie chiffrées.",
        ["Documents"] = "Le coffre des papiers importants, commun à tous les comptes, avec les échéances à surveiller (passeport, assurance, contrôle technique…).",
        ["Mail"] = "Envoyer un mail avec des pièces jointes du coffre ou du bilan, sans ouvrir de messagerie, avec un carnet d'adresses.",
        ["Achats"] = "Trouver le meilleur prix d'un produit avec les IA, puis suivre son prix dans le temps. Seul le nom du produit est envoyé.",
        ["Lettres"] = "Des lettres types rédigées par les IA (résiliation, réclamation, garantie…). Vos nom et adresse ne sont jamais envoyés : l'application les ajoute elle-même.",
        ["Assistant"] = "Poser une question sur son budget aux IA. Seul un résumé chiffré est envoyé, et l'assistant ne modifie jamais votre budget.",
        ["Prêts"] = "Vos prêts en cours : tableau d'amortissement, capital restant dû et simulation de remboursement anticipé. Survolez un chiffre pour voir son calcul.",
        ["Bourse"] = "Vos placements Trade Republic (PEA et compte-titres) : titres, prix de revient, plus-values, cours, veille marchés et aide à la décision. Chiffres indicatifs.",
        ["Impôts"] = "Une estimation de l'impôt sur les revenus de l'année, calculée à partir de tous vos comptes, avec des pistes chiffrées pour payer moins.",
        ["Remontées"] = "Signaler un bug ou proposer une amélioration, avec une capture aux zones sensibles noircies, puis suivre la réponse.",
        ["Vérification du solde"] = "Comparer le solde d'un extrait de compte au solde pointé de l'application, et trouver la cause d'un écart.",
        ["Aide (manuel)"] = "Le manuel d'utilisation, chapitre par chapitre, avec une recherche.",
    };

    /// <summary>Textes des cartes : « écran|titre » pour un titre propre à un écran, sinon le titre seul.</summary>
    private static readonly Dictionary<string, string> Textes = new()
    {
        // Mois
        ["Mois|" + Bandeau] = "Les flèches et la liste changent de mois, « Aujourd'hui » revient au mois en cours. « Relevé » importe un relevé, « Vérifier le solde » compare à un extrait de compte, « Appliquer la configuration » reprend les montants de Configuration, « Excel » exporte, et le bouton blanc crée le mois suivant.",
        ["Revenus du mois"] = "Les revenus attendus ce mois-ci. Cochez « Reçu » quand l'argent est arrivé sur le compte.",
        ["Mois|Enveloppes"] = "Les budgets de dépenses (courses, carburant…) : budget, déjà dépensé et reste. Le reste est réservé dans le solde.",
        ["Opérations"] = "Les opérations du mois. Cochez « Pointé » quand l'opération apparaît sur le relevé ; la ligne passe en vert. Choisissez une enveloppe, une catégorie, un compte cumulé ou un virement vers un autre compte. La souris sur une ligne dit d'où vient son pointage.",
        ["Détail du solde"] = "Le calcul du solde : ancien solde + revenus, puis réservé, débits et crédits jusqu'à la fin du mois. Un clic sur l'ancien solde permet de le corriger s'il y a un décalage avec la banque.",
        ["Mois|Comptes cumulés"] = "Le total depuis le début de chaque compte cumulé (épargne, remboursements) et l'objectif restant.",
        ["Personnaliser"] = "Vue épurée : filtrez les opérations (à pointer, pointées, toutes). « Personnaliser » permet de déplacer ou masquer les modules et de choisir les colonnes.",
        ["Personnaliser l'écran du mois"] = "Faites glisser un module par sa barre vers l'autre colonne ou une autre place, « Masquer » le retire, et les cases choisissent les chiffres et les colonnes affichés.",

        // Prévisionnel
        ["Prévisionnel|" + Bandeau] = "En haut à droite, la durée de la prévision (12 mois par défaut). La prévision commence au mois suivant le mois en cours.",
        ["Solde de fin de mois"] = "Le graphique du solde de fin de mois : trait plein pour le réel, pointillé pour le prévu, point rouge en cas de découvert.",
        ["Objectifs et remboursements"] = "La date à laquelle chaque compte cumulé atteindra son objectif.",
        ["Prévisionnel|Mois par mois"] = "Le détail de chaque mois prévu : revenus, dépenses et solde. « Alerte découvert » prévient si un mois passe sous zéro.",
        ["Opérations ponctuelles prévues"] = "Vacances, prime, taxe foncière… Elles sont comptées dans la prévision et ajoutées au mois quand vous le créez.",

        // Aide au budget
        ["Alertes"] = "Les points à surveiller : dépenses essentielles trop élevées, épargne faible…",
        ["Répartition 50 / 30 / 20"] = "Vos dépenses réparties en essentiel, confort et épargne, comparées à la règle courante. La catégorie de chaque charge se choisit dans Configuration.",
        ["Analyse des charges"] = "Le coût de vos charges par mois et par an, leur part des revenus, et les familles à regarder (plusieurs assurances, plusieurs forfaits…).",
        ["Suivi réel des enveloppes"] = "La dépense moyenne des derniers mois pour chaque enveloppe, avec un bouton pour ajuster le budget en un clic.",
        ["Objectifs d'épargne"] = "Montant, date visée, mensualité nécessaire et statut « Tenable » ou non. Les flèches changent la priorité d'un objectif.",
        ["Simulateur « Et si… ? »"] = "Décochez une charge ou changez un montant pour voir le gain par mois et le solde dans 12 mois. Rien ne change tant que vous n'appliquez pas.",

        // Configuration
        ["Démarrage"] = "Le premier mois géré et le solde du compte au départ.",
        ["Charges"] = "Les débits ajoutés à chaque nouveau mois : montant, catégorie, fréquence, compte cumulé, catégorie d'opération et virement vers un autre compte.",
        ["Revenus"] = "Les montants habituels de vos revenus (salaire, CAF…), repris à chaque nouveau mois.",
        ["Configuration|Enveloppes"] = "Les budgets de dépenses (courses, carburant) et leur catégorie.",
        ["Configuration|Comptes cumulés"] = "Épargne, remboursements… avec un objectif facultatif.",
        ["Catégories d'opérations"] = "Nom et couleur des catégories ; l'ordre de la liste est l'ordre des groupes dans le mois.",
        ["Règles de classement"] = "Mot-clé du libellé → enveloppe : utilisées à l'import des relevés pour ranger les nouvelles dépenses.",
        ["Modules"] = "Afficher ou masquer les modules et changer leur ordre dans la barre de gauche. Vos données restent conservées même si un module est masqué.",
        ["Mises à jour"] = "La version installée et « Rechercher une mise à jour ». Vos données ne sont pas touchées par une mise à jour.",
        ["Compte Google"] = "La connexion au compte Google (Drive, envoi de mails, contacts) : Connecter, Reconnecter ou Déconnecter.",
        ["Stockage des données"] = "Données sur ce PC, ou dans Google Drive, chiffrées avec votre mot de passe. Sauvegardes et restauration.",
        ["Intelligence artificielle"] = "Une case pour couper tout envoi aux IA, et les clés Gemini, Groq et Mistral, chiffrées par Windows.",

        // Import
        ["Import d'un relevé|" + Bandeau] = "Le fichier lu, le compte et les boutons « Importer » et « Annuler ». Rien n'est modifié avant « Importer ».",
        ["Opérations du relevé"] = "Chaque ligne du relevé : Rapprochée (opération prévue pointée), Montant ajusté, Revenu reçu ou Nouvelle. Décochez une ligne pour l'ignorer ; la colonne « Mois » choisit le mois d'une opération.",

        // Vue d'ensemble
        ["Vos comptes"] = "Chaque compte avec son solde de fin de mois, son évolution et son point le plus bas.",
        ["Total de tous les comptes, fin de mois"] = "Le total de tous vos comptes sur 12 mois. Un virement entre deux de vos comptes ne compte qu'une fois.",

        // Crédits
        ["Simulation de crédit"] = "« + » ajoute une simulation : montant, taux, durée, assurance. Mensualité, coût total, taux d'endettement et tableau d'amortissement se calculent aussitôt ; « Ajouter au prévisionnel » reprend les échéances.",
        ["Taux du moment"] = "Les IA cherchent les taux bas, moyens et hauts, le taux d'usure et l'assurance. Seule la catégorie de crédit est envoyée.",

        // Bilan
        ["Bilan|" + Bandeau] = "Le choix de la période (une année ou les 12 derniers mois), puis « Excel », « PDF » et « Envoyer » pour enregistrer ou envoyer le bilan.",
        ["Bilan|Mois par mois"] = "Revenus, dépenses et épargne de chaque mois, en barres.",
        ["Postes de dépenses"] = "Vos dépenses du plus gros poste au plus petit, avec la part des revenus et l'évolution sur un an.",
        ["Pistes d'économie"] = "Postes en hausse, enveloppe trop large ou dépassée, abonnements à vérifier, charges à regrouper, avec le gain estimé par an.",

        // Documents
        ["Documents|" + Bandeau] = "« Ajouter un document » : nom, catégorie, date, échéance et nombre de jours pour être prévenu.",
        ["Échéances à surveiller"] = "Les documents dont l'échéance approche ou est passée. Le nombre de rappels s'affiche aussi dans la barre de gauche.",
        ["Liste des documents"] = "Tous les documents du coffre, rangés par catégorie. Choisissez-en un pour voir sa fiche.",
        ["Fiche du document"] = "Le détail du document choisi : fichier, échéance, charge liée (contrat d'assurance) et notes.",
        ["Emplacement des documents"] = "Ce PC, un dossier synchronisé, ou Google Drive en direct pour retrouver les documents sur un autre PC.",
        ["Protection"] = "Un mot de passe facultatif pour protéger le document, avec une clé de secours à noter.",

        // Mail
        ["Nouveau mail"] = "Destinataires, objet, texte et pièces jointes (documents du coffre, bilan en PDF, autre fichier). Envoi par Gmail ou par une autre messagerie réglée avec « Régler le serveur d'envoi… ».",
        ["Carnet d'adresses"] = "Vos contacts : « Ajouter… », « Modifier… », « Importer de Google ». Double-clic ou « Écrire » ajoute le contact aux destinataires.",
        ["Mails envoyés"] = "L'historique des envois. « Reprendre » renvoie un mail semblable, « Vider » efface l'historique.",

        // Achats
        ["Achats|" + Bandeau] = "Tapez le produit puis « Chercher le meilleur prix ». « Ouvrir sur les sites » lance la recherche sur chaque site de la liste.",
        ["Offres trouvées"] = "Les prix trouvés par les IA, relus sur les pages quand c'est possible (« prix vérifié » ou « à vérifier »). « Suivre le prix » et « Prévoir l'achat » sont proposés pour chaque offre.",
        ["Prix suivis"] = "Les produits suivis avec un prix cible et l'historique. « Relire les prix » les met à jour.",
        ["Sites de recherche"] = "Les sites ouverts par « Ouvrir sur les sites ». Vous pouvez en ajouter ou en retirer.",

        // Lettres
        ["Lettres|" + Bandeau] = "Le modèle de lettre (résiliation, contestation de frais, réclamation, lettre libre…) et les IA utilisées.",
        ["Informations"] = "Les informations de la lettre, puis « Rédiger avec les IA ». « Mes coordonnées… » ne sont jamais envoyées aux IA.",
        ["Versions proposées"] = "Une version par IA. « Garder cette version » la reprend dans la lettre.",
        ["Lettre"] = "La lettre à relire et corriger, puis « Enregistrer en PDF », « Enregistrer en Word », « Envoyer par mail » ou « Garder dans Mes lettres ».",
        ["Mes lettres"] = "Les lettres gardées, à rouvrir ou à supprimer.",

        // Assistant
        ["Assistant|" + Bandeau] = "Les IA à interroger (Gemini, Groq, Mistral), cochées en haut.",
        ["Conversation"] = "Tapez une question ou cliquez sur une question proposée, puis « Demander ». La conversation n'est pas enregistrée ; « Effacer » la vide.",
        ["Ce qui est envoyé"] = "Le résumé chiffré envoyé avec la question, seulement si la case est cochée. Ni libellés d'opérations, ni numéro de compte, ni nom.",

        // Prêts
        ["Mes prêts"] = "« + » ajoute un prêt : nom, montant emprunté, taux nominal hors assurance et mois de la 1re échéance, tels que sur l'offre. La durée se change dans la liste.",
        ["Paliers"] = "Nombre de mois et échéance hors assurance de chaque palier (un seul pour un prêt classique). « Calculer le dernier palier » trouve l'échéance qui solde le prêt.",
        ["Remboursement anticipé : conditions de l'offre"] = "Recopiez les conditions de l'offre. Par défaut, le maximum légal : 6 mois d'intérêts plafonnés à 3 % du capital remboursé. Cochez « Aucune indemnité » pour un PTZ.",
        ["Tableau d'amortissement"] = "Une ligne par échéance, ouverte sur le mois en cours : intérêts = capital restant dû × taux ÷ 12, capital = échéance − intérêts. Survolez une ligne pour son calcul.",
        ["Simuler un remboursement anticipé"] = "Choisissez le montant et le mois : l'application compare « Réduire la durée » et « Réduire la mensualité », indemnité déduite. Simulation indicative.",

        // Bourse
        ["Importer vos placements"] = "Importez l'export des transactions de Trade Republic (fichier .csv « Depuis le début »). Seules les nouvelles opérations sont ajoutées.",
        ["Veille marchés"] = "Un point quotidien de la presse économique : score de risque, tendance, résumé et détail par facteur. C'est un indicateur, pas un conseil.",
        ["Fortunix (téléphone)"] = "Partage le portefeuille (titres, secteurs, valeurs, sans opération bancaire) avec l'application Fortunix, dans un fichier chiffré par mot de passe.",
        ["Aide à la décision"] = "Des constats sur tout le portefeuille : poids des frais, concentration, PEA ou compte-titres, fiscalité de l'année. Pas des conseils d'achat ou de vente.",
        ["Mes titres"] = "Les titres détenus, compte-titres puis PEA : quantité, prix de revient, dernier cours, plus-value et part. Double-clic sur un cours pour le saisir.",
        ["Titres vendus"] = "Chaque titre entièrement vendu : ce qui a été acheté, les dividendes nets, ce qui a été vendu et le gain.",
        ["Bilan par titre"] = "La même ligne pour les titres encore détenus, avec leur secteur. Un clic sur une ligne limite l'historique à ce titre.",
        ["Historique"] = "Les opérations importées (achats, ventes, dividendes, versements).",
        ["Idées d'investissement"] = "Des titres à surveiller avant de les acheter, avec un secteur, une note et le cours du jour.",
        ["Simulateur d'achat"] = "Coût total d'un achat (courtage, taxe sur les transactions), revente souhaitée et gain net après impôt.",
        ["Répartition par secteur"] = "La valeur des titres par secteur, avec une alerte si un secteur d'actions dépasse 40 %.",

        // Impôts
        ["Revenus de l'année"] = "Chaque revenu des comptes repris sur l'année, avec la façon dont il est imposé (salaire, loyer, non imposable). Saisissez le net imposable de décembre pour être exact.",
        ["Revenus fonciers : déclaration 2044"] = "Vos logements loués vides, leurs charges, les intérêts du prêt et les travaux (une ligne par facture), puis le comparatif micro-foncier / régime réel et le régime retenu.",
        ["Votre foyer"] = "Situation, nombre de parts, taux de prélèvement à la source, dons, emploi à domicile, versements PER.",
        ["Détail du calcul"] = "Le calcul pas à pas : abattements, barème par part, quotient familial, décote, réductions, et le reste à payer ou à rembourser.",
        ["Pistes pour réduire l'impôt"] = "Le calcul refait avec un changement (versement PER, don, emploi à domicile, option pour le barème) et l'économie obtenue.",
        ["Barème et taux"] = "Le barème de la loi de finances. Corrigez-le quand la loi change.",

        // Remontées
        ["Nouvelle remontée"] = "Bug ou amélioration, écran concerné, titre, description et capture facultative (noircissez les zones sensibles avant l'envoi).",
        ["Remontées"] = "Toutes les remontées avec leur statut (Reçue, En cours, Faite, Pas retenue). Choisissez-en une pour voir sa réponse.",

        // Vérification du solde
        ["Extrait de compte"] = "Le solde et la date de l'extrait de compte (repris seuls d'un relevé OFX). « Vérifier » le compare au solde pointé à la même date.",
        ["Causes probables"] = "Les explications trouvées : opération non pointée, doublon, montant différent, signe inversé, chiffres inversés… Un clic mène au mois concerné.",
        ["Historique des vérifications"] = "Les vérifications précédentes, avec l'écart trouvé à chaque fois.",

        // Manuel
        ["Chapitres"] = "La liste des chapitres. Tapez un mot dans « Rechercher » (sans souci des accents) : seuls les chapitres qui le contiennent restent.",
    };

    /// <summary>Texte de la carte <paramref name="titre"/> de l'écran <paramref name="ecran"/> (null : carte non montrée).</summary>
    public static string? Texte(string ecran, string titre)
    {
        titre = titre.Trim();
        if (Textes.TryGetValue(ecran + "|" + titre, out var propre))
            return propre;
        return Textes.TryGetValue(titre, out var commun) ? commun : null;
    }

    /// <summary>Texte de présentation de l'écran.</summary>
    public static string? Presentation(string ecran) => Presentations.TryGetValue(ecran, out var p) ? p : null;
}
