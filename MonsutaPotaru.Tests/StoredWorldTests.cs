using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Mondes Minecraft (All the Mons) dans « Mes sauvegardes » : identité (joueur + graine), temps de jeu, mise à jour du
/// même monde seulement, fichier rendu (dossier pokemon seul), dépôt et retrait sur le serveur (règle anti-copie), et aucune
/// fonction des jeux (3DS, inventaire, living dex, complétion, échanges, GTS).
/// </summary>
public sealed class StoredWorldTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;

    public StoredWorldTests()
    {
        _db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : les mondes seraient refusés
        _saves = _db.StoredSaves();
    }

    public void Dispose() => _db.Dispose();

    private async Task<StoredSaveInfo> StoreWorld(params CobblemonPokemon[] pc)
    {
        var result = await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World(pc));
        Assert.True(result.Ok, result.Message);
        return (await _saves.ListAsync("sacha")).Single(s => s.IsMinecraft);
    }

    [Fact]
    public async Task Add_StoresTheWorld_ThenGivesBackOnlyThePokemonFolder()
    {
        var result = await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("eevee", 1)));
        Assert.True(result.Ok, result.Message);
        Assert.Equal("Monde « Kantalia » stocké : 2 Pokémon ajoutés à ta collection.", result.Message);

        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.True(info.IsMinecraft);
        Assert.Equal("All the Mons — Kantalia", info.Label);
        Assert.Equal("", info.TrainerId);
        Assert.Equal(29598 / 20, info.PlayTimeSeconds);
        Assert.Equal(2, info.PokemonCount);

        // Dans « Ma collection », en lecture seule, avec leur place
        var bank = _db.Bank();
        var items = await bank.GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Save(info.Id));
        Assert.All(items, i => Assert.True(i.IsMinecraft));
        Assert.Equal(["Équipe 1", "Boîte 1, case 1"], items.OrderBy(i => i.Location!.Length).Select(i => i.Location));
        await using (var db = _db.NewContext())
        {
            Assert.Equal("sacha", (await db.BankPokemon.SingleAsync(p => p.Location == "Équipe 1")).OriginalTrainer);
            // Seuls les fichiers utiles sont gardés sur le serveur
            var stored = await db.StoredSaves.SingleAsync();
            Assert.Equal(CobblemonTests.Unzip(CobblemonTests.RealZip()).Keys.Order(), CobblemonTests.Unzip(stored.Data).Keys.Order());
            Assert.Equal(0, stored.Generation);
        }

        // Téléchargement : le dossier pokemon seul, level.dat et stats restent ceux du jeu
        var (fileName, data) = (await _saves.DownloadAsync("sacha", info.Id))!.Value;
        Assert.Equal("Kantalia.zip", fileName);
        Assert.All(CobblemonTests.Unzip(data).Keys, k => Assert.StartsWith("pokemon/", k));

        // Une seule fois sur tout le serveur
        Assert.Equal(StoreStatus.AlreadyStored, (await _saves.AddAsync("sacha", "copie.zip", CobblemonTests.World())).Status);
        Assert.Equal(StoredSaveService.OtherAccountMessage, (await _saves.AddAsync("ondine", "copie.zip", CobblemonTests.World())).Message);
        // Un autre monde du même joueur (autre graine) est un autre monde
        Assert.Equal(StoreStatus.Duplicate, (await _saves.AddAsync("sacha", "autre.zip", CobblemonTests.WorldVariant(seed: 42))).Status); // mêmes Pokémon

        // Suppression : le dossier pokemon est rendu, les Pokémon quittent la collection
        var deleted = (await _saves.DeleteAsync("sacha", info.Id))!.Value;
        Assert.All(CobblemonTests.Unzip(deleted.Data).Keys, k => Assert.StartsWith("pokemon/", k));
        Assert.Empty(await _saves.ListAsync("sacha"));
        Assert.Equal(0, await bank.CountAsync("sacha"));
        Assert.Contains(Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha")), f => f.EndsWith("_Kantalia_stockee-supprimee.zip"));
    }

    [Fact]
    public async Task Add_NeedsLevelDatAndStats_AndRoom()
    {
        Assert.Equal(CobblemonSave.NoLevelMessage, (await _saves.AddAsync("sacha", "w.zip", CobblemonTests.WorldVariant(withoutLevel: true))).Message);
        Assert.Equal(CobblemonSave.NoStatsMessage, (await _saves.AddAsync("sacha", "w.zip", CobblemonTests.WorldVariant(withoutStats: true))).Message);
        Assert.Contains("Zip illisible", (await _saves.AddAsync("sacha", "w.zip", [(byte)'P', (byte)'K', 3, 4, 9])).Message);

        await using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == "sacha").ExecuteUpdateAsync(u => u.SetProperty(x => x.CollectionLimit, 1));
        Assert.Equal(StoreStatus.CollectionFull, (await _saves.AddAsync("sacha", "w.zip", CobblemonTests.World(CobblemonTests.Mon("eevee", 1)))).Status);
        Assert.Empty(await _saves.ListAsync("sacha"));
    }

    /// <summary>
    /// Un deuxième PC caché dans le zip : le contrôle de la taille de la collection ne verrait que le premier, et l'autre
    /// entrerait à la première validation dans « Transfert ».
    /// </summary>
    [Fact]
    public async Task Add_RefusesASecondHiddenPc()
    {
        await using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == "sacha").ExecuteUpdateAsync(u => u.SetProperty(x => x.CollectionLimit, 1));
        var full = CobblemonTests.Unzip(CobblemonTests.World(CobblemonTests.Mon("eevee", 1), CobblemonTests.Mon("mewtwo", 2)));
        var zip = CobblemonTests.Zip([.. CobblemonTests.Unzip(CobblemonTests.RealZip()).Select(f => (f.Key, f.Value)),
            ($"pokemon/pcstore/00/{CobblemonTests.Player}.dat", full[$"pokemon/pcstore/65/{CobblemonTests.Player}.dat"])]);

        var result = await _saves.AddAsync("sacha", "w.zip", zip);
        Assert.Equal(StoreStatus.Invalid, result.Status);
        Assert.Contains("plusieurs fichiers", result.Message);
        Assert.Empty(await _saves.ListAsync("sacha"));
    }

    [Fact]
    public async Task Add_RefusesAnOldCopy()
    {
        // Le Feunnec est déposé dans le stockage interne : le monde d'avant le dépôt est une vieille copie
        var session = await _db.OpenStoredAsync("sacha", "w.zip", CobblemonTests.World());
        Assert.True(session.TryDeposit(0, 0, out _));
        await _db.Bank().CommitAsync("sacha", session);
        await _saves.DeleteAsync("sacha", session.StoredSaveId!.Value);
        var refused = await _saves.AddAsync("sacha", "w.zip", CobblemonTests.World());
        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("Feunnec", refused.Message);
    }

    [Fact]
    public async Task Update_SameWorldOnly_WithMorePlayTime()
    {
        var info = await StoreWorld();
        var newer = await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip",
            CobblemonTests.WorldVariant(playTimeSeconds: 5000, pc: [CobblemonTests.Mon("eevee", 1)]));
        Assert.True(newer.Ok, newer.Message);
        info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal((5000, 2), (info.PlayTimeSeconds, info.PokemonCount));
        Assert.Contains(Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha")), f => f.EndsWith("_Kantalia_stockee-remplacee.zip"));

        // Moins de temps de jeu : confirmation
        var older = CobblemonTests.WorldVariant(playTimeSeconds: 10);
        var asked = await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip", older);
        Assert.Equal((StoreStatus.OlderPlayTime, 5000, 10), (asked.Status, asked.OldPlayTime, asked.NewPlayTime));
        Assert.True((await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip", older, acceptOlder: true)).Ok);

        // Autre monde, jeu, fichiers manquants, sauvegarde absente
        Assert.Contains("pas le même monde", (await _saves.UpdateAsync("sacha", info.Id, "x.zip", CobblemonTests.WorldVariant(seed: 1))).Message);
        Assert.Contains("pas ce monde Minecraft", (await _saves.UpdateAsync("sacha", info.Id, "noir2.sav", SaveSessionTests.CreateBw2Save())).Message);
        Assert.Equal(CobblemonSave.NoStatsMessage, (await _saves.UpdateAsync("sacha", info.Id, "x.zip", CobblemonTests.WorldVariant(withoutStats: true))).Message);
        Assert.Equal(StoreStatus.NotFound, (await _saves.UpdateAsync("ondine", info.Id, "x.zip", CobblemonTests.World())).Status);

        // Une sauvegarde de jeu ne se remplace pas par un monde
        Assert.True((await _saves.AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save())).Ok);
        var game = (await _saves.ListAsync("sacha")).Single(s => !s.IsMinecraft);
        Assert.Contains("monde Minecraft, pas cette partie", (await _saves.UpdateAsync("sacha", game.Id, "x.zip", CobblemonTests.World())).Message);

        // Collection trop petite pour la nouvelle version
        await using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == "sacha").ExecuteUpdateAsync(u => u.SetProperty(x => x.CollectionLimit, 2));
        var full = await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip",
            CobblemonTests.WorldVariant(playTimeSeconds: 6000, pc: [CobblemonTests.Mon("eevee", 1), CobblemonTests.Mon("pikachu", 2)]));
        Assert.Equal(StoreStatus.CollectionFull, full.Status);
    }

    [Fact]
    public async Task DepositOnTheServer_ThenOnlyTheReturnedPokemonFolderIsAccepted()
    {
        var session = await _db.OpenStoredAsync("sacha", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("eevee", 1)));
        var id = session.StoredSaveId!.Value;
        Assert.True(session.TryDeposit(0, 0, out _)); // le Feunnec
        await _db.Bank().CommitAsync("sacha", session);
        var returned = CobblemonTests.InWorld(session.Write()); // le joueur décompresse le dossier pokemon dans son monde

        // Pas encore téléchargé : refusé, même le bon monde
        var notDownloaded = await _saves.UpdateAsync("sacha", id, "Kantalia.zip", returned);
        Assert.Equal(StoreStatus.ModifiedOnServer, notDownloaded.Status);
        Assert.StartsWith("Un dépôt ou retrait de Pokémon a modifié cette sauvegarde", notDownloaded.Message);
        var download = (await _saves.DownloadAsync("sacha", id))!.Value.Data;

        // Même temps de jeu : seulement avec les Pokémon rendus (l'Évoli seul), pas avec un autre Pokémon en plus
        var world = CobblemonSave.TryRead(CobblemonTests.InWorld(download), out _)!;
        world.Set(1, 5, CobblemonTests.Mon("pikachu", 2));
        var otherPokemon = world.Bundle();
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.UpdateAsync("sacha", id, "Kantalia.zip", otherPokemon)).Status);
        Assert.Equal(StoreStatus.Duplicate, (await _saves.UpdateAsync("sacha", id, "Kantalia.zip", CobblemonTests.World())).Status);
        Assert.True((await _saves.UpdateAsync("sacha", id, "Kantalia.zip", CobblemonTests.InWorld(download))).Ok);

        // Supprimé puis renvoyé : même règle
        Assert.NotNull(await _saves.DeleteAsync("sacha", id));
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.AddAsync("sacha", "Kantalia.zip", otherPokemon)).Status);
        Assert.True((await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.InWorld(download))).Ok);
        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.False(info.MustDownloadBeforeUpdate); // c'est la version rendue par le serveur

        // Plus de temps de jeu : accepté, et la trace « modifiée sur le serveur » est levée
        var played = CobblemonTests.Unzip(CobblemonTests.InWorld(download));
        played[$"stats/{CobblemonTests.Player}.json"] = System.Text.Encoding.UTF8.GetBytes(
            "{\"stats\":{\"minecraft:custom\":{\"minecraft:play_time\":200000}},\"DataVersion\":3955}");
        Assert.True((await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip", CobblemonTests.Zip([.. played.Select(f => (f.Key, f.Value))]))).Ok);
        Assert.False(Assert.Single(await _saves.ListAsync("sacha")).ModifiedOnServer);
    }

    /// <summary>Un Pokémon qui porte ces octets en plus (l'objet tenu garde son contenu : un sac d'un mod, par exemple).</summary>
    private static CobblemonPokemon HeavyMon(int bytes) =>
        CobblemonTests.Mon("eevee", 1, n => n["contenu"] = new NbtArray(NbtType.ByteArray, new sbyte[bytes]));

    [Fact]
    public async Task Upload_RefusesAPokemonFarHeavierThanTheGameWrites()
    {
        // Gardé tel quel en base, sans compression : quelques Ko de zip y écriraient des Mo.
        const string Refusal = "Un Pokémon de ce monde est trop gros pour être gardé (Boîte 1, case 1). S'il tient un objet rempli (un sac, par exemple), vide-le dans le jeu, puis renvoie le monde.";
        var heavy = CobblemonTests.World(HeavyMon(CobblemonPokemon.MaxBytes));

        var added = await _saves.AddAsync("sacha", "Kantalia.zip", heavy);
        Assert.Equal((StoreStatus.Invalid, Refusal), (added.Status, added.Message));
        Assert.Empty(await _saves.ListAsync("sacha"));

        // De même pour la mise à jour : la version stockée reste
        var info = await StoreWorld(CobblemonTests.Mon("eevee", 1));
        var updated = await _saves.UpdateAsync("sacha", info.Id, "Kantalia.zip", heavy);
        Assert.Equal((StoreStatus.Invalid, Refusal), (updated.Status, updated.Message));
        await using var db = _db.NewContext();
        Assert.Equal(2, await db.BankPokemon.CountAsync());
        Assert.All(await db.BankPokemon.ToListAsync(), p => Assert.True(p.Data.Length < 2000, $"{p.Data.Length} octets"));
    }

    [Fact]
    public async Task Upload_AcceptsAPokemonHoldingAFilledItem()
    {
        var info = await StoreWorld(HeavyMon(20_000)); // quinze fois un Pokémon ordinaire
        Assert.Equal(2, info.PokemonCount);
    }

    [Fact]
    public async Task Upload_ShortensAnEndlessBoxName()
    {
        // Le nom d'une boîte est recopié dans la place de chacun de ses Pokémon.
        var files = CobblemonTests.Unzip(CobblemonTests.World(CobblemonTests.Mon("eevee", 1)));
        var path = files.Keys.Single(k => k.Contains("pcstore") && k.EndsWith(".dat"));
        var pc = Nbt.Read(files[path]);
        pc.Compound("Box0")!["BoxName"] = CobblemonTests.Text(new string('a', 49) + "😀" + new string('b', 60_000));
        files[path] = Nbt.Write(pc, gzip: true);

        var result = await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.Zip([.. files.Select(f => (f.Key, f.Value))]));

        Assert.True(result.Ok, result.Message);
        await using var db = _db.NewContext();
        Assert.Equal(new string('a', 49) + "…, case 1", (await db.BankPokemon.SingleAsync(p => p.Location != "Équipe 1")).Location); // l'émoji n'est pas coupé en deux
        // Le nom reste entier dans le fichier du joueur
        var stored = CobblemonTests.Unzip((await db.StoredSaves.SingleAsync()).Data);
        Assert.Equal(60_051, Nbt.Read(stored[path]).Compound("Box0")!.String("BoxName")!.Length);
    }

    [Fact]
    public async Task StoredWorld_StaysOutOfGameFeatures()
    {
        Assert.True((await _saves.AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save())).Ok);
        var world = await StoreWorld();

        // Living dex et complétion : seulement ceux d'All the Mons
        var dexes = new LivingDexService(_db.Factory, NullLogger<LivingDexService>.Instance);
        Assert.Equal([LivingDexGame.AllTheMons], (await dexes.ListCandidatesAsync("sacha")).Single(c => c.SaveId == world.Id).Games);
        Assert.False((await dexes.CreateAsync("sacha", world.Id, LivingDexGame.Global)).Ok);
        var completions = new CompletionService(_db.Factory, NullLogger<CompletionService>.Instance);
        Assert.Equal([LivingDexGame.AllTheMons], (await completions.ListCandidatesAsync("sacha")).Single(c => c.SaveId == world.Id).Games);
        Assert.False((await completions.CreateAsync("sacha", world.Id, LivingDexGame.Black2)).Ok);

        // Inventaire : ni argent ni objets à lire
        var inventory = _db.Inventory();
        Assert.DoesNotContain((await inventory.MoneyAsync("sacha")).Saves, s => s.SaveId == world.Id);
        Assert.DoesNotContain(await inventory.ListItemSourcesAsync("sacha"), s => s.SaveId == world.Id);
        Assert.Equal("Impossible de lire cette sauvegarde.", (await _db.PayAsync("sacha", world.Id, 100)).Error);

        // Échange interne : absent
        Assert.DoesNotContain(await _db.Trades().InternalSavesAsync("sacha"), s => s.Save.Id == world.Id);

        // 3DS : jamais envoyé à une console
        var sync = _db.Sync();
        var code = await sync.CreatePairingCodeAsync("sacha");
        var link = await sync.LinkAsync(code.Code, "3DS");
        var caller = (await sync.AuthenticateAsync(link.Token))!;
        var entries = await sync.ListForDeviceAsync(caller);
        Assert.Single(entries);
        Assert.DoesNotContain(entries, e => e.Id == world.Id);

        // GTS : ses Pokémon ne partent pas
        var item = (await _db.Bank().GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Save(world.Id))).Single();
        Assert.Equal(GtsService.MinecraftRefusal, GtsService.PickProblem(item));
        Assert.Null(await _db.Gts().DepositChoiceAsync("sacha", item.Id));
    }
}
