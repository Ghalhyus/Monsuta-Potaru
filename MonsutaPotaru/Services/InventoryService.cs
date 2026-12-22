using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Sauvegarde stockée avec son argent et ses PCo (colonnes recopiées du fichier, voir <see cref="SaveMoney"/>) : choix de la
/// sauvegarde qui paie un achat, détail des totaux de l'inventaire.
/// </summary>
/// <param name="BattlePoints">PCo ; null si son jeu n'en a pas.</param>
public sealed record SaveMoneyInfo(int SaveId, string Label, string FileName, long Money, int? BattlePoints, DateTime UploadedAt)
{
    /// <summary>« Noire — Ghal · noir.sav » : ce qu'on cherche dans le choix d'une sauvegarde.</summary>
    public string LabelAndFile => $"{Label} · {FileName}";
}

/// <summary>Argent et PCo de toutes les sauvegardes stockées du joueur, avec le détail par sauvegarde.</summary>
public sealed record MoneyTotals(IReadOnlyList<SaveMoneyInfo> Saves)
{
    public long Money => Saves.Sum(s => s.Money);
    public long BattlePoints => Saves.Sum(s => (long)(s.BattlePoints ?? 0));
}

/// <summary>
/// Un paiement fait (<see cref="InventoryService.PayAsync"/>) : <paramref name="Error"/> null, et <paramref name="Receipt"/> à
/// ajouter au message de l'achat (« Payé par « Noire — Ghal » (reste 12 000 ₽)… »). Sinon le refus, rien n'est payé.
/// </summary>
public sealed record Payment(string? Error, string Receipt = "")
{
    public bool Ok => Error is null;
}

/// <summary>
/// L'achat lui-même, fait dans la transaction du paiement (<see cref="InventoryService.PayAsync"/>) : son refus (tout est
/// annulé, paiement compris), ou null avec la précision du journal (<paramref name="Details"/>).
/// </summary>
public sealed record Purchase(string? Error, string Details = "");

public sealed record WalletOperationView(DateTime At, WalletOperationKind Kind, long Amount, long BalanceAfter, string SaveLabel, string Details)
{
    /// <summary>« Jeu — Dresseur » de <see cref="SaveLabel"/>.</summary>
    public string SaveName => SaveLabel.Split(WalletOperation.FileSeparator)[0];

    /// <summary>Nom du fichier de la sauvegarde au moment de l'opération ; null s'il n'est pas connu.</summary>
    public string? SaveFileName => SaveLabel.Split(WalletOperation.FileSeparator) is [_, var file, ..] && file != "" ? file : null;
}

public sealed record PurchaseResult(bool Ok, string Message, int Limit = 0);

/// <summary>Objet de l'inventaire ou du sac d'une sauvegarde (objet ordinaire, Pokéball, médicament, baie, CT ou DT), prêt à afficher.</summary>
/// <param name="ItemId">Clé de l'objet (voir <see cref="SaveBag"/>) : pour une CT ou une DT, la capacité qu'elle apprend.</param>
/// <param name="Name">Nom sous le titre de sa catégorie (pour une CT ou une DT, celui de la capacité).</param>
public sealed record ItemStack(int ItemId, ItemCategory Category, string Name, string SpriteUrl, int Count);

/// <summary>Sauvegarde stockée telle que proposée pour un transfert d'objets.</summary>
/// <param name="Unsupported">Raison pour laquelle son sac n'est pas pris en charge ; null s'il l'est.</param>
/// <param name="Items">
/// Objets, Pokéballs, médicaments, baies, CT et DT de son sac et de son PC additionnés (jamais les objets rares ni les CS) : ce qu'on
/// consulte. Pour un transfert, voir <see cref="BagItems"/> et <see cref="PcItems"/>.
/// </param>
/// <param name="BagItems">Ceux du sac seulement.</param>
/// <param name="Capacity">Quantité maximale de chaque objet que son sac accepte ; absent si son jeu ne le connaît pas (dépôt).</param>
/// <param name="MachineLabels">Numéro dans son jeu de la CT ou de la DT de chaque capacité (« CT26 »), par clé.</param>
/// <param name="LockedMachines">CT cachées de cette sauvegarde, ni retirées ni déposées (<see cref="SaveBag.LockedMachines"/>).</param>
/// <param name="PcItems">Ceux de son PC d'objets (1re à 3e génération) ; null si son jeu n'en a pas.</param>
/// <param name="PcCapacity">Comme <paramref name="Capacity"/>, pour son PC ; null si son jeu n'en a pas.</param>
public sealed record ItemSource(
    int SaveId, string Label, string TrainerId, string FileName, string GameName, string? Unsupported,
    IReadOnlyList<ItemStack> Items, IReadOnlyList<ItemStack> BagItems, IReadOnlyDictionary<int, int> Capacity,
    IReadOnlyDictionary<int, string> MachineLabels, IReadOnlySet<int> LockedMachines,
    IReadOnlyList<ItemStack>? PcItems = null, IReadOnlyDictionary<int, int>? PcCapacity = null)
{
    /// <summary>La sauvegarde a un PC d'objets, à côté du sac (1re à 3e génération).</summary>
    public bool HasPc => PcItems is not null;

    /// <summary>« Noire — Ghal · noir.sav », pour une liste déroulante (une seule ligne, sans mise en forme).</summary>
    public string LabelAndFile => $"{Label} · {FileName}";

    public int Total(ItemCategory category) => Items.Where(i => i.Category == category).Sum(i => i.Count);

    /// <summary>Quantité d'un objet, sac et PC additionnés.</summary>
    public int CountOf(int itemId) => Items.FirstOrDefault(i => i.ItemId == itemId)?.Count ?? 0;

    public IReadOnlyList<ItemStack> ItemsIn(BagPlace place) => place == BagPlace.Pc ? PcItems ?? [] : BagItems;

    public IReadOnlyDictionary<int, int> CapacityIn(BagPlace place) =>
        place == BagPlace.Pc ? PcCapacity ?? new Dictionary<int, int>() : Capacity;

    /// <summary>Quantité d'un objet dans le sac ou dans le PC.</summary>
    public int CountIn(int itemId, BagPlace place) => ItemsIn(place).FirstOrDefault(i => i.ItemId == itemId)?.Count ?? 0;
}

public sealed record ItemTransferResult(bool Ok, string Message);

/// <summary>
/// Objets déplacés directement d'une sauvegarde stockée à une autre (<see cref="InventoryService.TransferBetweenSavesAsync"/>) :
/// <paramref name="Count"/> × <paramref name="ItemId"/>, pris dans l'endroit <paramref name="From"/> (sac ou PC) de la sauvegarde
/// <paramref name="FromSaveId"/> et mis dans l'endroit <paramref name="To"/> de l'autre.
/// </summary>
public sealed record SaveItemMove(int FromSaveId, BagPlace From, BagPlace To, int ItemId, int Count);

/// <summary>Libellés d'une catégorie d'objets, dans l'ordre d'affichage (<see cref="All"/>).</summary>
public sealed record ItemCategories(ItemCategory Category, string Title, string Empty)
{
    public static readonly IReadOnlyList<ItemCategories> All =
    [
        new(ItemCategory.Items, "Objets", "Aucun objet dans tes sauvegardes stockées."),
        new(ItemCategory.Balls, "Pokéballs", "Aucune Pokéball dans tes sauvegardes stockées."),
        new(ItemCategory.Medicine, "Médicaments", "Aucun médicament dans tes sauvegardes stockées."),
        new(ItemCategory.Berries, "Baies", "Aucune baie dans tes sauvegardes stockées."),
        new(ItemCategory.Machines, "CT / DT", "Aucune CT ni DT dans tes sauvegardes stockées."),
    ];
}

/// <summary>
/// Inventaire du joueur : l'argent, les PCo et les objets (objets ordinaires, Pokéballs, médicaments, baies, CT et DT
/// rangées par capacité) de ses sauvegardes stockées. Le site ne garde rien lui-même (plus de porte-monnaie ni d'objets
/// depuis la refonte du 2026-12-03) : un achat se paie avec l'argent d'une sauvegarde (<see cref="PayAsync"/>), et les
/// objets passent d'une sauvegarde à une autre (<see cref="TransferBetweenSavesAsync"/>). Seule la copie du serveur est
/// modifiée ; la partie est alors marquée « modifiée sur le serveur » (voir <see cref="SaveModification"/>). Chaque
/// opération est inscrite dans un journal.
/// </summary>
public sealed class InventoryService(
    IDbContextFactory<ApplicationDbContext> dbFactory,
    StoredSaveService storedSaves,
    PokemonInfo info,
    SaveSummaryCache summaries,
    ILogger<InventoryService> logger)
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private const string MissingSave = "Cette sauvegarde n'existe plus.";

    public static string FormatMoney(long amount) => $"{amount.ToString("N0", French)} ₽";

    /// <summary>Pokédollars de toutes les sauvegardes stockées du joueur (colonnes, sans relire les fichiers) : barre du haut.</summary>
    public async Task<long> TotalMoneyAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.StoredSaves.Where(s => s.OwnerId == ownerId && s.Money != null).SumAsync(s => s.Money!.Value);
    }

    /// <summary>
    /// Argent et PCo de chaque sauvegarde stockée du joueur (les mondes Minecraft et les fichiers illisibles n'en ont pas),
    /// dans l'ordre de leur arrivée : totaux de l'inventaire et choix de la sauvegarde qui paie.
    /// </summary>
    /// <param name="forVisitor">Vu par un autre joueur : sans les sauvegardes au dresseur insultant.</param>
    public async Task<MoneyTotals> MoneyAsync(string ownerId, bool forVisitor = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var saves = await db.StoredSaves.AsNoTracking()
            .Where(s => s.OwnerId == ownerId && s.Money != null)
            .OrderBy(s => s.UploadedAt).ThenBy(s => s.Id)
            .Select(s => new { s.TrainerName, Info = new SaveMoneyInfo(s.Id, s.GameName + " — " + s.TrainerName, s.FileName, s.Money!.Value, s.BattlePoints, s.UploadedAt) })
            .ToListAsync();
        return new([.. saves.Where(s => !forVisitor || !info.Names.IsBlocked(s.TrainerName)).Select(s => s.Info)]);
    }

    /// <summary>Journal des opérations, du plus récent au plus ancien.</summary>
    public async Task<List<WalletOperationView>> ListOperationsAsync(string ownerId, int take = 200)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.WalletOperations.AsNoTracking()
            .Where(o => o.OwnerId == ownerId)
            .OrderByDescending(o => o.At).ThenByDescending(o => o.Id)
            .Take(take)
            .Select(o => new WalletOperationView(o.At, o.Kind, o.Amount, o.BalanceAfter, o.SaveLabel, o.Details))
            .ToListAsync();
    }

    /// <summary>
    /// Achète <paramref name="lots"/> lots d'emplacements de collection (<see cref="CollectionCapacity.SlotsPerLot"/> chacun,
    /// <see cref="CollectionCapacity.LotPrice"/> l'un), payés par la sauvegarde <paramref name="saveId"/> : paiement, nouvelle
    /// limite et ligne de journal en une seule opération.
    /// </summary>
    public async Task<PurchaseResult> BuyCollectionSlotsAsync(string ownerId, int saveId, int lots)
    {
        if (lots <= 0)
            return new(false, "Choisis au moins un lot.");
        if (lots > 100_000)
            return new(false, "Trop de lots en une seule fois.");

        long cost = lots * CollectionCapacity.LotPrice;
        int slots = lots * CollectionCapacity.SlotsPerLot;
        int limit = 0;
        var payment = await PayAsync(ownerId, saveId, cost, WalletOperationKind.BuyCollectionSlots, async db =>
        {
            var limitBefore = await db.Users.Where(u => u.Id == ownerId).Select(u => u.CollectionLimit).FirstAsync();
            await db.Users.Where(u => u.Id == ownerId)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.CollectionLimit, x => x.CollectionLimit + slots));
            limit = limitBefore + slots;
            return new Purchase(null, $"+{CollectionCapacity.FormatCount(slots)} emplacements ({CollectionCapacity.FormatCount(limitBefore)} → {CollectionCapacity.FormatCount(limit)})");
        });
        if (!payment.Ok)
            return new(false, payment.Error!);

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : {Slots} emplacements achetés pour {Cost} ₽ (limite {Limit}).", ownerId, slots, cost, limit);
        return new(true, $"Collection agrandie : {CollectionCapacity.FormatCount(limit)} emplacements. {payment.Receipt}", limit);
    }

    /// <summary>
    /// Paie <paramref name="price"/> avec l'argent de la sauvegarde stockée <paramref name="saveId"/> (choisie dans le
    /// navigateur : revérifiée, elle doit être à ce joueur) et fait l'achat (<paramref name="purchase"/>), le tout dans une
    /// seule transaction : un achat refusé annule le paiement, un paiement refusé (pas assez d'argent, fichier changé
    /// entre-temps) annule l'achat. La partie est marquée « modifiée sur le serveur » (<see cref="SaveModification"/>) :
    /// son jeu a toujours cet argent tant que le joueur n'y a pas remis la sauvegarde téléchargée.
    /// </summary>
    public async Task<Payment> PayAsync(string ownerId, int saveId, long price, WalletOperationKind kind,
        Func<ApplicationDbContext, Task<Purchase>> purchase)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return new(MissingSave);
        if (!StoredSaveService.TryRead(save.Data, save.FileName, out var sav))
            return new("Impossible de lire cette sauvegarde.");

        var label = $"{save.GameName} — {save.TrainerName}";
        long before = sav.Money;
        if (price > before)
            return new($"Il te faut {FormatMoney(price)}, « {label} » ne contient que {FormatMoney(before)} : il manque {FormatMoney(price - before)}.");
        if (ChangedMoney(save, sav, before - price) is not { } written)
            return new($"La modification de l'argent n'est pas prise en charge pour ce jeu ({save.GameName}).");

        var error = await SaveServerChangeAsync(db, ownerId, [new ServerChange(save, written.Data, written.Check, "paiement", m => m.Withdrawn += price)],
            async now =>
            {
                var done = await purchase(db);
                if (done.Error is null)
                    AddOperation(db, ownerId, now, save, new WalletEntry(kind, -price, before - price, done.Details));
                return done.Error;
            });
        if (error is not null)
            return new(error);
        return new(null, $"Payé par « {label} », il lui reste {FormatMoney(before - price)}. Télécharge-la depuis « Mes sauvegardes » " +
                         "et remets-la dans ton jeu : il a toujours cet argent.");
    }

    /// <summary>
    /// Ajoute <paramref name="amount"/> Pokédollars à la sauvegarde stockée (mode debug), sans dépasser le maximum de son jeu.
    /// La partie est marquée « modifiée sur le serveur », comme pour un paiement. Un message dans les deux cas.
    /// </summary>
    public async Task<Payment> CreditAsync(string ownerId, int saveId, long amount, string details)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var save = await db.StoredSaves.FirstOrDefaultAsync(s => s.Id == saveId && s.OwnerId == ownerId);
        if (save is null)
            return new(MissingSave);
        if (!StoredSaveService.TryRead(save.Data, save.FileName, out var sav))
            return new("Impossible de lire cette sauvegarde.");

        var label = $"{save.GameName} — {save.TrainerName}";
        long before = sav.Money;
        long after = Math.Min(before + amount, sav.MaxMoney);
        if (after == before)
            return new($"« {label} » a déjà le maximum de son jeu ({FormatMoney(before)}).");
        if (ChangedMoney(save, sav, after) is not { } written)
            return new($"La modification de l'argent n'est pas prise en charge pour ce jeu ({save.GameName}).");

        var error = await SaveServerChangeAsync(db, ownerId, [new ServerChange(save, written.Data, written.Check, "credit", _ => { })],
            now =>
            {
                AddOperation(db, ownerId, now, save, new WalletEntry(WalletOperationKind.DebugCredit, after - before, after, details));
                return Task.FromResult<string?>(null);
            });
        if (error is not null)
            return new(error);
        return new(null, $"{FormatMoney(after - before)} ajoutés à « {label} » : {FormatMoney(after)}.");
    }

    /// <summary>
    /// Fichier de la sauvegarde avec <paramref name="money"/> Pokédollars, relu pour vérifier que le jeu a bien pris la
    /// nouvelle valeur (le fichier relu à côté) ; null sinon.
    /// </summary>
    private static (byte[] Data, PKHeX.Core.SaveFile Check)? ChangedMoney(StoredSave save, PKHeX.Core.SaveFile sav, long money)
    {
        sav.Money = (uint)money;
        var data = sav.Write().ToArray();
        return StoredSaveService.TryRead(data, save.FileName, out var check) && check.Money == money ? (data, check) : null;
    }

    // ---------- Objets (objets ordinaires, Pokéballs, médicaments, baies, CT et DT) ----------

    /// <summary>
    /// Sauvegardes stockées de l'utilisateur, avec les objets, Pokéballs, médicaments, baies, CT et DT de leur sac et de leur PC
    /// (lus dans le fichier, une fois par version : <see cref="SaveSummaryCache"/>).
    /// </summary>
    /// <param name="forVisitor">Vues par un autre joueur : sans celles d'un dresseur au nom insultant.</param>
    public async Task<List<ItemSource>> ListItemSourcesAsync(string ownerId, bool forVisitor = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var saves = await db.StoredSaves.AsNoTracking()
            .Where(s => s.OwnerId == ownerId && !s.IdentityKey.StartsWith(CobblemonSave.IdentityPrefix)) // pas les mondes Minecraft
            .OrderBy(s => s.UploadedAt)
            .Select(s => new { s.Id, s.GameName, s.TrainerName, s.TrainerId, s.FileName, s.Version })
            .ToListAsync();
        var sources = new List<ItemSource>();
        foreach (var s in saves.Where(s => !forVisitor || !info.Names.IsBlocked(s.TrainerName)))
        {
            if (await summaries.BagAsync(db, s.Id, s.Version) is not { } bag)
                continue; // supprimée entre les deux lectures
            sources.Add(new ItemSource(s.Id, $"{s.GameName} — {s.TrainerName}", s.TrainerId, s.FileName, s.GameName, bag.Unsupported,
                Stacks(bag.Items), Stacks(bag.BagItems), bag.Capacity, bag.MachineLabels, bag.LockedMachines,
                bag.PcItems is { } pc ? Stacks(pc) : null, bag.PcCapacity));
        }
        return sources;
    }

    /// <summary>Dépose ou retire les objets à chaque endroit du sac. Refus du sac (message), ou null.</summary>
    private string? ChangeBag(PKHeX.Core.SaveFile sav, Dictionary<BagPlace, Dictionary<int, int>> moves, bool deposit, string gameName)
    {
        foreach (var (place, quantities) in moves.Where(m => m.Value.Count > 0))
        {
            var refused = deposit
                ? SaveBag.Deposit(sav, quantities, info.ItemName, gameName, place)
                : SaveBag.Withdraw(sav, quantities, info.ItemName, place);
            if (refused is not null)
                return refused;
        }
        return null;
    }

    private List<ItemStack> Stacks(IReadOnlyDictionary<int, int> items) => Ordered(items).Select(i => Stack(i.Key, i.Value)).ToList();

    private ItemStack Stack(int item, int count) =>
        new(item, SaveBag.CategoryOf(item) ?? ItemCategory.Balls, info.ShortItemName(item), PokemonInfo.ItemSpriteUrl(item), count);

    /// <summary>
    /// Objets ordinaires d'abord, puis Pokéballs, médicaments et baies, chacun dans l'ordre des numéros d'objets, puis CT et DT
    /// dans l'ordre alphabétique des capacités (leur numéro change d'un jeu à l'autre).
    /// </summary>
    private IEnumerable<KeyValuePair<int, int>> Ordered(IReadOnlyDictionary<int, int> items) =>
        items.OrderBy(i => SaveBag.CategoryOf(i.Key))
            .ThenBy(i => SaveBag.MoveOf(i.Key) is { } move ? info.MoveName(move) : "", StringComparer.Create(French, ignoreCase: true))
            .ThenBy(i => i.Key);

    // ---------- Transfert direct entre deux sauvegardes ----------

    /// <summary>
    /// Fait passer des objets d'une sauvegarde stockée à une autre, dans les deux sens si besoin (<paramref name="moves"/>), en
    /// une seule opération : rien n'est écrit si l'une des deux refuse. Dans chaque sauvegarde, les retraits passent avant les
    /// dépôts (un objet envoyé libère sa place). Les règles sont celles d'un retrait et d'un dépôt (<see cref="SaveBag"/>) ;
    /// l'inventaire interne n'est pas touché. Les deux parties sont marquées « modifiées sur le serveur », avec une ligne de
    /// journal pour chacune.
    /// </summary>
    public async Task<ItemTransferResult> TransferBetweenSavesAsync(string ownerId, int firstSaveId, int secondSaveId,
        IReadOnlyList<SaveItemMove> moves)
    {
        if (MovesProblem(firstSaveId, secondSaveId, moves) is { } problem)
            return new(false, problem);
        var kept = moves.Where(m => m.Count > 0).ToList();

        await using var db = await dbFactory.CreateDbContextAsync();
        var saves = await db.StoredSaves.Where(s => s.OwnerId == ownerId && (s.Id == firstSaveId || s.Id == secondSaveId)).ToListAsync();
        if (saves.Count != 2)
            return new(false, "Une des deux sauvegardes n'existe plus.");
        if (ReadSides(saves, firstSaveId, out var sides) is { } unreadable)
            return new(false, unreadable);
        var (first, second) = (sides[0], sides[1]);
        foreach (var move in kept)
        {
            var (from, to) = move.FromSaveId == firstSaveId ? (first, second) : (second, first);
            Add(from.Sent, move.From, move.ItemId, move.Count);
            Add(to.Received, move.To, move.ItemId, move.Count);
        }
        if (ChangeBags(sides, out var changes) is { } refused)
            return new(false, refused);

        var error = await SaveServerChangeAsync(db, ownerId, changes, now => RecordTransferAsync(db, ownerId, first, second, now));
        if (error is not null)
            return new(false, error);

        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Utilisateur {User} : objets transférés entre les sauvegardes {First} et {Second} ({Details}).",
                ownerId, firstSaveId, secondSaveId, TransferDetails(first, second));
        return new(true, $"Transfert fait entre « {first.Label} » et « {second.Label} ». Télécharge les deux sauvegardes depuis " +
                         "« Mes sauvegardes » et remets-les dans tes jeux pour y avoir ces objets.");
    }

    /// <summary>Pourquoi ces mouvements ne peuvent pas être faits entre ces deux sauvegardes (null : ils peuvent l'être).</summary>
    private static string? MovesProblem(int firstSaveId, int secondSaveId, IReadOnlyList<SaveItemMove> moves)
    {
        if (firstSaveId == secondSaveId)
            return "Choisis deux sauvegardes différentes.";
        if (moves.Any(m => m.Count < 0))
            return "Les quantités ne peuvent pas être négatives.";
        if (moves.Any(m => m.FromSaveId != firstSaveId && m.FromSaveId != secondSaveId))
            return "Un objet vient d'une autre sauvegarde que les deux choisies.";
        return moves.Any(m => m.Count > 0) ? null : "Glisse au moins un objet d'une sauvegarde à l'autre.";
    }

    /// <summary>Les deux sauvegardes lues, la première choisie en tête ; un message si l'une est illisible.</summary>
    private static string? ReadSides(List<StoredSave> saves, int firstSaveId, out List<TransferSide> sides)
    {
        sides = [];
        foreach (var save in saves.OrderBy(s => s.Id == firstSaveId ? 0 : 1))
        {
            if (!StoredSaveService.TryRead(save.Data, save.FileName, out var sav))
                return $"Impossible de lire « {save.GameName} — {save.TrainerName} ».";
            sides.Add(new TransferSide(save, sav));
        }
        return null;
    }

    /// <summary>
    /// Retraits des deux côtés, puis dépôts ; chaque fichier est relu pour vérifier que le jeu a bien pris les quantités.
    /// Un message (rien n'est écrit) si une sauvegarde refuse.
    /// </summary>
    private string? ChangeBags(List<TransferSide> sides, out List<ServerChange> changes)
    {
        changes = [];
        foreach (var side in sides)
        {
            if (side.Sent.Keys.Concat(side.Received.Keys).Contains(BagPlace.Pc) && !SaveBag.HasPc(side.Sav))
                return $"« {side.Label} » n'a pas de PC d'objets.";
            if (ChangeBag(side.Sav, side.Sent, deposit: false, side.Save.GameName) is { } refused)
                return $"« {side.Label} » : {refused}";
        }
        foreach (var side in sides)
        {
            if (ChangeBag(side.Sav, side.Received, deposit: true, side.Save.GameName) is { } refused)
                return $"« {side.Label} » : {refused}";
        }
        foreach (var side in sides)
        {
            if (Reread(side.Save, side.Sav) is not { } written)
                return $"La modification du sac n'est pas prise en charge pour ce jeu ({side.Save.GameName}).";
            changes.Add(new ServerChange(side.Save, written.Data, written.Check, "transfert-objets", m => m.ItemsChanged = true));
        }
        return null;
    }

    /// <summary>Une ligne de journal pour chacune des deux sauvegardes d'un transfert direct (argent inchangé).</summary>
    private Task<string?> RecordTransferAsync(ApplicationDbContext db, string ownerId, TransferSide first, TransferSide second,
        DateTime now)
    {
        foreach (var (side, other) in new[] { (first, second), (second, first) })
            AddOperation(db, ownerId, now, side.Save,
                new WalletEntry(WalletOperationKind.TransferItemsBetweenSaves, 0, side.Sav.Money, TransferDetails(side, other)));
        return Task.FromResult<string?>(null);
    }

    /// <summary>Une des deux sauvegardes d'un transfert direct : ce qu'elle envoie et ce qu'elle reçoit, à chaque endroit.</summary>
    private sealed record TransferSide(StoredSave Save, PKHeX.Core.SaveFile Sav)
    {
        /// <summary>
        /// Sans caractère de contrôle : le nom du dresseur vient du fichier du joueur, et ce libellé va dans le journal du
        /// serveur, où il effacerait ou imiterait des lignes.
        /// </summary>
        public string Label { get; } = string.Concat($"{Save.GameName} — {Save.TrainerName}".Where(c => !char.IsControl(c)));
        public Dictionary<BagPlace, Dictionary<int, int>> Sent { get; } = [];
        public Dictionary<BagPlace, Dictionary<int, int>> Received { get; } = [];
    }

    private static void Add(Dictionary<BagPlace, Dictionary<int, int>> moves, BagPlace place, int item, int count)
    {
        if (!moves.TryGetValue(place, out var quantities))
        {
            quantities = [];
            moves[place] = quantities;
        }
        quantities[item] = quantities.GetValueOrDefault(item) + count;
    }

    /// <summary>
    /// Fichier de la sauvegarde modifiée en mémoire, relu pour vérifier que le jeu a bien pris les quantités du sac et du PC
    /// (le fichier relu à côté) ; null si ce n'est pas le cas.
    /// </summary>
    private static (byte[] Data, PKHeX.Core.SaveFile Check)? Reread(StoredSave save, PKHeX.Core.SaveFile sav)
    {
        var expectedBag = SaveBag.ReadItems(sav, BagPlace.Bag);
        var expectedPc = SaveBag.ReadItems(sav, BagPlace.Pc);
        var data = sav.Write().ToArray();
        if (!StoredSaveService.TryRead(data, save.FileName, out var check)
            || !SameCounts(SaveBag.ReadItems(check, BagPlace.Bag), expectedBag) || !SameCounts(SaveBag.ReadItems(check, BagPlace.Pc), expectedPc))
            return null;
        return (data, check);
    }

    /// <summary>
    /// Ligne de journal d'une sauvegarde : « Envoyé à Noire 2 — Ghal : 5 × Potion · Reçu : 1 × CT/DT Séisme » ; l'endroit est
    /// précisé pour une sauvegarde qui a un PC (« 3 × Potion (PC) »).
    /// </summary>
    private string TransferDetails(TransferSide side, TransferSide other)
    {
        var hasPc = SaveBag.HasPc(side.Sav);
        var parts = new List<string>();
        if (side.Sent.Values.Any(q => q.Count > 0))
            parts.Add($"Envoyé à {other.Label} : {DescribePlaced(side.Sent, hasPc)}");
        if (side.Received.Values.Any(q => q.Count > 0))
            parts.Add($"Reçu{(parts.Count == 0 ? $" de {other.Label}" : "")} : {DescribePlaced(side.Received, hasPc)}");
        return string.Join(" · ", parts);
    }

    /// <summary>« 5 × Potion, 2 × Pierre Lune » ; avec l'endroit si la sauvegarde a un PC (« 5 × Potion (sac), 1 × Pierre Lune (PC) »).</summary>
    /// <summary>« (PC) » ou « (sac) » derrière un objet, seulement si la sauvegarde a un PC.</summary>
    private static string PlaceSuffix(bool hasPc, BagPlace place)
    {
        if (!hasPc)
            return "";
        return place == BagPlace.Pc ? " (PC)" : " (sac)";
    }

    private string DescribePlaced(Dictionary<BagPlace, Dictionary<int, int>> moves, bool hasPc) =>
        string.Join(", ", moves.OrderBy(m => m.Key).SelectMany(m => Ordered(m.Value)
            .Select(q => $"{q.Value} × {info.ItemName(q.Key)}{PlaceSuffix(hasPc, m.Key)}")));

    private static bool SameCounts(Dictionary<int, int> actual, Dictionary<int, int> expected) =>
        actual.Count == expected.Count && expected.All(e => actual.GetValueOrDefault(e.Key) == e.Value);

    // ---------- Modification d'une sauvegarde stockée ----------

    /// <summary>
    /// Changement d'une sauvegarde stockée par le site : <paramref name="NewData"/> (déjà vérifié), ce fichier relu
    /// (<paramref name="Written"/> : argent et PCo recopiés en colonnes), le nom de ses copies de sécurité (« paiement » :
    /// paiement-avant, paiement-apres), et la nature du changement ajoutée à la trace « modifiée sur le serveur »
    /// (<paramref name="Describe"/>).
    /// </summary>
    private sealed record ServerChange(StoredSave Save, byte[] NewData, PKHeX.Core.SaveFile Written, string Backup, Action<SaveModification> Describe);

    /// <summary>
    /// Enregistre le fichier de chaque changement comme nouvelle version de sa sauvegarde stockée (deux pour un transfert entre
    /// sauvegardes), pose ou complète la trace « modifiée sur le serveur » de chacune, puis applique le changement au compte
    /// (<paramref name="applyToAccount"/> : achat, journal), le tout dans une seule transaction. Copies de
    /// sécurité avant et après. Renvoie un message d'erreur (rien n'est enregistré), ou null si c'est fait.
    /// </summary>
    private async Task<string?> SaveServerChangeAsync(ApplicationDbContext db, string ownerId, IReadOnlyList<ServerChange> changes,
        Func<DateTime, Task<string?>> applyToAccount)
    {
        foreach (var change in changes)
            await storedSaves.WriteBackupAsync(ownerId, change.Save, $"{change.Backup}-avant");

        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync();

        foreach (var (save, newData, written, _, describe) in changes)
        {
            save.Data = newData;
            SaveMoney.Fill(save, written);
            save.DownloadedSinceModification = false; // la version que le joueur a pu télécharger n'est plus la bonne
            save.Version++;

            // Trace rattachée à la partie (et non à la sauvegarde stockée) : elle survit à une suppression.
            var modification = await db.SaveModifications.FindAsync(save.IdentityKey);
            if (modification is null)
            {
                modification = new SaveModification { IdentityKey = save.IdentityKey };
                db.SaveModifications.Add(modification);
            }
            modification.PlayTimeSeconds = save.PlayTimeSeconds; // une modification du serveur ne change pas le temps de jeu
            modification.MoneyAfter = written.Money;
            modification.DataHash = SaveModification.Hash(newData);
            modification.ModifiedAt = now;
            describe(modification);
        }
        try
        {
            await db.SaveChangesAsync(); // jeton de concurrence : échoue si un fichier a changé depuis sa lecture
        }
        catch (DbUpdateConcurrencyException)
        {
            return StoredSaveService.ConflictResult().Message;
        }

        if (await applyToAccount(now) is { } error)
            return error; // transaction annulée : les sauvegardes restent telles quelles
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        foreach (var change in changes)
            await storedSaves.WriteBackupAsync(ownerId, change.Save, $"{change.Backup}-apres");
        return null;
    }

    /// <summary>Ligne du journal : opération, argent entré ou sorti de la sauvegarde, son argent après, détails.</summary>
    private sealed record WalletEntry(WalletOperationKind Kind, long Amount, long BalanceAfter, string Details = "");

    private static void AddOperation(ApplicationDbContext db, string ownerId, DateTime at, StoredSave save, WalletEntry entry) =>
        db.WalletOperations.Add(new WalletOperation
        {
            OwnerId = ownerId,
            At = at,
            Kind = entry.Kind,
            Amount = entry.Amount,
            BalanceAfter = entry.BalanceAfter,
            StoredSaveId = save.Id,
            SaveLabel = WalletOperation.SaveLabelOf(save),
            Details = entry.Details,
        });
}
