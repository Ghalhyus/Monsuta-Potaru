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
    private static void AssertReadable(IRenderedComponent<IComponent> cut, int sections = 10)
    {
        Assert.Single(cut.FindAll(".block"));
        var titles = cut.FindAll(".legal-text section h2").Select(t => t.TextContent).ToList();
        Assert.Equal(sections, titles.Count);
        Assert.All(titles, (title, i) => Assert.StartsWith($"{i + 1}. ", title));
        Assert.All(cut.FindAll(".legal-text p, .legal-text li"), line =>
        {
            var text = PageTestExtensions.Normalize(line.TextContent);
            Assert.InRange(text.Length, 1, 115);
            Assert.DoesNotContain(". ", text); // deux phrases : deux lignes
        });
    }

    [Fact]
    public void RulesPage_IsReadable_AndSaysTheSiteIsCodedWithAnAi()
    {
        var cut = RenderAnonymous<Rules>();
        AssertReadable(cut);
        Assert.Equal("Le site est codé avec une IA.", cut.Find(".rules-ai").TextContent);
        Assert.Single(cut.FindAll("a[href=confidentialite]"));
    }

    [Fact]
    public void RulesPage_SaysAFilterDecidesAlone_AndHowToAskAPerson()
    {
        Db.Config["Mail:Address"] = "site@exemple.fr";
        var cut = RenderAnonymous<Rules>();
        Assert.Equal(2, cut.FindAll(".rules-filter li").Count); // Pokémon caché, pseudo à changer
        Assert.Equal("Le filtre peut se tromper : écris à site@exemple.fr pour qu'une personne revoie sa décision.",
            PageTestExtensions.Normalize(cut.Find(".rules-filter-contest").TextContent));
        Assert.Equal("mailto:site@exemple.fr", cut.Find(".rules-filter-contest a").GetAttribute("href"));
        Assert.Equal(1, SiteRules.Version); // le texte décrit ce qui existait déjà : rien à accepter de nouveau
    }

    [Fact]
    public void PrivacyPage_SaysWhoHowLongAndWhichRights()
    {
        Db.Config["Mail:Address"] = "site@exemple.fr";
        var cut = RenderAnonymous<Privacy>();
        AssertReadable(cut);
        Assert.Matches(@"^Mise à jour le \d{1,2} \p{L}+ 20\d\d\.$", cut.Find(".privacy-date").TextContent);
        Assert.Equal("Le responsable est Ghalhyus, un particulier, éditeur du site.", cut.Find(".privacy-publisher").TextContent);
        Assert.Equal("Une sauvegarde refusée à l'envoi : jusqu'à la décision d'un administrateur, ou la suppression de ton compte.",
            cut.Find(".privacy-refused").TextContent);
        Assert.Equal("Le journal du serveur, avec les adresses IP : 6 mois au plus.", cut.Find(".privacy-journal").TextContent);
        Assert.Equal(2, cut.FindAll("a[href='mailto:site@exemple.fr']").Count); // responsable, droits
        var text = cut.Text();
        Assert.Contains("les 10 dernières de chacune, 250 Mo au plus par compte.", text);
        Assert.Contains("Celles d'une sauvegarde que tu supprimes : 30 jours.", text);
        Assert.Contains("OVHcloud", text);
        Assert.Contains("contrat", text); // les deux bases légales, que le RGPD oblige à nommer
        Assert.Contains("intérêt légitime", text);
        Assert.Contains("Gmail", text);
        Assert.Single(cut.FindAll("a[href='https://www.cnil.fr/fr/plaintes']"));
    }

    [Fact]
    public void LegalNoticePage_NamesThePublisherAndTheHost()
    {
        Db.Config["Mail:Address"] = "site@exemple.fr";
        var cut = RenderAnonymous<LegalNotice>();
        AssertReadable(cut, sections: 5);
        Assert.Equal("Monsuta Potaru est édité par Ghalhyus, un particulier, à titre non professionnel.", cut.Find(".legal-publisher").TextContent);
        var host = cut.Find(".legal-host").TextContent; // nom et adresse de l'hébergeur : exigés par la loi d'un éditeur anonyme
        Assert.Contains("OVH SAS", host);
        Assert.Contains("2 rue Kellermann, 59100 Roubaix, France", host);
        Assert.Equal(2, cut.FindAll("a[href='mailto:site@exemple.fr']").Count); // éditeur, signalement
        Assert.Equal(["credits", "reglement", "confidentialite"],
            cut.FindAll(".legal-text a").Select(a => a.GetAttribute("href")!).Where(h => !h.Contains(':')));
    }

    [Fact]
    public void LegalNoticePage_SaysHowToReport_AndWhatTheAnswerHolds()
    {
        var cut = RenderAnonymous<LegalNotice>();
        Assert.Equal("Les autorités peuvent aussi écrire à cette adresse, en français.", cut.Find(".legal-authorities").TextContent);
        Assert.Equal(
        [
            "ce que tu as vu, et à quel endroit du site ;",
            "pourquoi il faut le retirer ;",
            "ton nom.",
        ], cut.FindAll(".legal-report li").Select(l => l.TextContent));
        Assert.Equal("Tu recevras une réponse avec la décision, et la façon de la contester.", cut.Find(".legal-report-answer").TextContent);
        Assert.DoesNotContain("DSA", cut.Text()); // ni « conforme », ni « non concerné » : choix de l'utilisateur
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
    public void InformationPages_AreNeverClosedByTheRights()
    {
        Assert.Empty(SiteMenus.PagesFor(SiteRules.Page));
        Assert.Empty(SiteMenus.PagesFor(SiteRules.PrivacyPage));
        Assert.Empty(SiteMenus.PagesFor(SiteRules.LegalNoticePage));
        Assert.Contains(SiteMenus.Information.Pages, p => p.Href == SiteRules.Page);
        Assert.Contains(SiteMenus.Information.Pages, p => p.Href == SiteRules.PrivacyPage);
        Assert.Contains(SiteMenus.Information.Pages, p => p.Href == SiteRules.LegalNoticePage);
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
    [InlineData("confidentialite")]
    [InlineData("mentions-legales")]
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
