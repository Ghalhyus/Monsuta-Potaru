using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Les Pokémon du parc y restent quand leur sauvegarde est remplacée (mise à jour sur le site ou par la 3DS, échange, GTS,
/// « Transfert ») s'ils y sont toujours : leurs lignes sont recréées, reconnues par leur empreinte.
/// </summary>
public sealed class ParkSaveUpdateTests : IDisposable
{
    private const ushort Pikachu = 25, Raichu = 26, Kadabra = 64, Machoke = 67, Staryu = 120, Magikarp = 129;

    private readonly TestDatabase _db = new("sacha");
    private readonly ParkService _park;
    private readonly StoredSaveService _saves;

    public ParkSaveUpdateTests()
    {
        RealSavesTests.WebRootWithImages(); // message clair si les images (sprites du parc) manquent
        _park = _db.Parks();
        _saves = _db.StoredSaves();
    }

    public void Dispose() => _db.Dispose();

    private static byte[] Real(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    /// <summary>Noire 2 de Sacha : Machopeur dans l'équipe, ces Pokémon en boîte.</summary>
    private static byte[] Save(int hours, params PKM[] box)
    {
        var sav = new SAV5B2W2 { OT = "Sacha", TID16 = 1, SID16 = 1, PlayedHours = hours };
        sav.SetPartySlotAtIndex(Pokemon(Machoke, 99), 0);
        for (var i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(box[i], i);
        return sav.Write().ToArray();
    }

    private static PK5 Pokemon(ushort species, int index, byte level = 30) => SaveSessionTests.CreatePk5(species, level, "Sacha", index);

    private async Task<int> Store(string file, byte[] data)
    {
        var result = await _saves.AddAsync("sacha", file, data);
        Assert.True(result.Ok, result.Message);
        return _db.StoredSaveId("sacha", file);
    }

    private async Task Update(int saveId, string file, byte[] data)
    {
        var result = await _saves.UpdateAsync("sacha", saveId, file, data);
        Assert.True(result.Ok, result.Message);
    }

    private async Task<int> Forest() => (await _park.ListParksAsync("sacha")).Single(p => p.Landscape == ParkLandscape.Forest).Id;

    private int AddPark(ParkLandscape landscape)
    {
        using var db = _db.NewContext();
        var park = new Park { OwnerId = "sacha", Landscape = landscape };
        db.Parks.Add(park);
        db.SaveChanges();
        return park.Id;
    }

    private async Task Put(int parkId, int saveId, params ushort[] species)
    {
        List<int> ids;
        using (var db = _db.NewContext())
            ids = db.BankPokemon.Where(p => p.StoredSaveId == saveId && species.Contains(p.Species)).Select(p => p.Id).ToList();
        Assert.Equal(species.Length, ids.Count);
        var result = await _park.SetAsync("sacha", parkId, ids);
        Assert.True(result.Ok, result.Message);
    }

    private async Task<List<ushort>> InPark(int parkId) => [.. (await _park.ListAsync("sacha", parkId)).Select(p => p.Species)];

    [Fact]
    public async Task Update_KeepsThePokemonStillInTheSave_EvolvedOrMoved_AndLetsTheOthersGo()
    {
        var save = await Store("b2.sav", Save(10, Pokemon(Pikachu, 1), Pokemon(Kadabra, 2), Pokemon(Staryu, 3)));
        var (forest, beach) = (await Forest(), AddPark(ParkLandscape.Beach));
        await Put(forest, save, Pikachu, Kadabra);
        await Put(beach, save, Staryu);
        var pikachu = (await _park.ListAsync("sacha", forest)).Single(p => p.Species == Pikachu).Id;
        Assert.NotNull(await _park.RecordAttackAsync("sacha", forest, pikachu));
        ParkMember before;
        using (var db = _db.NewContext())
            before = db.ParkMembers.AsNoTracking().Single(m => m.BankPokemonId == pikachu);

        // Deux heures plus tard : Kadabra relâché, Pikachu devenu Raichu et changé de case, un Magicarpe attrapé.
        await Update(save, "b2.sav", Save(12, Pokemon(Magikarp, 4), Pokemon(Staryu, 3), Pokemon(Raichu, 1, 35)));

        Assert.Equal([Raichu], await InPark(forest));
        Assert.Equal([Staryu], await InPark(beach)); // chacun dans son parc
        using (var db = _db.NewContext())
        {
            var after = db.ParkMembers.AsNoTracking().Single(m => m.ParkId == forest);
            Assert.Equal((before.AddedAt, before.MalusLevels, before.MalusUntil), (after.AddedAt, after.MalusLevels, after.MalusUntil));
            Assert.Equal(1, after.MalusLevels);
            Assert.Equal(35, db.BankPokemon.Single(p => p.Id == after.BankPokemonId).Level); // la nouvelle version du Pokémon
        }
    }

    [Theory]
    [InlineData("rouge.sav")] // 1re génération : reconnus sans PID
    [InlineData("argent.sav")]
    [InlineData("y.sav")]
    [InlineData("epee.sav")]
    public async Task Update_OfARealSave_KeepsTheWholePark_InItsOrder(string file)
    {
        var save = await Store(file, Real(file));
        var forest = await Forest();
        List<int> chosen;
        using (var db = _db.NewContext())
            chosen = db.BankPokemon.Where(p => p.StoredSaveId == save && !p.IsEgg).OrderBy(p => p.Position).AsEnumerable()
                .Where(p => PokemonSprites.HasDonjonSprites(p.Species)).Select(p => p.Id).Take(ParkService.BaseCapacity).ToList();
        Assert.True((await _park.SetAsync("sacha", forest, chosen)).Ok);
        var before = (await _park.ListAsync("sacha", forest)).Select(p => (p.Species, p.Nickname, p.Level)).ToList();
        Assert.NotEmpty(before);

        await Update(save, file, SaveSessionTests.AddOneHourOfPlay(Real(file), file));

        Assert.Equal(before, (await _park.ListAsync("sacha", forest)).Select(p => (p.Species, p.Nickname, p.Level)));
    }

    [Fact]
    public async Task Update_WithTwinsOfTheSameFingerprint_KeepsAsManyAsBefore()
    {
        // Deux Pokémon de même PID (distribution à PID fixe, copie) : un seul au parc, un seul après.
        var save = await Store("b2.sav", Save(10, Pokemon(Pikachu, 1), Pokemon(Raichu, 1)));
        var forest = await Forest();
        await Put(forest, save, Raichu);

        await Update(save, "b2.sav", Save(11, Pokemon(Pikachu, 1), Pokemon(Raichu, 1)));

        Assert.Equal([Raichu], await InPark(forest)); // celui de la même espèce d'abord
    }

    [Fact]
    public async Task Update_APokemonTheParkNoLongerAccepts_LeavesIt()
    {
        var save = await Store("b2.sav", Save(10, Pokemon(Magikarp, 1), Pokemon(Staryu, 2)));
        var ocean = AddPark(ParkLandscape.Ocean);
        await Put(ocean, save, Magikarp, Staryu);

        // Même empreinte, mais il ne nage plus ; l'autre est devenu une espèce sans sprites de parc.
        Assert.False(PokemonSprites.HasDonjonSprites(514));
        await Update(save, "b2.sav", Save(11, Pokemon(Pikachu, 1), Pokemon(514, 2)));

        Assert.Empty(await InPark(ocean));
    }

    [Fact]
    public async Task ATrade_OnlyTakesTheTradedPokemonOutOfThePark()
    {
        var first = await Store("b2.sav", Save(10, Pokemon(Pikachu, 1), Pokemon(Staryu, 2)));
        var second = await Store("regis.sav", TradeServiceTests.Bw2("Regis", 2, [Machoke], Magikarp));
        var forest = await Forest();
        await Put(forest, first, Pikachu, Staryu);
        var trades = _db.Trades();
        var sent = (await trades.CandidatesAsync("sacha", first, "sacha", second)).Single(c => c.Species == Pikachu);
        var received = (await trades.CandidatesAsync("sacha", second, "sacha", first)).Single(c => c.Species == Magikarp);

        var outcome = await trades.ExecuteInternalAsync("sacha", first, sent, second, received);

        Assert.True(outcome.Ok, outcome.FirstMessage);
        Assert.Equal([Staryu], await InPark(forest));
    }

    [Fact]
    public async Task DeletingTheSave_StillEmptiesThePark()
    {
        var save = await Store("b2.sav", Save(10, Pokemon(Pikachu, 1)));
        var forest = await Forest();
        await Put(forest, save, Pikachu);

        Assert.NotNull(await _saves.DeleteAsync("sacha", save));

        Assert.Empty(await InPark(forest));
    }
}
