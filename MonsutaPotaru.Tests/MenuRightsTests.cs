using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Layout;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// « Gestion des droits » : catalogue des menus (<see cref="SiteMenus"/>), droits gardés en base (<see cref="MenuRightsService"/>),
/// pages fermées (<see cref="MenuGate"/>), la page de réglage (<see cref="AccessRights"/>) et ce qui suit les menus (onglets
/// d'un autre joueur, bouton de l'accueil). Menus eux-mêmes : <see cref="SiteMenusTests"/> ; API 3DS : <see cref="SiteTests"/>.
/// </summary>
public sealed class MenuRightsTests : PageTestContext
{
    private MenuRightsService Rights => Services.GetRequiredService<MenuRightsService>();

    private bool adminReady; // « ondine » administratrice, pour enregistrer des droits

    private async Task SetRights(string[] closedToPlayers, string[]? hiddenFromVisitors = null)
    {
        if (!adminReady)
            MakeAdmin("ondine");
        adminReady = true;
        var result = await Rights.SaveAsync("ondine", new MenuRights(closedToPlayers.ToHashSet(), (hiddenFromVisitors ?? []).ToHashSet()));
        Assert.True(result.Ok, result.Message);
    }

    private void GoTo(string url) => Services.GetRequiredService<NavigationManager>().NavigateTo(url);

    // --- Catalogue ---

    [Theory]
    [InlineData("", "")]
    [InlineData("Account/Manage", "")]
    [InlineData("administration/droits", "")]
    [InlineData("administration/supervision", "")]
    [InlineData("statistiques", "")]
    [InlineData("collection?tri=nom", "collection")]
    [InlineData("banque", "depot-retrait")]
    [InlineData("inventaire", "banque-objets")]
    [InlineData("inventaire/transfert?gauche=1", "transfert-inventaire")]
    [InlineData("livingdex/3", "livingdex")]
    [InlineData("rubans/4#haut", "rubans")]
    [InlineData("sauvegardes", "mes-sauvegardes")]
    [InlineData("Sauvegardes/3DS", "synchronisation-3ds")]
    [InlineData("mini-jeux", "")] // rubrique sans page à elle
    [InlineData("mini-jeux/cache-cache?code=x", "cache-cache")]
    [InlineData("joueurs", "joueurs")]
    [InlineData("joueurs/sacha", "joueurs")]
    [InlineData("joueurs/sacha/inventaire", "joueurs banque-objets")] // l'onglet suit « Banque d'objets »
    [InlineData("joueurs/sacha/livingdex/2", "joueurs livingdex")]
    [InlineData("joueurs/sacha/statistiques", "joueurs")]
    [InlineData("parcours", "")] // pas « parc » : morceau d'adresse entier
    // Lettres codées : le routeur de Blazor les décode et ouvre la page
    [InlineData("%67ts", "gts")]
    [InlineData("%47TS?x=1", "gts")]
    [InlineData("inventaire/%74ransfert", "transfert-inventaire")]
    [InlineData("%6Aoueurs/sacha/%63ollection", "joueurs collection")]
    [InlineData("joueurs/%C3%A9lodie%2Fcollection", "joueurs")] // « / » codé : reste dans le pseudo
    public void PagesFor_FindsTheMenusOfAnAddress(string url, string keys) =>
        Assert.Equal(keys, string.Join(' ', SiteMenus.PagesFor(url).Select(p => p.Key)));

    [Fact]
    public void Catalogue_KeysAreUnique_AndEveryPageIsInTheBreadcrumbs()
    {
        var keys = SiteMenus.Sections.SelectMany(s => s.Pages.Select(p => p.Key).Prepend(s.Key)).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(keys.Count, SiteMenus.AllKeys.Count);
        foreach (var section in SiteMenus.Sections)
            foreach (var page in section.Pages)
                Assert.Equal([section.Label, page.Label.Replace('\u00a0', ' ')], Breadcrumbs.For(page.Href).Select(c => c.Label)); // le menu garde « 100 % » insécable
    }

    // --- Droits gardés en base ---

    [Fact]
    public async Task Rights_AllOpenByDefault()
    {
        var rights = await Rights.CurrentAsync();

        Assert.All(SiteMenus.AllKeys, k => Assert.True(rights.IsChecked(MenuAudience.Players, k)));
        Assert.All(SiteMenus.AllKeys, k => Assert.True(rights.IsChecked(MenuAudience.Visitors, k)));
    }

    [Fact]
    public async Task Save_ByAPlayer_IsRefused()
    {
        var result = await Rights.SaveAsync("sacha", new MenuRights(new HashSet<string> { "parc" }, new HashSet<string>()));

        Assert.False(result.Ok);
        Assert.Equal(AdminService.NotAdminMessage, result.Message);
        Assert.True((await Rights.CurrentAsync()).Allows(MenuAudience.Players, "parc"));
    }

    [Fact]
    public async Task Save_IsKeptInTheDatabase_WithoutUnknownKeys()
    {
        await SetRights(["parc", "inconnu"], ["mini-jeux"]);

        // Relu par un autre service (redémarrage du site) : la base seule
        var fresh = await new MenuRightsService(Db.Factory).CurrentAsync();
        Assert.Equal(["parc"], fresh.ClosedToPlayers);
        Assert.Equal(["mini-jeux"], fresh.HiddenFromVisitors);
        Assert.False(fresh.Allows(MenuAudience.Visitors, "echecs")); // fermé par son menu principal
        Assert.True(fresh.IsChecked(MenuAudience.Visitors, "echecs")); // sans changer son propre réglage
        Assert.True(fresh.Allows(MenuAudience.Players, "echecs"));
        Assert.True(fresh.Allows(MenuAudience.Administrators, "parc"));
    }

    [Fact]
    public async Task Save_WarnsWhoListens()
    {
        var calls = 0;
        Rights.Changed += () => calls++;

        await SetRights(["gts"]);

        Assert.Equal(1, calls);
        Assert.False((await Rights.CurrentAsync()).Allows(MenuAudience.Players, "gts"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas du JSON")]
    [InlineData("null")]
    public void Parse_Unreadable_GivesAllOpen(string? json)
    {
        var rights = MenuRightsService.Parse(json);

        Assert.Empty(rights.ClosedToPlayers);
        Assert.Empty(rights.HiddenFromVisitors);
    }

    [Fact]
    public void Serialize_ThenParse_GivesTheSameRights()
    {
        var rights = new MenuRights(new HashSet<string> { "rubans", "defis" }, new HashSet<string> { "echecs" })
        {
            FeaturesForPlayers = new HashSet<string> { SiteFeatures.AllTheMons },
        };

        var json = MenuRightsService.Serialize(rights);

        Assert.Equal("""{"joueurs":["defis","rubans"],"visiteurs":["echecs"],"fonctionsJoueurs":["all-the-mons"],"fonctionsVisiteurs":[]}""", json);
        var back = MenuRightsService.Parse(json);
        Assert.Equal(rights.ClosedToPlayers.Order(), back.ClosedToPlayers.Order());
        Assert.Equal(rights.HiddenFromVisitors, back.HiddenFromVisitors);
        Assert.Equal([SiteFeatures.AllTheMons], back.FeaturesForPlayers);
        Assert.Empty(back.FeaturesForVisitors);
    }

    // --- Fonctionnalités (All the Mons) ---

    [Theory]
    [InlineData(null)] // rien d'enregistré
    [InlineData("""{"joueurs":["parc"],"visiteurs":[]}""")] // droits d'avant les fonctionnalités
    [InlineData("""{"fonctionsJoueurs":["inconnue"],"fonctionsVisiteurs":["inconnue"]}""")]
    [InlineData("pas du JSON")]
    public void Features_AreClosed_UntilChecked_ButAlwaysOpenToAdministrators(string? json)
    {
        var rights = MenuRightsService.Parse(json);

        Assert.False(rights.HasFeature(MenuAudience.Players, SiteFeatures.AllTheMons));
        Assert.False(rights.HasFeature(MenuAudience.Visitors, SiteFeatures.AllTheMons));
        Assert.True(rights.HasFeature(MenuAudience.Administrators, SiteFeatures.AllTheMons));
    }

    [Fact]
    public void Features_OpenToOneAudience_StayClosedToTheOther()
    {
        var rights = MenuRightsService.Parse("""{"fonctionsVisiteurs":["all-the-mons"]}""");

        Assert.True(rights.HasFeature(MenuAudience.Visitors, SiteFeatures.AllTheMons));
        Assert.False(rights.HasFeature(MenuAudience.Players, SiteFeatures.AllTheMons));
    }

    [Fact]
    public async Task AllowsFeature_ReadsTheRoleAndTheRightsInTheDatabase()
    {
        MakeAdmin("ondine");
        await using (var db = Db.NewContext())
        {
            Assert.True(await MenuRightsService.AllowsFeatureAsync(db, "ondine", SiteFeatures.AllTheMons));
            Assert.False(await MenuRightsService.AllowsFeatureAsync(db, "sacha", SiteFeatures.AllTheMons));
            Assert.False(await MenuRightsService.AllowsFeatureAsync(db, null, SiteFeatures.AllTheMons));
        }

        var result = await Rights.SaveAsync("ondine", MenuRights.AllOpen with { FeaturesForPlayers = new HashSet<string> { SiteFeatures.AllTheMons } });
        Assert.True(result.Ok, result.Message);

        await using (var db = Db.NewContext())
        {
            Assert.True(await MenuRightsService.AllowsFeatureAsync(db, "sacha", SiteFeatures.AllTheMons));
            Assert.False(await MenuRightsService.AllowsFeatureAsync(db, null, SiteFeatures.AllTheMons)); // visiteurs : leur propre case
        }
    }

    [Fact]
    public async Task Save_KeepsOnlyKnownFeatures()
    {
        MakeAdmin("ondine");

        await Rights.SaveAsync("ondine", MenuRights.AllOpen with
        {
            FeaturesForPlayers = new HashSet<string> { SiteFeatures.AllTheMons, "inconnue" },
            FeaturesForVisitors = new HashSet<string> { "inconnue" },
        });

        var saved = await Rights.CurrentAsync();
        Assert.Equal([SiteFeatures.AllTheMons], saved.FeaturesForPlayers);
        Assert.Empty(saved.FeaturesForVisitors);
    }

    // --- Pages fermées ---

    private IRenderedComponent<MenuGate> Gate(string url, Func<IRenderedComponent<MenuGate>>? render = null)
    {
        GoTo(url);
        return render?.Invoke() ?? Render<MenuGate>(p => p.AddChildContent("<p id=\"contenu\">Contenu</p>"));
    }

    [Fact]
    public async Task Gate_ClosedPage_ShowsAMessage_InsteadOfThePage()
    {
        await SetRights(["parc"]);

        var cut = Gate("parc");

        Assert.Empty(cut.FindAll("#contenu"));
        Assert.Equal("Page fermée", cut.Find("h1").TextContent.Trim());
        Assert.Contains(MenuGate.ClosedMessage, cut.Markup);
        Assert.Single(Gate("collection").FindAll("#contenu"));
    }

    [Fact]
    public async Task Gate_ClosedPage_StaysClosed_WithAnEncodedAddress()
    {
        await SetRights(["parc"]);

        var cut = Gate("%70arc");

        Assert.EndsWith("/%70arc", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Empty(cut.FindAll("#contenu"));
        Assert.Equal("Page fermée", cut.Find("h1").TextContent.Trim());
    }

    [Fact]
    public async Task Gate_PageOfAnotherPlayer_FollowsBothMenus()
    {
        await SetRights(["collection"]);

        Assert.Empty(Gate("joueurs/ondine/collection").FindAll("#contenu"));
        Assert.Single(Gate("joueurs/ondine/parc").FindAll("#contenu"));

        await SetRights(["joueurs"]);
        Assert.Empty(Gate("joueurs/ondine/parc").FindAll("#contenu"));
        Assert.Empty(Gate("joueurs").FindAll("#contenu"));
    }

    [Fact]
    public async Task Gate_Visitor_GoesToTheLogin()
    {
        await SetRights([], ["echecs"]);

        Gate("mini-jeux/echecs", () => RenderAnonymous<MenuGate>());

        Assert.Contains("Account/Login?returnUrl=", Services.GetRequiredService<NavigationManager>().Uri);
    }

    [Fact]
    public async Task Gate_Visitor_OpenGame_StaysOpen()
    {
        await SetRights(["echecs"], ["cache-cache"]); // fermé aux joueurs seulement

        GoTo("mini-jeux/echecs");
        var cut = RenderAnonymous<MenuGate>();

        Assert.EndsWith("mini-jeux/echecs", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Empty(cut.FindAll("h1")); // pas de « Page fermée »
    }

    [Fact]
    public async Task Gate_Administrator_SeesEverything()
    {
        SignIn("sacha", SiteRoles.Admin); // avant tout service lu (bUnit)
        await SetRights(["mes-pokemon"]);

        Assert.Single(Gate("parc").FindAll("#contenu"));
    }

    [Fact]
    public async Task Gate_ClosesAnOpenPage_AsSoonAsTheRightsChange()
    {
        var cut = Gate("gts");
        Assert.Single(cut.FindAll("#contenu"));

        await SetRights(["gts"]);
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#contenu")));

        await SetRights([]);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll("#contenu")));
    }

    // --- Ce qui suit les menus ---

    [Fact]
    public async Task PlayerTabs_FollowTheirMenu()
    {
        await SetRights(["parc", "defis"]);
        var player = new PlayerProfile("ondine", "ondine", PublicPages.Collection | PublicPages.Park | PublicPages.LivingDex | PublicPages.Statistics,
            PlayerRelation.Friend);

        var tabs = Render<PlayerHeader>(p => p.Add(h => h.Player, player)).FindAll(".nav-tabs a").Select(a => a.TextContent.Trim());

        Assert.Equal(["Profil", "Collection", "Statistiques"], tabs); // ni le parc, ni le living dex (« Défis » fermé)
    }

    [Fact]
    public async Task HomeButton_FollowsDepotRetrait()
    {
        Assert.Single(Render<Home>().FindAll("a[href=transfert]"));

        await SetRights(["depot-retrait"]);

        Assert.Empty(Render<Home>().FindAll("a[href=transfert]"));
    }

    [Fact]
    public async Task Wallet_WithoutLink_WhenTheBankIsClosed()
    {
        var wallet = Services.GetRequiredService<WalletState>();
        await wallet.RefreshAsync("sacha");
        var cut = Render<WalletLink>();
        Assert.Single(cut.FindAll("a[href=inventaire]"));

        await SetRights(["banque-objets"]);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("a")));
        Assert.Contains(InventoryService.FormatMoney(0), cut.Find("span.top-wallet").TextContent); // le total reste
    }

    // --- Page « Gestion des droits » ---

    /// <summary>« sacha » administrateur (en base et dans son cookie) : avant tout service lu (bUnit).</summary>
    private void SignInAdmin()
    {
        MakeAdmin("sacha");
        SignIn("sacha", SiteRoles.Admin);
    }

    private IRenderedComponent<AccessRights> RightsPage() => Render<AccessRights>();

    private static AngleSharp.Dom.IElement Box(IRenderedComponent<AccessRights> cut, string column, string key) =>
        cut.Find($"#droit-{column}-{key}");

    private static AngleSharp.Dom.IElement FeatureBox(IRenderedComponent<AccessRights> cut, string column) =>
        cut.Find($"#fonction-{column}-{SiteFeatures.AllTheMons}");

    private static AngleSharp.Dom.IElement SaveButton(IRenderedComponent<AccessRights> cut) =>
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Enregistrer");

    private static AngleSharp.Dom.IElement CancelButton(IRenderedComponent<AccessRights> cut) =>
        cut.FindAll("button").First(b => b.TextContent.Trim() == "Annuler");

    [Fact]
    public void Page_OneSectionPerMainMenu_WithItsPages()
    {
        SignInAdmin();
        var cut = RightsPage();

        // Les menus, puis les fonctionnalités
        Assert.Equal([.. SiteMenus.Sections.Select(s => s.Key), "fonctionnalites"], cut.FindAll("table.droits").Select(t => t.GetAttribute("data-section")));
        var games = cut.Find("table[data-section=mini-jeux]");
        Assert.Equal(["Mini-jeux", "Échecs", "Cache-cache"], games.QuerySelectorAll("tbody td:first-child").Select(th => th.TextContent.Trim()));
        Assert.Equal(["Menu", "Joueurs", "Visiteurs"], games.QuerySelectorAll("thead th").Select(th => th.TextContent.Trim()));
        Assert.All(cut.FindAll("input[id^=droit-]"), box => Assert.True(box.HasAttribute("checked"))); // menus : tout ouvert
        Assert.True(SaveButton(cut).HasAttribute("disabled")); // rien à enregistrer
    }

    [Fact]
    public async Task Page_SavesOnlyWithTheButton()
    {
        SignInAdmin();
        var cut = RightsPage();

        Box(cut, "joueurs", "parc").Change(false);
        Box(cut, "visiteurs", "echecs").Change(false);

        Assert.Contains("Modifications non enregistrées.", cut.Markup);
        Assert.True((await Rights.CurrentAsync()).Allows(MenuAudience.Players, "parc")); // pas encore appliqué
        SaveButton(cut).Click();

        cut.WaitForAssertion(() => Assert.Contains(MenuRightsService.SavedMessage, cut.Markup));
        var saved = await Rights.CurrentAsync();
        Assert.Equal(["parc"], saved.ClosedToPlayers);
        Assert.Equal(["echecs"], saved.HiddenFromVisitors);
        Assert.True(SaveButton(cut).HasAttribute("disabled"));
        Assert.DoesNotContain("Modifications non enregistrées.", cut.Markup);
    }

    [Fact]
    public void Page_UncheckedMainMenu_GreysItsPages_InItsColumnOnly()
    {
        SignInAdmin();
        var cut = RightsPage();

        Box(cut, "joueurs", "inventaire").Change(false);

        Assert.True(Box(cut, "joueurs", "banque-objets").HasAttribute("disabled"));
        Assert.True(Box(cut, "joueurs", "banque-objets").HasAttribute("checked")); // garde sa valeur
        Assert.False(Box(cut, "visiteurs", "banque-objets").HasAttribute("disabled"));
        Assert.False(Box(cut, "joueurs", "inventaire").HasAttribute("disabled"));

        Box(cut, "joueurs", "inventaire").Change(true);
        Assert.False(Box(cut, "joueurs", "banque-objets").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Page_Cancel_GoesBackToTheSavedRights()
    {
        SignInAdmin();
        await SetRights(["rubans"]);
        var cut = RightsPage();
        Assert.False(Box(cut, "joueurs", "rubans").HasAttribute("checked"));

        Box(cut, "joueurs", "rubans").Change(true);
        Box(cut, "joueurs", "gts").Change(false);
        CancelButton(cut).Click();

        Assert.False(Box(cut, "joueurs", "rubans").HasAttribute("checked"));
        Assert.True(Box(cut, "joueurs", "gts").HasAttribute("checked"));
        Assert.True(CancelButton(cut).HasAttribute("disabled"));
        Assert.Equal(["rubans"], (await Rights.CurrentAsync()).ClosedToPlayers);
    }

    [Fact]
    public async Task Page_RoleRemovedMeanwhile_IsRefused()
    {
        SignInAdmin();
        var cut = RightsPage();
        using (var db = Db.NewContext())
        {
            db.UserRoles.RemoveRange(db.UserRoles.Where(r => r.UserId == "sacha"));
            await db.SaveChangesAsync();
        }

        Box(cut, "joueurs", "parc").Change(false);
        SaveButton(cut).Click();

        cut.WaitForAssertion(() => Assert.Contains(AdminService.NotAdminMessage, cut.Find(".alert-danger").TextContent));
        Assert.True((await Rights.CurrentAsync()).Allows(MenuAudience.Players, "parc"));
    }

    [Fact]
    public async Task Page_Themes_HaveNoBoxForVisitors_AndClosingThemErasesThePlayersChoice()
    {
        SignInAdmin();
        UpdateUser("sacha", u => u.Theme = SiteThemes.Pokedex);
        var cut = RightsPage();
        Assert.Empty(cut.FindAll("#fonction-visiteurs-themes"));
        Assert.False(cut.Find("#fonction-joueurs-themes").HasAttribute("checked"));

        cut.Find("#fonction-joueurs-themes").Change(true);
        SaveButton(cut).Click();
        cut.WaitForAssertion(() => Assert.Contains(MenuRightsService.SavedMessage, cut.Markup));
        Assert.True((await Rights.CurrentAsync()).HasFeature(MenuAudience.Players, SiteFeatures.Themes));
        UpdateUser("ondine", u => u.Theme = SiteThemes.Classic);

        cut.Find("#fonction-joueurs-themes").Change(false);
        SaveButton(cut).Click();
        cut.WaitForAssertion(() => Assert.Null(Rows<ApplicationUser>().Single(u => u.Id == "ondine").Theme));
        Assert.Equal(SiteThemes.Pokedex, Rows<ApplicationUser>().Single(u => u.Id == "sacha").Theme); // administrateur

        // Valeur trafiquée : jamais ouverts aux visiteurs
        await Rights.SaveAsync("sacha", MenuRights.AllOpen with { FeaturesForVisitors = new HashSet<string> { SiteFeatures.Themes } });
        Assert.Empty((await Rights.CurrentAsync()).FeaturesForVisitors);
    }

    [Fact]
    public async Task Page_AllTheMons_ClosedAtFirst_OpenedWithTheButton()
    {
        SignInAdmin();
        var cut = RightsPage();

        var row = cut.Find("tr[data-fonction=all-the-mons]");
        Assert.Contains("All the Mons", row.TextContent);
        Assert.Contains("Mondes Minecraft", row.TextContent);
        Assert.False(FeatureBox(cut, "joueurs").HasAttribute("checked"));
        Assert.False(FeatureBox(cut, "visiteurs").HasAttribute("checked"));

        FeatureBox(cut, "joueurs").Change(true);

        Assert.Contains("Modifications non enregistrées.", cut.Markup);
        Assert.False((await Rights.CurrentAsync()).HasFeature(MenuAudience.Players, SiteFeatures.AllTheMons)); // pas encore appliqué
        SaveButton(cut).Click();

        cut.WaitForAssertion(() => Assert.Contains(MenuRightsService.SavedMessage, cut.Markup));
        var saved = await Rights.CurrentAsync();
        Assert.True(saved.HasFeature(MenuAudience.Players, SiteFeatures.AllTheMons));
        Assert.False(saved.HasFeature(MenuAudience.Visitors, SiteFeatures.AllTheMons));
        Assert.True(FeatureBox(cut, "joueurs").HasAttribute("checked"));

        // « Annuler » revient à ce qui est enregistré
        FeatureBox(cut, "joueurs").Change(false);
        FeatureBox(cut, "visiteurs").Change(true);
        CancelButton(cut).Click();
        Assert.True(FeatureBox(cut, "joueurs").HasAttribute("checked"));
        Assert.False(FeatureBox(cut, "visiteurs").HasAttribute("checked"));
        Assert.DoesNotContain("Modifications non enregistrées.", cut.Markup);
    }

    // --- Confidentialité ---

    [Fact]
    public async Task PrivacyPage_NamesBattlesAndConsoles_OnlyWhenOpenToPlayers()
    {
        var open = RenderAnonymous<Privacy>();
        Assert.Contains("tes offres de la GTS, tes combats et les résultats de tes mini-jeux ;", open.Text());
        Assert.Contains("les résultats de tes échanges, combats et mini-jeux, sans ton pseudo ;", open.Text());
        Assert.Single(open.FindAll(".privacy-consoles"));

        await SetRights([SiteMenus.BattlesKey, SiteMenus.SyncKey]);
        var closed = RenderAnonymous<Privacy>();
        Assert.Contains("tes offres de la GTS et les résultats de tes mini-jeux ;", closed.Text());
        Assert.Contains("les résultats de tes échanges et mini-jeux, sans ton pseudo ;", closed.Text());
        Assert.DoesNotContain("combat", closed.Find(".legal-text").TextContent);
        Assert.DoesNotContain("3DS", closed.Find(".legal-text").TextContent);
    }
}
