namespace MonsutaPotaru.Components.Layout;

/// <summary>Étape du fil d'Ariane : son nom et son adresse (null : pas de lien, page affichée ou simple rubrique du menu).</summary>
public sealed record Crumb(string Label, string? Href);

/// <summary>
/// Fil d'Ariane de la barre du haut du thème Ardoise (<c>ArdoiseLayout</c>) : le chemin de la page dans le menu
/// (« Mes Pokémon › Transfert », « Multijoueurs › Rechercher un joueur › Sacha › Parc »), déduit de son adresse.
/// </summary>
public static class Breadcrumbs
{
    // Rubriques du menu (simples titres, sans page à elles : pas de lien).
    private const string MyPokemon = "Mes Pokémon";
    private const string Inventory = "Inventaire";
    private const string Challenges = "Défis";
    private const string Multiplayer = "Multijoueurs";
    private const string Saves = "Sauvegardes";
    private const string Games = "Mini-jeux";
    private const string Information = "Informations";
    private const string Administration = "Administration";

    /// <summary>Fin du chemin d'une adresse : la requête ou l'ancre.</summary>
    private static readonly char[] UrlEnd = ['?', '#'];

    /// <summary>Étapes pour une adresse relative à la racine du site (« joueurs/Sacha/parc?x=1 ») ; vide pour une page inconnue.</summary>
    public static IReadOnlyList<Crumb> For(string? relativeUrl)
    {
        var path = (relativeUrl ?? "").Split(UrlEnd)[0];
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
            return [new("Accueil", null)];

        return Lower(parts[0]) switch
        {
            "collection" => [new(MyPokemon, null), new("Ma collection", null)],
            "parc" => [new(MyPokemon, null), new("Parc", null)],
            "transfert" or "banque" => [new(MyPokemon, null), new("Transfert", null)],
            "groupes" => [new(MyPokemon, null), new("Mes groupes", null)],
            "echange-interne" => [new(MyPokemon, null), new("Échange interne", null)],
            "inventaire" when parts.Length > 1 && Lower(parts[1]) == "transfert" => [new(Inventory, null), new("Transfert d'inventaire", null)],
            "inventaire" => [new(Inventory, null), new("Banque d'objets", null)],
            "livingdex" => [new(Challenges, null), .. LivingDex(parts.Skip(1).ToArray(), "livingdex")],
            "rubans" => parts.Length == 1 ? [new(Challenges, null), new("Rubans", null)] : [new(Challenges, null), new("Rubans", "rubans"), new("Détail", null)],
            "completion" => [new(Challenges, null), .. Completion(parts.Skip(1).ToArray(), "completion")],
            "joueurs" => Player(parts),
            "amis" => [new(Multiplayer, null), new("Amis", null)],
            "echanges" => [new(Multiplayer, null), new("Échange", null)],
            "gts" => [new(Multiplayer, null), new("GTS", null)],
            "combats" => [new(Multiplayer, null), new("Combat", null)],
            "mini-jeux" when parts.Length > 1 && Lower(parts[1]) == "echecs" => [new(Games, null), new("Échecs", null)],
            "mini-jeux" when parts.Length > 1 && Lower(parts[1]) == "cache-cache" => [new(Games, null), new("Cache-cache", null)],
            "sauvegardes" when parts.Length > 1 && Lower(parts[1]) == "3ds" => [new(Saves, null), new("Synchronisation 3DS", null)],
            "sauvegardes" => [new(Saves, null), new("Mes sauvegardes", null)],
            "administration" when parts.Length > 1 && Lower(parts[1]) == "droits" => [new(Administration, null), new("Gestion des droits", null)],
            "administration" when parts.Length > 1 && Lower(parts[1]) == "supervision" => [new(Administration, null), new("Supervision", null)],
            "administration" => [new(Administration, null), new("Général", null)],
            "statistiques" => [new("Mon compte", "Account/Manage"), new("Statistiques", null)],
            "reglement" => [new(Information, null), new("Règlement", null)],
            "confidentialite" => [new(Information, null), new("Confidentialité", null)],
            "mentions-legales" => [new(Information, null), new("Mentions légales", null)],
            "credits" => [new(Information, null), new("Crédits", null)],
            "account" => Account(parts.Skip(1).ToArray()),
            _ => [],
        };
    }

    private static string Lower(string part) => part.ToLowerInvariant();

    /// <summary>« Living dex », ou « Living dex › Détail » pour l'une d'elles ; <paramref name="href"/> : la liste.</summary>
    private static List<Crumb> LivingDex(string[] rest, string href) =>
        rest.Length == 0 ? [new("Living dex", null)] : [new("Living dex", href), new("Détail", null)];

    /// <summary>« Complétion (100 %) », ou « Complétion (100 %) › Détail » pour l'une d'elles ; <paramref name="href"/> : la liste.</summary>
    private static List<Crumb> Completion(string[] rest, string href) =>
        rest.Length == 0 ? [new(CompletionTitle, null)] : [new(CompletionTitle, href), new("Détail", null)];

    private const string CompletionTitle = "Complétion (100 %)";

    /// <summary>Recherche d'un joueur, sa page, puis l'une de ses pages publiques (collection, inventaire, parc, living dex).</summary>
    private static List<Crumb> Player(string[] parts)
    {
        List<Crumb> crumbs = [new(Multiplayer, null)];
        if (parts.Length == 1)
        {
            crumbs.Add(new("Rechercher un joueur", null));
            return crumbs;
        }
        crumbs.Add(new("Rechercher un joueur", "joueurs"));
        var pseudo = Uri.UnescapeDataString(parts[1]);
        var playerHref = "joueurs/" + Uri.EscapeDataString(pseudo);
        if (parts.Length == 2)
        {
            crumbs.Add(new(pseudo, null));
            return crumbs;
        }
        crumbs.Add(new(pseudo, playerHref));
        crumbs.AddRange(Lower(parts[2]) switch
        {
            "collection" => [new Crumb("Collection", null)],
            "inventaire" => [new Crumb("Inventaire", null)],
            "parc" => [new Crumb("Parc", null)],
            "livingdex" => LivingDex(parts.Skip(3).ToArray(), playerHref + "/livingdex"),
            "completion" => Completion(parts.Skip(3).ToArray(), playerHref + "/completion"),
            "statistiques" => [new Crumb("Statistiques", null)],
            _ => [],
        });
        return crumbs;
    }

    /// <summary>Pages du compte : connexion, inscription, et « Mon compte » avec ses rubriques.</summary>
    private static List<Crumb> Account(string[] rest)
    {
        if (rest.Length == 0)
            return [];
        if (Lower(rest[0]) != "manage")
        {
            return Lower(rest[0]) switch
            {
                "login" => [new("Connexion", null)],
                "register" => [new("Inscription", null)],
                "forgotpassword" => [new("Connexion", "Account/Login"), new("Mot de passe oublié", null)],
                "resetpassword" => [new("Connexion", "Account/Login"), new("Nouveau mot de passe", null)],
                "confirmemail" => [new("Confirmation de l'adresse", null)],
                "pseudo" => [new("Choix du pseudo", null)],
                "reglement" => [new("Règlement à accepter", null)],
                "suspendu" => [new("Compte suspendu", null)],
                "accessdenied" => [new("Accès refusé", null)],
                _ => [],
            };
        }

        List<Crumb> crumbs = [new("Mon compte", "Account/Manage")];
        var section = rest.Length > 1 ? Lower(rest[1]) : "";
        crumbs.AddRange(section switch
        {
            "" => [new Crumb("Profil", null)],
            "themes" => [new Crumb("Thèmes", null)],
            "preferences" => [new Crumb("Préférences", null)],
            "visibility" => [new Crumb("Visibilité", null)],
            "personaldata" => [new Crumb("Données personnelles", null)],
            "deletepersonaldata" => [new Crumb("Données personnelles", "Account/Manage/PersonalData"), new Crumb("Suppression du compte", null)],
            _ => [],
        });
        return crumbs;
    }
}
