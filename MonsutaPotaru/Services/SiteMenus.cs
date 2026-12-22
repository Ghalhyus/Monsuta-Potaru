namespace MonsutaPotaru.Services;

/// <summary>
/// Page d'un menu principal du site : clé (dans les droits, <see cref="MenuRights"/>), nom (le même dans le menu, le titre
/// de la page et le fil d'Ariane), adresse, icône du menu Classique.
/// </summary>
/// <param name="Aliases">Autres adresses de la même page (« banque » pour « transfert »).</param>
/// <param name="PlayerTab">Onglet de la page d'un autre joueur qui suit cette page (« joueurs/{pseudo}/collection » : « collection »).</param>
/// <param name="BadgeTitle">Bulle de la pastille des demandes reçues, pour une page qui en a une.</param>
public sealed record SiteMenuPage(string Key, string Label, string Href, string Icon, bool ExactMatch = false,
    string[]? Aliases = null, string? PlayerTab = null, string? BadgeTitle = null);

/// <summary>Menu principal (rubrique) : clé, nom, icône et ses pages, dans l'ordre du menu.</summary>
/// <param name="BadgeTitle">Bulle de la pastille de la rubrique (total des demandes de ses pages), pour une rubrique qui en a une.</param>
public sealed record SiteMenuSection(string Key, string Label, string Icon, IReadOnlyList<SiteMenuPage> Pages, string? BadgeTitle = null);

/// <summary>
/// Les menus principaux du site et leurs pages, dans l'ordre du menu : dessinés par les deux menus (<c>NavMenu</c>,
/// <c>ArdoiseLayout</c>), réglés dans « Gestion des droits » (<see cref="MenuRightsService"/>), relus pour fermer une
/// page interdite (<c>MenuGate</c>). Accueil, <see cref="Information"/>, Administration et le menu du compte n'en font pas
/// partie : toujours ouverts.
/// </summary>
public static class SiteMenus
{
    /// <summary>Début de la chaîne de requête ou de l'ancre d'une adresse.</summary>
    private static readonly char[] QueryOrFragment = ['?', '#'];

    public const string PlayersKey = "joueurs";
    public const string BattlesKey = "combats";
    public const string SyncKey = "synchronisation-3ds";

    public static readonly IReadOnlyList<SiteMenuSection> Sections =
    [
        new("mes-pokemon", "Mes Pokémon", "bi-pokeball-nav-menu",
        [
            new("collection", "Ma collection", "collection", "bi-grid-nav-menu", PlayerTab: "collection"),
            new("parc", "Parc", "parc", "bi-tree-nav-menu", PlayerTab: "parc"),
            new("depot-retrait", "Transfert", "transfert", "bi-list-nested-nav-menu", Aliases: ["banque"]),
            new("groupes", "Mes groupes", "groupes", "bi-folder-nav-menu"),
            new("echange-interne", "Échange interne", "echange-interne", "bi-arrow-left-right-nav-menu"),
        ]),
        new("inventaire", "Inventaire", "bi-bag-nav-menu",
        [
            new("banque-objets", "Banque d'objets", "inventaire", "bi-bag-nav-menu", ExactMatch: true, PlayerTab: "inventaire"),
            new("transfert-inventaire", "Transfert d'inventaire", "inventaire/transfert", "bi-arrow-left-right-nav-menu"),
        ]),
        new("defis", "Défis", "bi-trophy-nav-menu",
        [
            new("livingdex", "Living dex", "livingdex", "bi-book-nav-menu", PlayerTab: "livingdex"),
            new("rubans", "Rubans", "rubans", "bi-award-nav-menu"),
            new("completion", "Complétion (100 %)", "completion", "bi-check2-circle-nav-menu", PlayerTab: "completion"),
        ]),
        new("multijoueurs", "Multijoueurs", "bi-person-badge-nav-menu",
        [
            new(PlayersKey, "Rechercher un joueur", "joueurs", "bi-person-nav-menu"),
            new("amis", "Amis", "amis", "bi-person-fill-nav-menu", BadgeTitle: "Demandes d'ami reçues"),
            new("echanges", "Échange", "echanges", "bi-list-nested-nav-menu", BadgeTitle: "Demandes d'échange reçues"),
            new("gts", "GTS", "gts", "bi-globe-nav-menu", BadgeTitle: "Pokémon à récupérer dans ta boîte de réception"),
            new(BattlesKey, "Combat", "combats", "bi-lightning-nav-menu", BadgeTitle: "Demandes de combat reçues"),
        ], "Demandes d'ami, d'échange et de combat reçues, Pokémon de la GTS à récupérer"),
        new("mini-jeux", "Mini-jeux", "bi-dice-nav-menu",
        [
            new("echecs", "Échecs", "mini-jeux/echecs", "bi-chess-nav-menu", BadgeTitle: "Invitations aux échecs reçues"),
            new("cache-cache", "Cache-cache", "mini-jeux/cache-cache", "bi-search-nav-menu", BadgeTitle: "Invitations au cache-cache reçues"),
        ], "Invitations aux mini-jeux reçues"),
        new("sauvegardes", "Sauvegardes", "bi-save-nav-menu",
        [
            new("mes-sauvegardes", "Mes sauvegardes", "sauvegardes", "bi-folder-nav-menu", ExactMatch: true),
            new(SyncKey, "Synchronisation 3DS", "sauvegardes/3ds", "bi-controller-nav-menu"),
        ]),
    ];

    /// <summary>
    /// Menu « Informations » : ce qui est utile à tous, visiteurs compris (règlement, confidentialité, mentions légales, crédits ; une page d'information s'ajoute ici).
    /// Dessiné après <see cref="Sections"/> sans en faire partie : « Gestion des droits » ne peut pas le fermer (des
    /// auteurs demandent d'être cités).
    /// </summary>
    public static readonly SiteMenuSection Information = new("informations", "Informations", "bi-info-circle-nav-menu",
    [
        new("reglement", "Règlement", SiteRules.Page, "bi-file-text-nav-menu"),
        new("confidentialite", "Confidentialité", SiteRules.PrivacyPage, "bi-lock-nav-menu"),
        new("mentions-legales", "Mentions légales", SiteRules.LegalNoticePage, "bi-info-circle-nav-menu"),
        new("credits", "Crédits", "credits", "bi-book-nav-menu"),
    ]);

    /// <summary>Toutes les clés réglables : celles des menus principaux et de leurs pages.</summary>
    public static readonly IReadOnlySet<string> AllKeys =
        Sections.SelectMany(s => s.Pages.Select(p => p.Key).Prepend(s.Key)).ToHashSet();

    /// <summary>La page de cette clé, avec son menu principal.</summary>
    public static (SiteMenuSection Section, SiteMenuPage Page) Find(string pageKey)
    {
        var section = Sections.First(s => s.Pages.Any(p => p.Key == pageKey));
        return (section, section.Pages.First(p => p.Key == pageKey));
    }

    /// <summary>Premier morceau de chaque adresse des pages de ce menu (« mini-jeux » pour « mini-jeux/echecs ») : la rubrique s'ouvre d'elle-même dessus.</summary>
    public static IEnumerable<string> FirstSegments(SiteMenuSection section) =>
        section.Pages.SelectMany(p => (p.Aliases ?? []).Prepend(p.Href)).Select(h => h.Split('/')[0]).Distinct();

    /// <summary>
    /// Pages du menu dont relève une adresse relative à la racine du site (« livingdex/3?x=1 ») : aucune (accueil, compte,
    /// administration, statistiques...), une, ou deux pour la page d'un autre joueur (« joueurs/sacha/collection » :
    /// « Rechercher un joueur » et « Ma collection »). Chaque morceau est décodé comme par le routeur de Blazor, qui ouvre
    /// « gts » à l'adresse « %67ts » : sinon une page fermée s'ouvrirait ainsi.
    /// </summary>
    public static IReadOnlyList<SiteMenuPage> PagesFor(string? relativeUrl)
    {
        var path = (relativeUrl ?? "").Split(QueryOrFragment)[0];
        var parts = path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(p => Uri.UnescapeDataString(p).ToLowerInvariant()).ToArray();
        if (parts.Length == 0)
            return [];
        var all = Sections.SelectMany(s => s.Pages).ToList();
        if (parts[0] == PlayersKey)
        {
            var players = all.First(p => p.Key == PlayersKey);
            var tab = parts.Length > 2 ? all.FirstOrDefault(p => p.PlayerTab == parts[2]) : null;
            return tab is null ? [players] : [players, tab];
        }
        // La page dont une adresse est le plus long début de celle-ci (« inventaire/transfert » plutôt que « inventaire »).
        var best = all
            .SelectMany(p => (p.Aliases ?? []).Prepend(p.Href).Select(h => (Page: p, Parts: h.Split('/'))))
            .Where(c => c.Parts.Length <= parts.Length && c.Parts.SequenceEqual(parts.Take(c.Parts.Length)))
            .OrderByDescending(c => c.Parts.Length)
            .Select(c => c.Page)
            .FirstOrDefault();
        return best is null ? [] : [best];
    }
}
