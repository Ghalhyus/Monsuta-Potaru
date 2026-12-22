using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Envoi refusé par le contrôle (<see cref="SaveScreening"/>), à garder de côté.</summary>
/// <param name="StoredSaveId">Sauvegarde stockée mise à jour ; null pour un nouvel envoi.</param>
public sealed record RefusedUploadRequest(string OwnerId, int? StoredSaveId, SaveIdentity Identity, string GameName, string FileName,
    bool AcceptOlder);

/// <summary>
/// Ligne enregistrée (null : trop d'envois attendent déjà, celui-ci n'est pas gardé), et fichiers des envois en attente qu'elle
/// remplace (à supprimer).
/// </summary>
public sealed record KeptUpload(RefusedUpload? Row, IReadOnlyList<string> Replaced);

/// <summary>Envoi refusé vu par l'administration.</summary>
/// <param name="IsUpdate">Mise à jour d'une sauvegarde stockée (sinon : nouvel envoi).</param>
public sealed record RefusedUploadView(int Id, string? OwnerPseudo, DateTime CreatedAt, string GameName, string TrainerName,
    string TrainerId, string FileName, bool IsUpdate, IReadOnlyList<ScreeningIssue> Issues, int Caught, RefusedUploadStatus Status,
    DateTime? DecidedAt, string? DeciderPseudo)
{
    public string Label => $"{GameName} — {TrainerName}";
}

/// <summary>Sauvegarde stockée dispensée du contrôle (<see cref="StoredSave.ScreeningExempt"/>).</summary>
public sealed record ExemptSave(int Id, string? OwnerPseudo, string GameName, string TrainerName, string TrainerId, string FileName);

/// <summary>Contenu de l'onglet « Envois refusés » : en attente (les plus anciens d'abord), derniers traités, dispensées.</summary>
public sealed record RefusedUploadsOverview(List<RefusedUploadView> Pending, List<RefusedUploadView> Decided, List<ExemptSave> Exempt);

/// <summary>
/// Envois refusés par le contrôle des hackroms et des Pokémon modifiés (<see cref="SaveScreening"/>) : gardés de côté
/// (<see cref="KeepAsync"/>, <see cref="WriteFileAsync"/>, appelés par <see cref="StoredSaveService"/>), puis examinés par
/// l'administration (onglet « Envois refusés ») : accepter fait entrer la sauvegarde dans le compte par le chemin normal,
/// sans contrôle, et la dispense des contrôles suivants ; rejeter supprime le fichier. Chaque action revérifie le rôle en base.
/// </summary>
public sealed class RefusedUploadService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    StoredSaveService storedSaves,
    IConfiguration config,
    IWebHostEnvironment env,
    ILogger<RefusedUploadService> logger)
{
    /// <summary>Envois déjà acceptés ou rejetés montrés sous la liste (les plus récents).</summary>
    public const int ShownDecided = 20;

    /// <summary>
    /// Envois en attente gardés par compte, au plus : c'est le joueur qui choisit la partie de chaque fichier, il pourrait
    /// sinon en faire garder sans fin (disque, liste de l'administration).
    /// </summary>
    public const int MaxPendingPerAccount = 5;

    public const string AlreadyDecidedMessage = "Cet envoi a déjà été traité.";

    private static readonly JsonSerializerOptions Json = new();

    /// <summary>Dossier des envois refusés d'un joueur : dans ses copies de sécurité (effacé avec son compte).</summary>
    public static string FolderOf(IConfiguration config, IWebHostEnvironment env, string ownerId)
    {
        var dir = Path.Combine(BankService.BackupDirectory(config, env, ownerId), "envois-refuses");
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Enregistre l'envoi refusé, dans la transaction de l'appelant s'il en a une : un seul envoi en attente par joueur et par
    /// partie, le précédent est remplacé (son fichier est à supprimer : <see cref="KeptUpload.Replaced"/>) ; au plus
    /// <see cref="MaxPendingPerAccount"/> par joueur, le suivant n'est pas gardé.
    /// </summary>
    internal static async Task<KeptUpload> KeepAsync(ApplicationDbContext db, RefusedUploadRequest request, ScreeningReport report)
    {
        var previous = await db.RefusedUploads
            .Where(u => u.OwnerId == request.OwnerId && u.IdentityKey == request.Identity.Key && u.Status == RefusedUploadStatus.Pending)
            .ToListAsync();
        if (previous.Count == 0
            && await db.RefusedUploads.CountAsync(u => u.OwnerId == request.OwnerId && u.Status == RefusedUploadStatus.Pending) >= MaxPendingPerAccount)
            return new(null, []);
        db.RefusedUploads.RemoveRange(previous);
        var row = new RefusedUpload
        {
            OwnerId = request.OwnerId,
            StoredSaveId = request.StoredSaveId,
            IdentityKey = request.Identity.Key,
            GameName = request.GameName,
            TrainerName = request.Identity.TrainerName,
            TrainerId = request.Identity.TrainerId,
            FileName = request.FileName,
            DiskName = $"{DateTime.Now:yyyyMMdd-HHmmss}_{Guid.NewGuid():N}_{request.FileName}",
            AcceptOlder = request.AcceptOlder,
            Issues = JsonSerializer.Serialize(report.Issues, Json),
            Caught = report.Caught,
            CreatedAt = DateTime.UtcNow,
            Status = RefusedUploadStatus.Pending,
        };
        db.RefusedUploads.Add(row);
        await db.SaveChangesAsync();
        return new(row, [.. previous.Select(u => u.DiskName)]);
    }

    /// <summary>
    /// Écrit le fichier gardé à part (après la transaction : aucune écriture de fichier pendant que la base est verrouillée),
    /// supprime ceux des envois remplacés, et renvoie le refus à montrer au joueur. Rien n'est écrit pour un envoi qui n'est
    /// pas gardé (<see cref="MaxPendingPerAccount"/>).
    /// </summary>
    internal static async Task<StoreResult> WriteFileAsync(IConfiguration config, IWebHostEnvironment env, KeptUpload kept, byte[] data,
        ScreeningReport report, ILogger logger)
    {
        if (kept.Row is not { } row)
            return new(StoreStatus.Suspicious, SaveScreening.NotKeptMessage(report.Issues, report.Caught));
        var dir = FolderOf(config, env, row.OwnerId);
        await File.WriteAllBytesAsync(Path.Combine(dir, row.DiskName), data);
        foreach (var replaced in kept.Replaced)
            File.Delete(Path.Combine(dir, replaced));
        if (logger.IsEnabled(LogLevel.Warning))
            logger.LogWarning("Utilisateur {User} : sauvegarde {File} refusée par le contrôle ({Count} indices), gardée pour l'administration.",
                row.OwnerId, row.FileName, report.Issues.Count);
        return new(StoreStatus.Suspicious, SaveScreening.PlayerMessage(report.Issues, report.Caught));
    }

    /// <summary>L'onglet « Envois refusés » ; null pour qui n'est pas administrateur.</summary>
    public async Task<RefusedUploadsOverview?> ListAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var pending = await Views(db, db.RefusedUploads.Where(u => u.Status == RefusedUploadStatus.Pending).OrderBy(u => u.CreatedAt));
        var decided = await Views(db, db.RefusedUploads.Where(u => u.Status != RefusedUploadStatus.Pending)
            .OrderByDescending(u => u.DecidedAt).Take(ShownDecided));
        var exempt = await (from s in db.StoredSaves
                            join u in db.Users on s.OwnerId equals u.Id
                            where s.ScreeningExempt
                            orderby s.TrainerName, s.Id
                            select new { s.Id, u.UserName, s.GameName, s.TrainerName, s.TrainerId, s.FileName }).ToListAsync();
        return new(pending, decided,
            [.. exempt.Select(s => new ExemptSave(s.Id, PseudoOrNull(s.UserName), s.GameName, s.TrainerName, s.TrainerId, s.FileName))]);
    }

    private static async Task<List<RefusedUploadView>> Views(ApplicationDbContext db, IQueryable<RefusedUpload> uploads)
    {
        var rows = await (from r in uploads
                          join u in db.Users on r.OwnerId equals u.Id
                          select new { Upload = r, u.UserName }).ToListAsync();
        return [.. rows.Select(r => new RefusedUploadView(r.Upload.Id, PseudoOrNull(r.UserName), r.Upload.CreatedAt, r.Upload.GameName,
            r.Upload.TrainerName, r.Upload.TrainerId, r.Upload.FileName, r.Upload.StoredSaveId is not null, IssuesOf(r.Upload),
            r.Upload.Caught, r.Upload.Status, r.Upload.DecidedAt, r.Upload.DeciderPseudo))];
    }

    /// <summary>Les indices d'un envoi refusé.</summary>
    public static IReadOnlyList<ScreeningIssue> IssuesOf(RefusedUpload upload) =>
        JsonSerializer.Deserialize<List<ScreeningIssue>>(upload.Issues, Json) ?? [];

    private static string? PseudoOrNull(string? userName) => AccountService.HasPseudo(userName) ? userName : null;

    /// <summary>
    /// Accepte un envoi refusé : la sauvegarde entre dans le compte du joueur par le chemin normal, sans contrôle, et en est
    /// dispensée ensuite. Une mise à jour dont la sauvegarde a été supprimée entre-temps devient un nouvel envoi. Si le chemin
    /// normal refuse (partie stockée entre-temps, collection pleine…), l'envoi reste en attente.
    /// </summary>
    public async Task<AdminResult> AcceptAsync(string callerId, int uploadId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var upload = await db.RefusedUploads.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uploadId);
        if (upload is not { Status: RefusedUploadStatus.Pending })
            return new(false, AlreadyDecidedMessage);
        var path = Path.Combine(FolderOf(config, env, upload.OwnerId), upload.DiskName);
        if (!File.Exists(path))
            return new(false, "Le fichier de cet envoi n'est plus sur le serveur : rejette-le.");

        var data = await File.ReadAllBytesAsync(path);
        var saveId = upload.StoredSaveId is { } id && await db.StoredSaves.AnyAsync(s => s.Id == id && s.OwnerId == upload.OwnerId) ? id : (int?)null;
        var result = saveId is { } existing
            ? await storedSaves.UpdateAsync(upload.OwnerId, existing, upload.FileName, data, upload.AcceptOlder, acceptedByAdmin: true)
            : await storedSaves.AddAsync(upload.OwnerId, upload.FileName, data, acceptedByAdmin: true);
        if (!result.Ok)
            return new(false, $"La sauvegarde n'a pas pu entrer dans le compte : {result.Message}");

        await DecideAsync(db, callerId, upload, RefusedUploadStatus.Accepted, AdminActionKind.UploadAccepted);
        File.Delete(path);
        if (logger.IsEnabled(LogLevel.Warning))
            logger.LogWarning("Administrateur {Admin} : envoi refusé {Id} accepté ({File}).", callerId, upload.Id, upload.FileName);
        return new(true, $"Envoi « {upload.FileName} » accepté : la sauvegarde est dans le compte du joueur, ses mises à jour ne seront plus contrôlées.");
    }

    /// <summary>Rejette un envoi refusé : le fichier gardé à part est supprimé, le joueur garde le message du refus.</summary>
    public async Task<AdminResult> RejectAsync(string callerId, int uploadId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var upload = await db.RefusedUploads.AsNoTracking().FirstOrDefaultAsync(u => u.Id == uploadId);
        if (upload is not { Status: RefusedUploadStatus.Pending })
            return new(false, AlreadyDecidedMessage);

        if (!await DecideAsync(db, callerId, upload, RefusedUploadStatus.Rejected, AdminActionKind.UploadRejected))
            return new(false, AlreadyDecidedMessage);
        File.Delete(Path.Combine(FolderOf(config, env, upload.OwnerId), upload.DiskName));
        if (logger.IsEnabled(LogLevel.Warning))
            logger.LogWarning("Administrateur {Admin} : envoi refusé {Id} rejeté ({File}).", callerId, upload.Id, upload.FileName);
        return new(true, $"Envoi « {upload.FileName} » rejeté : le fichier est supprimé.");
    }

    /// <summary>
    /// Passe l'envoi à <paramref name="status"/> s'il est encore en attente (deux administrateurs à la fois : un seul
    /// l'emporte) et le note au journal. Faux s'il avait déjà été traité.
    /// </summary>
    private static async Task<bool> DecideAsync(ApplicationDbContext db, string callerId, RefusedUpload upload, RefusedUploadStatus status,
        AdminActionKind kind)
    {
        var admin = await db.Users.Where(u => u.Id == callerId).Select(u => u.UserName).FirstOrDefaultAsync();
        var now = DateTime.UtcNow;
        var changed = await db.RefusedUploads.Where(u => u.Id == upload.Id && u.Status == RefusedUploadStatus.Pending)
            .ExecuteUpdateAsync(u => u.SetProperty(r => r.Status, status).SetProperty(r => r.DecidedAt, now)
                .SetProperty(r => r.DeciderPseudo, PseudoOrNull(admin) ?? "?"));
        if (changed == 0)
            return false;
        var owner = await db.Users.Where(u => u.Id == upload.OwnerId).Select(u => u.UserName).FirstOrDefaultAsync();
        await ModerationService.NoteAsync(db, callerId, new(upload.OwnerId, PseudoOrNull(owner)), kind, JournalDetail(upload.FileName), null);
        return true;
    }

    /// <summary>« « noire-2.sav » », coupé pour la colonne du journal (128 caractères).</summary>
    private static string JournalDetail(string fileName) =>
        fileName.Length > 120 ? $"« {fileName[..117]}… »" : $"« {fileName} »";

    /// <summary>Retire la dispense d'une sauvegarde acceptée : ses prochaines mises à jour sont de nouveau contrôlées.</summary>
    public async Task<AdminResult> RestoreScreeningAsync(string callerId, int saveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var save = await db.StoredSaves.AsNoTracking().Where(s => s.Id == saveId && s.ScreeningExempt)
            .Select(s => new { s.OwnerId, s.FileName }).FirstOrDefaultAsync();
        if (save is null)
            return new(false, "Cette sauvegarde n'est plus dispensée du contrôle (ou n'existe plus).");
        await db.StoredSaves.Where(s => s.Id == saveId).ExecuteUpdateAsync(u => u.SetProperty(s => s.ScreeningExempt, false));
        var owner = await db.Users.Where(u => u.Id == save.OwnerId).Select(u => u.UserName).FirstOrDefaultAsync();
        await ModerationService.NoteAsync(db, callerId, new(save.OwnerId, PseudoOrNull(owner)), AdminActionKind.ScreeningRestored,
            JournalDetail(save.FileName), null);
        return new(true, $"Contrôle rétabli pour « {save.FileName} » : ses prochaines mises à jour seront contrôlées.");
    }
}
