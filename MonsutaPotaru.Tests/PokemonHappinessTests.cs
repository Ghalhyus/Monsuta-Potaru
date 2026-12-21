using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Le bonheur suit chaque Pokémon entre les jeux de son joueur, dans les deux sens (choix de l'utilisateur, 2026-12-21 : « Tous les
/// pokémon gardent le bonheur en transitant entre les jeux ») : il arrive avec le sien et revient avec le dernier, au lieu de la valeur
/// de base que lui donnent les vrais jeux chez un nouveau dresseur (<see cref="PokemonHappiness"/>). Pas entre deux joueurs.
/// </summary>
public sealed class PokemonHappinessTests
{
    private const ushort Pikachu = 25;
    private static readonly string[] Files =
        ["rouge.sav", "argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav", "lets-go.sav", "epee.sav", "diamant.sav", "legendes.sav", "ecarlate.sav"];

    private static SaveFile Save(string file) => file switch
    {
        "lets-go.sav" => SwitchSaves.LetsGo("Lili", 777),
        "epee.sav" => SwitchSaves.Sword("Nabil", 778),
        "legendes.sav" => SwitchSaves.Arceus("Rei", 779),
        "diamant.sav" => SwitchSaves.BrilliantDiamond("Lucas", 780),
        "ecarlate.sav" => SwitchSaves.Scarlet("Menzi", 781),
        _ => SwitchSaves.Old(file),
    };

    /// <summary>La sauvegarde, avec dans sa première case un Pikachu de son propre dresseur, au bonheur donné.</summary>
    private static (SaveFile Save, PKM Pokemon) WithPikachu(string file, byte friendship)
    {
        var save = Save(file);
        var pk = save.BlankPKM;
        pk.Species = Pikachu;
        pk.Version = save.Version;
        if (pk.Format > 2)
            pk.Language = Math.Max(2, save.Language);
        (pk.EncryptionConstant, pk.PID, pk.ID32) = (0x87654321, 0x523456F9, save.ID32);
        (pk.OriginalTrainerName, pk.OriginalTrainerGender) = (save.OT, save.Gender);
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Pikachu, Math.Max(2, pk.Language), pk.Format);
        (pk.CurrentLevel, pk.Ball, pk.MetLocation, pk.MetLevel) = (30, 4, 10, 5);
        pk.SetMoves([84, 45]);
        if (pk is GBPKM gameBoy)
            gameBoy.DV16 = 0x5A73;
        else
            pk.RefreshAbility(0);
        pk.CurrentFriendship = friendship;
        pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, 0, 0);
        return (save, save.GetBoxSlotAtIndex(0, 0));
    }

    public static TheoryData<string> Sources => [.. Files.Where(f => f != "rouge.sav")]; // la 1G n'a pas de bonheur

    [Theory]
    [MemberData(nameof(Sources))]
    public void IntoEveryGame_ArrivesWithItsFriendship(string source)
    {
        var (from, _) = WithPikachu(source, 201);
        var file = SwitchSaves.File(from);
        var arrived = 0;
        foreach (var target in Files.Where(f => f != source && f != "rouge.sav"))
        {
            var session = new SaveSession();
            Assert.True(session.Open(1, 1, file, source, out var error), error);
            if (!session.OpenTarget(2, 1, SwitchSaves.File(Save(target)), target, out _))
                continue; // chemin qui n'existe pas (encore)
            Assert.True(session.TryTransfer(0, 0, -1, -1, out error), $"{target} : {error}");
            var transfer = Assert.Single(session.Target!.Transfers);
            var pk = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.True(pk.CurrentFriendship == 201 && pk.Valid, $"{source} → {target} : {pk.CurrentFriendship}");
            arrived++;
        }
        Assert.True(arrived >= 7, $"{source} : {arrived} jeux");
    }

    /// <summary>Un joueur avec ces deux sauvegardes, le Pikachu à 200 dans la première.</summary>
    private static async Task<(TestDatabase Db, PKM Pokemon)> Stored(string source, params string[] others)
    {
        var db = new TestDatabase("sacha");
        var (save, pokemon) = WithPikachu(source, 200);
        foreach (var (file, content) in others.Select(f => (f, Save(f))).Prepend((source, save)))
        {
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(content));
            Assert.True(result.Ok, result.Message);
        }
        return (db, pokemon);
    }

    /// <summary>Change le bonheur du Pokémon dans cette sauvegarde stockée, comme en jouant.</summary>
    private static void Play(TestDatabase db, string file, uint pid, byte friendship)
    {
        using var context = db.NewContext();
        var row = context.StoredSaves.Single(s => s.FileName == file);
        Assert.True(SaveUtil.TryGetSaveFile(row.Data.ToArray(), out var save, file));
        var index = Enumerable.Range(0, save!.SlotCount).First(i => save.GetBoxSlotAtIndex(i) is { Species: not 0 } p && p.PID == pid);
        var pk = save.GetBoxSlotAtIndex(index);
        pk.CurrentFriendship = friendship;
        pk.RefreshChecksum();
        save.SetBoxSlotAtIndex(pk, index, EntityImportSettings.None);
        row.Data = save.Write().ToArray();
        context.SaveChanges();
    }

    [Theory]
    [InlineData("argent.sav", "y.sav")]
    [InlineData("argent.sav", "epee.sav")]
    [InlineData("rouge-feu.sav", "perle.sav")]
    [InlineData("rouge-feu.sav", "epee.sav")]
    [InlineData("perle.sav", "noire-2.sav")]
    [InlineData("perle.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "y.sav")]
    [InlineData("noire-2.sav", "ecarlate.sav")]
    [InlineData("y.sav", "lets-go.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    [InlineData("ultra-soleil.sav", "epee.sav")]
    [InlineData("lets-go.sav", "ecarlate.sav")]
    [InlineData("epee.sav", "legendes.sav")]
    [InlineData("epee.sav", "perle.sav")]
    [InlineData("ecarlate.sav", "noire-2.sav")]
    [InlineData("ecarlate.sav", "diamant.sav")]
    public async Task BackHome_HasTheLastFriendshipItHad(string source, string via)
    {
        var (db, pokemon) = await Stored(source, via);
        using (db)
        {
            var (there, _) = await Gen8ToGen7TransferTests.Travel(db, pokemon, source, via);
            Assert.Equal(200, there.CurrentFriendship);
            Play(db, via, there.PID, 230);
            there.CurrentFriendship = 230;

            var (back, _) = await Gen8ToGen7TransferTests.Travel(db, there, via, source);

            Assert.Equal(230, back.CurrentFriendship);
        }
    }

    [Theory]
    [InlineData("argent.sav")]
    [InlineData("rouge-feu.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("ultra-soleil.sav")]
    [InlineData("epee.sav")]
    public async Task ThroughGen1_WhichHasNone_FindsItAgainEverywhere(string source)
    {
        var (db, pokemon) = await Stored(source, "rouge.sav", "y.sav");
        using (db)
        {
            var (inY, _) = await Gen8ToGen7TransferTests.Travel(db, pokemon, source, "rouge.sav", "y.sav");
            Assert.Equal(200, inY.CurrentFriendship);
            var (back, _) = await Gen8ToGen7TransferTests.Travel(db, inY, "y.sav", source);
            Assert.Equal(200, back.CurrentFriendship);
        }
    }

    [Fact]
    public async Task ChangedInSword_ThenThroughGen1_IsTheOneOfSword()
    {
        // Ultra-Soleil → Épée, où il passe à 230 → Rouge, qui n'en a pas → Y : le dernier bonheur connu, pas celui d'Ultra-Soleil.
        var (db, pokemon) = await Stored("ultra-soleil.sav", "epee.sav", "rouge.sav", "y.sav");
        using (db)
        {
            var (inSword, _) = await Gen8ToGen7TransferTests.Travel(db, pokemon, "ultra-soleil.sav", "epee.sav");
            Play(db, "epee.sav", inSword.PID, 230);
            var (inY, _) = await Gen8ToGen7TransferTests.Travel(db, inSword, "epee.sav", "rouge.sav", "y.sav");
            Assert.Equal(230, inY.CurrentFriendship);
        }
    }

    [Fact]
    public async Task WithdrawnFromStorage_KeepsItToo()
    {
        var (_, pokemon) = WithPikachu("noire-2.sav", 200);
        using var db = await Gen8ToGen7TransferTests.Stored();
        await Gen4ToGen3TransferTests.WithdrawFromStorage(db, pokemon, "epee.sav");
        Assert.Equal(200, Gen5ToGen4TransferTests.Find(db, "epee.sav", pokemon.PID).CurrentFriendship);
    }

    [Theory]
    [InlineData("sacha", 200)] // Échange interne : entre ses propres jeux
    [InlineData("ondine", 50)] // un autre joueur : la valeur de base, comme dans les vrais jeux
    public async Task Traded_KeepsItOnlyBetweenTheSavesOfTheSamePlayer(string other, int expected)
    {
        using var db = new TestDatabase("sacha", "ondine");
        var (mine, _) = WithPikachu("epee.sav", 200);
        var theirs = SwitchSaves.Sword("Gloria", 900, GameVersion.SH);
        var staryu = SwitchSaves.Legal(theirs, 133);
        theirs.SetBoxSlotAtIndex(staryu, 0, 0);
        Assert.True((await db.StoredSaves().AddAsync("sacha", "epee.sav", SwitchSaves.File(mine))).Ok);
        Assert.True((await db.StoredSaves().AddAsync(other, "bouclier.sav", SwitchSaves.File(theirs))).Ok);
        int first = db.StoredSaveId("sacha", "epee.sav"), second = db.StoredSaveId(other, "bouclier.sav");
        var trades = db.Trades();
        var pikachu = (await trades.CandidatesAsync("sacha", first, other, second)).Single();
        var eevee = (await trades.CandidatesAsync(other, second, "sacha", first)).Single();

        var outcome = other == "sacha"
            ? await trades.ExecuteInternalAsync("sacha", first, pikachu, second, eevee)
            : await trades.ExecuteAsync(new TradeSide("sacha", first, pikachu), new TradeSide(other, second, eevee));

        Assert.True(outcome.Ok, outcome.FirstMessage);
        Assert.True(SaveUtil.TryGetSaveFile(db.StoredData(second), out var after));
        Assert.Equal((Pikachu, expected), (after!.GetBoxSlotAtIndex(0, 0).Species, after.GetBoxSlotAtIndex(0, 0).CurrentFriendship));
    }

    [Fact]
    public void AnEgg_KeepsItsStepsToHatch()
    {
        var (save, pokemon) = WithPikachu("y.sav", 12);
        pokemon.IsEgg = true; // le même octet compte les pas avant l'éclosion
        pokemon.RefreshChecksum();
        Assert.Null(PokemonHappiness.Of(pokemon));
        Assert.Equal(12, save.GetBoxSlotAtIndex(0, 0).CurrentFriendship);
    }
}
