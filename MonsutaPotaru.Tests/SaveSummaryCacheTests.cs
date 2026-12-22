using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Pages qui montrent toutes les sauvegardes d'un compte (échanges, living dex, inventaire, 3DS, GTS, complétion) : les
/// fichiers (50 par compte, jusqu'à 8 Mo) sont lus un par un, et une seule fois par version.
/// </summary>
public sealed class SaveSummaryCacheTests : IDisposable
{
    private const ushort Pikachu = 25, Kadabra = 64;

    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;
    private readonly List<string> _reads = [];

    public SaveSummaryCacheTests() => _saves = _db.StoredSaves();

    public void Dispose() => _db.Dispose();

    private async Task<int> Store(string owner, string file, byte[] data)
    {
        var result = await _saves.AddAsync(owner, file, data);
        Assert.True(result.Ok, result.Message);
        return _db.StoredSaveId(owner, file);
    }

    /// <summary>Trois parties de Noire 2 chez Sacha.</summary>
    private async Task StoreThree()
    {
        for (ushort i = 1; i <= 3; i++)
            await Store("sacha", $"partie-{i}.sav", TradeServiceTests.Bw2($"Sacha{i}", i, [Pikachu], Kadabra));
    }

    /// <summary>Lectures qui rapportent le fichier d'une sauvegarde stockée depuis le dernier appel.</summary>
    private List<string> FileReads()
    {
        var files = _reads.Where(r => r.Contains("\"Data\"") && r.Contains("\"StoredSaves\"")).ToList();
        _reads.Clear();
        return files;
    }

    /// <summary>
    /// Une page affichée deux fois : la première lit <paramref name="files"/> fichiers, un par lecture ; la seconde aucun.
    /// Rend ce qu'affiche la première, puis la seconde.
    /// </summary>
    private async Task<(T First, T Second)> ShownTwice<T>(int files, Func<Task<T>> page)
    {
        _reads.Clear();
        var first = await page();
        var reads = FileReads();
        Assert.Equal(files, reads.Count);
        Assert.All(reads, r => Assert.Contains("\"Id\" = ", r));
        var second = await page();
        Assert.Empty(FileReads());
        return (first, second);
    }

    private TestDatabase.ReadRecorder Recorder => new(_reads);

    [Fact]
    public async Task InternalTrade_ReadsEachFileOnce()
    {
        await StoreThree();
        var trades = _db.Trades(Recorder);

        var (first, second) = await ShownTwice(3, () => trades.InternalSavesAsync("sacha"));

        Assert.All(first, s => Assert.Equal(2, s.Partners.Count));
        Assert.Equal(first.SelectMany(s => s.Partners), second.SelectMany(s => s.Partners));
    }

    [Fact]
    public async Task PublicTrade_ReadsEachFileOnce()
    {
        await StoreThree();
        var trades = _db.Trades(Recorder);

        var (first, second) = await ShownTwice(3, () => trades.PublicSavesAsync("sacha"));

        Assert.Equal(["partie-1.sav", "partie-2.sav", "partie-3.sav"], first.Select(s => s.Save.FileName));
        Assert.Equal(first.Select(s => s.Family), second.Select(s => s.Family));
    }

    [Fact]
    public async Task FriendTrade_ReadsEachFileOnce_OnBothSides()
    {
        await StoreThree();
        await Store("ondine", "ondine.sav", TradeServiceTests.Bw2("Ondine", 9, [Pikachu], Kadabra));
        await using (var db = _db.NewContext())
        {
            db.Friendships.AddRange(new Friendship { UserId = "sacha", FriendId = "ondine" }, new Friendship { UserId = "ondine", FriendId = "sacha" });
            await db.SaveChangesAsync();
        }
        var trades = _db.Trades(Recorder);

        var (first, second) = await ShownTwice(4, () => trades.SavePairsAsync("sacha", "ondine"));

        Assert.Equal(3, first.Count);
        Assert.Equal(first.Select(p => (p.Mine.Id, p.Theirs.Id)), second.Select(p => (p.Mine.Id, p.Theirs.Id)));
    }

    [Fact]
    public async Task LivingDexCandidates_ReadEachFileOnce_WhateverTheKind_AndNeverAWorld()
    {
        await StoreThree();
        _db.OpenAllTheMons();
        await Store("sacha", "monde.zip", CobblemonTests.World());
        var dexes = new LivingDexService(_db.Recording(_reads), NullLogger<LivingDexService>.Instance);

        var (first, second) = await ShownTwice(3, () => dexes.ListCandidatesAsync("sacha"));
        var shiny = await dexes.ListCandidatesAsync("sacha", shiny: true); // « Chromatique »

        Assert.Empty(FileReads());
        Assert.Equal(4, first.Count);
        Assert.Equal(first.Select(c => (c.SaveId, c.Label)), second.Select(c => (c.SaveId, c.Label)));
        Assert.Equal([LivingDexGame.Black2, LivingDexGame.White2], first[0].Games);
        Assert.Equal(3, shiny.Count);
    }

    [Fact]
    public async Task CompletionCandidates_ReadEachFileOnce()
    {
        await StoreThree();
        var completions = new CompletionService(_db.Recording(_reads), NullLogger<CompletionService>.Instance);

        var (first, second) = await ShownTwice(3, () => completions.ListCandidatesAsync("sacha"));

        Assert.Equal(3, first.Count);
        Assert.Equal(first.Select(c => c.SaveId), second.Select(c => c.SaveId));
        Assert.Equal(first[0].Games, second[0].Games);
    }

    [Fact]
    public async Task Inventory_ReadsEachFileOnce_AndAgainAfterATransfer()
    {
        const int pokeBall = 4;
        var from = await Store("sacha", "avec.sav", Bag(1, pokeBall, 5));
        var to = await Store("sacha", "sans.sav", Bag(2, pokeBall, 0));
        var inventory = _db.Inventory(Recorder);
        int Count(List<ItemSource> sources, int saveId) => sources.Single(s => s.SaveId == saveId).CountOf(pokeBall);

        var (first, second) = await ShownTwice(2, () => inventory.ListItemSourcesAsync("sacha"));
        Assert.Equal((5, 0), (Count(first, from), Count(first, to)));
        Assert.Equal((5, 0), (Count(second, from), Count(second, to)));

        // Le transfert écrit une nouvelle version des deux fichiers : relus, une fois.
        var moved = await inventory.TransferBetweenSavesAsync("sacha", from, to, [new(from, BagPlace.Bag, BagPlace.Bag, pokeBall, 2)]);
        Assert.True(moved.Ok, moved.Message);
        var (after, _) = await ShownTwice(2, () => inventory.ListItemSourcesAsync("sacha"));
        Assert.Equal((3, 2), (Count(after, from), Count(after, to)));
    }

    [Fact]
    public async Task Inventory_DoesNotRead_ForAVisitor_TheSaveOfAnInsultingTrainer()
    {
        var blocked = await Store("sacha", "cachee.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra));
        await using (var db = _db.NewContext())
            await db.StoredSaves.Where(s => s.Id == blocked).ExecuteUpdateAsync(u => u.SetProperty(s => s.TrainerName, "Connard"));
        var inventory = _db.Inventory(Recorder);

        Assert.Empty(await inventory.ListItemSourcesAsync("sacha", forVisitor: true));

        Assert.Empty(FileReads());
    }

    [Fact]
    public async Task ConsoleList_ReadsEachFileOnce_AndGivesTheNewHashAfterAnUpdate()
    {
        await StoreThree();
        var sync = _db.Sync(factory: _db.Recording(_reads));
        var code = await sync.CreatePairingCodeAsync("sacha");
        var console = (await sync.AuthenticateAsync((await sync.LinkAsync(code.Code, "3DS")).Token))!;

        var (first, second) = await ShownTwice(3, () => sync.ListForDeviceAsync(console));
        Assert.Equal(first.Select(s => (s.Id, s.Hash, s.Console, s.Family)), second.Select(s => (s.Id, s.Hash, s.Console, s.Family)));
        Assert.All(first, s => Assert.Equal("ds", s.Console));

        // Une partie mise à jour : elle seule est relue, avec l'empreinte de son nouveau fichier (la console s'y fie).
        await _db.SetMoneyAsync("sacha", 10); // une quatrième
        var purse = _db.StoredSaveId("sacha", "bourse-sacha.sav");
        await sync.ListForDeviceAsync(console);
        Assert.Single(FileReads());
        Assert.Null((await _db.PayAsync("sacha", purse, 4)).Error);
        _reads.Clear();
        var entry = (await sync.ListForDeviceAsync(console)).Single(s => s.Id == purse);
        Assert.Single(FileReads());
        Assert.Equal(SaveModification.Hash(_db.StoredData(purse)), entry.Hash);
    }

    [Fact]
    public async Task GtsSearch_ReadsEachFileOnce()
    {
        await StoreThree();
        var offered = await Store("ondine", "ondine.sav", TradeServiceTests.Bw2("Ondine", 9, [Pikachu], 120));
        await using (var db = _db.NewContext())
        {
            var bankId = await db.BankPokemon.Where(p => p.StoredSaveId == offered && p.Species == 120).Select(p => p.Id).SingleAsync();
            var deposit = await _db.Gts().DepositAsync("ondine", bankId, [new GtsWanted(Kadabra)]);
            Assert.True(deposit.Ok, deposit.Message);
        }
        var gts = _db.Gts(factory: _db.Recording(_reads));

        var (first, second) = await ShownTwice(3, () => gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: false));

        Assert.True(Assert.Single(first).Owned);
        Assert.True(Assert.Single(second).Owned);
    }

    private static byte[] RealSave(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    /// <summary>Complétions de trois vraies parties de Sacha.</summary>
    private async Task CreateCompletions(CompletionService completions)
    {
        foreach (var (file, game) in new[] { ("rouge.sav", LivingDexGame.Red), ("argent.sav", LivingDexGame.Silver), ("noire-2.sav", LivingDexGame.Black2) })
        {
            var created = await completions.CreateAsync("sacha", await Store("sacha", file, RealSave(file)), game);
            Assert.True(created.Ok, created.Message);
        }
    }

    [Fact]
    public async Task CompletionList_ReadsEachFileOnce_WithTheProgressOfEachPage()
    {
        var completions = new CompletionService(_db.Recording(_reads), NullLogger<CompletionService>.Instance);
        await CreateCompletions(completions);

        var (first, second) = await ShownTwice(3, () => completions.ListAsync("sacha"));

        Assert.Equal(3, first.Count);
        foreach (var (summary, again) in first.Zip(second))
        {
            var page = (await completions.GetAsync("sacha", summary.Id))!.Progress; // lue dans la sauvegarde
            Assert.True(page.Tenths > 0);
            Assert.Equal(page.Sections, summary.Progress.Sections);
            Assert.Equal(page.Sections, again.Progress.Sections);
        }
    }

    [Fact]
    public async Task CompletionList_FollowsAnotherGame_OnTheSameSave()
    {
        var completions = new CompletionService(_db.Factory, NullLogger<CompletionService>.Instance);
        var red = await Store("sacha", "rouge.sav", RealSave("rouge.sav"));
        foreach (var game in new[] { LivingDexGame.Red, LivingDexGame.Blue }) // proposée pour les deux jeux
        {
            var id = (await completions.CreateAsync("sacha", red, game)).Id!.Value;
            var shown = Assert.Single(await completions.ListAsync("sacha"));
            Assert.Equal(game, shown.Game.Game);
            Assert.Equal((await completions.GetAsync("sacha", id))!.Progress.Sections, shown.Progress.Sections);
            Assert.True(await completions.DeleteAsync("sacha", id));
        }
    }

    [Fact]
    public async Task CompletionStatistics_ReadEachFileOnce()
    {
        var factory = _db.Recording(_reads);
        var completions = new CompletionService(factory, NullLogger<CompletionService>.Instance);
        await CreateCompletions(completions);
        var stats = new StatisticsService(factory, new LivingDexService(factory, NullLogger<LivingDexService>.Instance),
            new RibbonService(factory, NullLogger<RibbonService>.Instance), completions);

        var (first, second) = await ShownTwice(3, () => stats.CompletionsAsync("sacha"));

        Assert.Equal(first.Sections, second.Sections);
        Assert.Contains(first.Sections, s => s.Section == CompletionSection.Story);
    }

    /// <summary>Un Pokémon du stockage interne de Sacha, déposé sur la GTS puis repris : il est dans sa boîte de réception.</summary>
    private async Task<int> Receive(ushort species, int index)
    {
        int bankId;
        await using (var db = _db.NewContext())
        {
            var entry = BankService.CreateEntry(new PokemonInfo(), SaveSessionTests.CreatePk5(species, 30, "Sacha", index), "sacha", DateTime.UtcNow);
            db.BankPokemon.Add(entry);
            await db.SaveChangesAsync();
            bankId = entry.Id;
        }
        var gts = _db.Gts();
        Assert.True((await gts.DepositAsync("sacha", bankId, [new GtsWanted(Pikachu)])).Ok);
        var offer = (await gts.MyOffersAsync("sacha")).Single().Id;
        Assert.True((await gts.CancelAsync("sacha", offer)).Ok);
        return offer;
    }

    [Fact]
    public async Task GtsInbox_ReadsEachFileOnce_ThenOnlyForWhatArrivesOrChanges()
    {
        await StoreThree();
        var staryu = await Receive(120, 50);
        var gts = _db.Gts(factory: _db.Recording(_reads));
        List<int> Destinations(List<GtsInboxItem> inbox, int item) => [.. inbox.Single(i => i.Id == item).Saves.Select(s => s.SaveId)];
        List<int> all = [.. Enumerable.Range(1, 3).Select(i => _db.StoredSaveId("sacha", $"partie-{i}.sav"))];

        var (first, second) = await ShownTwice(3, () => gts.InboxAsync("sacha"));
        Assert.Equal(all, Destinations(first, staryu));
        Assert.Equal(all, Destinations(second, staryu));

        // Un second Pokémon arrive : ses réponses manquent, celles du premier restent.
        var machoke = await Receive(67, 51);
        var (both, _) = await ShownTwice(3, () => gts.InboxAsync("sacha"));
        Assert.Equal(all, Destinations(both, staryu));
        Assert.Equal(all, Destinations(both, machoke));

        // Récupéré dans la première partie : elle seule a changé.
        Assert.True((await gts.RetrieveAsync("sacha", machoke, all[0])).Ok);
        var (left, _) = await ShownTwice(1, () => gts.InboxAsync("sacha"));
        Assert.Equal(all, Destinations(left, staryu));
    }

    [Fact]
    public async Task GtsInbox_DoesNotOffer_ASaveWithoutAFreeSlot()
    {
        var sav = new PKHeX.Core.SAV5B2W2 { OT = "Plein", TID16 = 7, SID16 = 1, PlayedHours = 1 };
        for (int i = 0; i < sav.BoxCount * sav.BoxSlotCount; i++)
            sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(Pikachu, 5, "Plein", 100 + i), i / sav.BoxSlotCount, i % sav.BoxSlotCount);
        var full = await Store("sacha", "pleine.sav", sav.Write().ToArray());
        var free = await Store("sacha", "libre.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra));
        await Receive(120, 50);
        var gts = _db.Gts();

        Assert.Equal([free], Assert.Single(await gts.InboxAsync("sacha")).Saves.Select(s => s.SaveId));

        // Une case se libère : proposée au prochain affichage.
        await using (var db = _db.NewContext())
        {
            var save = await db.StoredSaves.SingleAsync(s => s.Id == full);
            sav.SetBoxSlotAtIndex(sav.BlankPKM, 0, 0);
            (save.Data, save.Version) = (sav.Write().ToArray(), save.Version + 1);
            await db.SaveChangesAsync();
        }
        Assert.Equal([full, free], Assert.Single(await gts.InboxAsync("sacha")).Saves.Select(s => s.SaveId));
    }

    [Fact]
    public async Task GtsCandidates_ReadOnlyTheSavesThatHaveOne_OncePerOffer()
    {
        await StoreThree();
        await Store("sacha", "sans.sav", TradeServiceTests.Bw2("Sans", 8, [Pikachu]));
        await Store("ondine", "ondine.sav", TradeServiceTests.Bw2("Ondine", 9, [Pikachu], 120, 67));
        List<int> offers = [];
        foreach (ushort species in new ushort[] { 120, 67 })
        {
            int bankId;
            await using (var db = _db.NewContext())
                bankId = await db.BankPokemon.Where(p => p.OwnerId == "ondine" && p.Species == species).Select(p => p.Id).SingleAsync();
            Assert.True((await _db.Gts().DepositAsync("ondine", bankId, [new GtsWanted(Kadabra)])).Ok);
            await using (var db = _db.NewContext())
                offers.Add(await db.GtsPokemon.MaxAsync(g => g.Id));
        }
        var gts = _db.Gts(factory: _db.Recording(_reads));

        var (first, second) = await ShownTwice(3, () => gts.CandidatesAsync("sacha", offers[0]));
        Assert.Equal(["partie-1.sav", "partie-2.sav", "partie-3.sav"], first.Select(c => FileOf(c.StoredSaveId!.Value)));
        Assert.All(first, c => Assert.Null(c.Problem));
        Assert.Equal(first.Select(c => (c.BankId, c.Problem)), second.Select(c => (c.BankId, c.Problem)));

        // Une autre offre pose une autre question ; revenir à la première ne relit rien.
        await ShownTwice(3, () => gts.CandidatesAsync("sacha", offers[1]));
        await gts.CandidatesAsync("sacha", offers[0]);
        Assert.Empty(FileReads());

        // Une partie devenue illisible : ses Pokémon ne sont plus proposés, et elle n'est pas relue à chaque affichage.
        await using (var db = _db.NewContext())
            await db.StoredSaves.Where(s => s.FileName == "partie-2.sav")
                .ExecuteUpdateAsync(u => u.SetProperty(s => s.Data, new byte[] { 1, 2, 3 }).SetProperty(s => s.Version, s => s.Version + 1));
        var (left, still) = await ShownTwice(1, () => gts.CandidatesAsync("sacha", offers[0]));
        Assert.Equal(["partie-1.sav", "partie-3.sav"], left.Select(c => FileOf(c.StoredSaveId!.Value)));
        Assert.Equal(left.Select(c => c.BankId), still.Select(c => c.BankId));
    }

    private string FileOf(int saveId)
    {
        using var db = _db.NewContext();
        return db.StoredSaves.Single(s => s.Id == saveId).FileName;
    }

    [Fact]
    public async Task AnUnreadableFile_IsListedOnTheConsole_AndTradesWithNothing()
    {
        await StoreThree();
        var broken = _db.StoredSaveId("sacha", "partie-2.sav");
        await using (var db = _db.NewContext())
            await db.StoredSaves.Where(s => s.Id == broken).ExecuteUpdateAsync(u => u.SetProperty(s => s.Data, new byte[] { 1, 2, 3 }));
        var trades = _db.Trades(Recorder);
        var sync = _db.Sync();
        var code = await sync.CreatePairingCodeAsync("sacha");
        var console = (await sync.AuthenticateAsync((await sync.LinkAsync(code.Code, "3DS")).Token))!;

        // Pas relu à chaque affichage non plus
        var (saves, _) = await ShownTwice(3, () => trades.InternalSavesAsync("sacha"));
        Assert.Equal([1, 0, 1], saves.Select(s => s.Partners.Count));
        Assert.DoesNotContain(await trades.PublicSavesAsync("sacha"), s => s.Save.Id == broken);
        var entry = (await sync.ListForDeviceAsync(console)).Single(s => s.Id == broken);
        Assert.Equal(("autre", "", SaveModification.Hash([1, 2, 3])), (entry.Console, entry.Family, entry.Hash));
    }

    [Fact]
    public async Task Summary_OfADeletedSave_IsNull()
    {
        await using var db = _db.NewContext();
        var cache = new SaveSummaryCache();

        Assert.Null(await cache.SummaryAsync(db, 999, 1));
        Assert.Null(await cache.BagAsync(db, 999, 1));
    }

    [Fact]
    public async Task Caches_ThatShareATurn_ReadOneFileAtATime()
    {
        var turn = new SemaphoreSlim(1, 1);
        var (texts, lists) = (new SaveVersionCache<int, string>(100, turn), new SaveVersionCache<int, List<int>>(100, turn));
        int reading = 0, most = 0, reads = 0;
        async Task<(int, T)?> Read<T>(T value)
        {
            most = Math.Max(most, Interlocked.Increment(ref reading));
            await Task.Delay(5);
            Interlocked.Decrement(ref reading);
            reads++;
            return (1, value);
        }

        await Task.WhenAll(Enumerable.Range(0, 10).SelectMany(id => new Task[]
        {
            Task.Run(() => texts.GetAsync(id, 1, () => Read("texte"))),
            Task.Run(() => lists.GetAsync(id, 1, () => Read(new List<int> { id }))),
        }));

        Assert.Equal((1, 20), (most, reads));
    }

    [Fact]
    public async Task Cache_KeepsTheVersionActuallyRead()
    {
        var cache = new SaveVersionCache<int, string>(10);
        var reads = 0;
        Task<(int, string)?> Read()
        {
            reads++;
            return Task.FromResult<(int, string)?>((2, "nouveau"));
        }

        // La page a vu la version 1 ; le fichier a été écrit avant sa lecture.
        Assert.Equal("nouveau", await cache.GetAsync(7, 1, Read));
        Assert.Equal("nouveau", await cache.GetAsync(7, 2, Read));

        Assert.Equal((1, 1), (reads, cache.Count));
    }

    /// <summary>Partie de Noire 2 avec <paramref name="count"/> objets <paramref name="item"/> dans la poche Objets.</summary>
    private static byte[] Bag(ushort id, int item, int count)
    {
        var sav = new PKHeX.Core.SAV5B2W2 { OT = $"Sac{id}", TID16 = id, SID16 = 1, PlayedHours = 1 };
        if (count > 0)
            SaveSessionTests.GiveItems(sav, (item, count));
        return sav.Write().ToArray();
    }
}
