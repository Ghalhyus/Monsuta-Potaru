using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using Xunit.Abstractions;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Contrôle des hackroms et des Pokémon modifiés à l'envoi (<see cref="SaveScreening"/>), envois refusés gardés de côté et
/// examinés par l'administration (<see cref="RefusedUploadService"/>). Sauvegardes Noire 2 fabriquées en mémoire, avec des
/// Pokémon légaux pour PKHeX (<see cref="SwitchSaves.Legal"/>) retouchés pour chaque indice.
/// </summary>
public sealed class SaveScreeningTests : IDisposable
{
    private const ushort Patrat = 504, Lillipup = 506, Purrloin = 509, Pidove = 519, Psystrike = 540, Intimidate = 22;
    private static readonly ushort[] Species = [Patrat, Lillipup, Purrloin, Pidove];

    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StoredSaveService _saves;
    private readonly ITestOutputHelper _output;

    public SaveScreeningTests(ITestOutputHelper output)
    {
        _output = output;
        _db.ScreenUploads();
        _db.MakeAdmin("ondine");
        _saves = _db.StoredSaves();
    }

    public void Dispose() => _db.Dispose();

    /// <summary>Noire 2 vide de Ludo, avec <paramref name="hours"/> heures de jeu.</summary>
    internal static SAV5B2W2 Black2(int hours = 10) =>
        new() { OT = "Ludo", TID16 = 12345, SID16 = 54321, PlayedHours = hours, Version = GameVersion.B2 };

    /// <summary>Pokémon légal attrapé par Ludo (la n-ième espèce de <see cref="Species"/>, sans fin).</summary>
    internal static PKM Caught(SaveFile sav, int index = 0) => SwitchSaves.Legal(sav, Species[index % Species.Length]);

    /// <summary>Range les Pokémon dans la boîte 1, dans l'ordre, et rend le fichier.</summary>
    internal static byte[] With(SaveFile sav, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            sav.SetBoxSlotAtIndex(pokemon[i], 0, i);
        return SwitchSaves.File(sav);
    }

    internal static PKM Edited(PKM pk, Action<PKM> edit)
    {
        edit(pk);
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Un Ratentif avec Frappe Psy, que son espèce n'apprend pas.</summary>
    internal static PKM WithImpossibleMove(SaveFile sav) => Edited(SwitchSaves.Legal(sav, Patrat), pk => pk.Move1 = Psystrike);

    /// <summary>Un Pokémon attrapé au niveau 60 là où son espèce n'apparaît qu'au début du jeu.</summary>
    private static PKM WithImpossibleEncounter(SaveFile sav, int index) => Edited(Caught(sav, index), pk =>
    {
        pk.MetLevel = 60;
        pk.CurrentLevel = 60;
    });

    private async Task<List<RefusedUpload>> RefusedAsync()
    {
        await using var db = _db.NewContext();
        return await db.RefusedUploads.OrderBy(u => u.Id).ToListAsync();
    }

    private string KeptFile(RefusedUpload upload) =>
        Path.Combine(RefusedUploadService.FolderOf(_db.Config, new TestDatabase.FakeEnvironment(), upload.OwnerId), upload.DiskName);

    // ---------- Indices ----------

    [Fact]
    public async Task LegalSave_IsStored()
    {
        var sav = Black2();
        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, Caught(sav, 0), Caught(sav, 1), Caught(sav, 2)));

        Assert.True(result.Ok, result.Message);
        Assert.Empty(await RefusedAsync());
    }

    [Fact]
    public async Task ImpossibleMove_OnOnePokemon_IsRefused_AndKeptAside()
    {
        var sav = Black2();
        var data = With(sav, Caught(sav), WithImpossibleMove(sav));

        var result = await _saves.AddAsync("sacha", "b2.sav", data);

        Assert.Equal(StoreStatus.Suspicious, result.Status);
        Assert.StartsWith("Ta sauvegarde a été refusée : 1 Pokémon a des capacités impossibles (Boîte 1, case 2 : Ratentif, Frappe Psy)", result.Message);
        Assert.EndsWith("L'administration va l'examiner : si c'est une erreur, elle l'acceptera et ta sauvegarde entrera dans ton compte.", result.Message);
        Assert.Empty(await _saves.ListAsync("sacha")); // rien n'entre dans le compte
        var upload = Assert.Single(await RefusedAsync());
        Assert.Equal(RefusedUploadStatus.Pending, upload.Status);
        await using (var db = _db.NewContext())
            Assert.Equal(1, await SupervisionMetrics.All.Single(m => m.Key == "envois-refuses").CountAsync(db, DateTime.UtcNow));
        Assert.Null(upload.StoredSaveId);
        Assert.Equal("b2.sav", upload.FileName);
        Assert.Equal(new ScreeningIssue(ScreeningReason.ImpossibleMoves, "Boîte 1, case 2", "Ratentif, Frappe Psy"),
            Assert.Single(RefusedUploadService.IssuesOf(upload)));
        Assert.Equal(data, await File.ReadAllBytesAsync(KeptFile(upload)));
    }

    [Fact]
    public async Task ImpossibleAbility_IsRefused()
    {
        var sav = Black2();
        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, Edited(SwitchSaves.Legal(sav, Patrat), pk => pk.Ability = Intimidate)));

        Assert.Equal(StoreStatus.Suspicious, result.Status);
        Assert.Contains("1 Pokémon a un talent impossible (Boîte 1, case 1 : Ratentif, Intimidation)", result.Message);
    }

    [Fact]
    public async Task MoveUnknownToTheGame_IsRefused()
    {
        var sav = Black2();
        var unknown = (ushort)(sav.MaxMoveID + 1);
        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, Edited(Caught(sav), pk => pk.Move2 = unknown)));

        Assert.Equal(StoreStatus.Suspicious, result.Status);
        Assert.Contains($"1 numéro est inconnu du jeu (Boîte 1, case 1 : Ratentif, capacité n°{unknown})", result.Message);
    }

    [Fact]
    public async Task ItemUnknownToTheGame_InTheBag_IsRefused()
    {
        var sav = Black2();
        var inventory = sav.Inventory;
        var pouch = inventory.Pouches.First(p => p.Type == InventoryType.Items);
        var unknown = (ushort)(sav.MaxItemID + 5);
        pouch.Items[0] = new InventoryItem { Index = unknown, Count = 1 };
        inventory.CopyTo(sav);

        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, Caught(sav)));

        Assert.Equal(StoreStatus.Suspicious, result.Status);
        Assert.Contains($"(Sac : objet n°{unknown})", result.Message);
    }

    /// <summary>Rencontres impossibles : refus à partir de 5, et de 20 % des Pokémon capturés par le joueur.</summary>
    [Theory]
    [InlineData(5, 20, true)] // 5 sur 25 : 20 %
    [InlineData(5, 21, false)] // 5 sur 26 : moins de 20 %
    [InlineData(4, 0, false)] // tous impossibles, mais moins de 5
    public async Task ImpossibleEncounters_AreRefused_FromFive_AndAFifthOfTheCatches(int impossible, int legal, bool refused)
    {
        var sav = Black2();
        var pokemon = Enumerable.Range(0, impossible).Select(i => WithImpossibleEncounter(sav, i))
            .Concat(Enumerable.Range(0, legal).Select(i => Caught(sav, i))).ToArray();

        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, pokemon));

        Assert.Equal(refused, result.Status == StoreStatus.Suspicious);
        if (refused)
            Assert.Contains($"{impossible} des {impossible + legal} Pokémon que tu as capturés ont une rencontre impossible dans ce jeu (Boîte 1, case 1 : Ratentif ;", result.Message);
        else
            Assert.True(result.Ok, result.Message);
    }

    [Fact]
    public async Task ImpossibleEncounters_OfPokemonCaughtBySomeoneElse_DoNotCount()
    {
        var sav = Black2();
        var traded = Enumerable.Range(0, 6).Select(i => Edited(WithImpossibleEncounter(sav, i), pk => pk.OriginalTrainerName = "Autre")).ToArray();

        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, traded));

        Assert.True(result.Ok, result.Message);
    }

    [Fact]
    public async Task ManyReasons_EachListedAtMostFiveTimes()
    {
        var sav = Black2();
        var pokemon = Enumerable.Range(0, 7).Select(_ => WithImpossibleMove(sav)).ToArray();

        var result = await _saves.AddAsync("sacha", "b2.sav", With(sav, pokemon));

        Assert.Contains("7 Pokémon ont des capacités impossibles (Boîte 1, case 1 : Ratentif, Frappe Psy ;", result.Message);
        Assert.Contains("Boîte 1, case 5 : Ratentif, Frappe Psy ; et 2 autres)", result.Message);
        Assert.DoesNotContain("case 6", result.Message);
        Assert.Equal(7, RefusedUploadService.IssuesOf(Assert.Single(await RefusedAsync())).Count); // tout pour l'administration
    }

    // ---------- Ce qui ne compte pas ----------

    /// <summary>
    /// Console d'Europe avec un pays d'Amérique… ou l'inverse : PKHeX juge ces Pokémon illégaux (GeoHardwareInvalid, la vraie
    /// ultra-soleil.sav en est pleine), le contrôle ne regarde pas la géographie.
    /// </summary>
    [Fact]
    public async Task ConsoleOfAnotherRegion_Passes()
    {
        var sun = SwitchSaves.Sun();
        var pokemon = new[] { 731, 734, 736, 10, 13, 16 }.Select(s => Edited(SwitchSaves.Legal(sun, (ushort)s), pk => ((IGeoTrack)pk).ConsoleRegion = 1)).ToArray();
        Assert.All(pokemon, pk => Assert.Contains("Geography:GeoHardwareInvalid", SwitchSaves.Illegalities(pk)));

        var result = await _saves.AddAsync("sacha", "soleil.sav", With(sun, pokemon));

        Assert.True(result.Ok, result.Message);
    }

    /// <summary>
    /// Pokémon japonais (ou d'une autre langue) dans un jeu français : en 4e génération, PKHeX reproche le nom d'espèce qui
    /// n'est pas celui de sa langue (NickMatchLanguageFail), le contrôle ne regarde pas la langue.
    /// </summary>
    [Fact]
    public async Task PokemonOfAnotherLanguage_Passes()
    {
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(), out var platinum, "platine.sav"));
        for (int slot = 0; slot < 6; slot++)
        {
            var pk = platinum!.GetBoxSlotAtIndex(0, slot);
            pk.Language = (int)LanguageID.Japanese;
            pk.RefreshChecksum();
            platinum.SetBoxSlotAtIndex(pk, 0, slot);
            Assert.Contains("Nickname:NickMatchLanguageFail", SwitchSaves.Illegalities(pk));
        }

        var result = await _saves.AddAsync("sacha", "platine.sav", platinum!.Write().ToArray());

        Assert.True(result.Ok, result.Message);
    }

    [Fact]
    public async Task Update_PokemonOfThePreviousVersion_AreNotJudged_OnlyTheNewOnes()
    {
        var sav = Black2();
        var old = WithImpossibleMove(sav);
        _db.Config[StoredSaveService.ScreenUploadsSetting] = "false"; // stockée avant le contrôle
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", With(sav, old))).Ok);
        _db.ScreenUploads();
        var saveId = _db.StoredSaveId("sacha", "b2.sav");

        var later = Black2(hours: 11);
        Assert.True((await _saves.UpdateAsync("sacha", saveId, "b2.sav", With(later, old))).Ok);

        var refused = await _saves.UpdateAsync("sacha", saveId, "b2.sav", With(Black2(hours: 12), old, WithImpossibleMove(sav)));
        Assert.Equal(StoreStatus.Suspicious, refused.Status);
        Assert.Contains("1 Pokémon a des capacités impossibles (Boîte 1, case 2 : Ratentif, Frappe Psy)", refused.Message);
        Assert.Equal(saveId, Assert.Single(await RefusedAsync()).StoredSaveId);
    }

    /// <summary>
    /// Piège principal : un Pokémon que le site a fabriqué (Y → Let's Go, illégal pour PKHeX) passe quand le joueur renvoie sa
    /// sauvegarde, et encore après l'avoir supprimée puis ajoutée de nouveau (<see cref="SitePokemon"/>).
    /// </summary>
    [Fact]
    public async Task PokemonWrittenByTheSite_Pass_OnUpdate_AndAfterDeleteAndAddAgain()
    {
        var y = SwitchSaves.Y();
        y.SetBoxSlotAtIndex(SwitchSaves.Legal(y, 25), 0, 0);
        var session = await _db.OpenStoredAsync("sacha", "y.sav", y.Write().ToArray());
        Assert.True((await _saves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        var targetId = _db.StoredSaveId("sacha", "lgpe.sav");
        Assert.Null(await _db.Bank().OpenTargetAsync("sacha", targetId, session));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        await _db.Bank().CommitAsync("sacha", session);

        var written = _db.StoredData(targetId);
        Assert.True(SaveUtil.TryGetSaveFile(written.ToArray(), out var target));
        var pokemon = StoredSaveService.ReadAllPokemon(target!).ToList();
        Assert.True(SaveScreening.Analyze(target!, pokemon, new HashSet<string>(), new PokemonInfo()).Refused,
            "Le Pokémon arrivé dans Let's Go devrait être refusé sans être reconnu comme venu du site.");

        Assert.NotNull(await _saves.DownloadAsync("sacha", targetId));
        var replayed = SaveSessionTests.AddOneHourOfPlay(written, "lgpe.sav");
        var updated = await _saves.UpdateAsync("sacha", targetId, "lgpe.sav", replayed);
        Assert.True(updated.Ok, updated.Message);

        Assert.NotNull(await _saves.DeleteAsync("sacha", targetId));
        var added = await _saves.AddAsync("sacha", "lgpe.sav", replayed);
        Assert.True(added.Ok, added.Message);
        Assert.Empty(await RefusedAsync());
    }

    [Fact]
    public async Task NewRefusal_OfTheSameGame_ReplacesThePendingOne()
    {
        var sav = Black2();
        await _saves.AddAsync("sacha", "b2.sav", With(sav, WithImpossibleMove(sav)));
        var first = Assert.Single(await RefusedAsync());

        await _saves.AddAsync("sacha", "b2-bis.sav", With(Black2(hours: 11), WithImpossibleMove(sav), WithImpossibleMove(sav)));

        var second = Assert.Single(await RefusedAsync());
        Assert.Equal("b2-bis.sav", second.FileName);
        Assert.False(File.Exists(KeptFile(first)));
        Assert.True(File.Exists(KeptFile(second)));
    }

    /// <summary>Partie de Noire 2 du dresseur n° <paramref name="number"/>, avec un Pokémon modifié.</summary>
    private static byte[] ForgedGame(int number)
    {
        var sav = Black2();
        sav.TID16 = (ushort)number;
        return With(sav, WithImpossibleMove(sav));
    }

    [Fact]
    public async Task RefusedUploads_FiveWaitAtMost_PerAccount()
    {
        for (int i = 1; i <= 5; i++)
            await _saves.AddAsync("sacha", $"partie-{i}.sav", ForgedGame(i));

        var sixth = await _saves.AddAsync("sacha", "partie-6.sav", ForgedGame(6));

        Assert.Equal(StoreStatus.Suspicious, sixth.Status);
        Assert.StartsWith("Ta sauvegarde a été refusée : 1 Pokémon a des capacités impossibles (Boîte 1, case 1 : Ratentif, Frappe Psy).", sixth.Message);
        Assert.EndsWith("Tu as déjà 5 envois refusés à examiner : celui-ci n'est pas gardé. Attends la décision de l'administration, puis renvoie-le.", sixth.Message);
        var waiting = await RefusedAsync();
        Assert.Equal(["partie-1.sav", "partie-2.sav", "partie-3.sav", "partie-4.sav", "partie-5.sav"], waiting.Select(u => u.FileName));
        Assert.Equal(5, Directory.GetFiles(Path.GetDirectoryName(KeptFile(waiting[0]))!).Length);

        // Une partie déjà en attente remplace toujours son envoi précédent, et un autre compte n'est pas concerné.
        await _saves.AddAsync("sacha", "partie-1-bis.sav", ForgedGame(1));
        await _saves.AddAsync("ondine", "ondine.sav", ForgedGame(7));
        Assert.Equal(["partie-2.sav", "partie-3.sav", "partie-4.sav", "partie-5.sav", "partie-1-bis.sav", "ondine.sav"],
            (await RefusedAsync()).Select(u => u.FileName));

        // Une décision de l'administration libère une place.
        Assert.True((await _db.RefusedUploads().RejectAsync("ondine", (await RefusedAsync())[0].Id)).Ok);
        await _saves.AddAsync("sacha", "partie-6.sav", ForgedGame(6));
        Assert.Contains("partie-6.sav", (await RefusedAsync()).Select(u => u.FileName));
    }

    /// <summary>L'analyse (un millier de Pokémon) lit d'abord les Pokémon connus du site : elle a eu lieu si cette table est lue.</summary>
    private static bool Analyzed(List<string> reads) => reads.Any(r => r.Contains("FROM \"SitePokemon\""));

    [Theory]
    [InlineData("other-account")]
    [InlineData("save-limit")]
    [InlineData("collection-full")]
    [InlineData("update-collection-full")]
    [InlineData("none")]
    public async Task CostlyAnalysis_OnlyWhenNothingElseRefusesTheUpload(string refusal)
    {
        var sav = Black2();
        var data = With(sav, Caught(sav), Caught(sav, 1));
        var id = 0;
        if (refusal == "other-account")
            Assert.True((await _saves.AddAsync("ondine", "b2.sav", data)).Ok);
        if (refusal == "update-collection-full")
        {
            Assert.True((await _saves.AddAsync("sacha", "b2.sav", With(Black2(hours: 9), Caught(sav)))).Ok);
            id = Assert.Single(await _saves.ListAsync("sacha")).Id;
        }
        await using (var db = _db.NewContext())
        {
            if (refusal == "save-limit")
                db.StoredSaves.AddRange(Enumerable.Range(0, 50).Select(i =>
                    new StoredSave { OwnerId = "sacha", IdentityKey = $"test:{i}", FileName = $"vide{i}.sav", GameName = "Noir 2" }));
            if (refusal is "collection-full" or "update-collection-full")
                (await db.Users.SingleAsync(u => u.Id == "sacha")).CollectionLimit = 1;
            await db.SaveChangesAsync();
        }
        List<string> reads = [];
        var saves = _db.StoredSaves(factory: _db.Recording(reads));

        var result = id == 0 ? await saves.AddAsync("sacha", "b2.sav", data) : await saves.UpdateAsync("sacha", id, "b2.sav", data);

        Assert.Equal(refusal switch
        {
            "other-account" => StoreStatus.AlreadyStored,
            "save-limit" => StoreStatus.SaveLimit,
            "none" => StoreStatus.Ok,
            _ => StoreStatus.CollectionFull,
        }, result.Status);
        Assert.Equal(refusal == "none", Analyzed(reads));
        Assert.False(Directory.Exists(Path.Combine(_db.BackupRoot, "sacha"))); // aucune copie de sécurité écrite pour rien
    }

    [Fact]
    public async Task OtherRefusals_ComeFirst_NothingKeptAside()
    {
        var sav = Black2();
        var data = With(sav, WithImpossibleMove(sav));
        _db.Config[StoredSaveService.ScreenUploadsSetting] = "false";
        Assert.True((await _saves.AddAsync("ondine", "b2.sav", data)).Ok);
        _db.ScreenUploads();

        var result = await _saves.AddAsync("sacha", "b2.sav", data);

        Assert.Equal(StoreStatus.AlreadyStored, result.Status); // stockée par un autre compte : le contrôle n'y change rien
        Assert.Empty(await RefusedAsync());
    }

    [Fact]
    public async Task Console3ds_RefusedWithTheReason()
    {
        var sav = Black2();

        var result = await _db.Sync().UploadAsync(new SyncCaller(0, "sacha", "3DS"), "Pokemon Blanc 2.sav", With(sav, WithImpossibleMove(sav)));

        Assert.Equal(SyncUploadStatus.Refused, result.Status);
        Assert.Equal(StoreStatus.Suspicious, result.Refusal);
        Assert.StartsWith("Ta sauvegarde a été refusée : 1 Pokémon a des capacités impossibles", result.Message);
        Assert.Single(await RefusedAsync());
    }

    // ---------- Administration ----------

    [Fact]
    public async Task Accept_StoresTheSave_ExemptsItsUpdates_UntilTheControlIsRestored()
    {
        var sav = Black2();
        var cheat = WithImpossibleMove(sav);
        await _saves.AddAsync("sacha", "b2.sav", With(sav, cheat));
        var upload = Assert.Single(await RefusedAsync());
        var admin = _db.RefusedUploads();

        var accepted = await admin.AcceptAsync("ondine", upload.Id);

        Assert.True(accepted.Ok, accepted.Message);
        var stored = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal(1, stored.PokemonCount);
        Assert.Equal(RefusedUploadStatus.Accepted, Assert.Single(await RefusedAsync()).Status);
        Assert.False(File.Exists(KeptFile(upload)));
        await using (var db = _db.NewContext())
        {
            Assert.True((await db.StoredSaves.SingleAsync()).ScreeningExempt);
            var note = await db.AdminActions.SingleAsync();
            Assert.Equal((AdminActionKind.UploadAccepted, "sacha", "« b2.sav »"), (note.Kind, note.TargetPseudo, note.Detail));
        }

        // Dispensée : une nouvelle version avec un autre Pokémon modifié passe.
        var second = WithImpossibleMove(sav);
        Assert.True((await _saves.UpdateAsync("sacha", stored.Id, "b2.sav", With(Black2(hours: 11), cheat, second))).Ok);
        var overview = await admin.ListAsync("ondine");
        Assert.Equal(stored.Id, Assert.Single(overview!.Exempt).Id);

        Assert.True((await admin.RestoreScreeningAsync("ondine", stored.Id)).Ok);
        var refused = await _saves.UpdateAsync("sacha", stored.Id, "b2.sav", With(Black2(hours: 12), cheat, second, WithImpossibleMove(sav)));
        Assert.Equal(StoreStatus.Suspicious, refused.Status);
        Assert.Contains("1 Pokémon a des capacités impossibles (Boîte 1, case 3", refused.Message); // les deux autres sont connus
    }

    [Fact]
    public async Task Accept_AnUpdate_ReplacesTheStoredSave_WithTheOlderPlayTimeTheyAccepted()
    {
        var sav = Black2(hours: 20);
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", With(sav, Caught(sav)))).Ok);
        var saveId = _db.StoredSaveId("sacha", "b2.sav");
        var older = Black2(hours: 5);
        var refused = await _saves.UpdateAsync("sacha", saveId, "b2.sav", With(older, Caught(sav), WithImpossibleMove(sav)), acceptOlder: true);
        Assert.Equal(StoreStatus.Suspicious, refused.Status);

        var accepted = await _db.RefusedUploads().AcceptAsync("ondine", Assert.Single(await RefusedAsync()).Id);

        Assert.True(accepted.Ok, accepted.Message);
        var stored = Assert.Single(await _saves.ListAsync("sacha"));
        Assert.Equal((2, 5 * 3600), (stored.PokemonCount, stored.PlayTimeSeconds));
    }

    [Fact]
    public async Task Accept_AnUpdateOfADeletedSave_AddsIt()
    {
        var sav = Black2();
        Assert.True((await _saves.AddAsync("sacha", "b2.sav", With(sav, Caught(sav)))).Ok);
        var saveId = _db.StoredSaveId("sacha", "b2.sav");
        await _saves.UpdateAsync("sacha", saveId, "b2.sav", With(Black2(hours: 11), Caught(sav), WithImpossibleMove(sav)));
        Assert.NotNull(await _saves.DeleteAsync("sacha", saveId));

        var accepted = await _db.RefusedUploads().AcceptAsync("ondine", Assert.Single(await RefusedAsync()).Id);

        Assert.True(accepted.Ok, accepted.Message);
        Assert.Equal(2, Assert.Single(await _saves.ListAsync("sacha")).PokemonCount);
    }

    [Fact]
    public async Task Accept_RefusedByTheNormalPath_StaysPending()
    {
        var sav = Black2();
        var data = With(sav, WithImpossibleMove(sav));
        await _saves.AddAsync("sacha", "b2.sav", data);
        _db.Config[StoredSaveService.ScreenUploadsSetting] = "false";
        Assert.True((await _saves.AddAsync("ondine", "b2.sav", data)).Ok); // la partie est stockée par un autre compte entre-temps

        var accepted = await _db.RefusedUploads().AcceptAsync("ondine", Assert.Single(await RefusedAsync()).Id);

        Assert.False(accepted.Ok);
        Assert.Equal($"La sauvegarde n'a pas pu entrer dans le compte : {StoredSaveService.OtherAccountMessage}", accepted.Message);
        Assert.Equal(RefusedUploadStatus.Pending, Assert.Single(await RefusedAsync()).Status);
    }

    [Fact]
    public async Task Reject_DeletesTheFile_AndTheSaveNeverEnters()
    {
        var sav = Black2();
        await _saves.AddAsync("sacha", "b2.sav", With(sav, WithImpossibleMove(sav)));
        var upload = Assert.Single(await RefusedAsync());
        var admin = _db.RefusedUploads();

        var rejected = await admin.RejectAsync("ondine", upload.Id);

        Assert.True(rejected.Ok, rejected.Message);
        Assert.Equal("Envoi « b2.sav » rejeté : le fichier est supprimé.", rejected.Message);
        await using (var db = _db.NewContext())
        {
            // Supervision : plus en attente, mais compté dans les envois refusés de la semaine.
            Assert.Equal(0, await SupervisionMetrics.All.Single(m => m.Key == "envois-refuses").CountAsync(db, DateTime.UtcNow));
            Assert.Single(await SupervisionMetrics.Events.Single(e => e.Key == "envois-refuses").DatesSinceAsync(db, DateTime.UtcNow.AddDays(-7)));
        }
        Assert.False(File.Exists(KeptFile(upload)));
        Assert.Empty(await _saves.ListAsync("sacha"));
        var overview = await admin.ListAsync("ondine");
        Assert.Empty(overview!.Pending);
        Assert.Equal((RefusedUploadStatus.Rejected, "ondine"), (Assert.Single(overview.Decided).Status, overview.Decided[0].DeciderPseudo));
        Assert.Equal(RefusedUploadService.AlreadyDecidedMessage, (await admin.AcceptAsync("ondine", upload.Id)).Message);
    }

    [Fact]
    public async Task NotAdmin_SeesNothing_AndCannotDecide()
    {
        var sav = Black2();
        await _saves.AddAsync("sacha", "b2.sav", With(sav, WithImpossibleMove(sav)));
        var upload = Assert.Single(await RefusedAsync());
        var admin = _db.RefusedUploads();

        Assert.Null(await admin.ListAsync("sacha"));
        Assert.Equal(AdminService.NotAdminMessage, (await admin.AcceptAsync("sacha", upload.Id)).Message);
        Assert.Equal(AdminService.NotAdminMessage, (await admin.RejectAsync("sacha", upload.Id)).Message);
        Assert.Equal(AdminService.NotAdminMessage, (await admin.RestoreScreeningAsync("sacha", 1)).Message);
        Assert.Equal(RefusedUploadStatus.Pending, Assert.Single(await RefusedAsync()).Status);
    }

    // ---------- Temps d'analyse ----------

    /// <summary>
    /// Épée pleine (960 places, les Pokémon de la vraie epee.sav recopiés) : l'analyse passe avant l'enregistrement, elle doit
    /// rester courte. Le temps mesuré est écrit dans la sortie du test.
    /// </summary>
    [Fact]
    public void FullSave_IsAnalyzedInAFewSeconds()
    {
        var sword = SwitchSaves.Old("epee.sav");
        var existing = sword.BoxData.Where(p => p.Species != 0).ToList();
        for (int i = 0; i < sword.SlotCount; i++)
            if (sword.GetBoxSlotAtIndex(i).Species == 0)
                sword.SetBoxSlotAtIndex(existing[i % existing.Count], i);
        var pokemon = StoredSaveService.ReadAllPokemon(sword).ToList();
        var info = new PokemonInfo();
        SaveScreening.Analyze(sword, pokemon.Take(10).ToList(), new HashSet<string>(), info); // première analyse : tables de PKHeX

        var watch = Stopwatch.StartNew();
        var report = SaveScreening.Analyze(sword, pokemon, new HashSet<string>(), info);
        watch.Stop();

        _output.WriteLine($"{pokemon.Count} Pokémon analysés en {watch.ElapsedMilliseconds} ms.");
        Assert.True(pokemon.Count >= 960);
        Assert.False(report.Refused);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"{watch.ElapsedMilliseconds} ms");
    }
}
