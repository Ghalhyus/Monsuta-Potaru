using System.IO.Compression;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Export des données personnelles (« Données personnelles » → « Télécharger », PersonalDataService) : tout ce que garde
/// le compte, Pokémon et sauvegardes en fichiers, jamais un secret ni le pseudo d'un administrateur.
/// </summary>
public sealed class PersonalDataTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine", "arbitre");

    public void Dispose() => _db.Dispose();

    private PersonalDataService Service() =>
        new(_db.Factory, _db.Config, new TestDatabase.FakeEnvironment(), TimeProvider.System, NullLogger<PersonalDataService>.Instance);

    private async Task<ZipArchive> ExportAsync(string userId = "sacha")
    {
        var output = new MemoryStream();
        Assert.True(await Service().WriteAsync(userId, output));
        output.Position = 0;
        return new ZipArchive(output, ZipArchiveMode.Read);
    }

    private static byte[] Read(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path) ?? throw new Xunit.Sdk.XunitException(
            $"« {path} » absent du zip : {string.Join(", ", zip.Entries.Select(e => e.FullName))}");
        using var stream = entry.Open();
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static string AccountText(ZipArchive zip) => System.Text.Encoding.UTF8.GetString(Read(zip, PersonalDataService.AccountFile));

    /// <summary>Les mondes Minecraft ne sont cités dans l'export que pour un compte qui en a (All the Mons caché aux autres).</summary>
    [Fact]
    public async Task Export_TalksOfMinecraftWorlds_OnlyToThoseWhoHaveOne()
    {
        static string Content(ZipArchive zip) => (string)JsonNode.Parse(AccountText(zip))!["Export"]!["Contenu"]!;

        using (var zip = await ExportAsync())
            Assert.DoesNotContain("Minecraft", Content(zip));

        _db.OpenAllTheMons();
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "Kantalia.zip", CobblemonTests.World())).Ok);
        using (var zip = await ExportAsync())
            Assert.Contains("(pour un monde Minecraft : le dossier pokemon)", Content(zip));
    }

    /// <summary>Un envoi refusé par le contrôle des hackroms : la partie, l'état et les motifs, sans le fichier ni l'administrateur.</summary>
    [Fact]
    public async Task Export_ListsTheRefusedUploads()
    {
        _db.ScreenUploads();
        _db.MakeAdmin("arbitre");
        var sav = SaveScreeningTests.Black2();
        await _db.StoredSaves().AddAsync("sacha", "b2.sav", SaveScreeningTests.With(sav, SaveScreeningTests.WithImpossibleMove(sav)));
        await using (var db = _db.NewContext())
            Assert.True((await _db.RefusedUploads().RejectAsync("arbitre", (await db.RefusedUploads.SingleAsync()).Id)).Ok);

        using var zip = await ExportAsync();

        var text = AccountText(zip);
        var upload = JsonNode.Parse(text)!["Envois refusés"]![0]!;
        Assert.Equal(("b2.sav", "Noire 2 — Ludo", "Rejeté par l'administration (fichier supprimé)",
                "1 Pokémon a des capacités impossibles (Boîte 1, case 1 : Ratentif, Frappe Psy)"),
            ((string?)upload["Fichier"], (string?)upload["Partie"], (string?)upload["État"], (string?)upload["Motifs"]));
        Assert.DoesNotContain("arbitre", text, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] Pikachu() => new PK7 { Species = 25, CurrentLevel = 12, Nickname = "Pika", IsNicknamed = true }.Data.ToArray();

    /// <summary>Un compte qui a un peu de tout, avec des secrets qui ne doivent jamais sortir.</summary>
    private async Task<int> FillAccountAsync()
    {
        Assert.True((await _db.StoredSaves().AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save())).Ok);
        var saveId = _db.StoredSaveId("sacha", "noir2.sav");
        await using var db = _db.NewContext();
        var user = await db.Users.SingleAsync(u => u.Id == "sacha");
        (user.UserName, user.Email, user.PasswordHash, user.SecurityStamp) = ("Sacha", "sacha@kanto.fr", "HASH-SECRET", "TAMPON-SECRET");
        (user.Theme, user.Audience, user.PublicPages, user.FriendCode) = (SiteThemes.Pokedex, ProfileAudience.Friends, PublicPages.Park, "ABCD-EFGH");
        user.SortPreferences = """{"collection":"espece"}""";
        (user.SuspendedUntil, user.SuspensionReason) = (DateTime.MaxValue, "Triche à la GTS.");
        (user.RulesVersion, user.RulesAcceptedAt) = (3, new DateTime(2026, 12, 25, 10, 30, 0, DateTimeKind.Utc));
        db.Users.Single(u => u.Id == "ondine").UserName = "Ondine";
        var group = new StorageGroup { OwnerId = "sacha", Name = "Équipe : A", CreatedAt = DateTime.UtcNow };
        db.StorageGroups.Add(group);
        await db.SaveChangesAsync();
        db.BankPokemon.AddRange(
            Mon(null, "Pika"), Mon(group.Id, "Pikachu"),
            new BankPokemon { OwnerId = "sacha", StoredSaveId = saveId, Data = Pikachu(), Extension = "pk5", Species = 25, SpeciesName = "Pikachu", Nickname = "Pikachu" });
        db.GtsPokemon.Add(new GtsPokemon { OwnerId = "sacha", Status = GtsStatus.Received, Data = Pikachu(), Extension = "pk7", Species = 64,
            SpeciesName = "Kadabra", Nickname = "Kadabra", Level = 30, CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow });
        db.RibbonTrackers.Add(new RibbonTracker { OwnerId = "sacha", Fingerprint = "x", Data = Pikachu(), Context = (byte)EntityContext.Gen7,
            Species = 25, SpeciesName = "Pikachu", Nickname = "Pika", Level = 12, CreatedAt = DateTime.UtcNow });
        db.Friendships.AddRange(new Friendship { UserId = "sacha", FriendId = "ondine", Since = DateTime.UtcNow },
            new Friendship { UserId = "ondine", FriendId = "sacha", Since = DateTime.UtcNow });
        db.PlayerBlocks.Add(new PlayerBlock { BlockerId = "sacha", BlockedId = "ondine", CreatedAt = DateTime.UtcNow });
        db.TradeRecords.Add(new TradeRecord { At = DateTime.UtcNow, FirstId = "ondine", SecondId = "sacha", FirstGave = 67, FirstGaveEvolvedTo = 68, SecondGave = 25 });
        db.TradeRecords.Add(new TradeRecord { At = DateTime.UtcNow, FirstId = "arbitre", SecondId = "ondine", FirstGave = 1, SecondGave = 4 }); // pas le sien
        db.SyncDevices.Add(new SyncDevice { OwnerId = "sacha", Name = "3DS du salon", TokenHash = "JETON-SECRET", LinkedAt = DateTime.UtcNow });
        db.SyncPairingCodes.Add(new SyncPairingCode { OwnerId = "sacha", Code = "654321", ExpiresAt = DateTime.UtcNow.AddHours(1) });
        db.AdminActions.Add(new AdminAction { At = DateTime.UtcNow, ActorId = "arbitre", ActorPseudo = "Arbitre", TargetId = "sacha",
            TargetPseudo = "Sacha", Kind = AdminActionKind.Suspended, Detail = "définitivement", Reason = "Triche à la GTS." });
        await db.SaveChangesAsync();
        return saveId;
    }

    private static BankPokemon Mon(int? groupId, string nickname) => new()
    {
        OwnerId = "sacha", StorageGroupId = groupId, Data = Pikachu(), Extension = "pk7", Species = 25, SpeciesName = "Pikachu",
        Nickname = nickname, Level = 12, OriginalTrainer = "Sacha", DepositedAt = DateTime.UtcNow,
    };

    [Fact]
    public async Task Export_HasTheWholeAccount_ThePokemonAndTheSaves_ButNoSecret()
    {
        var saveId = await FillAccountAsync();
        var backups = Path.Combine(_db.BackupRoot, "sacha");
        Directory.CreateDirectory(backups);
        foreach (var name in new[] { $"s{saveId}_avant.sav", $"s{saveId}_apres.sav", "s999_autre.sav" })
            await File.WriteAllBytesAsync(Path.Combine(backups, name), [1]);
        int version;
        await using (var db = _db.NewContext())
            version = (await db.StoredSaves.SingleAsync(s => s.Id == saveId)).Version;

        using var zip = await ExportAsync();

        // Fichiers : Pokémon du stockage interne par groupe (pas ceux des sauvegardes), GTS, rubans, sauvegarde telle quelle.
        Assert.Equal(Pikachu(), Read(zip, "pokemon/Stockage interne/0001 Pikachu (Pika).pk7"));
        Assert.Equal(Pikachu(), Read(zip, "pokemon/Équipe _ A/0001 Pikachu.pk7"));
        Read(zip, "pokemon/GTS/0001 Kadabra.pk7");
        Read(zip, "rubans-suivis/0001 Pikachu (Pika).pk7");
        Assert.Equal(_db.StoredData(saveId), Read(zip, $"sauvegardes/{saveId} - noir2.sav"));
        Assert.Equal(6, zip.Entries.Count); // et rien d'autre (pas les Pokémon lus dans la sauvegarde, pas les copies)

        var text = AccountText(zip);
        foreach (var secret in new[] { "HASH-SECRET", "TAMPON-SECRET", "JETON-SECRET", "654321", "Arbitre" })
            Assert.DoesNotContain(secret, text);
        var account = JsonNode.Parse(text)!;
        var me = account["Compte"]!;
        Assert.Equal(("Sacha", "sacha@kanto.fr", "Pokédex", "Amis seulement", "ABCD-EFGH"),
            ((string?)me["Pseudo"], (string?)me["Adresse mail"], (string?)me["Thème"], (string?)me["Profil visible de"], (string?)me["Code ami"]));
        Assert.Equal(["Parc"], me["Pages publiques"]!.AsArray().Select(p => (string?)p));
        Assert.Equal("espece", (string?)me["Préférences"]!["collection"]);
        Assert.Equal(("définitivement", "Triche à la GTS."), ((string?)me["Suspension en cours"]!["Durée"], (string?)me["Suspension en cours"]!["Motif"]));
        Assert.Equal((3, "25/12/2026 11:30"), ((int)me["Règlement accepté"]!["Version"]!, (string?)me["Règlement accepté"]!["Date"])); // heure de Paris
        var action = account["Actions des administrateurs sur ce compte"]![0]!;
        Assert.Equal(("Suspension définitivement", "Triche à la GTS."), ((string?)action["Action"], (string?)action["Motif"]));

        var stored = account["Stockage interne"]!;
        Assert.Equal("Équipe : A", (string?)stored["Groupes"]![0]!["Nom"]);
        var pika = stored["Pokémon"]!["Stockage interne"]![0]!;
        Assert.Equal(("Pikachu", "Pika", 12, "Sacha"), ((string?)pika["Espèce"], (string?)pika["Surnom"], (int)pika["Niveau"]!, (string?)pika["Dresseur d'origine"]));
        Assert.Null(stored["Pokémon"]!["Équipe : A"]![0]!["Surnom"]); // surnom = espèce : pas répété

        var save = account["Sauvegardes stockées"]![0]!;
        Assert.Equal(("noir2.sav", 2), ((string?)save["Nom"], (int)save["Copies de sécurité"]!));
        Assert.Equal("Ondine", (string?)account["Amis"]!["Amis"]![0]!["Pseudo"]);
        Assert.Equal("Ondine", (string?)account["Amis"]!["Joueurs bloqués"]![0]!["Pseudo"]);
        var trade = Assert.Single(account["Échanges"]!.AsArray())!;
        Assert.Equal(("Ondine", "Pikachu", "Machopeur (devenu Mackogneur)"), ((string?)trade["Avec"], (string?)trade["Donné"], (string?)trade["Reçu"]));
        Assert.Equal("Reçu en échange (boîte de réception)", (string?)account["GTS"]![0]!["État"]);
        Assert.Equal("3DS du salon", (string?)account["Consoles 3DS"]![0]!["Nom"]);

        // Pas un téléchargement pour la règle anti-copie : la sauvegarde n'a pas changé.
        await using (var db = _db.NewContext())
            Assert.Equal(version, (await db.StoredSaves.SingleAsync(s => s.Id == saveId)).Version);
    }

    [Fact]
    public async Task Export_OfAnEmptyAccount_StillDescribesIt()
    {
        using var zip = await ExportAsync("ondine");
        Assert.Equal([PersonalDataService.AccountFile], zip.Entries.Select(e => e.FullName));
        var account = JsonNode.Parse(AccountText(zip))!;
        Assert.Equal("ondine", (string?)account["Compte"]!["Identifiant"]);
        Assert.Null(account["Compte"]!["Suspension en cours"]);
        Assert.Null(account["Compte"]!["Règlement accepté"]); // jamais demandé à ce compte
        Assert.Empty(account["Sauvegardes stockées"]!.AsArray());
        Assert.Contains("ne sont pas dans cet export", (string?)account["Export"]!["Copies de sécurité"]);
    }

    [Fact]
    public async Task Export_DoesNotNameAPartner_WhoHidesItsProfile()
    {
        await FillAccountAsync();
        await using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == "ondine").ExecuteUpdateAsync(u => u.SetProperty(x => x.Audience, ProfileAudience.Nobody));

        using var zip = await ExportAsync();
        var trade = Assert.Single(JsonNode.Parse(AccountText(zip))!["Échanges"]!.AsArray())!;
        Assert.Equal("un dresseur", (string?)trade["Avec"]); // comme sur la GTS
    }

    [Fact]
    public async Task Export_OfAMissingAccount_IsRefused()
    {
        using var output = new MemoryStream();
        Assert.False(await Service().WriteAsync("personne", output));
        Assert.Equal(0, output.Length);
    }

    [Theory]
    [InlineData("noir2.sav", "noir2.sav")]
    [InlineData("a/b\\c:d*e?f\"g<h>i|j", "a_b_c_d_e_f_g_h_i_j")]
    [InlineData("  ..  ", "_")]
    public void SafeName_KeepsOnlyCharactersAllowedEverywhere(string name, string expected) =>
        Assert.Equal(expected, PersonalDataService.SafeName(name));

    [Fact]
    public void SafeName_And_FileName_StayShort()
    {
        Assert.Equal(60, PersonalDataService.SafeName(new string('x', 200)).Length);
        var today = ModerationService.ParisTime(DateTime.UtcNow);
        Assert.Equal($"donnees-sacha-{today:yyyy-MM-dd}.zip", Service().FileName("Sacha"));
    }

    [Fact]
    public void Exports_AreLimitedPerAccount()
    {
        using var limiter = new AccountLimiter();
        for (var i = 0; i < AccountLimiter.ExportsPerHour; i++)
            Assert.True(limiter.TryExport("sacha"));
        Assert.False(limiter.TryExport("sacha"));
        Assert.True(limiter.TryExport("ondine")); // chaque compte a les siens
    }

    /// <summary>Souvenirs des transferts, Pokémon donnés et partie refusée : dans l'export du compte concerné, sans nommer l'autre.</summary>
    [Fact]
    public async Task Export_HasTheMemories_TheGifts_AndTheRefusedGames_OfThisAccountOnly()
    {
        var gen3 = new PK3 { Species = 143, PID = 5, TID16 = 1, OriginalTrainerName = "SACHA" };
        var gen4 = new PK4 { Species = 25, PID = 6, TID16 = 1, OriginalTrainerName = "SACHA" };
        await using (var db = _db.NewContext())
        {
            db.AddRange(new Gen2Memory { OwnerId = "sacha", Fingerprint = "g12:a", Friendship = 200 }, new Gen2Memory { OwnerId = "ondine", Fingerprint = "g12:b" },
                new Gen3Memory { OwnerId = "sacha", Fingerprint = "g12:a", Data = BankService.StoredData(gen3) },
                new TransferMemory { OwnerId = "sacha", Fingerprint = "pid:c", Generation = 4, Data = BankService.StoredData(gen4) },
                new GivenPokemon { OwnerId = "sacha", Fingerprint = "pid:donné", HolderId = "ondine", CurrentFingerprint = "pid:donné", GivenAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }
        byte[] Game(int hours) => new SAV5B2W2 { OT = "Ludo", TID16 = 1, PlayedHours = hours }.Write().ToArray();
        Assert.True((await _db.StoredSaves().AddAsync("ondine", "b2.sav", Game(1))).Ok);
        Assert.False((await _db.StoredSaves().AddAsync("sacha", "la-mienne.sav", Game(20))).Ok);

        using var zip = await ExportAsync();
        var account = JsonNode.Parse(AccountText(zip))!;
        var memories = account["Souvenirs des transferts"]!.AsArray();
        Assert.Equal([2, 3, 4], memories.Select(m => (int)m!["Génération"]!));
        Assert.Equal(200, (int)memories[0]!["Bonheur"]!);
        Assert.Equal(BankService.StoredData(gen3), Read(zip, (string)memories[1]!["Fichier"]!));
        Assert.EndsWith(".pk4", (string)memories[2]!["Fichier"]!);
        Assert.Equal("pid:donné", (string)Assert.Single(account["Pokémon donnés"]!.AsArray())!["Empreinte du Pokémon"]!);
        var refused = Assert.Single(account["Parties refusées, déjà stockées par un autre compte"]!.AsArray())!;
        Assert.Equal(("la-mienne.sav", "20 h 00"), ((string)refused["Fichier"]!, (string)refused["Temps de jeu"]!));
        Assert.DoesNotContain("ondine", AccountText(zip));
    }
}
