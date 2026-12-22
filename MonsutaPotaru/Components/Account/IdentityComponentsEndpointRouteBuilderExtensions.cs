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
            // Place rendue à la toute fin de la réponse, l'archive envoyée et effacée : un téléchargement ralenti exprès n'en
            // laisse pas s'accumuler d'autres sur le disque.
            var turn = limiter.ExportTurn(user.Id);
            context.Response.RegisterForDispose(turn);
            if (!turn.IsAcquired || !limiter.TryExport(user.Id))
            {
                var refusal = turn.IsAcquired ? AccountLimiter.TooManyExportsMessage : AccountLimiter.ExportInProgressMessage;
                IdentityRedirectManager.AppendStatus(context, AccountService.AsError(refusal));
                return Results.LocalRedirect("~/Account/Manage/PersonalData");
            }

            // Nom tiré au hasard et fichier forcément nouveau (CreateNew) : personne ne peut le préparer à l'avance dans le
            // dossier temporaire partagé pour lire ou remplacer l'archive.
            var path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            var file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920,
                FileOptions.DeleteOnClose | FileOptions.Asynchronous);
            var sent = false;
            try
            {
                if (!await personalData.WriteAsync(user.Id, file, context.RequestAborted))
                    return Results.NotFound("Ce compte n'existe plus.");
                file.Position = 0;
                sent = true;
                return Results.File(file, "application/zip", personalData.FileName(user.UserName)); // fermé (donc effacé) après l'envoi
            }
            finally
            {
                if (!sent)
                    await file.DisposeAsync(); // fichier temporaire effacé : compte disparu, ou écriture ratée
            }
        });

        return accountGroup;
    }
}
