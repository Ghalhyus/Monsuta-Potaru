using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Layout;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Menu latéral en rubriques (Mes Pokémon, Inventaire, Défis, Multijoueurs, Mini-jeux, Sauvegardes, Informations), le même dans le cadre du thème
/// Ardoise (<see cref="ArdoiseLayout"/>) et dans le menu des thèmes Classique et Pokédex (<see cref="NavMenu"/>) :
/// rubriques fermées, chacune ouverte d'elle-même sur l'une de ses pages ; Pokédollars de toutes les sauvegardes dans la barre du haut.
/// </summary>
public sealed class SiteMenusTests : PageTestContext
{
    private static readonly string[] Sections = ["Mes Pokémon", "Inventaire", "Défis", "Multijoueurs", "Mini-jeux", "Sauvegardes", "Informations"];

    private static readonly string[][] Pages =
    [
        ["Ma collection", "Parc", "Transfert", "Mes groupes", "Échange interne"],
        ["Banque d'objets", "Transfert d'inventaire"],
        ["Living dex", "Rubans", "Complétion (100 %)"],
        ["Rechercher un joueur", "Amis", "Échange", "GTS", "Combat"],
        ["Échecs", "Cache-cache"],
        ["Mes sauvegardes", "Synchronisation 3DS"],
        ["Règlement", "Confidentialité", "Mentions légales", "Crédits"],
    ];

    private static readonly string[][] Hrefs =
    [
        ["collection", "parc", "transfert", "groupes", "echange-interne"],
        ["inventaire", "inventaire/transfert"],
        ["livingdex", "rubans", "completion"],
        ["joueurs", "amis", "echanges", "gts", "combats"],
        ["mini-jeux/echecs", "mini-jeux/cache-cache"],
        ["sauvegardes", "sauvegardes/3ds"],
        ["reglement", "confidentialite", "mentions-legales", "credits"],
    ];

    private void GoTo(string url) => Services.GetRequiredService<NavigationManager>().NavigateTo(url);

    private IRenderedComponent<ArdoiseLayout> Ardoise(string url)
    {
        GoTo(url);
        return Render<ArdoiseLayout>();
    }

    private IRenderedComponent<NavMenu> Classic(string url)
    {
        GoTo(url);
        return Render<NavMenu>();
    }

    private static IEnumerable<IElement> ArdoiseGroups(IRenderedComponent<ArdoiseLayout> cut) => cut.FindAll(".ardoise-nav > .ardoise-group");

    private static IEnumerable<IElement> ClassicGroups(IRenderedComponent<NavMenu> cut) => cut.FindAll("nav > .nav-group > details").Take(Sections.Length);

    private static string Text(IElement e) => e.TextContent.Trim();

    [Fact]
    public void Ardoise_SectionsAndPages_InTheMenuOrder()
    {
        var cut = Ardoise("");

        var groups = ArdoiseGroups(cut).ToList();
        Assert.Equal(Sections, groups.Select(g => Text(g.QuerySelector(".ardoise-group-title .ardoise-label")!)));
        for (var i = 0; i < groups.Count; i++)
        {
            Assert.Equal(Sections[i], Text(groups[i].QuerySelector(".ardoise-subitems-title")!)); // titre du menu replié
            Assert.Equal(Pages[i], groups[i].QuerySelectorAll(".ardoise-subitems a .ardoise-label").Select(Text));
            Assert.Equal(Hrefs[i], groups[i].QuerySelectorAll(".ardoise-subitems a").Select(a => a.GetAttribute("href")));
            Assert.Equal(Sections[i], groups[i].QuerySelector(".ardoise-group-title")!.GetAttribute("title")); // survol, menu replié
        }
        // Accueil seul avant les rubriques ; chaque rubrique a son icône (seule visible, menu replié)
        Assert.Equal(["Accueil"], cut.FindAll(".ardoise-nav > a .ardoise-label").Select(Text));
        Assert.Equal(["bi-pokeball-nav-menu", "bi-bag-nav-menu", "bi-trophy-nav-menu", "bi-person-badge-nav-menu", "bi-dice-nav-menu", "bi-save-nav-menu",
                "bi-info-circle-nav-menu"],
            groups.Select(g => g.QuerySelector(".ardoise-group-title .bi")!.ClassList[^1]));
    }

    [Fact]
    public void Classic_SectionsAndPages_InTheMenuOrder()
    {
        var cut = Classic("");

        var groups = ClassicGroups(cut).ToList();
        Assert.Equal(Sections, groups.Select(g => Text(g.QuerySelector("summary")!)));
        for (var i = 0; i < groups.Count; i++)
        {
            Assert.Equal(Pages[i], groups[i].QuerySelectorAll(".nav-subitems a").Select(Text));
            Assert.Equal(Hrefs[i], groups[i].QuerySelectorAll(".nav-subitems a").Select(a => a.GetAttribute("href")));
        }
        Assert.Equal("Accueil", Text(cut.Find("nav > .nav-item a")));
    }

    [Theory]
    [InlineData("", -1)]
    [InlineData("collection?tri=nom", 0)]
    [InlineData("parc", 0)]
    [InlineData("transfert", 0)]
    [InlineData("banque", 0)]
    [InlineData("echange-interne?de=1&vers=2", 0)]
    [InlineData("inventaire", 1)]
    [InlineData("inventaire/transfert?gauche=1&droite=2", 1)]
    [InlineData("livingdex", 2)]
    [InlineData("livingdex/3", 2)]
    [InlineData("rubans", 2)]
    [InlineData("rubans/4?filtre=manquants", 2)]
    [InlineData("completion", 2)]
    [InlineData("completion/5?section=dresseurs", 2)]
    [InlineData("joueurs/ondine/inventaire", 3)] // l'inventaire d'un autre joueur relève de Multijoueurs
    [InlineData("echanges", 3)]
    [InlineData("combats", 3)]
    [InlineData("mini-jeux/echecs", 4)]
    [InlineData("sauvegardes/3ds", 5)]
    [InlineData("credits", 6)]
    [InlineData("reglement", 6)]
    [InlineData("statistiques", -1)]
    public void Sections_ClosedExceptOnTheirPages(string url, int open)
    {
        var ardoise = ArdoiseGroups(Ardoise(url)).ToList();
        var classic = ClassicGroups(Classic(url)).ToList();

        for (var i = 0; i < Sections.Length; i++)
        {
            Assert.Equal(i == open, ardoise[i].ClassList.Contains("ouvert"));
            Assert.Equal(i == open ? "true" : "false", ardoise[i].QuerySelector(".ardoise-group-title")!.GetAttribute("aria-expanded"));
            Assert.Equal(i == open, classic[i].HasAttribute("open"));
        }
    }

    [Theory]
    [InlineData("inventaire", "Banque d'objets")]
    [InlineData("inventaire/transfert", "Transfert d'inventaire")]
    [InlineData("sauvegardes", "Mes sauvegardes")]
    [InlineData("credits", "Crédits")]
    [InlineData("reglement", "Règlement")]
    [InlineData("confidentialite", "Confidentialité")]
    [InlineData("mentions-legales", "Mentions légales")]
    public void OnlyThePageShown_IsActive(string url, string page)
    {
        // « Banque d'objets » (inventaire) ne s'allume pas sur « Transfert d'inventaire » (inventaire/transfert)
        Assert.Equal([page], Ardoise(url).FindAll(".ardoise-nav a.active .ardoise-label").Select(Text));
        Assert.Equal([page], Classic(url).FindAll("nav a.active").Select(Text));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Administration_OnlyForAdministrators(bool admin)
    {
        if (admin)
            SignIn("sacha", SiteRoles.Admin);

        // Rubrique « Administration », après les autres : « Général » (la page aux onglets), « Gestion des droits » et « Supervision »
        string[] hrefs = ["administration", "administration/droits", "administration/supervision"];
        var ardoise = Ardoise("").FindAll(".ardoise-nav > .ardoise-group").Where(g => g.QuerySelector(".ardoise-group-title")!.GetAttribute("title") == "Administration").ToList();
        Assert.Equal(admin ? 1 : 0, ardoise.Count);
        var classic = Classic("").FindAll("nav > .nav-group > details").Where(d => Text(d.QuerySelector("summary")!) == "Administration").ToList();
        Assert.Equal(admin ? 1 : 0, classic.Count);
        if (!admin)
            return;
        Assert.Equal(hrefs, ardoise[0].QuerySelectorAll(".ardoise-subitems a").Select(a => a.GetAttribute("href")));
        Assert.Equal(["Général", "Gestion des droits", "Supervision"], ardoise[0].QuerySelectorAll(".ardoise-subitems a .ardoise-label").Select(Text));
        Assert.Equal(hrefs, classic[0].QuerySelectorAll(".nav-subitems a").Select(a => a.GetAttribute("href")));
    }

    [Theory]
    [InlineData("administration?onglet=echecs", "Général")]
    [InlineData("administration/droits", "Gestion des droits")]
    [InlineData("administration/supervision?onglet=erreurs", "Supervision")]
    public void Administration_OpensOnItsPages(string url, string active)
    {
        SignIn("sacha", SiteRoles.Admin);

        var group = Ardoise(url).FindAll(".ardoise-nav > .ardoise-group")[^1];
        Assert.Contains("ouvert", group.ClassList);
        Assert.Equal([active], group.QuerySelectorAll("a.active .ardoise-label").Select(Text));
        var details = Classic(url).FindAll("nav > .nav-group > details").First(d => Text(d.QuerySelector("summary")!) == "Administration");
        Assert.True(details.HasAttribute("open"));
        Assert.Equal([active], details.QuerySelectorAll("a.active").Select(Text));
    }

    private bool rightsAdmin; // « ondine » déjà administratrice

    /// <summary>Enregistre des droits (par « ondine », administratrice) : menus fermés aux joueurs, cachés aux visiteurs.</summary>
    private async Task SetRights(string[] closedToPlayers, string[]? hiddenFromVisitors = null)
    {
        if (!rightsAdmin)
            MakeAdmin("ondine");
        rightsAdmin = true;
        var result = await Services.GetRequiredService<MenuRightsService>()
            .SaveAsync("ondine", new MenuRights(closedToPlayers.ToHashSet(), (hiddenFromVisitors ?? []).ToHashSet()));
        Assert.True(result.Ok, result.Message);
    }

    private static List<string?> ArdoiseHrefs(IRenderedComponent<ArdoiseLayout> cut) =>
        cut.FindAll(".ardoise-nav .ardoise-subitems a").Select(a => a.GetAttribute("href")).ToList();

    private static List<string?> ClassicHrefs(IRenderedComponent<NavMenu> cut) =>
        cut.FindAll("nav .nav-subitems a").Select(a => a.GetAttribute("href")).ToList();

    [Fact]
    public async Task ClosedPage_LeavesBothMenus_OthersStay()
    {
        await SetRights(["parc", "gts"]);

        var ardoise = ArdoiseHrefs(Ardoise(""));
        var classic = ClassicHrefs(Classic(""));
        string[] expected = ["collection", "transfert", "groupes", "echange-interne", "inventaire", "inventaire/transfert", "livingdex", "rubans",
            "completion", "joueurs", "amis", "echanges", "combats", "mini-jeux/echecs", "mini-jeux/cache-cache", "sauvegardes", "sauvegardes/3ds", "reglement", "confidentialite", "mentions-legales", "credits"];
        Assert.Equal(expected, ardoise);
        Assert.Equal(expected, classic.Take(expected.Length)); // puis le compte (paramètres, statistiques)
    }

    [Fact]
    public async Task ClosedSection_HidesItsPages_ButKeepsTheirOwnSetting()
    {
        await SetRights(["defis", "rubans"]);

        var cut = Ardoise("");
        Assert.DoesNotContain("Défis", ArdoiseGroups(cut).Select(g => Text(g.QuerySelector(".ardoise-group-title .ardoise-label")!)));
        Assert.DoesNotContain("livingdex", ArdoiseHrefs(cut));
        Assert.DoesNotContain("Défis", ClassicGroups(Classic("")).Select(g => Text(g.QuerySelector("summary")!)));

        // Rouvert : ses pages reviennent, sauf « Rubans », fermée pour elle-même
        await SetRights(["rubans"]);
        Assert.Equal(["livingdex", "completion"], ArdoiseHrefs(Ardoise("")).Where(h => h is "livingdex" or "rubans" or "completion"));
    }

    [Fact]
    public async Task SectionWithoutAnyOpenPage_IsHidden()
    {
        await SetRights(["echecs", "cache-cache"]);

        Assert.DoesNotContain("Mini-jeux", ArdoiseGroups(Ardoise("")).Select(g => Text(g.QuerySelector(".ardoise-group-title .ardoise-label")!)));
        Assert.DoesNotContain("Mini-jeux", ClassicGroups(Classic("")).Select(g => Text(g.QuerySelector("summary")!)));
    }

    [Fact]
    public async Task Rights_ChangeTheMenusAtOnce()
    {
        var cut = Ardoise("");
        Assert.Contains("parc", ArdoiseHrefs(cut));

        await SetRights(["parc"]); // enregistrées pendant que le menu est affiché
        cut.WaitForAssertion(() => Assert.DoesNotContain("parc", ArdoiseHrefs(cut)));
    }

    [Fact]
    public async Task Administrators_SeeEverything()
    {
        SignIn("sacha", SiteRoles.Admin); // avant tout service lu (bUnit)
        await SetRights(["mes-pokemon", "gts"]);

        Assert.Equal(Hrefs.SelectMany(h => h).Concat(["administration", "administration/droits", "administration/supervision"]), ArdoiseHrefs(Ardoise("")));
    }

    [Fact]
    public async Task Visitors_FollowTheirOwnColumn()
    {
        await SetRights(["parc"], ["mes-pokemon", "rubans"]);
        Services.GetRequiredService<NavigationManager>().NavigateTo("");

        var ardoise = ArdoiseHrefs(RenderAnonymous<ArdoiseLayout>());
        Assert.DoesNotContain("collection", ardoise); // « Mes Pokémon » caché aux visiteurs
        Assert.DoesNotContain("rubans", ardoise);
        Assert.Contains("livingdex", ardoise);
        var classic = RenderAnonymous<NavMenu>().FindAll("nav .nav-subitems a").Select(a => a.GetAttribute("href")).ToList();
        Assert.DoesNotContain("rubans", classic);
        Assert.Contains("gts", classic);

        // Les joueurs ont leur propre colonne : seul le parc leur est fermé
        var players = ArdoiseHrefs(Ardoise(""));
        Assert.Contains("collection", players);
        Assert.Contains("rubans", players);
        Assert.DoesNotContain("parc", players);
    }

    /// <summary>« Informations » ne se ferme pas : tout fermé, elle reste seule, pour les joueurs comme pour les visiteurs.</summary>
    [Fact]
    public async Task Information_StaysWhenEverythingIsClosed()
    {
        string[] all = [.. SiteMenus.AllKeys, SiteMenus.Information.Key, "credits"]; // ces deux dernières clés : ignorées
        await SetRights(all, all);
        GoTo("");

        Assert.Equal(["reglement", "confidentialite", "mentions-legales", "credits"], ArdoiseHrefs(Ardoise("")));
        Assert.Equal(["reglement", "confidentialite", "mentions-legales", "credits"], ArdoiseHrefs(RenderAnonymous<ArdoiseLayout>()));
        Assert.Equal(["reglement", "confidentialite", "mentions-legales", "credits", "Account/Manage", "statistiques"], ClassicHrefs(Classic(""))); // puis le compte
    }

    [Fact]
    public async Task BadgesOfAClosedPage_AreNotCounted()
    {
        var chess = Services.GetRequiredService<ChessHub>();
        chess.Request(new ChessParty("ondine", "Ondine"), new ChessParty("sacha", "Sacha"), 60);
        var hideSeek = Services.GetRequiredService<HideSeekHub>();
        var (session, _) = hideSeek.Create(new HideSeekParty("pierre", "Pierre"), new HideSeekSettings());
        hideSeek.Invite(session!, "pierre", new HideSeekParty("sacha", "Sacha"));

        await SetRights(["echecs"]);

        // « Mini-jeux » ne compte que le cache-cache ; aucune pastille pour les échecs
        Assert.Equal(["1", "1"], Classic("").FindAll(".badge").Select(b => b.TextContent.Trim()));
        Assert.Equal(["1", "1"], Ardoise("").FindAll(".ardoise-badge").Select(b => b.TextContent.Trim()));
    }

    [Fact]
    public void Wallet_InTheTopBar_NotInTheMenu()
    {
        GiveMoney("sacha", 12_345);
        var money = InventoryService.FormatMoney(12_345);

        var ardoise = Ardoise("collection");
        var wallet = ardoise.Find(".ardoise-topbar a.ardoise-wallet");
        Assert.Equal("inventaire", wallet.GetAttribute("href"));
        Assert.Contains(money, wallet.TextContent);
        Assert.DoesNotContain(money, ardoise.Find(".ardoise-menu").TextContent);

        // Classique et Pokédex : le menu ne l'affiche plus, la barre du haut (MainLayout) a WalletLink
        Assert.DoesNotContain(money, Classic("collection").Markup);
    }

    [Fact]
    public async Task WalletLink_ShowsTheBalance_AndFollowsItsChanges()
    {
        var cut = Render<WalletLink>();
        Assert.Empty(cut.FindAll("a")); // pas encore lu (ou pas de compte) : rien

        GiveMoney("sacha", 500);
        var state = Services.GetRequiredService<WalletState>();
        await cut.InvokeAsync(() => state.RefreshAsync("sacha"));
        var link = cut.Find("a.top-wallet");
        Assert.Equal("inventaire", link.GetAttribute("href"));
        Assert.Equal("Tes Pokédollars, toutes sauvegardes stockées (Banque d'objets)", link.GetAttribute("title"));
        Assert.Contains(InventoryService.FormatMoney(500), link.TextContent);

        GiveMoney("sacha", 800); // achat ou crédit du mode debug : la page qui l'a fait relit le total
        await cut.InvokeAsync(() => state.RefreshAsync("sacha"));
        Assert.Contains(InventoryService.FormatMoney(800), cut.Find("a.top-wallet").TextContent);
    }

    [Fact]
    public void ChessInvitation_ShowsBadges_UntilCancelled()
    {
        var classic = Classic("");
        var ardoise = Ardoise("");
        Assert.Empty(classic.FindAll(".badge"));

        var hub = Services.GetRequiredService<ChessHub>();
        var (session, _) = hub.Request(new ChessParty("ondine", "Ondine"), new ChessParty("sacha", "Sacha"), 60);

        // Rubrique fermée : la pastille sur « Mini-jeux » et sur « Échecs » ; Ardoise aussi
        classic.WaitForAssertion(() => Assert.Equal(["1", "1"], classic.FindAll(".badge").Select(b => b.TextContent.Trim())));
        Assert.Equal("Invitations aux mini-jeux reçues", classic.Find(".badge").GetAttribute("title"));
        ardoise.WaitForAssertion(() => Assert.Equal(["1", "1"], ardoise.FindAll(".ardoise-badge").Select(b => b.TextContent.Trim())));

        // Sur la page des échecs, rubrique ouverte : seulement sur « Échecs »
        Assert.Single(Classic("mini-jeux/echecs").FindAll(".badge"));

        classic.InvokeAsync(() => hub.Leave(session!, "ondine"));
        classic.WaitForAssertion(() => Assert.Empty(classic.FindAll(".badge")));
    }

    [Fact]
    public void HideSeekInvitation_AddsUpWithChess_OnMiniGames()
    {
        var classic = Classic("");
        var chess = Services.GetRequiredService<ChessHub>();
        chess.Request(new ChessParty("ondine", "Ondine"), new ChessParty("sacha", "Sacha"), 60);
        var hub = Services.GetRequiredService<HideSeekHub>();
        var (session, _) = hub.Create(new HideSeekParty("pierre", "Pierre"), new HideSeekSettings());
        classic.InvokeAsync(() => hub.Invite(session!, "pierre", new HideSeekParty("sacha", "Sacha")));

        // « Mini-jeux » compte les deux invitations, chaque jeu la sienne
        classic.WaitForAssertion(() => Assert.Equal(["2", "1", "1"], classic.FindAll(".badge").Select(b => b.TextContent.Trim())));
        Assert.Equal("Invitations au cache-cache reçues", classic.FindAll(".badge")[2].GetAttribute("title"));
        var ardoise = Ardoise("");
        Assert.Equal(["2", "1", "1"], ardoise.FindAll(".ardoise-badge").Select(b => b.TextContent.Trim()));

        classic.InvokeAsync(() => hub.Leave(session!, "sacha")); // refusée
        classic.WaitForAssertion(() => Assert.Equal(["1", "1"], classic.FindAll(".badge").Select(b => b.TextContent.Trim())));
    }
}
