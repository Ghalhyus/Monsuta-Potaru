using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 3e (Rubis,
/// Saphir, Émeraude, Rouge Feu, Vert Feuille), qu'aucun vrai jeu ne fait (2026-12-21) : les étapes 8G → 7G, 6G, 5G, 4G puis 3G
/// enchaînées, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chacune, rendus par tous les chemins, même après la 2G.
/// Vraies sauvegardes de l'utilisateur : <c>epee.sav</c> en départ, <c>rouge-feu.sav</c> et <c>rubis.sav</c> en arrivée ; les
/// autres fabriquées.
/// </summary>
public sealed class Gen8ToGen3TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Unown = 201, Spinda = 327, Deoxys = 386, Turtwig = 387;
    private const ushort Tackle = 33;
    private const int StaticAbility = 9, Levitate = 26, Leftovers = 234, Gen3Leftovers = 200, HeavyDutyBoots = 1120, LifeOrb = 270;

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static PK3 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(FireRed(), pk, new PokemonPast(), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK3>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error));
        return error;
    }

    /// <summary>Les sauvegardes de <see cref="Gen8ToGen7TransferTests.Stored"/>, et Rouge Feu, Argent et Rouge.</summary>
    internal static async Task<TestDatabase> StoredWithOlder(params (string File, PKM Pokemon)[] added)
    {
        var db = await Stored(added);
        foreach (var file in new[] { "rouge-feu.sav", "argent.sav", "rouge.sav" })
        {
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen8_LeadsToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni XD, ni Colosseum
        }
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("rubis.sav")]
    public void RealSword_EveryThirdGenerationPokemon_ArrivesAsItWas(string to)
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
            if (pk.Species > 386 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 386 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK3>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny), (arrived.Species, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny));
            Assert.Equal(Ivs(pk).Concat(Evs(pk)), Ivs(arrived).Concat(Evs(arrived)));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 354), arrived.Moves.Where(m => m != 0));
            Assert.Equal(transfer.ReturnedItem == 0 ? pk.HeldItem : 0, SaveBag.HeldItem(arrived));
            Assert.True(arrived.ChecksumValid);
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 25 && refused > 80 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        var arrived = Arrive(pk);
        Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", (byte)Ball.Poke, StaticAbility), (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability));
        Assert.Equal((GameVersion.FR, (ushort)254, (byte)30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange in-game »
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, (byte)40, Gen3Leftovers), (arrived.Move1_PPUps, arrived.ContestCool, arrived.HeldItem));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        Assert.Equal((byte)Ball.Great, Arrive(Legends()).Ball);
    }

    [Theory]
    [InlineData(LifeOrb)] // de la 4G
    [InlineData(HeavyDutyBoots)] // de la 8G
    public void NewerHeldItem_GoesBackToTheBag_OrIsRefusedFromStorage(int item)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk)); // au stockage interne, pas de sac où le rendre

        var source = SwitchSaves.Sword();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(FireRed()), "rouge-feu.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((0, item), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    [Fact]
    public void Unown_KeepsItsLetterAndNature()
    {
        for (byte letter = 0; letter < 28; letter++)
        {
            var arrived = Arrive(Diamond(Unown, form: letter));
            Assert.Equal((letter, Nature.Timid), (arrived.Form, arrived.Nature));
        }
    }

    [Fact]
    public void Refusals_AddUp_AndKorean()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Turtwig}).", Refusal(Pokemon(Turtwig)));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), Legends(), Diamond() })
        {
            pk.Language = (int)LanguageID.ChineseT;
            Assert.Equal(SaveSession.ChineseRefusal, Refusal(pk));
            pk.Language = (int)LanguageID.Korean;
            Assert.Equal(SaveSession.Gen4KoreanRefusal, Refusal(pk));
        }
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("rouge-feu.sav", "perle.sav")]
    [InlineData("rouge-feu.sav", "ultra-soleil.sav")]
    [InlineData("rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav")] // s'arrête partout
    [InlineData("ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav")]
    [InlineData("rouge-feu.sav", "argent.sav")]
    [InlineData("rouge-feu.sav", "rouge.sav")]
    [InlineData("rouge-feu.sav", "argent.sav", "perle.sav")]
    [InlineData("rouge-feu.sav", "lets-go.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((8, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, Nature.Timid, (ushort)10, GameVersion.SW, true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.StatAlignment, pk.MetLocation, pk.Version, pk.CanGigantamax));
        Assert.Equal(("Abcdefghijkl", "Ghalhyus", (byte)Ball.Dream, true, original.HyperTrainFlags), (pk.Nickname, pk.OriginalTrainerName, pk.Ball, pk.RibbonChampionGalar, pk.HyperTrainFlags));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk)));
        Assert.DoesNotContain(8, await Kept(db));

        // Redescendu : né en 8G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "epee.sav", "rouge-feu.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Timid, 31, GameVersion.FR), (again.Nature, again.IV_ATK, again.Version));
    }

    [Theory]
    [InlineData("perle.sav", 4, GameVersion.P, 31)]
    [InlineData("noire-2.sav", 5, GameVersion.B2, 31)]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var (stopped, transfer) = await Travel(db, original, "epee.sav", "rouge-feu.sav", stop);
        Assert.Equal((generation, 8), (transfer.Kept?.Generation, transfer.Home)); // « jusqu'à son retour en 8G »
        Assert.Equal((Nature.Timid, version, attack), (stopped.Nature, stopped.Version, stopped.IV_ATK));
        Assert.Contains(8, await Kept(db));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("perle.sav", "epee.sav")] // la 4G y laisse aussi un souvenir
    public async Task PokemonBornInGen3_ThroughGen8_GetsItsCaptureBack_Twice(params string[] path)
    {
        using var db = await StoredWithOlder();
        var original = FireRed().BoxData.First(p => p.Species is > 0 and <= 151 && p.HeldItem == 0 && PersonalTable.SWSH.IsPresentInGame(p.Species, 0) && new LegalityAnalysis(p).Valid);
        PKM current = original;
        for (var i = 0; i < 2; i++)
        {
            (current, var down) = await Travel(db, current, ["rouge-feu.sav", .. path, "rouge-feu.sav"]);
            Assert.Equal(3, down.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature),
                (current.PID, current.Version, current.MetLocation, current.MetLevel, current.Ball, current.Ability, current.Nature));
        }
    }

    [Theory]
    [InlineData(Deoxys, 2)] // sa forme vient du jeu en 3G
    [InlineData(Unown, 5)]
    [InlineData(Spinda, 0)]
    public async Task FormAndNature_ComeBackInBrilliantDiamond(ushort species, byte form)
    {
        var original = Diamond(species, form: form);
        using var db = await StoredWithOlder(("diamant.sav", original));
        var (back, _) = await Travel(db, original, "diamant.sav", "rouge-feu.sav", "diamant.sav");
        Assert.Equal((species, form, original.PID, Nature.Modest, Nature.Timid, GameVersion.BD), (back.Species, back.Form, back.PID, back.Nature, back.StatAlignment, back.Version));
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughGen8AndFireRed_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await StoredWithOlder(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "epee.sav", "rouge-feu.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    [Fact]
    public async Task ChangedPid_RibbonsOriginAndOldCopyStillFollow()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inFireRed, _) = await Travel(db, original, "epee.sav", "rouge-feu.sav");
        Assert.NotEqual(original.PID, inFireRed.PID);
        Assert.StartsWith("Rouge Feu — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Épée", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inFireRed)));
        await using (var context = db.NewContext())
            Assert.StartsWith("Rouge Feu — ", Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, inFireRed, "rouge-feu.sav", "epee.sav");
        Assert.StartsWith("Épée — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "rouge-feu.sav");
        var inFireRed = Gen5ToGen4TransferTests.Find(db, "rouge-feu.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inFireRed.Nature, inFireRed.IV_ATK));
        await arrive(db, inFireRed, "epee.sav");

        var back = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.Equal((Nature.Modest, true, 4), (back.Nature, back.CanGigantamax, back.IV_ATK));
    }
}
