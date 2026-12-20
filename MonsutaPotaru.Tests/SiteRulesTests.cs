using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Account.Shared;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Règlement du site : page ouverte à tous, version acceptée gardée dans le compte, pages fermées tant que la version en
/// vigueur n'est pas acceptée ; mention de la bêta sur l'accueil. Les formulaires (inscription, accord) : SiteTests.
/// </summary>
public sealed class SiteRulesTests : PageTestContext
{
    private AccountRestrictions Restrictions => Services.GetRequiredService<AccountRestrictions>();

    private ApplicationUser User(string id)
    {
        using var db = Db.NewContext();
        return db.Users.AsNoTracking().Single(u => u.Id == id);
    }

    /// <summary>Relit la base comme au démarrage du site : c'est là qu'une nouvelle version du règlement prend effet.</summary>
    private async Task RestartAsync()
    {
        await using var db = Db.NewContext();
        await Restrictions.LoadAsync(db);
    }

    [Fact]
    public void RulesPage_ShowsTheVersion_TheAge_AndTheContact()
    {
        Db.Config["Mail:Address"] = "site@exemple.fr";
        var cut = RenderAnonymous<Rules>();

        Assert.Equal("Règlement", cut.Find(".page-header-title").TextContent.Trim());
        Assert.Matches(@"^Version \d+, du \d{1,2} \p{L}+ 20\d\d\.$", cut.Find(".rules-version").TextContent);
        Assert.Contains($"Tu dois avoir {SiteRules.MinimumAge} ans ou plus.", cut.Text());
        Assert.Equal("mailto:site@exemple.fr", cut.Find(".rules-contact a").GetAttribute("href"));
        Assert.Equal("site@exemple.fr", cut.Find(".rules-contact a").TextContent);
    }

    /// <summary>Un seul bloc, une section numérotée par sujet, et une phrase courte par ligne (demandes de l'utilisateur).</summary>
    [Fact]
    public void RulesPage_IsOneBlock_WithNumberedSections_AndShortLines()
    {
        var cut = RenderAnonymous<Rules>();
        Assert.Single(cut.FindAll(".block"));
        var titles = cut.FindAll(".site-rules section h2").Select(t => t.TextContent).ToList();
        Assert.Equal(10, titles.Count);
        Assert.All(titles, (title, i) => Assert.StartsWith($"{i + 1}. ", title));
        Assert.All(cut.FindAll(".site-rules p, .site-rules li"), line =>
        {
            var text = PageTestExtensions.Normalize(line.TextContent);
            Assert.InRange(text.Length, 1, 115);
            Assert.DoesNotContain(". ", text); // deux phrases : deux lignes
        });
        Assert.Equal("Le site est codé avec une IA.", cut.Find(".rules-ai").TextContent);
    }

    [Fact]
    public void RulesPage_WithoutAnAddress_SendsToTheAdministrator()
    {
        Db.Config["Mail:Address"] = " ";
        var cut = RenderAnonymous<Rules>();
        Assert.Empty(cut.FindAll(".rules-contact a"));
        Assert.Contains("Écris à l'administrateur du site.", cut.Find(".rules-contact").TextContent);
    }

    [Fact]
    public void RulesPage_IsNeverClosedByTheRights()
    {
        Assert.Empty(SiteMenus.PagesFor(SiteRules.Page));
        Assert.Contains(SiteMenus.Information.Pages, p => p.Href == SiteRules.Page);
    }

    [Fact]
    public async Task Accept_NotesTheVersionAndTheDate_Once()
    {
        UpdateUser("sacha", u => u.RulesVersion = SiteRules.Version - 1); // une version d'avant
        UpdateUser("pierre", u => (u.RulesVersion, u.RulesAcceptedAt) = (SiteRules.Version, new DateTime(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc)));
        await RestartAsync();
        Assert.True(Restrictions.MustAcceptRules("sacha"));
        Assert.True(Restrictions.MustAcceptRules("ondine")); // compte d'avant le règlement : rien d'accepté
        Assert.False(Restrictions.MustAcceptRules("pierre"));
        Assert.False(Restrictions.MustAcceptRules(null)); // visiteur

        var accounts = Services.GetRequiredService<AccountService>();
        await accounts.AcceptRulesAsync("sacha");
        Assert.False(Restrictions.MustAcceptRules("sacha"));
        Assert.True(Restrictions.MustAcceptRules("ondine"));
        Assert.Equal(SiteRules.Version, User("sacha").RulesVersion);
        Assert.InRange(User("sacha").RulesAcceptedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
        Assert.Null(User("ondine").RulesVersion);

        // Formulaire envoyé une deuxième fois : la date du premier accord reste.
        await accounts.AcceptRulesAsync("pierre");
        Assert.Equal(new DateTime(2026, 12, 25, 10, 0, 0), User("pierre").RulesAcceptedAt);

        await RestartAsync();
        Assert.False(Restrictions.MustAcceptRules("sacha")); // gardé en base, pas seulement en mémoire
    }

    [Theory]
    [InlineData("reglement")]
    [InlineData("credits")]
    [InlineData("Account/Reglement")]
    [InlineData("Account/Manage/PersonalData")]
    [InlineData("Account/Manage/DeletePersonalData")]
    public async Task Guard_BeforeAccepting_LeavesTheseOpen(string page)
    {
        await RestartAsync();
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(page);
        var cut = Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>La page</p>"));
        cut.Find("#page");
        Assert.EndsWith(page, navigation.Uri);
        Assert.Empty(cut.FindAll(".email-reminder")); // il mène à « Profil », encore fermé
    }

    [Theory]
    [InlineData("")]
    [InlineData("collection")]
    [InlineData("Account/Manage")]
    public async Task Guard_BeforeAccepting_SendsToTheRules_ThenOpensEverything(string page)
    {
        await RestartAsync();
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(page);
        var cut = Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>La page</p>"));
        Assert.Empty(cut.FindAll("#page"));
        Assert.EndsWith("/Account/Reglement", navigation.Uri);

        await Services.GetRequiredService<AccountService>().AcceptRulesAsync("sacha");
        navigation.NavigateTo(page);
        Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>La page</p>")).Find("#page");
        Assert.EndsWith("/" + page, navigation.Uri);
    }

    [Fact]
    public async Task Guard_ASuspendedAccount_SeesItsSuspensionFirst()
    {
        UpdateUser("sacha", u => (u.SuspendedUntil, u.SuspensionReason) = (DateTime.MaxValue, "Triche."));
        await RestartAsync();
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("collection");
        Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>La page</p>"));
        Assert.EndsWith("/Account/Suspendu", navigation.Uri);
    }

    [Fact]
    public void Home_SaysTheSiteIsInBeta_UntilItOpens()
    {
        Assert.Contains("on s'y inscrit sur invitation", RenderAnonymous<Home>().Find(".home-beta").TextContent); // sans réglage : en bêta
        Db.Config["Bank:Beta"] = "false";
        Assert.Empty(RenderAnonymous<Home>().FindAll(".home-beta"));
    }
}
