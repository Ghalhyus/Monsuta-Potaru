using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Ce qu'il faut pour afficher un Pokémon de la banque dans une grille.</summary>
/// <param name="StoredSaveId">Renseigné pour un Pokémon d'une sauvegarde stockée (lecture seule).</param>
/// <param name="Location">Place dans la sauvegarde stockée (« Équipe 1 », « Boîte 2, case 5 », « Pension 1 »).</param>
/// <param name="IsMinecraft">Pokémon de Minecraft (Cobblemon) : ni GTS, ni rubans (voir <see cref="BankService.IsCobblemon"/>).</param>
/// <param name="NameHidden">Caché aux autres joueurs : nom ou dresseur insultant (<see cref="BankPokemon.NameHidden"/>).</param>
/// <param name="StorageGroupId">Groupe du stockage interne (null : « Stockage interne », ou un Pokémon de sauvegarde).</param>
/// <remarks>Un œuf ne dit rien de son contenu : ni espèce (vide), ni niveau (0), ni chromatique, l'image de l'œuf.</remarks>
public sealed record BankListItem(int Id, ushort Species, string SpeciesName, string Nickname, byte Level, bool IsShiny, bool IsEgg, bool IsLegal, int? StoredSaveId,
    string SpriteUrl, string? Location = null, bool IsMinecraft = false, int? StorageGroupId = null, bool NameHidden = false)
{
    /// <summary>Bulle de sa case : « surnom (espèce) N.niveau », « Œuf » pour un œuf.</summary>
    public string Label => PokemonLabel.Of(IsEgg, Nickname, SpeciesName, Level);
}


/// <summary>
/// Filtre de « Ma collection » : tout, un groupe du stockage interne (<paramref name="BankOnly"/>, et
/// <paramref name="StorageGroupId"/> : null pour « Stockage interne »), ou une sauvegarde stockée ;
/// <paramref name="Criteria"/> ajoute les filtres des pastilles (type, nature, IV...) ; <paramref name="Group"/> garde un
/// seul dossier du mode compact (une espèce, ou les œufs).
/// </summary>
/// <param name="ForVisitor">Vu par un autre joueur : sans les Pokémon au nom insultant (<see cref="BankPokemon.NameHidden"/>).</param>
/// <param name="HideMinecraft">Sans les Pokémon de Minecraft : All the Mons fermé à celui qui regarde (« Gestion des droits »).</param>
public readonly record struct CollectionFilter(bool BankOnly = false, int? StoredSaveId = null, PokemonCriteria? Criteria = null,
    CollectionGroupKey? Group = null, int? StorageGroupId = null, bool HideMinecraft = false, bool ForVisitor = false)
{
    public static readonly CollectionFilter All = new();
    /// <summary>Le groupe par défaut du stockage interne, « Stockage interne ».</summary>
    public static readonly CollectionFilter Bank = new(BankOnly: true);
    /// <summary>Un groupe du stockage interne (null : « Stockage interne »).</summary>
    public static CollectionFilter Storage(int? groupId) => new(BankOnly: true, StorageGroupId: groupId);
    public static CollectionFilter Save(int id) => new(StoredSaveId: id);
}

/// <summary>Critère de tri de « Ma collection ».</summary>
public enum CollectionSortBy { Arrival, Name, Dex, Quantity }

/// <summary>
/// Tri de « Ma collection » : par arrivée (les plus récents d'abord), par nom d'espèce ou par numéro de Pokédex (croissants),
/// ou, en mode compact seulement, par quantité (les dossiers les plus nombreux d'abord ; leur contenu par arrivée) ;
/// <paramref name="Reversed"/> inverse ce sens. Les œufs sont toujours à la fin, par arrivée (leur espèce reste cachée) ; à
/// égalité (même espèce), les plus récents d'abord.
/// </summary>
public readonly record struct CollectionSort(CollectionSortBy By = CollectionSortBy.Arrival, bool Reversed = false);

public sealed class BankService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    PokemonInfo info,
    ILogger<BankService> logger,
    StoredSaveService storedSaves)
{
    /// <summary>
    /// Pokémon d'un groupe du stockage interne (null : « Stockage interne ») : ceux que « Transfert » peut retirer
    /// ou déplacer dans un autre groupe.
    /// </summary>
    public async Task<List<BankPokemon>> ListAsync(string ownerId, string? search = null, int? groupId = null)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await Query(db, ownerId, search, CollectionFilter.Storage(groupId)).ToListAsync();
    }

    public async Task<int> CountAsync(string ownerId, string? search = null, CollectionFilter filter = default, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Query(db, ownerId, search, filter).CountAsync(ct);
    }

    /// <summary>
    /// Une tranche de la collection, sans les octets du Pokémon (affichage seulement) :
    /// la page « Ma collection » charge ainsi au fur et à mesure du défilement.
    /// </summary>
    public async Task<List<BankListItem>> GetRangeAsync(string ownerId, string? search, int skip, int take, CollectionFilter filter = default,
        CollectionSort sort = default, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Sorted(Filtered(db, ownerId, search, filter), sort)
            .Skip(skip)
            .Take(take)
            .Select(ListItem)
            .ToListAsync(ct);
    }

    /// <summary>Ces Pokémon du compte (cases des espèces seules du mode compact), dans le désordre.</summary>
    public async Task<List<BankListItem>> GetItemsAsync(string ownerId, IReadOnlyCollection<int> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0)
            return [];
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.BankPokemon.AsNoTracking().Where(p => p.OwnerId == ownerId && ids.Contains(p.Id)).Select(ListItem).ToListAsync(ct);
    }

    /// <summary>
    /// Dossiers du mode compact : les Pokémon qui correspondent à la recherche et au filtre, regroupés par espèce (toutes
    /// formes réunies ; les œufs ensemble), avec leur nombre, rangés selon le tri. Une seule requête : au plus un dossier
    /// par espèce.
    /// </summary>
    public async Task<List<CollectionGroup>> GetGroupsAsync(string ownerId, string? search, CollectionFilter filter = default,
        CollectionSort sort = default, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await Filtered(db, ownerId, search, filter)
            .GroupBy(p => new { Species = p.IsEgg ? 0 : (int)p.Species, p.IsEgg })
            .Select(g => new
            {
                g.Key.Species,
                g.Key.IsEgg,
                Count = g.Count(),
                SpeciesName = g.Max(p => p.SpeciesName),
                SortName = g.Max(p => p.SortName),
                Newest = g.Max(p => p.DepositedAt),
                Oldest = g.Min(p => p.DepositedAt),
                FirstPosition = g.Min(p => p.Position),
                LastPosition = g.Max(p => p.Position),
                FirstId = g.Min(p => p.Id),
                LastId = g.Max(p => p.Id),
                SpriteSpecies = g.Min(p => p.Species),
            })
            .ToListAsync(ct);
        return CollectionGroup.Order(rows.Select(r => new CollectionGroup(new((ushort)r.Species, r.IsEgg), r.Count, r.SpeciesName ?? "",
            r.SortName ?? "", r.Newest, r.Oldest, r.FirstPosition, r.LastPosition, r.FirstId, r.LastId, r.SpriteSpecies)), sort);
    }

    /// <summary>Case d'un Pokémon dans la grille (sans ses octets).</summary>
    private static readonly System.Linq.Expressions.Expression<Func<BankPokemon, BankListItem>> ListItem = p =>
        new BankListItem(p.Id, p.Species, p.IsEgg ? "" : p.SpeciesName, p.Nickname, p.IsEgg ? (byte)0 : p.Level, p.IsShiny && !p.IsEgg,
            p.IsEgg, p.IsLegal, p.StoredSaveId,
            PokemonSprites.Url(p.Species, p.Form, (EntityContext)p.Context, p.Gender == 1, p.HeldItem ?? 0, p.IsShiny, p.IsEgg), p.Location,
            p.Extension == CobblemonPokemon.Extension, p.StorageGroupId, p.NameHidden);

    /// <summary>Talents présents dans la collection (hors œufs), pour la liste du filtre « Talent ».</summary>
    public async Task<List<int>> ListAbilitiesAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.BankPokemon.Where(p => p.OwnerId == ownerId && !p.IsEgg && p.Ability > 0)
            .Select(p => p.Ability).Distinct().ToListAsync();
    }

    /// <summary>Occupation de la collection (banque + sauvegardes stockées) et sa limite.</summary>
    public async Task<CollectionUsage> GetUsageAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await CollectionCapacity.GetUsageAsync(db, ownerId);
    }

    public async Task<BankPokemon?> GetAsync(string ownerId, int id)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.BankPokemon.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && p.OwnerId == ownerId);
    }

    /// <summary>
    /// Pokémon d'un utilisateur, filtrés par origine et par espèce / surnom, du plus récent au plus ancien
    /// (et, dans une même sauvegarde stockée, dans l'ordre équipe → boîtes → reste).
    /// </summary>
    private static IQueryable<BankPokemon> Query(ApplicationDbContext db, string ownerId, string? search, CollectionFilter filter) =>
        Filtered(db, ownerId, search, filter).OrderByDescending(p => p.DepositedAt).ThenBy(p => p.Position).ThenByDescending(p => p.Id);

    // Clés de tri (traduites en SQL) : les œufs, déjà rangés à la fin, n'ont ni nom, ni numéro, ni forme.
    private static readonly System.Linq.Expressions.Expression<Func<BankPokemon, string>> NameKey = p => p.IsEgg ? "" : p.SortName;
    private static readonly System.Linq.Expressions.Expression<Func<BankPokemon, int>> DexKey = p => p.IsEgg ? 0 : p.Species;
    private static readonly System.Linq.Expressions.Expression<Func<BankPokemon, int>> FormKey = p => p.IsEgg ? 0 : p.Form;

    /// <summary>
    /// Tri choisi dans « Ma collection » (voir <see cref="CollectionSort"/>) ; aussi appliqué en mémoire aux Pokémon à
    /// choisir d'un échange (<see cref="PickerArrangement"/>), pour qu'ils tombent dans le même ordre.
    /// </summary>
    internal static IQueryable<BankPokemon> Sorted(IQueryable<BankPokemon> query, CollectionSort sort)
    {
        var eggsLast = query.OrderBy(p => p.IsEgg);
        var sorted = (sort.By, sort.Reversed) switch
        {
            (CollectionSortBy.Name, false) => eggsLast.ThenBy(NameKey).ThenBy(FormKey),
            (CollectionSortBy.Name, true) => eggsLast.ThenByDescending(NameKey).ThenBy(FormKey),
            (CollectionSortBy.Dex, false) => eggsLast.ThenBy(DexKey).ThenBy(FormKey),
            (CollectionSortBy.Dex, true) => eggsLast.ThenByDescending(DexKey).ThenBy(FormKey),
            (CollectionSortBy.Arrival, true) => eggsLast.ThenBy(p => p.DepositedAt).ThenByDescending(p => p.Position).ThenBy(p => p.Id),
            _ => eggsLast,
        };
        return sorted.ThenByDescending(p => p.DepositedAt).ThenBy(p => p.Position).ThenByDescending(p => p.Id);
    }

    /// <summary>
    /// Remplit <see cref="BankPokemon.SortName"/> des Pokémon enregistrés avant son ajout (migration <c>SortName</c>) ; appelé
    /// au démarrage, ne fait rien une fois tout rempli.
    /// </summary>
    public static async Task FillSortNamesAsync(ApplicationDbContext db)
    {
        var names = await db.BankPokemon.Where(p => p.SortName == "" && p.SpeciesName != "").Select(p => p.SpeciesName).Distinct().ToListAsync();
        foreach (var name in names)
        {
            var key = BankPokemon.SortKey(name);
            await db.BankPokemon.Where(p => p.SortName == "" && p.SpeciesName == name)
                .ExecuteUpdateAsync(p => p.SetProperty(x => x.SortName, key));
        }
    }

    /// <summary>
    /// Remplit <see cref="BankPokemon.Gender"/> et <see cref="BankPokemon.HeldItem"/> des Pokémon enregistrés avant leur
    /// ajout (migration <c>SpriteDetails</c>), en relisant leurs octets ; appelé au démarrage, ne fait rien une fois tout rempli.
    /// </summary>
    public static async Task FillSpriteDetailsAsync(ApplicationDbContext db)
    {
        while (true)
        {
            var batch = await db.BankPokemon.Where(p => p.Gender == null).OrderBy(p => p.Id).Take(500).ToListAsync();
            if (batch.Count == 0)
                return;
            foreach (var entry in batch)
            {
                var pk = ToPkm(entry);
                entry.Gender = pk?.Gender ?? 2;
                entry.HeldItem = pk?.HeldItem ?? 0;
            }
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Remplit les caractéristiques des filtres (<see cref="PokemonTraits"/> : types, nature, talent, IV, forme, Méga) des
    /// Pokémon enregistrés avant leur ajout (migration <c>CollectionFilters</c>), en relisant leurs octets ; appelé au
    /// démarrage, ne fait rien une fois tout rempli (repère : nature null).
    /// </summary>
    public static async Task FillFilterDetailsAsync(ApplicationDbContext db)
    {
        while (true)
        {
            var batch = await db.BankPokemon.Where(p => p.Nature == null).OrderBy(p => p.Id).Take(500).ToListAsync();
            if (batch.Count == 0)
                return;
            foreach (var entry in batch)
            {
                if (ToPkm(entry) is { } pk)
                    PokemonTraits.Fill(entry, pk);
                else
                    entry.Nature = 0; // octets illisibles : rien à filtrer, mais ne pas les relire à chaque démarrage
            }
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>
    /// Remplit <see cref="BankPokemon.OriginVersion"/> des Pokémon enregistrés avant son ajout (migration
    /// <c>OriginVersion</c>), en relisant leurs octets ; appelé au démarrage, ne fait rien une fois tout rempli.
    /// </summary>
    public static async Task FillOriginVersionsAsync(ApplicationDbContext db)
    {
        while (true)
        {
            var batch = await db.BankPokemon.Where(p => p.OriginVersion == null).OrderBy(p => p.Id).Take(500).ToListAsync();
            if (batch.Count == 0)
                return;
            foreach (var entry in batch)
                entry.OriginVersion = ToPkm(entry) is { } pk ? (int)PokemonOrigins.CaughtIn(pk) : 0;
            await db.SaveChangesAsync();
            db.ChangeTracker.Clear();
        }
    }

    /// <summary>Pokémon d'un utilisateur, filtrés par origine et par espèce / surnom (sans tri).</summary>
    private static IQueryable<BankPokemon> Filtered(ApplicationDbContext db, string ownerId, string? search, CollectionFilter filter)
    {
        var query = db.BankPokemon.AsNoTracking().Where(p => p.OwnerId == ownerId);
        if (filter.BankOnly)
        {
            var groupId = filter.StorageGroupId;
            query = query.Where(p => p.StoredSaveId == null && p.StorageGroupId == groupId);
        }
        else if (filter.StoredSaveId is { } saveId)
            query = query.Where(p => p.StoredSaveId == saveId);
        if (filter.HideMinecraft)
            query = query.Where(p => p.Extension != CobblemonPokemon.Extension);
        if (filter.ForVisitor)
            query = query.Where(p => !p.NameHidden);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim();
            var s = $"%{text}%";
            // Un œuf ne se trouve que par le nom qu'il montre, « Œuf » : l'espèce qu'il contient reste secrète.
            var findsEggs = PokemonSearch.Contains(PokemonLabel.EggName, text);
            query = query.Where(p => (p.IsEgg && findsEggs)
                || (!p.IsEgg && (EF.Functions.Like(p.SpeciesName, s) || EF.Functions.Like(p.Nickname, s))));
        }
        if (filter.Criteria is { } criteria)
            query = criteria.Apply(query);
        if (filter.Group is { } group)
            query = group.Eggs ? query.Where(p => p.IsEgg) : query.Where(p => !p.IsEgg && p.Species == group.Species);
        return query.OrderByDescending(p => p.DepositedAt).ThenBy(p => p.Position).ThenByDescending(p => p.Id);
    }

    /// <summary>Refus d'un dépôt : ce Pokémon est déjà dans le stockage interne (vieille copie de la sauvegarde ?).</summary>
    public static string AlreadyInStorageMessage(string name) =>
        $"{name} est déjà dans ton stockage interne (le même Pokémon, d'une vieille copie de la sauvegarde ?) : dépôt refusé.";

    /// <summary>Refus d'un dépôt : ce Pokémon est déjà sur la GTS (vieille copie de la sauvegarde ?).</summary>
    public static string AlreadyOnGtsMessage(string name) =>
        $"{name} est déjà sur la GTS (le même Pokémon, d'une vieille copie de la sauvegarde ?) : dépôt refusé.";

    /// <summary>Le Pokémon des jeux ; null s'il est illisible, ou s'il vient de Minecraft (<see cref="IsCobblemon"/>).</summary>
    public static PKM? ToPkm(BankPokemon entry) =>
        IsCobblemon(entry) ? null : EntityFormat.GetFromBytes(entry.Data.ToArray(), (EntityContext)entry.Context);

    /// <summary>
    /// Pokémon de Minecraft (Cobblemon, All the Mons) : ses octets sont du NBT, pas un fichier PKHeX. Il ne va que dans
    /// « Ma collection » et dans un monde Minecraft : ni GTS, ni living dex, ni rubans, ni parc.
    /// </summary>
    public static bool IsCobblemon(BankPokemon entry) => entry.Extension == CobblemonPokemon.Extension;

    /// <summary>Le Pokémon de Minecraft enregistré ; null s'il vient d'un jeu ou s'il est illisible.</summary>
    public static CobblemonPokemon? ToCobblemon(BankPokemon entry)
    {
        if (!IsCobblemon(entry))
            return null;
        try
        {
            return CobblemonPokemon.FromBytes(entry.Data);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }

    /// <summary>Fiche d'un Pokémon du compte, quel que soit son format ; null s'il est illisible.</summary>
    public static PokemonView? Describe(PokemonInfo info, BankPokemon entry)
    {
        if (ToCobblemon(entry) is { } mon)
            return info.Describe(mon, entry.OriginalTrainer);
        return ToPkm(entry) is { } pk ? info.Describe(pk, entry.IsLegal) : null;
    }

    /// <summary>Octets du Pokémon au format des boîtes, déchiffrés (ce que garde <see cref="BankPokemon.Data"/>).</summary>
    public static byte[] StoredData(PKM pk)
    {
        var data = new byte[pk.SIZE_STORED];
        pk.WriteDecryptedDataStored(data);
        return data;
    }

    /// <summary>Ligne de base pour un Pokémon : octets bruts + métadonnées d'affichage et de recherche.</summary>
    public static BankPokemon CreateEntry(PokemonInfo info, PKM pk, string ownerId, DateTime now)
    {
        var view = info.Describe(pk);
        var entry = new BankPokemon
        {
            OwnerId = ownerId,
            Data = StoredData(pk),
            Context = (byte)pk.Context,
            Extension = pk.Extension,
            Species = pk.Species,
            Form = pk.Form,
            SpeciesName = view.SpeciesName,
            SortName = BankPokemon.SortKey(view.SpeciesName),
            Nickname = view.Nickname,
            Level = pk.CurrentLevel,
            Gender = pk.Gender,
            HeldItem = pk.HeldItem,
            IsShiny = pk.IsShiny,
            IsEgg = pk.IsEgg,
            IsLegal = view.IsLegal,
            OriginalTrainer = pk.OriginalTrainerName,
            NameHidden = view.NameProblem is not null,
            OriginGame = view.OriginGame,
            OriginVersion = (int)PokemonOrigins.CaughtIn(pk),
            Fingerprint = PokemonFingerprint.Of(pk),
            DepositedAt = now,
        };
        PokemonTraits.Fill(entry, pk); // types, nature, IV... pour les filtres de « Ma collection »
        return entry;
    }

    /// <summary>
    /// Ligne d'un Pokémon de Minecraft : le NBT intact, et ce qu'il faut pour l'afficher, le chercher et le filtrer comme
    /// les autres (« Ma collection »). <paramref name="trainerName"/> : le dresseur affiché (le joueur ne figure que par
    /// son UUID dans le fichier).
    /// </summary>
    public static BankPokemon CreateEntry(PokemonInfo info, CobblemonPokemon mon, string trainerName, string ownerId, DateTime now)
    {
        var view = info.Describe(mon, trainerName);
        var ivs = mon.ReadIvs();
        var (type1, type2) = mon.Species == 0 ? ((byte)0, (byte)0) : PokemonTraits.Types(mon.Species, mon.Form);
        return new BankPokemon
        {
            OwnerId = ownerId,
            Data = mon.ToBytes(),
            Context = (byte)CobblemonPokemon.FormContext,
            Extension = CobblemonPokemon.Extension,
            Species = mon.Species,
            Form = mon.Form,
            SpeciesName = view.SpeciesName,
            SortName = BankPokemon.SortKey(view.SpeciesName),
            Nickname = view.Nickname,
            Level = (byte)Math.Min(mon.Level, 255),
            Gender = mon.Gender,
            HeldItem = mon.HeldItem,
            IsShiny = mon.IsShiny,
            IsEgg = false,
            IsLegal = true, // pas d'analyse de légalité pour Minecraft : ne pas le compter « illégal » dans les filtres
            OriginalTrainer = trainerName,
            NameHidden = view.NameProblem is not null,
            OriginGame = CobblemonSave.GameName,
            OriginVersion = 0,
            Fingerprint = mon.Fingerprint,
            DepositedAt = now,
            // Filtres de « Ma collection » (PokemonTraits.Fill pour les jeux)
            Type1 = type1,
            Type2 = type2,
            Nature = mon.Nature ?? 0,
            Ability = mon.Ability,
            IvHp = ivs[0], IvAtk = ivs[1], IvDef = ivs[2], IvSpA = ivs[3], IvSpD = ivs[4], IvSpe = ivs[5],
            FormKind = PokemonTraits.KindOf(mon.Species, mon.Form, CobblemonPokemon.FormContext),
        };
    }

    /// <summary>
    /// Dresseur affiché d'un Pokémon de Minecraft : son nom s'il est écrit (dresseur non joueur), le pseudo du compte
    /// pour le joueur du monde, sinon « Joueur Minecraft ».
    /// </summary>
    public static string TrainerName(CobblemonPokemon mon, CobblemonSave world, string accountName) =>
        mon.OriginalTrainerName
        ?? (string.Equals(mon.OriginalTrainerId, world.PlayerId, StringComparison.OrdinalIgnoreCase) ? accountName : "Joueur Minecraft");

    /// <summary>Refus si un Pokémon déposé est déjà au stockage interne ou sur la GTS (vieille copie de la sauvegarde).</summary>
    private static async Task EnsureNotStoredAsync(ApplicationDbContext db, string ownerId, SaveSession session)
    {
        var deposited = session.Deposits.Select(d => d.Cobblemon?.Fingerprint ?? PokemonFingerprint.Of(d.Pokemon!)).ToList();
        var inStorage = await PokemonFingerprint.FindAsync(db, ownerId, deposited, internalOnly: true);
        if (inStorage.Count == 0)
            return;
        var name = inStorage[0].IsEgg ? "Un Œuf" : inStorage[0].SpeciesName;
        var message = inStorage[0].StoredSaveLabel == PokemonFingerprint.GtsLabel ? AlreadyOnGtsMessage(name) : AlreadyInStorageMessage(name);
        throw new InvalidOperationException(message + " Annule son dépôt, puis valide de nouveau.");
    }

    /// <summary>Retire du stockage interne les Pokémon retirés ; refus si l'un d'eux n'y est plus.</summary>
    private static async Task DeleteWithdrawalsAsync(ApplicationDbContext db, string ownerId, SaveSession session)
    {
        foreach (var w in session.Withdrawals)
        {
            // Jamais un Pokémon de sauvegarde stockée : ils sont en lecture seule.
            var deleted = await db.BankPokemon.Where(p => p.Id == w.BankId && p.OwnerId == ownerId && p.StoredSaveId == null).ExecuteDeleteAsync();
            if (deleted == 0)
                throw new InvalidOperationException("Un des Pokémon retirés n'est plus dans le stockage interne (retiré depuis un autre onglet ?). Annule et recommence.");
        }
    }

    /// <summary>
    /// Ouvre une sauvegarde stockée (jeu ou monde Minecraft) de ce compte dans « Transfert ». Renvoie le refus à
    /// afficher, ou null si elle est ouverte.
    /// </summary>
    public async Task<string?> OpenAsync(string ownerId, int saveId, SaveSession session)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.AsNoTracking()
            .Where(s => s.Id == saveId && s.OwnerId == ownerId)
            .Select(s => new { s.Version, s.Data, s.FileName })
            .FirstOrDefaultAsync();
        if (save is null)
            return MissingSaveMessage;
        if (!session.Open(saveId, save.Version, save.Data, save.FileName, out var error))
            return error;
        session.Origins = await PokemonOrigins.OfOwnerAsync(db, ownerId); // vrai jeu des Pokémon de 1G et 2G, noté dès la 7G
        session.Memories = await Gen2Memories.OfOwnerAsync(db, ownerId); // souvenirs de la 2G, rendus en quittant la 1G
        session.MemoriesOfGen3 = await Gen3Memories.OfOwnerAsync(db, ownerId); // souvenirs de la 3G, rendus en allant en 3G
        session.KeptMemories = await TransferMemories.OfOwnerAsync(db, ownerId, session.MemoriesOfGen3.Values); // entre la 3G, la 4G, la 5G et après
        return null;
    }

    /// <summary>
    /// Ouvre une sauvegarde stockée de ce compte comme cible d'un transfert entre générations
    /// (<see cref="SaveSession.OpenTarget"/>). Renvoie le refus à afficher, ou null si elle est ouverte.
    /// </summary>
    public async Task<string?> OpenTargetAsync(string ownerId, int saveId, SaveSession session)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.AsNoTracking()
            .Where(s => s.Id == saveId && s.OwnerId == ownerId)
            .Select(s => new { s.Version, s.Data, s.FileName })
            .FirstOrDefaultAsync();
        if (save is null)
            return MissingSaveMessage;
        return session.OpenTarget(saveId, save.Version, save.Data, save.FileName, out var error) ? null : error;
    }

    public const string MissingSaveMessage = "Cette sauvegarde n'est plus dans « Mes sauvegardes ».";

    public const string ChangedSaveMessage =
        "Cette sauvegarde vient d'être modifiée ailleurs (autre onglet, échange, GTS, mise à jour) : rouvre-la et recommence.";

    /// <summary>Refus si un des groupes où vont les dépôts a été supprimé entre-temps (ou n'est pas au joueur).</summary>
    private static async Task EnsureGroupsExistAsync(ApplicationDbContext db, string ownerId, SaveSession session)
    {
        foreach (var groupId in session.Deposits.Select(d => d.GroupId).Distinct())
            if (!await StorageGroupService.OwnsAsync(db, ownerId, groupId))
                throw new InvalidOperationException("Un des groupes où vont tes dépôts a été supprimé. Annule ces dépôts et recommence.");
    }

    /// <summary>
    /// Enregistre les dépôts et retraits en attente : les Pokémon déposés entrent au stockage interne (dans le groupe noté
    /// au dépôt, <see cref="PendingDeposit.GroupId"/>), les retirés en
    /// sortent, et la sauvegarde stockée ouverte (<see cref="SaveSession.StoredSaveId"/>) est réécrite sur le serveur, avec
    /// la trace « modifiée sur le serveur » (règle anti-copie : à télécharger avant toute mise à jour). Tout se passe dans
    /// la collection : sa taille ne change pas. Avec des transferts entre générations (<see cref="SaveSession.Target"/>),
    /// la sauvegarde cible est réécrite elle aussi, dans la même transaction et avec la même trace. Copies de sécurité avant
    /// et après. Lève une
    /// <see cref="InvalidOperationException"/> au message prêt à afficher si rien n'a pu être enregistré. La session est figée
    /// (<see cref="SaveSession.IsCommitting"/>) tant qu'elle ne suit pas la version écrite.
    /// </summary>
    public async Task CommitAsync(string ownerId, SaveSession session)
    {
        StoredSave save;
        CommitTarget? target;
        using (session.BeginCommit())
            (save, target) = await WriteCommitAsync(ownerId, session);
        await BackupAsync(ownerId, $"{BackupName(target)}-apres", save, target); // après la transaction : la base n'attend pas le disque
    }

    private static string BackupName(CommitTarget? target) => target is null ? "depot" : "transfert";

    /// <summary>
    /// Copies « avant », puis la transaction de <see cref="CommitAsync"/> ; la session suit ensuite la version écrite.
    /// Renvoie les sauvegardes réécrites.
    /// </summary>
    private async Task<(StoredSave Save, CommitTarget? Target)> WriteCommitAsync(string ownerId, SaveSession session)
    {
        if (session.StoredSaveId is not { } saveId)
            throw new InvalidOperationException("Choisis d'abord une de tes sauvegardes stockées.");

        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await LoadForCommitAsync(db, ownerId, saveId, session.StoredVersion);
        // Transfert entre générations : la sauvegarde cible est réécrite dans la même transaction.
        var target = session.Target is { Transfers.Count: > 0 } transfer
            ? new CommitTarget(transfer, await LoadForCommitAsync(db, ownerId, transfer.StoredSaveId, transfer.StoredVersion))
            : null;

        // Copies « avant » écrites avant la transaction : aucune écriture de fichier attendue pendant que la base est verrouillée.
        await BackupAsync(ownerId, $"{BackupName(target)}-avant", save, target);
        await using var tx = await db.Database.BeginTransactionAsync();

        // Un Pokémon déjà au stockage interne ne peut pas y entrer une seconde fois : une sauvegarde stockée n'en contient
        // pas (refusée à l'envoi), ceci couvre un dépôt fait entre-temps depuis un autre onglet. Vérifié avant les retraits,
        // sinon retirer l'original et déposer sa copie le dupliquerait.
        await EnsureNotStoredAsync(db, ownerId, session);
        await EnsureGroupsExistAsync(db, ownerId, session);
        var arrivals = await ArrivalsAsync(db, ownerId, session); // avant les retraits, qui suppriment leur ligne
        await DeleteWithdrawalsAsync(db, ownerId, session);

        var now = DateTime.UtcNow;
        await AddDepositsAsync(db, ownerId, session, now);
        await RememberOriginsAsync(db, ownerId, session, arrivals, now);
        var newData = session.WriteStored();
        if (session.Minecraft is { } world)
            await storedSaves.ApplyServerWorldVersionAsync(db, save, world, newData, m => m.PokemonMoved = true, now);
        else
            await storedSaves.ApplyServerVersionAsync(db, save, session.Save!, newData, m => m.PokemonMoved = true, now);
        var targetData = target?.Session.Write();
        if (target is not null && targetData is not null)
            await storedSaves.ApplyServerVersionAsync(db, target.Save, target.Session.Save, targetData, m => m.PokemonMoved = true, now);
        try
        {
            await db.SaveChangesAsync(); // jeton de concurrence : échoue si une sauvegarde a changé depuis sa lecture
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new InvalidOperationException(ChangedSaveMessage);
        }
        await tx.CommitAsync();

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : {Deposits} dépôt(s), {Withdrawals} retrait(s), {Transfers} transfert(s), sauvegarde {Save}.",
                ownerId, session.Deposits.Count, session.Withdrawals.Count, target?.Session.Transfers.Count ?? 0, saveId);

        if (target is not null && targetData is not null)
            session.MarkCommitted(newData, save.Version, targetData, target.Save.Version);
        else
            session.MarkCommitted(newData, save.Version);
        return (save, target);
    }

    /// <summary>
    /// Pokémon arrivés dans la sauvegarde ouverte ou la sauvegarde cible, avec le Pokémon d'où ils viennent et son
    /// empreinte : retraits du stockage interne et transferts entre générations (<see cref="PokemonOrigins.RecordArrivalsAsync"/>,
    /// <see cref="Gen2Memories.RecordAsync"/>).
    /// </summary>
    private static async Task<List<Arrival>> ArrivalsAsync(ApplicationDbContext db, string ownerId, SaveSession session)
    {
        List<Arrival> arrivals = [];
        if (session.Target is { } target)
            foreach (var t in target.Transfers)
                if (target.GetSlot(t.Box, t.Slot) is { } arrived)
                    arrivals.Add(new(PokemonFingerprint.Of(t.Original), t.Original, arrived));
        if (session.Save is null || session.Withdrawals.Count == 0)
            return arrivals;
        var ids = session.Withdrawals.Select(w => w.BankId).ToList();
        var sources = await db.BankPokemon.AsNoTracking().Where(p => p.OwnerId == ownerId && ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);
        foreach (var w in session.Withdrawals)
            if (sources.GetValueOrDefault(w.BankId) is { Fingerprint: { } source } entry && session.GetSlot(w.Box, w.Slot) is { } arrived)
                arrivals.Add(new(source, ToPkm(entry), arrived));
        return arrivals;
    }

    /// <summary>Un Pokémon arrivé dans un jeu : l'empreinte et les données du Pokémon d'où il vient (null : illisibles), et lui.</summary>
    private sealed record Arrival(string SourceFingerprint, PKM? Source, PKM Arrived);

    /// <summary>
    /// Vrai jeu d'origine des Pokémon transférés depuis une sauvegarde de la 1re ou de la 2e génération (son jeu, s'il
    /// n'était pas encore connu), puis celui de chaque Pokémon arrivé dans un autre format (<see cref="PokemonOrigins"/>),
    /// les souvenirs (<see cref="Gen2Memories"/>, <see cref="Gen3Memories"/>, <see cref="TransferMemories"/>), et le suivi des
    /// rubans d'un Pokémon dont le PID a changé (<see cref="RibbonService.FollowAsync"/>) et du joueur qui l'avait donné
    /// (<see cref="PokemonGifts.FollowAsync"/>).
    /// </summary>
    private static async Task RememberOriginsAsync(ApplicationDbContext db, string ownerId, SaveSession session, List<Arrival> arrivals, DateTime now)
    {
        if (session is { GameBoyOrigin: { } game, Target: { } target })
            await PokemonOrigins.RecordAsync(db, game, target.Transfers.Select(t => t.Original), now);
        await PokemonOrigins.RecordArrivalsAsync(db, arrivals.Select(a => (a.SourceFingerprint, a.Arrived)), now);
        // Souvenirs : laissés en arrivant dans une autre génération, rendus (supprimés) en repartant ; jeu d'un Pokémon
        // descendu dans une génération plus ancienne.
        var moves = arrivals.Where(a => a.Source is not null).Select(a => (a.Source!, a.Arrived)).ToList();
        await PokemonOrigins.RecordFromNewerAsync(db, moves, now);
        await TransferMemories.RecordAsync(db, ownerId, moves, now); // avant les deux autres, dont il lit les souvenirs
        await Gen2Memories.RecordAsync(db, ownerId, moves, now);
        await Gen3Memories.RecordAsync(db, ownerId, moves, now);
        await RibbonService.FollowAsync(db, ownerId, moves);
        await PokemonGifts.FollowAsync(db, ownerId, moves);
    }

    /// <summary>Sauvegarde cible d'un transfert entre générations : ses boîtes en mémoire et sa ligne en base.</summary>
    private sealed record CommitTarget(TransferTarget Session, StoredSave Save);

    /// <summary>Copies de sécurité de la sauvegarde ouverte et, pour un transfert, de la sauvegarde cible.</summary>
    private async Task BackupAsync(string ownerId, string suffix, StoredSave save, CommitTarget? target)
    {
        await storedSaves.WriteBackupAsync(ownerId, save, suffix);
        if (target is not null)
            await storedSaves.WriteBackupAsync(ownerId, target.Save, suffix);
    }

    /// <summary>Les Pokémon déposés entrent au stockage interne, chacun dans le groupe noté à son dépôt.</summary>
    private async Task AddDepositsAsync(ApplicationDbContext db, string ownerId, SaveSession session, DateTime now)
    {
        if (session.Deposits.Count == 0)
            return;
        var accountName = session.Minecraft is null ? ""
            : await db.Users.Where(u => u.Id == ownerId).Select(u => u.UserName).FirstOrDefaultAsync() ?? "";
        List<BankPokemon> entries = [];
        foreach (var d in session.Deposits)
        {
            var entry = d.Cobblemon is { } mon
                ? CreateEntry(info, mon, TrainerName(mon, session.Minecraft!, accountName), ownerId, now)
                : CreateEntry(info, d.Pokemon!, ownerId, now);
            entry.StorageGroupId = d.GroupId;
            entries.Add(entry);
        }
        await Gen3Memories.ApplyNaturesAsync(db, entries); // nature qu'un Pokémon venu de la 3G retrouvera
        db.BankPokemon.AddRange(entries);
    }

    /// <summary>
    /// La sauvegarde stockée du joueur à réécrire, suivie par EF ; refus si elle a disparu ou changé depuis son ouverture
    /// (<paramref name="openedVersion"/>).
    /// </summary>
    private static async Task<StoredSave> LoadForCommitAsync(ApplicationDbContext db, string ownerId, int saveId, int openedVersion)
    {
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId)
            ?? throw new InvalidOperationException(MissingSaveMessage);
        if (save.Version != openedVersion)
            throw new InvalidOperationException(ChangedSaveMessage);
        return save;
    }

    /// <summary>Dossier des copies de sécurité d'un utilisateur (créé au besoin).</summary>
    public static string BackupDirectory(IConfiguration config, IWebHostEnvironment env, string ownerId)
    {
        var dir = BackupPathOf(config, env, ownerId);
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Efface le dossier des copies de sécurité d'un utilisateur, à la suppression de son compte (droit à l'effacement).
    /// Rien à faire s'il n'a jamais rien déposé ni retiré.
    /// </summary>
    public static void DeleteBackupDirectory(IConfiguration config, IWebHostEnvironment env, string ownerId)
    {
        var dir = BackupPathOf(config, env, ownerId);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    private static string BackupPathOf(IConfiguration config, IWebHostEnvironment env, string ownerId)
    {
        return Path.Combine(BackupRoot(config, env), ownerId);
    }

    /// <summary>Dossier des copies de sécurité de tous les comptes (un sous-dossier par compte).</summary>
    internal static string BackupRoot(IConfiguration config, IWebHostEnvironment env) =>
        Path.Combine(env.ContentRootPath, config["Bank:BackupPath"] ?? "Data/backups"); // Combine ignore ContentRootPath si le chemin configuré est absolu

    /// <summary>Copies de sécurité gardées par sauvegarde (les plus anciennes sont supprimées).</summary>
    public const int KeptBackups = 10;

    /// <summary>
    /// Place des copies de sécurité d'un compte, toutes sauvegardes réunies (les plus anciennes sont supprimées) : ajouter puis
    /// supprimer sans cesse des sauvegardes laisserait sinon une copie de chacune.
    /// </summary>
    public const int MaxBackupMegabytes = 250;

    /// <summary>
    /// Écrit une copie de sécurité nommée « &lt;groupe&gt;_&lt;nom&gt; », puis ne garde que les <see cref="KeptBackups"/> plus
    /// récentes du groupe, et <see cref="MaxBackupMegabytes"/> Mo pour tout le dossier (sans ses sous-dossiers : les envois
    /// refusés ont leur propre limite) : un joueur qui envoie sans cesse ne remplit pas le disque.
    /// </summary>
    internal static async Task WriteBackupAsync(string dir, string group, string name, byte[] data)
    {
        await File.WriteAllBytesAsync(Path.Combine(dir, $"{group}_{name}"), data);
        var files = new DirectoryInfo(dir).GetFiles()
            .OrderByDescending(f => f.LastWriteTimeUtc).ThenByDescending(f => f.Name, StringComparer.Ordinal).ToList();
        var ofGroup = 0;
        var size = 0L;
        foreach (var file in files)
        {
            if ((file.Name.StartsWith($"{group}_", StringComparison.Ordinal) && ++ofGroup > KeptBackups)
                || size + file.Length > MaxBackupMegabytes * 1024L * 1024)
                file.Delete();
            else
                size += file.Length;
        }
    }
}
