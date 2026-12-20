using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X, Y, Rubis Oméga, Saphir Alpha) vers la 3e (Rubis, Saphir, Émeraude, Rouge Feu, Vert
/// Feuille), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : les trois transferts enchaînés
/// (<see cref="Gen6Transfer"/>, <see cref="Gen5Transfer"/>, <see cref="Gen4Transfer"/>) et les trois souvenirs à la fois
/// (<see cref="TransferMemories"/>), quel que soit le chemin du retour. Vraies sauvegardes de l'utilisateur : <c>y.sav</c> et
/// <c>rubis-omega.sav</c> en départ, <c>rouge-feu.sav</c> et <c>rubis.sav</c> en arrivée, <c>perle.sav</c>, <c>noire-2.sav</c> et
/// <c>argent.sav</c> pour la suite ; Pokémon fabriqués (<see cref="Gen6ToGen5TransferTests.Pokemon"/>).
/// </summary>
public sealed class Gen6ToGen3TransferTests
{
    private const ushort Pidgey = 16, Pikachu = 25, Unown = 201, Spinda = 327, Deoxys = 386;
    private const ushort Tackle = 33;
    private const int KeenEye = 51, BigPecks = 145;
    private const int Leftovers = 234, Gen3Leftovers = 200, LifeOrb = 270;

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static PK6 Pokemon(ushort species = Pidgey, uint pid = 0x123456F9, int slot = 2, byte gender = 0) =>
        Gen6ToGen5TransferTests.Pokemon(species, pid, slot, gender);

    private static PK3 Arrive(PKM pk, params TransferMemory[] kept)
    {
        var arrived = SaveSession.PrepareFor(FireRed(), pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK3>(arrived);
    }

    // ---------- Paires ----------

    [Fact]
    public void Gen6_LeadsToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni XD, ni Colosseum
        }
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("y.sav", "rouge-feu.sav")]
    [InlineData("rubis-omega.sav", "rubis.sav")]
    public void RealSave_EveryThirdGenerationSpecies_ArrivesAsItWas(string from, string to)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(from)), from, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK6 { IsEgg: false } pk)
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
            Assert.Equal((pk.Species, pk.EXP, pk.ID32, pk.Gender, pk.IsShiny), (arrived.Species, arrived.EXP, arrived.ID32, arrived.Gender, arrived.IsShiny));
            if (pk.Species != Spinda)
                Assert.Equal(pk.Nature, arrived.Nature);
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 354), arrived.Moves.Where(m => m != 0));
            Assert.Equal(transfer.ReturnedItem == 0 ? pk.HeldItem : 0, SaveBag.HeldItem(arrived));
            moved++;
        }
        Assert.True(moved > 20);
        Assert.True(refused > 0);
    }

    [Fact]
    public void Pidgey_FollowsTheThreeRules()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        var arrived = Arrive(pk);

        Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        Assert.Equal((Nature.Modest, 0, KeenEye, (byte)Ball.Poke), (arrived.Nature, arrived.Gender, arrived.Ability, arrived.Ball));
        Assert.Equal(("Abcdefghij", "Ghalhyu", 30), (arrived.Nickname, arrived.OriginalTrainerName, arrived.CurrentLevel));
        Assert.Equal((100, 60, 180, 40), (arrived.EV_ATK, arrived.EV_SPD, arrived.OriginalTrainerFriendship, arrived.ContestCool));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((GameVersion.FR, 254, 30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange in-game »
        Assert.Equal(Gen3Leftovers, arrived.HeldItem); // un autre numéro en 3G

        pk.HeldItem = LifeOrb; // Orbe Vie, de la 4G
        Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error));
        Assert.StartsWith("Objet tenu absent de ce jeu : ", error);
    }

    [Fact]
    public void Unown_KeepsItsLetterAndNature()
    {
        for (byte letter = 0; letter < 28; letter++)
        {
            var pk = Pokemon(Unown, slot: 0);
            pk.Form = letter;
            var arrived = Arrive(pk);
            Assert.Equal((letter, Nature.Modest), (arrived.Form, arrived.Nature));
        }
    }

    [Fact]
    public void KoreanPokemonAndEgg_AreRefused()
    {
        var korean = Pokemon();
        korean.Language = (int)LanguageID.Korean;
        Assert.Null(SaveSession.PrepareFor(FireRed(), korean, out var error));
        Assert.Equal(SaveSession.Gen4KoreanRefusal, error);

        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Null(SaveSession.PrepareFor(FireRed(), egg, out error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    // ---------- Validé dans « Transfert » : les trois souvenirs ----------

    private static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var file in new[] { "rubis-omega.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav" })
        {
            var save = SwitchSaves.Old(file);
            foreach (var (_, pokemon) in added.Where(a => a.File == file))
                save.SetBoxSlotAtIndex(pokemon, 0, 0);
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen4ToGen3TransferTests.Send(db, from, to, PokemonFingerprint.Of(pk));

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    [Theory]
    [InlineData("y.sav")] // tout droit
    [InlineData("perle.sav", "y.sav")] // par la 4G, où il n'a jamais été
    [InlineData("noire-2.sav", "y.sav")] // par la 5G, de même
    [InlineData("perle.sav", "noire-2.sav", "y.sav")] // pas à pas
    [InlineData("argent.sav", "y.sav")] // encore plus bas, puis tout droit
    [InlineData("argent.sav", "perle.sav", "y.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen6PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        var (current, down) = await Send(db, "y.sav", "rouge-feu.sav", original);
        Assert.Null(down.Kept);
        Assert.Equal([4, 5, 6], await Generations(db)); // comme s'il s'était arrêté en 5G et en 4G
        Assert.Equal("Y", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(current)));

        var from = "rouge-feu.sav";
        foreach (var to in path)
        {
            (current, var climbing) = await Send(db, from, to, current);
            if (to is "perle.sav" or "noire-2.sav")
            {
                Assert.Equal(6, climbing.Home); // « jusqu'à son retour en 6G »
                Assert.Equal((to == "perle.sav" ? GameVersion.P : GameVersion.B2, Nature.Modest, "Ghalhyu"), (current.Version, current.Nature, current.OriginalTrainerName));
            }
            from = to;
        }

        var pk = Assert.IsType<PK6>(current);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, BigPecks, original.Ball, original.MetLocation, GameVersion.Y),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version));
        Assert.Equal((original.Nickname, "Ghalhyus", true, original.IV_ATK, original.EV_ATK), (pk.Nickname, pk.OriginalTrainerName, pk.RibbonChampionKalos, pk.IV_ATK, pk.EV_ATK));
        Assert.DoesNotContain(6, await Generations(db));
    }

    [Fact]
    public async Task PokemonBornInGen3_GetsItsCaptureBack_Twice()
    {
        var original = FireRed().BoxData.First(p => p.Species != 0 && p.HeldItem == 0 && new LegalityAnalysis(p).Valid);
        using var db = await Stored();
        PKM current = original;
        for (var i = 0; i < 2; i++)
        {
            (current, _) = await Send(db, "rouge-feu.sav", "y.sav", current);
            (current, var down) = await Send(db, "y.sav", "rouge-feu.sav", current);
            Assert.Equal(3, down.Kept?.Generation);
            Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Ball, original.Version),
                (current.PID, current.MetLocation, current.MetLevel, current.Ball, current.Version));
            Assert.Empty(SwitchSaves.Illegalities(current));
        }
    }

    [Fact]
    public async Task PokemonBornInGen4_IsItselfAgainInPearl()
    {
        var original = Gen4ToGen3TransferTests.Pokemon();
        original.RibbonG4Cool = true;
        using var db = await Stored(("perle.sav", original));
        var (current, _) = await Send(db, "perle.sav", "y.sav", original);
        (current, var down) = await Send(db, "y.sav", "rouge-feu.sav", current);
        Assert.Null(down.Kept); // pas capturé en 3G

        (current, _) = await Send(db, "rouge-feu.sav", "perle.sav", current);

        var pk = Assert.IsType<PK4>(current);
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.MetDate, original.Ball, original.Version, true),
            (pk.PID, pk.MetLocation, pk.MetLevel, pk.MetDate, pk.Ball, pk.Version, pk.RibbonG4Cool));
    }

    [Theory]
    [InlineData(Pikachu, 3)] // Pikachu Cosplay
    [InlineData(Deoxys, 2)] // sa forme vient du jeu en 3G
    public async Task Form_ComesBackInOmegaRuby(ushort species, byte form)
    {
        var original = Pokemon(species, slot: 0, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = form;
        using var db = await Stored(("rubis-omega.sav", original));
        var (current, _) = await Send(db, "rubis-omega.sav", "rouge-feu.sav", original);

        (current, _) = await Send(db, "rouge-feu.sav", "rubis-omega.sav", current);

        Assert.Equal((species, form, original.PID), (current.Species, current.Form, current.PID));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules(bool gts)
    {
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        var original = Pokemon();
        var expected = Arrive(original);

        await arrive(db, original, "rouge-feu.sav");
        var inFireRed = Gen5ToGen4TransferTests.Find(db, "rouge-feu.sav", expected.PID);
        Assert.Equal((Nature.Modest, KeenEye), (inFireRed.Nature, inFireRed.Ability));

        await arrive(db, inFireRed, "y.sav");
        Assert.Equal("Ghalhyus", Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID).OriginalTrainerName);
    }

    [Fact]
    public async Task OldCopy_WithTheFormerPid_IsRefused()
    {
        var original = Pokemon(gender: 1);
        using var db = await Stored(("y.sav", original));
        var (inFireRed, _) = await Send(db, "y.sav", "rouge-feu.sav", original);
        Assert.NotEqual(original.PID, inFireRed.PID);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.OmegaRuby(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Rouge Feu — ", refused.Message);
    }
}
