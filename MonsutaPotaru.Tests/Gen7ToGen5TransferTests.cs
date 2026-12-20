using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen7ToGen6TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Let's Go compris) vers la 5e (Noire, Blanche, Noire 2, Blanche 2), qu'aucun vrai jeu ne fait
/// (2026-12-20) : la 7G → 6G (<see cref="Gen7Transfer.Stage"/>) puis la 6G → 5G, mêmes règles ; souvenirs écrits comme s'il
/// s'était arrêté en 6G, rendus par tous les chemins. Vraies sauvegardes de l'utilisateur : <c>ultra-soleil.sav</c> en départ,
/// <c>noir.sav</c> et <c>noire-2.sav</c> en arrivée ; Let's Go fabriquée.
/// </summary>
public sealed class Gen7ToGen5TransferTests
{
    private const ushort Pidgey = 16, Pikachu = 25, Meowth = 52, Gengar = 94, Spinda = 327, Arceus = 493, Keldeo = 647;
    private const ushort Tackle = 33;
    private const int Levitate = 26, KeenEye = 51;

    private static SaveFile Black() => SwitchSaves.Black();

    private static SaveFile Black2() => SwitchSaves.Black2();

    private static PK5 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Black2(), pk, new PokemonPast(), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK5>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(Black2(), pk, out var error));
        return error;
    }

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    [Fact]
    public void Gen7AndLetsGo_LeadToFifthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2 }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Black(), Black2() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Old("perle.sav"))); // la 4G : à son tour
        }
    }

    [Theory]
    [InlineData("noir.sav")]
    [InlineData("noire-2.sav")]
    public void RealUltraSun_EveryFifthGenerationPokemon_ArrivesAsItWas(string to)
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
            if (pk.Species > 649 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 649 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK5>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny), (arrived.Species, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny));
            Assert.Equal(Ivs(pk), Ivs(arrived));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 559), arrived.Moves.Where(m => m != 0));
            Assert.Equal((30002, true), (arrived.MetLocation, arrived.ChecksumValid)); // « Échange Link (PNJ) » de la 5G
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 30 && refused > 10, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void BothSteps_ApplyTheirRules()
    {
        // Pidgey : surnom et dresseur coupés, IV entraînés à 31, Ball, attaque de la 7G oubliée ; Ectoplasma : Lévitation.
        var arrived = Arrive(Pokemon());
        Assert.Equal(("Abcdefghij", "Ghalhyu", (byte)Ball.Poke, KeenEye, GameVersion.B2, 30), (arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability, arrived.Version, arrived.MetLevel));
        Assert.Equal([20, 31, 9, 25, 3, 31], Ivs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100, 2, true), (arrived.EV_ATK, arrived.Move1_PPUps, arrived.RibbonChampionSinnoh));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
    }

    [Fact]
    public void Refusals_AreTheSameAsTowardsTheSixth()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1)));
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Pikachu, form: 1)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        Assert.Equal("Ce Pokémon n'existe pas dans cette génération (espèce n°658).", Refusal(Pokemon(658)));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheFifthGeneration()
    {
        var arceus = Pokemon(Arceus, form: 17);
        arceus.HeldItem = 793; // Nymphézélite
        Assert.Equal((0, (byte)0), Arrive(arceus) is var normal ? (normal.HeldItem, normal.Form) : default);
        arceus = Pokemon(Arceus, form: 9);
        arceus.HeldItem = 298; // Plaque Flamme, que la 5G connaît
        Assert.Equal((298, (byte)9), Arrive(arceus) is var fire ? (fire.HeldItem, fire.Form) : default);

        var keldeo = Pokemon(Keldeo, form: 1);
        Assert.Equal((byte)1, Arrive(keldeo).Form);
        Assert.Equal((byte)0, Arrive(keldeo, Black()).Form);
    }

    [Fact]
    public void Spinda_KeepsItsSpots_AlwaysTheSame()
    {
        var pk = Pokemon(Spinda);
        var arrived = Arrive(pk);
        Assert.Equal(pk.EncryptionConstant >> 8, arrived.PID >> 8); // trois taches sur quatre
        Assert.Equal((arrived.PID, pk.Gender, pk.Nature), (Arrive(pk).PID, arrived.Gender, arrived.Nature));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("noire-2.sav", "y.sav")] // s'arrête en 6G au retour
    [InlineData("noire-2.sav", "rubis-omega.sav", "noire-2.sav")]
    public async Task Down_ThenUp_IsTheGen7PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));

        var (back, transfer) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Ghalhyus", "Abcdefghijkl", true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName, pk.Nickname, pk.RibbonChampionAlola));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.DoesNotContain(7, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task StoppingInTheSixth_ItArrivesThereForTheFirstTime()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inY, transfer) = await Travel(db, original, "ultra-soleil.sav", "noire-2.sav", "y.sav");

        var pk = Assert.IsType<PK6>(inY);
        Assert.Equal((6, 7), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, "Abcdefghijkl", "Ghalhyus", GameVersion.Y, 30001, 31), (pk.PID, pk.Nickname, pk.OriginalTrainerName, pk.Version, pk.MetLocation, pk.IV_ATK));
    }

    [Fact]
    public async Task FromLetsGo_WithoutEvs_ThenIntoYUltraSunOrHome()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var (inBlack2, _) = await Travel(db, original, "lets-go.sav", "noire-2.sav");
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(inBlack2));
        Assert.Equal(0, inBlack2.EVTotal);

        var (inY, transfer) = await Travel(db, inBlack2, "noire-2.sav", "y.sav");
        var y = (SAV6)SwitchSaves.Y();
        Assert.Equal((TransferMemories.LetsGo, GameVersion.Y, y.ConsoleRegion, y.Country),
            (transfer.Home, inY.Version, ((PK6)inY).ConsoleRegion, ((PK6)inY).Country));

        var (home, _) = await Travel(db, inY, "y.sav", "lets-go.sav");
        Assert.Equal((120, 40, true, GameVersion.GP), Assert.IsType<PB7>(home) is var pb7 ? (pb7.AV_ATK, pb7.AV_HP, pb7.HT_DEF, pb7.Version) : default);
    }

    [Theory]
    [InlineData("noire-2.sav", "lets-go.sav")]
    [InlineData("noire-2.sav", "ultra-soleil.sav", "lets-go.sav")]
    [InlineData("noire-2.sav", "ultra-soleil.sav", "noire-2.sav", "lets-go.sav")]
    public async Task FromLetsGo_ComesBackWithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        PKM current = original;
        var from = "lets-go.sav";
        foreach (var to in path)
        {
            (current, _) = await Travel(db, current, from, to);
            if (current is PK7 inUltraSun) // jamais passé par un jeu de la 6G : il arrive dans Ultra-Soleil
            {
                var console = (SAV7)SwitchSaves.UltraSun();
                Assert.Equal((GameVersion.US, true, console.ConsoleRegion, console.Country), (inUltraSun.Version, inUltraSun.HT_DEF, inUltraSun.ConsoleRegion, inUltraSun.Country));
                Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(inUltraSun));
            }
            from = to;
        }
        var home = Assert.IsType<PB7>(current);
        Assert.Equal((120, 40, true, GameVersion.GP, original.PID), (home.AV_ATK, home.AV_HP, home.HT_DEF, home.Version, home.PID));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Theory]
    [InlineData("ultra-soleil.sav", "noire-2.sav")]
    [InlineData("ultra-soleil.sav", "noire-2.sav", "y.sav")]
    [InlineData("ultra-soleil.sav", "noire-2.sav", "ultra-soleil.sav")]
    public async Task CosplayPikachu_StillGetsItsCostumeBack(params string[] path)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, ["rubis-omega.sav", .. path, "rubis-omega.sav"]);
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Fact]
    public async Task PokemonBornInGen5_ThroughUltraSun_ComesBackAsItWas_AndLegal()
    {
        using var db = await Stored();
        var originals = Black2().BoxData.OfType<PK5>().Where(p => p.Species != 0 && !p.IsEgg).Take(6).ToList();
        foreach (var original in originals)
        {
            var (back, _) = await Travel(db, original, "noire-2.sav", "ultra-soleil.sav", "noire-2.sav");
            var pk = Assert.IsType<PK5>(back);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature, original.OriginalTrainerName),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature, pk.OriginalTrainerName));
            Assert.Equal(new LegalityAnalysis(original).Valid, new LegalityAnalysis(pk).Valid);
        }
        Assert.Equal(6, originals.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "noire-2.sav");
        var inBlack2 = Black2Pokemon(db, Arrive(original).PID);
        Assert.Equal(31, inBlack2.IV_ATK);
        await arrive(db, inBlack2, "ultra-soleil.sav");
        var back = Assert.IsType<PK7>(Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID));
        Assert.Equal((4, true, (byte)Ball.Beast), (back.IV_ATK, back.HT_ATK, back.Ball));

        static PKM Black2Pokemon(TestDatabase db, uint pid) => Gen5ToGen4TransferTests.Find(db, "noire-2.sav", pid);
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        // Le PID change en 5G (sexe, talent) : la vieille copie d'Ultra-Soleil a encore l'ancien.
        var original = Pokemon(pid: 0x12345601);
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inBlack2, _) = await Travel(db, original, "ultra-soleil.sav", "noire-2.sav");
        Assert.NotEqual(original.PID, inBlack2.PID);

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Noire 2 — ", copy.StoredSaveLabel);
    }
}
