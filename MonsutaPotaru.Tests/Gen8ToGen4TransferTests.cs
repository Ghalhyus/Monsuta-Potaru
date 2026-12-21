using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 4e
/// (Diamant, Perle, Platine, HeartGold, SoulSilver), qu'aucun vrai jeu ne fait (2026-12-21) : les étapes 8G → 7G, 6G, 5G puis 4G
/// enchaînées, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chacune, rendus par tous les chemins. Vraies
/// sauvegardes de l'utilisateur : <c>epee.sav</c> en départ, <c>perle.sav</c> et <c>heartgold.sav</c> en arrivée ; les autres
/// fabriquées.
/// </summary>
public sealed class Gen8ToGen4TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Spinda = 327, Rotom = 479, Dialga = 483, Arceus = 493, Snivy = 495;
    private const ushort Tackle = 33;
    private const int StaticAbility = 9, Levitate = 26, Leftovers = 234, HeavyDutyBoots = 1120;

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

    private static SaveFile HeartGold() => SwitchSaves.Old("heartgold.sav");

    private static PK4 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Pearl(), pk, new PokemonPast(), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK4>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(Pearl(), pk, out var error));
        return error;
    }

    [Fact]
    public void Gen8_LeadsToFourthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Pearl(), HeartGold(), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    public void RealSword_EveryFourthGenerationPokemon_ArrivesAsItWas(string to)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old("epee.sav")), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK8 pk)
                continue;
            if (pk.Species > 493 || !PersonalTable.HGSS.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(pk.Species > 493 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK4>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.Form, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny), (arrived.Species, arrived.Form, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny));
            Assert.Equal(Ivs(pk).Concat(Evs(pk)), Ivs(arrived).Concat(Evs(arrived)));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 467), arrived.Moves.Where(m => m != 0));
            Assert.True(arrived.ChecksumValid);
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 40 && refused > 60 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var arrived = Arrive(Pokemon());
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", (byte)Ball.Poke, StaticAbility, GameVersion.P, (byte)30), // la Rêve Ball est de la 5G
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability, arrived.Version, arrived.MetLevel));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, true), (arrived.Move1_PPUps, arrived.RibbonChampionSinnoh));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        Assert.Equal((byte)Ball.Great, Arrive(Legends()).Ball);
    }

    [Fact]
    public void Refusals_AddUp()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Snivy}).", Refusal(Pokemon(Snivy)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheFourthGeneration()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal(Leftovers, Arrive(pk).HeldItem);
        pk.HeldItem = HeavyDutyBoots; // au stockage interne, pas de sac où les rendre
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk));

        var arceus = Diamond(Arceus, form: 9);
        arceus.HeldItem = 298; // Plaque Flamme : la 4G compte un type « ??? » de plus
        var fire = Arrive(arceus);
        Assert.Equal((298, (byte)10), (fire.HeldItem, fire.Form));
        Assert.Equal((byte)0, Arrive(Legends(Dialga, form: 1)).Form);

        var rotom = Diamond(Rotom, form: 2);
        Assert.Equal((byte)0, Arrive(rotom).Form); // Perle n'a pas ses formes
        Assert.Equal((byte)2, Arrive(rotom, HeartGold()).Form);
    }

    [Fact]
    public async Task Spinda_KeepsItsSpots_AndFindsItsNatureAndItsMintAgain()
    {
        var original = Diamond(Spinda);
        using var db = await Stored(("diamant.sav", original));
        var (inPearl, _) = await Travel(db, original, "diamant.sav", "perle.sav");
        Assert.Equal(original.EncryptionConstant >> 8, inPearl.PID >> 8); // trois taches sur quatre
        Assert.Equal((inPearl.PID % 25, original.Gender), ((uint)inPearl.Nature, inPearl.Gender)); // la 4G tire la nature du PID

        var (back, _) = await Travel(db, inPearl, "perle.sav", "diamant.sav");
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, Nature.Timid), (back.PID, back.EncryptionConstant, back.Nature, back.StatAlignment));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("perle.sav", "noire-2.sav")]
    [InlineData("perle.sav", "y.sav")]
    [InlineData("perle.sav", "ultra-soleil.sav")]
    [InlineData("perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav")] // s'arrête partout
    [InlineData("ultra-soleil.sav", "noire-2.sav", "perle.sav")]
    [InlineData("perle.sav", "lets-go.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((8, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, Nature.Timid, (ushort)10, GameVersion.SW, true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.StatAlignment, pk.MetLocation, pk.Version, pk.CanGigantamax));
        Assert.Equal(("Abcdefghijkl", "Ghalhyus", (byte)Ball.Dream, true, original.HyperTrainFlags), (pk.Nickname, pk.OriginalTrainerName, pk.Ball, pk.RibbonChampionGalar, pk.HyperTrainFlags));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk)));
        Assert.DoesNotContain(8, await Kept(db));

        // Redescendu : né en 8G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "epee.sav", "perle.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Timid, 31, GameVersion.P), (again.Nature, again.IV_ATK, again.Version));
    }

    [Theory]
    [InlineData("noire-2.sav", 5, GameVersion.B2, 31)]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));
        var (stopped, transfer) = await Travel(db, original, "epee.sav", "perle.sav", stop);
        Assert.Equal((generation, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((Nature.Timid, version, attack), (stopped.Nature, stopped.Version, stopped.IV_ATK));
        Assert.Contains(8, await Kept(db)); // le reste l'attend en 8G
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav", "noire-2.sav")]
    public async Task RealPokemonOfPearl_ThroughGen8_GetsItsCaptureBack(params string[] path)
    {
        using var db = await Stored();
        var originals = Pearl().BoxData.OfType<PK4>()
            .Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SWSH.IsPresentInGame(p.Species, p.Form)).Take(5).ToList();
        foreach (var original in originals)
        {
            var (back, transfer) = await Travel(db, original, ["perle.sav", .. path, "perle.sav"]);
            var pk = Assert.IsType<PK4>(back);
            Assert.Equal(4, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.GroundTile),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.GroundTile));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(5, originals.Count);
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughGen8AndPearl_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "epee.sav", "perle.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    [Fact]
    public async Task CosplayPikachu_PutsItsCostumeBack_AfterGen8AndPearl()
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        (original.Version, original.Form) = (GameVersion.OR, 3);
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, "rubis-omega.sav", "epee.sav", "perle.sav", "rubis-omega.sav");
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Theory]
    [InlineData("perle.sav", "Perle — ", 0x123456F9u)]
    [InlineData("noire-2.sav", "Noire 2 — ", 0x12345601u)] // un PID qui change aussi en 5G, pour garder son sexe
    public async Task ChangedPid_RibbonsOriginAndOldCopyStillFollow(string to, string place, uint pid)
    {
        var original = Pokemon(pid: pid);
        using var db = await Stored(("epee.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (below, _) = await Travel(db, original, "epee.sav", to);
        Assert.NotEqual(original.PID, below.PID);
        Assert.StartsWith(place, Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Épée", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(below)));
        await using (var context = db.NewContext()) // la vieille copie d'Épée a encore l'ancien PID
            Assert.StartsWith(place, Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, below, to, "epee.sav");
        Assert.StartsWith("Épée — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "perle.sav");
        var inPearl = Gen5ToGen4TransferTests.Find(db, "perle.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inPearl.Nature, inPearl.IV_ATK));
        await arrive(db, inPearl, "epee.sav");

        var back = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.Equal((Nature.Modest, true, 4), (back.Nature, back.CanGigantamax, back.IV_ATK));
    }
}
