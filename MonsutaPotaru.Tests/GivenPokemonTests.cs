using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Un Pokémon donné à un autre joueur (échange, GTS) ne revient pas par la vieille sauvegarde du donneur tant que l'autre l'a encore
/// (choix de l'utilisateur, 2026-12-22) : sinon, il serait cloné.
/// </summary>
public sealed class GivenPokemonTests : IDisposable
{
    private const ushort Pikachu = 25, Kadabra = 64, Staryu = 120;

    private readonly TestDatabase _db = new("sacha", "ondine", "pierre");
    private readonly StoredSaveService _saves;
    private readonly TradeService _trades;
    private readonly GtsService _gts;

    public GivenPokemonTests()
    {
        (_saves, _trades, _gts) = (_db.StoredSaves(), _db.Trades(), _db.Gts());
        using var db = _db.NewContext();
        string[] players = ["sacha", "ondine", "pierre"];
        db.Friendships.AddRange(from a in players from b in players where a != b select new Friendship { UserId = a, FriendId = b, Since = DateTime.UtcNow });
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private static readonly byte[] SachasGame = TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra);

    /// <summary>La même sauvegarde, jouée dix heures de plus (sans jamais avoir pris la version du site).</summary>
    private static byte[] PlayedOn(byte[] data)
    {
        Assert.True(SaveUtil.TryGetSaveFile(data.ToArray(), out var sav));
        sav!.PlayedHours += 10;
        return sav.Write().ToArray();
    }

    private async Task<int> StoreAsync(string owner, byte[] data)
    {
        var result = await _saves.AddAsync(owner, "b2.sav", data);
        Assert.True(result.Ok, result.Message);
        return _db.StoredSaveId(owner, "b2.sav");
    }

    private async Task TradeAsync(string first, ushort gives, string second, ushort receives)
    {
        var (a, b) = (_db.StoredSaveId(first, "b2.sav"), _db.StoredSaveId(second, "b2.sav"));
        var given = (await _trades.CandidatesAsync(first, a, second, b)).Single(c => c.Species == gives);
        var wanted = (await _trades.CandidatesAsync(second, b, first, a)).Single(c => c.Species == receives);
        var outcome = await _trades.ExecuteAsync(new TradeSide(first, a, given), new TradeSide(second, b, wanted));
        Assert.True(outcome.Ok, outcome.FirstMessage);
    }

    /// <summary>Sacha a pris la version du site (le bouton « Mettre à jour » se débloque), puis renvoie sa vieille partie.</summary>
    private async Task<StoreResult> SendOldGameAsync()
    {
        var save = _db.StoredSaveId("sacha", "b2.sav");
        Assert.NotNull(await _saves.DownloadAsync("sacha", save));
        return await _saves.UpdateAsync("sacha", save, "b2.sav", PlayedOn(SachasGame));
    }

    private const string Refusal = "Sauvegarde refusée : 1 Pokémon de cette sauvegarde est maintenant chez un autre joueur, à qui tu l'as donné : Kadabra N.30. "
        + "Télécharge la version du site et continue ta partie avec elle, ou relâche ce Pokémon dans ton jeu.";

    [Fact]
    public async Task AfterATrade_TheOldGameIsRefused_WhileTheOtherPlayerHasThePokemon()
    {
        await StoreAsync("sacha", SachasGame);
        await StoreAsync("ondine", TradeServiceTests.Bw2("Ondine", 2, [Staryu], 7));
        await TradeAsync("sacha", Kadabra, "ondine", Staryu); // il évolue en arrivant : c'est toujours lui

        var refused = await SendOldGameAsync();
        Assert.Equal((StoreStatus.Duplicate, Refusal), (refused.Status, refused.Message));

        // Donné plus loin : toujours chez un autre.
        await StoreAsync("pierre", TradeServiceTests.Bw2("Pierre", 3, [74], 95));
        await TradeAsync("ondine", 65, "pierre", 74);
        Assert.Equal(StoreStatus.Duplicate, (await SendOldGameAsync()).Status);

        // Ondine n'est pas concernée par sa propre partie, ni Sacha par une partie sans ce Pokémon.
        await using (var db = _db.NewContext())
            await db.StoredSaves.Where(s => s.OwnerId == "pierre").ExecuteDeleteAsync();
        var accepted = await SendOldGameAsync(); // plus personne ne l'a
        Assert.True(accepted.Ok, accepted.Message);
    }

    [Fact]
    public async Task OnceGivenBack_ItIsHisAgain_AndThePlayerWhoGaveItBackIsTheOneRefused()
    {
        await StoreAsync("sacha", SachasGame);
        await StoreAsync("ondine", TradeServiceTests.Bw2("Ondine", 2, [Staryu], 7));
        await TradeAsync("sacha", Kadabra, "ondine", Staryu);
        var withAlakazam = (await _saves.DownloadAsync("ondine", _db.StoredSaveId("ondine", "b2.sav")))!.Value.Data;
        await TradeAsync("ondine", 65, "sacha", Staryu);

        // Sacha remet la version du site dans son jeu et continue : il a de nouveau son Pokémon.
        var save = _db.StoredSaveId("sacha", "b2.sav");
        var current = (await _saves.DownloadAsync("sacha", save))!.Value.Data;
        var updated = await _saves.UpdateAsync("sacha", save, "b2.sav", PlayedOn(current));
        Assert.True(updated.Ok, updated.Message);

        var hers = _db.StoredSaveId("ondine", "b2.sav");
        Assert.NotNull(await _saves.DownloadAsync("ondine", hers));
        var refused = await _saves.UpdateAsync("ondine", hers, "b2.sav", PlayedOn(withAlakazam));
        Assert.Contains("maintenant chez un autre joueur, à qui tu l'as donné : Alakazam", refused.Message);
    }

    [Fact]
    public async Task AfterTheGts_TheOldGameIsRefused_EvenAsANewSave_AndEvenIfThePokemonIsOnTheGtsAgain()
    {
        var save = await StoreAsync("sacha", SachasGame);
        await StoreAsync("ondine", TradeServiceTests.Bw2("Ondine", 2, [7, Staryu]));
        int BankId(string owner, ushort species)
        {
            using var db = _db.NewContext();
            return db.BankPokemon.Single(p => p.OwnerId == owner && p.Species == species).Id;
        }
        Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", Kadabra), [new GtsWanted(Staryu)])).Ok);
        var offer = Assert.Single(await _gts.SearchAsync("ondine", new GtsWanted(null), onlyOwned: false));
        var accepted = await _gts.AcceptAsync("ondine", offer.Id, BankId("ondine", Staryu));
        Assert.True(accepted.Ok, accepted.Message);
        Assert.Equal(StoreStatus.Duplicate, (await SendOldGameAsync()).Status);

        var again = await _gts.DepositAsync("ondine", BankId("ondine", 65), [new GtsWanted(Pikachu)]); // évolué en arrivant
        Assert.True(again.Ok, again.Message);
        Assert.Equal(StoreStatus.Duplicate, (await SendOldGameAsync()).Status);

        // Supprimée puis renvoyée : la même règle qu'une mise à jour.
        Assert.NotNull(await _saves.DeleteAsync("sacha", save));
        Assert.Equal(Refusal, (await _saves.AddAsync("sacha", "b2.sav", PlayedOn(SachasGame))).Message);
    }

    /// <summary>Le Pokémon donné change de génération chez l'autre joueur, donc d'empreinte : c'est toujours lui.</summary>
    [Fact]
    public async Task ATransfer_AtTheOtherPlayer_DoesNotHideThePokemon()
    {
        var (before, after) = (SaveSessionTests.CreatePk5(Pikachu, 30, "Sacha", 1), SaveSessionTests.CreatePk5(Pikachu, 30, "Sacha", 2));
        await using var db = _db.NewContext();
        await PokemonGifts.GiveAsync(db, before, "sacha", "ondine", DateTime.UtcNow);
        await PokemonGifts.FollowAsync(db, "ondine", [(before, after)]);
        var print = PokemonFingerprint.Of(before);
        Assert.Empty(await PokemonGifts.HeldByOthersAsync(db, "sacha", [print], null)); // Ondine ne l'a plus

        db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), after, "ondine", DateTime.UtcNow));
        await db.SaveChangesAsync();
        Assert.Equal([print], await PokemonGifts.HeldByOthersAsync(db, "sacha", [print], null));
        Assert.Empty(await PokemonGifts.HeldByOthersAsync(db, "ondine", [print, PokemonFingerprint.Of(after)], null)); // seul le donneur est refusé
    }

    /// <summary>Descendu de la 5G à la 4G, puis donné : la sauvegarde de la 5G d'avant la descente est refusée aussi.</summary>
    [Fact]
    public async Task ThePrintItHadBeforeATransfer_IsRefusedToo()
    {
        var (before, after) = (SaveSessionTests.CreatePk5(Pikachu, 30, "Sacha", 1), new PK4 { Species = Pikachu, PID = 99, TID16 = 1, SID16 = 1 });
        await using var db = _db.NewContext();
        await TransferMemories.RecordAsync(db, "sacha", [(before, after)], DateTime.UtcNow);
        await PokemonGifts.GiveAsync(db, after, "sacha", "ondine", DateTime.UtcNow);
        db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), after, "ondine", DateTime.UtcNow));
        await db.SaveChangesAsync();

        var print = PokemonFingerprint.Of(before);
        Assert.Equal([print], await PokemonGifts.HeldByOthersAsync(db, "sacha", [print], null));
        Assert.Equal("ondine", Assert.Single(await db.TransferMemories.AsNoTracking().ToListAsync()).OwnerId); // et son souvenir l'a suivi
    }

    /// <summary>Deux Pokémon d'événement au même PID : celui que la sauvegarde a déjà sur le site y reste.</summary>
    [Fact]
    public async Task ASecondPokemonWithTheSamePrint_AlreadyInTheSave_IsNotRefused()
    {
        var save = await StoreAsync("sacha", SachasGame);
        Assert.True(SaveUtil.TryGetSaveFile(SachasGame.ToArray(), out var sav));
        var twin = sav!.GetBoxSlotAtIndex(0, 0);
        await using (var db = _db.NewContext())
        {
            await PokemonGifts.GiveAsync(db, twin, "sacha", "ondine", DateTime.UtcNow);
            db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), twin, "ondine", DateTime.UtcNow));
            await db.SaveChangesAsync();
        }
        var updated = await _saves.UpdateAsync("sacha", save, "b2.sav", PlayedOn(SachasGame));
        Assert.True(updated.Ok, updated.Message);
    }

    [Fact]
    public void TheRefusal_NamesTheFirstOnes()
    {
        Assert.EndsWith("sont maintenant chez un autre joueur, à qui tu les as donnés : A, B. Télécharge la version du site et continue ta partie avec elle, ou relâche ces Pokémon dans ton jeu.",
            PokemonGifts.RefusalMessage(["A", "B"]));
        Assert.Contains("7 Pokémon de cette sauvegarde", PokemonGifts.RefusalMessage(["A", "B", "C", "D", "E", "F", "G"]));
        Assert.Contains(": A, B, C, D, E et 2 autres. ", PokemonGifts.RefusalMessage(["A", "B", "C", "D", "E", "F", "G"]));
        Assert.Contains(": A, B, C, D, E et 1 autre. ", PokemonGifts.RefusalMessage(["A", "B", "C", "D", "E", "F"]));
    }
}
