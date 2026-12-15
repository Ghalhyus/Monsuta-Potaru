using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>État d'un code d'invitation, vu par l'administration.</summary>
public enum InviteState { Free, Used, Revoked, Expired }

/// <summary>Code d'invitation vu par la page « Administration » (code au format « ABCD-EFGH »).</summary>
/// <param name="UsedBy">Pseudo du compte créé avec lui (null : libre, ou inscription en cours).</param>
public sealed record InviteCodeView(int Id, string Code, DateTime CreatedAt, DateTime? ExpiresAt, InviteState State,
    string? UsedBy, DateTime? UsedAt);

/// <summary>
/// Codes d'invitation à usage unique (<see cref="InviteCode"/>) : créé en un clic par un administrateur, qui le donne à
/// quelqu'un ; valable <see cref="ValidDays"/> jours, révocable tant qu'il n'a pas servi. À l'inscription, le code
/// est réservé par une mise à jour conditionnelle (libre, non révoqué, non expiré) : deux inscriptions avec le même code,
/// une seule passe. Si la création du compte échoue ensuite (pseudo pris…), il est rendu. Chaque action d'administration
/// revérifie le rôle en base.
/// </summary>
public sealed class InviteService(IDbContextFactory<ApplicationDbContext> dbFactory, TimeProvider time, ILogger<InviteService> logger)
{
    /// <summary>Durée de validité d'un code créé dans l'administration.</summary>
    public const int ValidDays = 7;

    /// <summary>Le même message pour un code faux, utilisé, révoqué ou expiré : il n'aide pas celui qui essaie des codes.</summary>
    public const string InvalidCodeMessage = "Code d'invitation invalide ou déjà utilisé.";

    /// <summary>Nouveau code au hasard : « ABCD-EFGH », sans caractères ambigus (comme le code de liaison 3DS).</summary>
    public static string NewCode() =>
        SyncService.FormatCode(new string(RandomNumberGenerator.GetItems<char>(SyncService.PairingAlphabet, 8)));

    /// <summary>Code affiché : « ABCD-EFGH » pour un code de 8 caractères, tel quel sinon (premier code du <c>.env</c>).</summary>
    public static string Display(string code) => code.Length == 8 ? SyncService.FormatCode(code) : code;

    /// <summary>
    /// Au démarrage, sur un serveur neuf (aucun compte, aucun code) : <c>Bank:InviteCode</c> (<c>INVITE_CODE</c> du
    /// <c>.env</c>) devient le premier code, sans expiration, pour que le premier administrateur puisse s'inscrire. Un
    /// serveur qui a déjà des comptes n'en recrée jamais.
    /// </summary>
    public static async Task InitializeAsync(ApplicationDbContext db, IConfiguration configuration, ILogger logger)
    {
        var code = SyncService.NormalizeCode(configuration["Bank:InviteCode"]);
        if (code.Length == 0 || await db.InviteCodes.AnyAsync() || await db.Users.AnyAsync())
            return;
        db.InviteCodes.Add(new InviteCode { Code = code, CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();
        logger.LogInformation("Premier code d'invitation repris de la configuration (Bank:InviteCode).");
    }

    /// <summary>Codes du site, les plus récents d'abord, pour un administrateur (liste vide sinon).</summary>
    public async Task<List<InviteCodeView>> ListAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return [];
        var now = time.GetUtcNow().UtcDateTime;
        var codes = await db.InviteCodes.OrderByDescending(c => c.CreatedAt).ThenByDescending(c => c.Id)
            .Select(c => new { c.Id, c.Code, c.CreatedAt, c.ExpiresAt, c.RevokedAt, c.UsedAt, UsedBy = c.UsedBy!.UserName })
            .ToListAsync();
        return codes.Select(c => new InviteCodeView(c.Id, Display(c.Code), c.CreatedAt, c.ExpiresAt,
            StateOf(c.UsedAt, c.RevokedAt, c.ExpiresAt, now), c.UsedBy, c.UsedAt)).ToList();
    }

    private static InviteState StateOf(DateTime? usedAt, DateTime? revokedAt, DateTime? expiresAt, DateTime now)
    {
        if (usedAt is not null)
            return InviteState.Used;
        if (revokedAt is not null)
            return InviteState.Revoked;
        return expiresAt <= now ? InviteState.Expired : InviteState.Free;
    }

    /// <summary>Crée un code à donner à quelqu'un, valable <see cref="ValidDays"/> jours.</summary>
    public async Task<AdminResult> CreateAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var now = time.GetUtcNow().UtcDateTime;
        var code = NewCode();
        db.InviteCodes.Add(new InviteCode
        {
            Code = SyncService.NormalizeCode(code), CreatedAt = now, ExpiresAt = now.AddDays(ValidDays),
        });
        await db.SaveChangesAsync();
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : nouveau code d'invitation.", callerId);
        return new(true, $"Code {code} créé, valable {ValidDays} jours : donne-le à la personne que tu invites.");
    }

    /// <summary>Révoque un code qui n'a pas encore servi : il ne permet plus de s'inscrire.</summary>
    public async Task<AdminResult> RevokeAsync(string callerId, int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var now = time.GetUtcNow().UtcDateTime;
        var revoked = await db.InviteCodes.Where(c => c.Id == id && c.UsedAt == null && c.RevokedAt == null)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.RevokedAt, now));
        return revoked == 0
            ? new(false, "Ce code a déjà servi ou n'existe plus.")
            : new(true, "Code révoqué : il ne permet plus de s'inscrire.");
    }

    /// <summary>
    /// Réserve le code tapé pour une inscription, s'il est libre, non révoqué et non expiré (majuscules, tirets et espaces
    /// ignorés) ; son numéro, ou null. À suivre de <see cref="AssignAsync"/> (compte créé) ou <see cref="ReleaseAsync"/>.
    /// </summary>
    public async Task<int?> ReserveAsync(string? typed)
    {
        var code = SyncService.NormalizeCode(typed);
        if (code.Length == 0)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync();
        var now = time.GetUtcNow().UtcDateTime;
        var id = await db.InviteCodes.Where(c => c.Code == code).Select(c => (int?)c.Id).FirstOrDefaultAsync();
        if (id is null)
            return null;
        var reserved = await db.InviteCodes
            .Where(c => c.Id == id && c.UsedAt == null && c.RevokedAt == null && (c.ExpiresAt == null || c.ExpiresAt > now))
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, now));
        return reserved == 1 ? id : null;
    }

    /// <summary>Relie le code réservé au compte créé avec lui.</summary>
    public async Task AssignAsync(int id, string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.InviteCodes.Where(c => c.Id == id).ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedById, userId));
    }

    /// <summary>Rend un code réservé dont l'inscription a échoué : il resservira.</summary>
    public async Task ReleaseAsync(int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.InviteCodes.Where(c => c.Id == id && c.UsedById == null)
            .ExecuteUpdateAsync(u => u.SetProperty(c => c.UsedAt, (DateTime?)null));
    }
}
