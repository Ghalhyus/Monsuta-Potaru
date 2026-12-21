using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 6e (X, Y,
/// Rubis Oméga, Saphir Alpha), qu'aucun vrai jeu ne fait (2026-12-21) : la 8G → 7G (<see cref="Gen8Transfer.Stage"/>) puis la
/// 7G → 6G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté en 7G, rendus par tous les chemins. Vraies sauvegardes de
/// l'utilisateur : <c>epee.sav</c> en départ, <c>y.sav</c> et <c>rubis-omega.sav</c> en arrivée ; les autres fabriquées.
/// </summary>
public sealed class Gen8ToGen6TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Dialga = 483, Arceus = 493, Rowlet = 722;
    private const ushort Tackle = 33;
    private const int StaticAbility = 9, Levitate = 26, CursedBody = 130;
    private const int Leftovers = 234, ElectricSeed = 881, HeavyDutyBoots = 1120, FistPlate = 303;

    private static PK6 Arrive(PKM pk, SaveFile? to = null, params TransferMemory[] kept)
    {
        var arrived = SaveSession.PrepareFor(to ?? SwitchSaves.Y(), pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK6>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Y(), pk, out var error));
        return error;
    }

    [Fact]
    public void Gen8_LeadsToSixthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    public void RealSword_EverySixthGenerationPokemon_ArrivesAsItWas_AndComesBackIdentical(string to)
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
            if (pk.Species > 721 || !PersonalTable.AO.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(pk.Species > 721 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK6>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.Form, pk.PID, pk.EncryptionConstant, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny, pk.Nickname, pk.OriginalTrainerName),
                (arrived.Species, arrived.Form, arrived.PID, arrived.EncryptionConstant, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Nickname, arrived.OriginalTrainerName));
            Assert.Equal(Ivs(pk).Concat(Evs(pk)), Ivs(arrived).Concat(Evs(arrived)));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 621), arrived.Moves.Where(m => m != 0));
            Assert.Equal((30001, true), (arrived.MetLocation, arrived.ChecksumValid));
            Assert.NotEqual(GameVersion.Any, arrived.Version);

            // Retour par l'étape de la 7G : identique octet pour octet, aux attaques et à l'objet près (posés par le transfert).
            var stage = Gen8Transfer.Stage(pk, default);
            var back = TransferMemories.RestoreGen8(TransferMemories.RestoreGen7(arrived, MemoryOf(stage, arrived)), MemoryOf(pk, stage), session.Save);
            var (before, after) = (WithoutMoves(pk), WithoutMoves(back));
            Assert.Equal("", string.Join(" ", Enumerable.Range(8, before.Length - 8).Where(i => before[i] != after[i]).Select(i => $"{pk.Species} 0x{i:X2} {before[i]}->{after[i]}")));
            moved++;
        }
        Assert.True(moved > 80 && refused > 30 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void BothSteps_ApplyTheirRules()
    {
        // Pikachu d'Épée : menthe en vraie nature, IV entraîné à 31, attaque de la 8G oubliée ; Ectoplasma : Lévitation.
        var arrived = Arrive(Pokemon());
        Assert.Equal((Nature.Timid, "Abcdefghijkl", "Ghalhyus", (byte)Ball.Dream, StaticAbility, GameVersion.Y, (byte)30),
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability, arrived.Version, arrived.MetLevel));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, (byte)40, true, 1), (arrived.Move1_PPUps, arrived.ContestCool, arrived.RibbonChampionSinnoh, arrived.MarkingValue));
        var y = (SAV6)SwitchSaves.Y();
        Assert.Equal((y.ConsoleRegion, y.Country), (arrived.ConsoleRegion, arrived.Country));

        var gengar = Pokemon(Gengar);
        Assert.Equal(CursedBody, gengar.Ability);
        Assert.Equal(Levitate, Arrive(gengar).Ability);
        Assert.Equal((byte)Ball.Heavy, Arrive(Legends(ball: Ball.LAHeavy)).Ball);
        Assert.Equal((byte)Ball.Poke, Arrive(Legends(ball: Ball.LAJet)).Ball);
    }

    [Fact]
    public void Refusals_AddUp()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Pikachu, form: 1))); // à casquette
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Rowlet}).", Refusal(Pokemon(Rowlet)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheSixthGeneration()
    {
        var plate = Diamond(Arceus, form: 1);
        plate.HeldItem = FistPlate;
        var held = Arrive(plate);
        Assert.Equal((1, FistPlate), (held.Form, held.HeldItem));
        Assert.Equal(0, Arrive(Legends(Arceus, form: 1)).Form);
        Assert.Equal(0, Arrive(Legends(Dialga, form: 1)).Form);
    }

    [Theory]
    [InlineData(Leftovers, Leftovers, 0)]
    [InlineData(ElectricSeed, 0, ElectricSeed)] // de la 7G
    [InlineData(HeavyDutyBoots, 0, HeavyDutyBoots)] // de la 8G
    public void HeldItem_Stays_OrGoesBackToTheBag(int item, int arrived, int returned)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        var source = SwitchSaves.Sword();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Y()), "y.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((arrived, returned), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("y.sav")]
    [InlineData("y.sav", "ultra-soleil.sav")] // s'arrête en 7G au retour
    [InlineData("y.sav", "ultra-soleil.sav", "y.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    [InlineData("y.sav", "lets-go.sav")]
    [InlineData("y.sav", "rubis-omega.sav")]
    public async Task Down_ThenUp_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((8, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, Nature.Modest, Nature.Timid, (ushort)10, GameVersion.SW, true, 0xABCDEFul),
            (pk.PID, pk.Nature, pk.StatAlignment, pk.MetLocation, pk.Version, pk.CanGigantamax, pk.Tracker));
        Assert.Equal((true, true, "Abcdefghijkl", original.HyperTrainFlags), (pk.RibbonChampionGalar, pk.RibbonMarkDusk, pk.Nickname, pk.HyperTrainFlags));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk)));
        Assert.DoesNotContain(8, await Kept(db));

        // Redescendu : toujours né en 8G pour la 6G.
        var (again, _) = await Travel(db, back, "epee.sav", "y.sav");
        Assert.Equal(((ushort)30001, GameVersion.Y, 31), (again.MetLocation, again.Version, again.IV_ATK));
    }

    [Theory]
    [InlineData("legendes.sav", 81)]
    [InlineData("epee.sav", 8)]
    public async Task StoppingInTheSeventh_ItArrivesThereForTheFirstTime(string from, int home)
    {
        PKM original = home == 81 ? Legends() : Pokemon();
        using var db = await Stored((from, original));
        var (inUltraSun, transfer) = await Travel(db, original, from, "y.sav", "ultra-soleil.sav");

        var pk = Assert.IsType<PK7>(inUltraSun);
        var console = (SAV7)SwitchSaves.UltraSun();
        Assert.Equal((7, home), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, "Abcdefghijkl", Nature.Timid, GameVersion.US, (ushort)30001, 4), (pk.PID, pk.Nickname, pk.Nature, pk.Version, pk.MetLocation, pk.IV_ATK));
        Assert.Equal((true, console.ConsoleRegion, console.Country), (pk.HT_ATK, pk.ConsoleRegion, pk.Country));
        Assert.Contains(home, await Kept(db)); // le reste l'attend en 8G
    }

    [Fact]
    public async Task FromLegendsArceus_ThroughOmegaRuby_IsABaronAgain()
    {
        var original = Legends();
        using var db = await Stored(("legendes.sav", original));
        var (back, _) = await Travel(db, original, "legendes.sav", "rubis-omega.sav", "legendes.sav");
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)Ball.LAGreat, GameVersion.PLA), (pk.IsAlpha, pk.GV_ATK, pk.Ball, pk.Version));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("ultra-soleil.sav", "epee.sav")]
    public async Task RealPokemonOfY_ThroughGen8_ComesBackAsItWas_AndLegal(params string[] path)
    {
        // Montés en 8G et redescendus : même lieu de capture, même console, même affection, que la 8G ne note pas.
        using var db = await Stored();
        var originals = SwitchSaves.Y().BoxData.OfType<PK6>()
            .Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SWSH.IsPresentInGame(p.Species, p.Form)).Take(5).ToList();
        foreach (var original in originals)
        {
            var (back, transfer) = await Travel(db, original, ["y.sav", .. path, "y.sav"]);
            var pk = Assert.IsType<PK6>(back);
            Assert.Equal(6, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature));
            Assert.Equal((original.ConsoleRegion, original.Country, original.Region, original.OriginalTrainerAffection), (pk.ConsoleRegion, pk.Country, pk.Region, pk.OriginalTrainerAffection));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(5, originals.Count);
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("legendes.sav", "y.sav")] // en X / Y, le costume attend encore
    [InlineData("epee.sav", "ultra-soleil.sav")]
    public async Task CosplayPikachu_PutsItsCostumeBack_AfterGen8(params string[] path)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        (original.Version, original.Form) = (GameVersion.OR, 3);
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, ["rubis-omega.sav", .. path, "rubis-omega.sav"]);
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Theory]
    [InlineData("epee.sav", "y.sav")]
    [InlineData("epee.sav", "y.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav", "y.sav", "epee.sav")]
    public async Task PokemonOfLetsGo_ThroughGen8AndY_FindsItsCandiesAgain(params string[] path)
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, ["lets-go.sav", .. path, "lets-go.sav"]);
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID, true), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID, pk.HT_DEF));
    }

    [Fact]
    public async Task PokemonOfUltraSun_ThroughSwordAndY_IsItselfAgain()
    {
        var original = Gen7ToGen6TransferTests.Pokemon(Pikachu);
        using var db = await Stored(("ultra-soleil.sav", original));
        var (back, transfer) = await Travel(db, original, "ultra-soleil.sav", "epee.sav", "y.sav", "ultra-soleil.sav");
        var pk = Assert.IsType<PK7>(back);
        Assert.Equal((7, 7), (transfer.Kept?.Generation, transfer.Home)); // il y a vraiment été
        Assert.Equal((GameVersion.US, (ushort)10, (byte)Ball.Beast, true, original.Country), (pk.Version, pk.MetLocation, pk.Ball, pk.RibbonChampionAlola, pk.Country));
        Assert.Equal(Ivs(original), Ivs(pk));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "y.sav");
        var inY = Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID);
        Assert.Equal((Nature.Timid, 31), (inY.Nature, inY.IV_ATK));
        await arrive(db, inY, "epee.sav");

        var back = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.Equal((Nature.Modest, true, 4), (back.Nature, back.CanGigantamax, back.IV_ATK));
    }
}
