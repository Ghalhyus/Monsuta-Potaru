using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen7ToGen6TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Let's Go compris) vers la 3e (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille), qu'aucun
/// vrai jeu ne fait (2026-12-20) : la 7G → 6G, puis les règles de la 6G jusqu'à la 3G ; souvenirs écrits comme s'il s'était
/// arrêté à chaque étape, rendus par tous les chemins. Vraies sauvegardes de l'utilisateur : <c>ultra-soleil.sav</c> en départ,
/// <c>rouge-feu.sav</c> et <c>rubis.sav</c> en arrivée ; Let's Go fabriquée.
/// </summary>
public sealed class Gen7ToGen3TransferTests
{
    private const ushort Pikachu = 25, Meowth = 52, Gengar = 94, Unown = 201, Spinda = 327, Deoxys = 386, Turtwig = 387;
    private const ushort Tackle = 33;
    private const int Levitate = 26, KeenEye = 51, Leftovers = 234, Gen3Leftovers = 200, LifeOrb = 270, NormaliumZ = 776;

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

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    /// <summary>Les sauvegardes de <see cref="Gen7ToGen6TransferTests.Stored"/>, et Rouge Feu et Argent.</summary>
    private static async Task<TestDatabase> StoredWithFireRed(params (string File, PKM Pokemon)[] added)
    {
        var db = await Stored(added);
        foreach (var file in new[] { "rouge-feu.sav", "argent.sav" })
        {
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen7AndLetsGo_LeadToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni XD, ni Colosseum
            Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Old("argent.sav"))); // la 2G : à son tour
        }
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("rubis.sav")]
    public void RealUltraSun_EveryThirdGenerationPokemon_ArrivesAsItWas(string to)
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
            if (pk.Species > 386 || (pk.Form != 0 && pk.Species != Unown))
            {
                Assert.Equal(pk.Species > 386 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK3>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.ID32, pk.EXP, pk.Gender, pk.IsShiny), (arrived.Species, arrived.ID32, arrived.EXP, arrived.Gender, arrived.IsShiny));
            if (pk.Species != Spinda) // ses taches d'abord : sa nature change
                Assert.Equal(pk.Nature, arrived.Nature);
            Assert.Equal(Ivs(pk), Ivs(arrived));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 354), arrived.Moves.Where(m => m != 0));
            Assert.Equal(transfer.ReturnedItem == 0 && !GenerationTransfer.LosesZCrystal(pk, session.Target.Save) ? pk.HeldItem : 0, SaveBag.HeldItem(arrived));
            Assert.True(arrived.ChecksumValid);
            Assert.NotEqual(GameVersion.Any, arrived.Version);
            moved++;
        }
        Assert.True(moved > 15 && refused > 15, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void TheFourSteps_ApplyTheirRules()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        var arrived = Arrive(pk);
        Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        Assert.Equal(("Abcdefghij", "Ghalhyu", (byte)Ball.Poke, KeenEye, Nature.Modest), (arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Ability, arrived.Nature));
        Assert.Equal((GameVersion.FR, 254, pk.CurrentLevel), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange in-game »
        Assert.Equal([20, 31, 9, 25, 3, 31], Ivs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100, 2, 40, Gen3Leftovers), (arrived.EV_ATK, arrived.Move1_PPUps, arrived.ContestCool, arrived.HeldItem));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
    }

    [Fact]
    public void HeldItem_ZCrystalLeaves_NewerItemIsRefused()
    {
        var pk = Pokemon();
        pk.HeldItem = NormaliumZ; // une copie, qui disparaît
        Assert.Equal(0, Arrive(pk).HeldItem);
        pk.HeldItem = LifeOrb; // au stockage interne, pas de sac où la rendre
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk));
    }

    [Fact]
    public void Unown_KeepsItsLetterAndNature()
    {
        for (byte letter = 0; letter < 28; letter++)
        {
            var arrived = Arrive(Pokemon(Unown, form: letter));
            Assert.Equal((letter, Nature.Modest), (arrived.Form, arrived.Nature));
        }
    }

    [Fact]
    public void Refusals_AreTheSameAsAbove_AndKorean()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Turtwig}).", Refusal(Pokemon(Turtwig)));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), LetsGoPokemon() })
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
    [InlineData("rouge-feu.sav", "noire-2.sav")]
    [InlineData("rouge-feu.sav", "y.sav")]
    [InlineData("rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")]
    [InlineData("y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav")]
    [InlineData("rouge-feu.sav", "argent.sav")]
    [InlineData("rouge-feu.sav", "argent.sav", "perle.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen7PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithFireRed(("ultra-soleil.sav", original));

        var (back, transfer) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Ghalhyus", "Abcdefghijkl", true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName, pk.Nickname, pk.RibbonChampionAlola));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.Equal((original.HyperTrainFlags, original.EV_ATK), (pk.HyperTrainFlags, pk.EV_ATK));
        Assert.DoesNotContain(7, await Gen4ToGen3TransferTests.Generations(db));

        // Redescendu : né en 7G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "ultra-soleil.sav", "rouge-feu.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Modest, 31, GameVersion.FR), (again.Nature, again.IV_ATK, again.Version));
    }

    [Theory]
    [InlineData("perle.sav", GameVersion.P)]
    [InlineData("noire-2.sav", GameVersion.B2)]
    [InlineData("y.sav", GameVersion.Y)]
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, GameVersion version)
    {
        var original = Pokemon();
        using var db = await StoredWithFireRed(("ultra-soleil.sav", original));
        var (arrived, transfer) = await Travel(db, original, "ultra-soleil.sav", "rouge-feu.sav", stop);
        Assert.Equal((arrived.Format, 7), (transfer.Kept!.Generation, transfer.Home)); // « jusqu'à son retour en 7G »
        Assert.Equal((Nature.Modest, 31, version), (arrived.Nature, arrived.IV_ATK, arrived.Version));
    }

    [Theory]
    [InlineData("rouge-feu.sav", "lets-go.sav")]
    [InlineData("rouge-feu.sav", "perle.sav", "lets-go.sav")]
    [InlineData("rouge-feu.sav", "y.sav", "lets-go.sav")]
    [InlineData("rouge-feu.sav", "ultra-soleil.sav", "rouge-feu.sav", "lets-go.sav")]
    public async Task FromLetsGo_WithoutEvs_ComesBackWithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon();
        using var db = await StoredWithFireRed(("lets-go.sav", original));
        var (inFireRed, _) = await Travel(db, original, "lets-go.sav", path[0]);
        Assert.Equal((0, Nature.Modest), (inFireRed.EVTotal, inFireRed.Nature));
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(inFireRed));

        var (back, _) = await Travel(db, inFireRed, path);

        var home = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, true, GameVersion.GP, original.PID), (home.AV_ATK, home.AV_HP, home.HT_DEF, home.Version, home.PID));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(home));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Theory]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    [InlineData("perle.sav", "ultra-soleil.sav")] // la 4G y laisse aussi un souvenir
    public async Task PokemonBornInGen3_ThroughGen7_GetsItsCaptureBack_Twice(params string[] path)
    {
        using var db = await StoredWithFireRed();
        var original = FireRed().BoxData.First(p => p.Species is > 0 and <= 151 && p.HeldItem == 0 && new LegalityAnalysis(p).Valid);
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
    [InlineData(Pikachu, 3)] // Pikachu Cosplay
    [InlineData(Deoxys, 2)] // sa forme vient du jeu en 3G
    public async Task Form_ComesBackInOmegaRuby(ushort species, byte form)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(species, slot: 0, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = form;
        using var db = await StoredWithFireRed(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, "rubis-omega.sav", "ultra-soleil.sav", "rouge-feu.sav", "rubis-omega.sav");
        Assert.Equal((species, form, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await StoredWithFireRed();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "rouge-feu.sav");
        var inFireRed = Gen5ToGen4TransferTests.Find(db, "rouge-feu.sav", Arrive(original).PID);
        Assert.Equal(31, inFireRed.IV_ATK);
        await arrive(db, inFireRed, "ultra-soleil.sav");
        var back = Assert.IsType<PK7>(Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID));
        Assert.Equal((4, true, (byte)Ball.Beast), (back.IV_ATK, back.HT_ATK, back.Ball));
    }

    [Fact]
    public async Task FormerPidAndOrigin_AreFoundAgain()
    {
        var original = Pokemon();
        using var db = await StoredWithFireRed(("ultra-soleil.sav", original));
        var (inFireRed, _) = await Travel(db, original, "ultra-soleil.sav", "rouge-feu.sav");
        Assert.NotEqual(original.PID, inFireRed.PID);
        Assert.Equal("Ultra-Soleil", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inFireRed)));

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Rouge Feu — ", copy.StoredSaveLabel);
    }

    [Fact]
    public async Task RibbonTracking_FollowsThePokemon_DownAndUp()
    {
        var original = Pokemon();
        using var db = await StoredWithFireRed(("ultra-soleil.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inFireRed, _) = await Travel(db, original, "ultra-soleil.sav", "rouge-feu.sav");
        Assert.StartsWith("Rouge Feu — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);

        await Travel(db, inFireRed, "rouge-feu.sav", "ultra-soleil.sav");
        Assert.StartsWith("Ultra-Soleil — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }
}
