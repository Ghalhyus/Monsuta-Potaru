using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Suspension d'un compte : jusqu'à <see cref="Until"/> (UTC, exclu ; <see cref="DateTime.MaxValue"/> : définitive).</summary>
public sealed record Suspension(DateTime Until, string Reason)
{
    public bool IsDefinitive => Until == DateTime.MaxValue;
}

/// <summary>
/// Comptes suspendus, à qui un pseudo est imposé ou supprimés par un administrateur (<see cref="ModerationService"/>), et
/// comptes qui doivent accepter le règlement (<see cref="SiteRules"/>),
/// gardés en mémoire (singleton, relus de la base au démarrage) : le garde des pages (<c>PseudoGuard</c>) les lit à
/// chaque page sans aller en base, et <see cref="Changed"/> fait recharger tout de suite les onglets ouverts du compte.
/// </summary>
public sealed class AccountRestrictions(TimeProvider time)
{
    private readonly ConcurrentDictionary<string, Suspension> suspended = new();
    private readonly ConcurrentDictionary<string, byte> pseudoToChange = new();
    private readonly ConcurrentDictionary<string, byte> rulesToAccept = new();
    private readonly ConcurrentDictionary<string, byte> deleted = new();
    private readonly ConcurrentDictionary<string, string> stamps = new();

    /// <summary>
    /// Un compte vient d'être suspendu, levé, renommé d'office ou supprimé, ou ses anciennes connexions s'arrêtent
    /// (identifiant du compte).
    /// </summary>
    public event Action<string>? Changed;

    /// <summary>Suspension en cours du compte, ou null (pas suspendu, ou suspension finie).</summary>
    public Suspension? SuspensionOf(string? userId) =>
        userId is not null && suspended.TryGetValue(userId, out var s) && s.Until > time.GetUtcNow().UtcDateTime ? s : null;

    /// <summary>Un administrateur a imposé à ce compte de choisir un autre pseudo, et il ne l'a pas encore fait.</summary>
    public bool MustChangePseudo(string? userId) => userId is not null && pseudoToChange.ContainsKey(userId);

    /// <summary>
    /// Ce compte n'a pas accepté la version en vigueur du règlement (<see cref="SiteRules.Version"/>). Elle ne change
    /// qu'avec une mise en ligne, donc un redémarrage : la liste lue au démarrage est complète, un compte créé ensuite
    /// l'a acceptée en s'inscrivant.
    /// </summary>
    public bool MustAcceptRules(string? userId) => userId is not null && rulesToAccept.ContainsKey(userId);

    /// <summary>Compte supprimé depuis le démarrage : son cookie de connexion est refusé, ses pages ouvertes se ferment.</summary>
    public bool IsDeleted(string? userId) => userId is not null && deleted.ContainsKey(userId);

    internal void Suspend(string userId, Suspension suspension)
    {
        suspended[userId] = suspension;
        Changed?.Invoke(userId);
    }

    internal void Lift(string userId)
    {
        suspended.TryRemove(userId, out _);
        Changed?.Invoke(userId);
    }

    internal void RequirePseudoChange(string userId)
    {
        pseudoToChange[userId] = 0;
        Changed?.Invoke(userId);
    }

    internal void PseudoChosen(string userId) => pseudoToChange.TryRemove(userId, out _);

    internal void RulesAccepted(string userId) => rulesToAccept.TryRemove(userId, out _);

    /// <summary>
    /// Mot de passe, adresse ou pseudo changés : les connexions d'avant s'arrêtent tout de suite, cookies
    /// (<see cref="ValidatePrincipalAsync"/>) et pages ouvertes (<see cref="IsOutdated"/>). Sans cela, Identity ne compare le
    /// tampon de sécurité que toutes les 30 minutes : assez pour qui a volé une connexion. Le navigateur qui a fait le
    /// changement a sa connexion renouvelée par la page.
    /// </summary>
    internal void SecurityStampChanged(string userId, string? stamp)
    {
        stamps[userId] = stamp ?? "";
        Changed?.Invoke(userId);
    }

    /// <summary>Cette connexion date d'avant le dernier changement de mot de passe, d'adresse ou de pseudo de son compte.</summary>
    public bool IsOutdated(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier) is { } id && stamps.TryGetValue(id, out var stamp) && user.FindFirstValue(StampClaim) != stamp;

    /// <summary>Tampon de sécurité dans le cookie (nom d'Identity, jamais changé dans les réglages du site).</summary>
    private static readonly string StampClaim = new ClaimsIdentityOptions().SecurityStampClaimType;

    /// <summary>
    /// Le cookie a-t-il le tampon de sécurité actuel de son compte ? Tampon gardé en mémoire (cette vérification a lieu à
    /// chaque requête, images comprises) ; la base n'est relue que s'il manque (redémarrage) ou s'il diffère.
    /// </summary>
    private async Task<bool> IsCurrentAsync(ClaimsPrincipal user, string userId, IDbContextFactory<ApplicationDbContext> dbFactory)
    {
        var known = stamps.GetValueOrDefault(userId);
        var mine = user.FindFirstValue(StampClaim);
        if (known is not null && known == mine)
            return true;
        await using var db = await dbFactory.CreateDbContextAsync();
        var current = await db.Users.Where(u => u.Id == userId).Select(u => u.SecurityStamp).FirstOrDefaultAsync() ?? "";
        // Un changement fait pendant la lecture n'est pas écrasé par la valeur lue avant lui.
        if (known is null)
            stamps.TryAdd(userId, current);
        else
            stamps.TryUpdate(userId, current, known);
        return current == mine;
    }

    internal void Delete(string userId)
    {
        rulesToAccept.TryRemove(userId, out _);
        suspended.TryRemove(userId, out _);
        pseudoToChange.TryRemove(userId, out _);
        deleted[userId] = 0;
        Changed?.Invoke(userId);
    }

    /// <summary>
    /// Au démarrage : suspensions en cours, pseudos imposés (<see cref="ModerationService.PseudoToChangePrefix"/>) et
    /// comptes qui n'ont pas accepté le règlement en vigueur.
    /// </summary>
    public async Task LoadAsync(ApplicationDbContext db)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var rows = await db.Users.AsNoTracking().Where(u => u.SuspendedUntil != null && u.SuspendedUntil > now)
            .Select(u => new { u.Id, u.SuspendedUntil, u.SuspensionReason }).ToListAsync();
        foreach (var row in rows)
            suspended[row.Id] = new(row.SuspendedUntil!.Value, row.SuspensionReason ?? "");
        foreach (var id in await db.Users.AsNoTracking()
                     .Where(u => u.UserName != null && u.UserName.StartsWith(ModerationService.PseudoToChangePrefix))
                     .Select(u => u.Id).ToListAsync())
            pseudoToChange[id] = 0;
        foreach (var id in await db.Users.AsNoTracking().Where(u => u.RulesVersion != SiteRules.Version).Select(u => u.Id).ToListAsync())
            rulesToAccept[id] = 0;
    }

    /// <summary>
    /// Vérification du cookie de connexion à chaque requête : celui d'un compte supprimé est refusé tout de suite (la
    /// personne est déconnectée), et celui d'avant un changement de mot de passe, d'adresse ou de pseudo aussi
    /// (<see cref="SecurityStampChanged"/>) ; sinon, la vérification habituelle d'Identity.
    /// </summary>
    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var restrictions = context.HttpContext.RequestServices.GetRequiredService<AccountRestrictions>();
        var userId = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (restrictions.IsDeleted(userId))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        if (userId is not null
            && !await restrictions.IsCurrentAsync(context.Principal!, userId, context.HttpContext.RequestServices.GetRequiredService<IDbContextFactory<ApplicationDbContext>>()))
        {
            // Refusé sans effacer le cookie : dans le navigateur qui vient de changer le mot de passe, un autre onglet peut encore
            // envoyer l'ancien pendant que la nouvelle connexion arrive ; l'effacer la ferait perdre.
            context.RejectPrincipal();
            return;
        }
        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }
}
