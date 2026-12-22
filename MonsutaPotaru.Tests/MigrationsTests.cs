using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Migrations qui modifient des données (pas seulement le schéma), passées sur une vraie base SQLite en mémoire.</summary>
public sealed class MigrationsTests : IDisposable
{
    private static readonly string[] Owners = ["sacha", "ondine"];

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly DbContextOptions<ApplicationDbContext> _options;

    public MigrationsTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
    }

    public void Dispose() => _connection.Dispose();

    private ApplicationDbContext NewContext() => new(_options);

    /// <summary>
    /// Compte ajouté en SQL, avec les seules colonnes d'origine d'Identity : le modèle actuel a des colonnes (Theme...) que
    /// la base, migrée seulement jusqu'à une étape plus ancienne, n'a pas encore.
    /// </summary>
    private static Task<int> AddUserAsync(ApplicationDbContext db, string id, string userName, string? phone = null, bool twoFactor = false) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO AspNetUsers (Id, UserName, EmailConfirmed, PhoneNumber, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount)
            VALUES ({id}, {userName}, 0, {phone}, {phone is not null}, {twoFactor}, 1, 0)
            """);

    /// <summary>
    /// Compte ajouté en SQL avec les colonnes que la table a eues jusqu'à la migration Supervision (sans
    /// <c>LastSeenAt</c>) : pour une base migrée à une étape d'après Friends (Audience, PublicPages sans valeur par défaut).
    /// </summary>
    private static Task<int> AddAccountBeforeSupervisionAsync(ApplicationDbContext db, string id, string userName, string? sortPreferences = null) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO AspNetUsers (Id, UserName, EmailConfirmed, PhoneNumberConfirmed, TwoFactorEnabled, LockoutEnabled, AccessFailedCount,
                CollectionLimit, Audience, PublicPages, SortPreferences)
            VALUES ({id}, {userName}, 0, 0, 0, 1, 0, {CollectionCapacity.DefaultLimit}, 0, {(int)PublicPages.All}, {sortPreferences})
            """);

    /// <summary>
    /// Pikachu ajouté en SQL au stockage interne d'un compte, avec les seules colonnes que la table a à cette étape (les
    /// autres colonnes obligatoires à 0, ou vides) ; son numéro.
    /// </summary>
    private static Task<int> AddPikachuAsync(ApplicationDbContext db, string owner) => InsertAsync(db, "BankPokemon", new()
    {
        ["OwnerId"] = owner, ["Species"] = 25, ["SpeciesName"] = "Pikachu", ["Nickname"] = "Pikachu", ["Level"] = 10,
        ["DepositedAt"] = DateTime.UtcNow, ["Data"] = new byte[] { 1 },
    });

    /// <summary>
    /// Ligne ajoutée en SQL avec les valeurs <paramref name="known"/> et les seules colonnes que la table a à cette étape
    /// (les autres colonnes obligatoires à 0, ou vides) ; son numéro.
    /// </summary>
    private static async Task<int> InsertAsync(ApplicationDbContext db, string table, Dictionary<string, object?> known)
    {
        var columns = await db.Database.SqlQueryRaw<ColumnRow>($"SELECT name AS Name, type AS Type, \"notnull\" AS IsRequired, pk AS IsKey FROM pragma_table_info('{table}')").ToListAsync();
        var values = columns.Where(c => known.ContainsKey(c.Name) || (c.IsKey == 0 && c.IsRequired == 1))
            .Select(c => (c.Name, Value: known.GetValueOrDefault(c.Name) ?? (c.Type == "TEXT" ? "" : 0))).ToList();
        var sql = $"INSERT INTO {table} ({string.Join(", ", values.Select(v => v.Name))}) VALUES ({string.Join(", ", values.Select((_, i) => $"{{{i}}}"))})";
        await db.Database.ExecuteSqlRawAsync(sql, values.Select(v => v.Value));
        return await db.Database.SqlQueryRaw<int>("SELECT CAST(last_insert_rowid() AS INTEGER) AS Value").SingleAsync();
    }

    /// <summary>
    /// <c>GtsWishes</c> : la demande de chaque offre (colonnes <c>Wanted…</c>) devient sa première demande, critères compris ;
    /// le retour la remet dans les colonnes.
    /// </summary>
    [Fact]
    public async Task GtsWishes_TheWantedPokemonBecomesTheFirstWish()
    {
        const string before = "20261215180000_Moderation";
        await using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(before);
        await InsertAsync(db, "AspNetUsers", new() { ["Id"] = "sacha", ["UserName"] = "sacha" });
        var strict = await InsertAsync(db, "GtsPokemon", new()
        {
            ["OwnerId"] = "sacha", ["Species"] = 64, ["WantedSpecies"] = 67, ["WantedMinLevel"] = 20, ["WantedMaxLevel"] = 40,
            ["WantedGender"] = 1, ["WantedShiny"] = true, ["WantedLegalOnly"] = true,
        });
        var any = await InsertAsync(db, "GtsPokemon", new() { ["OwnerId"] = "sacha", ["Species"] = 120, ["WantedSpecies"] = 25 });

        await migrator.MigrateAsync();
        var wishes = await db.GtsWishes.AsNoTracking().OrderBy(w => w.GtsPokemonId).ToListAsync();
        Assert.Equal(2, wishes.Count);
        Assert.Equal((strict, (ushort)67, (byte?)20, (byte?)40, (byte?)1, (bool?)true, true),
            (wishes[0].GtsPokemonId, wishes[0].Species, wishes[0].MinLevel, wishes[0].MaxLevel, wishes[0].Gender, wishes[0].Shiny, wishes[0].LegalOnly));
        Assert.Equal((any, (ushort)25, (byte?)null, (byte?)null, (byte?)null, (bool?)null, false),
            (wishes[1].GtsPokemonId, wishes[1].Species, wishes[1].MinLevel, wishes[1].MaxLevel, wishes[1].Gender, wishes[1].Shiny, wishes[1].LegalOnly));
        // Une deuxième demande, perdue au retour : seule la première revient dans les colonnes.
        db.GtsWishes.Add(new GtsWish { GtsPokemonId = strict, Species = 1 });
        await db.SaveChangesAsync();

        await migrator.MigrateAsync(before); // et retour
        var back = await db.Database.SqlQueryRaw<int>("SELECT WantedSpecies AS Value FROM GtsPokemon ORDER BY Id").ToListAsync();
        Assert.Equal([67, 25], back);
        Assert.Equal(20, await db.Database.SqlQueryRaw<int>($"SELECT WantedMinLevel AS Value FROM GtsPokemon WHERE Id = {strict}").SingleAsync());
    }

    private sealed class ColumnRow
    {
        public string Name { get; init; } = "";
        public string Type { get; init; } = "";
        public int IsRequired { get; init; }
        public int IsKey { get; init; }
    }

    /// <summary>
    /// <c>StorageGroups</c> : les Pokémon du stockage interne et le living dex global gardent « Stockage interne » (pas de
    /// groupe) ; le retour enlève la table et les colonnes sans perdre de ligne.
    /// </summary>
    [Fact]
    public async Task StorageGroups_LeavesEverythingInTheDefaultGroup()
    {
        const string before = "20261203180000_PokemonMoved"; // juste avant StorageGroups
        using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(before);
        await AddAccountBeforeSupervisionAsync(db, "sacha", "Sacha");
        var pikachu = await AddPikachuAsync(db, "sacha");
        await db.Database.ExecuteSqlRawAsync("INSERT INTO LivingDexes (OwnerId, Game, Shiny, CreatedAt) VALUES ('sacha', {0}, 0, '2026-12-01')",
            (int)LivingDexGame.Global);

        await migrator.MigrateAsync();
        Assert.Equal((pikachu, (int?)null), await db.BankPokemon.Select(p => ValueTuple.Create(p.Id, p.StorageGroupId)).SingleAsync());
        Assert.Null(await db.LivingDexes.Select(d => d.StorageGroupId).SingleAsync());
        db.StorageGroups.Add(new StorageGroup { OwnerId = "sacha", Name = "Chromatiques", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await migrator.MigrateAsync(before); // et retour
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM BankPokemon").SingleAsync());
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM LivingDexes").SingleAsync());
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'StorageGroups'").SingleAsync());
    }

    /// <summary>
    /// <c>InviteCodes</c> : l'ancien code commun (SiteSettings) ne permet plus de s'inscrire, les autres réglages restent ;
    /// le retour enlève la table.
    /// </summary>
    [Fact]
    public async Task InviteCodes_RemovesTheSharedCode_AndKeepsTheOtherSettings()
    {
        const string before = "20261211180145_PokemonOrigins"; // juste avant InviteCodes
        using var db = NewContext();
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync(before);
        await db.Database.ExecuteSqlRawAsync("INSERT INTO SiteSettings (Key, Value, UpdatedAt) VALUES ('InviteCode', 'pokeamis', '2026-12-01'), ('MenuRights', 'x', '2026-12-01')");

        await migrator.MigrateAsync();
        Assert.Equal(["MenuRights"], await db.SiteSettings.Select(s => s.Key).ToListAsync());
        db.InviteCodes.Add(new InviteCode { Code = "ABCDEFGH", CreatedAt = DateTime.UtcNow });
        await db.SaveChangesAsync();

        await migrator.MigrateAsync(before); // et retour
        Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'InviteCodes'").SingleAsync());
    }

    /// <summary>
    /// Les migrations décrivent tout le modèle (une migration écrite à la main, sans <c>dotnet ef</c>, ne doit rien
    /// oublier) ; la dernière, <c>ChessCaptures</c>, garde les parties déjà enregistrées, à 0 pièce prise.
    /// </summary>
    [Fact]
    public async Task Migrations_MatchTheModel_AndChessCapturesKeepsOldGames()
    {
        await using var db = NewContext();
        Assert.False(db.Database.HasPendingModelChanges());
        var migrator = db.GetService<IMigrator>();
        await migrator.MigrateAsync("ChessRecords");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO ChessRecords (At, WhiteId, BlackId, WhiteTeam, BlackTeam, Moves, "End", WinnerId)
            VALUES ('2026-11-22 12:00:00', 'sacha', 'ondine', 'psy', 'feu', 12, 'Forfeit', 'sacha')
            """);
        await migrator.MigrateAsync();
        var old = await db.ChessRecords.SingleAsync();
        Assert.Equal((12, 0, 0), (old.Moves, old.WhiteCaptures, old.BlackCaptures));
        await migrator.MigrateAsync("ChessRecords"); // retour
        Assert.Equal(1, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM ChessRecords").SingleAsync());
    }

    /// <summary>
    /// Sauvegarde stockée de sacha écrite en SQL : le modèle d'EF a des colonnes (Money, BattlePoints) que la base, migrée
    /// jusqu'à une migration plus ancienne, n'a pas encore. Rend son identifiant.
    /// </summary>
    private static async Task<int> AddSaveAsync(ApplicationDbContext db, string identity, string file, string game, string trainer)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO StoredSaves (OwnerId, IdentityKey, FileName, Data, GameName, Generation, TrainerName, TrainerId, PlayTimeSeconds,
                PokemonCount, UploadedAt, UpdatedAt, DownloadedSinceModification, Version)
            VALUES ('sacha', {identity}, {file}, X'', {game}, 0, {trainer}, '', 0, 0, '2026-01-01 00:00:00', '2026-01-01 00:00:00', 0, 0)
            """);
        return await db.StoredSaves.Where(s => s.IdentityKey == identity).Select(s => s.Id).SingleAsync();
    }

    [Fact]
    public async Task JournalFileNames_AddsTheFileName_OfSavesThatStillExist()
    {
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261016182506_SpriteDetails"); // juste avant JournalFileNames
            await AddUserAsync(db, "sacha", "sacha");
            var saveId = await AddSaveAsync(db, "cle", "rouge.sav", "Rouge / Bleu", "Red");
            db.WalletOperations.AddRange(
                new WalletOperation { OwnerId = "sacha", StoredSaveId = saveId, SaveLabel = "Rouge / Bleu — Red" },
                new WalletOperation { OwnerId = "sacha", SaveLabel = "Noire — Ghal" }, // sauvegarde supprimée depuis
                new WalletOperation { OwnerId = "sacha" }, // achat d'emplacements : pas de sauvegarde
                new WalletOperation { OwnerId = "sacha", StoredSaveId = saveId, SaveLabel = "Rouge / Bleu — Red\nancien.sav" });
            await db.SaveChangesAsync();
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal(["Rouge / Bleu — Red\nrouge.sav", "Noire — Ghal", "", "Rouge / Bleu — Red\nancien.sav"],
                await db.WalletOperations.OrderBy(o => o.Id).Select(o => o.SaveLabel).ToListAsync());

            await db.GetService<IMigrator>().MigrateAsync("20261016182506_SpriteDetails"); // et retour
            Assert.Equal(["Rouge / Bleu — Red", "Noire — Ghal", "", "Rouge / Bleu — Red"],
                await db.WalletOperations.OrderBy(o => o.Id).Select(o => o.SaveLabel).ToListAsync());
        }
    }

    [Fact]
    public async Task GameGroupNames_RenamesTheCodesOfGameGroups()
    {
        const string before = "20261022190816_LivingDexes"; // juste avant GameGroupNames
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "sacha");
            await AddSaveAsync(db, "a", "soulsilver.sav", "HGSS", "Ghal");
            await AddSaveAsync(db, "b", "rubis.sav", "RS", "Ghal");
            await AddSaveAsync(db, "c", "platine.sav", "Platine", "Lucas");
            db.WalletOperations.AddRange(
                new WalletOperation { OwnerId = "sacha", SaveLabel = "HGSS — Ghal\nsoulsilver.sav" },
                new WalletOperation { OwnerId = "sacha", SaveLabel = "RSE — Ghal" }, // « RS — » ne doit pas le prendre
                new WalletOperation { OwnerId = "sacha", SaveLabel = "Platine — Lucas" });
            await db.SaveChangesAsync();
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal(["Or HeartGold / Argent SoulSilver", "Rubis / Saphir", "Platine"],
                await db.StoredSaves.OrderBy(s => s.Id).Select(s => s.GameName).ToListAsync());
            Assert.Equal(["Or HeartGold / Argent SoulSilver — Ghal\nsoulsilver.sav", "Rubis / Saphir / Émeraude — Ghal", "Platine — Lucas"],
                await db.WalletOperations.OrderBy(o => o.Id).Select(o => o.SaveLabel).ToListAsync());

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour
            Assert.Equal(["HGSS", "RS", "Platine"], await db.StoredSaves.OrderBy(s => s.Id).Select(s => s.GameName).ToListAsync());
            Assert.Equal(["HGSS — Ghal\nsoulsilver.sav", "RSE — Ghal", "Platine — Lucas"],
                await db.WalletOperations.OrderBy(o => o.Id).Select(o => o.SaveLabel).ToListAsync());
        }
    }
    [Fact]
    public async Task RemovePhoneAndTwoFactor_ClearsPhoneNumbers_AndTwoFactorData()
    {
        const string before = "20261025202449_SyncSaveLocations"; // juste avant RemovePhoneAndTwoFactor
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "sacha@kanto.fr", phone: "0612345678", twoFactor: true);
            await AddUserAsync(db, "ondine", "ondine@azuria.fr");
            db.UserTokens.AddRange(
                new IdentityUserToken<string> { UserId = "sacha", LoginProvider = "[AspNetUserStore]", Name = "AuthenticatorKey", Value = "cle" },
                new IdentityUserToken<string> { UserId = "sacha", LoginProvider = "[AspNetUserStore]", Name = "RecoveryCodes", Value = "codes" },
                new IdentityUserToken<string> { UserId = "sacha", LoginProvider = "Autre", Name = "AuthenticatorKey", Value = "garde" });
            await db.SaveChangesAsync();
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            var sacha = await db.Users.SingleAsync(u => u.Id == "sacha");
            Assert.Equal((null, false, false), (sacha.PhoneNumber, sacha.PhoneNumberConfirmed, sacha.TwoFactorEnabled));
            Assert.Equal("sacha@kanto.fr", sacha.UserName); // le reste ne bouge pas
            Assert.Equal("garde", Assert.Single(await db.UserTokens.ToListAsync()).Value);

            await db.GetService<IMigrator>().MigrateAsync(before); // retour : rien à remettre
            Assert.Equal(2, await db.Users.CountAsync());
        }
    }
    [Fact]
    public async Task RolesAndInviteCode_GivesTheStandardRole_ToExistingAccounts()
    {
        const string before = "20261026171901_RemovePhoneAndTwoFactor"; // juste avant RolesAndInviteCode
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "Sacha");
            await AddUserAsync(db, "ondine", "ondine@azuria.fr");
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal([SiteRoles.Admin, SiteRoles.Standard], await db.Roles.OrderBy(r => r.Name).Select(r => r.Name!).ToListAsync());
            Assert.Equal([("ondine", SiteRoles.StandardId), ("sacha", SiteRoles.StandardId)],
                (await db.UserRoles.OrderBy(r => r.UserId).ToListAsync()).Select(r => (r.UserId, r.RoleId)).ToList());

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour
            Assert.Empty(await db.UserRoles.ToListAsync());
            Assert.Empty(await db.Roles.ToListAsync());
        }
    }
    [Fact]
    public async Task ProfileVisibility_MakesExistingAccountsPublic_WithAllTheirPages()
    {
        const string before = "20261026181527_UserTheme"; // juste avant ProfileVisibility
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "Sacha");
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            var sacha = await db.Users.SingleAsync(u => u.Id == "sacha");
            Assert.Equal((ProfileAudience.Everyone, PublicPages.All), (sacha.Audience, sacha.PublicPages));
        }
    }

    [Fact]
    public async Task StatisticsVisibility_ChecksTheNewPage_ForEveryAccount()
    {
        const string before = "20261108182428_SortPreferences"; // juste avant StatisticsVisibility
        using (var db = NewContext())
        {
            // Comptes ajoutés avant Friends : ensuite, des colonnes sans valeur par défaut (Audience) demanderaient le modèle actuel.
            await db.GetService<IMigrator>().MigrateAsync("20261026185115_ProfileVisibility");
            await AddUserAsync(db, "sacha", "Sacha");
            await AddUserAsync(db, "ondine", "Ondine");
            await db.Database.ExecuteSqlRawAsync("UPDATE AspNetUsers SET PublicPages = 2 WHERE Id = 'ondine';"); // le parc seul
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal([PublicPages.Park | PublicPages.Statistics | PublicPages.Completion, PublicPages.All],
                await db.Users.OrderBy(u => u.Id).Select(u => u.PublicPages).ToListAsync());

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour : la case disparaît
            Assert.Equal([2, 15], await db.Database.SqlQueryRaw<int>("SELECT PublicPages AS Value FROM AspNetUsers ORDER BY Id").ToListAsync());
        }
    }

    [Fact]
    public async Task CompletionChallenge_ChecksTheNewPage_ForEveryAccount()
    {
        const string before = "20261111103253_RibbonTrackers"; // juste avant CompletionChallenge
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync("20261026185115_ProfileVisibility");
            await AddUserAsync(db, "sacha", "Sacha");
            await AddUserAsync(db, "ondine", "Ondine");
            await db.Database.ExecuteSqlRawAsync("UPDATE AspNetUsers SET PublicPages = 2 WHERE Id = 'ondine';"); // le parc seul
            await db.GetService<IMigrator>().MigrateAsync(before);
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal([PublicPages.Park | PublicPages.Statistics | PublicPages.Completion, PublicPages.All],
                await db.Users.OrderBy(u => u.Id).Select(u => u.PublicPages).ToListAsync());

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour : la case et la table disparaissent
            Assert.Equal([18, 31], await db.Database.SqlQueryRaw<int>("SELECT PublicPages AS Value FROM AspNetUsers ORDER BY Id").ToListAsync());
            Assert.Equal(0, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'Completions'").SingleAsync());
        }
    }

    [Fact]
    public async Task ParkLandscapes_TurnsEachPark_IntoAForest()
    {
        const string before = "20261031095313_ParkExpansions"; // juste avant ParkLandscapes
        int pikachu, misty;
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "Sacha");
            await AddUserAsync(db, "ondine", "Ondine");
            await db.Database.ExecuteSqlRawAsync("UPDATE AspNetUsers SET ParkExpansions = 2 WHERE Id = 'sacha';");
            // En SQL : la table a changé depuis (groupes du stockage interne), le modèle actuel ne convient plus.
            (pikachu, misty) = (await AddPikachuAsync(db, Owners[0]), await AddPikachuAsync(db, Owners[1]));
            var at = new DateTime(2026, 10, 31, 10, 0, 0, DateTimeKind.Utc);
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"INSERT INTO ParkMembers (BankPokemonId, OwnerId, AddedAt) VALUES ({pikachu}, 'sacha', {at}), ({misty}, 'ondine', {at})");
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            var parks = await db.Parks.OrderBy(p => p.OwnerId).ToListAsync();
            Assert.Equal([("ondine", ParkLandscape.Forest, 0), ("sacha", ParkLandscape.Forest, 2)],
                parks.Select(p => (p.OwnerId, p.Landscape, p.Expansions)));
            Assert.Equal([(pikachu, parks[1].Id), (misty, parks[0].Id)],
                (await db.ParkMembers.OrderBy(m => m.BankPokemonId).ToListAsync()).Select(m => (m.BankPokemonId, m.ParkId)));

            // Et retour : Pikachu, parti à la plage, quitte le parc ; la Forêt redevient le parc avec ses agrandissements
            var beach = new Park { OwnerId = "sacha", Landscape = ParkLandscape.Beach, Expansions = 1 };
            db.Parks.Add(beach);
            await db.SaveChangesAsync();
            await db.ParkMembers.Where(m => m.BankPokemonId == pikachu).ExecuteUpdateAsync(m => m.SetProperty(x => x.ParkId, beach.Id));
            await db.GetService<IMigrator>().MigrateAsync(before);
            Assert.Equal([0, 2], await db.Database.SqlQueryRaw<int>("SELECT ParkExpansions AS Value FROM AspNetUsers ORDER BY Id").ToListAsync());
            Assert.Equal([misty], await db.Database.SqlQueryRaw<int>("SELECT BankPokemonId AS Value FROM ParkMembers").ToListAsync());
        }
    }

    [Fact]
    public async Task Friends_TurnsPrivateProfiles_IntoNobody()
    {
        const string before = "20261026185115_ProfileVisibility"; // juste avant Friends
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            await AddUserAsync(db, "sacha", "Sacha");
            await AddUserAsync(db, "ondine", "Ondine");
            await db.Database.ExecuteSqlRawAsync("UPDATE AspNetUsers SET ProfilePrivate = 1 WHERE Id = 'ondine';");
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal([("ondine", ProfileAudience.Nobody), ("sacha", ProfileAudience.Everyone)],
                (await db.Users.OrderBy(u => u.Id).Select(u => new { u.Id, u.Audience }).ToListAsync()).Select(u => (u.Id, u.Audience)).ToList());
            await db.Database.ExecuteSqlRawAsync("UPDATE AspNetUsers SET Audience = 1 WHERE Id = 'sacha';"); // amis seulement

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour : amis seulement et personne redeviennent privés
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM AspNetUsers WHERE ProfilePrivate = 1").SingleAsync());
        }
    }

    [Fact]
    public async Task HybridBattleDefault_KeepsStackedScreens_ForExistingAccounts()
    {
        const string before = "20261111174335_CompletionChallenge"; // juste avant HybridBattleDefault
        (string Id, string? Json)[] users =
        [
            ("sacha", null), // rien choisi : empilés, l'ancien défaut
            ("ondine", """{"collection":{"tri":"nom"}}"""), // des tris, pas de disposition : empilés aussi
            ("pierre", """{"combat":"cote"}"""), // disposition choisie : gardée
            ("flora", """{"combat":"hybride"}"""),
            ("major", "pas du json"), // illisible (donc empilés) : réécrit
        ];
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            foreach (var (id, json) in users)
                await AddAccountBeforeSupervisionAsync(db, id, id, json);
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            var migrated = await PreferencesAsync(db);
            Assert.Equal(BattleLayout.Stacked, SortPreferences.FromJson(migrated["sacha"]).Battle);
            var ondine = SortPreferences.FromJson(migrated["ondine"]);
            Assert.Equal((BattleLayout.Stacked, CollectionSortBy.Name), (ondine.Battle, ondine.Collection.By));
            Assert.Equal(BattleLayout.SideBySide, SortPreferences.FromJson(migrated["pierre"]).Battle);
            Assert.Equal(BattleLayout.Hybrid, SortPreferences.FromJson(migrated["flora"]).Battle);
            Assert.Equal(BattleLayout.Stacked, SortPreferences.FromJson(migrated["major"]).Battle);
            db.Users.Add(new ApplicationUser { Id = "aurore", UserName = "aurore" }); // compte créé après : rien d'enregistré, hybride
            await db.SaveChangesAsync();
            Assert.Equal(BattleLayout.Hybrid, SortPreferences.FromJson((await PreferencesAsync(db))["aurore"]).Battle);

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour : « empile » redevient implicite
            var back = await PreferencesAsync(db);
            Assert.Null(back["sacha"]);
            Assert.Equal("""{"collection":{"tri":"nom"}}""", back["ondine"]);
            Assert.Equal("""{"combat":"cote"}""", back["pierre"]);
            Assert.Equal("""{"combat":"hybride"}""", back["flora"]);
            Assert.Equal("""{"combat":"hybride"}""", back["aurore"]);
        }
    }

    /// <summary>
    /// <c>PokemonOwners</c> : les souvenirs des transferts, gardés jusque-là pour tout le serveur, restent, sans compte ; le démarrage
    /// (<see cref="MemoryOwners.FillAsync"/>) les donne à chacun de ceux qui ont le Pokémon. Au retour, un seul exemplaire reste.
    /// </summary>
    [Fact]
    public async Task PokemonOwners_KeepsTheMemories_ThenGivesThemToTheirAccounts()
    {
        const string before = "20261220153210_RulesAcceptance"; // juste avant PokemonOwners
        using (var db = NewContext())
        {
            await db.GetService<IMigrator>().MigrateAsync(before);
            foreach (var owner in Owners)
            {
                await InsertAsync(db, "AspNetUsers", new() { ["Id"] = owner, ["UserName"] = owner });
                var pikachu = await AddPikachuAsync(db, owner);
                await db.Database.ExecuteSqlAsync($"UPDATE BankPokemon SET Fingerprint = 'g12:0001:1:LUDO:172' WHERE Id = {pikachu}");
            }
            await InsertAsync(db, "Gen2Memories", new() { ["Fingerprint"] = "g12:0001:1:LUDO:172", ["Friendship"] = 200, ["RecordedAt"] = DateTime.UtcNow });
            await InsertAsync(db, "Gen2Memories", new() { ["Fingerprint"] = "g12:0002:2:PERDU:1", ["Friendship"] = 5, ["RecordedAt"] = DateTime.UtcNow });
        }

        using (var db = NewContext())
        {
            await db.Database.MigrateAsync();
            Assert.Equal(["", ""], await db.Gen2Memories.Select(m => m.OwnerId).ToListAsync());
            await MemoryOwners.FillAsync(db);
            Assert.Equal([("?", 5), ("ondine", 200), ("sacha", 200)],
                (await db.Gen2Memories.AsNoTracking().ToListAsync()).Select(m => (m.OwnerId, m.Friendship)).Order());

            await db.GetService<IMigrator>().MigrateAsync(before); // et retour : une ligne par empreinte
            Assert.Equal(2, await db.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM Gen2Memories").SingleAsync());
        }
    }

    private static async Task<Dictionary<string, string?>> PreferencesAsync(ApplicationDbContext db) =>
        await db.Database.SqlQueryRaw<PreferencesRow>("SELECT Id, SortPreferences FROM AspNetUsers").ToDictionaryAsync(r => r.Id, r => r.SortPreferences);

    private sealed class PreferencesRow { public string Id { get; init; } = ""; public string? SortPreferences { get; init; } }
}
