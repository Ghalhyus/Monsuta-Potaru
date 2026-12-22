using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 7e (Soleil
/// à Ultra-Lune, et Let's Go), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-21) : conversion du site
/// (<see cref="Gen8Transfer"/>), menthe, Balls de Hisui, formes de Galar et de Hisui refusées, EV gardés dans Let's Go ; le Pokémon
/// de la 8G rendu au retour, et celui de la 7G retenu dès sa montée (<see cref="TransferMemories"/>). Vraies sauvegardes de
/// l'utilisateur : <c>epee.sav</c>, <c>ultra-soleil.sav</c>, <c>y.sav</c>, <c>noire-2.sav</c> ; les autres fabriquées.
/// </summary>
public sealed class Gen8ToGen7TransferTests
{
    private const ushort Slowbro = 80, Pikachu = 25, Raichu = 26, Meowth = 52, Ponyta = 77, Koffing = 109, Zorua = 570, Dialga = 483, Palkia = 484,
        Arceus = 493, Meltan = 808, Skwovet = 819, Snorlax = 143;
    private const ushort Tackle = 33, SnipeShot = 745;
    private const int StaticAbility = 9, Stench = 1, Levitate = 26, NeutralizingGas = 256;
    private const int Leftovers = 234, HeavyDutyBoots = 1120, FistPlate = 303;

    private static SaveFile UltraSun() => SwitchSaves.UltraSun();

    /// <summary>Une sauvegarde de la 7G où aller : vraie Ultra-Soleil, Soleil et Let's Go fabriquées.</summary>
    private static SaveFile Gen7(string game) => game switch
    {
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Soleil" => SwitchSaves.Sun(),
        _ => SwitchSaves.LetsGo(),
    };

    /// <summary>
    /// Pokémon d'Épée, niveau 30, de « Ghalhyus », surnommé : nature Modeste changée en Timide par une menthe, Rêve Ball, facteur
    /// Gigamax, niveau Dynamax 7, ruban Maître de Galar et de Sinnoh, marque du Soir, entraînement ultime en Attaque, EV, traceur
    /// HOME, Charge (2 PP Plus) et Tir de Précision (attaque de la 8G, 1 PP Plus).
    /// </summary>
    internal static PK8 Pokemon(ushort species = Pikachu, uint pid = 0x123456F9, byte form = 0) => Fill(new PK8
    {
        Version = GameVersion.SW,
        Ball = (byte)Ball.Dream,
        CanGigantamax = true,
        DynamaxLevel = 7,
        RibbonChampionGalar = true,
        RibbonMarkDusk = true,
        ContestCool = 40,
    }, species, pid, form);

    /// <summary>Pokémon de Légendes Arceus : Baron, niveaux d'effort, Super Ball de Hisui ; le reste comme <see cref="Pokemon"/>.</summary>
    internal static PA8 Legends(ushort species = Pikachu, uint pid = 0x323456F9, byte form = 0, Ball ball = Ball.LAGreat) => Fill(new PA8
    {
        Version = GameVersion.PLA,
        Ball = (byte)ball,
        IsAlpha = true,
        GV_ATK = 5,
        GV_HP = 3,
    }, species, pid, form);

    /// <summary>Pokémon de Diamant Étincelant.</summary>
    internal static PB8 Diamond(ushort species = Pikachu, uint pid = 0x423456F9, byte form = 0) =>
        Fill(new PB8 { Version = GameVersion.BD, Ball = (byte)Ball.Quick }, species, pid, form);

    /// <summary>Ce que tous ont en commun ; <paramref name="newMove"/> : sa seconde attaque, propre à sa génération.</summary>
    internal static T Fill<T>(T pk, ushort species, uint pid, byte form, ushort newMove = SnipeShot) where T : PKM
    {
        pk.Species = species;
        pk.Form = form;
        pk.Language = (int)LanguageID.French;
        pk.EncryptionConstant = 0x87654321;
        pk.PID = pid;
        (pk.TID16, pk.SID16) = (4321, 1234);
        pk.OriginalTrainerName = "Ghalhyus";
        (pk.MetLocation, pk.MetLevel, pk.MetDate) = (10, 5, new DateOnly(2022, 5, 6));
        (pk.Nature, pk.StatAlignment) = (Nature.Modest, Nature.Timid);
        pk.OriginalTrainerFriendship = 180;
        (pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD) = (20, 4, 9, 17, 25, 3);
        ((IHyperTrain)pk).HT_ATK = true;
        (pk.EV_ATK, pk.EV_SPD) = (100, 60);
        ((IRibbonSetCommon4)pk).RibbonChampionSinnoh = true;
        ((IHomeTrack)pk).Tracker = 0xABCDEF;
        ((IAppliedMarkings7)pk).SetMarking(0, MarkingColor.Blue);
        (pk.IsNicknamed, pk.Nickname) = (true, "Abcdefghijkl");
        (pk.Move1, pk.Move2, pk.Move1_PPUps, pk.Move2_PPUps) = (Tackle, newMove, 2, 1);
        pk.CurrentLevel = 30;
        pk.Gender = pk.PersonalInfo.IsDualGender ? (byte)0 : pk.PersonalInfo.FixedGender();
        pk.RefreshAbility(0);
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
        return pk;
    }

    internal static TransferMemory MemoryOf(PKM source, PKM arrived) => new()
    {
        Fingerprint = PokemonFingerprint.Of(arrived), Generation = TransferMemories.GenerationOf(source), Data = BankService.StoredData(source), Nickname = arrived.Nickname,
    };

    private static T Arrive<T>(PKM pk, SaveFile to, params TransferMemory[] kept) where T : PKM
    {
        var arrived = SaveSession.PrepareFor(to, pk, new PokemonPast(Kept: kept), out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsAssignableFrom<T>(arrived);
    }

    private static string Refusal(PKM pk, SaveFile to)
    {
        Assert.Null(SaveSession.PrepareFor(to, pk, out var error));
        return error;
    }

    internal static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    internal static int[] Evs(PKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE];

    // ---------- Paires ----------

    [Fact]
    public void Gen8_LeadsToEverySeventhGenerationGame_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { "Ultra-Soleil", "Soleil", "Let's Go" }.Select(Gen7))
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("Ultra-Soleil", 112)]
    [InlineData("Soleil", 112)]
    [InlineData("Let's Go", 16)]
    public void RealSword_EveryPokemonTheGameKnows_ArrivesAsItWas_AndComesBackIdentical(string to, int expected)
    {
        var target = Gen7(to);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old("epee.sav")), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK8 pk)
                continue;
            if (!target.Personal.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.NotNull(session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.Equal(target.PKMType, arrived.GetType());
            Assert.Equal((pk.Species, pk.Form, pk.PID, pk.EncryptionConstant, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny, pk.Nickname, pk.OriginalTrainerName),
                (arrived.Species, arrived.Form, arrived.PID, arrived.EncryptionConstant, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Nickname, arrived.OriginalTrainerName));
            Assert.Equal(Ivs(pk), Ivs(arrived));
            Assert.Equal(Evs(pk), Evs(arrived)); // dans Let's Go aussi (2026-12-22)
            Assert.Equal((pk.Ability, pk.AbilityNumber), (arrived.Ability, arrived.AbilityNumber));
            Assert.True(arrived.ChecksumValid);

            // Retour : identique octet pour octet, aux attaques et à l'objet près (posés par le transfert).
            var back = TransferMemories.RestoreGen8(arrived, MemoryOf(pk, arrived), session.Save);
            var (before, after) = (WithoutMoves(pk), WithoutMoves(back));
            Assert.Equal("", string.Join(" ", Enumerable.Range(8, before.Length - 8).Where(i => before[i] != after[i]).Select(i => $"{pk.Species} 0x{i:X2} {before[i]}->{after[i]}")));
            moved++;
        }
        Assert.Equal((expected, 135 - expected), (moved, refused));
    }

    /// <summary>Ses octets sans attaques ni objet, que le transfert pose à part.</summary>
    internal static byte[] WithoutMoves(PKM pk)
    {
        var copy = pk.Clone();
        copy.HeldItem = 0;
        copy.SetMoves([]);
        (copy.Move1_PPUps, copy.Move2_PPUps, copy.Move3_PPUps, copy.Move4_PPUps) = (0, 0, 0, 0);
        copy.HealPP();
        copy.RefreshChecksum();
        return BankService.StoredData(copy);
    }

    [Fact]
    public void Pikachu_KeepsWhatTheSeventhGenerationKnows()
    {
        var pk = Pokemon();
        var arrived = Arrive<PK7>(pk, UltraSun());
        var ultraSun = (SAV7)UltraSun();

        Assert.Equal((Pikachu, pk.PID, pk.EncryptionConstant, pk.EXP, StaticAbility, "Abcdefghijkl", "Ghalhyus", (byte)180),
            (arrived.Species, arrived.PID, arrived.EncryptionConstant, arrived.EXP, arrived.Ability, arrived.Nickname, arrived.OriginalTrainerName, arrived.OriginalTrainerFriendship));
        Assert.Equal((GameVersion.US, (ushort)30001, (byte)30, (byte)Ball.Dream, (byte)40, true, true), // reçu par échange, au niveau actuel
            (arrived.Version, arrived.MetLocation, arrived.MetLevel, arrived.Ball, arrived.ContestCool, arrived.RibbonChampionSinnoh, arrived.HT_ATK));
        Assert.Equal((MarkingColor.Blue, ultraSun.ConsoleRegion, ultraSun.Country), (arrived.GetMarking(0), arrived.ConsoleRegion, arrived.Country));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
    }

    [Theory]
    [InlineData("Ultra-Soleil")]
    [InlineData("Let's Go")]
    public void Mint_BecomesTheRealNature_AndComesBack(string to)
    {
        var pk = Pokemon();
        var arrived = Arrive<PKM>(pk, Gen7(to));
        Assert.Equal((Nature.Timid, Nature.Timid), (arrived.Nature, arrived.StatAlignment));

        var back = Arrive<PK8>(arrived, SwitchSaves.Sword(), MemoryOf(pk, arrived));
        Assert.Equal((Nature.Modest, Nature.Timid), (back.Nature, back.StatAlignment));
    }

    [Theory]
    [InlineData(Ball.LAPoke, Ball.Poke, Ball.Poke)]
    [InlineData(Ball.LAGreat, Ball.Great, Ball.Great)]
    [InlineData(Ball.LAUltra, Ball.Ultra, Ball.Ultra)]
    [InlineData(Ball.LAHeavy, Ball.Heavy, Ball.Poke)] // Let's Go n'a pas la Masse Ball
    [InlineData(Ball.LAJet, Ball.Poke, Ball.Poke)]
    [InlineData(Ball.LAOrigin, Ball.Poke, Ball.Poke)]
    [InlineData(Ball.Strange, Ball.Poke, Ball.Poke)]
    [InlineData(Ball.Beast, Ball.Beast, Ball.Poke)]
    [InlineData(Ball.Premier, Ball.Premier, Ball.Premier)]
    public void Ball_IsTheOneOfTheSameName_OrAPokeBall_AndComesBack(Ball ball, Ball inUltraSun, Ball inLetsGo)
    {
        var pk = Legends(ball: ball);
        var arrived = Arrive<PK7>(pk, UltraSun());
        Assert.Equal((inUltraSun, inLetsGo), ((Ball)arrived.Ball, (Ball)Arrive<PB7>(pk, SwitchSaves.LetsGo()).Ball));
        Assert.Equal(ball, (Ball)Arrive<PA8>(arrived, SwitchSaves.Arceus(), MemoryOf(pk, arrived)).Ball);
    }

    [Fact]
    public void AbilityOfGen8_BecomesTheOneInTheSamePlace_AndComesBack()
    {
        var pk = Pokemon(Koffing);
        (pk.Ability, pk.AbilityNumber) = (NeutralizingGas, 2);
        var arrived = Arrive<PK7>(pk, UltraSun());
        Assert.Equal((Levitate, 2), (arrived.Ability, arrived.AbilityNumber)); // Lévitation, le seul de la 7G
        Assert.Equal(NeutralizingGas, Arrive<PK8>(arrived, SwitchSaves.Sword(), MemoryOf(pk, arrived)).Ability);

        (pk.Ability, pk.AbilityNumber) = (Stench, 4);
        var hidden = Arrive<PK7>(pk, UltraSun());
        Assert.Equal((Levitate, 4), (hidden.Ability, hidden.AbilityNumber));
    }

    [Theory]
    [InlineData(Ponyta, 1)] // de Galar
    [InlineData(Meowth, 2)]
    [InlineData(Slowbro, 2)] // la forme 1 est sa Méga-Évolution
    [InlineData(Pikachu, 9)] // casquette Monde
    [InlineData(Zorua, 1)] // de Hisui
    public void FormOfGen8_IsGreyed(ushort species, byte form)
    {
        foreach (var target in new[] { "Ultra-Soleil", "Soleil" }.Select(Gen7))
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: form), target));
    }

    [Fact]
    public void AlolanFormArrives_CapPikachuOnlyWhereItExists()
    {
        Assert.Equal(1, Arrive<PK7>(Pokemon(Meowth, form: 1), UltraSun()).Form);
        Assert.Equal(1, Arrive<PB7>(Pokemon(Meowth, form: 1), SwitchSaves.LetsGo()).Form);
        Assert.Equal(1, Arrive<PK7>(Pokemon(Pikachu, form: 1), UltraSun()).Form);
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Pikachu, form: 1), SwitchSaves.LetsGo()));
    }

    [Theory]
    [InlineData(Dialga)]
    [InlineData(Palkia)]
    public void OriginDragon_IsNormalInGen7_AndOriginAgainOnlyInLegendsArceus(ushort species)
    {
        var pk = Legends(species, form: 1);
        var arrived = Arrive<PK7>(pk, UltraSun());
        Assert.Equal(0, arrived.Form);
        Assert.Equal(1, Arrive<PA8>(arrived, SwitchSaves.Arceus(), MemoryOf(pk, arrived)).Form);
        Assert.Equal(0, Arrive<PB8>(arrived, SwitchSaves.BrilliantDiamond(), MemoryOf(pk, arrived)).Form);
    }

    [Fact]
    public void Arceus_KeepsTheTypeOfItsPlate_NotTheOneChosenInLegendsArceus()
    {
        var plate = Diamond(Arceus, form: 1);
        plate.HeldItem = FistPlate;
        var held = Arrive<PK7>(plate, UltraSun());
        Assert.Equal((1, FistPlate), (held.Form, held.HeldItem));

        var pk = Legends(Arceus, form: 1);
        var arrived = Arrive<PK7>(pk, UltraSun());
        Assert.Equal(0, arrived.Form);
        Assert.Equal(1, Arrive<PA8>(arrived, SwitchSaves.Arceus(), MemoryOf(pk, arrived)).Form);
    }

    [Fact]
    public void Egg_AndAbsentSpecies_AreRefused_MeltanGoesOnlyToLetsGo()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        foreach (var target in new[] { UltraSun(), SwitchSaves.LetsGo() })
        {
            Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg, target));
            Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Skwovet}).", Refusal(Pokemon(Skwovet), target));
        }
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, Refusal(Pokemon(Zorua), SwitchSaves.LetsGo()));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, Refusal(Pokemon(Meltan), UltraSun())); // il existe en 7G, mais pas là
        var meltan = Arrive<PB7>(Pokemon(Meltan), SwitchSaves.LetsGo());
        Assert.Equal((Meltan, GameVersion.GP), (meltan.Species, meltan.Version));
    }

    [Fact]
    public void LetsGo_KeepsItsEvs_AndItsSize()
    {
        var pk = Pokemon();
        (pk.HeightScalar, pk.WeightScalar) = (200, 90);
        var arrived = Arrive<PB7>(pk, SwitchSaves.LetsGo());
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
        Assert.Equal(((byte)200, (byte)90, GameVersion.GP, (ushort)30001, (byte)30, true), (arrived.HeightScalar, arrived.WeightScalar, arrived.Version, arrived.MetLocation, arrived.MetLevel, arrived.HT_ATK));
        Assert.True(arrived.Stat_CP > 0);

        arrived.CurrentLevel = 40;
        arrived.HT_SPE = true; // entraîné dans Let's Go
        var back = Arrive<PK8>(arrived, SwitchSaves.Sword(), MemoryOf(pk, arrived));
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(back));
        Assert.Equal(((byte)40, true, true, false, (byte)40), (back.CurrentLevel, back.HT_ATK, back.HT_SPE, back.HT_HP, back.ContestCool));
    }

    [Theory]
    [InlineData("Ultra-Soleil", Leftovers, Leftovers, 0)]
    [InlineData("Ultra-Soleil", HeavyDutyBoots, 0, HeavyDutyBoots)]
    [InlineData("Let's Go", Leftovers, 0, Leftovers)]
    public void HeldItem_Stays_OrGoesBackToTheBag(string game, int item, int arrived, int returned)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        var source = SwitchSaves.Sword();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Gen7(game)), "cible.sav", out error), error);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((arrived, returned), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
        Assert.Equal(returned == 0 ? 0 : 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(item));
        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(item, session.GetSlot(0, 0)!.HeldItem);
    }

    [Fact]
    public void BornBeforeGen8_WithoutMemory_KeepsItsGameAndItsPlace_AndStaysLegal()
    {
        // Montés en 8G avant que le site ne retienne la 7G : vrais Pokémon de Y et de Noire 2, légaux à l'arrivée.
        var tested = 0;
        foreach (var save in new[] { SwitchSaves.Y(), SwitchSaves.Black2() })
        foreach (var original in save.BoxData.Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SWSH.IsPresentInGame(p.Species, p.Form)).Take(12))
        {
            var inSword = InBox(Arrive<PK8>(original, SwitchSaves.Sword()), SwitchSaves.Sword());
            var arrived = InBox(Arrive<PK7>(inSword, SwitchSaves.Sun()), SwitchSaves.Sun());
            Assert.Equal((original.Version, inSword.MetLevel, original.Ball, inSword.MetLocation), (arrived.Version, arrived.MetLevel, arrived.Ball, arrived.MetLocation));
            Assert.Equal("", string.Join(" ", SwitchSaves.Illegalities(arrived).Select(i => $"{original.Species} {i}")));
            tested++;
        }
        Assert.True(tested > 15, $"{tested} Pokémon");

        static PKM InBox(PKM pk, SaveFile save) // posé dans la boîte : le jeu y note son dresseur actuel
        {
            save.SetBoxSlotAtIndex(pk, 0, 0);
            return save.GetBoxSlotAtIndex(0, 0);
        }
    }

    // ---------- Souvenirs ----------

    /// <summary>Les sauvegardes d'un joueur, avec ces Pokémon dans la première case.</summary>
    internal static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var (file, save) in new[]
                 {
                     ("epee.sav", SwitchSaves.Sword("Nabil", 778)), ("legendes.sav", SwitchSaves.Arceus("Rei", 779)), ("diamant.sav", SwitchSaves.BrilliantDiamond("Lucas", 780)),
                     ("ecarlate.sav", SwitchSaves.Scarlet("Menzi", 781)), ("ultra-soleil.sav", UltraSun()), ("lets-go.sav", SwitchSaves.LetsGo("Lili", 777)),
                     ("y.sav", SwitchSaves.Y()), ("rubis-omega.sav", SwitchSaves.OmegaRuby()), ("noire-2.sav", SwitchSaves.Black2()), ("perle.sav", SwitchSaves.Old("perle.sav")),
                 })
        {
            foreach (var (_, pokemon) in added.Where(a => a.File == file))
                save.SetBoxSlotAtIndex(pokemon, 0, 0);
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    internal static Task<(PKM Arrived, PendingTransfer Transfer)> Travel(TestDatabase db, PKM pk, params string[] path) =>
        Gen7ToGen6TransferTests.Travel(db, pk, path);

    internal static async Task<List<int>> Kept(TestDatabase db) => [.. (await Gen4ToGen3TransferTests.Generations(db)).Order()];

    [Theory]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    [InlineData("ultra-soleil.sav", "lets-go.sav")]
    [InlineData("ultra-soleil.sav", "y.sav")] // de la 6G droit en 8G
    [InlineData("lets-go.sav", "y.sav")]
    [InlineData("ultra-soleil.sav", "y.sav", "noire-2.sav")]
    [InlineData("ultra-soleil.sav", "y.sav", "ultra-soleil.sav")]
    public async Task Down_ThenStraightUp_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal(8, transfer.Kept?.Generation);
        Assert.Equal((original.PID, Nature.Modest, Nature.Timid, (byte)Ball.Dream, (ushort)10, GameVersion.SW, true),
            (pk.PID, pk.Nature, pk.StatAlignment, pk.Ball, pk.MetLocation, pk.Version, pk.CanGigantamax));
        Assert.Equal(((byte)7, 0xABCDEFul), (pk.DynamaxLevel, pk.Tracker));
        Assert.Equal((true, true, true, "Abcdefghijkl", "Ghalhyus"), (pk.RibbonChampionGalar, pk.RibbonMarkDusk, pk.RibbonChampionSinnoh, pk.Nickname, pk.OriginalTrainerName));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.Equal(original.HyperTrainFlags, pk.HyperTrainFlags);
        Assert.DoesNotContain(8, await Kept(db));

        // Redescendu : toujours né en 8G pour la 7G.
        var (again, _) = await Travel(db, back, "epee.sav", "ultra-soleil.sav");
        Assert.Equal(((ushort)30001, GameVersion.US, Nature.Timid), (again.MetLocation, again.Version, again.Nature));
    }

    [Fact]
    public async Task FromLegendsArceus_ThroughUltraSun_IsItselfThere_AndConvertedInTheOtherGames()
    {
        var original = Legends();
        using var db = await Stored(("legendes.sav", original));

        var (back, _) = await Travel(db, original, "legendes.sav", "ultra-soleil.sav", "legendes.sav");
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)3, (byte)Ball.LAGreat, GameVersion.PLA), (pk.IsAlpha, pk.GV_ATK, pk.GV_HP, pk.Ball, pk.Version));

        // De nouveau en Ultra-Soleil, puis dans Épée : le Pokémon de Légendes Arceus, converti comme par HOME.
        var (inSword, transfer) = await Travel(db, back, "legendes.sav", "ultra-soleil.sav", "epee.sav");
        Assert.Equal(TransferMemories.LegendsArceus, transfer.Kept?.Generation);
        Assert.Equal((Nature.Modest, Nature.Timid, 0xABCDEFul), (inSword.Nature, inSword.StatAlignment, ((IHomeTrack)inSword).Tracker));
        Assert.Contains(TransferMemories.LegendsArceus, await Kept(db)); // l'attend dans Légendes Arceus : un souvenir par jeu de la 8G (2026-12-21)
    }

    [Fact]
    public async Task FromBrilliantDiamond_ThroughUltraSun_IntoScarlet_IsTheGen8PokemonThatGoesUp()
    {
        var original = Diamond();
        using var db = await Stored(("diamant.sav", original));
        var (inScarlet, transfer) = await Travel(db, original, "diamant.sav", "ultra-soleil.sav", "ecarlate.sav");
        Assert.Equal(TransferMemories.BrilliantDiamond, transfer.Kept?.Generation);
        Assert.IsType<PK9>(inScarlet);
        Assert.Equal((Nature.Modest, Nature.Timid, GameVersion.BD, (byte)Ball.Quick), (inScarlet.Nature, inScarlet.StatAlignment, inScarlet.Version, inScarlet.Ball));
        Assert.Contains(TransferMemories.BrilliantDiamond, await Kept(db)); // retenu dès la montée, pour le retour en 8G (2026-12-21)
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("legendes.sav")]
    [InlineData("diamant.sav", "epee.sav")]
    public async Task PokemonOfUltraSun_ClimbedToGen8_ComesBackAsItWas(params string[] path)
    {
        var original = Gen7ToGen6TransferTests.Pokemon(Pikachu);
        (original.OriginalTrainerAffection, original.Geo1_Country) = (77, 78);
        using var db = await Stored(("ultra-soleil.sav", original));

        var (back, _) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal((GameVersion.US, (ushort)10, (byte)5, (byte)Ball.Beast, Nature.Modest, true),
            (pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Nature, pk.RibbonChampionAlola));
        Assert.Equal((original.ConsoleRegion, original.Country, (byte)77), (pk.ConsoleRegion, pk.Country, pk.OriginalTrainerAffection));
        Assert.Equal((original.HyperTrainFlags, original.MarkingValue), (pk.HyperTrainFlags, pk.MarkingValue));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk)));
        Assert.DoesNotContain(7, await Kept(db));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("legendes.sav", "epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")] // la 8G y mène, puis Ultra-Soleil vers Let's Go
    public async Task PokemonOfLetsGo_ClimbedToGen8_FindsItsCandiesAgain(params string[] path)
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));

        var (back, transfer) = await Travel(db, original, ["lets-go.sav", .. path, "lets-go.sav"]);

        var pk = Assert.IsType<PB7>(back);
        Assert.Equal(TransferMemories.LetsGo, transfer.Kept?.Generation);
        Assert.Equal((120, 40, 200, GameVersion.GP, 3), ((int)pk.AV_ATK, (int)pk.AV_HP, (int)pk.HeightScalar, pk.Version, (int)pk.MetLocation));
        Assert.Equal((original.PID, true), (pk.PID, pk.HT_DEF));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Kept(db));
    }

    [Theory]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav")]
    public async Task PokemonOfY_ThroughGen8_ComesHomeToY_WithItsConsoleAndItsAffection(params string[] path)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu);
        (original.ConsoleRegion, original.Country, original.OriginalTrainerAffection) = (1, 49, 77); // pas la console de Y
        using var db = await Stored(("y.sav", original));
        var (back, _) = await Travel(db, original, ["y.sav", .. path, "y.sav"]);
        Assert.Equal((GameVersion.Y, (ushort)10, (byte)5, original.Ball, original.PID), (back.Version, back.MetLocation, back.MetLevel, back.Ball, back.PID));
        var pk = Assert.IsType<PK6>(back);
        Assert.Equal(((byte)1, (byte)49, (byte)77), (pk.ConsoleRegion, pk.Country, pk.OriginalTrainerAffection)); // la 8G les oublie
    }

    [Fact]
    public void ChangedInGen8_ThenBackInUltraSun_KeepsItsMintItsTrainingAndItsLevel()
    {
        var original = Gen7ToGen6TransferTests.Pokemon(Pikachu);
        var inSword = Arrive<PK8>(original, SwitchSaves.Sword());
        var climbed = MemoryOf(original, inSword);
        (inSword.StatAlignment, inSword.HT_HP, inSword.CurrentLevel) = (Nature.Jolly, true, 45);

        var back = Arrive<PK7>(inSword, UltraSun(), climbed);

        Assert.Equal((Nature.Jolly, true, true, (byte)45), (back.Nature, back.HT_HP, back.HT_ATK, back.CurrentLevel));
    }

    [Fact]
    public void EvolvedInGen7_ComesBackEvolved_WithWhatItGained()
    {
        var pk = Pokemon();
        var arrived = Arrive<PK7>(pk, UltraSun());
        var memory = MemoryOf(pk, arrived);
        (arrived.Species, arrived.Form) = (Raichu, 1); // d'Alola
        arrived.RefreshAbility(0);
        arrived.CurrentLevel = 45;
        arrived.EV_SPE = 80;
        arrived.Nickname = "Pika";
        arrived.SetMoves([85]);

        var back = Arrive<PK8>(arrived, SwitchSaves.Sword(), memory);

        Assert.Equal((Raichu, (byte)1, (byte)45, 80, "Pika", (ushort)85, true), (back.Species, back.Form, back.CurrentLevel, back.EV_SPE, back.Nickname, back.Move1, back.CanGigantamax));
        Assert.Equal((back.PersonalInfo.GetAbilityAtIndex(0), (byte)Ball.Dream), (back.Ability, back.Ball));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon(Snorlax);
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "ultra-soleil.sav");
        var inUltraSun = Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID);
        Assert.Equal((Nature.Timid, (ushort)30001), (inUltraSun.Nature, inUltraSun.MetLocation));
        await arrive(db, inUltraSun, "epee.sav");

        var back = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.Equal((Nature.Modest, true, GameVersion.SW), (back.Nature, back.CanGigantamax, back.Version));
    }
}
