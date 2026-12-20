using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen7ToGen6TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Let's Go compris) vers la 4e (Diamant, Perle, Platine, HeartGold, SoulSilver), qu'aucun vrai
/// jeu ne fait (2026-12-20) : la 7G → 6G, la 6G → 5G puis la 5G → 4G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à
/// chaque étape, rendus par tous les chemins. Vraies sauvegardes de l'utilisateur : <c>ultra-soleil.sav</c> en départ,
/// <c>perle.sav</c> et <c>heartgold.sav</c> en arrivée ; Let's Go fabriquée.
/// </summary>
public sealed class Gen7ToGen4TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Gengar = 94, Spinda = 327, Rotom = 479, Arceus = 493;
    private const ushort Tackle = 33;
    private const int Levitate = 26, KeenEye = 51, Leftovers = 234, ElectricSeed = 881;

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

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

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    [Fact]
    public void Gen7AndLetsGo_LeadToFourthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Pearl(), SwitchSaves.Old("heartgold.sav"), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Old("rouge-feu.sav"))); // la 3G : à son tour
        }
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    public void RealUltraSun_EveryFourthGenerationPokemon_ArrivesAsItWas(string to)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.UltraSun()), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK7 { IsEgg: false } pk || session.IsLocked(box, slot))
                continue;
            if (pk.Species > 493 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 493 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK4>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.ID32, pk.EXP, pk.Gender, pk.IsShiny), (arrived.Species, arrived.ID32, arrived.EXP, arrived.Gender, arrived.IsShiny));
            if (pk.Species != Spinda) // ses taches d'abord : sa nature change
                Assert.Equal(pk.Nature, arrived.Nature);
            Assert.Equal(Ivs(pk), Ivs(arrived));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 467), arrived.Moves.Where(m => m != 0));
            Assert.True(arrived.ChecksumValid);
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 25 && refused > 15, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void TheThreeSteps_ApplyTheirRules()
    {
        var arrived = Arrive(Pokemon());
        Assert.Equal(("Abcdefghij", "Ghalhyu", (byte)Ball.Poke, KeenEye, GameVersion.P, Nature.Modest), (arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability, arrived.Version, arrived.Nature));
        Assert.Equal([20, 31, 9, 25, 3, 31], Ivs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100, 2, true), (arrived.EV_ATK, arrived.Move1_PPUps, arrived.RibbonChampionSinnoh));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
    }

    [Fact]
    public void Refusals_AreTheSameAsAbove()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseT;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        Assert.Equal("Ce Pokémon n'existe pas dans cette génération (espèce n°607).", Refusal(Pokemon(607)));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheFourthGeneration()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal(Leftovers, Arrive(pk).HeldItem);
        pk.HeldItem = 776; // Normazélite : une copie, qui disparaît
        Assert.Equal(0, Arrive(pk).HeldItem);
        pk.HeldItem = ElectricSeed; // au stockage interne, pas de sac où la rendre
        Assert.Equal("Objet tenu absent de ce jeu : Graine Électrik.", Refusal(pk));

        var arceus = Pokemon(Arceus, form: 9);
        arceus.HeldItem = 298; // Plaque Flamme : la 4G compte un type « ??? » de plus
        Assert.Equal((298, (byte)10), Arrive(arceus) is var fire ? (fire.HeldItem, fire.Form) : default);

        var rotom = Pokemon(Rotom, form: 2);
        Assert.Equal((byte)0, Arrive(rotom).Form); // Perle n'a pas ses formes
        Assert.Equal((byte)2, Arrive(rotom, SwitchSaves.Old("heartgold.sav")).Form);
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("perle.sav", "noire-2.sav")]
    [InlineData("perle.sav", "y.sav")]
    [InlineData("perle.sav", "noire-2.sav", "rubis-omega.sav")]
    [InlineData("y.sav", "noire-2.sav", "perle.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen7PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));

        var (back, transfer) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Ghalhyus", "Abcdefghijkl", true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName, pk.Nickname, pk.RibbonChampionAlola));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.Equal(original.HyperTrainFlags, pk.HyperTrainFlags);
        Assert.DoesNotContain(7, await Gen4ToGen3TransferTests.Generations(db));

        // Redescendu : né en 7G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "ultra-soleil.sav", "perle.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Modest, 31, GameVersion.P), (again.Nature, again.IV_ATK, again.Version));
    }

    [Theory]
    [InlineData("noire-2.sav", 5)]
    [InlineData("y.sav", 6)]
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int format)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (arrived, transfer) = await Travel(db, original, "ultra-soleil.sav", "perle.sav", stop);
        Assert.Equal((format, format, 7), ((int)arrived.Format, transfer.Kept!.Generation, transfer.Home));
        Assert.Equal((Nature.Modest, 31, stop == "y.sav" ? GameVersion.Y : GameVersion.B2), (arrived.Nature, arrived.IV_ATK, arrived.Version));
    }

    [Theory]
    [InlineData("perle.sav", "lets-go.sav")]
    [InlineData("perle.sav", "noire-2.sav", "lets-go.sav")]
    [InlineData("perle.sav", "ultra-soleil.sav", "perle.sav", "lets-go.sav")]
    [InlineData("perle.sav", "y.sav", "lets-go.sav")]
    public async Task FromLetsGo_WithoutEvs_ComesBackWithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var (inPearl, _) = await Travel(db, original, "lets-go.sav", path[0]);
        Assert.Equal((0, Nature.Modest), (inPearl.EVTotal, inPearl.Nature));
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(inPearl));

        var (back, _) = await Travel(db, inPearl, path);

        var home = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, true, GameVersion.GP, original.PID), (home.AV_ATK, home.AV_HP, home.HT_DEF, home.Version, home.PID));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(home));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task PokemonBornInGen4_ThroughUltraSun_GetsItsCaptureBack()
    {
        using var db = await Stored();
        var originals = Pearl().BoxData.OfType<PK4>().Where(p => p.Species != 0 && !p.IsEgg).Take(6).ToList();
        foreach (var original in originals)
        {
            var (back, transfer) = await Travel(db, original, "perle.sav", "ultra-soleil.sav", "perle.sav");
            var pk = Assert.IsType<PK4>(back);
            Assert.Equal(4, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature, original.GroundTile),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature, pk.GroundTile));
            Assert.Equal(new LegalityAnalysis(original).Valid, new LegalityAnalysis(pk).Valid);
        }
        Assert.Equal(6, originals.Count);
    }

    [Fact]
    public async Task CosplayPikachu_StillGetsItsCostumeBack()
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, "rubis-omega.sav", "ultra-soleil.sav", "perle.sav", "rubis-omega.sav");
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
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
        Assert.Equal(31, inPearl.IV_ATK);
        await arrive(db, inPearl, "ultra-soleil.sav");
        var back = Assert.IsType<PK7>(Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID));
        Assert.Equal((4, true, (byte)Ball.Beast), (back.IV_ATK, back.HT_ATK, back.Ball));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inPearl, _) = await Travel(db, original, "ultra-soleil.sav", "perle.sav");
        Assert.NotEqual(original.PID, inPearl.PID); // la 4G tire la nature du PID

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Perle — ", copy.StoredSaveLabel);
    }

    [Fact]
    public async Task RibbonTrackingAndOrigin_FollowThePokemon_DownAndUp()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inPearl, _) = await Travel(db, original, "ultra-soleil.sav", "perle.sav");
        Assert.StartsWith("Perle — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Ultra-Soleil", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inPearl)));

        await Travel(db, inPearl, "perle.sav", "ultra-soleil.sav");
        Assert.StartsWith("Ultra-Soleil — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }
}
