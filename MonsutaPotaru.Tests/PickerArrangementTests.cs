using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Vue condensée des Pokémon à choisir d'un échange : le tri de « Ma collection » appliqué en mémoire. Comparé à la vraie
/// collection (requête en base) sur la même sauvegarde stockée.
/// </summary>
public sealed class PickerArrangementTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");

    public void Dispose() => _db.Dispose();

    /// <summary>
    /// Noire 2 de Sacha : deux Pikachu (dont un Pikachu femelle surnommé « Zébulon »), Salamèche, Abo, un œuf de Ronflex, Bulbizarre,
    /// dans le désordre du Pokédex et de l'alphabet. Les ID de sauvegarde : celle de Sacha, et celle d'Ondine (pour l'échange).
    /// </summary>
    private async Task<(int Sacha, int Ondine)> StoreAsync()
    {
        var sav = new SAV5B2W2 { OT = "Sacha", TID16 = 1, SID16 = 1, PlayedHours = 10 };
        var named = SaveSessionTests.CreatePk5(25, 40, "Sacha", 1);
        named.Nickname = "Zébulon";
        named.IsNicknamed = true;
        named.RefreshChecksum();
        var egg = SaveSessionTests.CreateEgg(143, "Sacha", 6);
        PKM[] box =
        [
            SaveSessionTests.CreatePk5(25, 5, "Sacha", 0), named, SaveSessionTests.CreatePk5(4, 12, "Sacha", 2),
            egg, SaveSessionTests.CreatePk5(23, 8, "Sacha", 3), SaveSessionTests.CreatePk5(1, 7, "Sacha", 4),
        ];
        sav.SetPartySlotAtIndex(SaveSessionTests.CreatePk5(133, 20, "Sacha", 5), 0);
        for (var i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(box[i], 0, i);
        var saves = _db.StoredSaves();
        Assert.True((await saves.AddAsync("sacha", "b2.sav", sav.Write().ToArray())).Ok);
        Assert.True((await saves.AddAsync("ondine", "b2.sav", TradeServiceTests.Bw2("Ondine", 2, [7]))).Ok);
        return ((await saves.ListAsync("sacha")).Single().Id, (await saves.ListAsync("ondine")).Single().Id);
    }

    public static TheoryData<CollectionSortBy, bool> Sorts() => new()
    {
        { CollectionSortBy.Arrival, false }, { CollectionSortBy.Arrival, true }, { CollectionSortBy.Name, false },
        { CollectionSortBy.Name, true }, { CollectionSortBy.Dex, false }, { CollectionSortBy.Dex, true },
    };

    [Theory]
    [MemberData(nameof(Sorts))]
    public async Task Sort_GivesTheOrderOfTheCollection_ForTheSameSave(CollectionSortBy by, bool reversed)
    {
        var (sacha, ondine) = await StoreAsync();
        var sort = new CollectionSort(by, reversed);
        // Ce que montre « Ma collection » de Sacha, filtrée sur cette sauvegarde
        var collection = await _db.Bank().GetRangeAsync("sacha", null, 0, 100, CollectionFilter.Save(sacha), sort);
        // Ce que voit Ondine de la même sauvegarde dans un échange (dans l'ordre de la sauvegarde), rangé en mémoire
        var candidates = await _db.Trades().CandidatesAsync("sacha", sacha, "ondine", ondine);
        var sorted = PickerArrangement.Sort(candidates, sort, c => c.Traits, c => new PickerArrival(default, candidates.IndexOf(c), 0));

        Assert.Equal(7, collection.Count);
        Assert.Equal(collection.Select(p => (p.Species, p.Level)), sorted.Select(c => (c.Species, (byte)c.Level)));
        Assert.True(sorted[^1].IsEgg); // l'œuf à la fin, dans tous les tris
    }

    [Fact]
    public void Arrival_UsesDatesThenPlace_LikeTheCollection()
    {
        // GTS : Pokémon de toute la collection, chacun sa date d'arrivée
        var now = DateTime.UtcNow;
        (ushort Species, DateTime At, int Position)[] items = [(25, now.AddDays(-2), 0), (4, now, 3), (1, now, 1), (7, now.AddDays(-1), 0)];
        var info = new PokemonInfo();
        PokemonFilterTraits Traits((ushort Species, DateTime At, int Position) i)
        {
            var pk = SaveSessionTests.CreatePk5(i.Species, 10, "Ludo", i.Species);
            return PokemonFilterTraits.Of(pk, info.Describe(pk));
        }

        var recent = PickerArrangement.Sort(items, default, Traits, i => new PickerArrival(i.At, i.Position, i.Species));
        Assert.Equal([1, 4, 7, 25], recent.Select(i => (int)i.Species)); // les plus récents d'abord, puis par place
        var oldest = PickerArrangement.Sort(items, new(CollectionSortBy.Arrival, true), Traits, i => new PickerArrival(i.At, i.Position, i.Species));
        Assert.Equal([25, 7, 4, 1], oldest.Select(i => (int)i.Species));
    }

    [Fact]
    public void Traits_OfACollectionRow_KeepWhatTheFiltersAndSortsRead()
    {
        var row = new BankPokemon
        {
            Species = 25, Form = 1, Nickname = "Zébulon", SpeciesName = "Pikachu", Level = 40, Gender = 1, IsShiny = true, Type1 = 12,
            Type2 = 12, Nature = 3, Ability = 9, IvHp = 31, IvSpe = 30, FormKind = FormKind.Alola, MegaReady = true,
        };
        var traits = PokemonFilterTraits.Of(row);
        Assert.Equal((25, "Zébulon", "Pikachu", (byte)40, (byte)1, true, (byte)3, 9, (byte)31, (byte)30, (byte)1),
            (traits.Species, traits.Nickname, traits.SpeciesName, traits.Level, traits.Gender, traits.IsShiny, traits.Nature, traits.Ability,
                traits.IvHp, traits.IvSpe, traits.Form));
        Assert.Equal("pikachu", traits.ToRow().SortName);

        var egg = PokemonFilterTraits.Of(new BankPokemon { Species = 143, IsEgg = true, IsShiny = true, Nickname = "Œuf", SpeciesName = "Ronflex" });
        Assert.Equal(("Œuf", "", false, (byte)2), (egg.Nickname, egg.SpeciesName, egg.IsShiny, egg.Gender)); // rien de son contenu
    }
}
