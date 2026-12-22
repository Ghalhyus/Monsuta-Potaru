using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Inventaire : argent et PCo des sauvegardes (totaux, paiement d'un achat par une sauvegarde, crédit du mode debug, journal,
/// encadrement de la mise à jour), objets (transfert entre deux sauvegardes, autre onglet au milieu d'une opération) et sac
/// des jeux (<see cref="SaveBag"/>).
/// </summary>
public sealed class InventoryServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;
    private readonly InventoryService _inventory;

    public InventoryServiceTests()
    {
        _saves = _db.StoredSaves();
        _inventory = _db.Inventory();
    }

    private const int MasterBall = 1, HyperBall = 2, SuperBall = 3, PokeBall = 4, BeastBall = 851; // Ultra Ball des Ultra-Chimères : 7e génération
    private const int Potion = 17, SuperPotion = 26, RareCandy = 50, HealthFeather = 565; // Super Bonbon ; Plume Santé : 5e génération

    private static byte[] Save(uint money = 100_000, int hours = 10, string ot = "Ludo", int battlePoints = 0, params (int Item, int Count)[] items)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = 12345, SID16 = 54321, PlayedHours = hours, Money = money };
        sav.BattleSubway.BP = battlePoints;
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(25, 5, ot), 0, 0);
        if (items.Length > 0)
            SaveSessionTests.GiveItems(sav, items);
        return sav.Write().ToArray();
    }

    private async Task<int> Store(string owner = "sacha", uint money = 100_000, string ot = "Ludo", int battlePoints = 0,
        params (int Item, int Count)[] items)
    {
        Assert.True((await _saves.AddAsync(owner, $"{ot}.sav", Save(money, ot: ot, battlePoints: battlePoints, items: items))).Ok);
        return (await _saves.ListAsync(owner)).Single(s => s.TrainerName == ot).Id;
    }

    private async Task<Dictionary<int, int>> StoredItems(int saveId)
    {
        using var db = _db.NewContext();
        var save = await db.StoredSaves.SingleAsync(s => s.Id == saveId);
        Assert.True(SaveUtil.TryGetSaveFile(save.Data, out var sav));
        return SaveBag.ReadItems(sav!);
    }

    private async Task<uint> StoredMoney(int saveId)
    {
        using var db = _db.NewContext();
        var save = await db.StoredSaves.SingleAsync(s => s.Id == saveId);
        Assert.True(SaveUtil.TryGetSaveFile(save.Data, out var sav));
        return sav!.Money;
    }

    /// <summary>Envoie ces objets du sac de <paramref name="from"/> à celui de <paramref name="to"/> (transfert direct).</summary>
    private Task<ItemTransferResult> Send(int from, int to, Dictionary<int, int> items, string owner = "sacha") =>
        _inventory.TransferBetweenSavesAsync(owner, from, to, [.. items.Select(i => new SaveItemMove(from, BagPlace.Bag, BagPlace.Bag, i.Key, i.Value))]);

    /// <summary>Un achat de <paramref name="price"/> payé par la sauvegarde (un parc, pour le journal), qui réussit ou non.</summary>
    private Task<Payment> Pay(int saveId, long price, string owner = "sacha", string? refusal = null) =>
        _inventory.PayAsync(owner, saveId, price, WalletOperationKind.BuyPark, _ => Task.FromResult(new Purchase(refusal, "Nouveau parc : Plage")));

    private static string Receipt(string label, long left) =>
        $"Payé par « {label} », il lui reste {InventoryService.FormatMoney(left)}. Télécharge-la depuis « Mes sauvegardes » " +
        "et remets-la dans ton jeu : il a toujours cet argent.";

    // ---------- Argent et PCo ----------

    [Fact]
    public async Task Pay_TakesTheMoneyFromTheChosenSave()
    {
        var id = await Store();
        var totals = await _inventory.MoneyAsync("sacha");
        var save = Assert.Single(totals.Saves);
        Assert.Equal((100_000L, "Ludo.sav", "Jeu de génération 5 — Ludo · Ludo.sav"), (totals.Money, save.FileName, save.LabelAndFile));

        Assert.Equal(new Payment(null, Receipt("Jeu de génération 5 — Ludo", 70_000)), await Pay(id, 30_000));

        Assert.Equal(70_000u, await StoredMoney(id));
        Assert.Equal(70_000, await _inventory.TotalMoneyAsync("sacha")); // colonne recopiée du fichier
        Assert.Equal(0, await _inventory.TotalMoneyAsync("ondine"));

        var op = Assert.Single(await _inventory.ListOperationsAsync("sacha"));
        Assert.Equal((WalletOperationKind.BuyPark, -30_000L, 70_000L, "Nouveau parc : Plage"), (op.Kind, op.Amount, op.BalanceAfter, op.Details));
        Assert.Equal(("Jeu de génération 5 — Ludo", "Ludo.sav"), (op.SaveName, op.SaveFileName));

        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.True(info.ModifiedOnServer);
        Assert.True(info.MustDownloadBeforeUpdate);
        Assert.Equal(30_000, info.WithdrawnOnServer);
        Assert.Single(Directory.GetFiles(_db.BackupRoot, "*paiement-avant*", SearchOption.AllDirectories));
        Assert.Single(Directory.GetFiles(_db.BackupRoot, "*paiement-apres*", SearchOption.AllDirectories));

        // Supprimer sans télécharger perdrait le paiement (absent du jeu) : refusé tant que la version modifiée n'est pas rendue.
        var refused = await _saves.DeleteWithoutDownloadAsync("sacha", id);
        Assert.Equal(StoreStatus.ModifiedOnServer, refused.Status);
        Assert.StartsWith($"Un retrait de {InventoryService.FormatMoney(30_000)} a modifié cette sauvegarde sur le serveur", refused.Message);
        Assert.NotNull(await _saves.DownloadAsync("sacha", id));
        Assert.True((await _saves.DeleteWithoutDownloadAsync("sacha", id)).Ok);
    }

    [Fact]
    public async Task ATransfer_IsLogged_WithoutTheControlCharactersOfTheTrainerNames()
    {
        var first = await Store(money: 1_000, items: (Potion, 3));
        var second = await Store(money: 1_000, ot: "Pierre");
        await using (var db = _db.NewContext()) // nom écrit dans la sauvegarde par un outil : efface l'écran d'un terminal
            await db.StoredSaves.Where(s => s.Id == second).ExecuteUpdateAsync(s => s.SetProperty(x => x.TrainerName, "\u001b[2JFaux\rnom"));
        var logger = new RecordingLogger<InventoryService>();
        var inventory = new InventoryService(_db.Factory, _saves, new PokemonInfo(), new SaveSummaryCache(), logger);

        Assert.True((await inventory.TransferBetweenSavesAsync("sacha", first, second, [new(first, BagPlace.Bag, BagPlace.Bag, Potion, 1)])).Ok);

        var line = Assert.Single(logger.Lines, l => l.Contains("Envoyé à"));
        Assert.Contains("[2JFauxnom", line);
        Assert.DoesNotContain(line, char.IsControl);
    }

    [Fact]
    public async Task Totals_AddUpTheMoneyAndBattlePoints_OfThePlayersOwnSaves()
    {
        var first = await Store(money: 50_000, battlePoints: 120);
        var second = await Store(money: 80_000, ot: "Pierre", battlePoints: 30);
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", RedFile(bag: [], pc: []))).Ok); // pas de PCo en 1re génération
        await Store(owner: "ondine", money: 999_999, ot: "Ondine", battlePoints: 500);

        var totals = await _inventory.MoneyAsync("sacha");
        var redMoney = totals.Saves.Single(s => s.FileName == "rouge.sav").Money;
        Assert.Equal(130_000 + redMoney, totals.Money);
        Assert.Equal(150, totals.BattlePoints);
        Assert.Equal([first, second], totals.Saves.Where(s => s.BattlePoints is not null).Select(s => s.SaveId)); // ordre d'arrivée
        Assert.Null(totals.Saves.Single(s => s.FileName == "rouge.sav").BattlePoints);
        Assert.Equal(totals.Money, await _inventory.TotalMoneyAsync("sacha"));

        // Après deux paiements, les colonnes suivent les fichiers.
        Assert.True((await Pay(first, 10_000)).Ok);
        Assert.True((await Pay(second, 80_000)).Ok);
        Assert.Equal([40_000L, 0L], (await _inventory.MoneyAsync("sacha")).Saves.Where(s => s.BattlePoints is not null).Select(s => s.Money));
        Assert.Equal([0L, 40_000L], (await _inventory.ListOperationsAsync("sacha")).Select(o => o.BalanceAfter)); // plus récent d'abord
    }

    [Fact]
    public async Task Pay_RefusesMoreThanTheSaveHolds_AndAPurchaseRefused_CancelsThePayment()
    {
        var id = await Store();
        var bought = false;
        var tooMuch = await _inventory.PayAsync("sacha", id, 100_001, WalletOperationKind.BuyPark, _ =>
        {
            bought = true;
            return Task.FromResult(new Purchase(null));
        });
        Assert.Equal(new Payment($"Il te faut {InventoryService.FormatMoney(100_001)}, « Jeu de génération 5 — Ludo » ne contient que " +
                                 $"{InventoryService.FormatMoney(100_000)} : il manque {InventoryService.FormatMoney(1)}."), tooMuch);
        Assert.False(bought);

        Assert.Equal(new Payment("Tu as déjà un parc « Plage »."), await Pay(id, 1_000, refusal: "Tu as déjà un parc « Plage »."));

        Assert.Equal(100_000u, await StoredMoney(id));
        Assert.Equal(100_000, await _inventory.TotalMoneyAsync("sacha"));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
        Assert.False(Assert.Single(await _saves.ListAsync("sacha")).ModifiedOnServer);
        Assert.Equal(new Payment(null, Receipt("Jeu de génération 5 — Ludo", 0)), await Pay(id, 100_000)); // tout payer est permis
    }

    [Fact]
    public async Task Pay_RefusesSomeoneElsesSave()
    {
        var id = await Store(owner: "ondine");
        Assert.Equal(new Payment("Cette sauvegarde n'existe plus."), await Pay(id, 1_000));
        Assert.Equal(100_000u, await StoredMoney(id));
        Assert.Empty(await _inventory.ListOperationsAsync("ondine"));
    }

    [Fact]
    public async Task Sources_ListOnlyThePlayersOwnSaves()
    {
        var mine = await Store(items: [(PokeBall, 3)]);
        await Store(owner: "ondine", ot: "Ondine", items: [(PokeBall, 5)]);

        Assert.Equal(mine, Assert.Single((await _inventory.MoneyAsync("sacha")).Saves).SaveId);
        Assert.Equal(mine, Assert.Single(await _inventory.ListItemSourcesAsync("sacha")).SaveId);
    }

    [Fact]
    public async Task Credit_AddsMoney_UpToTheMaximumOfTheGame()
    {
        var id = await Store(money: 9_990_000);

        Assert.Equal(new Payment(null, $"{InventoryService.FormatMoney(9_999)} ajoutés à « Jeu de génération 5 — Ludo » : {InventoryService.FormatMoney(9_999_999)}."),
            await _inventory.CreditAsync("sacha", id, 100_000, "Mode debug"));
        Assert.Equal(9_999_999u, await StoredMoney(id));
        var op = Assert.Single(await _inventory.ListOperationsAsync("sacha"));
        Assert.Equal((WalletOperationKind.DebugCredit, 9_999L, 9_999_999L, "Mode debug"), (op.Kind, op.Amount, op.BalanceAfter, op.Details));
        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.True(info.MustDownloadBeforeUpdate);
        Assert.Equal("une modification", info.ServerChanges);

        Assert.Equal(new Payment($"« Jeu de génération 5 — Ludo » a déjà le maximum de son jeu ({InventoryService.FormatMoney(9_999_999)})."),
            await _inventory.CreditAsync("sacha", id, 100_000, "Mode debug"));
        Assert.Equal(new Payment("Cette sauvegarde n'existe plus."), await _inventory.CreditAsync("ondine", id, 10_000, "Mode debug"));
        Assert.Single(await _inventory.ListOperationsAsync("sacha"));
    }

    [Fact]
    public async Task AfterAPayment_UpdateNeedsADownload_ThenMorePlayTime()
    {
        var id = await Store();
        await Pay(id, 40_000);

        // 1. Pas encore téléchargée : bloqué, même avec une partie plus avancée.
        var blocked = await _saves.UpdateAsync("sacha", id, "b2.sav", Save(money: 100_000, hours: 12));
        Assert.Equal(StoreStatus.ModifiedOnServer, blocked.Status);
        Assert.Contains("télécharge", blocked.Message);

        // 2. Téléchargée : on récupère bien la version modifiée.
        var file = await _saves.DownloadAsync("sacha", id);
        Assert.True(SaveUtil.TryGetSaveFile(file!.Value.Data, out var downloaded));
        Assert.Equal(60_000u, downloaded!.Money);
        Assert.False(Assert.Single(await _saves.ListAsync("sacha")).MustDownloadBeforeUpdate);

        // 3. L'ancienne sauvegarde du jeu (même temps de jeu, ou moins) est refusée, sans possibilité de forcer.
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.UpdateAsync("sacha", id, "b2.sav", Save(money: 100_000, hours: 10))).Status);
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.UpdateAsync("sacha", id, "b2.sav", Save(money: 100_000, hours: 3), acceptOlder: true)).Status);
        Assert.Equal(60_000u, await StoredMoney(id));

        // 4. Une partie plus avancée passe, et tout redevient normal (l'argent du fichier envoyé compte).
        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", Save(money: 65_000, hours: 11, battlePoints: 7))).Ok);
        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.False(info.ModifiedOnServer);
        Assert.Equal(0, info.WithdrawnOnServer);
        Assert.Equal(65_000u, await StoredMoney(id));
        Assert.Equal((65_000L, 7L), ((await _inventory.MoneyAsync("sacha")).Money, (await _inventory.MoneyAsync("sacha")).BattlePoints));
    }

    [Fact]
    public async Task DeletingThenReAddingTheOriginal_IsRefused()
    {
        var original = Save(money: 100_000, hours: 10);
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", original)).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        await Pay(id, 40_000);
        var returned = (await _saves.DeleteAsync("sacha", id))!.Value.Data; // version modifiée, rendue au joueur

        // L'original (même temps de jeu, argent intact) est refusé, pour ce compte comme pour un autre ; une copie plus ancienne aussi.
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.AddAsync("sacha", "b2.sav", original)).Status);
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.AddAsync("ondine", "b2.sav", original)).Status);
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.AddAsync("sacha", "b2.sav", Save(money: 100_000, hours: 8))).Status);
        Assert.Empty(await _saves.ListAsync("sacha"));

        // La version rendue est acceptée... mais la trace reste : l'original ne passe toujours pas en mise à jour.
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", returned)).Ok);
        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.True(info.ModifiedOnServer);
        Assert.False(info.MustDownloadBeforeUpdate); // il a déjà ce fichier
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.UpdateAsync("sacha", info.Id, "b2.sav", original)).Status);
        Assert.Equal(60_000u, await StoredMoney(info.Id));

        // Une partie plus avancée lève la trace.
        Assert.True((await _saves.UpdateAsync("sacha", info.Id, "b2.sav", Save(money: 60_500, hours: 11))).Ok);
        Assert.False(Assert.Single(await _saves.ListAsync("sacha")).ModifiedOnServer);
        using var db = _db.NewContext();
        Assert.Empty(db.SaveModifications);
    }

    [Fact]
    public async Task ANewPayment_AfterDownload_BlocksTheUpdateAgain()
    {
        var id = await Store();
        await Pay(id, 10_000);
        await _saves.DownloadAsync("sacha", id);
        await Pay(id, 10_000);

        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.True(info.MustDownloadBeforeUpdate); // la version téléchargée n'est plus la bonne
        Assert.Equal(20_000, info.WithdrawnOnServer);
    }

    [Fact]
    public async Task DeletingTheSave_KeepsTheJournal()
    {
        var id = await Store();
        await Pay(id, 25_000);
        Assert.NotNull(await _saves.DeleteAsync("sacha", id));

        Assert.Equal(0, await _inventory.TotalMoneyAsync("sacha"));
        var op = Assert.Single(await _inventory.ListOperationsAsync("sacha"));
        Assert.Equal(("Jeu de génération 5 — Ludo", "Ludo.sav"), (op.SaveName, op.SaveFileName)); // le fichier reste aussi
        using var db = _db.NewContext();
        Assert.Null((await db.WalletOperations.SingleAsync()).StoredSaveId);
    }

    [Fact]
    public async Task ConcurrentChange_IsDetected()
    {
        var id = await Store();
        // Simule un autre onglet : la sauvegarde change entre la lecture et l'écriture.
        using (var db = _db.NewContext())
        {
            var save = await db.StoredSaves.SingleAsync();
            await Pay(id, 1_000); // « l'autre onglet » passe en premier
            save.FileName = "autre.sav";
            save.Version++;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
        }
        Assert.Equal(99_000u, await StoredMoney(id));
    }

    [Fact]
    public async Task Pay_FromASaveChangedInAnotherTabMeanwhile_IsRefused_AndChangesNothing()
    {
        var id = await Store();
        var bought = false;

        var result = await _db.Inventory(new BumpSaveVersionBeforeWrite()).PayAsync("sacha", id, 1_000, WalletOperationKind.BuyPark, _ =>
        {
            bought = true;
            return Task.FromResult(new Purchase(null));
        });

        Assert.Equal(new Payment(StoredSaveService.ConflictResult().Message), result);
        Assert.False(bought);
        Assert.Equal(100_000u, await StoredMoney(id));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
    }

    /// <summary>
    /// Change la version des sauvegardes juste avant leur écriture (« un autre onglet l'a modifiée »), une seule fois. Servi
    /// aussi aux échanges (<c>TradeServiceTests</c>).
    /// </summary>
    internal sealed class BumpSaveVersionBeforeWrite : SaveChangesInterceptor
    {
        private bool _done;

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            var context = eventData.Context!;
            if (!_done && context.ChangeTracker.Entries<StoredSave>().Any(e => e.State == EntityState.Modified))
            {
                _done = true;
                await context.Database.ExecuteSqlRawAsync("UPDATE \"StoredSaves\" SET \"Version\" = \"Version\" + 1", cancellationToken);
            }
            return result;
        }
    }

    // ---------- Pokéballs (et objets en général) ----------

    [Fact]
    public async Task ItemSource_ReadsTheBagOfTheSave()
    {
        await Store(items: [(PokeBall, 20), (HyperBall, 5)]);
        var source = Assert.Single(await _inventory.ListItemSourcesAsync("sacha"));
        Assert.Null(source.Unsupported);
        Assert.Equal((25, 999), (source.Total(ItemCategory.Balls), source.Capacity[PokeBall]));
        Assert.False(source.Capacity.ContainsKey(BeastBall));
        Assert.Equal(["Hyper Ball", "Poké Ball"], source.Items.Select(b => b.Name));
        Assert.Equal("Jeu de génération 5 — Ludo · Ludo.sav", source.LabelAndFile);
    }

    /// <summary>La copie de sécurité d'une sauvegarde de Sacha (une seule par suffixe dans le test), relue.</summary>
    private SaveFile Backup(string suffix)
    {
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha"), $"*_stockee-{suffix}.*"));
        Assert.True(SaveUtil.TryGetSaveFile(File.ReadAllBytes(file), out var sav, file));
        return sav!;
    }

    [Fact]
    public async Task SuperBalls_GoFromPlatinumToBlack2()
    {
        // Une Super Ball est le même objet d'un jeu à l'autre.
        var platine = await StorePlatinum();
        var b2 = await Store(items: [(PokeBall, 3)]);

        var result = await Send(platine, b2, new() { [SuperBall] = 15, [PokeBall] = 4 });
        Assert.True(result.Ok, result.Message);

        Assert.Equal(new Dictionary<int, int> { [SuperBall] = 15, [PokeBall] = 7 }, await StoredItems(b2));
        Assert.True((await _saves.ListAsync("sacha")).Single(s => s.Id == b2).MustDownloadBeforeUpdate); // pour avoir ses Balls

        // Copies de sécurité du transfert : Noir 2 avant (3 Poké Ball) et après.
        SaveFile Black2(string suffix) => Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha"), $"*_stockee-{suffix}.*")
            .Select(f => SaveUtil.TryGetSaveFile(File.ReadAllBytes(f), out var sav, f) ? sav! : throw new InvalidDataException(f))
            .Single(s => s.Generation == 5);
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 3 }, SaveBag.ReadItems(Black2("transfert-objets-avant")));
        Assert.Equal(new Dictionary<int, int> { [SuperBall] = 15, [PokeBall] = 7 }, SaveBag.ReadItems(Black2("transfert-objets-apres")));
    }

    [Fact]
    public async Task Balls_RefusesWhatTheGameCannotTake()
    {
        var source = await Store(items: [(PokeBall, 50)], ot: "Pierre");
        var b2 = await Store(items: [(PokeBall, 990)]);

        Assert.Contains("n'existe pas", SaveBag.Deposit(new SAV5B2W2(), new Dictionary<int, int> { [BeastBall] = 1 }, i => $"{i}", "Noir 2"));
        Assert.Equal(new ItemTransferResult(false, "« Jeu de génération 5 — Ludo » : Poké Ball : le sac en contient déjà 990 et en accepte 999 au plus (9 de plus)."),
            await Send(source, b2, new() { [PokeBall] = 10 }));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 990 }, await StoredItems(b2));
        Assert.False((await _saves.ListAsync("sacha")).Single(s => s.Id == b2).ModifiedOnServer);

        Assert.True((await Send(source, b2, new() { [PokeBall] = 9 })).Ok); // 999 tout juste
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 999 }, await StoredItems(b2));
    }

    [Fact]
    public async Task AfterABallTransfer_TheOriginalFileIsRefused_EvenWithTheSameMoney()
    {
        // L'ancienne règle (temps de jeu égal et pas plus d'argent) aurait laissé passer l'original : seule l'empreinte le distingue.
        var original = Save(items: [(PokeBall, 20)]);
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", original)).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        var platine = await StorePlatinum();
        Assert.True((await Send(id, platine, new() { [PokeBall] = 20 })).Ok);

        var downloaded = (await _saves.DownloadAsync("sacha", id))!.Value.Data;
        var refused = await _saves.UpdateAsync("sacha", id, "b2.sav", original, acceptOlder: true);
        Assert.Equal(StoreStatus.ModifiedOnServer, refused.Status);
        Assert.Contains("transfert d'objets", refused.Message);
        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", downloaded)).Ok); // la version rendue passe

        // Supprimer puis renvoyer l'original ne marche pas non plus ; une partie plus avancée lève la trace.
        Assert.NotNull(await _saves.DeleteAsync("sacha", id));
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.AddAsync("sacha", "b2.sav", original)).Status);
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save(hours: 11))).Ok);
        Assert.False((await _saves.ListAsync("sacha")).Single(s => s.FileName == "b2.sav").ModifiedOnServer);
    }

    [Fact]
    public async Task MoneyAndBalls_AreBothDescribed()
    {
        var id = await Store(items: [(PokeBall, 5)]);
        var other = await Store(ot: "Pierre");
        await Pay(id, 1_000);
        await Send(id, other, new() { [PokeBall] = 5 });

        var info = (await _saves.ListAsync("sacha")).Single(s => s.Id == id);
        Assert.Equal("un retrait de 1 000 ₽ et un transfert d'objets", new string(info.ServerChanges.Select(c => char.IsWhiteSpace(c) ? ' ' : c).ToArray()));
        Assert.Empty(await StoredItems(id));
        Assert.Equal(99_000u, await StoredMoney(id));
    }

    [Fact]
    public void SaveBag_WithdrawLeavesNoGapInThePouch()
    {
        var sav = new SAV5B2W2();
        SaveSessionTests.GiveItems(sav, (MasterBall, 1), (HyperBall, 2), (SuperBall, 3));
        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [MasterBall] = 1 }, i => $"{i}"));

        var slots = sav.Inventory.Pouches.First(p => p.CanContain(HyperBall)).Items; // poche « Objets » en 5e génération
        Assert.Equal([HyperBall, SuperBall, 0], slots.Take(3).Select(s => s.Index));
    }

    [Fact]
    public void SaveBag_Withdraw_TakesFromEverySlotOfTheItem()
    {
        // 150 Potion dans Émeraude (13 en numérotation de la 3e génération) : 99 au plus par emplacement, donc deux piles.
        var sav = new SAV3E();
        var inventory = sav.Inventory;
        var items = inventory.GetPouch(InventoryType.Items).Items;
        (items[0].Index, items[0].Count, items[1].Index, items[1].Count) = (13, 99, 13, 51);
        inventory.CopyTo(sav);
        Assert.Equal(new Dictionary<int, int> { [Potion] = 150 }, SaveBag.ReadItems(sav));

        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [Potion] = 120 }, i => $"{i}"));
        Assert.Equal(new Dictionary<int, int> { [Potion] = 30 }, SaveBag.ReadItems(sav));
    }

    // ---------- Médicaments ----------

    [Fact]
    public async Task BallsAndMedicine_MoveTogetherInOneOperation()
    {
        var id = await Store(items: [(PokeBall, 10), (Potion, 5), (RareCandy, 2)]);
        var source = Assert.Single(await _inventory.ListItemSourcesAsync("sacha"));
        Assert.Equal((10, 7), (source.Total(ItemCategory.Balls), source.Total(ItemCategory.Medicine)));
        Assert.Equal([(PokeBall, ItemCategory.Balls), (Potion, ItemCategory.Medicine), (RareCandy, ItemCategory.Medicine)],
            source.Items.Select(i => (i.ItemId, i.Category))); // Pokéballs d'abord, puis médicaments
        var platine = await StorePlatinum();

        var result = await Send(id, platine, new() { [RareCandy] = 1, [Potion] = 5, [PokeBall] = 4 });
        Assert.True(result.Ok, result.Message);

        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 6, [RareCandy] = 1 }, await StoredItems(id));
        var op = (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "Ludo.sav");
        Assert.EndsWith(" : 4 × Poké Ball, 5 × Potion, 1 × Super Bonbon", op.Details);
        Assert.Equal("un transfert d'objets", (await _saves.ListAsync("sacha")).Single(s => s.Id == id).ServerChanges);
    }

    [Fact]
    public async Task Medicine_GoesFromPlatinumToBlack2_ButNotTheOtherWayForUnknownItems()
    {
        var platine = await StorePlatinum();
        var b2 = await Store(items: [(Potion, 1), (HealthFeather, 4)]);
        Assert.True((await Send(platine, b2, new() { [Potion] = 7, [SuperPotion] = 5 })).Ok);
        Assert.Equal(new Dictionary<int, int> { [Potion] = 8, [SuperPotion] = 5, [HealthFeather] = 4 }, await StoredItems(b2));

        // La Plume Santé n'existe qu'à partir de la 5e génération : Platine la refuse.
        var platineBefore = await StoredItems(platine);
        Assert.False((await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == platine).Capacity.ContainsKey(HealthFeather));
        var refused = await Send(b2, platine, new() { [HealthFeather] = 1, [Potion] = 1 });
        Assert.False(refused.Ok);
        Assert.Contains("n'existe pas", refused.Message);
        Assert.Equal(platineBefore, await StoredItems(platine)); // rien n'a bougé
        Assert.Equal(new Dictionary<int, int> { [Potion] = 8, [SuperPotion] = 5, [HealthFeather] = 4 }, await StoredItems(b2));
    }

    [Fact]
    public void SaveBag_RefusesMail_EvenInTheItemsPouch()
    {
        var sav = new SAV5B2W2();
        const int GrassMail = 137; // Lettre : rangée avec les objets en 5e génération, son message est enregistré à part
        SaveSessionTests.GiveItems(sav, (GrassMail, 1));
        Assert.Empty(SaveBag.ReadItems(sav));
        Assert.Null(SaveBag.CategoryOf(GrassMail));
        Assert.Equal("137 ne peut pas être transféré.", SaveBag.Withdraw(sav, new Dictionary<int, int> { [GrassMail] = 1 }, i => $"{i}"));
        Assert.Equal("137 ne peut pas être transféré.", SaveBag.Deposit(sav, new Dictionary<int, int> { [GrassMail] = 1 }, i => $"{i}", "Noir 2"));
    }

    [Fact]
    public void SaveBag_ConvertsItemNumbersForThirdGenerationGames()
    {
        // Émeraude numérote ses objets autrement : la Potion (17 à partir de la 4e génération) y porte le numéro 13.
        var sav = new SAV3E();
        Assert.Equal(99, SaveBag.Capacity(sav)[Potion]); // poche Objets de la 3e génération
        Assert.False(SaveBag.Capacity(sav).ContainsKey(HealthFeather));
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [Potion] = 5, [PokeBall] = 3 }, i => $"{i}", "Émeraude"));

        // Vérifié en mémoire : comme en 4e génération, PKHeX ne sait pas écrire une sauvegarde de 3e génération créée vide.
        Assert.Contains(sav.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == 13 && s.Count == 5);
        Assert.Equal(new Dictionary<int, int> { [Potion] = 5, [PokeBall] = 3 }, SaveBag.ReadItems(sav));

        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [Potion] = 5 }, i => $"{i}"));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 3 }, SaveBag.ReadItems(sav));
    }

    // ---------- CT et DT ----------

    private const ushort MegaPunch = 5, Cut = 15, Surf = 57, Earthquake = 89, Toxic = 92, RockSmash = 249, FocusPunch = 264, HoneClaws = 468;
    private static readonly int EarthquakeTM = SaveBag.MachineKey(Earthquake), ToxicTM = SaveBag.MachineKey(Toxic),
        FocusPunchTM = SaveBag.MachineKey(FocusPunch);
    private const int TM01 = 328, TM26 = 353, TM94 = 619, HM01 = 420, HM03 = 422;

    [Fact]
    public async Task Machines_AreStoredByMove_AndGoBackAsTheMachineOfTheTargetGame()
    {
        var platine = await StorePlatinum();
        var source = (await _inventory.ListItemSourcesAsync("sacha")).Single();
        Assert.Equal(7, source.Total(ItemCategory.Machines)); // les CS n'apparaissent pas
        Assert.Equal(("CT26", "CT01"), (source.MachineLabels[EarthquakeTM], source.MachineLabels[FocusPunchTM]));
        var order = source.Items.Select(i => i.ItemId).ToList();
        Assert.True(order.IndexOf(PokeBall) < order.IndexOf(FocusPunchTM)); // Pokéballs, puis CT dans l'ordre alphabétique des capacités
        Assert.True(order.IndexOf(FocusPunchTM) < order.IndexOf(EarthquakeTM) && order.IndexOf(EarthquakeTM) < order.IndexOf(ToxicTM));
        Assert.Equal(("Séisme", "images/objets/ct-ground.png"), source.Items.Single(i => i.ItemId == EarthquakeTM) is var e ? (e.Name, e.SpriteUrl) : default);
        Assert.All(source.Items.Where(i => i.ItemId is var id && (id == FocusPunchTM || id == ToxicTM)), i => Assert.Equal(ItemCategory.Machines, i.Category));

        // Noir 2 : Séisme y est aussi la CT26 ; Mitra-Poing n'y est apprise par aucune CT.
        var b2 = await Store(items: [(TM01, 1)]); // CT01 de Noir 2 : Aiguisage
        Assert.Equal(new Dictionary<int, int> { [SaveBag.MachineKey(HoneClaws)] = 1 }, await StoredItems(b2));
        Assert.True((await Send(platine, b2, new() { [EarthquakeTM] = 1 })).Ok);
        Assert.Equal(new Dictionary<int, int> { [SaveBag.MachineKey(HoneClaws)] = 1, [EarthquakeTM] = 1 }, await StoredItems(b2));
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 1 × CT/DT Séisme",
            (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "platine.sav").Details);

        var refused = await Send(platine, b2, new() { [FocusPunchTM] = 1 });
        Assert.False(refused.Ok);
        Assert.Contains("aucune CT ni DT", refused.Message);
        Assert.False((await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == b2).Capacity.ContainsKey(FocusPunchTM));
    }

    [Fact]
    public async Task ReusableMachines_AreLimitedToOnePerBag()
    {
        var platine = await StorePlatinum();
        Assert.Equal(79, (await _inventory.ListItemSourcesAsync("sacha")).Single().Capacity[ToxicTM]); // CT à usage unique en 4e génération : sous le seuil de 80

        var b2 = await Store();
        Assert.Equal(1, (await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == b2).Capacity[ToxicTM]); // réutilisable en 5e
        var refused = await Send(platine, b2, new() { [ToxicTM] = 2 });
        Assert.False(refused.Ok);
        Assert.Contains("1 au plus", refused.Message);
        Assert.True((await Send(platine, b2, new() { [ToxicTM] = 1 })).Ok);
        Assert.Equal(new ItemTransferResult(false, "« Jeu de génération 5 — Ludo » : CT/DT Toxik : le sac en contient déjà 1 et en accepte 1 au plus (0 de plus)."),
            await Send(platine, b2, new() { [ToxicTM] = 1 })); // déjà dans le sac
        Assert.Equal(2, (await StoredItems(platine))[ToxicTM]);
    }

    [Fact]
    public void SaveBag_NeverTouchesHiddenMachines()
    {
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(), out var sav, "platine.sav"));
        Assert.DoesNotContain(SaveBag.MachineKey(Cut), SaveBag.ReadItems(sav!).Keys);
        Assert.DoesNotContain(SaveBag.MachineKey(Surf), SaveBag.Capacity(sav!).Keys); // Surf n'est qu'une CS dans Platine

        // Toutes les CT retirées : les CS restent, sans trou dans la poche.
        Assert.Null(SaveBag.Withdraw(sav!, SaveSessionTests.PlatinumSampleMoves, i => $"{i}"));
        var pouch = sav!.Inventory.Pouches.Single(p => p.Type == InventoryType.TMHMs);
        Assert.Equal([(HM01, 1), (HM03, 1), (0, 0)], pouch.Items.Take(3).Select(s => ((int)s.Index, s.Count)));
        Assert.Equal("CT Surf : aucune CT ni DT n'apprend cette capacité dans Platine.",
            SaveBag.Deposit(sav, new Dictionary<int, int> { [SaveBag.MachineKey(Surf)] = 1 }, _ => "CT Surf", "Platine"));

        // Éclate-Roc : CT94 de Noir 2 que l'on peut retirer, mais seulement une CS dans Platine.
        var b2 = new SAV5B2W2();
        SaveSessionTests.GiveItems(b2, (TM94, 1));
        Assert.Equal(new Dictionary<int, int> { [SaveBag.MachineKey(RockSmash)] = 1 }, SaveBag.ReadItems(b2));
        Assert.False(SaveBag.Capacity(sav).ContainsKey(SaveBag.MachineKey(RockSmash)));
    }

    [Fact]
    public void SaveBag_GivesEachMoveTheMachineOfEachGame()
    {
        // Séisme : CT26 de la 3e à la 7e génération, DT10 dans Épée/Bouclier, CT149 dans Écarlate/Violet.
        Assert.Equal("CT26", SaveBag.MachineLabels(new SAV3E())[EarthquakeTM]);
        Assert.Equal("CT26", SaveBag.MachineLabels(new SAV7SM())[EarthquakeTM]);
        Assert.Equal("DT10", SaveBag.MachineLabels(new SAV8SWSH())[EarthquakeTM]);
        Assert.Equal("CT149", SaveBag.MachineLabels(new SAV9SV())[EarthquakeTM]);
        // CT94 : Éclate-Roc dans X/Y, Force Cachée dans Rubis Oméga/Saphir Alpha.
        Assert.Equal("CT94", SaveBag.MachineLabels(new SAV6XY())[SaveBag.MachineKey(RockSmash)]);
        Assert.False(SaveBag.MachineLabels(new SAV6AO()).ContainsKey(SaveBag.MachineKey(RockSmash)));
        // Diamant Étincelant / Perle Scintillante : Surf est une CT (CT95), pas une CS.
        Assert.Equal("CT95", SaveBag.MachineLabels(new SAV8BS())[SaveBag.MachineKey(Surf)]);
        Assert.Equal(229, SaveBag.MachineLabels(new SAV9SV()).Values.Distinct().Count());
        Assert.Equal(200, SaveBag.MachineLabels(new SAV8SWSH()).Count);
    }

    [Fact]
    public void SaveBag_SwordShield_TakesTechnicalRecords_AndReusableMachines()
    {
        var sav = new SAV8SWSH();
        var capacity = SaveBag.Capacity(sav);
        Assert.Equal(999, capacity[EarthquakeTM]); // DT : à usage unique
        Assert.Equal(1, capacity[SaveBag.MachineKey(MegaPunch)]); // Ultimapoing : CT00, réutilisable
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 3 }, i => $"{i}", "Épée"));
        Assert.Equal(new Dictionary<int, int> { [EarthquakeTM] = 3 }, SaveBag.ReadItems(sav));
        Assert.Contains(sav.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == 1140 && s.Count == 3); // objet DT10
    }

    [Fact]
    public void SaveBag_ConvertsMachinesForThirdGenerationGames()
    {
        var sav = new SAV3E();
        Assert.Equal(79, SaveBag.Capacity(sav)[EarthquakeTM]); // à usage unique : sous le seuil de 80
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 2, [FocusPunchTM] = 1 }, i => $"{i}", "Émeraude"));
        Assert.Contains(sav.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == 314 && s.Count == 2); // CT26 en numérotation de la 3e génération
        Assert.Equal(new Dictionary<int, int> { [EarthquakeTM] = 2, [FocusPunchTM] = 1 }, SaveBag.ReadItems(sav));
        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [EarthquakeTM] = 2 }, i => $"{i}"));
        Assert.Equal(new Dictionary<int, int> { [FocusPunchTM] = 1 }, SaveBag.ReadItems(sav));
    }

    [Fact]
    public void SaveBag_SingleUseMachines_From80Copies_AreHiddenAndLocked()
    {
        var sav = new SAV3E();
        var refused = SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 80 }, i => $"{i}", "Émeraude");
        Assert.Contains("limitée à 79 par sauvegarde", refused);
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 79, [FocusPunchTM] = 1 }, i => $"{i}", "Émeraude"));
        Assert.Equal("Séisme : la sauvegarde en contient déjà 79, et une CT à usage unique est limitée à 79 par sauvegarde (0 de plus).",
            SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, _ => "Séisme", "Émeraude")); // jamais jusqu'à 80
        Assert.Empty(SaveBag.LockedMachines(sav));

        // 80 exemplaires (venus du jeu) : la CT Séisme est cachée et bloquée dans ce sac, Mitra-Poing ne l'est pas.
        SaveSessionTests.GiveItems(sav, (314, 1)); // CT26 en numérotation de la 3e génération
        Assert.Equal([EarthquakeTM], SaveBag.LockedMachines(sav));
        Assert.Equal(new Dictionary<int, int> { [FocusPunchTM] = 1 }, SaveBag.ReadItems(sav));
        Assert.Equal("Le sac ne contient que 0 × Séisme.", SaveBag.Withdraw(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, _ => "Séisme"));
        Assert.Equal(SaveBag.LockedMessage("Séisme"), SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, _ => "Séisme", "Émeraude"));
        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [FocusPunchTM] = 1 }, i => $"{i}"));
        Assert.Contains(sav.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == 314 && s.Count == 80); // jamais touchée
    }

    [Fact]
    public void SaveBag_ThresholdOnlyConcernsSingleUseMachines()
    {
        Assert.Equal(79, SaveBag.Capacity(new SAV9SV())[EarthquakeTM]); // CT149 d'Écarlate/Violet : à usage unique
        Assert.Equal(79, SaveBag.Capacity(new SAV8BS())[EarthquakeTM]); // CT26 de Diamant Étincelant : à usage unique
        Assert.Equal(1, SaveBag.Capacity(new SAV7SM())[EarthquakeTM]); // réutilisable

        // DT d'Épée/Bouclier : à usage unique, mais sans seuil.
        var sav = new SAV8SWSH();
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 500 }, i => $"{i}", "Épée"));
        Assert.Empty(SaveBag.LockedMachines(sav));
        Assert.Equal(new Dictionary<int, int> { [EarthquakeTM] = 500 }, SaveBag.ReadItems(sav));
    }

    [Fact]
    public async Task SingleUseMachines_From80Copies_AreLockedForThatSaveOnly()
    {
        static PKM OtherPokemon(PKM pk)
        {
            pk.PID ^= 0x5A5A5A5A;
            pk.RefreshChecksum();
            return pk;
        }
        // Deux parties de Platine : Lucas a 85 CT26 Séisme (1 + 84), Aurore 10 (1 + 9).
        static byte[] Platinum(string ot, int extraEarthquakes)
        {
            Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(), out var sav, "platine.sav"));
            sav!.OT = ot;
            SaveSessionTests.GiveItems(sav, (TM26, extraEarthquakes));
            if (ot == "Aurore") // d'autres Pokémon que ceux de Lucas : un compte n'a jamais deux fois le même (doublons)
            {
                for (int i = 0; i < sav.PartyCount; i++)
                    sav.SetPartySlotAtIndex(OtherPokemon(sav.GetPartySlotAtIndex(i)), i);
                for (int b = 0; b < sav.BoxCount; b++)
                    for (int s = 0; s < sav.BoxSlotCount; s++)
                        if (sav.GetBoxSlotAtIndex(b, s) is { Species: > 0 } pk)
                            sav.SetBoxSlotAtIndex(OtherPokemon(pk), b, s);
            }
            return sav.Write().ToArray();
        }
        Assert.True((await _saves.AddAsync("sacha", "lucas.sav", Platinum("Lucas", 84))).Ok);
        Assert.True((await _saves.AddAsync("sacha", "aurore.sav", Platinum("Aurore", 9))).Ok);
        var saves = await _saves.ListAsync("sacha");
        var lucas = saves.Single(s => s.TrainerName == "Lucas").Id;
        var aurore = saves.Single(s => s.TrainerName == "Aurore").Id;

        var sources = await _inventory.ListItemSourcesAsync("sacha");
        var lucasSource = sources.Single(s => s.SaveId == lucas);
        Assert.Equal(0, lucasSource.CountOf(EarthquakeTM)); // cachée (et donc absente de « Tout »)
        Assert.Equal([EarthquakeTM], lucasSource.LockedMachines);
        Assert.Equal(3, lucasSource.CountOf(ToxicTM)); // les autres CT de la sauvegarde restent
        Assert.Equal(10, sources.Single(s => s.SaveId == aurore).CountOf(EarthquakeTM));

        var lucasLabel = (await _saves.ListAsync("sacha")).Single(s => s.Id == lucas).Label;
        Assert.Equal(new ItemTransferResult(false, $"« {lucasLabel} » : Le sac ne contient que 0 × CT/DT Séisme."), // cachée : comme absente
            await Send(lucas, aurore, new() { [EarthquakeTM] = 1 }));
        var refused = await Send(aurore, lucas, new() { [EarthquakeTM] = 1 });
        Assert.False(refused.Ok);
        Assert.Contains("au moins 80", refused.Message);
        Assert.True((await Send(lucas, aurore, new() { [ToxicTM] = 3 })).Ok); // les autres CT passent
        Assert.Equal(6, (await StoredItems(aurore))[ToxicTM]); // 3 + 3
        using var db = _db.NewContext();
        Assert.True(SaveUtil.TryGetSaveFile((await db.StoredSaves.SingleAsync(s => s.Id == lucas)).Data, out var stored, "lucas.sav"));
        Assert.Contains(stored!.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == TM26 && s.Count == 85); // jamais touchée
    }

    // ---------- Baies ----------

    private const int CheriBerry = 149, OranBerry = 155, SitrusBerry = 158, EnigmaBerry = 208, GoldenRazzBerry = 862, BerryJuice = 43;

    [Fact]
    public async Task Berries_GoFromPlatinumToBlack2_WithTheOtherCategories()
    {
        var platine = await StorePlatinum();
        var source = (await _inventory.ListItemSourcesAsync("sacha")).Single();
        Assert.Equal(23, source.Total(ItemCategory.Berries));
        var order = source.Items.Select(i => i.ItemId).ToList();
        Assert.True(order.IndexOf(PokeBall) < order.IndexOf(OranBerry) && order.IndexOf(OranBerry) < order.IndexOf(EnigmaBerry)
            && order.IndexOf(EnigmaBerry) < order.IndexOf(EarthquakeTM)); // Pokéballs, baies, puis CT

        // La Baie Enigma est une baie normale à partir de la 4e génération : Noir 2 l'accepte.
        var b2 = await Store(items: [(OranBerry, 2)]);
        Assert.Equal(999, (await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == b2).Capacity[OranBerry]);
        var result = await Send(platine, b2, new() { [OranBerry] = 4, [EnigmaBerry] = 1, [PokeBall] = 1 });
        Assert.True(result.Ok, result.Message);
        Assert.Equal(new Dictionary<int, int> { [OranBerry] = 6, [EnigmaBerry] = 1, [PokeBall] = 1 }, await StoredItems(b2));
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 1 × Poké Ball, 4 × Baie Oran, 1 × Baie Enigma",
            (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "platine.sav").Details);
    }

    [Fact]
    public void SaveBag_LeavesTheEnigmaBerryOfThirdGenerationGamesAlone()
    {
        var sav = new SAV3E();
        Assert.False(SaveBag.Capacity(sav).ContainsKey(EnigmaBerry));
        Assert.Equal(999, SaveBag.Capacity(sav)[OranBerry]); // poche Baies de la 3e génération

        var refused = SaveBag.Deposit(sav, new Dictionary<int, int> { [EnigmaBerry] = 1 }, i => $"{i}", "Émeraude");
        Assert.Contains("e-Reader", refused);

        // Baie Enigma de l'e-Reader (175 en numérotation de la 3e génération) et Baies Oran : seules les Oran sont lues et retirées.
        var inventory = sav.Inventory;
        var berries = inventory.GetPouch(InventoryType.Berries);
        berries.Items[0].Index = 175;
        berries.Items[0].Count = 1;
        inventory.CopyTo(sav);
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [OranBerry] = 5 }, i => $"{i}", "Émeraude"));
        Assert.Equal(new Dictionary<int, int> { [OranBerry] = 5 }, SaveBag.ReadItems(sav));
        Assert.Equal("Le sac ne contient que 0 × Baie Enigma.", SaveBag.Withdraw(sav, new Dictionary<int, int> { [EnigmaBerry] = 1 }, _ => "Baie Enigma"));
        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [OranBerry] = 5 }, i => $"{i}"));
        Assert.Equal([(175, 1), (0, 0)], sav.Inventory.Pouches.Single(p => p.Type == InventoryType.Berries).Items.Take(2).Select(s => ((int)s.Index, s.Count)));
    }

    [Fact]
    public void SaveBag_KnowsEveryBerryOfTheBag()
    {
        Assert.Equal(ItemCategory.Berries, SaveBag.CategoryOf(CheriBerry));
        Assert.Equal(ItemCategory.Medicine, SaveBag.CategoryOf(BerryJuice)); // Jus de Baie : un médicament
        Assert.False(SaveBag.Capacity(new SAV9SV()).ContainsKey(2550)); // Baie Pêcha Mythique : objet rare d'Écarlate/Violet

        // Baies de capture de Let's Go : rangées avec les Balls, inconnues des autres jeux.
        var letsGo = SaveBag.Capacity(new SAV7b());
        Assert.True(letsGo.ContainsKey(GoldenRazzBerry));
        Assert.False(letsGo.ContainsKey(SitrusBerry));
        Assert.False(SaveBag.Capacity(new SAV5B2W2()).ContainsKey(GoldenRazzBerry));
        Assert.True(SaveBag.Capacity(new SAV9ZA()).ContainsKey(2659)); // Extra Baie Sitrus
    }

    // ---------- Objets ordinaires ----------

    private const int MoonStone = 81, FireStone = 82, Nugget = 92, Leftovers = 234, XAttack = 57, Bicycle = 450, GrassMail = 137;

    [Fact]
    public async Task Items_GoFromPlatinumToBlack2_FirstInTheInventory()
    {
        var platine = await StorePlatinum();
        var source = (await _inventory.ListItemSourcesAsync("sacha")).Single();
        Assert.Equal(11, source.Total(ItemCategory.Items)); // ni le Vélo ni la Lettre
        Assert.Equal(4, source.CountOf(XAttack)); // poche Objets de combat
        Assert.Equal(ItemCategory.Items, source.Items[0].Category); // les objets ordinaires d'abord

        // Noir 2 n'a pas de poche Objets de combat : Attaque + va avec les objets.
        var b2 = await Store(items: [(Leftovers, 1)]);
        Assert.True((await Send(platine, b2, new() { [XAttack] = 4, [MoonStone] = 1, [PokeBall] = 1 })).Ok);
        Assert.Equal(new Dictionary<int, int> { [Leftovers] = 1, [XAttack] = 4, [MoonStone] = 1, [PokeBall] = 1 }, await StoredItems(b2));
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 4 × Attaque +, 1 × Pierre Lune, 1 × Poké Ball",
            new string((await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "platine.sav").Details
                .Select(c => char.IsWhiteSpace(c) ? ' ' : c).ToArray()));
    }

    [Fact]
    public void SaveBag_NeverTouchesKeyItemsNorMail()
    {
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(), out var sav, "platine.sav"));
        var items = SaveBag.ReadItems(sav!);
        Assert.DoesNotContain(Bicycle, items.Keys);
        Assert.DoesNotContain(GrassMail, items.Keys);
        Assert.Equal(ItemCategory.Items, SaveBag.CategoryOf(Bicycle)); // un objet comme un autre... que Platine range parmi les objets rares
        Assert.False(SaveBag.Capacity(sav!).ContainsKey(Bicycle));

        var refused = SaveBag.Deposit(sav!, new Dictionary<int, int> { [Bicycle] = 1 }, i => $"{i}", "Platine");
        Assert.Contains("objet rare", refused);
        Assert.Equal("Le sac ne contient que 0 × Vélo.", SaveBag.Withdraw(sav!, new Dictionary<int, int> { [Bicycle] = 1 }, _ => "Vélo"));

        // Tous les objets retirés : le Vélo et la Lettre restent dans leur poche.
        Assert.Null(SaveBag.Withdraw(sav!, items, i => $"{i}"));
        Assert.Empty(SaveBag.ReadItems(sav!));
        var pouches = sav!.Inventory.Pouches;
        Assert.Contains(pouches.Single(p => p.Type == InventoryType.KeyItems).Items, s => s.Index == Bicycle && s.Count == 1);
        Assert.Contains(pouches.Single(p => p.Type == InventoryType.MailItems).Items, s => s.Index == GrassMail && s.Count == 1);
    }

    [Fact]
    public void SaveBag_ConvertsItemsForThirdGenerationGames_AndSkipsTheirMail()
    {
        var sav = new SAV3E();
        Assert.Equal(99, SaveBag.Capacity(sav)[FireStone]); // poche Objets de la 3e génération
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [FireStone] = 2, [Nugget] = 1 }, i => $"{i}", "Émeraude"));
        Assert.Contains(sav.Inventory.Pouches.SelectMany(p => p.Items), s => s.Index == ItemConverter.GetItemOld3(FireStone) && s.Count == 2);

        // Lettre de la 3e génération (121 : Lettre Orsch), sans équivalent ensuite : ni lue ni retirée.
        var inventory = sav.Inventory;
        var free = inventory.GetPouch(InventoryType.Items).Items.First(s => s.Index == 0);
        free.Index = 121;
        free.Count = 1;
        inventory.CopyTo(sav);
        Assert.Equal(new Dictionary<int, int> { [FireStone] = 2, [Nugget] = 1 }, SaveBag.ReadItems(sav));
    }

    // ---------- Jeux de 1re à 3e génération : sac et PC d'objets ----------

    private const int HelixFossil = 101, OranBerry2 = 155, LureBall = 494, DynamicPunch = 223;

    /// <summary>Ajoute des objets (numéros du jeu) au PC d'objets de la sauvegarde.</summary>
    private static void GiveToPc(SaveFile sav, params (int Item, int Count)[] items)
    {
        var inventory = sav.Inventory;
        var pc = inventory.GetPouch(InventoryType.PCItems);
        foreach (var (item, count) in items)
            Assert.True(pc.GiveItem(inventory, (ushort)item, count) > 0, $"{item} refusé par le PC");
        inventory.CopyTo(sav);
    }

    /// <summary>
    /// Rouge vide, en mémoire : PKHeX ne reconnaît pas le fichier d'une sauvegarde de 1re génération créée vide (structure des
    /// boîtes), on la relit donc en mémoire (<c>sav.Inventory</c>). Pour un fichier, voir <see cref="RedFile"/>.
    /// </summary>
    private static SAV1 Red() => new(LanguageID.French, GameVersion.RB);

    /// <summary>
    /// Fichier de Rouge que le site accepte : la vraie sauvegarde <c>Sauvegardes/rouge.sav</c>, sac et PC vidés de tout ce qui est
    /// transférable (ses objets rares restent), puis garnie de <paramref name="bag"/> et <paramref name="pc"/> (numéros du jeu).
    /// </summary>
    private static byte[] RedFile((int Item, int Count)[] bag, (int Item, int Count)[] pc)
    {
        var data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav"));
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav, "rouge.sav"));
        Assert.Null(SaveBag.Withdraw(sav!, SaveBag.ReadItems(sav!, BagPlace.Bag), i => $"{i}"));
        Assert.Null(SaveBag.Withdraw(sav!, SaveBag.ReadItems(sav!, BagPlace.Pc), i => $"{i}", BagPlace.Pc));
        SaveSessionTests.GiveItems(sav!, bag);
        GiveToPc(sav!, pc);
        return sav!.Write().ToArray();
    }

    [Fact]
    public void SaveBag_FirstGeneration_ConvertsItems_AndNeverTouchesKeyItems()
    {
        var sav = Red();
        // Numéros de Rouge/Bleu : Poké Ball 4, Potion 20, Nautile 42, CT26 226 ; Bicyclette 6, CS01 196, Multi Exp 75.
        SaveSessionTests.GiveItems(sav, (4, 5), (20, 3), (42, 1), (226, 2), (6, 1), (196, 1), (75, 1));
        GiveToPc(sav, (40, 4), (5, 1)); // Super Bonbon ; Carte (objet rare)
        Assert.True(SaveBag.HasPc(sav));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 5, [Potion] = 3, [HelixFossil] = 1, [EarthquakeTM] = 2 },
            SaveBag.ReadItems(sav, BagPlace.Bag));
        Assert.Equal(new Dictionary<int, int> { [RareCandy] = 4 }, SaveBag.ReadItems(sav, BagPlace.Pc));
        Assert.Equal(6, SaveBag.ReadItems(sav)[EarthquakeTM] + SaveBag.ReadItems(sav)[RareCandy]);
        Assert.Equal("CT26", SaveBag.MachineLabels(sav)[EarthquakeTM]);
        Assert.Equal("CT01", SaveBag.MachineLabels(sav)[SaveBag.MachineKey(MegaPunch)]); // Ultimapoing en 1re génération
        Assert.Equal(79, SaveBag.Capacity(sav)[EarthquakeTM]); // CT à usage unique : seuil de 80
        Assert.False(SaveBag.Capacity(sav).ContainsKey(BeastBall)); // inconnue du jeu

        // Tout retirer, du sac et du PC : la Bicyclette, la CS01, le Multi Exp et la Carte restent.
        Assert.Null(SaveBag.Withdraw(sav, SaveBag.ReadItems(sav, BagPlace.Bag), i => $"{i}"));
        Assert.Null(SaveBag.Withdraw(sav, SaveBag.ReadItems(sav, BagPlace.Pc), i => $"{i}", BagPlace.Pc));
        var again = sav; // relue en mémoire (voir Red)
        Assert.Empty(SaveBag.ReadItems(again));
        Assert.Equal([(6, 1), (75, 1), (196, 1)], again.Inventory.Pouches.Single(p => p.Type == InventoryType.Items).Items
            .Where(s => s.Count > 0).Select(s => ((int)s.Index, s.Count)).Order());
        Assert.Equal([(5, 1)], again.Inventory.Pouches.Single(p => p.Type == InventoryType.PCItems).Items
            .Where(s => s.Count > 0).Select(s => ((int)s.Index, s.Count)));

        // Dépôt dans le PC : l'objet y arrive sous son numéro de Rouge/Bleu.
        Assert.Null(SaveBag.Deposit(again, new Dictionary<int, int> { [Potion] = 7 }, i => $"{i}", "Rouge / Bleu", BagPlace.Pc));
        Assert.Contains(again.Inventory.Pouches.Single(p => p.Type == InventoryType.PCItems).Items, s => s.Index == 20 && s.Count == 7);
    }

    [Fact]
    public void SaveBag_FirstGeneration_RefusesWhatTheBagCannotHold()
    {
        var sav = Red();
        // 20 emplacements dans le sac de Rouge/Bleu : 19 objets différents plus la Bicyclette le remplissent.
        int[] others = [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 29, 30, 32, 33];
        SaveSessionTests.GiveItems(sav, [(6, 1), .. others.Select(i => (i, 1))]);
        var refused = SaveBag.Deposit(sav, new Dictionary<int, int> { [Nugget] = 1 }, _ => "Pépite", "Rouge / Bleu");
        Assert.Equal("Plus de place dans le sac pour Pépite.", refused);
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [Nugget] = 1 }, _ => "Pépite", "Rouge / Bleu", BagPlace.Pc));
        Assert.Contains("n'existe pas dans Rouge / Bleu",
            SaveBag.Deposit(sav, new Dictionary<int, int> { [OranBerry2] = 1 }, _ => "Baie Oran", "Rouge / Bleu"));
    }

    [Fact]
    public void SaveBag_SecondGeneration_ConvertsItems_AndEmptiesItsMachinePocket()
    {
        var sav = new SAV2(LanguageID.French, GameVersion.C);
        // Numéros d'Or/Argent/Cristal : Baie 173 (Baie Oran), Appât Ball 160, CT01 191 (Dynamo-Poing) ; Feuille d'Or 75
        // (sans équivalent), Bicyclette 7 (objet rare), CS01 243, Lettre Fleur 158.
        SaveSessionTests.GiveItems(sav, (173, 4), (160, 2), (191, 3), (75, 1), (7, 1), (243, 1), (158, 1));
        GiveToPc(sav, (32, 2)); // Super Bonbon
        Assert.Equal(new Dictionary<int, int> { [OranBerry2] = 4, [LureBall] = 2, [SaveBag.MachineKey(DynamicPunch)] = 3 },
            SaveBag.ReadItems(sav, BagPlace.Bag));
        Assert.Equal(new Dictionary<int, int> { [RareCandy] = 2 }, SaveBag.ReadItems(sav, BagPlace.Pc));
        Assert.Equal(ItemCategory.Berries, SaveBag.CategoryOf(OranBerry2));
        Assert.Equal("CT01", SaveBag.MachineLabels(sav)[SaveBag.MachineKey(DynamicPunch)]);

        // PKHeX n'écrit pas une quantité de CT tombée à zéro en 2e génération : le site s'en charge.
        Assert.Null(SaveBag.Withdraw(sav, SaveBag.ReadItems(sav, BagPlace.Bag), i => $"{i}"));
        var again = sav; // relue en mémoire, comme Red
        Assert.Equal(new Dictionary<int, int> { [RareCandy] = 2 }, SaveBag.ReadItems(again));
        var tm = again.Inventory.Pouches.Single(p => p.Type == InventoryType.TMHMs);
        Assert.Equal([(243, 1)], tm.Items.Where(s => s.Count > 0).Select(s => ((int)s.Index, s.Count))); // la CS reste
        Assert.Contains(again.Inventory.Pouches.Single(p => p.Type == InventoryType.KeyItems).Items, s => s.Index == 7 && s.Count == 1);
        Assert.Contains(again.Inventory.Pouches.Single(p => p.Type == InventoryType.Items).Items, s => s.Index == 75 && s.Count == 1);

        // Noigrumes : Bleue (89) et Jaune (92) d'Or/Argent/Cristal, 486 et 487 à partir de la 5e génération (inversés en 4e).
        SaveSessionTests.GiveItems(again, (89, 1), (92, 2));
        Assert.Equal(new Dictionary<int, int> { [486] = 1, [487] = 2 }, SaveBag.ReadItems(again, BagPlace.Bag));
        Assert.Equal("Noigrume Bleu", new PokemonInfo().ItemName(486));
        Assert.Null(SaveBag.Withdraw(again, new Dictionary<int, int> { [486] = 1, [487] = 2 }, i => $"{i}"));

        // Retour : la Baie Oran redevient la Baie, l'Appât Ball revient sous son numéro d'Or/Argent/Cristal.
        Assert.Null(SaveBag.Deposit(again, new Dictionary<int, int> { [OranBerry2] = 4, [LureBall] = 2 }, i => $"{i}", "Cristal"));
        var items = again.Inventory.Pouches.SelectMany(p => p.Items).ToList();
        Assert.Contains(items, s => s.Index == 173 && s.Count == 4);
        Assert.Contains(items, s => s.Index == 160 && s.Count == 2);
    }

    [Fact]
    public void SaveBag_SecondGeneration_EmptiesTheByteOfEachWithdrawnMachine()
    {
        // La CT01 est le premier octet de la poche : il faut une CT plus loin (CT26 Séisme) pour vérifier lequel est remis à zéro.
        var sav = new SAV2(LanguageID.French, GameVersion.C);
        var dynamicPunchTM = SaveBag.MachineKey(DynamicPunch);
        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 2, [dynamicPunchTM] = 1 }, i => $"{i}", "Cristal"));

        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [EarthquakeTM] = 2 }, i => $"{i}"));
        Assert.Equal(new Dictionary<int, int> { [dynamicPunchTM] = 1 }, SaveBag.ReadItems(sav)); // relue en mémoire, comme Red
    }

    [Fact]
    public void SaveBag_ThirdGeneration_HidesOnlyItsOwnKeyItems()
    {
        // Les objets rares de Cristal portent, en numérotation de la 3e génération, les numéros d'objets ordinaires d'Émeraude
        // (Super Bonbon, Plongée Ball, Baie Ceriz) : seuls les objets rares du jeu lui-même sont mis de côté.
        const int DiveBall = 7;
        var sav = new SAV3E();
        var items = new Dictionary<int, int> { [RareCandy] = 3, [DiveBall] = 4, [CheriBerry] = 2 };
        Assert.Null(SaveBag.Deposit(sav, items, i => $"{i}", "Émeraude"));
        Assert.Equal(items, SaveBag.ReadItems(sav));
    }

    [Fact]
    public void SaveBag_DepositToThePc_CountsWhatThePcHolds_NotTheBag()
    {
        var sav = Red();
        SaveSessionTests.GiveItems(sav, (20, 1)); // une Potion dans le sac (20 : numéro de Rouge/Bleu)
        var max = SaveBag.Capacity(sav, BagPlace.Pc)[Potion];

        Assert.Null(SaveBag.Deposit(sav, new Dictionary<int, int> { [Potion] = max }, _ => "Potion", "Rouge / Bleu", BagPlace.Pc));
        Assert.Equal(new Dictionary<int, int> { [Potion] = max }, SaveBag.ReadItems(sav, BagPlace.Pc));
        Assert.Equal(new Dictionary<int, int> { [Potion] = 1 }, SaveBag.ReadItems(sav, BagPlace.Bag));
    }

    [Fact]
    public void SaveBag_ThirdGeneration_ReadsItsPc_ButNeverItsHiddenMachines()
    {
        var sav = new SAV3E();
        // Numéros de la 3e génération : Potion 13, Super Bonbon 68, CS01 339.
        GiveToPc(sav, (13, 5), (68, 1), (339, 1));
        Assert.Equal(new Dictionary<int, int> { [Potion] = 5, [RareCandy] = 1 }, SaveBag.ReadItems(sav, BagPlace.Pc));
        Assert.Null(SaveBag.Withdraw(sav, new Dictionary<int, int> { [Potion] = 5 }, i => $"{i}", BagPlace.Pc));
        Assert.Equal(new Dictionary<int, int> { [RareCandy] = 1 }, SaveBag.ReadItems(sav, BagPlace.Pc));
        Assert.Contains(sav.Inventory.Pouches.Single(p => p.Type == InventoryType.PCItems).Items, s => s.Index == 339 && s.Count == 1);

        // Platine n'a pas de PC d'objets.
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(), out var platinum, "platine.sav"));
        Assert.False(SaveBag.HasPc(platinum!));
        Assert.Empty(SaveBag.Capacity(platinum!, BagPlace.Pc));
        Assert.Equal("Cette sauvegarde n'a pas de PC d'objets.",
            SaveBag.Deposit(platinum!, new Dictionary<int, int> { [Potion] = 1 }, i => $"{i}", "Platine", BagPlace.Pc));
        Assert.Equal("Cette sauvegarde n'a pas de PC d'objets.",
            SaveBag.Withdraw(platinum!, new Dictionary<int, int> { [Potion] = 1 }, i => $"{i}", BagPlace.Pc));
    }

    [Fact]
    public void SaveBag_SingleUseMachines_CountTheBagAndThePcTogether()
    {
        var sav = Red();
        SaveSessionTests.GiveItems(sav, (226, 50)); // CT26 Séisme
        GiveToPc(sav, (226, 29));
        Assert.Equal(0, SaveBag.Capacity(sav, BagPlace.Pc)[EarthquakeTM] - 29); // 79 au total : plus rien dans le PC
        Assert.Contains("limitée à 79 par sauvegarde",
            SaveBag.Deposit(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, i => $"{i}", "Rouge / Bleu"));
        GiveToPc(sav, (226, 1)); // 80 avec le sac : cachée et bloquée aux deux endroits
        Assert.Equal([EarthquakeTM], SaveBag.LockedMachines(sav));
        Assert.Empty(SaveBag.ReadItems(sav));
        Assert.Equal("Le sac ne contient que 0 × Séisme.", SaveBag.Withdraw(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, _ => "Séisme"));
        Assert.Equal("Le PC ne contient que 0 × Séisme.", SaveBag.Withdraw(sav, new Dictionary<int, int> { [EarthquakeTM] = 1 }, _ => "Séisme", BagPlace.Pc));
    }

    [Fact]
    public async Task OldGames_TransferTheBagAndThePc_InOneOperation()
    {
        var red = RedFile(bag: [(20, 3), (226, 1)], pc: [(20, 2), (40, 4)]); // Potion, CT26 ; Potion, Super Bonbon
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", red)).Ok);
        var id = (await _saves.ListAsync("sacha")).Single().Id;

        var source = (await _inventory.ListItemSourcesAsync("sacha")).Single();
        Assert.True(source.HasPc);
        Assert.Equal(5, source.CountOf(Potion)); // consultation : sac et PC additionnés
        Assert.Equal((3, 2), (source.CountIn(Potion, BagPlace.Bag), source.CountIn(Potion, BagPlace.Pc)));
        Assert.Equal(4, source.CountIn(RareCandy, BagPlace.Pc));

        var b2 = await Store();
        var result = await _inventory.TransferBetweenSavesAsync("sacha", id, b2,
        [
            new(id, BagPlace.Bag, BagPlace.Bag, Potion, 3), new(id, BagPlace.Bag, BagPlace.Bag, EarthquakeTM, 1),
            new(id, BagPlace.Pc, BagPlace.Bag, Potion, 2), new(id, BagPlace.Pc, BagPlace.Bag, RareCandy, 1),
        ]);
        Assert.True(result.Ok, result.Message);
        Assert.Equal(new Dictionary<int, int> { [Potion] = 5, [RareCandy] = 1, [EarthquakeTM] = 1 }, await StoredItems(b2));
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 3 × Potion (sac), 1 × CT/DT Séisme (sac), 2 × Potion (PC), 1 × Super Bonbon (PC)",
            (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "rouge.sav").Details);

        Assert.True((await _inventory.TransferBetweenSavesAsync("sacha", id, b2, [new(b2, BagPlace.Bag, BagPlace.Pc, Potion, 5)])).Ok);
        using var db = _db.NewContext();
        Assert.True(SaveUtil.TryGetSaveFile((await db.StoredSaves.SingleAsync(s => s.Id == id)).Data, out var stored));
        Assert.Equal(new Dictionary<int, int> { [Potion] = 5, [RareCandy] = 3 }, SaveBag.ReadItems(stored!, BagPlace.Pc));
        Assert.Empty(SaveBag.ReadItems(stored!, BagPlace.Bag));
    }

    [Fact]
    public async Task OldGames_ASaveWithAPc_DescribesOnlyThePlacesThatMoved()
    {
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", RedFile(bag: [(20, 3)], pc: [(40, 4)]))).Ok); // Potion ; Super Bonbon
        var id = (await _saves.ListAsync("sacha")).Single().Id;
        var b2 = await Store();

        Assert.True((await Send(id, b2, new() { [Potion] = 3 })).Ok);

        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 3 × Potion (sac)", // pas de PC : il n'a rien envoyé
            (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "rouge.sav").Details);
    }

    [Fact]
    public async Task ItemSource_OfAGameWithoutPc_HasNoPcPlace()
    {
        await Store(items: [(PokeBall, 10)]);
        var source = Assert.Single(await _inventory.ListItemSourcesAsync("sacha"));

        Assert.False(source.HasPc);
        Assert.Null(source.PcCapacity);
        Assert.Empty(source.ItemsIn(BagPlace.Pc));
        Assert.Empty(source.CapacityIn(BagPlace.Pc));
        Assert.Same(source.Capacity, source.CapacityIn(BagPlace.Bag));
        Assert.Equal(10, source.CountIn(PokeBall, BagPlace.Bag));
    }

    [Theory]
    [InlineData("Noire — Ghal\nnoir.sav", "Noire — Ghal", "noir.sav")]
    [InlineData("Noire — Ghal\n", "Noire — Ghal", null)]  // nom du fichier inconnu
    [InlineData("Noire — Ghal", "Noire — Ghal", null)]    // opération d'avant la migration JournalFileNames
    public void WalletOperation_SplitsTheSaveNameAndItsFile(string label, string name, string? file)
    {
        var view = new WalletOperationView(DateTime.UtcNow, WalletOperationKind.WithdrawFromSave, 1, 1, label, "");
        Assert.Equal((name, file), (view.SaveName, view.SaveFileName));
    }

    [Fact]
    public async Task Sources_ListInUploadOrder_AndAnUnreadableSaveIsRefusedEverywhere()
    {
        var first = await Store(ot: "Ludo", items: [(PokeBall, 3)]);
        var second = await Store(ot: "Regis", items: [(PokeBall, 3)]);
        Assert.Equal(["Jeu de génération 5 — Ludo", "Jeu de génération 5 — Regis"], (await _inventory.MoneyAsync("sacha")).Saves.Select(s => s.Label));
        Assert.Equal([first, second], (await _inventory.ListItemSourcesAsync("sacha")).Select(s => s.SaveId));

        await using (var db = _db.NewContext())
        {
            var broken = await db.StoredSaves.SingleAsync(s => s.Id == second);
            broken.Data = new byte[100]; // fichier abîmé sur le disque du serveur
            broken.Version++; // comme toute écriture : les fichiers déjà lus ne le sont qu'une fois par version
            await db.SaveChangesAsync();
        }

        Assert.Equal("Sauvegarde illisible.", (await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == second).Unsupported);
        Assert.Equal(new Payment("Impossible de lire cette sauvegarde."), await Pay(second, 10));
        Assert.Equal(new Payment("Impossible de lire cette sauvegarde."), await _inventory.CreditAsync("sacha", second, 10, "Mode debug"));
        Assert.Equal(new ItemTransferResult(false, "Impossible de lire « Jeu de génération 5 — Regis »."),
            await _inventory.TransferBetweenSavesAsync("sacha", first, second, [new(first, BagPlace.Bag, BagPlace.Bag, PokeBall, 1)]));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 3 }, await StoredItems(first));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
    }

    [Fact]
    public async Task TransferBetweenSaves_ChangedInAnotherTabMeanwhile_IsRefused_AndChangesNothing()
    {
        var platine = await StorePlatinum();
        var b2 = await Store(items: [(PokeBall, 3)]);
        var (platineBefore, b2Before) = (await StoredItems(platine), await StoredItems(b2));

        var result = await _db.Inventory(new BumpSaveVersionBeforeWrite())
            .TransferBetweenSavesAsync("sacha", platine, b2, [new(platine, BagPlace.Bag, BagPlace.Bag, Potion, 2)]);

        Assert.Equal(new ItemTransferResult(false, StoredSaveService.ConflictResult().Message), result);
        Assert.Equal(platineBefore, await StoredItems(platine));
        Assert.Equal(b2Before, await StoredItems(b2));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
    }

    [Fact]
    public async Task TransferLines_NoteTheMoneyOfEachSave_NewestFirst()
    {
        var platine = await StorePlatinum();
        var b2 = await Store(money: 1_234, items: [(PokeBall, 3)]);
        await Store(owner: "ondine", money: 500_000, ot: "Ondine");

        Assert.True((await Send(b2, platine, new() { [PokeBall] = 1 })).Ok);
        Assert.True((await Send(platine, b2, new() { [Potion] = 2 })).Ok);

        // Les deux lignes d'un transfert ont la même heure : la sauvegarde choisie en premier est écrite d'abord, donc listée
        // en second (la plus récente d'abord).
        var journal = await _inventory.ListOperationsAsync("sacha");
        Assert.Equal(["Ludo.sav", "platine.sav", "platine.sav", "Ludo.sav"], journal.Select(o => o.SaveFileName));
        Assert.All(journal, o => Assert.Equal(WalletOperationKind.TransferItemsBetweenSaves, o.Kind));
        Assert.All(journal.Where(o => o.SaveFileName == "Ludo.sav"), o => Assert.Equal(1_234, o.BalanceAfter));
        Assert.All(journal.Where(o => o.SaveFileName == "platine.sav"), o => Assert.Equal(50_000, o.BalanceAfter));
        Assert.Empty(await _inventory.ListOperationsAsync("ondine"));
    }

    [Fact]
    public void GameNames_OfFirstAndSecondGenerationGroups_AreReadable()
    {
        var info = new PokemonInfo();
        Assert.Equal("Rouge / Bleu", info.GameName(Red(), "partie.sav")); // sans indice : le groupe
        Assert.Equal("Or / Argent", info.GameName(GameVersion.GS));
        Assert.Equal("Cristal", info.GameName(new SAV2(LanguageID.French, GameVersion.C), ""));
    }

    [Fact]
    public void ItemNames_DropTheGenerationSuffixOfPkhex()
    {
        var info = new PokemonInfo();
        Assert.Equal(("Nouilles", "Steak Haché"), (info.ItemName(1262), info.ItemName(1263))); // « Nouilles (G8) » chez PKHeX
        Assert.Equal("Vokit (M)", info.ItemName(621)); // les autres précisions restent
    }

    [Fact]
    public void Money_IsFormattedTheFrenchWay()
    {
        Assert.Equal("125 000 ₽", InventoryService.FormatMoney(125_000).Replace(' ', ' ').Replace(' ', ' '));
    }

    // ---------- Transfert direct entre deux sauvegardes ----------

    private async Task<int> StorePlatinum()
    {
        Assert.True((await _saves.AddAsync("sacha", "platine.sav", SaveSessionTests.CreatePlatinumSave())).Ok);
        return (await _saves.ListAsync("sacha")).Single(s => s.FileName == "platine.sav").Id;
    }

    [Fact]
    public async Task TransferBetweenSaves_MovesItemsBothWays_InOneOperation()
    {
        var platine = await StorePlatinum(); // 10 Potion, 30 Poké Ball, CT26 Séisme, 3 CT06 Toxik...
        var b2 = await Store(items: [(PokeBall, 3), (HealthFeather, 2)]);
        var platineBefore = await StoredItems(platine);

        var result = await _inventory.TransferBetweenSavesAsync("sacha", platine, b2,
        [
            new(platine, BagPlace.Bag, BagPlace.Bag, Potion, 5),
            new(platine, BagPlace.Bag, BagPlace.Bag, EarthquakeTM, 1), // CT26 en Platine, CT26 aussi en Noir 2
            new(platine, BagPlace.Bag, BagPlace.Bag, ToxicTM, 1), // réutilisable en Noir 2 : une seule
            new(b2, BagPlace.Bag, BagPlace.Bag, PokeBall, 2),
            new(b2, BagPlace.Bag, BagPlace.Bag, Potion, 0), // ignoré
        ]);
        var platineLabel = (await _saves.ListAsync("sacha")).Single(s => s.Id == platine).Label;
        Assert.Equal(new ItemTransferResult(true, $"Transfert fait entre « {platineLabel} » et « Jeu de génération 5 — Ludo ». Télécharge les deux " +
            "sauvegardes depuis « Mes sauvegardes » et remets-les dans tes jeux pour y avoir ces objets."), result);
        // Copies de sécurité des deux sauvegardes, avant et après : Platine avant le transfert, Noir 2 après.
        SaveFile[] Backups(string suffix) => [.. Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha"), $"*_stockee-{suffix}.sav")
            .Select(f => SaveUtil.TryGetSaveFile(File.ReadAllBytes(f), out var sav, f) ? sav! : throw new InvalidDataException(f))];
        Assert.Equal(platineBefore, SaveBag.ReadItems(Assert.Single(Backups("transfert-objets-avant"), s => s.Generation == 4)));
        Assert.Equal(await StoredItems(b2), SaveBag.ReadItems(Assert.Single(Backups("transfert-objets-apres"), s => s.Generation == 5)));

        var platineAfter = await StoredItems(platine);
        Assert.Equal(platineBefore[Potion] - 5, platineAfter[Potion]);
        Assert.Equal(platineBefore[PokeBall] + 2, platineAfter[PokeBall]);
        Assert.False(platineAfter.ContainsKey(EarthquakeTM));
        Assert.Equal(platineBefore[ToxicTM] - 1, platineAfter[ToxicTM]);
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 1, [HealthFeather] = 2, [Potion] = 5, [EarthquakeTM] = 1, [ToxicTM] = 1 },
            await StoredItems(b2));

        // Une ligne de journal par sauvegarde ; les deux parties sont « modifiées sur le serveur ».
        var journal = await _inventory.ListOperationsAsync("sacha");
        Assert.Equal(2, journal.Count);
        Assert.All(journal, o => Assert.Equal(WalletOperationKind.TransferItemsBetweenSaves, o.Kind));
        var platineLine = journal.Single(o => o.SaveFileName == "platine.sav");
        Assert.Matches("^Envoyé à .* — Ludo : 5 × Potion, ", platineLine.Details);
        Assert.Contains(" · Reçu : 2 × ", platineLine.Details);
        Assert.StartsWith("Envoyé à Platine", journal.Single(o => o.SaveFileName == "Ludo.sav").Details);
        Assert.All(await _saves.ListAsync("sacha"), s => Assert.True(s.MustDownloadBeforeUpdate));
        Assert.All(await _saves.ListAsync("sacha"), s => Assert.Equal("un transfert d'objets", s.ServerChanges));
    }

    [Fact]
    public async Task TransferBetweenSaves_InOneDirection_SaysWhereItCameFrom()
    {
        var platine = await StorePlatinum();
        var b2 = await Store(items: [(PokeBall, 3)]);
        Assert.True((await _inventory.TransferBetweenSavesAsync("sacha", platine, b2, [new(platine, BagPlace.Bag, BagPlace.Bag, Potion, 2)])).Ok);
        var journal = await _inventory.ListOperationsAsync("sacha");
        var platineLabel = (await _saves.ListAsync("sacha")).Single(s => s.Id == platine).Label;
        Assert.Equal($"Reçu de {platineLabel} : 2 × Potion", journal.Single(o => o.SaveFileName == "Ludo.sav").Details);
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 2 × Potion", journal.Single(o => o.SaveFileName == "platine.sav").Details); // rien de reçu
    }

    [Fact]
    public async Task TransferBetweenSaves_RefusesAndChangesNothing()
    {
        var platine = await StorePlatinum();
        var b2 = await Store(items: [(PokeBall, 3), (HealthFeather, 2)]);
        var someoneElses = await Store(owner: "ondine", ot: "Ondine", items: [(PokeBall, 3)]);
        var (platineBefore, b2Before) = (await StoredItems(platine), await StoredItems(b2));

        async Task Refused(string expected, int first, int second, params SaveItemMove[] moves)
        {
            var result = await _inventory.TransferBetweenSavesAsync("sacha", first, second, moves);
            Assert.False(result.Ok);
            Assert.Contains(expected, result.Message);
        }
        await Refused("deux sauvegardes différentes", platine, platine, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, Potion, 1));
        await Refused("n'existe plus", platine, someoneElses, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, Potion, 1));
        await Refused("Glisse au moins un objet", platine, b2);
        await Refused("négatives", platine, b2, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, Potion, -1));
        await Refused("autre sauvegarde", platine, b2, new SaveItemMove(someoneElses, BagPlace.Bag, BagPlace.Bag, PokeBall, 1));
        // Une Plume Santé n'existe pas en Platine : la Potion, qui pouvait passer, ne passe pas non plus.
        await Refused("n'existe pas dans Platine", platine, b2,
            new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, Potion, 1), new SaveItemMove(b2, BagPlace.Bag, BagPlace.Bag, HealthFeather, 1));
        await Refused("aucune CT ni DT", platine, b2, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, FocusPunchTM, 1));
        await Refused("accepte 1 au plus", platine, b2, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, ToxicTM, 2));
        await Refused("ne contient que", platine, b2, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Bag, Potion, 11));
        await Refused("n'a pas de PC", platine, b2, new SaveItemMove(platine, BagPlace.Bag, BagPlace.Pc, Potion, 1));
        // Noir 2 ne fait que recevoir dans un PC qu'elle n'a pas (navigateur modifié) ; des quantités toutes à 0.
        Assert.Equal(new ItemTransferResult(false, "« Jeu de génération 5 — Ludo » n'a pas de PC d'objets."),
            await _inventory.TransferBetweenSavesAsync("sacha", platine, b2, [new(platine, BagPlace.Bag, BagPlace.Pc, Potion, 1)]));
        Assert.Equal(new ItemTransferResult(false, "Glisse au moins un objet d'une sauvegarde à l'autre."),
            await _inventory.TransferBetweenSavesAsync("sacha", platine, b2, [new(platine, BagPlace.Bag, BagPlace.Bag, Potion, 0)]));

        Assert.Equal(platineBefore, await StoredItems(platine));
        Assert.Equal(b2Before, await StoredItems(b2));
        Assert.Empty(await _inventory.ListOperationsAsync("sacha"));
        Assert.All(await _saves.ListAsync("sacha"), s => Assert.False(s.ModifiedOnServer));
    }

    [Fact]
    public async Task TransferBetweenSaves_RefusesTheSaveOfAnotherPlayer_EvenWithOnlyOneOfHisOwn()
    {
        // Une seule sauvegarde à lui, une à Ondine : deux sauvegardes trouvées si le propriétaire n'était pas vérifié.
        var mine = await Store(items: [(PokeBall, 3)]);
        var hers = await Store(owner: "ondine", ot: "Ondine", items: [(PokeBall, 5)]);

        var result = await _inventory.TransferBetweenSavesAsync("sacha", mine, hers, [new(mine, BagPlace.Bag, BagPlace.Bag, PokeBall, 2)]);

        Assert.False(result.Ok);
        Assert.Equal("Une des deux sauvegardes n'existe plus.", result.Message);
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 5 }, await StoredItems(hers));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 3 }, await StoredItems(mine));
    }

    [Fact]
    public async Task TransferBetweenSaves_ReachesThePcOfFirstGenerationGames()
    {
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", RedFile(bag: [(20, 3)], pc: [(20, 2), (40, 4)]))).Ok); // Potion ; Potion, Super Bonbon
        var red = (await _saves.ListAsync("sacha")).Single().Id;
        var b2 = await Store(items: [(PokeBall, 3)]);

        var result = await _inventory.TransferBetweenSavesAsync("sacha", red, b2,
        [
            new(red, BagPlace.Pc, BagPlace.Bag, RareCandy, 4),
            new(red, BagPlace.Bag, BagPlace.Bag, Potion, 1),
            new(b2, BagPlace.Bag, BagPlace.Pc, PokeBall, 2),
        ]);
        Assert.True(result.Ok, result.Message);

        var source = (await _inventory.ListItemSourcesAsync("sacha")).Single(s => s.SaveId == red);
        Assert.Equal(new[] { (PokeBall, 2), (Potion, 2) }, source.PcItems!.Select(i => (i.ItemId, i.Count)).Order());
        Assert.Equal(2, source.CountIn(Potion, BagPlace.Bag));
        Assert.Same(source.PcCapacity, source.CapacityIn(BagPlace.Pc));
        Assert.Equal(new Dictionary<int, int> { [PokeBall] = 1, [RareCandy] = 4, [Potion] = 1 }, await StoredItems(b2));
        // L'endroit est précisé pour Rouge, qui a un PC : le sac d'abord.
        var line = (await _inventory.ListOperationsAsync("sacha")).Single(o => o.SaveFileName == "rouge.sav");
        Assert.Equal("Envoyé à Jeu de génération 5 — Ludo : 1 × Potion (sac), 4 × Super Bonbon (PC) · Reçu : 2 × Poké Ball (PC)", line.Details);
    }

    public void Dispose() => _db.Dispose();
}
