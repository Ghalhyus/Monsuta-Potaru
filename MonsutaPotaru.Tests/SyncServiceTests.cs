using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Synchronisation 3DS : liaison par code, jeton, envoi des sauvegardes (ajout, mise à jour, refus).</summary>
public sealed class SyncServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly SyncService _sync;
    private readonly StoredSaveService _saves;

    public SyncServiceTests()
    {
        _sync = _db.Sync();
        _saves = _db.StoredSaves();
    }

    private static byte[] Save(int hours = 10, string ot = "Ludo", uint money = 1000, params ushort[] box)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = 12345, SID16 = 54321, PlayedHours = hours, Money = money };
        for (int i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(box[i], 5, ot, i), 0, i); // PID propre à chaque partie (anti-copie)
        return sav.Write().ToArray();
    }

    /// <summary>Console reliée au compte, prête à envoyer.</summary>
    private async Task<SyncCaller> Linked(string owner = "sacha", string name = "3DS de test")
    {
        var code = await _sync.CreatePairingCodeAsync(owner);
        var link = await _sync.LinkAsync(code.Code, name);
        Assert.True(link.Ok, link.Message);
        return (await _sync.AuthenticateAsync(link.Token))!;
    }

    [Fact]
    public async Task Logs_NeverCarryControlCharacters_FromTheConsoleOrTheBrowser()
    {
        // Retour chariot et séquences ANSI : dans un terminal, ils écriraient de fausses lignes par-dessus les vraies.
        const string Forged = "x\r\u001b[2K\u001b[1Ainfo: faux message";
        var syncLog = new RecordingLogger<SyncService>();
        var savesLog = new RecordingLogger<StoredSaveService>();
        var sync = _db.Sync(syncLog);

        var stored = await _db.StoredSaves(savesLog).AddAsync("sacha", $"b2{Forged}.sav", Save()); // nom donné par le navigateur
        Assert.True(stored.Ok, stored.Message);
        var save = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.DoesNotContain(save.FileName, char.IsControl);
        var console = await Linked();
        Assert.NotNull(await sync.DownloadAsync(console, save.Id, Forged)); // clé de la console

        Assert.NotEmpty(savesLog.Lines);
        Assert.NotEmpty(syncLog.Lines);
        Assert.All(savesLog.Lines.Concat(syncLog.Lines), line => Assert.DoesNotContain(line, char.IsControl));
    }

    [Fact]
    public async Task Locations_AreCapped_PerConsole()
    {
        var console = await Linked();
        var other = await Linked(name: "2DS");
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save())).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        await using (var db = _db.NewContext())
        {
            var start = DateTime.UtcNow.AddDays(-1);
            db.SyncSaveLocations.AddRange(Enumerable.Range(0, SyncService.MaxLocationsPerDevice).Select(i =>
                new SyncSaveLocation { DeviceId = console.DeviceId, Key = $"cle-{i}", StoredSaveId = id, UpdatedAt = start.AddSeconds(i) }));
            db.SyncSaveLocations.Add(new SyncSaveLocation { DeviceId = other.DeviceId, Key = "cle-0", StoredSaveId = id, UpdatedAt = start });
            await db.SaveChangesAsync();
        }

        // Une clé de plus (des millions envoyées par un script feraient grossir la base) : la plus ancienne s'en va.
        Assert.NotNull(await _sync.DownloadAsync(console, id, "sd:sdmc:/saves/nouvelle.sav"));
        await using (var db = _db.NewContext())
        {
            var keys = await db.SyncSaveLocations.Where(l => l.DeviceId == console.DeviceId).Select(l => l.Key).ToListAsync();
            Assert.Equal(SyncService.MaxLocationsPerDevice, keys.Count);
            Assert.Contains("sd:sdmc:/saves/nouvelle.sav", keys);
            Assert.DoesNotContain("cle-0", keys);
            Assert.Contains("cle-1", keys);
            Assert.Equal(1, await db.SyncSaveLocations.CountAsync(l => l.DeviceId == other.DeviceId)); // l'autre console garde la sienne
        }
    }

    [Theory]
    [InlineData(100, "€")] // 3 octets chacun en UTF-8
    [InlineData(60, "😀")] // 4 octets, deux caractères chacun
    public void CleanFileName_FitsInALinuxFileName_WithTheBackupSuffix(int count, string letter)
    {
        var name = SyncService.CleanFileName(string.Concat(Enumerable.Repeat(letter, count)) + ".sav");
        Assert.EndsWith(".sav", name);
        Assert.True(System.Text.Encoding.UTF8.GetByteCount(name) <= SyncService.MaxFileNameBytes, name);
        Assert.False(char.IsHighSurrogate(name[^5])); // pas de moitié de caractère
    }

    [Fact]
    public async Task PairingCode_LinksTheConsole_Once()
    {
        var code = await _sync.CreatePairingCodeAsync("sacha");
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", code.Code);
        Assert.DoesNotMatch("[01ILO]", code.Code);

        // Tapé en minuscules, sans tiret : accepté.
        var link = await _sync.LinkAsync(code.Code.Replace("-", " ").ToLowerInvariant(), "  Console\nde Sacha  ");
        Assert.True(link.Ok, link.Message);
        Assert.Equal("sacha", link.Account);
        Assert.False(string.IsNullOrEmpty(link.Token));

        var device = Assert.Single(await _sync.ListDevicesAsync("sacha"));
        Assert.Equal("Consolede Sacha", device.Name); // caractères de contrôle retirés
        Assert.Null(device.LastUsedAt);
        Assert.Empty(await _sync.ListDevicesAsync("ondine"));

        // À usage unique.
        Assert.False((await _sync.LinkAsync(code.Code, "Autre")).Ok);
        Assert.Single(await _sync.ListDevicesAsync("sacha"));
    }

    [Fact]
    public async Task PairingCode_Refused_WhenWrongExpiredOrReplaced()
    {
        Assert.Contains("8 caractères", (await _sync.LinkAsync("ABC", null)).Message);
        Assert.Contains("inconnu", (await _sync.LinkAsync("ABCD-EFGH", null)).Message);

        var first = await _sync.CreatePairingCodeAsync("sacha");
        var second = await _sync.CreatePairingCodeAsync("sacha"); // remplace le premier
        Assert.False((await _sync.LinkAsync(first.Code, null)).Ok);

        using (var db = _db.NewContext())
            await db.SyncPairingCodes.ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));
        var expired = await _sync.LinkAsync(second.Code, null);
        Assert.False(expired.Ok);
        Assert.Contains("expiré", expired.Message);
        Assert.Empty(await _sync.ListDevicesAsync("sacha"));

        var cancelled = await _sync.CreatePairingCodeAsync("sacha");
        await _sync.CancelPairingCodeAsync("sacha");
        Assert.False((await _sync.LinkAsync(cancelled.Code, null)).Ok);
    }

    [Fact]
    public async Task Token_IsStoredHashed_AndStopsWorkingOnceUnlinked()
    {
        var code = await _sync.CreatePairingCodeAsync("sacha");
        var token = (await _sync.LinkAsync(code.Code, null)).Token!;

        using (var db = _db.NewContext())
            Assert.NotEqual(token, (await db.SyncDevices.SingleAsync()).TokenHash);

        var caller = await _sync.AuthenticateAsync(token);
        Assert.NotNull(caller);
        Assert.Equal(("sacha", "3DS"), (caller.OwnerId, caller.DeviceName)); // nom par défaut
        Assert.NotNull(Assert.Single(await _sync.ListDevicesAsync("sacha")).LastUsedAt);

        Assert.Null(await _sync.AuthenticateAsync("faux"));
        Assert.Null(await _sync.AuthenticateAsync(null));

        Assert.False(await _sync.UnlinkAsync("ondine", caller.DeviceId)); // pas sa console
        Assert.True(await _sync.UnlinkAsync("sacha", caller.DeviceId));
        Assert.Null(await _sync.AuthenticateAsync(token));
    }

    [Fact]
    public async Task Upload_AddsThenUpdates_AndSkipsIdenticalFiles()
    {
        var caller = await Linked();

        var added = await _sync.UploadAsync(caller, "sdmc:/roms/nds/saves/Pokemon Blanc 2.sav", Save(box: [25]));
        Assert.Equal(SyncUploadStatus.Added, added.Status);
        var stored = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal("Pokemon Blanc 2.sav", stored.FileName); // sans le dossier de la console
        Assert.Equal(1, stored.PokemonCount);

        var same = await _sync.UploadAsync(caller, "Pokemon Blanc 2.sav", Save(box: [25]));
        Assert.Equal(SyncUploadStatus.Unchanged, same.Status);

        // Même fichier sous un autre nom (version exacte reconnue par la console) : seul le nom change.
        var renamed = await _sync.UploadAsync(caller, "Pokémon Blanc 2 (FR).sav", Save(box: [25]));
        Assert.Equal(SyncUploadStatus.Unchanged, renamed.Status);
        Assert.Contains("renommée", renamed.Message);
        Assert.Equal("Pokémon Blanc 2 (FR).sav", Assert.Single(await _saves.ListAsync("sacha")).FileName);

        var updated = await _sync.UploadAsync(caller, "Pokemon Blanc 2.sav", Save(hours: 11, box: [25, 133]));
        Assert.Equal(SyncUploadStatus.Updated, updated.Status);
        Assert.Equal(2, Assert.Single(await _saves.ListAsync("sacha")).PokemonCount);
    }

    [Fact]
    public async Task Upload_NeverForcesAnOlderSave()
    {
        var caller = await Linked();
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(caller, "b2.sav", Save(hours: 20, box: [25]))).Status);

        var older = await _sync.UploadAsync(caller, "b2.sav", Save(hours: 5, box: [25, 133]));
        Assert.Equal((SyncUploadStatus.Refused, StoreStatus.OlderPlayTime), (older.Status, older.Refusal));
        Assert.Contains("Mes sauvegardes", older.Message);
        Assert.Equal(20 * 3600, Assert.Single(await _saves.ListAsync("sacha")).PlayTimeSeconds);
    }

    [Fact]
    public async Task Upload_RefusesAnotherAccountsGame_AndNonSaves()
    {
        Assert.True((await _saves.AddAsync("ondine", "b2.sav", Save(box: [25]))).Ok);
        var caller = await Linked("sacha");

        var other = await _sync.UploadAsync(caller, "b2.sav", Save(hours: 30, box: [25]));
        Assert.Equal((SyncUploadStatus.Refused, StoreStatus.AlreadyStored), (other.Status, other.Refusal));
        Assert.Equal(StoredSaveService.OtherAccountMessage, other.Message);
        await using (var db = _db.NewContext()) // l'administration est prévenue, comme pour un envoi du site
            Assert.Equal(("sacha", 30 * 3600), (Assert.Single(db.SaveConflicts).ClaimantId, Assert.Single(db.SaveConflicts).PlayTimeSeconds));
        Assert.Empty(await _saves.ListAsync("sacha"));

        var junk = await _sync.UploadAsync(caller, "zelda.sav", new byte[0x8000]);
        Assert.Equal((SyncUploadStatus.Refused, StoreStatus.Invalid), (junk.Status, junk.Refusal));
    }

    [Fact]
    public async Task Upload_IsBlocked_WhileTheServerVersionWasNotDownloaded()
    {
        var caller = await Linked();
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(caller, "b2.sav", Save(box: [25]))).Status);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        Assert.True((await _db.PayAsync("sacha", id, 500)).Ok);

        var blocked = await _sync.UploadAsync(caller, "b2.sav", Save(hours: 12, box: [25]));
        Assert.Equal((SyncUploadStatus.Refused, StoreStatus.ModifiedOnServer), (blocked.Status, blocked.Refusal));
        Assert.Contains("télécharge", blocked.Message);
    }

    [Theory]
    [InlineData(null, "sauvegarde.sav")]
    [InlineData("  ", "sauvegarde.sav")]
    [InlineData("sdmc:/3ds/Pokémon X/main", "main")]
    [InlineData("a\\b\\Pokémon <Noir>?.sav", "Pokémon Noir.sav")]
    public void FileName_IsCleaned(string? sent, string expected) => Assert.Equal(expected, SyncService.CleanFileName(sent));

    [Fact]
    public void FileName_IsShortened_KeepingItsExtension()
    {
        var name = SyncService.CleanFileName(new string('a', 300) + ".sav");
        Assert.Equal(SyncService.MaxFileNameLength, name.Length);
        Assert.EndsWith(".sav", name);
    }

    // --- Récupération depuis la console ---------------------------------------------------------------------------

    private const string Cle = "sd:sdmc:/saves/Pokemon - Version Noire 2.sav";

    [Fact]
    public async Task Upload_RecordsWhereTheFileIs_ForThisConsoleOnly()
    {
        var console = await Linked();
        var other = await Linked(name: "Autre 3DS");
        var data = Save(box: [25]);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "noire2.sav", data, Cle)).Status);

        var entry = Assert.Single(await _sync.ListForDeviceAsync(console));
        Assert.Equal([Cle], entry.Keys);
        Assert.Equal(("ds", "B2W2"), (entry.Console, entry.Family)); // version absente d'une sauvegarde créée par PKHeX
        Assert.Equal(SaveModification.Hash(data), entry.Hash);
        Assert.Equal(("Ludo", "noire2.sav", 10 * 3600, false), (entry.Trainer, entry.FileName, entry.PlayTimeSeconds, entry.ModifiedOnServer));

        Assert.Empty(Assert.Single(await _sync.ListForDeviceAsync(other)).Keys);

        // Même fichier envoyé depuis un autre endroit (déplacé sur la carte SD) : les deux emplacements sont connus.
        Assert.Equal(SyncUploadStatus.Unchanged, (await _sync.UploadAsync(console, "noire2.sav", data, "sd:sdmc:/roms/nds/saves/noire2.sav")).Status);
        Assert.Equal(2, Assert.Single(await _sync.ListForDeviceAsync(console)).Keys.Count);

        // Un refus ne note rien.
        Assert.Equal(SyncUploadStatus.Refused, (await _sync.UploadAsync(console, "x.sav", new byte[0x8000], "sd:sdmc:/x.sav")).Status);
        Assert.Equal(2, Assert.Single(await _sync.ListForDeviceAsync(console)).Keys.Count);
    }

    [Fact]
    public async Task Compare_FollowsPlayTime_AndNeverOverwritesAnotherGame()
    {
        var console = await Linked();
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save(hours: 10, box: [25]))).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;

        Assert.Equal(SyncCompareVerdict.UpToDate, (await _sync.CompareAsync(console, id, Save(hours: 10, box: [25]))).Verdict);

        var older = await _sync.CompareAsync(console, id, Save(hours: 8, box: [25]));
        Assert.Equal(SyncCompareVerdict.Retrievable, older.Verdict);
        Assert.Contains("Plus avancée sur le site", older.Message);

        var newer = await _sync.CompareAsync(console, id, Save(hours: 12, box: [25]));
        Assert.Equal((SyncCompareVerdict.Refused, SyncCompareRefusal.MoreAdvanced), (newer.Verdict, newer.Refusal));
        Assert.Contains("plus avancée", newer.Message);

        var otherGame = await _sync.CompareAsync(console, id, Save(ot: "Autre", box: [25]));
        Assert.Equal((SyncCompareVerdict.Refused, SyncCompareRefusal.OtherGame), (otherGame.Verdict, otherGame.Refusal));
        Assert.Contains("autre partie", otherGame.Message);

        Assert.Equal(SyncCompareRefusal.Unreadable, (await _sync.CompareAsync(console, id, new byte[0x80000])).Refusal);
        Assert.Equal(SyncCompareVerdict.Refused, (await _sync.CompareAsync(await Linked("ondine"), id, Save(hours: 8))).Verdict); // pas son compte
    }

    [Fact]
    public async Task AfterAWithdrawal_TheOldConsoleSave_IsRetrievable_ThenDownloadUnblocksUpdates()
    {
        var console = await Linked();
        var old = Save(hours: 10, money: 1000, box: [25]);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", old, Cle)).Status);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        Assert.True((await _db.PayAsync("sacha", id, 500)).Ok);

        var entry = Assert.Single(await _sync.ListForDeviceAsync(console));
        Assert.True(entry.ModifiedOnServer);
        Assert.NotEqual(SaveModification.Hash(old), entry.Hash);

        // Même temps de jeu, contenu différent : c'est la modification du site.
        var compared = await _sync.CompareAsync(console, id, old);
        Assert.Equal(SyncCompareVerdict.Retrievable, compared.Verdict);
        Assert.True(compared.ModifiedOnServer);
        Assert.Contains("retrait", compared.Message);

        var file = await _sync.DownloadAsync(console, id, "sd:sdmc:/saves/autre-nom.sav");
        Assert.NotNull(file);
        Assert.Equal(entry.Hash, SaveModification.Hash(file.Value.Data));
        Assert.False(Assert.Single(await _saves.ListAsync("sacha")).MustDownloadBeforeUpdate); // comme « Télécharger »
        Assert.Contains("sd:sdmc:/saves/autre-nom.sav", Assert.Single(await _sync.ListForDeviceAsync(console)).Keys);

        // La console a maintenant la version du site : à jour.
        Assert.Equal(SyncCompareVerdict.UpToDate, (await _sync.CompareAsync(console, id, file.Value.Data)).Verdict);
        Assert.Null(await _sync.DownloadAsync(await Linked("ondine"), id, null)); // pas son compte
    }

    [Fact]
    public async Task Compare_AnEmulatorGameBoySave_WithTheConsoleOne_IsUpToDate()
    {
        var console = await Linked();
        var emulator = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav"));
        Assert.Equal(0x8018, emulator.Length); // 32 Ko + 24 octets de l'émulateur
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", emulator)).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;

        // Ce que la console a écrit dans le jeu de la Console virtuelle : la mémoire du jeu seule.
        var virtualConsole = emulator[..0x8000];
        Assert.Equal(SyncCompareVerdict.UpToDate, (await _sync.CompareAsync(console, id, virtualConsole)).Verdict);

        virtualConsole[0x100] ^= 0xFF; // un octet de la mémoire du jeu qui change : plus identique
        Assert.NotEqual(SyncCompareVerdict.UpToDate, (await _sync.CompareAsync(console, id, virtualConsole)).Verdict);
    }

    private static byte[] RedEmulatorSave() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav"));

    [Fact]
    public async Task Upload_TheVirtualConsoleCopy_OfAnEmulatorGameBoySave_IsUnchanged_AndKeepsTheSiteFile()
    {
        var console = await Linked();
        var emulator = RedEmulatorSave();
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", emulator)).Ok);

        var sent = await _sync.UploadAsync(console, "rouge.sav", emulator[..0x8000], Cle);
        Assert.Equal(SyncUploadStatus.Unchanged, sent.Status);
        Assert.Equal(SaveModification.Hash(emulator), Assert.Single(await _sync.ListForDeviceAsync(console)).Hash);
    }

    [Fact]
    public async Task AfterAWithdrawal_TheSiteVersion_BackFromTheVirtualConsole_IsAccepted()
    {
        var console = await Linked();
        var emulator = RedEmulatorSave();
        Assert.True((await _saves.AddAsync("sacha", "rouge.sav", emulator)).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        Assert.True((await _db.PayAsync("sacha", id, 1)).Ok);

        var site = (await _sync.DownloadAsync(console, id, Cle))!.Value.Data;
        var virtualConsole = site[..0x8000]; // la console n'écrit que la mémoire du jeu

        // Renvoyée telle quelle depuis la console : rien à faire, pas « l'ancienne sauvegarde de ton jeu ».
        Assert.Equal(SyncUploadStatus.Unchanged, (await _sync.UploadAsync(console, "rouge.sav", virtualConsole, Cle)).Status);
        // Mise à jour depuis le site avec ce fichier : acceptée aussi.
        var updated = await _saves.UpdateAsync("sacha", id, "rouge.sav", virtualConsole);
        Assert.True(updated.Ok, updated.Message);

        // L'ancienne sauvegarde du jeu, d'avant le retrait, reste refusée.
        var old = await _saves.UpdateAsync("sacha", id, "rouge.sav", emulator[..0x8000]);
        Assert.Equal(StoreStatus.ModifiedOnServer, old.Status);
    }

    [Theory]
    [InlineData("rouge.sav", "gb", "RB")]
    [InlineData("bleu.sav", "gb", "RB")]
    [InlineData("argent.sav", "gb", "GS")]
    [InlineData("noir.sav", "ds", "B")]
    [InlineData("rubis-omega.sav", "3ds", null)]
    public void DescribeForConsole_GivesTheGameToLookFor(string file, string console, string? family)
    {
        var data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
        var described = SyncService.DescribeForConsole(sav!);
        Assert.Equal(console, described.Console);
        if (family is not null)
            Assert.Equal(family, described.Family);
    }

    /// <summary>Sauvegarde fabriquée en mémoire, pour les jeux sans vraie sauvegarde de chaque variante.</summary>
    public static TheoryData<string, string, string> BuiltSaves => new()
    {
        { "Platine", "ds", "Pt" },
        { "Blanc", "ds", "W" },
        { "Noir ou Blanc", "ds", "BW" },
        { "Blanc 2", "ds", "W2" },
        { "Jaune", "gb", "YW" },
        { "Rouge japonais", "gb", "RB-JP" },
        { "Jaune japonais", "gb", "YW-JP" },
        { "Cristal", "gb", "C" },
        { "Or japonais", "gb", "GS-JP" },
        { "Cristal japonais", "gb", "C-JP" },
        { "Or coréen", "gb", "GS-KO" },
    };

    private static SaveFile Built(string game) => game switch
    {
        "Platine" => new SAV4Pt(),
        "Blanc" => new SAV5BW { Version = GameVersion.W },
        "Noir ou Blanc" => new SAV5BW(),
        "Blanc 2" => new SAV5B2W2 { Version = GameVersion.W2 },
        "Jaune" => new SAV1(LanguageID.French, GameVersion.YW),
        "Rouge japonais" => new SAV1(LanguageID.Japanese, GameVersion.RB),
        "Jaune japonais" => new SAV1(LanguageID.Japanese, GameVersion.YW),
        "Cristal" => new SAV2(LanguageID.French, GameVersion.C),
        "Or japonais" => new SAV2(LanguageID.Japanese, GameVersion.GS),
        "Cristal japonais" => new SAV2(LanguageID.Japanese, GameVersion.C),
        "Or coréen" => new SAV2(LanguageID.Korean, GameVersion.GS),
        _ => throw new ArgumentException(game),
    };

    [Theory]
    [MemberData(nameof(BuiltSaves))]
    public void DescribeForConsole_TellsEachVariantApart(string game, string console, string family) =>
        Assert.Equal((console, family), SyncService.DescribeForConsole(Built(game)));

    /// <summary>Hors DS et Game Boy, la famille est le numéro de version de PKHeX, que le homebrew connaît.</summary>
    [Theory]
    [InlineData("perle.sav", "ds", "DP")]
    [InlineData("heartgold.sav", "ds", "HGSS")]
    [InlineData("noire-2.sav", "ds", "B2")]
    [InlineData("y.sav", "3ds", "25")]
    [InlineData("rubis-omega.sav", "3ds", "27")]
    [InlineData("ultra-soleil.sav", "3ds", "32")]
    [InlineData("rouge-feu.sav", "gba", "4")]
    [InlineData("epee.sav", "autre", "44")]
    public void DescribeForConsole_GivesTheVersionNumber_OutsideDsAndGameBoy(string file, string console, string family)
    {
        var data = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
        Assert.Equal((console, family), SyncService.DescribeForConsole(sav!));
    }

    // --- Liaison : cas limites -----------------------------------------------------------------------------------

    [Fact]
    public async Task NewCode_KeepsOtherPlayersCodes_AndClearsExpiredOnes()
    {
        var ondine = await _sync.CreatePairingCodeAsync("ondine");
        using (var db = _db.NewContext())
        {
            db.SyncPairingCodes.Add(new SyncPairingCode { Code = "ZZZZZZZZ", OwnerId = "ondine", ExpiresAt = DateTime.UtcNow.AddMinutes(-1) });
            await db.SaveChangesAsync();
        }

        var before = DateTime.UtcNow;
        var sacha = await _sync.CreatePairingCodeAsync("sacha");
        Assert.InRange(sacha.ExpiresAt, before.AddMinutes(10), DateTime.UtcNow.AddMinutes(10));

        // Le code expiré d'un autre compte est effacé ; celui, encore valable, d'Ondine reste et marche.
        using (var db = _db.NewContext())
            Assert.Equal(new[] { ondine.Code, sacha.Code }.Select(SyncService.NormalizeCode).Order(),
                (await db.SyncPairingCodes.Select(c => c.Code).ToListAsync()).Order());
        Assert.True((await _sync.LinkAsync(ondine.Code, null)).Ok);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("abcd efgh", "ABCDEFGH")]
    [InlineData(" ab-cd\tef ", "ABCDEF")]
    public void TypedCode_IsNormalized(string? typed, string expected) => Assert.Equal(expected, SyncService.NormalizeCode(typed));

    [Fact]
    public async Task Link_GivesExactMessages()
    {
        Assert.Equal(new SyncLinkResult(false, "Le code fait 8 caractères (lettres et chiffres), comme affiché dans « Synchronisation 3DS » sur le site."),
            await _sync.LinkAsync(null, null));
        Assert.Equal(new SyncLinkResult(false, "Code inconnu : vérifie-le, ou demandes-en un nouveau dans « Synchronisation 3DS » sur le site."),
            await _sync.LinkAsync("ABCD-EFGH", null));

        var code = await _sync.CreatePairingCodeAsync("sacha");
        var link = await _sync.LinkAsync(code.Code, null);
        Assert.Equal(("3DS reliée au compte sacha.", "sacha"), (link.Message, link.Account));
    }

    [Fact]
    public async Task ExpiredCode_IsUsedUp_ByTheFirstAttempt()
    {
        var code = await _sync.CreatePairingCodeAsync("sacha");
        using (var db = _db.NewContext())
            await db.SyncPairingCodes.ExecuteUpdateAsync(s => s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddSeconds(-1)));

        Assert.Equal(new SyncLinkResult(false, "Ce code a expiré : demandes-en un nouveau dans « Synchronisation 3DS » sur le site."),
            await _sync.LinkAsync(code.Code, null));
        using (var db = _db.NewContext())
            Assert.Empty(db.SyncPairingCodes);
        Assert.StartsWith("Code inconnu", (await _sync.LinkAsync(code.Code, null)).Message);
    }

    [Fact]
    public async Task DeviceName_IsShortened()
    {
        var code = await _sync.CreatePairingCodeAsync("sacha");
        Assert.True((await _sync.LinkAsync(code.Code, new string('a', 50))).Ok);
        Assert.Equal(new string('a', SyncService.MaxDeviceNameLength), Assert.Single(await _sync.ListDevicesAsync("sacha")).Name);
    }

    [Fact]
    public async Task Token_WithSpacesAround_StillWorks_AndOnlyThisConsoleIsMarkedUsed()
    {
        await _sync.LinkAsync((await _sync.CreatePairingCodeAsync("sacha")).Code, "Salon");
        var second = await _sync.LinkAsync((await _sync.CreatePairingCodeAsync("sacha")).Code, "Chambre");

        var caller = await _sync.AuthenticateAsync($"  {second.Token}\n");
        Assert.NotNull(caller);
        Assert.Equal("Chambre", caller.DeviceName);

        var devices = await _sync.ListDevicesAsync("sacha");
        Assert.Equal([("Salon", false), ("Chambre", true)], devices.Select(d => (d.Name, d.LastUsedAt is not null)));
    }

    [Fact]
    public async Task Devices_AreListedInTheOrderTheyWereLinked()
    {
        await Linked(name: "Salon");
        await Linked(name: "Chambre");
        using (var db = _db.NewContext())
            await db.SyncDevices.Where(d => d.Name == "Salon").ExecuteUpdateAsync(s => s.SetProperty(d => d.LinkedAt, DateTime.UtcNow.AddHours(1)));

        Assert.Equal(["Chambre", "Salon"], (await _sync.ListDevicesAsync("sacha")).Select(d => d.Name));
    }

    [Fact]
    public async Task AccountName_IsTheUserName_OrEmptyForAnUnknownAccount()
    {
        Assert.Equal("ondine", await _sync.AccountNameAsync("ondine"));
        Assert.Equal("", await _sync.AccountNameAsync("inconnu"));
    }

    // --- Envoi : messages et emplacements ------------------------------------------------------------------------

    [Fact]
    public async Task Upload_GivesExactMessages()
    {
        var caller = await Linked();
        Assert.Equal(new SyncUploadResult(SyncUploadStatus.Refused, "Fichier non reconnu comme une sauvegarde Pokémon.", StoreStatus.Invalid),
            await _sync.UploadAsync(caller, "zelda.sav", new byte[0x8000]));

        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(caller, "b2.sav", Save(box: [25]))).Status);
        Assert.Equal(new SyncUploadResult(SyncUploadStatus.Unchanged, "Déjà à jour sur le site : rien à envoyer."),
            await _sync.UploadAsync(caller, "b2.sav", Save(box: [25])));
        Assert.Equal(new SyncUploadResult(SyncUploadStatus.Unchanged, "Déjà à jour sur le site, renommée « Blanc 2.sav »."),
            await _sync.UploadAsync(caller, "Blanc 2.sav", Save(box: [25])));
    }

    [Fact]
    public async Task Upload_NotesTheLocation_OnTheGameSent_NotOnAnotherGameOfTheAccount()
    {
        var console = await Linked();
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "autre.sav", Save(ot: "Autre", box: [133]), "sd:autre.sav")).Status);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", Save(box: [25]), Cle)).Status);

        var keys = (await _sync.ListForDeviceAsync(console)).ToDictionary(e => e.FileName, e => e.Keys);
        Assert.Equal(["sd:autre.sav"], keys["autre.sav"]);
        Assert.Equal([Cle], keys["b2.sav"]);
    }

    [Fact]
    public async Task Location_SameKeyOnTwoConsoles_StaysWithEachConsole()
    {
        var salon = await Linked(name: "Salon");
        var chambre = await Linked(name: "Chambre");
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(salon, "autre.sav", Save(ot: "Autre", box: [133]), Cle)).Status);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(chambre, "b2.sav", Save(box: [25]), Cle)).Status);

        Assert.Equal([("autre.sav", 1), ("b2.sav", 0)],
            (await _sync.ListForDeviceAsync(salon)).Select(e => (e.FileName, e.Keys.Count)).OrderBy(e => e.FileName));
        Assert.Equal([("autre.sav", 0), ("b2.sav", 1)],
            (await _sync.ListForDeviceAsync(chambre)).Select(e => (e.FileName, e.Keys.Count)).OrderBy(e => e.FileName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    [InlineData("sd:sdmc:/saves/\nb2.sav")]
    public async Task Location_Empty_OrWithAControlCharacter_IsNotNoted(string? key)
    {
        var console = await Linked();
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", Save(box: [25]), key)).Status);
        Assert.Empty(Assert.Single(await _sync.ListForDeviceAsync(console)).Keys);
    }

    [Fact]
    public async Task Location_IsTrimmed_KeptUpToItsMaximumLength_AndSortedForTheConsole()
    {
        var console = await Linked();
        var longest = "sd:" + new string('z', SyncService.MaxKeyLength - 3);
        var data = Save(box: [25]);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", data, "  sd:b.sav  ")).Status);
        await _sync.UploadAsync(console, "b2.sav", data, longest + "z"); // trop long : pas noté
        await _sync.UploadAsync(console, "b2.sav", data, longest);
        await _sync.UploadAsync(console, "b2.sav", data, "sd:a.sav");

        Assert.Equal(["sd:a.sav", "sd:b.sav", longest], Assert.Single(await _sync.ListForDeviceAsync(console)).Keys);
    }

    [Fact]
    public async Task Link_ThreeConsolesAtMost_PerAccount()
    {
        for (int i = 1; i <= 3; i++)
            await Linked(name: $"3DS {i}");
        await Linked("ondine");

        var code = await _sync.CreatePairingCodeAsync("sacha");
        var refused = await _sync.LinkAsync(code.Code, "3DS 4");

        Assert.False(refused.Ok);
        Assert.Null(refused.Token);
        Assert.Equal("Ton compte a déjà 3 consoles reliées, le maximum : retires-en une dans « Synchronisation 3DS » sur le site.", refused.Message);
        var devices = await _sync.ListDevicesAsync("sacha");
        Assert.Equal(["3DS 1", "3DS 2", "3DS 3"], devices.Select(d => d.Name));

        // Une console retirée libère la place : le même code sert encore.
        Assert.True(await _sync.UnlinkAsync("sacha", devices[0].Id));
        Assert.True((await _sync.LinkAsync(code.Code, "3DS 4")).Ok);
    }

    [Fact]
    public async Task ListForDevice_ReadsTheFilesOneAtATime()
    {
        for (int i = 1; i <= 3; i++)
            Assert.True((await _saves.AddAsync("sacha", $"partie-{i}.sav", Save(ot: $"Ludo{i}"))).Ok);
        var console = await Linked();
        List<string> reads = [];

        var list = await _db.Sync(factory: _db.Recording(reads)).ListForDeviceAsync(console);

        Assert.Equal(["partie-1.sav", "partie-2.sav", "partie-3.sav"], list.Select(s => s.FileName));
        // Le contenu de 50 sauvegardes de 8 Mo ne tient pas en mémoire : chaque lecture n'en rapporte qu'une.
        var files = reads.Where(r => r.Contains("\"Data\"")).ToList();
        Assert.Equal(3, files.Count);
        Assert.All(files, r => Assert.Contains("\"Id\" = ", r));
    }

    [Fact]
    public async Task LastUse_IsWritten_AtMostOnceAMinute()
    {
        var code = await _sync.CreatePairingCodeAsync("sacha");
        var token = (await _sync.LinkAsync(code.Code, "3DS")).Token;
        async Task<DateTime?> LastUse() => Assert.Single(await _sync.ListDevicesAsync("sacha")).LastUsedAt;
        async Task Set(DateTime at)
        {
            await using var db = _db.NewContext();
            await db.SyncDevices.ExecuteUpdateAsync(d => d.SetProperty(x => x.LastUsedAt, at));
        }

        // Chaque appel de la console passe par là : une écriture en base à chaque fois ferait attendre tout le site.
        var recent = DateTime.UtcNow.AddSeconds(-30);
        await Set(recent);
        Assert.NotNull(await _sync.AuthenticateAsync(token));
        Assert.Equal(recent, await LastUse());

        await Set(DateTime.UtcNow.AddMinutes(-2));
        Assert.NotNull(await _sync.AuthenticateAsync(token));
        Assert.True(await LastUse() > DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public async Task ListForDevice_LeavesOutMinecraftWorlds()
    {
        _db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var console = await Linked();
        Assert.True((await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("eevee", 1)))).Ok);
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", Save(box: [25]))).Status);

        var entry = Assert.Single(await _sync.ListForDeviceAsync(console));
        Assert.Equal(("b2.sav", "Ludo", "12345 / 54321"), (entry.FileName, entry.Trainer, entry.TrainerId));
    }

    // --- Comparaison : messages ----------------------------------------------------------------------------------

    [Fact]
    public async Task Compare_GivesExactMessages_WithoutChangesOnTheSite()
    {
        var console = await Linked();
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Refused, "Cette sauvegarde n'existe plus sur le site.", Refusal: SyncCompareRefusal.Missing),
            await _sync.CompareAsync(console, 999, Save()));

        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save(hours: 10, box: [25]))).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;

        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.UpToDate, "Identique à celle du site : rien à récupérer."),
            await _sync.CompareAsync(console, id, Save(hours: 10, box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Refused,
                "Le fichier de la console n'est pas une sauvegarde Pokémon reconnue : il ne sera pas écrasé.", Refusal: SyncCompareRefusal.Unreadable),
            await _sync.CompareAsync(console, id, new byte[0x80000]));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Refused,
                "Le fichier de la console est une autre partie (dresseur Autre, 12345 / 54321) : il ne sera pas écrasé.", Refusal: SyncCompareRefusal.OtherGame),
            await _sync.CompareAsync(console, id, Save(ot: "Autre", box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Refused,
                "Ta partie sur la console est plus avancée (12 h 00 contre 10 h 00 sur le site) : la récupérer effacerait cette progression. Envoie-la plutôt.",
                false, SyncCompareRefusal.MoreAdvanced),
            await _sync.CompareAsync(console, id, Save(hours: 12, box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Retrievable, "Même temps de jeu, mais contenu différent de celui du site."),
            await _sync.CompareAsync(console, id, Save(hours: 10, money: 2000, box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Retrievable, "Plus avancée sur le site (8 h 00 → 10 h 00)."),
            await _sync.CompareAsync(console, id, Save(hours: 8, box: [25])));
    }

    [Fact]
    public async Task Compare_GivesExactMessages_AfterAWithdrawalOnTheSite()
    {
        var console = await Linked();
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save(hours: 10, box: [25]))).Ok);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        Assert.True((await _db.PayAsync("sacha", id, 500)).Ok);

        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Refused,
                "Ta partie sur la console est plus avancée (12 h 00 contre 10 h 00 sur le site) : la récupérer effacerait cette progression. "
                + "Attention : un retrait de 500 ₽ a modifié cette partie sur le site, et la console ne l'a pas.",
                true, SyncCompareRefusal.MoreAdvanced),
            await _sync.CompareAsync(console, id, Save(hours: 12, box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Retrievable, "Un retrait de 500 ₽ a modifié cette partie sur le site.", true),
            await _sync.CompareAsync(console, id, Save(hours: 10, box: [25])));
        Assert.Equal(new SyncCompareResult(SyncCompareVerdict.Retrievable, "Plus avancée sur le site (8 h 00 → 10 h 00).", true),
            await _sync.CompareAsync(console, id, Save(hours: 8, box: [25])));
    }

    [Theory]
    [InlineData(".abcdefghi")] // 10 caractères avec le point : coupée comme un nom sans extension
    [InlineData(".abcdefghijk")]
    public void FileName_WithAVeryLongExtension_IsCutWithoutKeepingIt(string extension) =>
        Assert.Equal(new string('a', SyncService.MaxFileNameLength), SyncService.CleanFileName(new string('a', 300) + extension));

    [Fact]
    public async Task Locations_DisappearWithTheSave()
    {
        var console = await Linked();
        Assert.Equal(SyncUploadStatus.Added, (await _sync.UploadAsync(console, "b2.sav", Save(box: [25]), Cle)).Status);
        var id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        Assert.NotNull(await _saves.DeleteAsync("sacha", id));

        using var db = _db.NewContext();
        Assert.Empty(db.SyncSaveLocations);
    }

    public void Dispose() => _db.Dispose();
}
