using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire, Blanche, Noire 2, Blanche 2) vers la 3e (Rubis, Saphir, Émeraude, Rouge Feu, Vert
/// Feuille), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19) : le 5G → 4G puis le 4G → 3G enchaînés, les
/// souvenirs des deux étapes écrits comme s'il s'était arrêté en 4G. Vraies sauvegardes de l'utilisateur : <c>noire-2.sav</c>
/// et <c>noir.sav</c> en départ, <c>rouge-feu.sav</c>, <c>vert-feuille.sav</c> et <c>rubis.sav</c> en arrivée,
/// <c>perle.sav</c>, <c>argent.sav</c> et <c>y.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen5ToGen3TransferTests
{
    private const ushort Pidgey = 16, Mew = 151, Unown = 201, Spinda = 327, Deoxys = 386, Turtwig = 387;
    private const ushort Tackle = 33, BodySlam = 34, GrassPledge = 520;
    private const int KeenEye = 51, TangledFeet = 77, BigPecks = 145;
    private const int Leftovers = 234, LifeOrb = 270, Eviolite = 538;

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static PK5 Pokemon(ushort species = Pidgey, uint pid = 0x12345679, Nature nature = Nature.Modest) =>
        Gen5ToGen4TransferTests.Pokemon(species, pid, nature);

    private static PK3 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? FireRed(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK3>(arrived);
    }

    internal static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen4ToGen3TransferTests.Send(db, from, to, PokemonFingerprint.Of(pk));

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen5_LeadsToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Black2(), SwitchSaves.Black(), new SAV5BW(), new SAV5B2W2() })
        {
            foreach (var target in new[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav") })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3RSBox())); // ni Pokémon Box, ni Colosseum, ni XD
        }
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("vert-feuille.sav")]
    [InlineData("rubis.sav")]
    public void RealBlack2_EveryThirdGenerationSpecies_ArrivesAsItWas(string to)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Black2()), "noire-2.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK5 { IsEgg: false } pk)
                continue;
            if (pk.Species > 386)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK3>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.ID32, pk.Language, pk.OriginalTrainerName), (arrived.Species, arrived.EXP, arrived.ID32, arrived.Language, arrived.OriginalTrainerName));
            Assert.Equal((pk.Nature, pk.Gender, pk.IsShiny), (arrived.Nature, arrived.Gender, arrived.IsShiny));
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal((pk.EV_HP, pk.EV_ATK, pk.EV_SPE), (arrived.EV_HP, arrived.EV_ATK, arrived.EV_SPE));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 354), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(moved > 0 && refused > 0);
    }

    [Fact]
    public void Pidgey_IsWhatItWouldBeAfterAStopInGen4()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);
        var afterAStop = Arrive(SaveSession.PrepareFor(SwitchSaves.Old("perle.sav"), pk, out _)!);

        Assert.Equal(afterAStop.PID, arrived.PID);
        Assert.Equal((Nature.Modest, pk.Gender, KeenEye), (arrived.Nature, arrived.Gender, arrived.Ability)); // Cœur de Coq est caché
        Assert.Equal(((byte)Ball.Poke, GameVersion.FR, 254, 30), (arrived.Ball, arrived.Version, arrived.MetLocation, arrived.MetLevel));
        Assert.Equal((100, 180, 1, 40), (arrived.EV_ATK, arrived.OriginalTrainerFriendship, arrived.PokerusStrain, arrived.ContestCool));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        pk.HiddenAbility = false;
        pk.Ability = TangledFeet; // ajouté en 4G
        Assert.Equal(KeenEye, Arrive(pk).Ability);
    }

    [Fact]
    public void Spinda_KeepsItsSpots_MewAndDeoxysObey()
    {
        var spinda = Pokemon(Spinda);
        Assert.Equal((spinda.PID, (Nature)(spinda.PID % 25)), Arrive(spinda) is var arrived ? (arrived.PID, arrived.Nature) : default);
        Assert.True(Arrive(Pokemon(Mew)).FatefulEncounter);
        Assert.True(Arrive(Pokemon(Deoxys)).FatefulEncounter);
    }

    [Fact]
    public void Unown_KeepsItsLetterAndItsNature()
    {
        for (byte letter = 0; letter < 28; letter++)
        {
            var pk = Pokemon(Unown);
            pk.Form = letter;

            var arrived = Arrive(pk);

            Assert.Equal((letter, Nature.Modest), (arrived.Form, arrived.Nature));
            Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        }
    }

    // ---------- Objet tenu et refus ----------

    [Fact]
    public void HeldItem_TakesItsGen3Number_OrGoesBackToTheBag()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal(ItemConverter.GetItemOld3(Leftovers), Arrive(pk).HeldItem);

        foreach (var item in new[] { LifeOrb, Eviolite }) // de la 4G, de la 5G
        {
            pk.HeldItem = item;
            Assert.False(GenerationTransfer.KeepsHeldItemOf(pk, FireRed()));
            Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error)); // stockage interne : pas de sac
            Assert.StartsWith("Objet tenu absent de ce jeu : ", error);
        }
    }

    [Fact]
    public void EveryHeldItemOfBlack2_KeepsItsNameOrIsReturned()
    {
        var names = GameInfo.GetStrings("en");
        var gen3 = names.GetItemStrings(EntityContext.Gen3);
        var kept = 0;
        List<string> renamed = [];
        foreach (var item in SwitchSaves.Black2().HeldItems)
        {
            var pk = Pokemon();
            pk.HeldItem = item;
            if (item == 0 || !GenerationTransfer.KeepsHeldItemOf(pk, FireRed()))
                continue;
            var (before, after) = (names.GetItemStrings(EntityContext.Gen5)[item], gen3[GenerationTransfer.HeldItemIn(pk, FireRed())]);
            if (Letters(before) != Letters(after))
                renamed.Add($"{after} → {before}");
            kept++;
        }
        Assert.True(kept > 100);
        Assert.Equal(["X Defend → X Defense", "X Special → X Sp. Atk", "Stick → Leek", "Parlyz Heal → Paralyze Heal"], renamed); // le même objet, renommé en anglais après la 3G
    }

    /// <summary>Un nom d'objet sans espaces, majuscules ni ponctuation : la 3G l'écrit parfois autrement.</summary>
    private static string Letters(string name) => new([.. name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant)]);

    [Fact]
    public void EggKoreanAndGen4Species_AreRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        var korean = Pokemon();
        korean.Language = (int)LanguageID.Korean;
        foreach (var (pk, refusal) in new[]
                 {
                     (egg, SaveSession.EggTransferRefusal), (korean, SaveSession.Gen4KoreanRefusal),
                     (Pokemon(Turtwig), "Ce Pokémon n'existe pas dans cette génération (espèce n°387)."),
                 })
        {
            Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error));
            Assert.Equal(refusal, error);
        }
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("noire-2.sav", 5)]
    [InlineData("y.sav", 6)]
    public async Task StraightBackUp_IsTheGen5PokemonAgain(string last, int format)
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (inFireRed, down) = await Send(db, "noire-2.sav", "rouge-feu.sav", original);
        Assert.Null(down.Kept);
        Assert.Equal([4, 5], await Generations(db)); // comme s'il s'était arrêté en 4G
        Assert.Equal("Noire 2", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inFireRed)));

        var (back, up) = await Send(db, "rouge-feu.sav", last, inFireRed);

        Assert.Equal(5, up.Kept?.Generation);
        Assert.Equal((format, original.PID, Nature.Modest, BigPecks, original.Ball, GameVersion.B2), (back.Format, back.PID, back.Nature, back.Ability, back.Ball, back.Version));
        Assert.Equal(format >= 6, (await Generations(db)).Contains(5)); // rendu ; en 6G et après, il en laisse un autre (2026-12-20 : éclat de N, rubans de concours)
    }

    [Fact]
    public async Task WhatItGainedInGen3_IsKept()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (inFireRed, _) = await Send(db, "noire-2.sav", "rouge-feu.sav", original);
        var chain = await Chain(db, inFireRed);
        inFireRed.EXP += 5_000;
        inFireRed.Species = 17;
        inFireRed.Nickname = "ZZZ";
        inFireRed.SetMoves([Tackle, BodySlam]); // Plaquage d'un donneur de capacités de Rouge Feu

        var back = Assert.IsType<PK5>(SaveSession.PrepareFor(SwitchSaves.Black2(), inFireRed, new PokemonPast(Kept: chain), out var error));

        Assert.Equal((17, "ZZZ", inFireRed.EXP, BigPecks), (back.Species, back.Nickname, back.EXP, back.Ability));
        Assert.Equal([Tackle, BodySlam], back.Moves.Where(m => m != 0)); // Aire d'Herbe ne revient pas
        Assert.Equal((original.MetLocation, original.MetDate, true), (back.MetLocation, back.MetDate, back.NSparkle));
    }

    private static async Task<IReadOnlyList<TransferMemory>> Chain(TestDatabase db, PKM pk)
    {
        await using var context = db.NewContext();
        return (await TransferMemories.PastOfAsync(context, "sacha", pk, SwitchSaves.Black2())).Kept!;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ThroughGen4_ArrivesThereForTheFirstTime_ThenIsTheGen5PokemonAgain(bool byGen2)
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (current, _) = await Send(db, "noire-2.sav", "rouge-feu.sav", original);
        var from = "rouge-feu.sav";
        if (byGen2)
        {
            (current, _) = await Send(db, from, from = "argent.sav", current);
            // Sa nature, pas celle tirée de l'expérience.
            Assert.Equal("Modeste", await new PokemonOriginService(db.Factory).Gen3NatureAsync("sacha", PokemonFingerprint.Of(current)));
        }

        var (inPearl, _) = await Send(db, from, "perle.sav", current);
        Assert.Equal((GameVersion.P, 2001, Nature.Modest, KeenEye), (inPearl.Version, inPearl.MetLocation, inPearl.Nature, inPearl.Ability));
        Assert.Equal(byGen2 ? [2, 5] : [5], await Generations(db)); // le souvenir de la 5G attend

        var (back, _) = await Send(db, "perle.sav", "noire-2.sav", inPearl);
        Assert.Equal((original.PID, BigPecks, original.MetLocation, GameVersion.B2), (back.PID, back.Ability, back.MetLocation, back.Version));
    }

    [Fact]
    public async Task PokemonBornInGen3_ClimbedByGen4OrStraight_GetsItsCaptureBack_LegalAgain()
    {
        var original = FireRed().BoxData.First(p => p.Species != 0 && p.HeldItem == 0 && new LegalityAnalysis(p).Valid);
        foreach (var path in new[] { new[] { "noire-2.sav" }, ["perle.sav", "noire-2.sav"] })
        {
            using var db = await Gen5ToGen4TransferTests.Stored();
            var from = "rouge-feu.sav";
            foreach (var to in path)
                await Send(db, from, from = to, original); // même empreinte partout

            var (back, transfer) = await Send(db, from, "rouge-feu.sav", original);

            Assert.Equal(3, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version, original.Ball),
                (back.PID, back.MetLocation, back.MetLevel, back.Version, back.Ball));
            Assert.Empty(SwitchSaves.Illegalities(back));
        }
    }

    [Fact]
    public async Task PokemonBornInGen4_KeepsItsCaptureOfGen4_ForItsReturnThere()
    {
        var original = Gen4ToGen3TransferTests.Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("perle.sav", original));
        await Send(db, "perle.sav", "noire-2.sav", original);

        var (inFireRed, down) = await Send(db, "noire-2.sav", "rouge-feu.sav", original);
        Assert.Null(down.Kept); // rien de la 3G à lui rendre
        Assert.Equal((254, GameVersion.FR), (inFireRed.MetLocation, inFireRed.Version));

        var (back, _) = await Send(db, "rouge-feu.sav", "perle.sav", inFireRed);
        Assert.Equal((original.MetLocation, original.MetLevel, original.Ball, GameVersion.P, TangledFeet), (back.MetLocation, back.MetLevel, back.Ball, back.Version, back.Ability));
    }

    // ---------- Même règle ailleurs, doublons ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules(bool gts)
    {
        using var db = await Gen5ToGen4TransferTests.Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        var original = Pokemon();
        var expected = Arrive(original);

        await arrive(db, original, "rouge-feu.sav");
        var inFireRed = Gen5ToGen4TransferTests.Find(db, "rouge-feu.sav", expected.PID);

        await arrive(db, inFireRed, "noire-2.sav");
        Assert.Equal((Nature.Modest, BigPecks), Gen5ToGen4TransferTests.Find(db, "noire-2.sav", original.PID) is var back ? (back.Nature, back.Ability) : default);
    }

    [Fact]
    public async Task OldCopy_WithTheFormerPid_IsRefused()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        await Send(db, "noire-2.sav", "rouge-feu.sav", original);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.Black(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("Roucool N.30 (Rouge Feu — ", refused.Message);
    }
}
