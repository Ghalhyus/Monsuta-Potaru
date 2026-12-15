using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Compte vu par la page « Administration » : pseudo, rôle et sanctions (l'adresse mail reste cachée).</summary>
/// <param name="Pseudo">Null pour un compte qui n'a pas encore choisi son pseudo.</param>
/// <param name="Suspension">Suspension en cours, ou null.</param>
/// <param name="FormerPseudo">Pseudo d'avant, quand un administrateur lui en a imposé un autre qu'il n'a pas encore choisi.</param>
public sealed record AdminAccount(string Id, string? Pseudo, bool IsAdmin, Suspension? Suspension = null, string? FormerPseudo = null)
{
    /// <summary>Nom à montrer et à retaper pour une suppression (<see cref="ModerationService.ConfirmationName"/>).</summary>
    public string? Name => Pseudo ?? FormerPseudo;
}

/// <summary>Résultat d'une action d'administration, message prêt à afficher.</summary>
public sealed record AdminResult(bool Ok, string Message);

/// <summary>
/// Administration du site : rôles des comptes (<see cref="SiteRoles"/>, exclusifs) ; les codes d'invitation sont dans
/// <see cref="InviteService"/>. Chaque action revérifie en base que l'appelant est administrateur : le cookie
/// de connexion peut garder un rôle retiré jusqu'à sa prochaine vérification. Un changement de rôle renouvelle le
/// tampon de sécurité du compte : il est déconnecté à la prochaine vérification (30 minutes au plus) et retrouve ses
/// nouveaux droits en se reconnectant.
/// </summary>
public sealed class AdminService(IDbContextFactory<ApplicationDbContext> dbFactory, ILogger<AdminService> logger)
{
    public const string NotAdminMessage = "Tu n'es pas administrateur.";

    /// <summary>
    /// Au démarrage : premier code d'invitation sur un serveur neuf (<see cref="InviteService.InitializeAsync"/>), et
    /// premier administrateur (le compte du pseudo <c>Bank:AdminPseudo</c>, seulement s'il n'y en a encore aucun : un
    /// rôle retiré depuis le site ne revient pas au redémarrage). Si ce compte n'existe pas encore, ou n'a pas encore
    /// choisi son pseudo, il le devient à son inscription ou au choix du pseudo (<see cref="PromoteFirstAdminAsync"/>).
    /// </summary>
    public static async Task InitializeAsync(ApplicationDbContext db, IConfiguration configuration, ILogger logger)
    {
        await InviteService.InitializeAsync(db, configuration, logger);

        if (await db.UserRoles.AnyAsync(r => r.RoleId == SiteRoles.AdminId))
            return;
        var pseudo = AccountService.NormalizePseudo(configuration["Bank:AdminPseudo"]);
        if (pseudo.Length == 0)
        {
            logger.LogWarning("Aucun administrateur : indique le pseudo d'un compte dans Bank:AdminPseudo (ADMIN_PSEUDO dans .env).");
            return;
        }
        var normalized = pseudo.ToUpperInvariant(); // comme le NormalizedUserName d'Identity
        var userId = await db.Users.Where(u => u.NormalizedUserName == normalized).Select(u => u.Id).FirstOrDefaultAsync();
        if (userId is null)
        {
            logger.LogWarning("Aucun administrateur, et aucun compte n'a le pseudo « {Pseudo} » (Bank:AdminPseudo).", pseudo);
            return;
        }
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await SetRoleAsync(db, userId, SiteRoles.AdminId);
            await tx.CommitAsync();
        }
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} ({Pseudo}) : administrateur (Bank:AdminPseudo).", userId, pseudo);
    }

    /// <summary>
    /// Compte qui vient de prendre son pseudo (inscription, choix du pseudo) : administrateur s'il porte celui de
    /// <c>Bank:AdminPseudo</c> et que le site n'en a encore aucun. Sans renouveler son tampon de sécurité : il est en train
    /// de se connecter, et sa connexion lira son rôle.
    /// </summary>
    public static async Task<bool> PromoteFirstAdminAsync(ApplicationDbContext db, IConfiguration configuration, string userId, string pseudo)
    {
        var wanted = AccountService.NormalizePseudo(configuration["Bank:AdminPseudo"]);
        if (wanted.Length == 0 || !string.Equals(wanted, AccountService.NormalizePseudo(pseudo), StringComparison.OrdinalIgnoreCase))
            return false;
        await using var tx = await db.Database.BeginTransactionAsync();
        if (await db.UserRoles.AnyAsync(r => r.RoleId == SiteRoles.AdminId))
            return false;
        await SetRoleAsync(db, userId, SiteRoles.AdminId, renewSecurityStamp: false);
        await tx.CommitAsync();
        return true;
    }

    public async Task<bool> IsAdminAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await IsAdminAsync(db, userId);
    }

    /// <summary>Le compte est-il administrateur, et pas suspendu (un administrateur suspendu n'a plus aucun droit) ?</summary>
    internal static Task<bool> IsAdminAsync(ApplicationDbContext db, string userId)
    {
        var now = DateTime.UtcNow;
        return db.UserRoles.AnyAsync(r => r.UserId == userId && r.RoleId == SiteRoles.AdminId
            && db.Users.Any(u => u.Id == userId && (u.SuspendedUntil == null || u.SuspendedUntil <= now)));
    }

    /// <summary>
    /// Comptes du site, par nom (pseudo, ou l'ancien s'il doit en choisir un autre ; ceux sans nom à la fin), avec leur
    /// suspension en cours, pour un administrateur (liste vide sinon).
    /// </summary>
    public async Task<List<AdminAccount>> ListAccountsAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await IsAdminAsync(db, callerId))
            return [];
        var admins = (await db.UserRoles.Where(r => r.RoleId == SiteRoles.AdminId).Select(r => r.UserId).ToListAsync()).ToHashSet();
        var now = DateTime.UtcNow;
        var users = await db.Users.Select(u => new { u.Id, u.UserName, u.SuspendedUntil, u.SuspensionReason }).ToListAsync();
        var former = await db.AdminActions.Where(a => a.TargetId != null && a.Kind == AdminActionKind.PseudoChangeRequired)
            .OrderBy(a => a.At).ThenBy(a => a.Id).Select(a => new { a.TargetId, a.TargetPseudo }).ToListAsync();
        var formerPseudos = former.GroupBy(a => a.TargetId!).ToDictionary(g => g.Key, g => g.Last().TargetPseudo);
        return users
            .Select(u => new AdminAccount(u.Id, AccountService.HasPseudo(u.UserName) ? u.UserName : null, admins.Contains(u.Id),
                u.SuspendedUntil is { } until && until > now ? new Suspension(until, u.SuspensionReason ?? "") : null,
                AccountService.HasPseudo(u.UserName) ? null : formerPseudos.GetValueOrDefault(u.Id)))
            .OrderBy(a => a.Name is null)
            .ThenBy(a => a.Name, StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true))
            .ToList();
    }

    /// <summary>
    /// Donne ou retire le rôle administrateur. On ne se le retire pas soi-même, et il reste toujours au moins un
    /// administrateur (vérifié dans la même requête que le retrait : deux administrateurs qui se le retirent en même temps
    /// n'en laissent pas zéro).
    /// </summary>
    public async Task<AdminResult> SetAdminAsync(string callerId, string targetId, bool admin)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await IsAdminAsync(db, callerId))
            return new(false, NotAdminMessage);
        var target = await db.Users.Where(u => u.Id == targetId).Select(u => new { u.UserName }).FirstOrDefaultAsync();
        if (target is null)
            return new(false, "Ce compte n'existe plus.");
        var name = AccountService.HasPseudo(target.UserName) ? target.UserName : "Ce compte";
        var isAdmin = await IsAdminAsync(db, targetId);

        if (admin)
        {
            if (isAdmin)
                return new(false, $"{name} est déjà administrateur.");
            await using (var promote = await db.Database.BeginTransactionAsync())
            {
                await SetRoleAsync(db, targetId, SiteRoles.AdminId);
                await ModerationService.NoteAsync(db, callerId, targetId, Pseudo(target.UserName), AdminActionKind.AdminGranted, null, null);
                await promote.CommitAsync();
            }
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Compte {User} : rôle administrateur donné au compte {Target}.", callerId, targetId);
            return new(true, $"{name} est maintenant administrateur (effectif à sa prochaine connexion).");
        }

        if (targetId == callerId)
            return new(false, "Tu ne peux pas te retirer ce rôle toi-même : demande à un autre administrateur.");
        if (!isAdmin)
            return new(false, $"{name} n'est pas administrateur.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var removed = await db.UserRoles
            .Where(r => r.UserId == targetId && r.RoleId == SiteRoles.AdminId
                && db.UserRoles.Any(c => c.UserId == callerId && c.RoleId == SiteRoles.AdminId)
                && db.UserRoles.Count(c => c.RoleId == SiteRoles.AdminId) > 1)
            .ExecuteDeleteAsync();
        if (removed == 0)
            return new(false, "Impossible : il doit toujours rester au moins un administrateur.");
        await SetRoleAsync(db, targetId, SiteRoles.StandardId);
        await ModerationService.NoteAsync(db, callerId, targetId, Pseudo(target.UserName), AdminActionKind.AdminRemoved, null, null);
        await tx.CommitAsync();
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : rôle administrateur retiré au compte {Target}.", callerId, targetId);
        return new(true, $"{name} n'est plus administrateur (effectif à sa prochaine connexion, 30 minutes au plus).");
    }

    private static string? Pseudo(string? userName) => AccountService.HasPseudo(userName) ? userName : null;

    /// <summary>Remplace le rôle du compte (rôles exclusifs) et renouvelle son tampon de sécurité (reconnexion).</summary>
    private static async Task SetRoleAsync(ApplicationDbContext db, string userId, string roleId, bool renewSecurityStamp = true)
    {
        await db.UserRoles.Where(r => r.UserId == userId).ExecuteDeleteAsync();
        db.UserRoles.Add(new() { UserId = userId, RoleId = roleId });
        await db.SaveChangesAsync();
        if (!renewSecurityStamp)
            return;
        var securityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant(); // calculés ici : EF ne traduit pas NewGuid
        var concurrencyStamp = Guid.NewGuid().ToString();
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.SecurityStamp, securityStamp)
            .SetProperty(x => x.ConcurrencyStamp, concurrencyStamp));
    }
}
