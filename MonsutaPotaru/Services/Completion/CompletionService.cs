using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>Complétion dans la vue générale : jeu, sauvegarde, progression.</summary>
/// <param name="SaveLabel">Dresseur et nom du fichier (pour soi).</param>
/// <param name="PublicSaveLabel">Dresseur seul, sans nom de fichier (pour les autres joueurs).</param>
public sealed record CompletionSummary(int Id, LivingDexGameInfo Game, string SaveLabel, string PublicSaveLabel, CompletionProgress Progress);

/// <summary>Une complétion et toutes ses étapes, lues dans la sauvegarde.</summary>
/// <param name="Notice">Avertissement à afficher (monde stocké sans ses quêtes ni ses succès), ou null.</param>
public sealed record CompletionView(int Id, LivingDexGameInfo Game, string SaveLabel, string PublicSaveLabel,
    IReadOnlyList<CompletionStep> Steps, CompletionProgress Progress, string? Notice = null);

/// <summary>
/// Sauvegarde stockée qui peut recevoir une complétion, et ses jeux possibles (Rouge ou Bleu : au choix) ;
/// <paramref name="Exact"/> : celui que le site devine (<see cref="LivingDexGames.Exact"/>), proposé d'abord.
/// </summary>
public sealed record CompletionCandidate(int SaveId, string Label, IReadOnlyList<LivingDexGame> Games, LivingDexGame? Exact = null);

public sealed record CompletionResult(bool Ok, string Message, int? Id = null);

/// <summary>
/// Complétions d'un compte (« Défis » → « Complétion (100 %) ») : une partie stockée suivie vers le 100 %, lue à chaque
/// affichage dans la sauvegarde liée (elle suit donc chaque mise à jour, site ou 3DS ; un monde Minecraft, plus lourd, n'est
/// lu qu'une fois par version : <see cref="WorldStepsCache"/>). Une par jeu et par compte ; une
/// sauvegarde pour une seule complétion (elle peut aussi avoir son living dex). De la 1re à la 9e génération, et All the
/// Mons sur un monde Minecraft stocké (<see cref="CompletionGames"/>).
/// </summary>
public sealed class CompletionService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    ILogger<CompletionService> logger,
    NameFilter? nameFilter = null,
    WorldStepsCache? worldSteps = null,
    SaveSummaryCache? saveSummaries = null)
{
    /// <summary>Sauvegardes déjà lues ; sans l'instance du site (tests), les siennes.</summary>
    private readonly SaveSummaryCache summaries = saveSummaries ?? new SaveSummaryCache();

    /// <summary>Noms insultants ; sans l'instance du site (tests), la seule liste écrite dans le code.</summary>
    private readonly NameFilter names = nameFilter ?? new NameFilter();

    /// <summary>Étapes des mondes déjà lus ; sans l'instance du site (tests), les siennes.</summary>
    private readonly WorldStepsCache worlds = worldSteps ?? new WorldStepsCache();

    /// <summary>Une complétion et sa sauvegarde, sans le fichier (lu à part, s'il le faut).</summary>
    private sealed record CompletionRow(int Id, LivingDexGame Game, int SaveId, int SaveVersion, string TrainerName, string FileName);

    private static IQueryable<CompletionRow> Rows(IQueryable<Completion> completions) =>
        completions.AsNoTracking().Select(c => new CompletionRow(c.Id, c.Game, c.StoredSaveId, c.StoredSave!.Version,
            c.StoredSave.TrainerName, c.StoredSave.FileName));

    /// <summary>Complétions du compte, dans l'ordre des jeux.</summary>
    /// <param name="forVisitor">Vues par un autre joueur : sans celles d'une sauvegarde au dresseur insultant.</param>
    /// <param name="allTheMons">Faux : sans celle d'All the Mons, pour qui ne l'a pas (son monde n'est alors pas lu).</param>
    public async Task<List<CompletionSummary>> ListAsync(string ownerId, bool forVisitor = false, bool allTheMons = true)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var rows = await Rows(db.Completions.Where(c => c.OwnerId == ownerId && (allTheMons || c.Game != LivingDexGame.AllTheMons))).ToListAsync();
        var list = new List<CompletionSummary>();
        foreach (var c in rows.Where(c => !forVisitor || !names.IsBlocked(c.TrainerName)).OrderBy(c => c.Game))
        {
            if (await ProgressAsync(db, c) is { } progress) // null : supprimée entre les deux lectures
                list.Add(new(c.Id, LivingDexGames.Get(c.Game), SaveLabel(c.TrainerName, c.FileName), c.TrainerName, progress));
        }
        return list;
    }

    /// <summary>
    /// Progression d'une complétion de la liste ou des statistiques, qui les montrent toutes : une sauvegarde n'est lue qu'une
    /// fois par version (<see cref="SaveSummaryCache"/>).
    /// </summary>
    private async Task<CompletionProgress?> ProgressAsync(ApplicationDbContext db, CompletionRow row)
    {
        if (!AllTheMonsLivingDex.Is(row.Game))
            return await summaries.ProgressAsync(db, row.Id, row.Game, row.SaveId, row.SaveVersion);
        var (steps, _) = await StepsAsync(db, row);
        return CompletionProgress.Of(steps, CompletionSections.For(row.Game));
    }

    /// <summary>
    /// Une complétion et ses étapes ; null si elle n'existe pas (ou pas sur ce compte), si elle est cachée aux autres
    /// joueurs (<paramref name="forVisitor"/>), ou si c'est celle d'All the Mons pour qui ne l'a pas
    /// (<paramref name="allTheMons"/> faux), comme <see cref="ListAsync"/>.
    /// </summary>
    public async Task<CompletionView?> GetAsync(string ownerId, int id, bool forVisitor = false, bool allTheMons = true)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var c = await Rows(db.Completions.Where(c => c.Id == id && c.OwnerId == ownerId)).FirstOrDefaultAsync();
        if (c is null || (forVisitor && names.IsBlocked(c.TrainerName)) || (!allTheMons && AllTheMonsLivingDex.Is(c.Game)))
            return null;
        var (steps, notice) = await StepsAsync(db, c);
        return new(c.Id, LivingDexGames.Get(c.Game), SaveLabel(c.TrainerName, c.FileName), c.TrainerName, steps,
            CompletionProgress.Of(steps, CompletionSections.For(c.Game)), notice);
    }

    /// <summary>Jeu sans complétion, ou All the Mons pour un compte qui ne l'a pas.</summary>
    public const string NoCompletionMessage = "Ce jeu n'a pas encore de complétion.";

    /// <summary>
    /// Monde envoyé avant la complétion All the Mons ou avant son Pokédex (ou sans ces dossiers dans le zip) : ce qui manque
    /// ne peut pas être compté.
    /// </summary>
    public const string NoProgressNotice =
        "Ce monde a été envoyé sans une partie de sa progression (quêtes, succès ou Pokédex) : renvoie-le dans « Mes sauvegardes » (le dossier du monde, ou un zip avec ses dossiers « advancements », « ftbquests » et « pokedex »).";

    /// <summary>
    /// Étapes lues dans la sauvegarde ou le monde ; aucune si elle ne se lit plus (elle ne compte alors pour rien). Un monde
    /// sans ses quêtes ni ses succès a toutes ses étapes à faire, avec un avertissement.
    /// </summary>
    private async Task<WorldSteps> StepsAsync(ApplicationDbContext db, CompletionRow row)
    {
        if (!AllTheMonsLivingDex.Is(row.Game))
        {
            var data = await db.StoredSaves.Where(s => s.Id == row.SaveId).Select(s => s.Data).FirstOrDefaultAsync();
            return new(data is not null && StoredSaveService.TryRead(data, row.FileName, out var sav) ? CompletionGames.Steps(sav, row.Game) ?? [] : []);
        }
        return await worlds.GetAsync(row.SaveId, row.SaveVersion, async () =>
            await db.StoredSaves.AsNoTracking().Where(s => s.Id == row.SaveId).Select(s => new StoredWorldFile(s.Version, s.Data)).FirstOrDefaultAsync());
    }

    /// <summary>Étapes d'un monde Minecraft stocké.</summary>
    internal static WorldSteps StepsOfWorld(byte[] data)
    {
        if (!CobblemonSave.IsZip(data) || CobblemonSave.TryRead(data, out _) is not { } world)
            return new([]);
        return new(AllTheMonsCompletion.Steps(world), world.HasProgress ? null : NoProgressNotice);
    }

    /// <summary>Jeux qui ont déjà leur complétion sur ce compte (grisés à la création).</summary>
    public async Task<HashSet<LivingDexGame>> TakenGamesAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return [.. await db.Completions.Where(c => c.OwnerId == ownerId).Select(c => c.Game).ToListAsync()];
    }

    /// <summary>
    /// Sauvegardes stockées qui peuvent recevoir une complétion : de la 1re à la 9e génération (sans les versions japonaises
    /// et coréennes des deux premières) et les mondes Minecraft (All the Mons), pas encore liées à une complétion, avec un
    /// jeu libre.
    /// </summary>
    public async Task<List<CompletionCandidate>> ListCandidatesAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var taken = await db.Completions.Where(c => c.OwnerId == ownerId).Select(c => c.Game).ToListAsync();
        var linked = db.Completions.Select(c => c.StoredSaveId);
        var saves = await db.StoredSaves.AsNoTracking()
            .Where(s => s.OwnerId == ownerId && s.Generation <= 9 && !linked.Contains(s.Id))
            .OrderBy(s => s.UploadedAt)
            .Select(s => new { s.Id, s.GameName, s.TrainerName, s.FileName, s.Version, s.IdentityKey })
            .ToListAsync();
        var candidates = new List<CompletionCandidate>();
        foreach (var s in saves)
        {
            if (s.IdentityKey.StartsWith(CobblemonSave.IdentityPrefix, StringComparison.Ordinal)) // monde Minecraft
            {
                if (!taken.Contains(LivingDexGame.AllTheMons))
                    candidates.Add(new(s.Id, $"{s.GameName} — {SaveLabel(s.TrainerName, s.FileName)}", [LivingDexGame.AllTheMons]));
                continue;
            }
            if (await summaries.SummaryAsync(db, s.Id, s.Version) is not { } summary)
                continue; // supprimée entre les deux lectures
            var games = summary.CompletionGames.Except(taken).ToList();
            if (games.Count > 0)
                candidates.Add(new(s.Id, $"{s.GameName} — {SaveLabel(s.TrainerName, s.FileName)}", games, summary.ExactGame));
        }
        return candidates;
    }

    /// <summary>
    /// Pourquoi cette sauvegarde stockée n'est pas une partie de ce jeu (null : elle l'est). Un monde Minecraft pour All the
    /// Mons, une sauvegarde de jeu pour les jeux (le navigateur peut envoyer l'un pour l'autre).
    /// </summary>
    private static string? GameMismatch(LivingDexGame game, string gameName, byte[] data, string fileName, string identityKey)
    {
        var world = identityKey.StartsWith(CobblemonSave.IdentityPrefix, StringComparison.Ordinal);
        if (AllTheMonsLivingDex.Is(game) || world)
        {
            if (AllTheMonsLivingDex.Is(game) == world)
                return null;
            return world ? $"Ce monde Minecraft n'est pas une partie de {gameName}." : $"Cette sauvegarde n'est pas un monde {gameName}.";
        }
        if (StoredSaveService.TryRead(data, fileName, out var sav) && CompletionGames.For(sav).Contains(game))
            return null;
        return sav is SAV1 { Japanese: true } or SAV2 { Japanese: true } or SAV2 { Korean: true }
            ? "Les sauvegardes japonaises et coréennes n'ont pas encore de complétion."
            : $"Cette sauvegarde n'est pas une partie de {gameName}.";
    }

    /// <summary>Complétion d'un jeu sur une sauvegarde stockée du compte.</summary>
    public async Task<CompletionResult> CreateAsync(string ownerId, int saveId, LivingDexGame game)
    {
        if (!CompletionGames.All.Contains(game))
            return new(false, NoCompletionMessage);
        var gameName = LivingDexGames.Get(game).Name;
        await using var db = await dbFactory.CreateDbContextAsync();
        // All the Mons fermé à ce compte (« Gestion des droits ») : le jeu n'existe pas pour lui.
        if (AllTheMonsLivingDex.Is(game) && !await MenuRightsService.AllowsFeatureAsync(db, ownerId, SiteFeatures.AllTheMons))
            return new(false, NoCompletionMessage);
        var save = await db.StoredSaves.AsNoTracking().Where(s => s.Id == saveId && s.OwnerId == ownerId)
            .Select(s => new { s.FileName, s.Data, s.IdentityKey }).FirstOrDefaultAsync();
        if (save is null)
            return new(false, "Cette sauvegarde n'existe plus.");
        if (GameMismatch(game, gameName, save.Data, save.FileName, save.IdentityKey) is { } mismatch)
            return new(false, mismatch);
        if (await db.Completions.AnyAsync(c => c.OwnerId == ownerId && c.Game == game))
            return new(false, $"Tu as déjà une complétion de {gameName} : supprime-la pour en créer une autre.");
        if (await db.Completions.AnyAsync(c => c.StoredSaveId == saveId))
            return new(false, "Cette sauvegarde a déjà une complétion.");

        var completion = new Completion { OwnerId = ownerId, Game = game, StoredSaveId = saveId, CreatedAt = DateTime.UtcNow };
        db.Completions.Add(completion);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException) // créée au même moment depuis un autre onglet (index uniques)
        {
            return new(false, $"Tu as déjà une complétion de {gameName}, ou cette sauvegarde en a déjà une.");
        }
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : complétion {Game} créée sur la sauvegarde {Save}.", ownerId, game, saveId);
        return new(true, $"Complétion de {gameName} créée.", completion.Id);
    }

    public async Task<bool> DeleteAsync(string ownerId, int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var deleted = await db.Completions.Where(c => c.Id == id && c.OwnerId == ownerId).ExecuteDeleteAsync();
        if (deleted > 0 && logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : complétion {Id} supprimée.", ownerId, id);
        return deleted > 0;
    }

    /// <summary>Complétion de chaque sauvegarde (nom du jeu), pour prévenir qu'elle partira avec elle (« Supprimer »).</summary>
    public async Task<Dictionary<int, string>> NamesBySaveAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return (await db.Completions.Where(c => c.OwnerId == ownerId).Select(c => new { c.StoredSaveId, c.Game }).ToListAsync())
            .ToDictionary(c => c.StoredSaveId, c => LivingDexGames.Get(c.Game).Name);
    }

    private static string SaveLabel(string trainer, string fileName) => $"{trainer} · {fileName}";
}
