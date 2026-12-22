using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire, Blanche, Noire 2, Blanche 2) vers la 4e (Diamant, Perle, Platine, HeartGold,
/// SoulSilver), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19) : conversion du site
/// (<see cref="Gen5Transfer"/>), la nature gardée par un autre PID (sauf Spinda), le Pokémon de la 5G rendu au retour, même
/// après la 3G ou la 2G (<see cref="TransferMemories"/>), doublons et suivi des rubans malgré le PID changé. Vraies
/// sauvegardes de l'utilisateur : <c>noire-2.sav</c> et <c>noir.sav</c> en départ, <c>perle.sav</c>, <c>heartgold.sav</c> et
/// <c>soulsilver.sav</c> en arrivée, <c>rouge-feu.sav</c> et <c>argent.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen5ToGen4TransferTests
{
    private const ushort Pidgey = 16, Pidgeotto = 17, Mew = 151, Wurmple = 265, Spinda = 327, Rotom = 479, Giratina = 487, Shaymin = 492, Arceus = 493;
    private const ushort Tackle = 33, Headbutt = 29, GrassPledge = 520;
    private const int KeenEye = 51, TangledFeet = 77, BigPecks = 145;
    private const int Leftovers = 234, GriseousOrb = 112, FlamePlate = 298, Eviolite = 538;

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

    private static SaveFile HeartGold() => SwitchSaves.Old("heartgold.sav");

    private static SaveFile Black2() => SwitchSaves.Black2();

    /// <summary>
    /// Roucool de Noire 2, niveau 30, de SACHA, nature Modeste (que son PID ne donne pas), Cœur de Coq (talent caché), Rêve
    /// Ball, Ruban de Sinnoh, Charge (2 PP Plus) et Aire d'Herbe (attaque de la 5G).
    /// </summary>
    internal static PK5 Pokemon(ushort species = Pidgey, uint pid = 0x12345679, Nature nature = Nature.Modest)
    {
        var pk = new PK5
        {
            Species = species,
            Language = (int)LanguageID.French, // avant les noms : il décide de leur alphabet
            PID = pid,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = "SACHA",
            OriginalTrainerGender = 1,
            Version = GameVersion.B2,
            Ball = (byte)Ball.Dream,
            MetLocation = 130,
            MetLevel = 5,
            MetDate = new DateOnly(2012, 5, 6),
            Nature = nature,
            Move1 = Tackle,
            Move2 = GrassPledge,
            Move1_PPUps = 2,
            OriginalTrainerFriendship = 180,
            PokerusStrain = 1,
            PokerusDays = 2,
            ContestCool = 40,
            RibbonChampionSinnoh = true,
            NSparkle = true,
        };
        pk.IV_HP = 20; pk.IV_ATK = 31; pk.IV_DEF = 9; pk.IV_SPE = 17; pk.IV_SPA = 25; pk.IV_SPD = 3;
        pk.EV_ATK = 100; pk.EV_SPD = 60;
        pk.CurrentLevel = 30;
        pk.Gender = EntityGender.GetFromPIDAndRatio(pid, pk.PersonalInfo.Gender);
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, pk.Language, 5);
        pk.RefreshAbility(species == Pidgey ? 2 : 0);
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    private static PK4 Arrive(PKM pk, SaveFile? to = null, TransferMemory? kept = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Pearl(), pk, out var error, kept: kept);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK4>(arrived);
    }

    private static PK5 Back(PK4 pk, PK5 original, PK4 whenArrived)
    {
        var back = SaveSession.PrepareFor(Black2(), pk, out var error, kept: Gen4ToGen3TransferTests.MemoryOf(original, whenArrived));
        Assert.True(back is not null, error);
        return Assert.IsType<PK5>(back);
    }

    // ---------- Paires ----------

    [Fact]
    public void Gen5_LeadsToFourthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { Black2(), SwitchSaves.Black(), new SAV5BW(), new SAV5B2W2() })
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
    [InlineData("noire-2.sav", "perle.sav")]
    [InlineData("noire-2.sav", "heartgold.sav")]
    [InlineData("noir.sav", "soulsilver.sav")]
    public void RealSave_EveryFourthGenerationSpecies_ArrivesAsItWas(string from, string to)
    {
        var source = SwitchSaves.Old(from);
        var party = source.PartyData.Where(p => p.Species is > 0 and <= 493).ToList(); // l'équipe ne passe pas par « Transfert » : mise en boîte
        foreach (var pk in party)
            source.SetBoxSlotAtIndex(pk, source.NextOpenBoxSlot());
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), from, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK5 { IsEgg: false } pk)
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
            Assert.Equal((pk.Species, pk.Form, pk.EXP, pk.ID32, pk.Language), (arrived.Species, arrived.Form, arrived.EXP, arrived.ID32, arrived.Language));
            Assert.Equal((pk.Nature, pk.Gender, pk.IsShiny, pk.Ability), (arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Ability));
            Assert.Equal((pk.IsNicknamed, pk.OriginalTrainerName, pk.OriginalTrainerGender), (arrived.IsNicknamed, arrived.OriginalTrainerName, arrived.OriginalTrainerGender));
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal((pk.EV_HP, pk.EV_ATK, pk.EV_SPE), (arrived.EV_HP, arrived.EV_ATK, arrived.EV_SPE));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 467), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(refused > 0);
        Assert.True(moved > 0 || from == "noir.sav"); // Noire n'a que des espèces de la 5G
    }

    [Fact]
    public void Pidgey_KeepsItsNatureWithAnotherPid_AndWhatTheFourthGenerationKnows()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);

        Assert.NotEqual(pk.PID, arrived.PID);
        Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
        Assert.Equal((Nature.Modest, pk.Gender, false), (arrived.Nature, arrived.Gender, arrived.IsShiny));
        Assert.Equal((pk.ID32, "SACHA", "ROUCOOL", 30), (arrived.ID32, arrived.OriginalTrainerName, arrived.Nickname, arrived.CurrentLevel));
        Assert.Equal((100, 60, 180, 1, 2, 40), (arrived.EV_ATK, arrived.EV_SPD, arrived.OriginalTrainerFriendship, arrived.PokerusStrain, arrived.PokerusDays, arrived.ContestCool));
        Assert.Equal((KeenEye, 0u), (arrived.Ability, arrived.PID & 1)); // Cœur de Coq est caché : le premier talent
        Assert.Equal((byte)Ball.Poke, arrived.Ball); // pas de Rêve Ball en 4G
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.True(arrived.RibbonChampionSinnoh);
        Assert.Equal((GameVersion.P, 2001, 30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange Link (PNJ) »
    }

    [Fact]
    public void EveryNature_IsKept_WithTheSexTheColourAndTheAbility()
    {
        for (var nature = Nature.Hardy; nature <= Nature.Quirky; nature++)
        foreach (var shiny in new[] { false, true })
        foreach (var slot in new[] { 0, 1 })
        {
            var pk = Pokemon(pid: shiny ? (uint)((4321 ^ 1234 ^ 0x1234) << 16 | 0x1234) : 0x12345679, nature: nature);
            pk.HiddenAbility = false;
            pk.Ability = slot == 0 ? KeenEye : TangledFeet;

            var arrived = Arrive(pk);

            Assert.Equal((nature, shiny, pk.Gender, pk.Ability), (arrived.Nature, arrived.IsShiny, arrived.Gender, arrived.Ability));
            Assert.Equal(pk.Gender, EntityGender.GetFromPIDAndRatio(arrived.PID, arrived.PersonalInfo.Gender)); // la 4G le relit dans le PID
            Assert.True(arrived.PID == pk.PID || (int)(arrived.PID & 1) == slot); // il garde ce talent en évoluant
        }
    }

    [Fact]
    public void PidAlreadyGivingTheNature_AndSpinda_KeepTheirPid()
    {
        var pidgey = Pokemon(nature: (Nature)(0x12345679 % 25));
        Assert.Equal(pidgey.PID, Arrive(pidgey).PID);

        var spinda = Pokemon(Spinda);
        var arrived = Arrive(spinda);
        Assert.Equal((spinda.PID, (Nature)(spinda.PID % 25)), (arrived.PID, arrived.Nature)); // ses taches d'abord
        Assert.Equal((spinda.PID, Nature.Modest), (Back(arrived, spinda, arrived).PID, Back(arrived, spinda, arrived).Nature));
    }

    [Theory]
    [InlineData(0x12340000u)]
    [InlineData(0x12360000u)]
    public void Wurmple_WillEvolveIntoTheSameCocoon(uint pid)
    {
        var pk = Pokemon(Wurmple, pid);

        Assert.Equal(WurmpleUtil.GetWurmpleEvoVal(pid), WurmpleUtil.GetWurmpleEvoVal(Arrive(pk).PID));
    }

    [Fact]
    public async Task ImpossibleNatureOrSex_AnswersWithoutHanging()
    {
        // Données trafiquées : aucun PID ne donnerait cette nature ou ce sexe, la recherche ne doit pas tourner sans fin.
        var genderless = Pokemon(Rotom);
        genderless.Gender = 1;
        var sexless = Pokemon();
        sexless.Gender = 2;
        var natureless = Pokemon();
        natureless.Data[0x41] = 77;

        var all = Task.Run(() => new[] { genderless, sexless, natureless }.Select(p => Arrive(p, HeartGold()).Species).ToList());

        Assert.Equal([Rotom, Pidgey, Pidgey], await all.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void Mew_ObeysInTheFourthGeneration()
    {
        Assert.True(Arrive(Pokemon(Mew)).FatefulEncounter);
        Assert.False(Arrive(Pokemon()).FatefulEncounter);
    }

    // ---------- Formes ----------

    [Theory]
    [InlineData(Rotom, 2)]
    [InlineData(Shaymin, 1)]
    public void PlatinumForm_IsNormalInPearl_KeptInHeartGold_AndComesBack(ushort species, byte form)
    {
        var pk = Pokemon(species);
        pk.Form = form;

        Assert.Equal(form, Arrive(pk, HeartGold()).Form);
        var inPearl = Arrive(pk);
        Assert.Equal(0, inPearl.Form);
        Assert.Equal(form, Back(inPearl, pk, inPearl).Form);
    }

    [Fact]
    public void Giratina_FollowsItsOrb()
    {
        var pk = Pokemon(Giratina);
        pk.HeldItem = GriseousOrb;
        pk.Form = 1;
        Assert.Equal((1, GriseousOrb), Arrive(pk, HeartGold()) is var held ? (held.Form, held.HeldItem) : default);

        // Diamant / Perle n'ont pas l'Orbe Platiné : rendu au sac par « Transfert », refusé depuis le stockage interne.
        Assert.Null(SaveSession.PrepareFor(Pearl(), pk, out var error));
        Assert.StartsWith("Objet tenu absent de ce jeu : ", error);
        pk.HeldItem = 0;
        var inPearl = Arrive(pk);
        Assert.Equal(0, inPearl.Form);
        Assert.Equal(0, Back(inPearl, pk, inPearl).Form); // sans son orbe : il la retrouve en le reprenant
    }

    [Fact]
    public void Arceus_KeepsItsPlateAndType_UnderTheNumberOfEachGeneration()
    {
        var pk = Pokemon(Arceus);
        pk.HeldItem = FlamePlate;
        pk.Form = 9; // Feu en 5G ; 10 en 4G, qui compte un type « ??? » de plus

        var arrived = Arrive(pk);
        Assert.Equal((10, FlamePlate), (arrived.Form, arrived.HeldItem));
        Assert.Equal((9, FlamePlate), Back(arrived, pk, arrived) is var back ? (back.Form, back.HeldItem) : default);
    }

    // ---------- Objet tenu et refus ----------

    [Fact]
    public void Leftovers_Stay_EvioliteGoesBackToTheBag()
    {
        var (holder, lucky) = (Pokemon(), Pokemon(pid: 0x22345679));
        holder.HeldItem = Eviolite;
        lucky.HeldItem = Leftovers;
        var black = Black2();
        black.SetBoxSlotAtIndex(holder, 0, 0);
        black.SetBoxSlotAtIndex(lucky, 0, 1);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(black), "noire-2.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Pearl()), "perle.sav", out error), error);
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Eviolite);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.True(session.TryTransfer(0, 1, -1, -1, out error), error);

        Assert.Equal([Eviolite, 0], session.Target!.Transfers.Select(t => t.ReturnedItem));
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Eviolite));
        var second = session.Target.Transfers[1];
        Assert.Equal(Leftovers, session.Target.GetSlot(second.Box, second.Slot)!.HeldItem);
    }

    [Fact]
    public void Egg_IsRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;

        Assert.Null(SaveSession.PrepareFor(Pearl(), egg, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    // ---------- Souvenirs ----------

    [Fact]
    public void BackIntoGen5_IsTheSamePokemon_WithWhatItGainedInGen4()
    {
        var original = Pokemon();
        var inPearl = Arrive(original);
        var whenArrived = (PK4)inPearl.Clone();
        inPearl.EXP += 5_000;
        inPearl.EV_ATK = 120;
        inPearl.OriginalTrainerFriendship = 255;
        inPearl.RibbonEffort = true;
        inPearl.SetMoves([Tackle, Headbutt]); // Coup d'Boule, que Roucool n'apprend pas en 5G

        var back = Back(inPearl, original, whenArrived);
        Assert.Equal((original.PID, Nature.Modest, BigPecks, original.Ball, original.MetLocation, original.MetLevel, original.MetDate, GameVersion.B2),
            (back.PID, back.Nature, back.Ability, back.Ball, back.MetLocation, back.MetLevel, back.MetDate, back.Version));
        Assert.True(back is { HiddenAbility: true, NSparkle: true, RibbonChampionSinnoh: true, RibbonEffort: true });
        Assert.Equal((inPearl.EXP, 120, 255, "Roucool"), (back.EXP, back.EV_ATK, back.OriginalTrainerFriendship, back.Nickname));
        Assert.Equal([Tackle, Headbutt], back.Moves.Where(m => m != 0));

        // A évolué en 4G : le talent caché de son évolution, et son nom ; puis renommé.
        inPearl.Species = Pidgeotto;
        inPearl.Nickname = "ROUCOUPS";
        back = Back(inPearl, original, whenArrived);
        Assert.Equal((Pidgeotto, "Roucoups", BigPecks, true), (back.Species, back.Nickname, back.Ability, back.HiddenAbility));
        inPearl.IsNicknamed = true;
        inPearl.Nickname = "ZZZ";
        Assert.Equal("ZZZ", Back(inPearl, original, whenArrived).Nickname);
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    public void PokemonBornInGen4_GetsItsCaptureBack_AndIsLegalAgain(string file)
    {
        var checkedSome = false;
        foreach (var original in SwitchSaves.Old(file).BoxData.OfType<PK4>().Where(p => p is { Species: not 0, IsEgg: false, HeldItem: 0 } && new LegalityAnalysis(p).Valid))
        {
            var inBlack = Assert.IsType<PK5>(SaveSession.PrepareFor(Black2(), original.Clone(), out var error));
            var back = Arrive(inBlack, SwitchSaves.Old(file), Gen4ToGen3TransferTests.MemoryOf(original, inBlack));
            Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.MetDate, original.EggLocation, original.Version, original.Ball),
                (back.PID, back.MetLocation, back.MetLevel, back.MetDate, back.EggLocation, back.Version, back.Ball));
            Assert.Empty(SwitchSaves.Illegalities(back));
            checkedSome = true;
        }
        Assert.True(checkedSome);
    }

    [Fact]
    public void PokemonBornInGen3_ComesDownFromThePalPark_LegalWithoutAMemory()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species != 0 && new LegalityAnalysis(p).Valid);
        var inBlack = Assert.IsType<PK5>(SaveSession.PrepareFor(Black2(), original.Clone(), out _));

        var arrived = Arrive(inBlack);

        Assert.Equal((Locations.Transfer3, original.PID, original.Version), (arrived.MetLocation, arrived.PID, arrived.Version));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    // ---------- Validé dans « Transfert » ----------

    private static readonly string[] Files = ["noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav", "rouge.sav", "y.sav"];

    internal static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var file in Files)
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

    [Theory]
    [InlineData("perle.sav")] // aller et retour
    [InlineData("perle.sav", "rouge-feu.sav")]
    [InlineData("perle.sav", "rouge-feu.sav", "argent.sav")]
    [InlineData("perle.sav", "argent.sav")]
    [InlineData("perle.sav", "rouge.sav")]
    public async Task DownStepByStep_ThenStraightUp_IsTheGen5PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        PKM current = original;
        var from = "noire-2.sav";
        foreach (var to in path)
        {
            (current, _) = await Send(db, from, to, current);
            from = to;
        }

        var (back, transfer) = await Send(db, from, "noire-2.sav", current);

        var pk = Assert.IsType<PK5>(back);
        Assert.Equal(5, transfer.Kept?.Generation);
        Assert.Equal((original.PID, Nature.Modest, BigPecks, original.Ball, original.MetLocation, GameVersion.B2), (pk.PID, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version));
        List<int> gameBoy = path[^1] is "argent.sav" or "rouge.sav" ? [2] : []; // celui qu'il était sur Game Boy (2026-12-22)
        Assert.Equal([.. gameBoy, 4], await Gen4ToGen3TransferTests.Generations(db)); // l'empreinte qu'il avait en 4G, pour les doublons

        // Redescendu : né en 5G, il n'a pas de vrai lieu de capture en 4G.
        var (again, second) = await Send(db, "noire-2.sav", "perle.sav", back);
        Assert.Null(second.Kept);
        Assert.Equal((2001, Nature.Modest), (again.MetLocation, again.Nature));
        Assert.Equal([.. gameBoy, 5], await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task FromGen4IntoY_IsTheGen5PokemonThatGoesUp()
    {
        var original = Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        var (inPearl, _) = await Send(db, "noire-2.sav", "perle.sav", original);

        var (inY, _) = await Send(db, "perle.sav", "y.sav", inPearl);

        Assert.Equal((original.PID, Nature.Modest, BigPecks, GameVersion.B2), (inY.PID, inY.Nature, inY.Ability, inY.Version));
    }

    [Fact]
    public async Task Nature_IsTheOneShownInGen2()
    {
        using var db = await Stored(("noire-2.sav", Pokemon()));
        var (inPearl, _) = await Send(db, "noire-2.sav", "perle.sav", Pokemon());
        var (inSilver, _) = await Send(db, "perle.sav", "argent.sav", inPearl);

        Assert.Equal("Modeste", await new PokemonOriginService(db.Factory).Gen3NatureAsync("sacha", PokemonFingerprint.Of(inSilver)));
        Assert.Equal("Noire 2", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inSilver)));
    }

    [Fact]
    public async Task PokemonBornInGen4_GoesUpAndDownTwice_AlwaysGetsItsCaptureBack()
    {
        var original = Gen4ToGen3TransferTests.Pokemon();
        using var db = await Stored(("perle.sav", original));

        for (var i = 0; i < 2; i++)
        {
            var (up, climbing) = await Send(db, "perle.sav", "noire-2.sav", original); // même empreinte en 4G et en 5G
            Assert.Equal((i == 0 ? null : 5, original.PID), (climbing.Kept?.Generation, up.PID));
            var (back, descending) = await Send(db, "noire-2.sav", "perle.sav", original);
            Assert.Equal(4, descending.Kept?.Generation);
            var pk = Assert.IsType<PK4>(back);
            Assert.Equal((original.MetLocation, original.MetLevel, original.MetDate, original.Ball), (pk.MetLocation, pk.MetLevel, pk.MetDate, pk.Ball));
        }
    }

    [Fact]
    public async Task PokemonBornInGen3_ClimbsTwoSteps_AndGetsEachCaptureBack()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species != 0 && p.HeldItem == 0);
        using var db = await Stored();
        var (inPearl, _) = await Send(db, "rouge-feu.sav", "perle.sav", original);
        await Send(db, "perle.sav", "noire-2.sav", original);
        Assert.Equal([3, 4], await Gen4ToGen3TransferTests.Generations(db));

        var (again, _) = await Send(db, "noire-2.sav", "perle.sav", original);
        Assert.Equal((inPearl.MetLocation, inPearl.MetLevel), (again.MetLocation, again.MetLevel));
        var (back, _) = await Send(db, "perle.sav", "rouge-feu.sav", original);
        Assert.Equal((original.MetLocation, original.MetLevel), (back.MetLocation, back.MetLevel));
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
        var inPearl = Find(db, "perle.sav", expected.PID);
        Assert.Equal((Nature.Modest, KeenEye), (inPearl.Nature, inPearl.Ability));

        await arrive(db, inPearl, "noire-2.sav");
        Assert.Equal((Nature.Modest, BigPecks), Find(db, "noire-2.sav", original.PID) is var back ? (back.Nature, back.Ability) : default);
    }

    internal static PKM Find(TestDatabase db, string file, uint pid)
    {
        Assert.True(SaveUtil.TryGetSaveFile(db.StoredData(db.StoredSaveId("sacha", file)), out var sav));
        return Assert.Single(sav!.BoxData, p => p.PID == pid);
    }

    // ---------- Doublons et suivi des rubans ----------

    /// <summary>Une partie de Noire / Perle d'un autre dresseur, avec ce seul Pokémon : la vieille copie envoyée à part.</summary>
    internal static async Task<StoreResult> StoreOldCopy(TestDatabase db, SaveFile blank, PKM pk)
    {
        blank.OT = "Vieux";
        blank.TID16 = 777;
        for (var i = 0; i < blank.SlotCount; i++)
            blank.SetBoxSlotAtIndex(blank.BlankPKM, i);
        blank.SetPartySlotAtIndex(pk, 0);
        while (blank.PartyCount > 1)
            blank.DeletePartySlot(blank.PartyCount - 1);
        return await db.StoredSaves().AddAsync("sacha", "vieille.sav", SwitchSaves.File(blank));
    }

    [Fact]
    public async Task OldCopy_WithTheFormerPid_IsRefused_DownAndUp()
    {
        var original = Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        var (inPearl, _) = await Send(db, "noire-2.sav", "perle.sav", original);
        Assert.NotEqual(PokemonFingerprint.Of(original), PokemonFingerprint.Of(inPearl));

        var refused = await StoreOldCopy(db, SwitchSaves.Black(), original);
        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("Roucool N.30 (Perle — ", refused.Message);

        // Descendu encore d'un cran : toujours reconnu. Puis remonté : la vieille copie de Perle l'est aussi.
        var (inFireRed, _) = await Send(db, "perle.sav", "rouge-feu.sav", inPearl);
        Assert.Equal(StoreStatus.Duplicate, (await StoreOldCopy(db, SwitchSaves.Black(), original)).Status);
        await Send(db, "rouge-feu.sav", "noire-2.sav", inFireRed);
        refused = await StoreOldCopy(db, HeartGold(), inPearl);
        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("Roucool N.30 (Noire 2 — ", refused.Message);
    }

    [Fact]
    public async Task AnotherPokemon_IsNotTakenForACopy()
    {
        var original = Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        await Send(db, "noire-2.sav", "perle.sav", original);

        var other = await StoreOldCopy(db, SwitchSaves.Black(), Pokemon(pid: 0x22345679));

        Assert.True(other.Ok, other.Message);
    }

    [Fact]
    public async Task RibbonTracking_FollowsThePokemon_DownAndUp()
    {
        var original = Pokemon();
        using var db = await Stored(("noire-2.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        Assert.True((await ribbons.AddAsync("sacha", BankId(db, original))).Ok);

        var (inPearl, _) = await Send(db, "noire-2.sav", "perle.sav", original);
        Assert.StartsWith("Perle — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);

        await Send(db, "perle.sav", "noire-2.sav", inPearl);
        Assert.StartsWith("Noire 2 — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    private static int BankId(TestDatabase db, PKM pk)
    {
        using var context = db.NewContext();
        var fingerprint = PokemonFingerprint.Of(pk);
        return context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id;
    }
}
