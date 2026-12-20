using System.Collections.Concurrent;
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

    /// <summary>Un compte vient d'être suspendu, levé, renommé d'office ou supprimé (identifiant du compte).</summary>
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

    /// <summary>Compte supprimé par un administrateur depuis le démarrage : son cookie de connexion est refusé.</summary>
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
    /// Vérification du cookie de connexion à chaque requête : celui d'un compte supprimé par un administrateur est refusé
    /// tout de suite (la personne est déconnectée) ; sinon, la vérification habituelle d'Identity (tampon de sécurité).
    /// </summary>
    public static async Task ValidatePrincipalAsync(CookieValidatePrincipalContext context)
    {
        var restrictions = context.HttpContext.RequestServices.GetRequiredService<AccountRestrictions>();
        var userId = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        if (restrictions.IsDeleted(userId))
        {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        await SecurityStampValidator.ValidatePrincipalAsync(context);
    }
}
