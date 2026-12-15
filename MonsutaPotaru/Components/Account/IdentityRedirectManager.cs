using Microsoft.AspNetCore.Components;

namespace MonsutaPotaru.Components.Account;

internal sealed class IdentityRedirectManager(NavigationManager navigationManager)
{
    public const string StatusCookieName = "Identity.StatusMessage";

    private static readonly CookieBuilder StatusCookieBuilder = new()
    {
        SameSite = SameSiteMode.Strict,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromSeconds(5),
    };

    /// <summary>Message affiché par <c>StatusMessage</c> sur la page suivante (cookie de quelques secondes).</summary>
    public static void AppendStatus(HttpContext context, string message) =>
        context.Response.Cookies.Append(StatusCookieName, message, StatusCookieBuilder.Build(context));

    public void RedirectTo(string? uri)
    {
        uri = LocalPath(uri ?? "");

        // Rendu statique, .NET 10 (BlazorDisableThrowNavigationException dans le .csproj) : NavigateTo ne lance plus
        // d'exception, la redirection part à la fin du rendu. Le code qui suit s'exécute donc : l'appelant doit sortir
        // (return) juste après.
        navigationManager.NavigateTo(uri);
    }

    /// <summary>
    /// Adresse sur le site seulement (contre les redirections vers un autre site, par le <c>ReturnUrl</c> d'un lien piégé) :
    /// un chemin relatif tel quel, sauf « //hôte » et « /\hôte » que le navigateur lit comme un autre site ; une adresse
    /// complète du site ramenée à son chemin ; toute autre, l'accueil.
    /// </summary>
    private string LocalPath(string uri)
    {
        if (Uri.IsWellFormedUriString(uri, UriKind.Relative))
            return uri.StartsWith("//", StringComparison.Ordinal) || uri.StartsWith("/\\", StringComparison.Ordinal) ? "" : uri;
        return uri.StartsWith(navigationManager.BaseUri, StringComparison.OrdinalIgnoreCase) ? navigationManager.ToBaseRelativePath(uri) : "";
    }

    public void RedirectTo(string uri, Dictionary<string, object?> queryParameters)
    {
        var uriWithoutQuery = navigationManager.ToAbsoluteUri(uri).GetLeftPart(UriPartial.Path);
        var newUri = navigationManager.GetUriWithQueryParameters(uriWithoutQuery, queryParameters);
        RedirectTo(newUri);
    }

    public void RedirectToWithStatus(string uri, string message, HttpContext context)
    {
        AppendStatus(context, message);
        RedirectTo(uri);
    }

    private string CurrentPath => navigationManager.ToAbsoluteUri(navigationManager.Uri).GetLeftPart(UriPartial.Path);

    public void RedirectToCurrentPage() => RedirectTo(CurrentPath);

    public void RedirectToCurrentPageWithStatus(string message, HttpContext context)
        => RedirectToWithStatus(CurrentPath, message, context);
}
