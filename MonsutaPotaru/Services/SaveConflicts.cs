using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Sauvegarde refusée à un joueur (<see cref="SaveConflict"/>), vue par un administrateur : la partie stockée et son compte, puis le
/// joueur refusé, son fichier et son temps de jeu.
/// </summary>
public sealed record AdminSaveConflict(int Id, AdminStoredSave Save, int SavePlayTimeSeconds, string? ClaimantPseudo, string FileName,
    int PlayTimeSeconds, DateTime At);

/// <summary>
/// Parties refusées parce qu'un autre compte les stocke. L'identité d'une partie se fabrique : le site ne sait pas laquelle est la
/// vraie, il prévient l'administration, qui compare et libère la partie (<see cref="StoredSaveService.ReleaseForAdminAsync"/>) ou
/// classe le signalement (choix de l'utilisateur, 2026-12-22).
/// </summary>
public sealed class SaveConflicts(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    /// <summary>Signalements montrés au plus, les plus récents.</summary>
    public const int Shown = 50;

    /// <summary>Note le refus : une ligne par partie et par joueur, la dernière tentative remplace la précédente.</summary>
    internal static Task RecordAsync(ApplicationDbContext db, string claimantId, int storedSaveId, string fileName, int playTimeSeconds) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO SaveConflicts (StoredSaveId, ClaimantId, FileName, PlayTimeSeconds, At)
            VALUES ({storedSaveId}, {claimantId}, {fileName}, {playTimeSeconds}, {DateTime.UtcNow})
            ON CONFLICT (StoredSaveId, ClaimantId) DO UPDATE SET FileName = excluded.FileName, PlayTimeSeconds = excluded.PlayTimeSeconds, At = excluded.At
            """);

    /// <summary>Les signalements, du plus récent au plus ancien, pour un administrateur (liste vide sinon).</summary>
    public async Task<List<AdminSaveConflict>> ListAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return [];
        var rows = await db.SaveConflicts.AsNoTracking().OrderByDescending(c => c.At).Take(Shown)
            .Select(c => new
            {
                c.Id, c.FileName, c.PlayTimeSeconds, c.At, Claimant = c.Claimant!.UserName, Owner = c.StoredSave!.Owner!.UserName,
                Save = new { c.StoredSave.Id, c.StoredSave.GameName, c.StoredSave.TrainerName, c.StoredSave.TrainerId, c.StoredSave.FileName, c.StoredSave.PokemonCount, c.StoredSave.UpdatedAt, c.StoredSave.PlayTimeSeconds },
            }).ToListAsync();
        return [.. rows.Select(c => new AdminSaveConflict(c.Id,
            new(c.Save.Id, Pseudo(c.Owner), c.Save.GameName, c.Save.TrainerName, c.Save.TrainerId, c.Save.FileName, c.Save.PokemonCount, c.Save.UpdatedAt),
            c.Save.PlayTimeSeconds, Pseudo(c.Claimant), c.FileName, c.PlayTimeSeconds, c.At))];
    }

    private static string? Pseudo(string? userName) => AccountService.HasPseudo(userName) ? userName : null;

    /// <summary>Classe un signalement sans rien changer aux sauvegardes ; une nouvelle tentative du joueur le fait revenir.</summary>
    public async Task<AdminResult> DismissAsync(string callerId, int conflictId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        await db.SaveConflicts.Where(c => c.Id == conflictId).ExecuteDeleteAsync();
        return new(true, "Signalement classé : rien n'a changé dans les sauvegardes.");
    }
}
