using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Sauvegarde stockée, telle qu'affichée dans « Mes sauvegardes » (sans le fichier).</summary>
/// <param name="ModifiedOnServer">Le serveur a modifié le fichier (argent, Pokéballs) depuis le dernier envoi.</param>
/// <param name="MustDownloadBeforeUpdate">Modifiée sur le serveur et pas encore téléchargée : « Mettre à jour » est bloqué.</param>
public sealed record StoredSaveInfo(
    int Id, string FileName, string GameName, byte Generation, string TrainerName, string TrainerId,
    int PlayTimeSeconds, int PokemonCount, DateTime UploadedAt, DateTime UpdatedAt,
    bool ModifiedOnServer, bool MustDownloadBeforeUpdate, long WithdrawnOnServer, bool ItemsChangedOnServer, bool PokemonTradedOnServer = false,
    bool GtsChangedOnServer = false, bool PokemonMovedOnServer = false)
{
    public string Label => $"{GameName} — {TrainerName}";

    /// <summary>Dresseur insultant (<see cref="NameFilter"/>) : sauvegarde cachée aux autres joueurs et exclue du multijoueurs.</summary>
    public bool NameHidden { get; init; }

    /// <summary>Monde Minecraft (All the Mons) : génération 0, le nom du monde à la place du dresseur.</summary>
    public bool IsMinecraft => Generation == 0;

    /// <summary>« Noire — Ghal · noir.sav », pour une liste déroulante ou une infobulle (une seule ligne, sans mise en forme).</summary>
    public string LabelAndFile => $"{Label} · {FileName}";

    /// <summary>« un retrait de 5 000 ₽ et un transfert d'objets » (voir <see cref="StoredSaveService.DescribeServerChanges"/>).</summary>
    public string ServerChanges => StoredSaveService.DescribeServerChanges(WithdrawnOnServer, ItemsChangedOnServer, PokemonTradedOnServer, GtsChangedOnServer,
        PokemonMovedOnServer);
}

/// <summary>
/// Issue d'un envoi. <see cref="Suspicious"/> : hackrom ou Pokémon modifiés (<see cref="SaveScreening"/>), l'envoi est gardé
/// de côté pour l'administration (<see cref="RefusedUploadService"/>). <see cref="TooManyUploads"/> : voir <see cref="AccountLimiter"/>.
/// </summary>
public enum StoreStatus { Ok, Invalid, AlreadyStored, NotFound, WrongTrainer, OlderPlayTime, ModifiedOnServer, Conflict, CollectionFull, Duplicate, SaveLimit, Suspicious, TooManyUploads }

/// <param name="OldPlayTime">Pour <see cref="StoreStatus.OlderPlayTime"/> : temps de jeu de la version stockée (secondes).</param>
/// <param name="NewPlayTime">Pour <see cref="StoreStatus.OlderPlayTime"/> : temps de jeu du fichier envoyé (secondes).</param>
public sealed record StoreResult(StoreStatus Status, string Message, int OldPlayTime = 0, int NewPlayTime = 0)
{
    public bool Ok => Status == StoreStatus.Ok;
}

/// <summary>Partie reconnue dans un fichier (<see cref="StoredSaveService.FindMatchAsync"/>).</summary>
/// <param name="SaveId">La sauvegarde stockée du compte qui est cette partie ; null si elle n'est pas encore stockée.</param>
/// <param name="Label">« Or HeartGold — Rapture », pour l'affichage ; vide si le fichier n'est pas reconnu.</param>
/// <param name="Refusal">Pourquoi le fichier ne peut pas être envoyé ; null s'il peut l'être.</param>
public sealed record SaveMatch(int? SaveId, string Label, StoreResult? Refusal = null);

/// <summary>Personne qui a déjà stocké une sauvegarde donnée.</summary>
public sealed record SaveHolder(int SaveId, string OwnerId, string FileName);

/// <summary>
/// Sauvegarde stockée vue par un administrateur (onglet « Sauvegardes ») : le compte qui la stocke (son pseudo, null s'il
/// n'en a pas encore), la partie et le fichier.
/// </summary>
public sealed record AdminStoredSave(int Id, string? OwnerPseudo, string GameName, string TrainerName, string TrainerId,
    string FileName, int PokemonCount, DateTime UpdatedAt);

/// <summary>
/// Sauvegardes conservées sur le serveur pour consultation. Leurs Pokémon sont copiés en base (lecture seule)
/// pour apparaître dans « Ma collection ». Une même partie ne peut être stockée qu'une fois sur tout le serveur.
/// </summary>
public sealed class StoredSaveService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PokemonInfo info,
    IConfiguration config,
    IWebHostEnvironment env,
    AccountLimiter limiter,
    ILogger<StoredSaveService> logger)
{
    /// <summary>
    /// Réglage du contrôle des hackroms et des Pokémon modifiés (<see cref="SaveScreening"/>) : allumé sauf « false »
    /// (interrupteur d'urgence en cas de fausses alertes en série ; coupé dans la plupart des tests).
    /// </summary>
    public const string ScreenUploadsSetting = "Bank:ScreenUploads";

    private bool ScreeningOn => !string.Equals(config[ScreenUploadsSetting], "false", StringComparison.OrdinalIgnoreCase);

    public const string OtherAccountMessage = "Cette sauvegarde est déjà enregistrée sur le serveur par un autre compte. "
        + "L'administrateur est prévenu : si cette partie est la tienne, il peut la libérer.";

    /// <summary>
    /// Plus gros fichier accepté depuis le navigateur (« Mes sauvegardes », « Transfert ») : les sauvegardes Pokémon font
    /// au plus quelques Mo (Épée : 1,5 Mo ; Écarlate / Violet : 3 Mo environ). La 3DS a sa propre limite
    /// (<see cref="Api.SyncEndpoints.MaxSaveBytes"/>).
    /// </summary>
    public const int MaxFileBytes = 8 * 1024 * 1024;

    private const string SaveGoneMessage = "Cette sauvegarde n'existe plus.";
    public const string TooBigMessage = "Fichier trop gros (plus de 8 Mo) : ce n'est pas une sauvegarde Pokémon.";

    /// <summary>
    /// Sauvegardes et mondes stockés par compte, au plus : la taille de la collection ne compte que les Pokémon, une partie
    /// vide passerait toujours (chacune garde son fichier en base, jusqu'à 8 Mo).
    /// </summary>
    public const int MaxSavesPerAccount = 50;

    public static readonly string SaveLimitMessage =
        $"Tu as déjà {MaxSavesPerAccount} sauvegardes stockées, le maximum : supprimes-en une avant d'en ajouter une autre.";

    /// <summary>Refus d'une nouvelle sauvegarde quand le compte en a déjà <see cref="MaxSavesPerAccount"/> ; null sinon.</summary>
    private static async Task<StoreResult?> SaveLimitRefusalAsync(ApplicationDbContext db, string ownerId) =>
        await db.StoredSaves.CountAsync(s => s.OwnerId == ownerId) >= MaxSavesPerAccount
            ? new(StoreStatus.SaveLimit, SaveLimitMessage)
            : null;

    /// <summary>Contenu d'un fichier choisi dans le navigateur, refusé au-delà de <see cref="MaxFileBytes"/>.</summary>
    public static async Task<byte[]> ReadUploadAsync(Microsoft.AspNetCore.Components.Forms.IBrowserFile file)
    {
        if (file.Size > MaxFileBytes)
            throw new InvalidDataException(TooBigMessage);
        await using var stream = file.OpenReadStream(maxAllowedSize: MaxFileBytes);
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return ms.ToArray();
    }

    public async Task<List<StoredSaveInfo>> ListAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var saves = await (
                from s in db.StoredSaves.AsNoTracking()
                where s.OwnerId == ownerId
                join m in db.SaveModifications on s.IdentityKey equals m.IdentityKey into mods
                from m in mods.DefaultIfEmpty()
                orderby s.UploadedAt
                select new StoredSaveInfo(s.Id, s.FileName, s.GameName, s.Generation, s.TrainerName, s.TrainerId,
                    s.PlayTimeSeconds, s.PokemonCount, s.UploadedAt, s.UpdatedAt,
                    m != null, m != null && !s.DownloadedSinceModification, m != null ? m.Withdrawn : 0, m != null && m.ItemsChanged,
                    m != null && m.PokemonTraded, m != null && m.GtsChanged, m != null && m.PokemonMoved))
            .ToListAsync();
        return [.. saves.Select(s => s with { NameHidden = info.Names.IsBlocked(s.TrainerName) })];
    }

    /// <summary>Message à afficher quand une sauvegarde est refusée parce qu'elle est déjà stockée.</summary>
    public static string AlreadyStoredMessage(SaveHolder holder, string userId, string ownAdvice) =>
        holder.OwnerId == userId
            ? $"Cette sauvegarde est déjà stockée dans ta collection (« {holder.FileName} »). {ownAdvice}"
            : OtherAccountMessage; // jamais le nom ni l'adresse de l'autre compte

    /// <summary>Ajout d'une sauvegarde envoyée par le joueur (site ou console).</summary>
    public Task<StoreResult> AddAsync(string ownerId, string fileName, byte[] data) =>
        InTurnAsync(ownerId, () => AddAsync(ownerId, fileName, data, acceptedByAdmin: false));

    /// <summary>
    /// Envoi d'un joueur : compté (<see cref="AccountLimiter.SaveUploadsPerHour"/>), et un seul à la fois par compte. Lire et
    /// analyser un fichier occupe un processeur (quelques dixièmes de seconde pour un millier de Pokémon).
    /// </summary>
    private async Task<StoreResult> InTurnAsync(string ownerId, Func<Task<StoreResult>> upload)
    {
        if (!limiter.TrySaveUpload(ownerId))
            return new(StoreStatus.TooManyUploads, AccountLimiter.TooManySaveUploadsMessage);
        using var turn = await limiter.SaveUploadTurnAsync(ownerId);
        return turn.IsAcquired ? await upload() : new(StoreStatus.TooManyUploads, AccountLimiter.SaveUploadsInProgressMessage);
    }

    /// <summary>
    /// Ajout d'une sauvegarde ; <paramref name="acceptedByAdmin"/> : envoi refusé par le contrôle puis accepté par
    /// l'administration (<see cref="RefusedUploadService"/>), qui n'est pas contrôlé et dispense la sauvegarde des contrôles
    /// suivants (<see cref="StoredSave.ScreeningExempt"/>).
    /// </summary>
    internal async Task<StoreResult> AddAsync(string ownerId, string fileName, byte[] data, bool acceptedByAdmin)
    {
        // Nom donné par le navigateur ou la console : affiché, écrit dans les journaux et dans le nom des copies de sécurité
        fileName = SyncService.CleanFileName(fileName);
        if (CobblemonSave.IsZip(data))
            return await WorldAllowedAsync(ownerId) ? await AddWorldAsync(ownerId, fileName, data) : Invalid();
        if (!TryRead(data, fileName, out var sav))
            return Invalid();
        var identity = SaveIdentity.Of(sav);
        var pokemon = ReadAllPokemon(sav).ToList();
        // Analysé avant la transaction (un millier de Pokémon : quelques dixièmes de seconde), et seulement si rien d'autre ne refuse
        // l'envoi. Les autres refus sont revus dans la transaction : la base a pu changer pendant l'analyse.
        var screening = ScreeningReport.Clean;
        if (!acceptedByAdmin && ScreeningOn)
        {
            await using (var before = await dbFactory.CreateDbContextAsync())
            {
                if (await AddRefusalAsync(before, ownerId, identity, fileName, pokemon, data) is { } early)
                    return early;
            }
            screening = await ScreenAsync(sav, pokemon, previousSaveId: null);
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        if (await AddRefusalAsync(db, ownerId, identity, fileName, pokemon, data) is { } refusal)
        {
            await tx.CommitAsync(); // rien d'écrit, sauf peut-être le conflit avec un autre compte (SaveConflicts)
            return refusal;
        }
        var modification = await db.SaveModifications.FindAsync(identity.Key);
        if (screening.Refused)
        {
            var kept = await RefusedUploadService.KeepAsync(db, new(ownerId, null, identity, info.GameName(sav, fileName), fileName, false), screening);
            await tx.CommitAsync();
            return await RefusedUploadService.WriteFileAsync(config, env, kept, data, screening, logger);
        }

        var now = DateTime.UtcNow;
        var save = new StoredSave { OwnerId = ownerId, IdentityKey = identity.Key, UploadedAt = now, ScreeningExempt = acceptedByAdmin };
        Fill(save, sav, identity, fileName, data, now);
        save.DownloadedSinceModification = modification is not null; // c'est la version rendue par le serveur
        ClearIfMoreAdvanced(db, modification, identity.PlayTimeSeconds, save);
        db.StoredSaves.Add(save);
        await AddPokemonAsync(db, save, pokemon, ownerId, now);
        await PokemonOrigins.RecordSaveAsync(db, sav, fileName, pokemon.Select(p => p.Pokemon), now);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // index unique : stockée au même moment par quelqu'un d'autre
        {
            return new(StoreStatus.AlreadyStored, OtherAccountMessage);
        }
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : sauvegarde stockée {File} ({Count} Pokémon).", ownerId, fileName, save.PokemonCount);
        return new(StoreStatus.Ok, $"Sauvegarde « {fileName} » stockée : {save.PokemonCount} Pokémon ajoutés à ta collection.");
    }

    /// <summary>
    /// Refus d'une partie déjà stockée, par ce compte ou par un autre ; dans ce cas, l'administration est prévenue
    /// (<see cref="SaveConflicts"/>). Null si personne ne la stocke.
    /// </summary>
    private static async Task<StoreResult?> HeldRefusalAsync(ApplicationDbContext db, string ownerId, string key, string fileName, int playTime, string ownAdvice)
    {
        var holder = await db.StoredSaves.Where(s => s.IdentityKey == key)
            .Select(s => new SaveHolder(s.Id, s.OwnerId, s.FileName)).FirstOrDefaultAsync();
        if (holder is null)
            return null;
        if (holder.OwnerId != ownerId)
            await SaveConflicts.RecordAsync(db, ownerId, holder.SaveId, fileName, playTime);
        return new(StoreStatus.AlreadyStored, AlreadyStoredMessage(holder, ownerId, ownAdvice));
    }

    /// <summary>
    /// Refus d'une nouvelle sauvegarde, sauf celui du contrôle (<see cref="SaveScreening"/>) : partie déjà stockée, trop de
    /// sauvegardes, version modifiée par le serveur, Pokémon en double, collection pleine. Null si aucun.
    /// </summary>
    private async Task<StoreResult?> AddRefusalAsync(ApplicationDbContext db, string ownerId, SaveIdentity identity, string fileName,
        List<(PKM Pokemon, string Location)> pokemon, byte[] data)
    {
        if (await HeldRefusalAsync(db, ownerId, identity.Key, fileName, identity.PlayTimeSeconds, "Utilise « Mettre à jour » pour la remplacer.") is { } held)
            return held;
        if (await SaveLimitRefusalAsync(db, ownerId) is { } limit)
            return limit;

        // Partie déjà modifiée par le serveur, puis supprimée : on ne peut la renvoyer que dans la version rendue ou plus avancée.
        var modification = await db.SaveModifications.FindAsync(identity.Key);
        if (CheckServerModification(modification, identity.PlayTimeSeconds, m => IsServerVersion(m, data, current: null)) is { } refused)
            return refused;

        return await DuplicateRefusalAsync(db, ownerId, pokemon, exceptSaveId: null)
            ?? await CapacityRefusalAsync(db, ownerId, pokemon.Count, previousCount: 0);
    }

    /// <summary>
    /// Refus d'une sauvegarde ou d'un monde de <paramref name="count"/> Pokémon qui ne tient pas dans la collection ;
    /// <paramref name="previousCount"/> : ceux de la version stockée qu'il remplace (seule la différence compte, une version avec
    /// moins de Pokémon passe toujours). Null si aucun.
    /// </summary>
    private static async Task<StoreResult?> CapacityRefusalAsync(ApplicationDbContext db, string ownerId, int count, int previousCount)
    {
        var usage = await CollectionCapacity.GetUsageAsync(db, ownerId);
        return CollectionCapacity.Exceeds(usage, usage.Used - previousCount + count)
            ? new(StoreStatus.CollectionFull, CollectionCapacity.SaveFullMessage(usage, count, previousCount))
            : null;
    }

    /// <summary>
    /// La sauvegarde stockée du compte qui est la même partie que ce fichier (bouton « Mettre à jour une sauvegarde »), sans
    /// rien changer. Refusé d'avance : fichier non reconnu, partie d'un autre compte, sauvegarde modifiée sur le serveur et
    /// pas téléchargée depuis (son bouton « Mettre à jour » est grisé dans la liste). Les autres contrôles sont ceux de
    /// <see cref="UpdateAsync(string, int, string, byte[], bool)"/> ou de <see cref="AddAsync(string, string, byte[])"/>.
    /// </summary>
    public async Task<SaveMatch> FindMatchAsync(string ownerId, string fileName, byte[] data)
    {
        fileName = SyncService.CleanFileName(fileName);
        var (key, label, playTime, refusal) = await IdentifyAsync(ownerId, fileName, data);
        if (refusal is not null)
            return new(null, label, refusal);

        await using var db = await dbFactory.CreateDbContextAsync();
        var stored = await db.StoredSaves.Where(s => s.IdentityKey == key)
            .Select(s => new { s.Id, s.OwnerId, s.DownloadedSinceModification }).FirstOrDefaultAsync();
        if (stored is null)
            return new(null, label);
        if (stored.OwnerId != ownerId)
        {
            await SaveConflicts.RecordAsync(db, ownerId, stored.Id, fileName, playTime);
            return new(null, label, new(StoreStatus.AlreadyStored, OtherAccountMessage));
        }
        var modification = stored.DownloadedSinceModification ? null : await db.SaveModifications.FindAsync(key);
        return new(stored.Id, label, modification is null ? null : NotDownloadedRefusal(modification));
    }

    /// <summary>Empreinte, nom affiché et temps de jeu de la partie (ou du monde Minecraft) d'un fichier, ou le refus s'il n'est pas reconnu.</summary>
    private async Task<(string Key, string Label, int PlayTime, StoreResult? Refusal)> IdentifyAsync(string ownerId, string fileName, byte[] data)
    {
        if (CobblemonSave.IsZip(data))
        {
            if (!await WorldAllowedAsync(ownerId))
                return ("", "", 0, Invalid());
            return ReadWorld(data, out var refusal) is { } world
                ? (world.IdentityKey!, $"{CobblemonSave.GameName} — {world.WorldName}", world.PlayTimeSeconds!.Value, null)
                : ("", "", 0, refusal);
        }
        if (!TryRead(data, fileName, out var sav))
            return ("", "", 0, Invalid());
        var identity = SaveIdentity.Of(sav);
        return (identity.Key, $"{info.GameName(sav, fileName)} — {identity.TrainerName}", identity.PlayTimeSeconds, null);
    }

    /// <summary>
    /// Remplace une sauvegarde stockée par une version plus récente de la même partie, et ses Pokémon par ceux du fichier.
    /// Si le fichier a moins de temps de jeu (vieille copie ?), rien n'est fait sans <paramref name="acceptOlder"/>.
    /// Si le serveur a modifié la partie (retrait de Pokédollars), il faut l'avoir téléchargée, et le fichier doit être
    /// plus avancé que la version modifiée, sans exception (voir <see cref="CheckServerModification"/>).
    /// </summary>
    public Task<StoreResult> UpdateAsync(string ownerId, int saveId, string fileName, byte[] data, bool acceptOlder = false) =>
        InTurnAsync(ownerId, () => UpdateAsync(ownerId, saveId, fileName, data, acceptOlder, acceptedByAdmin: false));

    /// <summary>
    /// Mise à jour ; contrôlée (<see cref="SaveScreening"/>) sauf pour une sauvegarde dispensée (<see cref="StoredSave.ScreeningExempt"/>)
    /// ou un envoi accepté par l'administration (<paramref name="acceptedByAdmin"/>, qui pose la dispense).
    /// </summary>
    internal async Task<StoreResult> UpdateAsync(string ownerId, int saveId, string fileName, byte[] data, bool acceptOlder, bool acceptedByAdmin)
    {
        // Nom donné par le navigateur ou la console : affiché, écrit dans les journaux et dans le nom des copies de sécurité
        fileName = SyncService.CleanFileName(fileName);
        if (CobblemonSave.IsZip(data))
            return await WorldAllowedAsync(ownerId) ? await UpdateWorldAsync(ownerId, saveId, fileName, data, acceptOlder) : Invalid();
        if (!TryRead(data, fileName, out var sav))
            return Invalid();
        var identity = SaveIdentity.Of(sav);

        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return new(StoreStatus.NotFound, SaveGoneMessage);
        if (OtherGameRefusal(save, identity) is { } otherGame)
            return otherGame;
        // Sans les Pokémon de sa version précédente, qu'elle remplace.
        var pokemon = ReadAllPokemon(sav).ToList();
        var modification = await db.SaveModifications.FindAsync(save.IdentityKey);
        var refusal = await DuplicateRefusalAsync(db, ownerId, pokemon, exceptSaveId: save.Id)
            ?? VersionRefusal(modification, save, identity, data, acceptOlder)
            ?? await CapacityRefusalAsync(db, ownerId, pokemon.Count, save.PokemonCount);
        if (refusal is not null)
            return refusal;
        if (!acceptedByAdmin && !save.ScreeningExempt && ScreeningOn && await ScreenAsync(sav, pokemon, save.Id) is { Refused: true } screening)
        {
            var kept = await RefusedUploadService.KeepAsync(db, new(ownerId, save.Id, identity, info.GameName(sav, fileName), fileName, acceptOlder), screening);
            return await RefusedUploadService.WriteFileAsync(config, env, kept, data, screening, logger);
        }

        // Copie écrite avant la transaction : aucune écriture de fichier attendue pendant que la base est verrouillée.
        await WriteBackupAsync(ownerId, save, "remplacee");
        await using var tx = await db.Database.BeginTransactionAsync();

        // Revue dans la transaction : un autre onglet a pu remplir la collection entre-temps.
        if (await CapacityRefusalAsync(db, ownerId, pokemon.Count, save.PokemonCount) is { } full)
            return full;

        var parkStays = await ParkStays.OfSaveAsync(db, save.Id);
        await db.BankPokemon.Where(p => p.StoredSaveId == save.Id).ExecuteDeleteAsync();
        var now = DateTime.UtcNow;
        Fill(save, sav, identity, fileName, data, now);
        if (acceptedByAdmin)
            save.ScreeningExempt = true;
        ClearIfMoreAdvanced(db, modification, identity.PlayTimeSeconds, save);
        await AddPokemonAsync(db, save, pokemon, ownerId, now, parkStays);
        await PokemonOrigins.RecordSaveAsync(db, sav, fileName, pokemon.Select(p => p.Pokemon), now);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException) // modifiée au même moment (retrait depuis un autre onglet...)
        {
            return ConflictResult();
        }
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : sauvegarde {Id} mise à jour ({Count} Pokémon).", ownerId, save.Id, save.PokemonCount);
        return new(StoreStatus.Ok, $"Sauvegarde mise à jour : {save.PokemonCount} Pokémon.");
    }

    /// <summary>Refus d'un fichier qui n'est pas la partie de cette sauvegarde (ou qui remplacerait un monde Minecraft). Null si c'est elle.</summary>
    private static StoreResult? OtherGameRefusal(StoredSave save, SaveIdentity identity)
    {
        if (IsWorld(save))
            return new(StoreStatus.WrongTrainer, "Ce fichier n'est pas ce monde Minecraft : choisis le dossier du monde.");
        return identity.Key == save.IdentityKey
            ? null
            : new(StoreStatus.WrongTrainer,
                $"Ce fichier n'est pas la même partie : dresseur {identity.TrainerName} ({identity.TrainerId}) au lieu de {save.TrainerName} ({save.TrainerId}).");
    }

    /// <summary>
    /// Fichier actuel d'une sauvegarde stockée (avec les éventuelles modifications du serveur), sans la supprimer.
    /// Lève le blocage de « Mettre à jour » posé après un retrait. Null si elle n'existe pas.
    /// </summary>
    public async Task<(string FileName, byte[] Data)?> DownloadAsync(string ownerId, int saveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return null;
        if (!save.DownloadedSinceModification && await db.SaveModifications.AnyAsync(m => m.IdentityKey == save.IdentityKey))
        {
            save.DownloadedSinceModification = true;
            save.Version++;
            await db.SaveChangesAsync(); // jeton de concurrence : échoue si un retrait vient de modifier le fichier
        }
        return (save.FileName, ForPlayer(save));
    }

    /// <summary>
    /// Refus de la nouvelle version d'une partie : modifiée par le serveur et pas téléchargée depuis, pas assez avancée
    /// par rapport à la version modifiée, ou moins de temps de jeu (sans <paramref name="acceptOlder"/>). Null : acceptée.
    /// </summary>
    private static StoreResult? VersionRefusal(SaveModification? modification, StoredSave save, SaveIdentity identity, byte[] data,
        bool acceptOlder)
    {
        if (modification is not null)
            return ModifiedRefusal(modification, save, identity.PlayTimeSeconds, m => IsServerVersion(m, data, save.Data));
        if (identity.PlayTimeSeconds < save.PlayTimeSeconds && !acceptOlder)
            return new(StoreStatus.OlderPlayTime,
                $"Ce fichier a moins de temps de jeu que la version stockée ({SaveIdentity.FormatPlayTime(save.PlayTimeSeconds)} → {SaveIdentity.FormatPlayTime(identity.PlayTimeSeconds)}) : c'est peut-être une ancienne copie.",
                save.PlayTimeSeconds, identity.PlayTimeSeconds);
        return null;
    }

    /// <summary>
    /// Refus de la nouvelle version d'une partie (jeu ou monde) modifiée par le serveur : pas téléchargée depuis, ou pas
    /// assez avancée (<see cref="CheckServerModification"/>). Null : acceptée.
    /// </summary>
    private static StoreResult? ModifiedRefusal(SaveModification modification, StoredSave save, int playTime,
        Func<SaveModification, bool> isServerVersion)
    {
        if (!save.DownloadedSinceModification)
            return NotDownloadedRefusal(modification);
        return CheckServerModification(modification, playTime, isServerVersion);
    }

    /// <summary>Refus tant que la version modifiée sur le serveur n'a pas été téléchargée.</summary>
    private static StoreResult NotDownloadedRefusal(SaveModification modification) => new(StoreStatus.ModifiedOnServer,
        $"{Capitalize(DescribeServerChanges(modification))} a modifié cette sauvegarde sur le serveur : télécharge-la et remplace celle de ton jeu avant de la mettre à jour.");

    /// <summary>
    /// Refuse le fichier d'une partie modifiée par le serveur s'il n'est pas plus avancé que la version modifiée :
    /// c'est alors l'ancienne sauvegarde du jeu, qui n'a pas ces changements (argent ou objets retirés encore là, objets
    /// déposés absents, Pokémon déposé encore là). Seule exception, la version modifiée elle-même, rendue au joueur par
    /// « Télécharger » ou la suppression : même temps de jeu et <paramref name="isServerVersion"/> (même fichier pour un
    /// jeu, mêmes Pokémon pour un monde).
    /// </summary>
    private static StoreResult? CheckServerModification(SaveModification? modification, int playTime, Func<SaveModification, bool> isServerVersion)
    {
        if (modification is null || playTime > modification.PlayTimeSeconds)
            return null;
        if (playTime == modification.PlayTimeSeconds && isServerVersion(modification))
            return null;
        return new(StoreStatus.ModifiedOnServer,
            $"{Capitalize(DescribeServerChanges(modification))} a modifié cette partie sur le serveur, et ce fichier n'est pas plus avancé " +
            $"({SaveIdentity.FormatPlayTime(modification.PlayTimeSeconds)} → {SaveIdentity.FormatPlayTime(playTime)}) : c'est sans doute l'ancienne " +
            "sauvegarde de ton jeu, qui n'a pas ces changements. Utilise la version rendue par Monsuta Potaru (« Télécharger » ou suppression), joue un peu, puis réessaie.");
    }

    /// <summary>Le fichier d'un jeu envoyé est la version modifiée par le serveur.</summary>
    /// <param name="current">Fichier stocké, qui reste la version modifiée tant que la trace existe (null après une suppression).</param>

    private static bool IsServerVersion(SaveModification modification, byte[] data, byte[]? current) =>
        current is not null && SameGameBoyMemory(current, data) // la version du site, passée par la Console virtuelle (ou l'inverse)
        || (modification.DataHash is { } hash
            ? hash == SaveModification.Hash(data)
            : TryRead(data, "", out var sav) && sav.Money <= modification.MoneyAfter); // trace posée avant l'empreinte (argent seulement)

    /// <summary>
    /// Deux sauvegardes Game Boy dont la mémoire du jeu (les 32 premiers Ko) est identique : l'une vient d'un émulateur,
    /// qui ajoute quelques octets à la fin (32 792 octets pour une Rouge), l'autre de la Console virtuelle (32 Ko tout
    /// juste), où la console n'écrit que ces 32 Ko.
    /// </summary>
    public static bool SameGameBoyMemory(byte[] a, byte[] b)
    {
        const int memory = 0x8000;
        static bool GameBoySize(int length) => length is >= memory and <= 0x8100;
        return GameBoySize(a.Length) && GameBoySize(b.Length) && a.AsSpan(0, memory).SequenceEqual(b.AsSpan(0, memory));
    }

    /// <summary>
    /// Ce que le serveur a changé dans la partie : « un retrait de 5 000 ₽ », « un transfert d'objets », « un échange de
    /// Pokémon », « un passage par la GTS », « un dépôt ou retrait de Pokémon », ou plusieurs (« un retrait de 5 000 ₽, un
    /// transfert d'objets et un échange de Pokémon »).
    /// </summary>
    public static string DescribeServerChanges(long withdrawn, bool ballsChanged, bool pokemonTraded = false, bool gtsChanged = false,
        bool pokemonMoved = false)
    {
        var parts = new List<string>(5);
        if (withdrawn > 0)
            parts.Add($"un retrait de {InventoryService.FormatMoney(withdrawn)}");
        if (ballsChanged)
            parts.Add("un transfert d'objets");
        if (pokemonTraded)
            parts.Add("un échange de Pokémon");
        if (gtsChanged)
            parts.Add("un passage par la GTS");
        if (pokemonMoved)
            parts.Add("un dépôt ou retrait de Pokémon");
        return parts.Count switch
        {
            0 => "une modification",
            1 => parts[0],
            _ => $"{string.Join(", ", parts.SkipLast(1))} et {parts[^1]}",
        };
    }

    public static string DescribeServerChanges(SaveModification modification) =>
        DescribeServerChanges(modification.Withdrawn, modification.ItemsChanged, modification.PokemonTraded, modification.GtsChanged,
            modification.PokemonMoved);

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Le joueur a envoyé une partie plus avancée que la version modifiée : la trace est levée, tout redevient normal.</summary>
    private static void ClearIfMoreAdvanced(ApplicationDbContext db, SaveModification? modification, int playTime, StoredSave save)
    {
        if (modification is null || playTime <= modification.PlayTimeSeconds)
            return;
        db.SaveModifications.Remove(modification);
        save.DownloadedSinceModification = false;
    }

    public static StoreResult ConflictResult() =>
        new(StoreStatus.Conflict, "Cette sauvegarde vient d'être modifiée ailleurs (autre onglet ?) : recharge la page et recommence.");

    /// <summary>
    /// Retire une sauvegarde stockée et tous ses Pokémon, après en avoir gardé une copie de sécurité.
    /// Renvoie le fichier pour que l'utilisateur le récupère (null si elle n'existe pas).
    /// </summary>
    public async Task<(string FileName, byte[] Data)?> DeleteAsync(string ownerId, int saveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return null;

        await RemoveAsync(db, ownerId, save);
        return (save.FileName, ForPlayer(save));
    }

    /// <summary>
    /// Retire une sauvegarde stockée et tous ses Pokémon sans rendre le fichier (une copie de sécurité est quand même
    /// gardée). Refusé tant qu'une version modifiée par le serveur (argent ou objets) n'a pas été téléchargée : ces
    /// changements, absents du jeu du joueur, seraient perdus (objets déposés compris).
    /// </summary>
    public async Task<StoreResult> DeleteWithoutDownloadAsync(string ownerId, int saveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return new(StoreStatus.NotFound, SaveGoneMessage);
        if (!save.DownloadedSinceModification && await db.SaveModifications.FindAsync(save.IdentityKey) is { } modification)
            return new(StoreStatus.ModifiedOnServer,
                $"{Capitalize(DescribeServerChanges(modification))} a modifié cette sauvegarde sur le serveur : télécharge d'abord " +
                "la version modifiée, sinon ces changements seraient perdus.");

        try
        {
            await RemoveAsync(db, ownerId, save);
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConflictResult(); // un retrait ou un transfert d'objets vient de la modifier
        }
        return new(StoreStatus.Ok, $"Sauvegarde « {save.FileName} » retirée du serveur ({save.PokemonCount} Pokémon).");
    }

    /// <summary>Sauvegardes trouvées au plus par une recherche de l'administration (<see cref="FindForAdminAsync"/>).</summary>
    public const int AdminSearchLimit = 50;

    /// <summary>
    /// Administration : sauvegardes stockées dont le nom de dresseur, l'ID de dresseur ou le pseudo du compte contient
    /// <paramref name="query"/> (les <see cref="AdminSearchLimit"/> premières), pour un administrateur (liste vide sinon).
    /// </summary>
    public async Task<List<AdminStoredSave>> FindForAdminAsync(string callerId, string? query)
    {
        query = query?.Trim() ?? "";
        await using var db = await dbFactory.CreateDbContextAsync();
        if (query.Length == 0 || !await AdminService.IsAdminAsync(db, callerId))
            return [];
        var upper = query.ToUpperInvariant();
        // LIKE de SQLite : sans tenir compte de la casse (lettres sans accent) ; « % », « _ » et « \ » de la recherche pris tels quels
        var escaped = query.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_");
        var pattern = $"%{escaped}%";
        var found = await (from s in db.StoredSaves
                           join u in db.Users on s.OwnerId equals u.Id
                           where EF.Functions.Like(s.TrainerName, pattern, @"\") || s.TrainerId.Contains(query)
                                 || (u.NormalizedUserName != null && u.NormalizedUserName.Contains(upper))
                           orderby s.TrainerName, s.Id
                           select new { s.Id, u.UserName, s.GameName, s.TrainerName, s.TrainerId, s.FileName, s.PokemonCount, s.UpdatedAt })
            .Take(AdminSearchLimit).ToListAsync();
        return [.. found.Select(s => new AdminStoredSave(s.Id, AccountService.HasPseudo(s.UserName) ? s.UserName : null,
            s.GameName, s.TrainerName, s.TrainerId, s.FileName, s.PokemonCount, s.UpdatedAt))];
    }

    /// <summary>
    /// Administration : libère une partie, pour un joueur dont la sauvegarde est refusée parce qu'un autre compte la
    /// stocke (l'identité d'une partie ne prouve rien : un fichier modifié peut prendre le nom et l'ID d'un autre). La
    /// sauvegarde est retirée du compte qui la stocke, avec ses Pokémon (copie de sécurité gardée), même si le serveur l'a
    /// modifiée depuis son dernier téléchargement ; la trace de cette modification est effacée, sans quoi elle refuserait
    /// encore le vrai fichier (<see cref="CheckServerModification"/>).
    /// </summary>
    public async Task<AdminResult> ReleaseForAdminAsync(string callerId, int saveId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId);
        if (save is null)
            return new(false, SaveGoneMessage);
        var owner = await db.Users.Where(u => u.Id == save.OwnerId).Select(u => u.UserName).FirstOrDefaultAsync();
        try
        {
            await RemoveAsync(db, save.OwnerId, save);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(false, ConflictResult().Message);
        }
        await db.SaveModifications.Where(m => m.IdentityKey == save.IdentityKey).ExecuteDeleteAsync();
        if (logger.IsEnabled(LogLevel.Warning))
            logger.LogWarning("Administrateur {Admin} : sauvegarde {Id} libérée (retirée du compte {Owner}).", callerId, save.Id, save.OwnerId);
        var who = AccountService.HasPseudo(owner) ? $"du compte {owner}" : "de son compte";
        return new(true, $"Sauvegarde « {save.FileName} » retirée {who} ({save.PokemonCount} Pokémon), une copie de sécurité est gardée {DeletedBackupsKeptDays} jours : " +
            "cette partie peut maintenant être stockée par un autre compte.");
    }

    /// <summary>
    /// Copie de sécurité, puis retrait de la sauvegarde et de ses Pokémon (jeton de concurrence <c>Version</c>). Les offres de
    /// la GTS dont le Pokémon venait de cette sauvegarde sont retirées : leur Pokémon va dans la boîte de réception.
    /// </summary>
    private async Task RemoveAsync(ApplicationDbContext db, string ownerId, StoredSave save)
    {
        await WriteBackupAsync(ownerId, save, "supprimee");

        await using var tx = await db.Database.BeginTransactionAsync();
        await db.BankPokemon.Where(p => p.StoredSaveId == save.Id).ExecuteDeleteAsync();
        await GtsService.EndOffersOfSaveAsync(db, save, DateTime.UtcNow);
        db.StoredSaves.Remove(save);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : sauvegarde {Id} supprimée.", ownerId, save.Id);
    }

    /// <summary>
    /// Tous les Pokémon que PKHeX trouve dans la sauvegarde, avec leur emplacement :
    /// équipe, boîtes, puis le reste (pension, Boîte Combat... selon le jeu).
    /// </summary>
    /// <summary>
    /// Refus d'une sauvegarde dont un Pokémon est déjà ailleurs dans le compte (stockage interne ou autre sauvegarde stockée,
    /// sauf <paramref name="exceptSaveId"/>) : vieille copie, voir <see cref="PokemonFingerprint"/>. Null si aucun.
    /// </summary>
    private async Task<StoreResult?> DuplicateRefusalAsync(ApplicationDbContext db, string ownerId,
        List<(PKM Pokemon, string Location)> pokemon, int? exceptSaveId)
    {
        var copies = await PokemonFingerprint.FindAsync(db, ownerId, pokemon.Select(p => PokemonFingerprint.Of(p.Pokemon)), exceptSaveId);
        if (PokemonFingerprint.RefusalMessage(copies, PokemonFingerprint.StoreAdvice) is not { } message)
            return await GivenRefusalAsync(db, ownerId, pokemon, exceptSaveId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : sauvegarde refusée, {Count} Pokémon déjà dans le compte.", ownerId, copies.Count);
        return new(StoreStatus.Duplicate, message);
    }

    /// <summary>Refus d'une sauvegarde où est encore un Pokémon que le joueur a donné et qu'un autre a (<see cref="PokemonGifts"/>).</summary>
    private async Task<StoreResult?> GivenRefusalAsync(ApplicationDbContext db, string ownerId, List<(PKM Pokemon, string Location)> pokemon, int? exceptSaveId)
    {
        var prints = pokemon.Select(p => (p.Pokemon, Print: PokemonFingerprint.Of(p.Pokemon))).DistinctBy(p => p.Print).ToList();
        var held = await PokemonGifts.HeldByOthersAsync(db, ownerId, [.. prints.Select(p => p.Print)], exceptSaveId);
        if (held.Count == 0)
            return null;
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : sauvegarde refusée, {Count} Pokémon donnés à un autre joueur.", ownerId, held.Count);
        return new(StoreStatus.Duplicate, PokemonGifts.RefusalMessage([.. prints.Where(p => held.Contains(p.Print)).Select(p => NameOf(p.Pokemon))]));
    }

    /// <summary>« Kadabra N.30 », ou « Œuf ».</summary>
    private string NameOf(PKM pk) => pk.IsEgg ? "Œuf" : $"{info.Describe(pk).SpeciesName} N.{pk.CurrentLevel}";

    /// <summary>Pokémon de la sauvegarde : équipe, boîtes, puis les autres emplacements (pension, Boîte Combat...).</summary>
    public static IEnumerable<(PKM Pokemon, string Location)> ReadAllPokemon(SaveFile sav) =>
        PartyPokemon(sav).Concat(BoxPokemon(sav)).Concat(ExtraPokemon(sav));

    private static PKM? Valid(PKM? pk) => pk is null || pk.Species == 0 ? null : pk;

    private static IEnumerable<(PKM Pokemon, string Location)> PartyPokemon(SaveFile sav)
    {
        if (!sav.HasParty)
            yield break;
        for (int i = 0; i < sav.PartyCount; i++)
        {
            if (Valid(sav.GetPartySlotAtIndex(i)) is { } pk)
                yield return (pk, $"Équipe {i + 1}");
        }
    }

    private static IEnumerable<(PKM Pokemon, string Location)> BoxPokemon(SaveFile sav)
    {
        if (!sav.HasBox)
            yield break;
        var named = sav as IBoxDetailName;
        for (int b = 0; b < sav.BoxCount; b++)
        {
            var name = named?.GetBoxName(b);
            var boxName = string.IsNullOrWhiteSpace(name) ? $"Boîte {b + 1}" : name;
            for (int s = 0; s < sav.BoxSlotCount; s++)
            {
                if (Valid(sav.GetBoxSlotAtIndex(b, s)) is { } pk)
                    yield return (pk, $"{boxName}, case {s + 1}");
            }
        }
    }

    /// <summary>Emplacements hors équipe et boîtes, numérotés par genre (« Pension 1 », « Pension 2 »).</summary>
    private static IEnumerable<(PKM Pokemon, string Location)> ExtraPokemon(SaveFile sav)
    {
        var counts = new Dictionary<StorageSlotType, int>();
        foreach (var slot in sav.GetExtraSlots(true).Where(s => s.Type is not (StorageSlotType.Party or StorageSlotType.Box)))
        {
            if (Valid(slot.Read(sav)) is not { } pk)
                continue;
            counts[slot.Type] = counts.GetValueOrDefault(slot.Type) + 1;
            yield return (pk, $"{SlotTypeName(slot.Type)} {counts[slot.Type]}");
        }
    }

    private static string SlotTypeName(StorageSlotType type) => type switch
    {
        StorageSlotType.Daycare => "Pension",
        StorageSlotType.BattleBox => "Boîte Combat",
        StorageSlotType.GTS => "GTS",
        _ => type.ToString(),
    };

    internal static bool TryRead(byte[] data, string fileName, out SaveFile sav)
    {
        // Un monde Minecraft (zip) n'est jamais donné à PKHeX, qui pourrait prendre un zip de la bonne taille pour une
        // sauvegarde : living dex, complétion, inventaire, échanges, GTS et combats l'ignorent tous ainsi.
        // PKHeX peut modifier le tableau : on lui passe une copie pour stocker le fichier d'origine intact.
        if (!CobblemonSave.IsZip(data) && SaveUtil.TryGetSaveFile(data.ToArray(), out var parsed, fileName))
        {
            SaveVersion.Refine(parsed, fileName); // Vert Feuille, que PKHeX prend pour Rouge Feu
            sav = parsed;
            return true;
        }
        sav = null!;
        return false;
    }

    /// <summary>
    /// Donne leur jeu exact (<see cref="SaveVersion"/> : leurs Pokémon, le nom de leur fichier) aux sauvegardes enregistrées
    /// sous le nom d'un groupe (« Rouge / Bleu », « Or / Argent », « Rubis / Saphir », « Diamant / Perle ») ou comme
    /// « Rouge Feu » (peut-être Vert Feuille) ; appelé au démarrage. Une sauvegarde sans indice garde son nom (relue au
    /// démarrage suivant, sans autre changement).
    /// </summary>
    public static async Task FillGameNamesAsync(ApplicationDbContext db, PokemonInfo info)
    {
        string[] names = [info.GameName(GameVersion.FR), .. Groups.Select(info.GameName)];
        var saves = await db.StoredSaves.Where(s => names.Contains(s.GameName)).ToListAsync();
        foreach (var save in saves)
            if (TryRead(save.Data, save.FileName, out var sav))
                save.GameName = info.GameName(sav, save.FileName);
        await db.SaveChangesAsync();
    }

    /// <summary>Groupes de jeux que PKHeX donne pour une sauvegarde dont il ne connaît pas le jeu exact.</summary>
    private static readonly GameVersion[] Groups = [GameVersion.RB, GameVersion.GS, GameVersion.RS, GameVersion.DP];

    /// <summary>
    /// Remplit l'argent et les PCo (<see cref="StoredSave.Money"/>) des sauvegardes enregistrées avant ces colonnes ; appelé
    /// au démarrage. Repère : argent null (hors mondes Minecraft, qui n'en ont pas ; un fichier illisible reste null et sera
    /// relu au prochain démarrage).
    /// </summary>
    public static async Task FillMoneyAsync(ApplicationDbContext db)
    {
        var saves = await db.StoredSaves.Where(s => s.Money == null && !s.IdentityKey.StartsWith(CobblemonSave.IdentityPrefix)).ToListAsync();
        foreach (var save in saves)
            SaveMoney.Fill(save, TryRead(save.Data, save.FileName, out var sav) ? sav : null);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// All the Mons ouvert à ce compte (« Gestion des droits », relu en base) : sinon, un monde est refusé comme un fichier
    /// inconnu, sans parler de Minecraft.
    /// </summary>
    private async Task<bool> WorldAllowedAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await MenuRightsService.AllowsFeatureAsync(db, ownerId, SiteFeatures.AllTheMons);
    }

    private static StoreResult Invalid() => new(StoreStatus.Invalid, "Fichier non reconnu comme une sauvegarde Pokémon.");

    private void Fill(StoredSave save, SaveFile sav, SaveIdentity identity, string fileName, byte[] data, DateTime now)
    {
        save.FileName = fileName;
        save.Data = data;
        save.GameName = info.GameName(sav, fileName);
        save.Generation = identity.Generation;
        save.TrainerName = identity.TrainerName;
        save.TrainerId = identity.TrainerId;
        save.PlayTimeSeconds = identity.PlayTimeSeconds;
        SaveMoney.Fill(save, sav);
        save.UpdatedAt = now;
        save.Version++;
    }

    /// <summary>
    /// Les Pokémon de la sauvegarde entrent dans la collection, avec la nature et le talent de leur souvenir de la 3G s'ils
    /// en ont un (<see cref="Gen3Memories.ApplyNaturesAsync"/>). <paramref name="parkStays"/> : les places au parc de la
    /// version qu'elle remplace, rendues à ceux qui y sont toujours.
    /// </summary>
    private async Task AddPokemonAsync(ApplicationDbContext db, StoredSave save, IEnumerable<(PKM Pokemon, string Location)> pokemon, string ownerId,
        DateTime now, ParkStays? parkStays = null)
    {
        List<BankPokemon> entries = [];
        foreach (var (pk, location) in pokemon)
        {
            var entry = BankService.CreateEntry(info, pk, ownerId, now);
            entry.StoredSave = save;
            entry.Location = location;
            entry.Position = entries.Count;
            entries.Add(entry);
        }
        await Gen3Memories.ApplyNaturesAsync(db, entries);
        db.BankPokemon.AddRange(entries);
        parkStays?.Return(db, entries);
        save.PokemonCount = entries.Count;
    }

    /// <summary>
    /// Nouvelle version d'une sauvegarde stockée écrite par le serveur (échange de Pokémon), dans la transaction de
    /// l'appelant : fichier remplacé, Pokémon de la collection relus, trace de modification posée (règle anti-copie,
    /// comme un retrait : le joueur doit la télécharger avant de la mettre à jour). Le temps de jeu ne change pas.
    /// L'appelant enregistre (jeton de concurrence <see cref="StoredSave.Version"/>) et fait les copies de sécurité.
    /// </summary>
    internal async Task ApplyServerVersionAsync(ApplicationDbContext db, StoredSave save, SaveFile sav, byte[] data,
        Action<SaveModification> describe, DateTime now)
    {
        var before = await db.BankPokemon.Where(p => p.StoredSaveId == save.Id && p.Fingerprint != null).Select(p => p.Fingerprint!).ToListAsync();
        var parkStays = await ParkStays.OfSaveAsync(db, save.Id);
        await db.BankPokemon.Where(p => p.StoredSaveId == save.Id).ExecuteDeleteAsync();
        save.Data = data;
        SaveMoney.Fill(save, sav);
        save.DownloadedSinceModification = false; // la version que le joueur a pu télécharger n'est plus la bonne
        save.Version++;
        var pokemon = ReadAllPokemon(sav).ToList();
        await RecordSitePokemonAsync(db, pokemon.Select(p => PokemonFingerprint.Of(p.Pokemon)).Except(before), now);
        await AddPokemonAsync(db, save, pokemon, save.OwnerId, now, parkStays);
        await PokemonOrigins.RecordSaveAsync(db, sav, save.FileName, pokemon.Select(p => p.Pokemon), now);
        await MarkModifiedAsync(db, save, sav.Money, SaveModification.Hash(data), describe, now);
    }

    /// <summary>
    /// Nouvelle version d'un monde Minecraft stocké écrite par le serveur (dépôt ou retrait), comme
    /// <see cref="ApplyServerVersionAsync"/> pour un jeu : <paramref name="bundle"/> est ce que stocke « Mes sauvegardes »
    /// (<see cref="CobblemonSave.Bundle"/>). L'empreinte de la trace est celle de ses Pokémon (<see cref="WorldHash"/>) : le
    /// joueur ne récupère que le dossier pokemon, le fichier qu'il renverra ne sera jamais identique octet pour octet.
    /// </summary>
    internal async Task ApplyServerWorldVersionAsync(ApplicationDbContext db, StoredSave save, CobblemonSave world, byte[] bundle,
        Action<SaveModification> describe, DateTime now)
    {
        await db.BankPokemon.Where(p => p.StoredSaveId == save.Id).ExecuteDeleteAsync();
        save.Data = bundle;
        save.DownloadedSinceModification = false;
        save.Version++;
        await AddWorldPokemonAsync(db, save, world, world.AllWithLocation().ToList(), save.OwnerId, now);
        await MarkModifiedAsync(db, save, 0, WorldHash(world), describe, now);
    }

    /// <summary>
    /// Retient les Pokémon que le site vient d'écrire dans une sauvegarde (absents de sa version précédente) : le contrôle
    /// des envois ne les jugera pas (<see cref="SitePokemon"/>). Dans la transaction de l'appelant ; une empreinte déjà
    /// connue reste (deux validations simultanées ne se gênent pas).
    /// </summary>
    private static async Task RecordSitePokemonAsync(ApplicationDbContext db, IEnumerable<string> fingerprints, DateTime now)
    {
        foreach (var fingerprint in fingerprints.Distinct())
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO SitePokemon (Fingerprint, RecordedAt) VALUES ({fingerprint}, {now}) ON CONFLICT (Fingerprint) DO NOTHING");
    }

    /// <summary>
    /// Contrôle des hackroms et des Pokémon modifiés (<see cref="SaveScreening"/>), sans les Pokémon connus du site : ceux
    /// qu'il a écrits dans une sauvegarde (<see cref="SitePokemon"/>), et ceux de la version stockée qu'on met à jour
    /// (<paramref name="previousSaveId"/> : déjà acceptés, ou stockés avant le contrôle).
    /// </summary>
    private async Task<ScreeningReport> ScreenAsync(SaveFile sav, List<(PKM Pokemon, string Location)> pokemon, int? previousSaveId)
    {
        var fingerprints = pokemon.Select(p => PokemonFingerprint.Of(p.Pokemon)).Distinct().ToList();
        await using var db = await dbFactory.CreateDbContextAsync();
        var known = await db.SitePokemon.AsNoTracking().Where(p => fingerprints.Contains(p.Fingerprint)).Select(p => p.Fingerprint).ToListAsync();
        if (previousSaveId is { } id)
            known.AddRange(await db.BankPokemon.AsNoTracking().Where(p => p.StoredSaveId == id && p.Fingerprint != null)
                .Select(p => p.Fingerprint!).ToListAsync());
        return SaveScreening.Analyze(sav, pokemon, known.ToHashSet(), info);
    }

    /// <summary>Pose ou complète la trace « modifiée sur le serveur », rattachée à la partie : elle survit à une suppression.</summary>
    private static async Task MarkModifiedAsync(ApplicationDbContext db, StoredSave save, long money, string hash,
        Action<SaveModification> describe, DateTime now)
    {
        var modification = await db.SaveModifications.FindAsync(save.IdentityKey);
        if (modification is null)
        {
            modification = new SaveModification { IdentityKey = save.IdentityKey };
            db.SaveModifications.Add(modification);
        }
        modification.PlayTimeSeconds = save.PlayTimeSeconds; // une modification du serveur ne change pas le temps de jeu
        modification.MoneyAfter = money;
        modification.DataHash = hash;
        modification.ModifiedAt = now;
        describe(modification);
    }

    /// <summary>
    /// Empreinte des Pokémon d'un monde (équipe et PC, quel que soit leur emplacement) : à temps de jeu égal, un monde
    /// modifié par le serveur n'est accepté de nouveau qu'avec exactement ces Pokémon (le dossier pokemon rendu par le
    /// site a bien été décompressé dans le monde).
    /// </summary>
    internal static string WorldHash(CobblemonSave world) =>
        SaveModification.Hash(System.Text.Encoding.UTF8.GetBytes(string.Join('\n',
            world.AllWithLocation().Select(p => p.Pokemon.Fingerprint).Order(StringComparer.Ordinal))));

    // ---------- Mondes Minecraft (All the Mons) ----------

    /// <summary>Monde Minecraft stocké (identité « cobblemon:… ») : ni PKHeX, ni fonctions des jeux.</summary>
    public static bool IsWorld(StoredSave save) => save.IdentityKey.StartsWith(CobblemonSave.IdentityPrefix, StringComparison.Ordinal);

    /// <summary>
    /// Ce que reçoit le joueur (« Télécharger », suppression) : pour un monde, seulement le dossier pokemon à décompresser
    /// dans le monde (level.dat et stats restent ceux du jeu) ; pour un jeu, le fichier stocké.
    /// </summary>
    internal static byte[] ForPlayer(StoredSave save) =>
        IsWorld(save) && CobblemonSave.TryRead(save.Data, out _) is { } world ? world.Write() : save.Data;

    /// <summary>
    /// Le monde envoyé, avec son identité (level.dat) et son temps de jeu (stats), sans Pokémon démesuré
    /// (<see cref="CobblemonPokemon.MaxBytes"/>) ; sinon le refus.
    /// </summary>
    private static CobblemonSave? ReadWorld(byte[] data, out StoreResult refusal)
    {
        var world = CobblemonSave.TryRead(data, out var error);
        var message = error;
        if (world is not null)
            message = world.HasLevel ? CobblemonSave.NoStatsMessage : CobblemonSave.NoLevelMessage;
        refusal = new(StoreStatus.Invalid, message);
        if (world is not { HasLevel: true, PlayTimeSeconds: not null })
            return null;
        var tooHeavy = world.AllWithLocation().FirstOrDefault(p => p.Pokemon.ToBytes().Length > CobblemonPokemon.MaxBytes).Location;
        if (tooHeavy is null)
            return world;
        refusal = new(StoreStatus.Invalid, $"Un Pokémon de ce monde est trop gros pour être gardé ({tooHeavy}). "
            + "S'il tient un objet rempli (un sac, par exemple), vide-le dans le jeu, puis renvoie le monde.");
        return null;
    }

    /// <summary>
    /// Stocke un monde Minecraft : une fois sur tout le serveur (joueur + graine), sans Pokémon déjà ailleurs dans le compte,
    /// dans la taille de la collection. Seuls ses fichiers utiles sont gardés (<see cref="CobblemonSave.Bundle"/>).
    /// </summary>
    private async Task<StoreResult> AddWorldAsync(string ownerId, string fileName, byte[] data)
    {
        if (ReadWorld(data, out var refusal) is not { } world)
            return refusal;
        var key = world.IdentityKey!;
        var bundle = world.Bundle(); // avant la transaction : la base n'attend pas la compression

        await using var db = await dbFactory.CreateDbContextAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        if (await HeldRefusalAsync(db, ownerId, key, fileName, world.PlayTimeSeconds!.Value, "Utilise « Mettre à jour » pour le remplacer.") is { } held)
        {
            await tx.CommitAsync(); // le conflit avec un autre compte (SaveConflicts), s'il y en a un
            return held;
        }
        if (await SaveLimitRefusalAsync(db, ownerId) is { } limit)
            return limit;

        var pokemon = world.AllWithLocation().ToList();
        if (await WorldDuplicateRefusalAsync(db, ownerId, pokemon, exceptSaveId: null) is { } duplicate)
            return duplicate;
        // Monde modifié par le serveur (dépôt, retrait) puis supprimé : seulement dans la version rendue ou plus avancé.
        var playTime = world.PlayTimeSeconds!.Value;
        var modification = await db.SaveModifications.FindAsync(key);
        if (CheckServerModification(modification, playTime, m => m.DataHash == WorldHash(world)) is { } refused)
            return refused;
        if (await CapacityRefusalAsync(db, ownerId, pokemon.Count, previousCount: 0) is { } full)
            return full;

        var now = DateTime.UtcNow;
        var save = new StoredSave { OwnerId = ownerId, IdentityKey = key, UploadedAt = now };
        FillWorld(save, world, bundle, fileName, now);
        save.DownloadedSinceModification = modification is not null; // c'est la version rendue par le serveur
        ClearIfMoreAdvanced(db, modification, playTime, save);
        db.StoredSaves.Add(save);
        await AddWorldPokemonAsync(db, save, world, pokemon, ownerId, now);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // index unique : stocké au même moment par quelqu'un d'autre
        {
            return new(StoreStatus.AlreadyStored, OtherAccountMessage);
        }
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : monde Minecraft stocké ({Count} Pokémon).", ownerId, save.PokemonCount);
        return new(StoreStatus.Ok, $"Monde « {world.WorldName} » stocké : {save.PokemonCount} Pokémon ajoutés à ta collection.");
    }

    /// <summary>
    /// Remplace un monde stocké par une version plus récente du même monde (même joueur, même graine). Moins de temps de
    /// jeu : rien sans <paramref name="acceptOlder"/>, comme pour un jeu.
    /// </summary>
    private async Task<StoreResult> UpdateWorldAsync(string ownerId, int saveId, string fileName, byte[] data, bool acceptOlder)
    {
        if (ReadWorld(data, out var refusal) is not { } world)
            return refusal;

        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return new(StoreStatus.NotFound, SaveGoneMessage);
        if (world.IdentityKey != save.IdentityKey)
            return new(StoreStatus.WrongTrainer, IsWorld(save)
                ? $"Ce n'est pas le même monde (« {world.WorldName} » au lieu de « {save.TrainerName} », ou une autre graine, ou un autre joueur)."
                : "Ce dossier est un monde Minecraft, pas cette partie.");
        var pokemon = world.AllWithLocation().ToList();
        if (await WorldDuplicateRefusalAsync(db, ownerId, pokemon, exceptSaveId: save.Id) is { } duplicate)
            return duplicate;
        var playTime = world.PlayTimeSeconds!.Value;
        var modification = await db.SaveModifications.FindAsync(save.IdentityKey);
        if (WorldVersionRefusal(modification, save, world, acceptOlder) is { } versionRefusal)
            return versionRefusal;

        await WriteBackupAsync(ownerId, save, "remplacee"); // avant la transaction, comme pour un jeu
        var bundle = world.Bundle(); // de même
        await using var tx = await db.Database.BeginTransactionAsync();
        if (await CapacityRefusalAsync(db, ownerId, pokemon.Count, save.PokemonCount) is { } full)
            return full;

        await db.BankPokemon.Where(p => p.StoredSaveId == save.Id).ExecuteDeleteAsync();
        var now = DateTime.UtcNow;
        FillWorld(save, world, bundle, fileName, now);
        ClearIfMoreAdvanced(db, modification, playTime, save);
        await AddWorldPokemonAsync(db, save, world, pokemon, ownerId, now);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return ConflictResult();
        }
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : monde {Id} mis à jour ({Count} Pokémon).", ownerId, save.Id, save.PokemonCount);
        return new(StoreStatus.Ok, $"Monde mis à jour : {save.PokemonCount} Pokémon.");
    }

    /// <summary>
    /// Refus de la nouvelle version d'un monde, comme <see cref="VersionRefusal"/> pour un jeu : modifié par le serveur
    /// (dépôt, retrait) et pas téléchargé depuis, ou pas plus avancé sans les Pokémon rendus ; sinon moins de temps de jeu
    /// (sans <paramref name="acceptOlder"/>). Null : accepté.
    /// </summary>
    private static StoreResult? WorldVersionRefusal(SaveModification? modification, StoredSave save, CobblemonSave world, bool acceptOlder)
    {
        var playTime = world.PlayTimeSeconds!.Value;
        if (modification is not null)
            return ModifiedRefusal(modification, save, playTime, m => m.DataHash == WorldHash(world));
        if (playTime < save.PlayTimeSeconds && !acceptOlder)
            return new(StoreStatus.OlderPlayTime,
                $"Ce monde a moins de temps de jeu que la version stockée ({SaveIdentity.FormatPlayTime(save.PlayTimeSeconds)} → {SaveIdentity.FormatPlayTime(playTime)}) : c'est peut-être une ancienne copie.",
                save.PlayTimeSeconds, playTime);
        return null;
    }

    private async Task<StoreResult?> WorldDuplicateRefusalAsync(ApplicationDbContext db, string ownerId,
        List<(CobblemonPokemon Pokemon, string Location)> pokemon, int? exceptSaveId)
    {
        var copies = await PokemonFingerprint.FindAsync(db, ownerId, pokemon.Select(p => p.Pokemon.Fingerprint), exceptSaveId);
        if (PokemonFingerprint.RefusalMessage(copies, PokemonFingerprint.StoreAdvice) is not { } message)
            return null;
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : monde refusé, {Count} Pokémon déjà dans le compte.", ownerId, copies.Count);
        return new(StoreStatus.Duplicate, message);
    }

    /// <summary>
    /// Un monde : « All the Mons — Kantalia » (le nom du monde à la place du dresseur), génération 0, sans numéro de
    /// dresseur ; seuls ses fichiers utiles sont gardés (<paramref name="bundle"/> : <see cref="CobblemonSave.Bundle"/>).
    /// </summary>
    private static void FillWorld(StoredSave save, CobblemonSave world, byte[] bundle, string fileName, DateTime now)
    {
        save.FileName = fileName;
        save.Data = bundle;
        save.GameName = CobblemonSave.GameName;
        save.Generation = 0;
        save.TrainerName = world.WorldName!;
        save.TrainerId = "";
        save.PlayTimeSeconds = world.PlayTimeSeconds!.Value;
        save.UpdatedAt = now;
        save.Version++;
    }

    private async Task AddWorldPokemonAsync(ApplicationDbContext db, StoredSave save, CobblemonSave world,
        List<(CobblemonPokemon Pokemon, string Location)> pokemon, string ownerId, DateTime now)
    {
        var accountName = await db.Users.Where(u => u.Id == ownerId).Select(u => u.UserName).FirstOrDefaultAsync() ?? "";
        int position = 0;
        foreach (var (mon, location) in pokemon)
        {
            var entry = BankService.CreateEntry(info, mon, BankService.TrainerName(mon, world, accountName), ownerId, now);
            entry.StoredSave = save;
            entry.Location = location;
            entry.Position = position++;
            db.BankPokemon.Add(entry);
        }
        save.PokemonCount = position;
    }

    /// <summary>Copie de sécurité d'une sauvegarde stockée ; seules ses <see cref="BankService.KeptBackups"/> dernières sont gardées.</summary>
    internal async Task WriteBackupAsync(string ownerId, StoredSave save, string suffix)
    {
        var dir = BankService.BackupDirectory(config, env, ownerId);
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var name = Path.GetFileNameWithoutExtension(save.FileName);
        var ext = Path.GetExtension(save.FileName);
        await BankService.WriteBackupAsync(dir, $"s{save.Id}", $"{stamp}_{name}_stockee-{suffix}{ext}", save.Data);
    }

    /// <summary>Jours où les copies de sécurité d'une sauvegarde supprimée sont gardées (de quoi réparer une erreur).</summary>
    public const int DeletedBackupsKeptDays = 30;

    /// <summary>
    /// Efface les copies de sécurité (fichiers « s&lt;id&gt;_… ») des sauvegardes supprimées depuis plus de
    /// <see cref="DeletedBackupsKeptDays"/> jours, toutes ensemble : la suppression a écrit la plus récente. Rend le nombre de
    /// fichiers effacés. Appelée une fois par jour (<see cref="BackupCleanup"/>).
    /// </summary>
    public async Task<int> ForgetDeletedBackupsAsync()
    {
        var root = new DirectoryInfo(BankService.BackupRoot(config, env));
        if (!root.Exists)
            return 0;
        await using var db = await dbFactory.CreateDbContextAsync();
        var stored = (await db.StoredSaves.Select(s => s.Id).ToListAsync()).ToHashSet();
        var limit = DateTime.UtcNow.AddDays(-DeletedBackupsKeptDays);
        var forgotten = root.EnumerateDirectories()
            .SelectMany(dir => dir.EnumerateFiles("s*_*").GroupBy(f => BackupOwner(f.Name)))
            .Where(copies => copies.Key is { } id && !stored.Contains(id) && copies.Max(f => f.LastWriteTimeUtc) < limit)
            .SelectMany(copies => copies).ToList();
        foreach (var file in forgotten)
            file.Delete();
        return forgotten.Count;
    }

    /// <summary>Sauvegarde d'une copie de sécurité, d'après son nom (« s12_… » : 12) ; null si ce n'en est pas une.</summary>
    internal static int? BackupOwner(string fileName) =>
        fileName.StartsWith('s') && int.TryParse(fileName[1..].Split('_')[0], System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out var id) ? id : null;
}

/// <summary>
/// Une fois par jour (et au démarrage) : efface les copies de sécurité des sauvegardes supprimées depuis plus de
/// <see cref="StoredSaveService.DeletedBackupsKeptDays"/> jours (<see cref="StoredSaveService.ForgetDeletedBackupsAsync"/>).
/// </summary>
public sealed class BackupCleanup(IServiceScopeFactory scopes, ILogger<BackupCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var forgotten = await scope.ServiceProvider.GetRequiredService<StoredSaveService>().ForgetDeletedBackupsAsync();
                if (forgotten > 0 && logger.IsEnabled(LogLevel.Information))
                    logger.LogInformation("Copies de sécurité : {Count} fichier(s) de sauvegardes supprimées effacé(s).", forgotten);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Copies de sécurité : échec de l'effacement de celles des sauvegardes supprimées.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
