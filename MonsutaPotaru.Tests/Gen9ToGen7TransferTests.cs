using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 7e génération (Soleil à Ultra-Lune, et Let's Go), qu'aucun vrai jeu ne fait : les règles de
/// la 8G → 7G (<see cref="Gen8Transfer"/>), droit en 7G, même pour une espèce qu'aucun jeu de la 8G n'a ; le Pokémon de la 9G rendu au
/// retour, et ce qu'il avait en 8G, dans son jeu (<see cref="TransferMemories"/>). Vraies Ultra-Soleil et Y, les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen7TransferTests
{
    private const ushort Pikachu = 25, Raichu = 26, Tauros = 128, Wooper = 194, Gallade = 475, Dialga = 483, Arceus = 493, Oricorio = 741,
        Growlithe = 58, Rillaboom = 812, Sprigatito = 906;
    private const ushort Tackle = 33;
    private const int Leftovers = 234, FistPlate = 303, Tm001 = 328, Sharpness = 292, Justified = 154, Steadfast = 80;

    private static SaveFile Gen7(string game) => game switch
    {
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Soleil" => SwitchSaves.Sun(),
        _ => SwitchSaves.LetsGo(),
    };

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static T Arrive<T>(PKM pk, SaveFile to, params TransferMemory[] kept) where T : PKM
    {
        var arrived = SaveSession.PrepareFor(to, pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsAssignableFrom<T>(arrived);
    }

    private static string Refusal(PKM pk, SaveFile to)
    {
        Assert.Null(SaveSession.PrepareFor(to, pk, out var error));
        return error;
    }

    [Theory]
    [InlineData("Ultra-Soleil")]
    [InlineData("Soleil")]
    [InlineData("Let's Go")]
    public void ScarletAndViolet_LeadToTheSeventhGeneration_ArrivingIllegal_AndBack(string game)
    {
        var target = Gen7(game);
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Contains(target.Version, GenerationTransfer.TargetVersions(source));
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
        }
    }

    // ---------- Conversion ----------

    [Fact]
    public void IntoUltraSun_KeepsItsIdentity_AndTheMintBecomesItsNature()
    {
        var original = Pokemon();
        var pk = Arrive<PK7>(original, Gen7("Ultra-Soleil"));
        Assert.Equal((original.PID, original.EncryptionConstant, original.EXP, "Ghalhyus", "Abcdefghijkl", original.IsShiny, original.Gender),
            (pk.PID, pk.EncryptionConstant, pk.EXP, pk.OriginalTrainerName, pk.Nickname, pk.IsShiny, pk.Gender));
        Assert.Equal((Nature.Timid, (byte)Ball.Dream, true, original.HyperTrainFlags), (pk.Nature, pk.Ball, pk.RibbonChampionSinnoh, pk.HyperTrainFlags));
        Assert.Equal(Gen8ToGen7TransferTests.Ivs(original).Concat(Gen8ToGen7TransferTests.Evs(original)), Gen8ToGen7TransferTests.Ivs(pk).Concat(Gen8ToGen7TransferTests.Evs(pk)));
        Assert.Equal((GameVersion.US, (ushort)30001, (byte)30), (pk.Version, pk.MetLocation, pk.MetLevel)); // né en 9G : arrive comme par échange
        Assert.Equal((Tackle, (ushort)0), (pk.Move1, pk.Move2)); // Téra Explosion n'existe pas en 7G
    }

    [Fact]
    public void IntoLetsGo_KeepsItsEvs_AndTheSizeTheGameShows()
    {
        var pk = Arrive<PB7>(Pokemon(), Gen7("Let's Go"));
        Assert.Equal((160, (byte)200, (byte)Ball.Poke, Nature.Timid), (pk.EVTotal, pk.HeightScalar, pk.Ball, pk.Nature));
        Assert.Equal("Cette espèce n'existe pas dans ce jeu.", Refusal(Pokemon(Gallade), Gen7("Let's Go")));
    }

    [Fact]
    public void SpeciesAbsentFromEveryGen8Game_GoesStraightToUltraSun()
    {
        Assert.False(SaveSession.HasSpecies(SwitchSaves.Sword(), Oricorio) || SaveSession.HasSpecies(SwitchSaves.Arceus(), Oricorio) || SaveSession.HasSpecies(SwitchSaves.BrilliantDiamond(), Oricorio));
        var pk = Arrive<PK7>(Pokemon(Oricorio, form: 2), Gen7("Ultra-Soleil"));
        Assert.Equal((Oricorio, (byte)2), (pk.Species, pk.Form));
    }

    [Fact]
    public void AbilityBallAndForms_FollowTheRulesOfGen8ToGen7()
    {
        var ultraSun = Gen7("Ultra-Soleil");
        var gallade = Pokemon(Gallade);
        (gallade.Ability, gallade.AbilityNumber, gallade.Ball) = (Sharpness, 2, (byte)Ball.LAUltra);
        var arrived = Arrive<PK7>(gallade, ultraSun);
        Assert.Equal((Steadfast, 2, (byte)Ball.Ultra), (arrived.Ability, arrived.AbilityNumber, arrived.Ball));
        gallade.RefreshAbility(2); // talent caché
        var hidden = Arrive<PK7>(gallade, ultraSun);
        Assert.Equal((Justified, 4), (hidden.Ability, hidden.AbilityNumber));

        Assert.Equal(0, Arrive<PK7>(Pokemon(Dialga, form: 1), ultraSun).Form);
        var arceus = Pokemon(Arceus, form: 1);
        arceus.HeldItem = FistPlate;
        var fighting = Arrive<PK7>(arceus, ultraSun);
        Assert.Equal((1, FistPlate), (fighting.Form, fighting.HeldItem));
        Assert.Equal(1, Arrive<PK7>(Pokemon(Raichu, form: 1), ultraSun).Form); // d'Alola
    }

    [Fact]
    public void WhatTheGameLacksIsRefused()
    {
        var ultraSun = Gen7("Ultra-Soleil");
        foreach (var (species, form) in new (ushort, byte)[] { (Tauros, 1), (Wooper, 1), (Growlithe, 1) })
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: form), ultraSun));
        foreach (var species in new[] { Rillaboom, Sprigatito })
            Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{species}).", Refusal(Pokemon(species), ultraSun));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg, ultraSun));
    }

    [Theory]
    [InlineData("Ultra-Soleil", Leftovers, 0)]
    [InlineData("Ultra-Soleil", Tm001, Tm001)] // une CT ne se tient pas en 7G
    [InlineData("Let's Go", Leftovers, Leftovers)] // aucun objet tenu
    public void Transfer_HeldItem_StaysOrGoesBackToTheBag(string game, int item, int returned)
    {
        var source = SwitchSaves.Scarlet();
        var pk = Pokemon();
        pk.HeldItem = item;
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.Open(1, 1, SwitchSaves.File(source), "depart", out var error), error);
        Assert.True(session.OpenTarget(2, 1, SwitchSaves.File(Gen7(game)), "arrivee", out error), error);

        Assert.True(session.TryTransfer(0, 0, -1, 0, out error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((returned, returned == 0 ? item : 0), (transfer.ReturnedItem, session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    [InlineData("ultra-soleil.sav", "lets-go.sav")]
    [InlineData("ultra-soleil.sav", "y.sav")] // de la 6G droit en 9G
    [InlineData("ultra-soleil.sav", "y.sav", "noire-2.sav")]
    [InlineData("ultra-soleil.sav", "epee.sav")]
    [InlineData("ultra-soleil.sav", "epee.sav", "legendes.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav", "diamant.sav")]
    public async Task Down_ThenUp_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("ecarlate.sav", original));

        var (back, transfer) = await Gen8ToGen7TransferTests.Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        var pk = Assert.IsType<PK9>(back);
        Assert.Equal(9, transfer.Kept?.Generation);
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(pk));
        Assert.DoesNotContain(9, await Gen8ToGen7TransferTests.Kept(db));

        // Redescendu : toujours né en 9G pour la 7G.
        var (again, _) = await Gen8ToGen7TransferTests.Travel(db, back, "ecarlate.sav", "ultra-soleil.sav");
        Assert.Equal((GameVersion.US, (ushort)30001, Nature.Timid), (again.Version, again.MetLocation, again.Nature));
    }

    [Fact]
    public async Task ThroughUltraSun_IntoSword_ArrivesAsByHome_NotAsAPokemonOfUltraSun()
    {
        var original = Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("ecarlate.sav", original));
        var (inSword, transfer) = await Gen8ToGen7TransferTests.Travel(db, original, "ecarlate.sav", "ultra-soleil.sav", "epee.sav");
        var direct = Arrive<PK8>(original, SwitchSaves.Sword("Nabil", 778));
        Assert.Equal(9, transfer.Kept?.Generation);
        Assert.Equal((direct.Version, direct.MetLocation, Nature.Modest, Nature.Timid, direct.Ball), (inSword.Version, inSword.MetLocation, inSword.Nature, inSword.StatAlignment, inSword.Ball));
        Assert.Contains(9, await Gen8ToGen7TransferTests.Kept(db)); // l'attend en 9G
    }

    [Theory]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav", "legendes.sav")]
    [InlineData("ecarlate.sav", "lets-go.sav", "ecarlate.sav")]
    public async Task PokemonOfSword_ThroughScarletAndGen7_FindsItsDynamaxLevelAgain(params string[] path)
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("epee.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, ["epee.sav", .. path, "epee.sav"]);
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, Nature.Timid, GameVersion.SW, (ushort)10), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.StatAlignment, pk.Version, pk.MetLocation));
        Assert.Equal(Gen8ToGen7TransferTests.Evs(original), Gen8ToGen7TransferTests.Evs(pk));
    }

    [Fact]
    public async Task PokemonOfUltraSun_ClimbedToScarlet_ComesBackAsItWas()
    {
        var original = Gen7ToGen6TransferTests.Pokemon(Pikachu);
        (original.OriginalTrainerAffection, original.Geo1_Country) = (77, 78);
        using var db = await Gen8ToGen7TransferTests.Stored(("ultra-soleil.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, "ultra-soleil.sav", "ecarlate.sav", "ultra-soleil.sav");
        var pk = Assert.IsType<PK7>(back);
        Assert.Equal((GameVersion.US, (ushort)10, original.Ball, original.ConsoleRegion, original.Country, (byte)77),
            (pk.Version, pk.MetLocation, pk.Ball, pk.ConsoleRegion, pk.Country, pk.OriginalTrainerAffection));
    }

    [Fact]
    public async Task PokemonOfLetsGo_ClimbedToScarlet_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Gen8ToGen7TransferTests.Stored(("lets-go.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, "lets-go.sav", "ecarlate.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((original.AV_ATK, original.AV_HP, original.HeightScalar, GameVersion.GP), (pk.AV_ATK, pk.AV_HP, pk.HeightScalar, pk.Version));
    }

    [Fact]
    public void ChangedInUltraSun_ThenBack_KeepsWhatItGained()
    {
        var original = Pokemon();
        var inUltraSun = Arrive<PK7>(original, Gen7("Ultra-Soleil"));
        var memory = Gen8ToGen7TransferTests.MemoryOf(original, inUltraSun);
        (inUltraSun.Species, inUltraSun.Form, inUltraSun.CurrentLevel, inUltraSun.HT_SPE, inUltraSun.Nickname) = (Raichu, 1, 45, true, "Pika"); // d'Alola
        inUltraSun.RefreshAbility(0);

        var back = Arrive<PK9>(inUltraSun, SwitchSaves.Scarlet(), memory);

        Assert.Equal((Raichu, (byte)1, (byte)45, (byte)45, true, true, "Pika"), (back.Species, back.Form, back.CurrentLevel, back.ObedienceLevel, back.HT_ATK, back.HT_SPE, back.Nickname));
        Assert.Equal((MoveType.Ghost, Nature.Modest, Nature.Timid), (back.TeraTypeOverride, back.Nature, back.StatAlignment));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "ultra-soleil.sav");
        var inUltraSun = Assert.IsType<PK7>(Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID));
        Assert.Equal(Nature.Timid, inUltraSun.Nature);
        await arrive(db, inUltraSun, "ecarlate.sav");
        Assert.Equal(MoveType.Ghost, Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID)).TeraTypeOverride);
    }

    [Fact]
    public void PokemonCaughtInScarlet_ThroughUltraSun_ComeBackIdenticalAndLegal()
    {
        var (scarlet, ultraSun, legal) = (SwitchSaves.Scarlet("Menzi", 781), Gen7("Ultra-Soleil"), 0);
        var free = Enumerable.Range(0, ultraSun.BoxCount * 30).First(i => ultraSun.GetBoxSlotAtIndex(i / 30, i % 30).Species == 0);
        foreach (var species in new ushort[] { Pikachu, 133, Gallade, 92, 215, 280, 443, 447, 453, Oricorio, 744, 757, 782 })
        {
            var original = (PK9)SwitchSaves.Legal(scarlet, species);
            ultraSun.SetBoxSlotAtIndex(Arrive<PK7>(original, ultraSun), free / 30, free % 30);
            var there = ultraSun.GetBoxSlotAtIndex(free / 30, free % 30);
            scarlet.SetBoxSlotAtIndex(Arrive<PK9>(there, scarlet, Gen8ToGen7TransferTests.MemoryOf(original, there)), 0, 0);
            var back = scarlet.GetBoxSlotAtIndex(0, 0);
            Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(back));
            if (!there.Moves.SequenceEqual(original.Moves))
                continue; // une attaque oubliée peut suffire à le rendre illégal
            Assert.Empty(SwitchSaves.Illegalities(back));
            legal++;
        }
        Assert.NotEqual(0, legal);
    }
}
