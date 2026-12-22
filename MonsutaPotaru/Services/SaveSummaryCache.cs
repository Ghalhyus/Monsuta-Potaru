using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Le peu que les listes de sauvegardes (échanges, GTS, living dex, complétion, 3DS) ont besoin de savoir d'un fichier.
/// </summary>
/// <param name="Hash">Empreinte SHA-256 du fichier (<see cref="SaveModification.Hash"/>).</param>
/// <param name="Family">Avec quels jeux elle échange ; null si le fichier est illisible (les listes de jeux sont alors vides).</param>
/// <param name="Console">Console et jeu précis pour la 3DS (<see cref="SyncService.DescribeForConsole"/>).</param>
/// <param name="LivingDexGames">Jeux dont elle peut recevoir le living dex.</param>
/// <param name="CompletionGames">Jeux dont elle peut recevoir la complétion.</param>
/// <param name="ExactGame">Son jeu exact, quand elle convient à plusieurs (<see cref="Services.LivingDexGames.Exact"/>).</param>
public sealed record SaveSummary(string Hash, TradeFamily? Family, (string Name, string Family) Console,
    IReadOnlyList<LivingDexGame> LivingDexGames, IReadOnlyList<LivingDexGame> CompletionGames, LivingDexGame? ExactGame);

/// <summary>Objets du sac et du PC d'une sauvegarde, par clé (<see cref="SaveBag"/>) ; mêmes valeurs que <see cref="ItemSource"/>.</summary>
public sealed record SaveBagContent(string? Unsupported, IReadOnlyDictionary<int, int> Items, IReadOnlyDictionary<int, int> BagItems,
    IReadOnlyDictionary<int, int> Capacity, IReadOnlyDictionary<int, string> MachineLabels, IReadOnlySet<int> LockedMachines,
    IReadOnlyDictionary<int, int>? PcItems, IReadOnlyDictionary<int, int>? PcCapacity)
{
    /// <summary>Fichier que PKHeX ne lit pas.</summary>
    public static readonly SaveBagContent Unreadable = new("Sauvegarde illisible.", new Dictionary<int, int>(), new Dictionary<int, int>(),
        new Dictionary<int, int>(), new Dictionary<int, string>(), new HashSet<int>(), null, null);
}

/// <summary>Où peuvent aller les Pokémon de la boîte de réception de la GTS, pour une sauvegarde.</summary>
/// <param name="HasRoom">Une case de ses boîtes est libre ; sinon rien n'y va, et <paramref name="Fits"/> est vide.</param>
/// <param name="Fits">Pour chaque Pokémon reçu (<see cref="GtsPokemon.Id"/>, qui ne change plus une fois reçu) : il peut y aller.</param>
public sealed record SaveArrivals(bool HasRoom, IReadOnlyDictionary<int, bool> Fits)
{
    public static readonly SaveArrivals None = new(false, new Dictionary<int, bool>());

    public bool Accepts(int gtsId) => HasRoom && Fits.GetValueOrDefault(gtsId);
}

/// <summary>
/// Résumés des sauvegardes stockées déjà lues, en mémoire (<see cref="SaveVersionCache{TKey, T}"/>), pour les pages qui montrent
/// toutes celles d'un compte : 50 fichiers de plusieurs Mo ne sont ni chargés ensemble, ni relus à chaque affichage. Un seul
/// fichier à la fois sur tout le site. Pas pour les mondes Minecraft (<see cref="WorldStepsCache"/>). Singleton.
/// </summary>
public sealed class SaveSummaryCache
{
    /// <summary>Résumés gardés (un peu plus de 1 Ko chacun).</summary>
    public const int MaxSummaries = 5000;

    /// <summary>Sacs gardés (environ 30 Ko chacun, avec la capacité de tous les objets du jeu).</summary>
    public const int MaxBags = 500;

    /// <summary>Progressions de complétions gardées (moins de 1 Ko chacune).</summary>
    public const int MaxProgress = 5000;

    /// <summary>Sauvegardes dont on garde les réponses pour la boîte de réception de la GTS (une ligne par Pokémon reçu).</summary>
    public const int MaxArrivals = 500;

    /// <summary>Sauvegardes et offres de la GTS dont on garde les Pokémon à donner (une ligne par Pokémon qui répond à l'offre).</summary>
    public const int MaxGifts = 2000;

    private readonly SaveVersionCache<int, SaveSummary> summaries;
    private readonly SaveVersionCache<int, SaveBagContent> bags;
    private readonly SaveVersionCache<int, CompletionProgress> progress; // par complétion : son jeu et sa sauvegarde ne changent jamais
    private readonly SaveVersionCache<int, SaveArrivals> arrivals;
    private readonly SaveVersionCache<(int SaveId, int OfferId), IReadOnlyDictionary<int, string?>> gifts;

    public SaveSummaryCache()
    {
        var turn = new SemaphoreSlim(1, 1);
        summaries = new(MaxSummaries, turn);
        bags = new(MaxBags, turn);
        progress = new(MaxProgress, turn);
        arrivals = new(MaxArrivals, turn);
        gifts = new(MaxGifts, turn);
    }

    /// <summary>Résumé de cette sauvegarde à cette version ; null si elle n'est plus stockée.</summary>
    public Task<SaveSummary?> SummaryAsync(ApplicationDbContext db, int saveId, int version) =>
        summaries.GetAsync(saveId, version, () => ReadAsync(db, saveId, Summarize));

    /// <summary>Sac de cette sauvegarde à cette version ; null si elle n'est plus stockée.</summary>
    public Task<SaveBagContent?> BagAsync(ApplicationDbContext db, int saveId, int version) =>
        bags.GetAsync(saveId, version, () => ReadAsync(db, saveId, (_, sav) => sav is null ? SaveBagContent.Unreadable : ReadBag(sav)));

    /// <summary>Progression de cette complétion, tirée de sa sauvegarde à cette version ; null si elle n'est plus stockée.</summary>
    public Task<CompletionProgress?> ProgressAsync(ApplicationDbContext db, int completionId, LivingDexGame game, int saveId, int version) =>
        progress.GetAsync(completionId, version, () => ReadAsync(db, saveId, (_, sav) =>
            CompletionProgress.Of(sav is null ? [] : CompletionGames.Steps(sav, game) ?? [], CompletionSections.For(game))));

    /// <summary>
    /// Ceux de ces Pokémon reçus sur la GTS qui peuvent aller dans cette sauvegarde, d'après <paramref name="read"/> (qui reçoit
    /// les réponses déjà connues pour cette version) ; null si elle n'est plus stockée.
    /// </summary>
    internal Task<SaveArrivals?> ArrivalsAsync(ApplicationDbContext db, int saveId, int version, IReadOnlyCollection<int> gtsIds,
        Func<SaveFile, SaveArrivals?, SaveArrivals> read) =>
        arrivals.GetAsync(saveId, version, known => !known.HasRoom || gtsIds.All(known.Fits.ContainsKey), known =>
            ReadAsync(db, saveId, (file, sav) => sav is null ? SaveArrivals.None : read(sav, file.Version == version ? known : null)));

    /// <summary>
    /// Pour chacun de ces Pokémon de la sauvegarde, pourquoi il ne peut pas être donné pour cette offre (null : il le peut),
    /// d'après <paramref name="read"/> ; null si elle n'est plus stockée ou ne se lit plus.
    /// </summary>
    internal async Task<IReadOnlyDictionary<int, string?>?> GiftsAsync(ApplicationDbContext db, int saveId, int version, int offerId,
        IReadOnlyCollection<int> bankIds, Func<SaveFile, IReadOnlyDictionary<int, string?>> read)
    {
        // Les Pokémon ont une nouvelle ligne à chaque version : s'il en manque, la liste venait d'une version précédente.
        var found = await gifts.GetAsync((saveId, offerId), version, known => known == Unreadable || bankIds.All(known.ContainsKey), _ =>
            ReadAsync(db, saveId, (_, sav) => sav is null ? Unreadable : read(sav)));
        return found == Unreadable ? null : found;
    }

    private static readonly IReadOnlyDictionary<int, string?> Unreadable = new Dictionary<int, string?>();

    /// <summary>
    /// Familles d'échange de ces sauvegardes, par identifiant ; sans les mondes Minecraft ni les fichiers illisibles, qui ne
    /// s'échangent avec rien.
    /// </summary>
    public async Task<Dictionary<int, TradeFamily>> FamiliesAsync(ApplicationDbContext db, IQueryable<StoredSave> saves)
    {
        var families = new Dictionary<int, TradeFamily>();
        foreach (var save in await saves.AsNoTracking().Where(s => s.Generation > 0).Select(s => new { s.Id, s.Version }).ToListAsync())
        {
            if ((await SummaryAsync(db, save.Id, save.Version))?.Family is { } family)
                families[save.Id] = family;
        }
        return families;
    }

    private static async Task<(int Version, T Value)?> ReadAsync<T>(ApplicationDbContext db, int saveId, Func<StoredFile, SaveFile?, T> summarize)
    {
        var file = await db.StoredSaves.AsNoTracking().Where(s => s.Id == saveId)
            .Select(s => new StoredFile(s.Version, s.FileName, s.Data)).FirstOrDefaultAsync();
        if (file is null)
            return null;
        return (file.Version, summarize(file, StoredSaveService.TryRead(file.Data, file.FileName, out var sav) ? sav : null));
    }

    private sealed record StoredFile(int Version, string FileName, byte[] Data);

    private static SaveSummary Summarize(StoredFile file, SaveFile? sav)
    {
        var hash = SaveModification.Hash(file.Data);
        return sav is null
            ? new(hash, null, ("autre", ""), [], [], null)
            : new(hash, TradeFamily.Of(sav), SyncService.DescribeForConsole(sav), LivingDexGames.For(sav), CompletionGames.For(sav),
                LivingDexGames.Exact(sav, file.FileName));
    }

    private static SaveBagContent ReadBag(SaveFile sav)
    {
        var hasPc = SaveBag.HasPc(sav);
        return new(SaveBag.Unsupported(sav), SaveBag.ReadItems(sav), SaveBag.ReadItems(sav, BagPlace.Bag), SaveBag.Capacity(sav),
            SaveBag.MachineLabels(sav), SaveBag.LockedMachines(sav),
            hasPc ? SaveBag.ReadItems(sav, BagPlace.Pc) : null, hasPc ? SaveBag.Capacity(sav, BagPlace.Pc) : null);
    }
}
