using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X, Y, Rubis Oméga, Saphir Alpha) vers la 5e (Noire, Blanche, Noire 2, Blanche 2), qu'aucun
/// vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : conversion du site (<see cref="Gen6Transfer"/>), noms trop longs
/// coupés, talents et formes que la 5G n'a pas, taches de Spinda, Pikachu Cosplay ; le Pokémon de la 6G rendu au retour, même
/// après la 4G ou la 1G (<see cref="TransferMemories"/>) ; éclat de N et rubans de concours d'un Pokémon né avant la 6G. Vraies
/// sauvegardes de l'utilisateur : <c>y.sav</c> et <c>rubis-omega.sav</c> en départ, <c>noir.sav</c> et <c>noire-2.sav</c> en
/// arrivée, <c>perle.sav</c>, <c>rouge-feu.sav</c> et <c>rouge.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen6ToGen5TransferTests
{
    private const ushort Pidgey = 16, Pidgeotto = 17, Pikachu = 25, Raichu = 26, Jigglypuff = 39, Wurmple = 265, Spinda = 327, Kecleon = 352,
        Arceus = 493, Litwick = 607, Tornadus = 641, Kyurem = 646, Keldeo = 647;
    private const ushort Tackle = 33, Headbutt = 29, PlayNice = 589;
    private const int KeenEye = 51, BigPecks = 145, CuteCharm = 56, ShadowTag = 23, ColorChange = 16;
    private const int Leftovers = 234, PixiePlate = 644, AssaultVest = 640;
    private const string TooLong = "Abcdefghijkl";

    private static SaveFile Black() => SwitchSaves.Black();

    private static SaveFile Black2() => SwitchSaves.Black2();

    private static SaveFile OmegaRuby() => SwitchSaves.OmegaRuby();

    /// <summary>
    /// Roucool mâle de Y, niveau 30, de Ghalhyus (8 lettres), surnommé (12 lettres), nature Modeste, Cœur de Coq (talent caché),
    /// Rêve Ball, rubans de Sinnoh et de Kalos, Charge (2 PP Plus) et Camaraderie (attaque de la 6G).
    /// </summary>
    internal static PK6 Pokemon(ushort species = Pidgey, uint pid = 0x123456F9, int slot = 2, byte gender = 0)
    {
        var pk = new PK6
        {
            Species = species,
            Language = (int)LanguageID.French,
            EncryptionConstant = 0x87654321,
            PID = pid,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = "Ghalhyus",
            Version = GameVersion.Y,
            Ball = (byte)Ball.Dream,
            MetLocation = 10,
            MetLevel = 5,
            MetDate = new DateOnly(2014, 5, 6),
            Nature = Nature.Modest,
            Move1 = Tackle,
            Move2 = PlayNice,
            Move1_PPUps = 2,
            OriginalTrainerFriendship = 180,
            OriginalTrainerAffection = 77,
            ContestCool = 40,
            RibbonChampionSinnoh = true,
            RibbonChampionKalos = true,
            IsNicknamed = true,
            Nickname = TooLong,
        };
        pk.IV_HP = 20; pk.IV_ATK = 31; pk.IV_DEF = 9; pk.IV_SPE = 17; pk.IV_SPA = 25; pk.IV_SPD = 3;
        pk.EV_ATK = 100; pk.EV_SPD = 60;
        pk.CurrentLevel = 30;
        pk.Gender = pk.PersonalInfo.IsDualGender ? gender : pk.PersonalInfo.FixedGender();
        pk.RefreshAbility(slot);
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Un PID chromatique en 6G seulement (écart de 12 avec le dresseur : la 5G s'arrête à 7).</summary>
    private static uint ShinyInGen6Only(uint low) => ((uint)(4321 ^ 1234) ^ low ^ 12) << 16 | low;

    private static PK5 Arrive(PKM pk, SaveFile? to = null, params TransferMemory[] kept)
    {
        var arrived = SaveSession.PrepareFor(to ?? Black2(), pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK5>(arrived);
    }

    private static PK6 Back(PK5 pk, PK6 original, PK5 whenArrived, SaveFile? to = null)
    {
        var back = SaveSession.PrepareFor(to ?? SwitchSaves.Y(), pk, out var error, kept: Gen4ToGen3TransferTests.MemoryOf(original, whenArrived));
        Assert.True(back is not null, error);
        return Assert.IsType<PK6>(back);
    }

    // ---------- Paires ----------

    [Fact]
    public void Gen6_LeadsToFifthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Y(), OmegaRuby() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2 },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Black(), Black2() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("y.sav", "noir.sav")]
    [InlineData("rubis-omega.sav", "noire-2.sav")]
    public void RealSave_EveryFifthGenerationSpecies_ArrivesAsItWas(string from, string to)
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
            if (pk.Species > 649)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK5>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.ID32, pk.Language, pk.Ball), (arrived.Species, arrived.EXP, arrived.ID32, arrived.Language, arrived.Ball));
            Assert.Equal((pk.Nature, pk.Gender, pk.IsShiny, pk.Ability), (arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Ability));
            Assert.Equal(pk.Nickname, arrived.Nickname); // tous ont 10 lettres ou moins
            Assert.Equal(pk.OriginalTrainerName[..Math.Min(7, pk.OriginalTrainerName.Length)], arrived.OriginalTrainerName);
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal((pk.EV_HP, pk.EV_ATK, pk.EV_SPE), (arrived.EV_HP, arrived.EV_ATK, arrived.EV_SPE));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 559), arrived.Moves.Where(m => m != 0));
            if (arrived.PersonalInfo.IsDualGender)
                Assert.Equal(pk.Gender, EntityGender.GetFromPIDAndRatio(arrived.PID, arrived.PersonalInfo.Gender)); // la 5G le relit dans le PID
            if (transfer.ReturnedItem == 0)
                Assert.Equal(pk.HeldItem, arrived.HeldItem);
            moved++;
        }
        Assert.True(moved > 50);
        Assert.Equal(from == "y.sav", refused > 0);
    }

    [Fact]
    public void Pidgey_KeepsWhatTheFifthGenerationKnows_WithItsNamesCut()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);

        Assert.Equal((Nature.Modest, 0, BigPecks, true, (byte)Ball.Dream), (arrived.Nature, arrived.Gender, arrived.Ability, arrived.HiddenAbility, arrived.Ball));
        Assert.Equal(("Abcdefghij", true, "Ghalhyu", pk.ID32, 30), (arrived.Nickname, arrived.IsNicknamed, arrived.OriginalTrainerName, arrived.ID32, arrived.CurrentLevel));
        Assert.Equal((100, 60, 180, 40), (arrived.EV_ATK, arrived.EV_SPD, arrived.OriginalTrainerFriendship, arrived.ContestCool));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.True(arrived.RibbonChampionSinnoh);
        Assert.Equal((GameVersion.B2, 30002, 30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange Link (PNJ) »
    }

    [Fact]
    public void Friendship_IsTheOneOfTheCurrentTrainer()
    {
        var pk = Pokemon();
        pk.HandlingTrainerName = "Régis";
        pk.CurrentHandler = 1;
        pk.HandlingTrainerFriendship = 222;

        Assert.Equal(222, Arrive(pk).OriginalTrainerFriendship);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Pid_GivesTheSexTheColourAndTheAbility_AlwaysTheSame(byte gender)
    {
        // L'octet de droite donne le sexe de Roucool (femelle sous 127), le bit 16 son talent.
        foreach (var slot in new[] { 0, 1, 2 })
        foreach (var pid in new[] { 0x12340079u, 0x1235F0F9u, ShinyInGen6Only(0x1234), ShinyInGen6Only(0x00F9) })
        {
            var pk = Pokemon(pid: pid, slot: slot, gender: gender);
            var arrived = Arrive(pk);

            Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
            Assert.Equal((pk.IsShiny, pk.Ability, gender), (arrived.IsShiny, arrived.Ability, arrived.Gender));
            Assert.Equal(gender, EntityGender.GetFromPIDAndRatio(arrived.PID, arrived.PersonalInfo.Gender));
            Assert.Equal(slot == 2 ? 4 : slot + 1, arrived.AbilityNumber); // il garde cet emplacement en évoluant
        }
        Assert.True(Pokemon(pid: ShinyInGen6Only(0x1234)).IsShiny);
    }

    [Theory]
    [InlineData(0x12340000u)]
    [InlineData(0x00010000u)]
    [InlineData(0x00060000u)]
    public void Wurmple_WillEvolveIntoTheSameCocoon(uint constant)
    {
        var pk = Pokemon(Wurmple, slot: 0);
        pk.EncryptionConstant = constant;

        Assert.Equal(WurmpleUtil.GetWurmpleEvoVal(constant), WurmpleUtil.GetWurmpleEvoVal(Arrive(pk).PID));
    }

    [Fact]
    public void Spinda_KeepsItsSpots_MovingOnlyOneForItsSex()
    {
        foreach (var constant in new[] { 0x87654321u, 0x876543F1u, 0x1234567Fu })
        foreach (var gender in new byte[] { 0, 1 })
        {
            var pk = Pokemon(Spinda, slot: 0, gender: gender);
            pk.EncryptionConstant = constant;
            var arrived = Arrive(pk);
            Assert.Equal(gender, EntityGender.GetFromPIDAndRatio(arrived.PID, arrived.PersonalInfo.Gender));
            Assert.Equal(constant >> 8, arrived.PID >> 8); // trois taches sur quatre ne bougent pas
            if (EntityGender.GetFromPIDAndRatio(constant, 127) == gender)
                Assert.Equal(constant, arrived.PID);
            else
                Assert.InRange(Math.Abs((int)(arrived.PID >> 4 & 15) - (int)(constant >> 4 & 15)), 0, 8);
        }

        Assert.True(Arrive(Pokemon(Spinda, ShinyInGen6Only(0x1234), 0)).IsShiny); // avec d'autres taches
    }

    [Fact]
    public async Task ImpossibleSex_AnswersWithoutHanging()
    {
        var sexless = Pokemon();
        sexless.Gender = 2;
        var spinda = Pokemon(Spinda);
        spinda.Gender = 2;

        var all = Task.Run(() => new[] { sexless, spinda }.Select(p => Arrive(p).Species).ToList());

        Assert.Equal([Pidgey, Spinda], await all.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Theory]
    [InlineData(Jigglypuff, 1, CuteCharm, false)] // Battant → Joli Sourire
    [InlineData(Litwick, 2, ShadowTag, true)] // Infiltration, caché → Marque Ombre, caché
    [InlineData(Kecleon, 2, ColorChange, true)] // Protéen, caché → Homochromie
    [InlineData(Pidgey, 0, KeenEye, false)]
    public void AbilityOfGen6_BecomesTheOneInTheSamePlace(ushort species, int slot, int expected, bool hidden)
    {
        var pk = Pokemon(species, slot: slot);
        var arrived = Arrive(pk);

        Assert.Equal((expected, hidden), (arrived.Ability, arrived.HiddenAbility));
        Assert.Equal(pk.Ability, Back(arrived, pk, arrived).Ability);
    }

    // ---------- Formes ----------

    [Theory]
    [InlineData(Tornadus, 1)]
    [InlineData(Keldeo, 1)]
    public void Black2Form_IsNormalInBlack_KeptInBlack2_AndComesBack(ushort species, byte form)
    {
        var pk = Pokemon(species, slot: 0);
        pk.Form = form;
        pk.RefreshAbility(0);

        Assert.Equal(form, Arrive(pk).Form);
        var inBlack = Arrive(pk, Black());
        Assert.Equal(0, inBlack.Form);
        Assert.Equal(PersonalTable.B2W2[species, 0].Ability1, inBlack.Ability);
        Assert.Equal((form, pk.Ability), Back(inBlack, pk, inBlack) is var back ? (back.Form, back.Ability) : default);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void FusedKyurem_IsRefusedInBlack_KeptInBlack2(byte form)
    {
        var pk = Pokemon(Kyurem, slot: 0);
        pk.Form = form;
        pk.RefreshAbility(0);

        Assert.Equal((form, pk.Ability), Arrive(pk) is var arrived ? (arrived.Form, arrived.Ability) : default);
        Assert.Null(SaveSession.PrepareFor(Black(), pk, out var error)); // choix de l'utilisateur, 2026-12-22
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", error);
    }

    [Fact]
    public void FairyArceus_IsNormalWithoutItsPlate()
    {
        var pk = Pokemon(Arceus, slot: 0);
        pk.HeldItem = PixiePlate;
        pk.Form = 17;
        Assert.Null(SaveSession.PrepareFor(Black2(), pk, out var error)); // depuis le stockage interne
        Assert.StartsWith("Objet tenu absent de ce jeu : ", error);

        pk.HeldItem = 0; // rendue au sac par « Transfert »
        var arrived = Arrive(pk);
        Assert.Equal(0, arrived.Form);
        Assert.Equal(0, Back(arrived, pk, arrived).Form);
    }

    // ---------- Pikachu Cosplay ----------

    private static PK6 Cosplay()
    {
        var pk = Pokemon(Pikachu, gender: 1);
        pk.Version = GameVersion.OR;
        pk.Form = 3;
        return pk;
    }

    [Fact]
    public void CosplayPikachu_IsNormalInGen5_AndGetsItsCostumeBackOnlyInOmegaRuby()
    {
        var original = Cosplay();
        var arrived = Arrive(original);
        Assert.Equal((Pikachu, 0), (arrived.Species, arrived.Form));

        Assert.Equal(3, Back(arrived, original, arrived, OmegaRuby()).Form);
        Assert.Equal(0, Back(arrived, original, arrived).Form);
        var inUltraSun = SaveSession.PrepareFor(SwitchSaves.UltraSun(), arrived, out var error, kept: Gen4ToGen3TransferTests.MemoryOf(original, arrived));
        Assert.Empty(error);
        Assert.Equal(0, Assert.IsType<PK7>(inUltraSun).Form);

        arrived.Species = Raichu;
        Assert.Equal((Raichu, 0), Back(arrived, original, arrived, OmegaRuby()) is var evolved ? (evolved.Species, evolved.Form) : default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CosplayPikachu_WaitsForItsCostume_ThroughYAndGen5Again(bool downAgain)
    {
        var original = Cosplay();
        using var db = await Stored(("rubis-omega.sav", original));
        var (current, _) = await Send(db, "rubis-omega.sav", "noire-2.sav", original);
        (current, _) = await Send(db, "noire-2.sav", "y.sav", current);
        Assert.Equal((Pikachu, 0), (current.Species, current.Form));
        var from = "y.sav";
        if (downAgain)
        {
            (current, _) = await Send(db, from, "noire-2.sav", current);
            from = "noire-2.sav";
        }

        (current, _) = await Send(db, from, "rubis-omega.sav", current);

        Assert.Equal((Pikachu, 3, original.PID, "Ghalhyus"), (current.Species, current.Form, current.PID, current.OriginalTrainerName));
        Assert.DoesNotContain(6, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Theory]
    [InlineData("y.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    public async Task CosplayPikachu_StraightIntoY_PutsItsCostumeBackInOmegaRuby(params string[] path)
    {
        var original = Cosplay();
        using var db = await Stored(("rubis-omega.sav", original));
        PKM current = original;
        var from = "rubis-omega.sav";
        foreach (var to in path)
        {
            (current, _) = await Send(db, from, to, current);
            Assert.Equal((Pikachu, 0), (current.Species, current.Form));
            from = to;
        }
        Assert.Equal([6], await Gen4ToGen3TransferTests.Generations(db));

        (current, _) = await Send(db, from, "rubis-omega.sav", current);

        Assert.Equal((Pikachu, 3, original.PID), (current.Species, current.Form, current.PID));
        Assert.DoesNotContain(6, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Theory]
    [InlineData("rubis-omega.sav", "ultra-soleil.sav")]
    [InlineData("rubis-omega.sav", "y.sav", "ultra-soleil.sav")]
    [InlineData("rubis-omega.sav", "noire-2.sav", "ultra-soleil.sav")]
    public async Task CosplayPikachu_IntoUltraSun_TheSiteKeepsItsCostume(params string[] path)
    {
        var original = Cosplay();
        using var db = await Stored(("rubis-omega.sav", original));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "ultra-soleil.sav", SwitchSaves.File(SwitchSaves.UltraSun()))).Ok);
        PKM current = original;
        for (var i = 1; i < path.Length; i++)
            (current, _) = await Send(db, path[i - 1], path[i], current);

        Assert.Equal((Pikachu, 0), (Assert.IsType<PK7>(current).Species, current.Form));
        await using var context = db.NewContext();
        var fingerprint = PokemonFingerprint.Of(current);
        var costume = context.TransferMemories.Single(m => m.Generation == 6); // pour le futur retour de la 7G vers la 6G
        Assert.Equal((fingerprint, 3), (costume.Fingerprint, new PK6(costume.Data).Form));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CosplayPikachu_FromStorageOrGts_IntoYAndBack(bool gts)
    {
        var original = Cosplay();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "y.sav");
        var inY = Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID);
        Assert.Equal(0, inY.Form);
        await arrive(db, inY, "rubis-omega.sav");

        Assert.Equal(3, Gen5ToGen4TransferTests.Find(db, "rubis-omega.sav", original.PID).Form);
    }

    [Fact]
    public async Task CosplayPikachu_WithdrawnFromStorage_PutsItsCostumeBack()
    {
        var original = Cosplay();
        using var db = await Stored(("rubis-omega.sav", original));
        var (inBlack2, _) = await Send(db, "rubis-omega.sav", "noire-2.sav", original);
        var (inY, _) = await Send(db, "noire-2.sav", "y.sav", inBlack2);

        await Gen4ToGen3TransferTests.WithdrawFromStorage(db, inY, "rubis-omega.sav");

        Assert.Equal(3, Gen5ToGen4TransferTests.Find(db, "rubis-omega.sav", original.PID).Form);
    }

    // ---------- Objet tenu et refus ----------

    [Fact]
    public void Leftovers_Stay_AssaultVestGoesBackToTheBag()
    {
        var (holder, lucky) = (Pokemon(), Pokemon(pid: 0x22345679));
        holder.HeldItem = AssaultVest;
        lucky.HeldItem = Leftovers;
        var y = SwitchSaves.Y();
        y.SetBoxSlotAtIndex(holder, 0, 0);
        y.SetBoxSlotAtIndex(lucky, 0, 1);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(y), "y.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Black2()), "noire-2.sav", out error), error);
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(AssaultVest);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.True(session.TryTransfer(0, 1, -1, -1, out error), error);

        Assert.Equal([AssaultVest, 0], session.Target!.Transfers.Select(t => t.ReturnedItem));
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(AssaultVest));
        var second = session.Target.Transfers[1];
        Assert.Equal(Leftovers, session.Target.GetSlot(second.Box, second.Slot)!.HeldItem);
    }

    [Fact]
    public void Egg_IsRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;

        Assert.Null(SaveSession.PrepareFor(Black2(), egg, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    // ---------- Souvenirs ----------

    [Fact]
    public void BackIntoGen6_IsTheSamePokemon_WithWhatItGainedInGen5()
    {
        var original = Pokemon();
        var inBlack2 = Arrive(original);
        var whenArrived = (PK5)inBlack2.Clone();
        inBlack2.EXP += 5_000;
        inBlack2.EV_ATK = 255; // 252 au plus en 6G
        inBlack2.EV_SPD = 80;
        inBlack2.OriginalTrainerFriendship = 255;
        inBlack2.RibbonEffort = true;
        inBlack2.RibbonG3Cool = true; // un ruban de concours, que la 6G compte
        inBlack2.SetMoves([Tackle, Headbutt]); // Coup d'Boule, que Roucool n'apprend pas en 6G

        var back = Back(inBlack2, original, whenArrived);

        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, BigPecks, 4, original.Ball), (back.PID, back.EncryptionConstant, back.Nature, back.Ability, back.AbilityNumber, back.Ball));
        Assert.Equal((original.MetLocation, original.MetLevel, original.MetDate, GameVersion.Y), (back.MetLocation, back.MetLevel, back.MetDate, back.Version));
        Assert.Equal((TooLong, "Ghalhyus", 77), (back.Nickname, back.OriginalTrainerName, back.OriginalTrainerAffection));
        Assert.True(back is { RibbonChampionSinnoh: true, RibbonChampionKalos: true, RibbonEffort: true, RibbonCountMemoryContest: 1 });
        Assert.Equal((inBlack2.EXP, 252, 80, 255), (back.EXP, back.EV_ATK, back.EV_SPD, back.OriginalTrainerFriendship));
        Assert.Equal([Tackle, Headbutt], back.Moves.Where(m => m != 0));

        // A évolué en 5G (talent caché de son évolution), puis renommé.
        inBlack2.Species = Pidgeotto;
        back = Back(inBlack2, original, whenArrived);
        Assert.Equal((Pidgeotto, TooLong, BigPecks, 4), (back.Species, back.Nickname, back.Ability, back.AbilityNumber));
        inBlack2.Nickname = "Zzz";
        Assert.Equal("Zzz", Back(inBlack2, original, whenArrived).Nickname);
    }

    [Theory]
    [InlineData("noir.sav")]
    [InlineData("noire-2.sav")]
    public void PokemonBornInGen5_ComesBackAsItWas_AndLegal(string file)
    {
        var checkedSome = false;
        foreach (var original in SwitchSaves.Old(file).BoxData.OfType<PK5>().Where(p => p is { Species: not 0, IsEgg: false } && new LegalityAnalysis(p).Valid))
        {
            var ofN = original.NSparkle;
            original.NSparkle = !ofN;
            original.RibbonG4Cool = true;
            var inY = Assert.IsType<PK6>(SaveSession.PrepareFor(SwitchSaves.Y(), original.Clone(), out var error));
            Assert.Empty(error);
            var back = Arrive(inY, SwitchSaves.Old(file), Gen4ToGen3TransferTests.MemoryOf(original, inY));
            Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.MetDate, original.EggLocation, original.Version, original.Ball, original.HeldItem),
                (back.PID, back.MetLocation, back.MetLevel, back.MetDate, back.EggLocation, back.Version, back.Ball, back.HeldItem));
            Assert.Equal((original.NSparkle, true, original.Ability, original.HiddenAbility), (back.NSparkle, back.RibbonG4Cool, back.Ability, back.HiddenAbility));
            (back.NSparkle, back.RibbonG4Cool) = (ofN, false); // comme dans la vraie sauvegarde
            Assert.Empty(SwitchSaves.Illegalities(back));
            checkedSome = true;
        }
        Assert.True(checkedSome);
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("rouge-feu.sav")]
    public void PokemonBornBeforeGen5_ComesDown_LegalWithoutAMemory(string file)
    {
        var checkedSome = false;
        foreach (var original in SwitchSaves.Old(file).BoxData.Where(p => p is { Species: not 0, IsEgg: false, HeldItem: 0 } && new LegalityAnalysis(p).Valid))
        {
            var inY = Assert.IsType<PK6>(SaveSession.PrepareFor(SwitchSaves.Y(), original.Clone(), out _));
            var arrived = Arrive(inY);
            Assert.Equal((original.PID, original.Version, Locations.Transfer4), (arrived.PID, arrived.Version, arrived.MetLocation));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
            checkedSome = true;
        }
        Assert.True(checkedSome);
    }

    [Fact]
    public void PidChangedOnTheWayUp_IsFoundAgain()
    {
        // La 6G change ce PID pour que le Pokémon ne devienne pas chromatique.
        var original = Gen5ToGen4TransferTests.Pokemon(pid: ShinyInGen6Only(0x1234));
        Assert.False(original.IsShiny);
        var inY = Assert.IsType<PK6>(SaveSession.PrepareFor(SwitchSaves.Y(), original, out _));
        Assert.NotEqual(original.PID, inY.PID);

        Assert.Equal((original.PID, false), Arrive(inY) is var back ? (back.PID, back.IsShiny) : default);
    }

    // ---------- Validé dans « Transfert » ----------

    private static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var file in new[] { "rubis-omega.sav", "noire-2.sav", "perle.sav", "rouge.sav", "y.sav" })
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
    [InlineData("y.sav", "noire-2.sav")] // aller et retour
    [InlineData("y.sav", "noire-2.sav", "perle.sav")]
    [InlineData("rubis-omega.sav", "noire-2.sav", "perle.sav", "rouge.sav")]
    [InlineData("y.sav", "noire-2.sav", "rouge.sav")]
    public async Task DownStepByStep_ThenStraightUp_IsTheGen6PokemonAgain(string start, params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored((start, original));
        PKM current = original;
        var from = start;
        foreach (var to in path)
        {
            (current, _) = await Send(db, from, to, current);
            from = to;
        }

        var (back, transfer) = await Send(db, from, start, current);

        var pk = Assert.IsType<PK6>(back);
        Assert.Equal(6, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, BigPecks, original.Ball, original.MetLocation, GameVersion.Y, "Ghalhyus"),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName));
        Assert.DoesNotContain(6, await Gen4ToGen3TransferTests.Generations(db));

        // Redescendu : né en 6G, il n'a pas de vrai lieu de capture en 5G.
        var (again, second) = await Send(db, start, "noire-2.sav", back);
        Assert.Null(second.Kept);
        Assert.Equal((30002, Nature.Modest), (again.MetLocation, again.Nature));
    }

    [Fact]
    public async Task FromGen5IntoUltraSun_IsTheGen6PokemonThatGoesUp()
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "ultra-soleil.sav", SwitchSaves.File(SwitchSaves.UltraSun()))).Ok);
        var (inBlack2, _) = await Send(db, "y.sav", "noire-2.sav", original);

        var (inUltraSun, _) = await Send(db, "noire-2.sav", "ultra-soleil.sav", inBlack2);

        Assert.Equal((original.PID, original.EncryptionConstant, GameVersion.Y, "Ghalhyus"),
            (inUltraSun.PID, inUltraSun.EncryptionConstant, inUltraSun.Version, inUltraSun.OriginalTrainerName));
    }

    [Fact]
    public async Task PokemonOfN_GoesUpAndDownTwice_KeepsItsSparkleAndContestRibbons()
    {
        var original = Gen5ToGen4TransferTests.Pokemon();
        original.RibbonG3Cool = true;
        using var db = await Stored(("noire-2.sav", original));

        for (var i = 0; i < 2; i++)
        {
            var (up, climbing) = await Send(db, "noire-2.sav", "y.sav", original);
            Assert.Equal((i == 0 ? null : 6, original.PID), (climbing.Kept?.Generation, up.PID));
            var (back, descending) = await Send(db, "y.sav", "noire-2.sav", up);
            Assert.Equal(5, descending.Kept?.Generation);
            var pk = Assert.IsType<PK5>(back);
            Assert.True(pk is { NSparkle: true, RibbonG3Cool: true, RibbonChampionSinnoh: true, HiddenAbility: true });
            Assert.Equal((original.MetLocation, original.MetLevel, original.Ball, original.PID), (pk.MetLocation, pk.MetLevel, pk.Ball, pk.PID));
        }
    }

    [Theory]
    [InlineData(0x12345679u)]
    [InlineData(0x060B1234u)] // la 6G change ce PID (écart de 12 avec le dresseur)
    public async Task PokemonBornInGen4_ThroughYAndBlack2_GetsItsCaptureAndContestRibbonsBack(uint pid)
    {
        var original = Gen4ToGen3TransferTests.Pokemon(pid: pid);
        original.RibbonG4Cool = true;
        using var db = await Stored(("perle.sav", original));
        var (current, _) = await Send(db, "perle.sav", "y.sav", original);
        Assert.Equal(pid == 0x12345679, current.PID == pid);
        (current, _) = await Send(db, "y.sav", "noire-2.sav", current);
        Assert.True(Assert.IsType<PK5>(current).RibbonG4Cool);

        var (back, descending) = await Send(db, "noire-2.sav", "perle.sav", current);

        Assert.Equal(4, descending.Kept?.Generation);
        var pk = Assert.IsType<PK4>(back);
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Ball, true), (pk.PID, pk.MetLocation, pk.MetLevel, pk.Ball, pk.RibbonG4Cool));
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

        await arrive(db, original, "noire-2.sav");
        var inBlack2 = Gen5ToGen4TransferTests.Find(db, "noire-2.sav", expected.PID);
        Assert.Equal("Ghalhyu", inBlack2.OriginalTrainerName);

        await arrive(db, inBlack2, "y.sav");
        Assert.Equal("Ghalhyus", Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID).OriginalTrainerName);
    }

    // ---------- Doublons, jeu d'origine et suivi des rubans ----------

    [Fact]
    public async Task OldCopy_WithTheFormerPid_IsRefused()
    {
        var original = Pokemon(gender: 1); // son PID donnerait un mâle : il en reçoit un autre
        using var db = await Stored(("y.sav", original));
        var (inBlack2, _) = await Send(db, "y.sav", "noire-2.sav", original);
        Assert.NotEqual(PokemonFingerprint.Of(original), PokemonFingerprint.Of(inBlack2));

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, OmegaRuby(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Noire 2 — ", refused.Message);
    }

    [Fact]
    public async Task RibbonTrackingAndOrigin_FollowThePokemon()
    {
        var original = Pokemon(gender: 1);
        using var db = await Stored(("y.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inBlack2, _) = await Send(db, "y.sav", "noire-2.sav", original);
        Assert.StartsWith("Noire 2 — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Y", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inBlack2)));

        await Send(db, "noire-2.sav", "y.sav", inBlack2);
        Assert.StartsWith("Y — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }
}
