using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Pages d'un joueur sanctionné (<c>/Account/Suspendu</c>, <c>/Account/Pseudo</c>) : qui a décidé (un administrateur ou le
/// filtre automatique du site), pourquoi, et à qui écrire pour contester. Son propre site : adresse de contact réglée.
/// </summary>
public sealed class SanctionPagesTests : IDisposable
{
    private const string Contact = "site@exemple.fr";

    private readonly SiteFactory site = new() { Contact = Contact };

    public void Dispose() => site.Dispose();

    /// <summary>Compte créé sans passer par l'inscription ; règlement déjà accepté, sinon sa page passerait avant.</summary>
    private async Task<string> AccountAsync(string pseudo, string? role = null)
    {
        using var scope = site.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser { UserName = pseudo, Email = $"{pseudo}@exemple.fr", RulesVersion = SiteRules.Version };
        Assert.True((await users.CreateAsync(user, SiteFactory.Password)).Succeeded);
        if (role is not null)
            Assert.True((await users.AddToRoleAsync(user, role)).Succeeded);
        return user.Id;
    }

    private async Task DoAsync<T>(Func<T, Task<AdminResult>> action) where T : notnull
    {
        using var scope = site.Services.CreateScope();
        var result = await action(scope.ServiceProvider.GetRequiredService<T>());
        Assert.True(result.Ok, result.Message);
    }

    /// <summary>Le joueur se connecte et ouvre sa collection : la page où le site l'envoie.</summary>
    private async Task<IElement> PageOfAsync(string pseudo, string expectedPath)
    {
        var browser = site.Browser();
        await SiteTests.Submit(browser, "/Account/Login", "login", new Dictionary<string, string>
        {
            ["Input.Email"] = $"{pseudo}@exemple.fr",
            ["Input.Password"] = SiteFactory.Password,
        });
        var page = await browser.GetAsync("/collection");
        Assert.EndsWith(expectedPath, page.RequestMessage!.RequestUri!.AbsolutePath);
        return new HtmlParser().ParseDocument(await page.Content.ReadAsStringAsync()).Body!;
    }

    private static string[] Lines(IElement page, string selector) =>
        [.. page.QuerySelectorAll(selector).Select(p => PageTestExtensions.Normalize(p.TextContent))];

    private static void AssertSaysWhereToContest(IElement page) =>
        Assert.Equal($"mailto:{Contact}", page.QuerySelector(".sanction-contest a")?.GetAttribute("href"));

    [Fact]
    public async Task PseudoImposedByTheFilter_SaysItIsTheSite_NotAnAdministrator()
    {
        var admin = await AccountAsync("Arbitre", SiteRoles.Admin);
        await AccountAsync("Patate");
        await DoAsync<NameModerationService>(m => m.AddAsync(admin, NameRuleKind.Word, "patate"));

        var page = await PageOfAsync("Patate", "/Account/Pseudo");

        Assert.Equal(
        [
            "Le site t'a demandé de choisir un autre pseudo (filtre automatique).",
            $"Motif : {NameModerationService.PseudoReason}",
        ], Lines(page, "#pseudo-impose p:not(.sanction-contest)"));
        AssertSaysWhereToContest(page);
    }

    [Fact]
    public async Task PseudoImposedByAnAdministrator_SaysSo()
    {
        var admin = await AccountAsync("Arbitre", SiteRoles.Admin);
        var player = await AccountAsync("Patate");
        await DoAsync<ModerationService>(m => m.RequirePseudoChangeAsync(admin, player, "Pseudo grossier."));

        var page = await PageOfAsync("Patate", "/Account/Pseudo");

        Assert.Equal(["Un administrateur t'a demandé de choisir un autre pseudo.", "Motif : Pseudo grossier."],
            Lines(page, "#pseudo-impose p:not(.sanction-contest)"));
        AssertSaysWhereToContest(page);
    }

    [Fact]
    public async Task Suspension_SaysWhereToContest()
    {
        var admin = await AccountAsync("Arbitre", SiteRoles.Admin);
        var player = await AccountAsync("Tricheur");
        await DoAsync<ModerationService>(m => m.SuspendAsync(admin, player, null, "Triche à la GTS."));

        var page = await PageOfAsync("Tricheur", "/Account/Suspendu");

        Assert.Equal(["Triche à la GTS."], Lines(page, "#suspension-motif"));
        AssertSaysWhereToContest(page);
    }
}
