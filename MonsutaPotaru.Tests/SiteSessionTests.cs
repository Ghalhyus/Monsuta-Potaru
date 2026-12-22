using System.Net;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Connexions et téléchargements d'un compte sur le site entier (<see cref="SiteFactory"/>). À part de <see cref="SiteTests"/> :
/// le site limite les connexions par minute et par adresse, et ces tests en font beaucoup.
/// </summary>
public sealed class SiteSessionTests(SiteFactory site) : IClassFixture<SiteFactory>
{
    /// <summary>Compte à l'adresse confirmée, règlement accepté ; rend son identifiant.</summary>
    private async Task<string> CreateAsync(string pseudo, string email)
    {
        using var scope = site.Services.CreateScope();
        var user = new ApplicationUser { UserName = pseudo, Email = email, EmailConfirmed = true, RulesVersion = SiteRules.Version };
        Assert.True((await scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().CreateAsync(user, SiteFactory.Password)).Succeeded);
        return user.Id;
    }

    /// <summary>
    /// Un cookie volé, ou un autre appareil : le mot de passe changé (« Profil » ou lien reçu par mail) l'arrête à sa requête
    /// suivante, pas une demi-heure après. Le navigateur qui change le mot de passe, lui, reste connecté.
    /// </summary>
    [Fact]
    public async Task ANewPassword_EndsTheOtherSessions_AtTheirNextPage()
    {
        const string email = "sessions@exemple.fr";
        var mine = site.Browser();
        await CreateAsync("Sessions", email);
        await SiteTests.Login(mine, email);
        var thief = site.Browser();
        await SiteTests.Login(thief, email);
        Assert.Equal("/collection", await PathAsync(thief, "/collection"));

        await SiteTests.Submit(mine, "/Account/Manage", "change-password", new Dictionary<string, string>
        {
            ["PasswordInput.OldPassword"] = SiteFactory.Password,
            ["PasswordInput.NewPassword"] = "Nouveau-mot-2",
            ["PasswordInput.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.Equal("/Account/Login", await PathAsync(thief, "/collection"));
        Assert.Equal("/collection", await PathAsync(mine, "/collection"));

        // Par le lien de « Mot de passe oublié », ouvert sans être connecté : toutes les connexions s'arrêtent.
        var other = site.Browser();
        await SiteTests.Submit(other, "/Account/ForgotPassword", "forgot-password", new Dictionary<string, string> { ["Input.Email"] = email });
        await SiteTests.Submit(other, await site.Mails.LinkToAsync(email), "reset-password", new Dictionary<string, string>
        {
            ["Input.Password"] = SiteFactory.Password,
            ["Input.ConfirmPassword"] = SiteFactory.Password,
        });
        Assert.Equal("/Account/Login", await PathAsync(mine, "/collection"));
        await SiteTests.Login(mine, email);
        Assert.Equal("/collection", await PathAsync(mine, "/collection"));
    }

    /// <summary>
    /// Export des données : un seul à la fois par compte, la place gardée jusqu'à la fin du téléchargement (l'archive reste
    /// sur le disque du serveur tant que le navigateur ne l'a pas toute lue).
    /// </summary>
    [Fact]
    public async Task ASecondExport_WaitsForTheEndOfTheFirst()
    {
        var browser = site.Browser();
        var userId = await CreateAsync("Exporteur", "export@exemple.fr");
        await SiteTests.Login(browser, "export@exemple.fr");
        async Task<HttpResponseMessage> Export()
        {
            var form = new HtmlParser().ParseDocument(await browser.GetStringAsync("/Account/Manage/PersonalData")).QuerySelectorAll("form")
                .First(f => f.GetAttribute("action")?.Contains("DownloadPersonalData") == true);
            return await browser.PostAsync("/Account/Manage/DownloadPersonalData", new FormUrlEncodedContent(
                form.QuerySelectorAll("input[name]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "")));
        }

        using (site.Services.GetRequiredService<AccountLimiter>().ExportTurn(userId)) // un téléchargement en cours
            Assert.Contains("déjà en cours", WebUtility.HtmlDecode(await (await Export()).Content.ReadAsStringAsync()));
        // Fini : la place est rendue, ici puis après chaque export.
        for (var i = 0; i < 2; i++)
            Assert.Equal("application/zip", (await Export()).Content.Headers.ContentType?.MediaType);
    }

    /// <summary>Page où mène vraiment cette adresse (la connexion, pour un visiteur).</summary>
    private static async Task<string> PathAsync(HttpClient browser, string url) =>
        (await browser.GetAsync(url)).RequestMessage!.RequestUri!.AbsolutePath;
}
