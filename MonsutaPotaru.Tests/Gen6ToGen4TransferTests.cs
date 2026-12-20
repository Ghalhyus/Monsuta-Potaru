using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X, Y, Rubis Oméga, Saphir Alpha) vers la 4e (Diamant, Perle, Platine, HeartGold, SoulSilver),
/// qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : les règles de la 6G vers la 5G (<see cref="Gen6Transfer"/>)
/// puis de la 5G vers la 4G (<see cref="Gen5Transfer"/>), et les deux souvenirs à la fois (<see cref="TransferMemories"/>), quel
/// que soit le chemin du retour. Vraies sauvegardes de l'utilisateur : <c>y.sav</c> et <c>rubis-omega.sav</c> en départ,
/// <c>perle.sav</c> et <c>heartgold.sav</c> en arrivée, <c>noire-2.sav</c> et <c>rouge-feu.sav</c> pour la suite ; Pokémon
/// fabriqués (<see cref="Gen6ToGen5TransferTests.Pokemon"/>).
/// </summary>
public sealed class Gen6ToGen4TransferTests
{
    private const ushort Pidgey = 16, Pikachu = 25, Spinda = 327, Rotom = 479, Arceus = 493;
    private const ushort Tackle = 33;
    private const int KeenEye = 51, BigPecks = 145;
    private const int FlamePlate = 298;

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

    private static SaveFile HeartGold() => SwitchSaves.Old("heartgold.sav");

    private static PK6 Pokemon(ushort species = Pidgey, uint pid = 0x123456F9, int slot = 2, byte gender = 0) =>
        Gen6ToGen5TransferTests.Pokemon(species, pid, slot, gender);

    private static PK4 Arrive(PKM pk, SaveFile? to = null, params TransferMemory[] kept)
    {
        var arrived = SaveSession.PrepareFor(to ?? Pearl(), pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK4>(arrived);
    }

    // ---------- Paires ----------

    [Fact]
    public void Gen6_LeadsToFourthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Pearl(), HeartGold(), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("y.sav", "perle.sav")]
    [InlineData("rubis-omega.sav", "heartgold.sav")]
    public void RealSave_EveryFourthGenerationSpecies_ArrivesAsItWas(string from, string to)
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
            if (pk.Species > 493)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK4>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.ID32, pk.Language, pk.Gender, pk.IsShiny), (arrived.Species, arrived.EXP, arrived.ID32, arrived.Language, arrived.Gender, arrived.IsShiny));
            if (pk.Species != Spinda)
                Assert.Equal(pk.Nature, arrived.Nature);
            if (arrived.PersonalInfo.IsDualGender)
                Assert.Equal(pk.Gender, EntityGender.GetFromPIDAndRatio(arrived.PID, arrived.PersonalInfo.Gender)); // la 4G le relit dans le PID
            Assert.Equal(pk.OriginalTrainerName[..Math.Min(7, pk.OriginalTrainerName.Length)], arrived.OriginalTrainerName);
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 467), arrived.Moves.Where(m => m != 0));
            if (transfer.ReturnedItem == 0)
                Assert.Equal(pk.HeldItem, arrived.HeldItem);
            moved++;
        }
        Assert.True(moved > 30);
        Assert.True(refused > 0);
    }

    [Fact]
    public void Pidgey_FollowsBothRules()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);

        Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        Assert.Equal((Nature.Modest, 0, KeenEye, (byte)Ball.Poke), (arrived.Nature, arrived.Gender, arrived.Ability, arrived.Ball)); // ni talent caché, ni Rêve Ball
        Assert.Equal(("Abcdefghij", "Ghalhyu", 30), (arrived.Nickname, arrived.OriginalTrainerName, arrived.CurrentLevel));
        Assert.Equal((100, 60, 180, 40), (arrived.EV_ATK, arrived.EV_SPD, arrived.OriginalTrainerFriendship, arrived.ContestCool));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.True(arrived.RibbonChampionSinnoh);
        Assert.Equal((GameVersion.P, 2001, 30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange Link (PNJ) »
    }

    [Fact]
    public void Spinda_KeepsItsSpotsAndSex_OrItsNatureWhenShiny()
    {
        var spinda = Pokemon(Spinda, slot: 0, gender: 1);
        var arrived = Arrive(spinda);
        Assert.Equal((spinda.EncryptionConstant >> 8, 1), (arrived.PID >> 8, (int)arrived.Gender)); // trois taches sur quatre au moins
        Assert.Equal((Nature)(arrived.PID % 25), arrived.Nature);

        const uint low = 0x1234;
        var shiny = Pokemon(Spinda, ((uint)(4321 ^ 1234) ^ low ^ 12) << 16 | low, 0);
        Assert.True(shiny.IsShiny);
        arrived = Arrive(shiny);
        Assert.Equal((true, Nature.Modest), (arrived.IsShiny, arrived.Nature)); // ses taches changent de toute façon
    }

    [Fact]
    public void Forms_FollowBothRules()
    {
        var rotom = Pokemon(Rotom, slot: 0);
        rotom.Form = 2;
        Assert.Equal((2, 0), (Arrive(rotom, HeartGold()).Form, Arrive(rotom).Form)); // Motisma Lavage : pas dans Perle

        var arceus = Pokemon(Arceus, slot: 0);
        arceus.HeldItem = FlamePlate;
        arceus.Form = 9; // Feu en 6G ; 10 en 4G
        Assert.Equal((10, FlamePlate), Arrive(arceus) is var arrived ? (arrived.Form, arrived.HeldItem) : default);

        var pikachu = Pokemon(Pikachu, gender: 1);
        pikachu.Form = 3;
        Assert.Equal(0, Arrive(pikachu).Form);
    }

    [Fact]
    public void Egg_IsRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;

        Assert.Null(SaveSession.PrepareFor(Pearl(), egg, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    // ---------- Validé dans « Transfert » : les deux souvenirs ----------

    private static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var file in new[] { "rubis-omega.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav" })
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
    [InlineData("noire-2.sav", "y.sav")] // par la 5G, où il n'a jamais été
    [InlineData("rouge-feu.sav", "y.sav")] // encore plus bas, puis tout droit
    [InlineData("rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen6PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        var (current, down) = await Send(db, "y.sav", "perle.sav", original);
        Assert.Null(down.Kept);
        Assert.Equal([5, 6], await Generations(db)); // comme s'il s'était arrêté en 5G
        Assert.Equal("Y", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(current)));

        var from = "perle.sav";
        foreach (var to in path)
        {
            (current, _) = await Send(db, from, to, current);
            if (to == "noire-2.sav")
                Assert.Equal((GameVersion.B2, Nature.Modest, BigPecks, "Ghalhyu"), (current.Version, current.Nature, current.Ability, current.OriginalTrainerName));
            from = to;
        }

        var pk = Assert.IsType<PK6>(current);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, BigPecks, original.Ball, original.MetLocation, GameVersion.Y),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version));
        Assert.Equal((original.Nickname, "Ghalhyus", true), (pk.Nickname, pk.OriginalTrainerName, pk.RibbonChampionKalos));
        Assert.DoesNotContain(6, await Generations(db));

        // Redescendu : il n'a pas de vrai lieu de capture en 4G.
        var (again, second) = await Send(db, "y.sav", "perle.sav", pk);
        Assert.Null(second.Kept);
        Assert.Equal((2001, Nature.Modest), (again.MetLocation, again.Nature));
    }

    [Theory]
    [InlineData(0x12345679u)]
    [InlineData(0x060B1234u)] // la 6G change ce PID (écart de 12 avec le dresseur)
    public async Task PokemonBornInGen4_GetsItsCaptureAndContestRibbonsBack_Twice(uint pid)
    {
        var original = Gen4ToGen3TransferTests.Pokemon(pid: pid);
        original.RibbonG4Cool = true;
        using var db = await Stored(("perle.sav", original));
        PKM current = original;

        for (var i = 0; i < 2; i++)
        {
            (current, _) = await Send(db, "perle.sav", "y.sav", current);
            (current, var down) = await Send(db, "y.sav", "perle.sav", current);
            Assert.Equal(4, down.Kept?.Generation);
            var pk = Assert.IsType<PK4>(current);
            Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.MetDate, original.Ball, original.Version, true),
                (pk.PID, pk.MetLocation, pk.MetLevel, pk.MetDate, pk.Ball, pk.Version, pk.RibbonG4Cool));
        }
    }

    [Fact]
    public async Task PokemonBornInGen5_HasNoCaptureInGen4_AndIsItselfInGen5()
    {
        // Descendu en 4G, monté en 6G : le souvenir de la 4G ne sert qu'à son empreinte, pas de lieu de capture à rendre.
        var original = Gen5ToGen4TransferTests.Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        var (current, _) = await Send(db, "noire-2.sav", "perle.sav", original);
        (current, _) = await Send(db, "perle.sav", "y.sav", current);
        Assert.Equal(original.PID, current.PID);

        (current, var down) = await Send(db, "y.sav", "perle.sav", current);
        Assert.Null(down.Kept);
        Assert.Equal((2001, GameVersion.P, Nature.Modest), (current.MetLocation, current.Version, current.Nature));

        var (back, _) = await Send(db, "perle.sav", "noire-2.sav", current);
        var pk = Assert.IsType<PK5>(back);
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, GameVersion.B2, true), (pk.PID, pk.MetLocation, pk.MetLevel, pk.Version, pk.NSparkle));
    }

    [Fact]
    public async Task CosplayPikachu_PutsItsCostumeBackInOmegaRuby()
    {
        var original = Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        using var db = await Stored(("rubis-omega.sav", original));
        var (current, _) = await Send(db, "rubis-omega.sav", "perle.sav", original);
        (current, _) = await Send(db, "perle.sav", "y.sav", current);
        Assert.Equal(0, current.Form);

        (current, _) = await Send(db, "y.sav", "perle.sav", current);
        (current, _) = await Send(db, "perle.sav", "rubis-omega.sav", current);

        Assert.Equal((Pikachu, 3, original.PID), (current.Species, current.Form, current.PID));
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

        await arrive(db, original, "perle.sav");
        var inPearl = Gen5ToGen4TransferTests.Find(db, "perle.sav", expected.PID);
        Assert.Equal((Nature.Modest, KeenEye), (inPearl.Nature, inPearl.Ability));

        await arrive(db, inPearl, "y.sav");
        Assert.Equal("Ghalhyus", Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID).OriginalTrainerName);
    }

    [Fact]
    public async Task OldCopy_WithTheFormerPid_IsRefused()
    {
        var original = Pokemon(gender: 1);
        using var db = await Stored(("y.sav", original));
        var (inPearl, _) = await Send(db, "y.sav", "perle.sav", original);
        Assert.NotEqual(original.PID, inPearl.PID);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.OmegaRuby(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Perle — ", refused.Message);
    }
}
