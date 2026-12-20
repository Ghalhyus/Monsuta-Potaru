using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Bloquer et débloquer un joueur (choix de l'utilisateur, 2026-12-20). Entre les deux, dans les deux sens et quel que soit
/// celui qui a bloqué : introuvables l'un pour l'autre (recherche, profil, pages), plus de demande d'ami, offres de la GTS,
/// échanges et parties publics cachés, pas d'entrée dans la partie de l'autre. Le joueur bloqué n'est pas prévenu : chaque
/// refus a le message d'un joueur, d'une offre ou d'une partie qui n'existe pas.
/// </summary>
public sealed class BlockService(IDbContextFactory<ApplicationDbContext> dbFactory, PlayerBlocks blocks, LiveActivity live,
    ILogger<BlockService> logger)
{
    /// <summary>
    /// Bloque ce joueur : l'amitié et les demandes d'ami disparaissent, et celui qui bloque quitte ce qu'ils ont en cours
    /// ensemble (<see cref="LiveActivity.EndBetween"/>).
    /// </summary>
    public async Task<AccountResult> BlockAsync(string userId, string targetId)
    {
        if (userId == targetId)
            return new(false, "Tu ne peux pas te bloquer toi-même.");
        await using var db = await dbFactory.CreateDbContextAsync();
        var target = await db.Users.AsNoTracking().Where(u => u.Id == targetId).Select(u => new { u.UserName }).FirstOrDefaultAsync();
        if (target is null)
            return new(false, "Ce joueur n'existe plus.");
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.Friendships.Where(f => (f.UserId == userId && f.FriendId == targetId) || (f.UserId == targetId && f.FriendId == userId))
                .ExecuteDeleteAsync();
            await db.FriendRequests.Where(r => (r.FromId == userId && r.ToId == targetId) || (r.FromId == targetId && r.ToId == userId))
                .ExecuteDeleteAsync();
            // Déjà bloqué (deux onglets) : la ligne reste, avec sa date.
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO PlayerBlocks (BlockerId, BlockedId, CreatedAt) VALUES ({userId}, {targetId}, {DateTime.UtcNow})
                ON CONFLICT (BlockerId, BlockedId) DO NOTHING
                """);
            await tx.CommitAsync();
        }
        blocks.Add(userId, targetId);
        live.EndBetween(userId, targetId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : compte {Target} bloqué.", userId, targetId);
        return new(true, $"Tu as bloqué {NameOf(target.UserName)} : vous ne pouvez plus vous voir ni vous contacter.");
    }

    /// <summary>Débloque ce joueur ; l'amitié d'avant ne revient pas.</summary>
    public async Task<AccountResult> UnblockAsync(string userId, string targetId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var name = await db.Users.Where(u => u.Id == targetId).Select(u => u.UserName).FirstOrDefaultAsync();
        var removed = await db.PlayerBlocks.Where(b => b.BlockerId == userId && b.BlockedId == targetId).ExecuteDeleteAsync();
        blocks.Remove(userId, targetId);
        if (removed == 0)
            return new(false, "Ce joueur n'est pas (ou plus) bloqué.");
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : compte {Target} débloqué.", userId, targetId);
        return new(true, $"Tu as débloqué {NameOf(name)}. Pour être amis, il faut une nouvelle demande.");
    }

    /// <summary>Les joueurs que ce compte a bloqués, les plus récents d'abord (jamais ceux qui l'ont bloqué).</summary>
    public async Task<List<FriendEntry>> ListAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var rows = await db.PlayerBlocks.AsNoTracking().Where(b => b.BlockerId == userId).OrderByDescending(b => b.CreatedAt)
            .Select(b => new { b.BlockedId, b.Blocked!.UserName, b.CreatedAt }).ToListAsync();
        return [.. rows.Select(b => new FriendEntry(b.BlockedId, AccountService.HasPseudo(b.UserName) ? b.UserName : null, b.CreatedAt))];
    }

    private static string NameOf(string? userName) => AccountService.HasPseudo(userName) ? userName! : "ce joueur";

    /// <summary>L'un des deux a bloqué l'autre.</summary>
    internal static Task<bool> BetweenAsync(ApplicationDbContext db, string a, string b) =>
        db.PlayerBlocks.AnyAsync(x => (x.BlockerId == a && x.BlockedId == b) || (x.BlockerId == b && x.BlockedId == a));

    /// <summary>Comptes sans blocage avec <paramref name="userId"/>, dans un sens ou dans l'autre.</summary>
    internal static Expression<Func<ApplicationUser, bool>> NotBlocked(ApplicationDbContext db, string? userId) =>
        u => !db.PlayerBlocks.Any(b => (b.BlockerId == userId && b.BlockedId == u.Id) || (b.BlockerId == u.Id && b.BlockedId == userId));

    /// <summary>Pokémon de la GTS dont le déposant n'a pas de blocage avec <paramref name="userId"/>.</summary>
    internal static Expression<Func<GtsPokemon, bool>> OwnerNotBlocked(ApplicationDbContext db, string userId) =>
        g => !db.PlayerBlocks.Any(b => (b.BlockerId == userId && b.BlockedId == g.OwnerId) || (b.BlockerId == g.OwnerId && b.BlockedId == userId));
}
