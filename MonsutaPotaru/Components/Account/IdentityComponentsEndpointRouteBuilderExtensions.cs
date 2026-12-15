using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using MonsutaPotaru.Components.Account;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace Microsoft.AspNetCore.Routing;

internal static class IdentityComponentsEndpointRouteBuilderExtensions
{
    // Points d'accès des pages du compte (Components/Account/Pages) : déconnexion, téléchargement des données personnelles.
    public static IEndpointConventionBuilder MapAdditionalIdentityEndpoints(this IEndpointRouteBuilder endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);

        var accountGroup = endpoints.MapGroup("/Account");

        accountGroup.MapPost("/Logout", async (
            ClaimsPrincipal user,
            [FromServices] SignInManager<ApplicationUser> signInManager,
            [FromServices] DebugMode debugMode,
            [FromForm] string returnUrl) =>
        {
            if (user.FindFirstValue(ClaimTypes.NameIdentifier) is { } userId)
                debugMode.Set(userId, false); // le mode debug s'arrête à la déconnexion
            await signInManager.SignOutAsync();
            return TypedResults.LocalRedirect($"~/{returnUrl}");
        });

        var manageGroup = accountGroup.MapGroup("/Manage").RequireAuthorization();

        // Tout ce que garde le compte, en zip (PersonalDataService). Écrit dans un fichier temporaire effacé à la fin de
        // l'envoi : un monde Minecraft peut peser plusieurs Mo, rien n'est gardé en mémoire.
        manageGroup.MapPost("/DownloadPersonalData", async (
            HttpContext context,
            [FromServices] UserManager<ApplicationUser> userManager,
            [FromServices] PersonalDataService personalData,
            [FromServices] AccountLimiter limiter) =>
        {
            var user = await userManager.GetUserAsync(context.User);
            if (user is null)
                return Results.NotFound("Ce compte n'existe plus.");
            if (!limiter.TryExport(user.Id))
            {
                IdentityRedirectManager.AppendStatus(context, AccountService.AsError(AccountLimiter.TooManyExportsMessage));
                return Results.LocalRedirect("~/Account/Manage/PersonalData");
            }

            var file = new FileStream(Path.GetTempFileName(), FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920,
                FileOptions.DeleteOnClose | FileOptions.Asynchronous);
            try
            {
                if (!await personalData.WriteAsync(user.Id, file, context.RequestAborted))
                {
                    await file.DisposeAsync();
                    return Results.NotFound("Ce compte n'existe plus.");
                }
            }
            catch
            {
                await file.DisposeAsync(); // fichier temporaire effacé même si l'écriture échoue
                throw;
            }
            file.Position = 0;
            return Results.File(file, "application/zip", personalData.FileName(user.UserName)); // fermé (donc effacé) après l'envoi
        });

        return accountGroup;
    }
}
