using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 5e (Noire,
/// Blanche, Noire 2, Blanche 2), qu'aucun vrai jeu ne fait (2026-12-21) : les étapes 8G → 7G, 7G → 6G et 6G → 5G enchaînées,
/// mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chacune, rendus par tous les chemins. Vraies sauvegardes de
/// l'utilisateur : <c>epee.sav</c> en départ, <c>noir.sav</c> et <c>noire-2.sav</c> en arrivée ; les autres fabriquées.
/// </summary>
public sealed class Gen8ToGen5TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Spinda = 327, Dialga = 483, Arceus = 493, Keldeo = 647, Froakie = 656;
    private const ushort Tackle = 33;
    private const int StaticAbility = 9, Levitate = 26;

    private static PK5 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? SwitchSaves.Black2(), pk, new PokemonPast(), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK5>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Black2(), pk, out var error));
        return error;
    }

    [Fact]
    public void Gen8_LeadsToFifthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2 }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { SwitchSaves.Black(), SwitchSaves.Black2() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    [Theory]
    [InlineData("noir.sav")]
    [InlineData("noire-2.sav")]
    public void RealSword_EveryFifthGenerationPokemon_ArrivesAsItWas(string to)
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
            if (pk.Species > 649 || !PersonalTable.B2W2.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(pk.Species > 649 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK5>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.Form, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny), (arrived.Species, arrived.Form, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny));
            Assert.Equal(Ivs(pk).Concat(Evs(pk)), Ivs(arrived).Concat(Evs(arrived)));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 559), arrived.Moves.Where(m => m != 0));
            Assert.Equal((30002, true), (arrived.MetLocation, arrived.ChecksumValid)); // « Échange Link (PNJ) » de la 5G
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 60 && refused > 40 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        // Pikachu : menthe en vraie nature (8G), IV entraîné à 31 (7G), surnom et dresseur coupés (6G) ; Ectoplasma : Lévitation.
        var arrived = Arrive(Pokemon());
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", StaticAbility, GameVersion.B2, (byte)30),
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ability, arrived.Version, arrived.MetLevel));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, (byte)40, true), (arrived.Move1_PPUps, arrived.ContestCool, arrived.RibbonChampionSinnoh));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        Assert.Equal((byte)Ball.Ultra, Arrive(Legends(ball: Ball.LAUltra)).Ball);
    }

    [Fact]
    public void Refusals_AddUp()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Froakie}).", Refusal(Pokemon(Froakie)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseT;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheFifthGeneration()
    {
        var arceus = Diamond(Arceus, form: 9);
        arceus.HeldItem = 298; // Plaque Flamme, que la 5G connaît
        var fire = Arrive(arceus);
        Assert.Equal((298, (byte)9), (fire.HeldItem, fire.Form));
        Assert.Equal((byte)0, Arrive(Legends(Dialga, form: 1)).Form);

        var keldeo = Pokemon(Keldeo, form: 1);
        Assert.Equal((byte)1, Arrive(keldeo).Form);
        Assert.Equal((byte)0, Arrive(keldeo, SwitchSaves.Black()).Form); // forme ajoutée par Noire 2
    }

    [Fact]
    public void Spinda_KeepsItsSpots_AlwaysTheSame()
    {
        var pk = Diamond(Spinda);
        var arrived = Arrive(pk);
        Assert.Equal(pk.EncryptionConstant >> 8, arrived.PID >> 8); // trois taches sur quatre
        Assert.Equal((arrived.PID, pk.Gender, Nature.Timid), (Arrive(pk).PID, arrived.Gender, arrived.Nature));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("noire-2.sav", "y.sav")] // s'arrête en 6G, puis en 7G, au retour
    [InlineData("noire-2.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "y.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "rubis-omega.sav", "noire-2.sav")]
    [InlineData("noire-2.sav", "lets-go.sav")]
    public async Task Down_ThenUp_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((8, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, Nature.Timid, (ushort)10, GameVersion.SW, true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.StatAlignment, pk.MetLocation, pk.Version, pk.CanGigantamax));
        Assert.Equal(("Abcdefghijkl", "Ghalhyus", true, original.HyperTrainFlags), (pk.Nickname, pk.OriginalTrainerName, pk.RibbonChampionGalar, pk.HyperTrainFlags));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk)));
        Assert.DoesNotContain(8, await Kept(db));

        // Redescendu : toujours né en 8G pour la 5G.
        var (again, _) = await Travel(db, back, "epee.sav", "noire-2.sav");
        Assert.Equal(((ushort)30002, GameVersion.B2, 31), (again.MetLocation, again.Version, again.IV_ATK));
    }

    [Theory]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));
        var (stopped, transfer) = await Travel(db, original, "epee.sav", "noire-2.sav", stop);

        Assert.Equal((generation, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, "Abcdefghijkl", "Ghalhyus", Nature.Timid, version, (ushort)30001, attack),
            (stopped.PID, stopped.Nickname, stopped.OriginalTrainerName, stopped.Nature, stopped.Version, stopped.MetLocation, stopped.IV_ATK));
        Assert.NotEqual(0, ((IRegionOrigin)stopped).ConsoleRegion);
        Assert.Contains(8, await Kept(db)); // le reste l'attend en 8G
    }

    [Fact]
    public async Task FromLegendsArceus_ThroughBlack2_IsABaronAgain()
    {
        var original = Legends();
        using var db = await Stored(("legendes.sav", original));
        var (back, _) = await Travel(db, original, "legendes.sav", "noire-2.sav", "legendes.sav");
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)Ball.LAGreat, GameVersion.PLA), (pk.IsAlpha, pk.GV_ATK, pk.Ball, pk.Version));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav", "y.sav")]
    public async Task RealPokemonOfBlack2_ThroughGen8_ComesBackAsItWas_AndLegal(params string[] path)
    {
        using var db = await Stored();
        var originals = SwitchSaves.Black2().BoxData.OfType<PK5>()
            .Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SWSH.IsPresentInGame(p.Species, p.Form)).Take(5).ToList();
        foreach (var original in originals)
        {
            var (back, _) = await Travel(db, original, ["noire-2.sav", .. path, "noire-2.sav"]);
            var pk = Assert.IsType<PK5>(back);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(5, originals.Count);
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughGen8AndBlack2_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "epee.sav", "noire-2.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    [Fact]
    public async Task CosplayPikachu_PutsItsCostumeBack_AfterGen8AndBlack2()
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        (original.Version, original.Form) = (GameVersion.OR, 3);
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, "rubis-omega.sav", "epee.sav", "noire-2.sav", "rubis-omega.sav");
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        // Le PID change en 5G (sexe, talent) : la vieille copie d'Épée a encore l'ancien.
        var original = Pokemon(pid: 0x12345601);
        using var db = await Stored(("epee.sav", original));
        var (inBlack2, _) = await Travel(db, original, "epee.sav", "noire-2.sav");
        Assert.NotEqual(original.PID, inBlack2.PID);

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Noire 2 — ", copy.StoredSaveLabel);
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
        var inBlack2 = Gen5ToGen4TransferTests.Find(db, "noire-2.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inBlack2.Nature, inBlack2.IV_ATK));
        await arrive(db, inBlack2, "epee.sav");

        var back = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.Equal((Nature.Modest, true, 4), (back.Nature, back.CanGigantamax, back.IV_ATK));
    }
}
