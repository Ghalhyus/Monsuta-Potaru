using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen7ToGen6TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Les mêmes règles pour tous les transferts (choix de l'utilisateur, 2026-12-22) : EV et vraie Ball dans Let's Go, forme normale dans un
/// jeu qui n'a pas la sienne (gardée par le site, même entre jeux de la même génération), entraînement converti entre la Game Boy et la
/// 3G et après, Pokémon de la Game Boy retenu en montant, œufs acceptés entre jeux du même format. Vraies sauvegardes ; Let's Go, Épée
/// et Platine fabriquées.
/// </summary>
public sealed class TransferHarmonyTests : PageTestContext
{
    private const ushort Tackle = 33, Curse = 174;
    private const ushort Pikachu = 25, Snorlax = 143, Rotom = 479, Giratina = 487, Shaymin = 492, Tornadus = 641, Kyurem = 646;
    private const int GriseousOrb = 112, NaturalCure = 30, SereneGrace = 32, Pressure = 46;

    private static int[] Evs(PKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE];

    private static int[] StatExp(GBPKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPE, pk.EV_SPC];

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    /// <summary>Les sauvegardes de <see cref="Gen7ToGen2TransferTests.Stored"/>, plus Noire et une Platine vide.</summary>
    private static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = await Gen7ToGen2TransferTests.Stored(added);
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(count: 1), out var platinum, "platine.sav"));
        foreach (var (file, save) in new[] { ("platine.sav", platinum!), ("noir.sav", SwitchSaves.Black()) })
        {
            foreach (var (_, pokemon) in added.Where(a => a.File == file))
                save.SetBoxSlotAtIndex(pokemon, 5, 0);
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save));
            Assert.True(result.Ok, result.Message);
        }
        foreach (var (file, pokemon) in added.Where(a => a.File is "argent.sav" or "rouge.sav" or "rouge-feu.sav"))
            await Edit(db, file, sav => sav.SetBoxSlotAtIndex(pokemon, 0, 0));
        return db;
    }

    /// <summary>Modifie une sauvegarde stockée, comme en y jouant.</summary>
    private static async Task Edit(TestDatabase db, string file, Action<SaveFile> change)
    {
        await using var context = db.NewContext();
        var row = await context.StoredSaves.SingleAsync(s => s.FileName == file);
        Assert.True(SaveUtil.TryGetSaveFile(row.Data.ToArray(), out var sav, file));
        change(sav!);
        row.Data = SwitchSaves.File(sav!);
        await context.SaveChangesAsync();
    }

    /// <summary>Joue avec ce Pokémon dans cette sauvegarde ; le Pokémon changé.</summary>
    private static async Task<PKM> Play(TestDatabase db, string file, PKM pk, Action<PKM> change)
    {
        PKM? played = null;
        await Edit(db, file, sav =>
        {
            var index = Enumerable.Range(0, sav.SlotCount).Single(i => sav.GetBoxSlotAtIndex(i) is { Species: not 0 } p && PokemonFingerprint.Of(p) == PokemonFingerprint.Of(pk));
            played = sav.GetBoxSlotAtIndex(index);
            change(played);
            played.RefreshChecksum();
            sav.SetBoxSlotAtIndex(played, index, EntityImportSettings.None);
        });
        return played!;
    }

    // ---------- Let's Go ----------

    public static TheoryData<string, Ball> BeforeLetsGo => new()
    {
        { "perle.sav", Ball.Sport }, { "noire-2.sav", Ball.Dream }, { "y.sav", Ball.Dream }, { "ultra-soleil.sav", Ball.Beast }, { "epee.sav", Ball.Dream },
    };

    private static PKM Trained(string file) => file switch
    {
        "perle.sav" => new PK4(BankService.StoredData(Gen5ToGen4TransferTests.Pokemon() is var pk5 ? Gen5Transfer.Stage(pk5, null) : null!))
            { Version = GameVersion.HG, Ball = (byte)Ball.Sport },
        "noire-2.sav" => Gen5ToGen4TransferTests.Pokemon(),
        "y.sav" => Gen6ToGen5TransferTests.Pokemon(),
        "ultra-soleil.sav" => Gen7ToGen6TransferTests.Pokemon(),
        _ => Gen8ToGen7TransferTests.Pokemon(),
    };

    [Theory]
    [MemberData(nameof(BeforeLetsGo))]
    public async Task IntoLetsGo_KeepsItsEvs_InAPokeBall_AndFindsItsBallAgain(string file, Ball ball)
    {
        var original = Trained(file);
        original.RefreshChecksum();
        Assert.Equal(ball, (Ball)original.Ball);
        using var db = await Stored((file, original));

        var (inLetsGo, _) = await Travel(db, original, file, "lets-go.sav");
        Assert.True(original.EVTotal > 0);
        Assert.Equal(Evs(original), Evs(inLetsGo));
        Assert.Equal(Ball.Poke, (Ball)inLetsGo.Ball); // Let's Go n'a pas la sienne

        var (back, _) = await Travel(db, inLetsGo, "lets-go.sav", file);
        Assert.Equal(ball, (Ball)back.Ball);
        Assert.Equal(Evs(original), Evs(back));
    }

    [Theory]
    [InlineData("epee.sav", "ultra-soleil.sav", Ball.Dream)]
    [InlineData("epee.sav", "y.sav", Ball.Dream)]
    [InlineData("noire-2.sav", "y.sav", Ball.Dream)]
    [InlineData("noire-2.sav", "ultra-soleil.sav", Ball.Dream)]
    [InlineData("epee.sav", "noire-2.sav", Ball.Dream)]
    [InlineData("epee.sav", "perle.sav", Ball.Poke)] // la 4G n'a pas la Rêve Ball
    public async Task LeavingLetsGo_ForAnotherGame_KeepsItsEvs_AndItsRealBall(string from, string to, Ball ball)
    {
        var original = Trained(from);
        using var db = await Stored((from, original));
        var (arrived, _) = await Travel(db, original, from, "lets-go.sav", to);
        Assert.Equal(ball, (Ball)arrived.Ball);
        Assert.Equal(Evs(original), Evs(arrived));
    }

    [Fact]
    public async Task IntoLetsGo_KeepsABallTheGameHas()
    {
        var original = Gen6ToGen5TransferTests.Pokemon();
        original.Ball = (byte)Ball.Ultra;
        original.RefreshChecksum();
        using var db = await Stored(("y.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "y.sav", "lets-go.sav");
        Assert.Equal(Ball.Ultra, (Ball)inLetsGo.Ball);
    }

    [Fact]
    public async Task BornInLetsGo_TrainedInY_KeepsItsEvs_AndFindsItsCandies()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var (inY, _) = await Travel(db, original, "lets-go.sav", "y.sav");
        inY = await Play(db, "y.sav", inY, p => p.EV_SPE = 90);

        var (home, _) = await Travel(db, inY, "y.sav", "lets-go.sav");
        var pb7 = Assert.IsType<PB7>(home);
        Assert.Equal((90, 120, 40, Ball.Poke), (pb7.EV_SPE, pb7.AV_ATK, pb7.AV_HP, (Ball)pb7.Ball));
        var (inSword, _) = await Travel(db, home, "lets-go.sav", "ultra-soleil.sav");
        Assert.Equal(90, inSword.EV_SPE);
    }

    [Fact]
    public async Task IntoLetsGo_TheDialogSaysTheBall_NotTheEvs()
    {
        var original = Trained("epee.sav");
        var fromY = Gen6ToGen5TransferTests.Pokemon(pid: 0x623456F9);
        using var db = await Stored(("epee.sav", original), ("y.sav", fromY));
        Assert.DoesNotContain("0 EV", await Dialog(db, "epee.sav", "lets-go.sav", original));
        var text = await Dialog(db, "y.sav", "lets-go.sav", fromY);
        Assert.Contains("Sera dans une Poké Ball : Let's Go, Pikachu n'a pas la sienne, que le site garde.", text);
        Assert.DoesNotContain("0 EV", text);
    }

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("ultra-soleil.sav")]
    public async Task LeavingLetsGo_TheDialogSaysItsRealBallIsBack(string to)
    {
        var original = Gen6ToGen5TransferTests.Pokemon();
        original.Ball = (byte)Ball.Dusk;
        original.RefreshChecksum();
        using var db = await Stored(("y.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "y.sav", "lets-go.sav");
        var text = await Dialog(db, "lets-go.sav", to, inLetsGo);
        Assert.Contains("Retrouve sa Sombre Ball.", text);
        Assert.DoesNotContain("Sera dans une", text);
    }

    // ---------- Formes, entre jeux de la même génération ----------

    /// <summary>Pokémon de la 4G ou de la 5G sous cette forme, avec le talent qu'elle donne.</summary>
    private static T Form<T>(T pk, byte form) where T : PKM
    {
        pk.Form = form;
        pk.RefreshAbility(0);
        pk.RefreshChecksum();
        return pk;
    }

    private static PK4 Platinum(ushort species, byte form)
    {
        var pk = Form(Gen5Transfer.Stage(Gen5ToGen4TransferTests.Pokemon(species), null), form);
        pk.Version = GameVersion.Pt;
        return pk;
    }

    [Theory]
    [InlineData(Rotom, 2, 26, 26)] // Lévitation, sous toutes ses formes
    [InlineData(Shaymin, 1, SereneGrace, NaturalCure)]
    public async Task PlatinumForm_IsNormalInPearl_AndComesBackInPlatinum(ushort species, byte form, int ability, int normal)
    {
        var original = Platinum(species, form);
        Assert.Equal(ability, original.Ability);
        using var db = await Stored(("platine.sav", original));

        var (inPearl, _) = await Travel(db, original, "platine.sav", "perle.sav");
        Assert.Equal((0, normal, original.PID), (inPearl.Form, inPearl.Ability, inPearl.PID));

        var (back, _) = await Travel(db, inPearl, "perle.sav", "platine.sav");
        Assert.Equal((form, ability), (back.Form, back.Ability));
        Assert.Empty(await Generations(db)); // rendue : plus rien à garder
    }

    [Theory]
    [InlineData("heartgold.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("epee.sav")]
    public async Task PlatinumForm_LeftInPearl_ComesBackInAnyGameThatHasIt(string to)
    {
        var original = Platinum(Rotom, 2);
        using var db = await Stored(("platine.sav", original));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "heartgold.sav", SwitchSaves.File(SwitchSaves.Old("heartgold.sav")))).Ok);
        var (arrived, _) = await Travel(db, original, "platine.sav", "perle.sav", to);
        Assert.Equal((Rotom, 2), (arrived.Species, arrived.Form));
    }

    [Fact]
    public async Task FormOfGen5_LeftInPearl_ComesBackInPlatinum_ThenTheOneChosenThereStays()
    {
        var original = Form(Gen5ToGen4TransferTests.Pokemon(Rotom), 2);
        using var db = await Stored(("noire-2.sav", original));
        var (inPlatinum, _) = await Travel(db, original, "noire-2.sav", "perle.sav", "platine.sav");
        Assert.Equal(2, inPlatinum.Form);

        inPlatinum = await Play(db, "platine.sav", inPlatinum, p => p.Form = 0); // sorti de la machine à laver
        var (home, _) = await Travel(db, inPlatinum, "platine.sav", "noire-2.sav");
        Assert.Equal(0, home.Form);
    }

    [Fact]
    public async Task Giratina_LeavesItsOrbInTheBag_AndIsNormalInPearl()
    {
        var original = Platinum(Giratina, 1);
        original.HeldItem = GriseousOrb;
        using var db = await Stored(("platine.sav", original));
        var (inPearl, transfer) = await Travel(db, original, "platine.sav", "perle.sav");
        Assert.Equal((0, 0, GriseousOrb), (inPearl.Form, inPearl.HeldItem, transfer.ReturnedItem));
        Assert.Equal(Pressure, inPearl.Ability);
        Assert.Empty(await Generations(db)); // il la retrouvera avec son orbe
    }

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("ultra-soleil.sav")]
    public async Task Black2Form_IsNormalInBlack_AndComesBack(string to)
    {
        var original = Form(Gen5ToGen4TransferTests.Pokemon(Tornadus), 1);
        var normal = PersonalTable.B2W2[Tornadus, 0].Ability1;
        Assert.NotEqual(normal, original.Ability);
        using var db = await Stored(("noire-2.sav", original));

        var (inBlack, _) = await Travel(db, original, "noire-2.sav", "noir.sav");
        Assert.Equal((0, normal), (inBlack.Form, inBlack.Ability));

        var (back, _) = await Travel(db, inBlack, "noir.sav", to);
        Assert.Equal((1, original.Ability), (back.Form, back.Ability));
    }

    [Theory]
    [InlineData("noire-2.sav", 1)]
    [InlineData("noire-2.sav", 2)]
    [InlineData("y.sav", 1)]
    [InlineData("y.sav", 2)]
    [InlineData("ultra-soleil.sav", 2)]
    [InlineData("epee.sav", 2)]
    public async Task FusedKyurem_IsGreyedTowardBlack_GoesToTheOthers(string from, byte form)
    {
        // Le dragon absorbé reste dans la sauvegarde de départ : pas de forme normale dans Noire (choix de l'utilisateur, 2026-12-22).
        PKM original = from switch
        {
            "noire-2.sav" => Gen5ToGen4TransferTests.Pokemon(Kyurem),
            "y.sav" => Gen6ToGen5TransferTests.Pokemon(Kyurem),
            "ultra-soleil.sav" => Gen7ToGen6TransferTests.Pokemon(Kyurem),
            _ => Gen8ToGen7TransferTests.Pokemon(Kyurem),
        };
        original = Form(original, form);
        using var db = await Stored((from, original));

        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", from), session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", "noir.sav"), session));
        var index = Enumerable.Range(0, session.Save!.SlotCount).Single(i => session.Save.GetBoxSlotAtIndex(i) is { Species: Kyurem } p && p.PID == original.PID);
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", session.TransferProblem(index / session.Save.BoxSlotCount, index % session.Save.BoxSlotCount));

        var (arrived, _) = await Travel(db, original, from, from == "noire-2.sav" ? "y.sav" : "noire-2.sav");
        Assert.Equal((form, original.Ability), (arrived.Form, arrived.Ability));
    }

    [Fact]
    public async Task FormKeptByTheSite_IsAnnounced_ThenItsReturn()
    {
        var original = Platinum(Rotom, 2);
        using var db = await Stored(("platine.sav", original));
        Assert.Contains("Prendra sa forme normale : Perle n'a pas l'autre, que le site garde.", await Dialog(db, "platine.sav", "perle.sav", original));
        var (inPearl, _) = await Travel(db, original, "platine.sav", "perle.sav");
        Assert.Contains("Reprend la forme que le site gardait.", await Dialog(db, "perle.sav", "platine.sav", inPearl));
    }

    // ---------- Entraînement et souvenir de la Game Boy ----------

    /// <summary>Ronflex capturé dans Cristal par une dresseuse, entraîné, surnommé.</summary>
    private static PK2 CrystalSnorlax(int statExp = 10_100)
    {
        var pk = new PK2
        {
            Species = Snorlax, OriginalTrainerName = "KRIS", TID16 = 4321, DV16 = 0x9ABC, Move1 = Tackle, Move2 = Curse, CurrentFriendship = 200,
            MetLocation = 5, MetLevel = 20, MetTimeOfDay = 1, OriginalTrainerGender = 1, Nickname = "RONRON",
            EV_HP = statExp, EV_ATK = 6_500, EV_SPC = 2_550,
        };
        pk.CurrentLevel = 30;
        pk.HealPP();
        return pk;
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("perle.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("y.sav")]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    [InlineData("epee.sav")]
    public async Task GameBoyTraining_BecomesEvs_AndTheCrystalPokemonComesBack(string to)
    {
        var original = CrystalSnorlax();
        using var db = await Stored(("argent.sav", original));

        var (arrived, _) = await Travel(db, original, "argent.sav", to);
        Assert.Equal([100, 80, 0, 50, 50, 0], Evs(arrived)); // racine carrée de l'expérience de stats

        var (home, _) = await Travel(db, arrived, to, "argent.sav");
        var back = Assert.IsType<PK2>(home);
        Assert.Equal(StatExp(original), StatExp(back));
        Assert.Equal((original.CaughtData, original.DV16, original.TID16, "KRIS", "RONRON", (byte)200), (back.CaughtData, back.DV16, back.TID16, back.OriginalTrainerName, back.Nickname, back.CurrentFriendship));
        Assert.Equal(PokemonFingerprint.Of(original), PokemonFingerprint.Of(back));

        // Un second voyage ne lui ajoute rien.
        var (again, _) = await Travel(db, back, "argent.sav", to);
        Assert.Equal([100, 80, 0, 50, 50, 0], Evs(again));
    }

    [Fact]
    public async Task FullGameBoyTraining_FitsIn510Evs_ComesBackWhole_AndGainsNothingAlone()
    {
        var original = CrystalSnorlax(65_535);
        (original.EV_ATK, original.EV_DEF, original.EV_SPE, original.EV_SPC) = (65_535, 65_535, 65_535, 65_535);
        using var db = await Stored(("argent.sav", original));
        PKM current = original;
        for (var i = 0; i < 2; i++)
        {
            (current, _) = await Travel(db, current, "argent.sav", "rouge-feu.sav");
            Assert.Equal([85, 85, 85, 85, 85, 85], Evs(current));
            (current, _) = await Travel(db, current, "rouge-feu.sav", "argent.sav");
            Assert.Equal(StatExp(original), StatExp((GBPKM)current));
        }
    }

    [Fact]
    public async Task TrainedInFireRed_TheCrystalPokemonKeepsWhatItGained()
    {
        var original = CrystalSnorlax();
        using var db = await Stored(("argent.sav", original));
        var (inFireRed, _) = await Travel(db, original, "argent.sav", "rouge-feu.sav");
        inFireRed = await Play(db, "rouge-feu.sav", inFireRed, p => (p.EV_ATK, p.EV_SPE) = (200, 100));
        var (home, _) = await Travel(db, inFireRed, "rouge-feu.sav", "argent.sav");
        Assert.Equal([10_100, 40_000, 0, 10_000, 2_550], StatExp((GBPKM)home));
    }

    [Fact]
    public async Task TrainedInSilver_TheFireRedPokemonKeepsWhatItGained()
    {
        var original = (PK3)SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0 && !p.IsEgg);
        using var db = await Stored();
        original = (PK3)await Play(db, "rouge-feu.sav", original, p => (p.EV_HP, p.EV_ATK, p.EV_DEF, p.EV_SPE, p.EV_SPA, p.EV_SPD) = (100, 80, 0, 0, 40, 60));
        var (inSilver, _) = await Travel(db, original, "rouge-feu.sav", "argent.sav");
        inSilver = await Play(db, "argent.sav", inSilver, p =>
        {
            var gb = (GBPKM)p;
            (gb.EV_HP, gb.EV_SPC) = (120 * 120, 70 * 70);
        });

        var (back, _) = await Travel(db, inSilver, "argent.sav", "rouge-feu.sav");
        Assert.Equal([120, 80, 0, 50, 70, 0], Evs(back)); // 10 de plus en Spécial : les deux
        Assert.Equal((original.PID, original.MetLocation), (back.PID, back.MetLocation));
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("noire-2.sav")]
    [InlineData("ultra-soleil.sav")]
    public async Task PokemonOfRed_ComesBackWithItsTraining(string to)
    {
        var original = new PK1 { Species = Pikachu, OriginalTrainerName = "RED", TID16 = 777, DV16 = 0x9ABC, Move1 = Tackle, EV_HP = 10_100, EV_ATK = 6_500, EV_SPC = 2_550 };
        original.CurrentLevel = 30;
        original.Nickname = "PIKACHU";
        original.HealPP();
        using var db = await Stored(("rouge.sav", original));
        var (arrived, _) = await Travel(db, original, "rouge.sav", to);
        Assert.Equal([100, 80, 0, 50, 50, 0], Evs(arrived));
        var (home, _) = await Travel(db, arrived, to, "rouge.sav");
        Assert.Equal(StatExp(original), StatExp(Assert.IsType<PK1>(home)));
        Assert.Equal((PokemonFingerprint.Of(original), "PIKACHU"), (PokemonFingerprint.Of(home), home.Nickname));
    }

    [Theory]
    [InlineData("argent.sav", "rouge-feu.sav")]
    [InlineData("argent.sav", "ultra-soleil.sav")]
    [InlineData("argent.sav", "epee.sav")]
    [InlineData("bleu.sav", "rouge-feu.sav")]
    [InlineData("bleu.sav", "noire-2.sav")]
    public async Task RealGameBoySave_EveryPokemonThatGoesUp_ComesBackAsItWas(string from, string to)
    {
        using var db = new TestDatabase("sacha");
        foreach (var file in new[] { from, to })
            Assert.True((await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)))).Ok);
        var before = await TravelAll(db, from, to, _ => true);
        Assert.NotEmpty(before);
        var after = await TravelAll(db, to, from, p => before.Exists(b => b.TID16 == p.TID16 && b.EXP == p.EXP), arrived: true);
        Assert.Equal(before.Select(Kept).Order(), after.Select(Kept).Order());
    }

    /// <summary>Ce qu'un Pokémon de la Game Boy retrouve à son retour (les attaques et l'objet suivent leurs règles).</summary>
    private static string Kept(PKM pk)
    {
        var gb = (GBPKM)pk;
        return $"{pk.Species} {PokemonFingerprint.Of(pk)} {pk.EXP} {pk.Nickname} {string.Join(",", StatExp(gb))} {(pk as PK2)?.CaughtData} {(pk as PK2)?.CurrentFriendship}";
    }

    /// <summary>Envoie d'un coup tous les Pokémon choisis qui le peuvent ; tels qu'ils étaient, ou tels qu'ils arrivent.</summary>
    private static async Task<List<PKM>> TravelAll(TestDatabase db, string from, string to, Func<PKM, bool> chosen, bool arrived = false)
    {
        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", from), session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", to), session));
        List<PKM> sent = [];
        for (var i = 0; i < session.Save!.SlotCount; i++)
        {
            var (box, slot) = (i / session.Save.BoxSlotCount, i % session.Save.BoxSlotCount);
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk || !chosen(pk) || session.TransferProblem(box, slot) is not null)
                continue;
            var original = pk.Clone();
            if (session.TryTransfer(box, slot, -1, -1, out _))
                sent.Add(arrived ? session.Target!.GetSlot(session.Target.Transfers[^1].Box, session.Target.Transfers[^1].Slot)!.Clone() : original);
        }
        await db.Bank().CommitAsync("sacha", session);
        return sent;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeptGameBoyPokemon_IsReadBack_WhateverItsCartridge(bool japanese)
    {
        var pk = new PK2(japanese) { Species = Snorlax, OriginalTrainerName = japanese ? "クリス" : "KRIS", TID16 = 4321, EV_HP = 10_100, CaughtData = 21637 };
        pk.Nickname = japanese ? "カビゴン" : "RONFLEX";
        var read = TransferMemories.ReadGameBoy(new MonsutaPotaru.Data.TransferMemory { Generation = TransferMemories.GameBoy, Data = BankService.StoredData(pk) });
        Assert.Equal((japanese, pk.OriginalTrainerName, pk.Nickname, 10_100, pk.CaughtData), (read.Japanese, read.OriginalTrainerName, read.Nickname, read.EV_HP, read.CaughtData));
    }

    [Fact]
    public async Task CrystalPokemon_BackByRed_FindsItsCaptureInSilver()
    {
        var original = CrystalSnorlax();
        using var db = await Stored(("argent.sav", original));
        var (home, _) = await Travel(db, original, "argent.sav", "y.sav", "rouge.sav", "argent.sav");
        var back = Assert.IsType<PK2>(home);
        Assert.Equal((original.CaughtData, (byte)200), (back.CaughtData, back.CurrentFriendship));
        Assert.Equal(StatExp(original), StatExp(back));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CrystalPokemon_FromStorageOrGts_IsRememberedToo(bool gts)
    {
        var original = CrystalSnorlax();
        using var db = await Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, original, "rouge-feu.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, original, "rouge-feu.sav"));
        PKM? inFireRed = null;
        await Edit(db, "rouge-feu.sav", sav => inFireRed = sav.BoxData.Single(p => p.TID16 == 4321 && p.Species == Snorlax));
        var (home, _) = await Travel(db, inFireRed!, "rouge-feu.sav", "argent.sav");
        Assert.Equal((original.CaughtData, 10_100), (((PK2)home).CaughtData, home.EV_HP));
    }

    [Fact]
    public async Task GameBoyPokemonGoneUp_IsRecognizedInAnOldCopyOfItsSave()
    {
        var original = CrystalSnorlax();
        using var db = await Stored(("argent.sav", original));
        await Travel(db, original, "argent.sav", "ultra-soleil.sav");
        await using var context = db.NewContext();
        Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
    }

    [Fact]
    public async Task GameBoyTraining_IsAnnounced_AndItsReturn()
    {
        var original = CrystalSnorlax();
        using var db = await Stored(("argent.sav", original));
        var text = await Dialog(db, "argent.sav", "rouge-feu.sav", original);
        Assert.DoesNotContain("entraînement remis à zéro", text);
        Assert.Contains("Son entraînement devient 280 EV.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient sur Game Boy : entraînement d'origine, données de capture.", text);

        var (inFireRed, _) = await Travel(db, original, "argent.sav", "rouge-feu.sav");
        Assert.Contains("Retrouve ses données de capture de Cristal.", await Dialog(db, "rouge-feu.sav", "argent.sav", inFireRed));
    }

    // ---------- Œufs ----------

    private static T Egg<T>(T pk) where T : PKM
    {
        pk.IsEgg = true;
        pk.HeldItem = 0;
        pk.RefreshChecksum();
        return pk;
    }

    [Fact]
    public async Task Egg_GoesFromBlackToBlack2_StillAnEgg_NotToY()
    {
        var egg = Egg(Gen5ToGen4TransferTests.Pokemon());
        using var db = await Stored(("noir.sav", egg));
        Assert.Contains("Œuf", await Dialog(db, "noir.sav", "noire-2.sav", egg));
        var (arrived, _) = await Travel(db, egg, "noir.sav", "noire-2.sav");
        Assert.Equal((true, egg.PID, egg.Species), (arrived.IsEgg, arrived.PID, arrived.Species));

        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", "noire-2.sav"), session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", "y.sav"), session));
        var index = Enumerable.Range(0, session.Save!.SlotCount).Single(i => session.Save.GetBoxSlotAtIndex(i) is { IsEgg: true } p && p.PID == egg.PID);
        Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(index / session.Save.BoxSlotCount, index % session.Save.BoxSlotCount));
    }

    [Fact]
    public async Task Egg_GoesFromSwordToShield_WithoutAHomeTracker()
    {
        var egg = Egg(Gen8ToGen7TransferTests.Pokemon());
        egg.Tracker = 0;
        egg.RefreshChecksum();
        using var db = await Stored(("epee.sav", egg));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "bouclier.sav", SwitchSaves.File(SwitchSaves.Sword("Rosemary", 779, GameVersion.SH)))).Ok);
        var (arrived, _) = await Travel(db, egg, "epee.sav", "bouclier.sav");
        Assert.Equal((true, 0ul), (arrived.IsEgg, ((PK8)arrived).Tracker)); // HOME ne prend pas les œufs
    }
}
