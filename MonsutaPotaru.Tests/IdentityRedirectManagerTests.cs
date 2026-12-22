using Microsoft.AspNetCore.Components;
using MonsutaPotaru.Components.Account;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Redirection après la connexion ou l'inscription (<c>ReturnUrl</c>) : toujours sur le site. Avec le vrai formulaire :
/// <c>SiteTests.Login_NeverRedirectsToAnotherSite</c> (peu de cas : les connexions sont limitées par minute).
/// </summary>
public sealed class IdentityRedirectManagerTests
{
    /// <summary>Retient l'adresse complète où mène la redirection, calculée comme par le rendu statique.</summary>
    private sealed class RecordingNavigation : NavigationManager
    {
        public RecordingNavigation() => Initialize("https://site.example/", "https://site.example/Account/Login");

        public string? Target { get; private set; }

        protected override void NavigateToCore(string uri, NavigationOptions options) => Target = ToAbsoluteUri(uri).AbsoluteUri;
    }

    private static string? TargetOf(string? returnUrl)
    {
        var navigation = new RecordingNavigation();
        new IdentityRedirectManager(navigation).RedirectTo(returnUrl);
        return navigation.Target;
    }

    [Theory]
    [InlineData("//pirate.example/connexion")]
    [InlineData(@"/\pirate.example/connexion")]
    [InlineData("https://pirate.example/connexion")]
    [InlineData("https://site.example.pirate.example/connexion")]
    [InlineData("javascript:alert(1)")]
    // L'adresse du site, puis de quoi en sortir
    [InlineData("https://site.example///pirate.example/connexion")]
    [InlineData(@"https://site.example//\pirate.example/connexion")]
    [InlineData(@"https://site.example/\\pirate.example/connexion")]
    [InlineData("https://site.example/ //pirate.example/connexion")]
    [InlineData("https://site.example/\t//pirate.example/connexion")]
    [InlineData("https://site.example/https://pirate.example/connexion")]
    public void AddressOfAnotherSite_LeadsToTheHomePage(string returnUrl) =>
        Assert.Equal("https://site.example/", TargetOf(returnUrl));

    [Theory]
    [InlineData(null, "https://site.example/")]
    [InlineData("", "https://site.example/")]
    [InlineData("parc", "https://site.example/parc")]
    [InlineData("/joueurs/sacha?onglet=1", "https://site.example/joueurs/sacha?onglet=1")]
    [InlineData("https://site.example/mini-jeux/echecs?code=x", "https://site.example/mini-jeux/echecs?code=x")]
    public void AddressOfTheSite_IsFollowed(string? returnUrl, string target) => Assert.Equal(target, TargetOf(returnUrl));
}
