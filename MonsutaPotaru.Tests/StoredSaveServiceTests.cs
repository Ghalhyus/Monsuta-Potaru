using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Sauvegardes stockées : unicité sur le serveur, mise à jour, suppression, refus dans la banque.</summary>
public sealed class StoredSaveServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;

    public StoredSaveServiceTests() => _saves = _db.StoredSaves();

    /// <summary>Sauvegarde Noir 2 / Blanc 2 : un Pokémon dans l'équipe (s'il y en a) puis les autres dans la boîte 1.</summary>
    private static byte[] Save(string ot = "Ludo", ushort sid = 54321, int hours = 10, ushort[]? party = null, params ushort[] box)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = 12345, SID16 = sid, PlayedHours = hours };
        var p = 0;
        foreach (var species in party ?? [])
            sav.SetPartySlotAtIndex(SaveSessionTests.CreatePk5(species, 10), p++);
        for (int i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(box[i], 5), 0, i);
        return sav.Write().ToArray();
    }

    private async Task<int> StoredId(string owner) => (await _saves.ListAsync(owner)).Single().Id;

    [Fact]
    public void Identity_DependsOnTrainer()
    {
        static string Key(byte[] data)
        {
            Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
            return SaveIdentity.Of(sav!).Key;
        }
        Assert.Equal(Key(Save(box: 25)), Key(Save(hours: 99, box: 133))); // même partie, plus tard
        Assert.NotEqual(Key(Save()), Key(Save(sid: 1)));
        Assert.NotEqual(Key(Save()), Key(Save(ot: "Autre")));
    }

    [Fact]
    public async Task Add_StoresAllPokemon_ReadOnly()
    {
        var result = await _saves.AddAsync("sacha", "b2.sav", Save(party: [6], box: [25, 133]));
        Assert.True(result.Ok, result.Message);

        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal(3, info.PokemonCount);
        Assert.Equal(10 * 3600, info.PlayTimeSeconds);

        var bank = _db.Bank();
        var items = await bank.GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Save(info.Id));
        Assert.Equal([6, 25, 133], items.Select(p => (int)p.Species)); // équipe puis boîtes
        Assert.All(items, p => Assert.Equal(info.Id, p.StoredSaveId));

        using var db = _db.NewContext();
        Assert.Equal(["Équipe 1", "Boîte 1, case 1", "Boîte 1, case 2"],
            db.BankPokemon.OrderBy(p => p.Position).Select(p => p.Location!).ToList());

        // Lecture seule : absents de « Ma banque », présents dans « Tout ».
        Assert.Empty(await bank.ListAsync("sacha"));
        Assert.Equal(0, await bank.CountAsync("sacha", filter: CollectionFilter.Bank));
        Assert.Equal(3, await bank.CountAsync("sacha"));
    }

    [Fact]
    public async Task Add_SameSaveTwice_IsRefused_EvenForAnotherAccount()
    {
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save(box: 25))).Ok);

        var again = await _saves.AddAsync("sacha", "copie.sav", Save(hours: 20, box: 25));
        Assert.Equal(StoreStatus.AlreadyStored, again.Status);
        Assert.Contains("b2.sav", again.Message);

        var other = await _saves.AddAsync("ondine", "b2.sav", Save(box: 25));
        Assert.Equal(StoreStatus.AlreadyStored, other.Status);
        Assert.Equal(StoredSaveService.OtherAccountMessage, other.Message); // sans dévoiler qui
        Assert.Empty(await _saves.ListAsync("ondine"));
    }

    [Fact]
    public async Task Add_RejectsGarbage()
    {
        var result = await _saves.AddAsync("sacha", "x.sav", new byte[1234]);
        Assert.Equal(StoreStatus.Invalid, result.Status);
    }

    [Fact]
    public async Task Update_ReplacesThePokemon_AndKeepsABackup()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(box: [25, 133]));
        var id = await StoredId("sacha");

        var result = await _saves.UpdateAsync("sacha", id, "b2.sav", Save(hours: 12, box: [1, 4, 7]));
        Assert.True(result.Ok, result.Message);

        var items = await _db.Bank().GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Save(id));
        Assert.Equal([1, 4, 7], items.Select(p => (int)p.Species));
        Assert.Equal(3, Assert.Single(await _saves.ListAsync("sacha")).PokemonCount);
        Assert.Single(Directory.GetFiles(_db.BackupRoot, "*stockee-remplacee*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Admin_ReleasesAGameStoredByAnotherAccount()
    {
        // Ondine stocke un fichier fabriqué avec le nom et l'ID de dresseur de Sacha (« Ludo », 12345), que le site modifie
        // ensuite (retrait d'argent) : la vraie partie de Sacha est refusée.
        Assert.True((await _saves.AddAsync("ondine", "faux.sav", Save(hours: 1))).Ok);
        var forged = await StoredId("ondine");
        using (var db = _db.NewContext())
        {
            var key = (await db.StoredSaves.FindAsync(forged))!.IdentityKey;
            db.SaveModifications.Add(new MonsutaPotaru.Data.SaveModification { IdentityKey = key, PlayTimeSeconds = 99 * 3600, ModifiedAt = DateTime.UtcNow });
            db.Users.Add(new MonsutaPotaru.Data.ApplicationUser { Id = "pierre", UserName = "pierre" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(StoredSaveService.OtherAccountMessage, (await _saves.AddAsync("sacha", "b2.sav", Save(hours: 20))).Message);

        // Un joueur ordinaire ne voit ni ne libère rien.
        Assert.Empty(await _saves.FindForAdminAsync("sacha", "Ludo"));
        Assert.Equal(AdminService.NotAdminMessage, (await _saves.ReleaseForAdminAsync("sacha", forged)).Message);

        // Pierre, administrateur, la trouve par le nom ou l'ID de dresseur, puis la libère.
        using (var db = _db.NewContext())
        {
            db.UserRoles.Add(new() { UserId = "pierre", RoleId = MonsutaPotaru.Data.SiteRoles.AdminId });
            await db.SaveChangesAsync();
        }
        var found = Assert.Single(await _saves.FindForAdminAsync("pierre", "ludo"));
        Assert.Equal((forged, "ondine", "Ludo", "faux.sav"), (found.Id, found.OwnerPseudo, found.TrainerName, found.FileName));
        Assert.Equal(forged, Assert.Single(await _saves.FindForAdminAsync("pierre", "12345")).Id);
        Assert.Empty(await _saves.FindForAdminAsync("pierre", "Ondine")); // ni dresseur, ni ID (pseudo : NormalizedUserName, vide ici)
        Assert.Empty(await _saves.FindForAdminAsync("pierre", "  "));

        var released = await _saves.ReleaseForAdminAsync("pierre", forged);
        Assert.True(released.Ok, released.Message);
        Assert.StartsWith("Sauvegarde « faux.sav » retirée du compte ondine (0 Pokémon)", released.Message);
        Assert.Empty(await _saves.ListAsync("ondine"));
        Assert.False((await _saves.ReleaseForAdminAsync("pierre", forged)).Ok); // déjà libérée

        // La trace de la modification du site est effacée aussi : sinon elle refuserait encore la vraie partie.
        var stored = await _saves.AddAsync("sacha", "b2.sav", Save(hours: 20));
        Assert.True(stored.Ok, stored.Message);
    }

    [Fact]
    public async Task Add_BeyondTheSaveLimit_IsRefused_ForGamesAndWorlds()
    {
        _db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        // 50 sauvegardes vides déjà stockées (une partie sans Pokémon ne compte pas dans la taille de la collection).
        using (var db = _db.NewContext())
        {
            for (int i = 0; i < 50; i++)
                db.StoredSaves.Add(new MonsutaPotaru.Data.StoredSave
                    { OwnerId = "sacha", IdentityKey = $"test:{i}", FileName = $"vide{i}.sav", GameName = "Noir 2" });
            await db.SaveChangesAsync();
        }

        var game = await _saves.AddAsync("sacha", "b2.sav", Save());
        Assert.False(game.Ok);
        Assert.Equal("Tu as déjà 50 sauvegardes stockées, le maximum : supprimes-en une avant d'en ajouter une autre.", game.Message);
        var world = await _saves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World());
        Assert.Equal(game.Message, world.Message);
        Assert.Equal(50, (await _saves.ListAsync("sacha")).Count);

        Assert.True((await _saves.AddAsync("ondine", "b2.sav", Save())).Ok); // la limite est par compte
    }

    [Fact]
    public async Task Account_AlreadyAboveTheSaveLimit_KeepsAndUpdatesItsSaves_ButAddsNoMore()
    {
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save())).Ok);
        var id = await StoredId("sacha");
        using (var db = _db.NewContext())
        {
            // La limite était de 100 avant le 2026-12-22.
            db.StoredSaves.AddRange(Enumerable.Range(0, 60).Select(i => new MonsutaPotaru.Data.StoredSave
                { OwnerId = "sacha", IdentityKey = $"test:{i}", FileName = $"vide{i}.sav", GameName = "Noir 2" }));
            await db.SaveChangesAsync();
        }

        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", Save(hours: 11))).Ok);
        Assert.Equal(StoreStatus.SaveLimit, (await _saves.AddAsync("sacha", "autre.sav", Save(sid: 1))).Status);
        Assert.Equal(61, (await _saves.ListAsync("sacha")).Count);
    }

    [Fact]
    public async Task Backups_KeepOnlyTheLast10_OfEachSave()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(box: 25));
        var id = await StoredId("sacha");
        Assert.True((await _saves.AddAsync("sacha", "autre.sav", Save(sid: 1))).Ok); // sans Pokémon : pas de doublon avec la première

        // Un nom de fichier différent à chaque envoi : chaque copie a son propre nom.
        for (int i = 1; i <= 25; i++)
            Assert.True((await _saves.UpdateAsync("sacha", id, $"b2-{i}.sav", Save(hours: 10 + i, box: 25))).Ok);
        var other = (await _saves.ListAsync("sacha")).Single(s => s.Id != id).Id;
        Assert.True((await _saves.UpdateAsync("sacha", other, "autre.sav", Save(sid: 1, hours: 11))).Ok);

        var backups = Directory.GetFiles(_db.BackupRoot, "*", SearchOption.AllDirectories).Select(Path.GetFileName).ToList();
        Assert.Equal(11, backups.Count); // 10 de la première, la seule de l'autre
        Assert.Contains(backups, b => b!.Contains("_b2-24_")); // la plus récente gardée (version 24, remplacée par la 25)
        Assert.DoesNotContain(backups, b => b!.Contains("_b2-3_")); // les plus anciennes supprimées
        Assert.Contains(backups, b => b!.Contains("_autre_"));
    }

    /// <summary>Fichier vide de cette taille, écrit il y a <paramref name="days"/> jours dans les copies de sécurité du compte.</summary>
    private string Backup(string owner, string name, int days, long size = 1)
    {
        var path = Path.Combine(_db.BackupRoot, owner, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var file = File.Create(path))
            file.SetLength(size);
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddDays(-days));
        return path;
    }

    [Fact]
    public async Task Backups_OfAnAccount_StayUnder250MB_TheOldestGoFirst()
    {
        const int mb = 1024 * 1024;
        await _saves.AddAsync("sacha", "b2.sav", Save(box: 25));
        // Une copie par sauvegarde ajoutée puis supprimée : chacune a son groupe, la limite par sauvegarde ne les voit pas.
        var old = Enumerable.Range(1, 5).Select(i => Backup("sacha", $"s{900 + i}_vieille.sav", days: 30 - i, size: 60 * mb)).ToList();
        var other = Backup("ondine", "s800_vieille.sav", days: 40, size: 300L * mb);

        Assert.True((await _saves.UpdateAsync("sacha", await StoredId("sacha"), "b2.sav", Save(hours: 11, box: 25))).Ok);

        Assert.False(File.Exists(old[0]));
        Assert.All(old.Skip(1), path => Assert.True(File.Exists(path)));
        Assert.Single(Directory.GetFiles(Path.Combine(_db.BackupRoot, "sacha"), "*stockee-remplacee*"));
        Assert.True(File.Exists(other)); // la limite est par compte
    }

    [Fact]
    public async Task Backups_OfADeletedSave_AreForgotten_30DaysAfterTheDeletion()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(box: 25));
        var stored = await StoredId("sacha");
        string[] kept =
        [
            Backup("sacha", $"s{stored}_ancienne.sav", days: 200), // sauvegarde toujours là
            Backup("sacha", "s901_remplacee.sav", days: 200), Backup("sacha", "s901_supprimee.sav", days: 29), // supprimée depuis moins de 30 jours
            Backup("sacha", Path.Combine("envois-refuses", "s902_refusee.sav"), days: 200), // un envoi refusé
            Backup("sacha", "sauvegarde_902.sav", days: 200), // pas le nom d'une copie d'une sauvegarde
        ];
        string[] forgotten =
        [
            Backup("sacha", "s903_remplacee.sav", days: 200), Backup("sacha", "s903_supprimee.sav", days: 31),
            Backup("ondine", "s904_supprimee.sav", days: 31),
        ];

        Assert.Equal(3, await _saves.ForgetDeletedBackupsAsync());

        Assert.All(kept, path => Assert.True(File.Exists(path), path));
        Assert.All(forgotten, path => Assert.False(File.Exists(path), path));
        Assert.Equal(0, await _saves.ForgetDeletedBackupsAsync());
    }

    [Fact]
    public async Task ForgetDeletedBackups_WithoutAnyBackup_DoesNothing() => Assert.Equal(0, await _saves.ForgetDeletedBackupsAsync());

    [Fact]
    public async Task Uploads_AreLimited_PerAccountAndHour_AddsAndUpdatesTogether()
    {
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", Save())).Ok);
        var id = await StoredId("sacha");
        for (int i = 1; i < 120; i++)
            Assert.Equal(StoreStatus.Invalid, (await _saves.AddAsync("sacha", "x.sav", [1, 2, 3])).Status);

        var add = await _saves.AddAsync("sacha", "autre.sav", Save(sid: 1));
        var update = await _saves.UpdateAsync("sacha", id, "b2.sav", Save(hours: 11));

        Assert.All([add, update], r => Assert.Equal(new StoreResult(StoreStatus.TooManyUploads, "Trop de sauvegardes envoyées : réessaie dans une heure."), r));
        Assert.Equal(10 * 3600, Assert.Single(await _saves.ListAsync("sacha")).PlayTimeSeconds); // rien n'a changé
        Assert.True((await _saves.AddAsync("ondine", "autre.sav", Save(sid: 1))).Ok);
        // Un envoi refusé que l'administration accepte n'est pas un envoi du joueur.
        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", Save(hours: 11), acceptOlder: false, acceptedByAdmin: true)).Ok);
    }

    [Fact]
    public async Task Uploads_OfAnAccount_AreHandledOneAtATime()
    {
        Task<StoreResult>[] waiting;
        using (await _db.Limiter.SaveUploadTurnAsync("sacha")) // un envoi de Sacha en cours d'analyse
        {
            waiting = [.. Enumerable.Range(1, 4).Select(i => _saves.AddAsync("sacha", $"partie-{i}.sav", Save(sid: (ushort)i)))];
            Assert.All(waiting, upload => Assert.False(upload.IsCompleted));

            var refused = await _saves.AddAsync("sacha", "partie-5.sav", Save(sid: 5));
            Assert.Equal(new StoreResult(StoreStatus.TooManyUploads, "Plusieurs envois sont déjà en cours : attends qu'ils finissent et réessaie."), refused);
            Assert.True((await _saves.AddAsync("ondine", "b2.sav", Save(sid: 9))).Ok); // un autre compte n'attend pas
        }

        Assert.All(await Task.WhenAll(waiting), r => Assert.True(r.Ok, r.Message));
    }

    [Fact]
    public async Task Update_WithAnotherTrainer_IsRefused()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(box: 25));
        var result = await _saves.UpdateAsync("sacha", await StoredId("sacha"), "autre.sav", Save(sid: 1, box: 1));
        Assert.Equal(StoreStatus.WrongTrainer, result.Status);
    }

    [Fact]
    public async Task Update_WithLessPlayTime_NeedsConfirmation()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(hours: 10, box: 25));
        var id = await StoredId("sacha");

        var result = await _saves.UpdateAsync("sacha", id, "vieux.sav", Save(hours: 3, box: 1));
        Assert.Equal(StoreStatus.OlderPlayTime, result.Status);
        Assert.Equal((10 * 3600, 3 * 3600), (result.OldPlayTime, result.NewPlayTime));
        Assert.Equal("b2.sav", Assert.Single(await _saves.ListAsync("sacha")).FileName); // rien n'a changé

        Assert.True((await _saves.UpdateAsync("sacha", id, "vieux.sav", Save(hours: 3, box: 1), acceptOlder: true)).Ok);
        Assert.Equal("vieux.sav", Assert.Single(await _saves.ListAsync("sacha")).FileName);
    }

    [Fact]
    public async Task Delete_ReturnsTheFile_RemovesThePokemon_AndFreesTheSave()
    {
        var original = Save(box: [25, 133]);
        await _saves.AddAsync("sacha", "b2.sav", original);
        var id = await StoredId("sacha");

        Assert.Null(await _saves.DeleteAsync("ondine", id)); // pas la sienne

        var file = await _saves.DeleteAsync("sacha", id);
        Assert.NotNull(file);
        Assert.Equal("b2.sav", file.Value.FileName);
        Assert.Equal(original, file.Value.Data);
        Assert.Empty(await _saves.ListAsync("sacha"));
        using (var db = _db.NewContext())
            Assert.Equal(0, await db.BankPokemon.CountAsync());
        Assert.Single(Directory.GetFiles(_db.BackupRoot, "*stockee-supprimee*", SearchOption.AllDirectories));

        Assert.True((await _saves.AddAsync("ondine", "b2.sav", original)).Ok); // de nouveau libre
    }

    [Fact]
    public async Task DeleteWithoutDownload_RemovesTheSave_AndKeepsABackup()
    {
        await _saves.AddAsync("sacha", "b2.sav", Save(box: [25, 133]));
        var id = await StoredId("sacha");

        Assert.Equal(StoreStatus.NotFound, (await _saves.DeleteWithoutDownloadAsync("ondine", id)).Status); // pas la sienne

        var result = await _saves.DeleteWithoutDownloadAsync("sacha", id);
        Assert.True(result.Ok, result.Message);
        Assert.Equal("Sauvegarde « b2.sav » retirée du serveur (2 Pokémon).", result.Message);
        Assert.Empty(await _saves.ListAsync("sacha"));
        using (var db = _db.NewContext())
            Assert.Equal(0, await db.BankPokemon.CountAsync());
        Assert.Single(Directory.GetFiles(_db.BackupRoot, "*stockee-supprimee*", SearchOption.AllDirectories)); // copie gardée
        Assert.Equal(StoreStatus.NotFound, (await _saves.DeleteWithoutDownloadAsync("sacha", id)).Status);
    }

    [Fact]
    public async Task BankCommit_RewritesTheStoredSave_ThenTheOldFileIsRefused()
    {
        var original = Save(box: 25); // un seul Pokémon : ceux de CreatePk5 ont tous le même PID (même empreinte)
        var session = await _db.OpenStoredAsync("sacha", "b2.sav", original);
        var id = session.StoredSaveId!.Value;
        Assert.True(session.TryDeposit(0, 0, out var error), error);
        await _db.Bank().CommitAsync("sacha", session);

        // Le Pikachu est passé de la sauvegarde au stockage interne, sur le serveur
        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(id), out var stored));
        Assert.Equal(0, stored!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal((ushort)Species.Pikachu, Assert.Single(await _db.Bank().ListAsync("sacha")).Species);
        var info = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal((0, true, true, "un dépôt ou retrait de Pokémon"),
            (info.PokemonCount, info.ModifiedOnServer, info.MustDownloadBeforeUpdate, info.ServerChanges));

        // L'ancien fichier du jeu, où le Pikachu est encore : refusé (il est déjà au stockage interne)
        Assert.Equal(StoreStatus.Duplicate, (await _saves.UpdateAsync("sacha", id, "b2.sav", original)).Status);

        // Règle anti-copie : à télécharger d'abord, puis seulement la version rendue (ou une partie plus avancée)
        stored.Money = 1234; // même temps de jeu, sans le Pikachu, mais pas le fichier rendu
        var sameTime = stored.Write().ToArray();
        var notDownloaded = await _saves.UpdateAsync("sacha", id, "b2.sav", sameTime);
        Assert.Equal(StoreStatus.ModifiedOnServer, notDownloaded.Status);
        Assert.StartsWith("Un dépôt ou retrait de Pokémon a modifié cette sauvegarde sur le serveur : télécharge-la", notDownloaded.Message);
        var downloaded = (await _saves.DownloadAsync("sacha", id))!.Value.Data;
        Assert.Equal(StoreStatus.ModifiedOnServer, (await _saves.UpdateAsync("sacha", id, "b2.sav", sameTime)).Status);
        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", downloaded)).Ok);
    }

    [Fact]
    public async Task BankCommit_IsRefused_WhenTheSaveChangedOrIsGone()
    {
        // Mise à jour depuis un autre onglet après l'ouverture : rien n'est enregistré
        var session = await _db.OpenStoredAsync("sacha", "b2.sav", Save(box: 25));
        var id = session.StoredSaveId!.Value;
        Assert.True(session.TryDeposit(0, 0, out var error), error);
        Assert.True((await _saves.UpdateAsync("sacha", id, "b2.sav", Save(hours: 11, box: [25, 133]))).Ok);
        var changed = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));
        Assert.Equal(BankService.ChangedSaveMessage, changed.Message);
        Assert.Empty(await _db.Bank().ListAsync("sacha"));
        Assert.Equal(2, Assert.Single(await _saves.ListAsync("sacha")).PokemonCount);

        // Supprimée après l'ouverture
        Assert.Null(await _db.Bank().OpenAsync("sacha", id, session));
        Assert.True(session.TryDeposit(0, 0, out error), error);
        Assert.NotNull(await _saves.DeleteAsync("sacha", id));
        var gone = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));
        Assert.Equal(BankService.MissingSaveMessage, gone.Message);
        Assert.Empty(await _db.Bank().ListAsync("sacha"));

        // La sauvegarde d'un autre compte (identifiant trafiqué) ne s'ouvre pas, un fichier non stocké ne se valide pas
        Assert.True((await _saves.AddAsync("ondine", "o.sav", Save(ot: "Ondine", box: 25))).Ok);
        var other = new SaveSession();
        Assert.Equal(BankService.MissingSaveMessage, await _db.Bank().OpenAsync("sacha", await StoredId("ondine"), other));
        Assert.False(other.IsLoaded);
        Assert.True(other.TryLoad(Save(ot: "Pierre", box: 25), "p.sav", out error), error);
        Assert.True(other.TryDeposit(0, 0, out error), error);
        var notStored = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", other));
        Assert.Equal("Choisis d'abord une de tes sauvegardes stockées.", notStored.Message);
    }

    public void Dispose() => _db.Dispose();
}
