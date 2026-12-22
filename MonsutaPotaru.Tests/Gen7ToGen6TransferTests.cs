using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Soleil, Lune, Ultra-Soleil, Ultra-Lune, Let's Go) vers la 6e (X, Y, Rubis Oméga, Saphir
/// Alpha), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : conversion du site (<see cref="Gen7Transfer"/>),
/// formes de la 7G et Pokémon chinois refusés, entraînement ultime (IV à 31), cristal Z qui disparaît, bonbons de Let's Go
/// gardés ; le Pokémon de la 7G rendu au retour, même après la 5G (<see cref="TransferMemories"/>). Vraies sauvegardes de
/// l'utilisateur : <c>ultra-soleil.sav</c> en départ, <c>y.sav</c> et <c>rubis-omega.sav</c> en arrivée, <c>noire-2.sav</c> pour
/// la suite ; Let's Go, Épée et Écarlate fabriquées.
/// </summary>
public sealed class Gen7ToGen6TransferTests
{
    private const ushort Pidgey = 16, Raticate = 20, Pikachu = 25, Raichu = 26, Meowth = 52, Persian = 53, Gengar = 94, Golbat = 42,
        Arceus = 493, Greninja = 658, Vivillon = 666, Zygarde = 718;
    private const ushort Tackle = 33, SmartStrike = 684;
    private const int KeenEye = 51, CursedBody = 130, Levitate = 26;
    private const int Leftovers = 234, ElectricSeed = 881, NormaliumHeld = 776, FairiumHeld = 793;

    private static SaveFile UltraSun() => SwitchSaves.UltraSun();

    private static SaveFile Y() => SwitchSaves.Y();

    private static SaveFile OmegaRuby() => SwitchSaves.OmegaRuby();

    /// <summary>
    /// Pokémon d'Ultra-Soleil, niveau 30, de « Ghalhyus », surnommé : nature Modeste, Ultra Ball des Ultra-Chimères, ruban de Champion
    /// d'Alola et de Sinnoh, marquages rond bleu et cœur rose, entraînement ultime en Attaque et en Vitesse, Charge (2 PP Plus) et
    /// Estocorne (attaque de la 7G, 1 PP Plus).
    /// </summary>
    internal static PK7 Pokemon(ushort species = Pidgey, uint pid = 0x123456F9, int slot = 0, byte form = 0)
    {
        var pk = new PK7
        {
            Species = species,
            Form = form,
            Language = (int)LanguageID.French,
            EncryptionConstant = 0x87654321,
            PID = pid,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = "Ghalhyus",
            Version = GameVersion.US,
            Ball = (byte)Ball.Beast,
            MetLocation = 10,
            MetLevel = 5,
            MetDate = new DateOnly(2018, 5, 6),
            Nature = Nature.Modest,
            OriginalTrainerFriendship = 180,
            ContestCool = 40,
            RibbonChampionSinnoh = true,
            RibbonChampionAlola = true,
            IsNicknamed = true,
            Nickname = "Abcdefghijkl",
            ConsoleRegion = 2,
            Country = 77,
        };
        pk.SetMarking(0, MarkingColor.Blue);
        pk.SetMarking(3, MarkingColor.Pink);
        (pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD) = (20, 4, 9, 17, 25, 3);
        (pk.HT_ATK, pk.HT_SPE) = (true, true);
        (pk.EV_ATK, pk.EV_SPD) = (100, 60);
        Finish(pk, slot);
        return pk;
    }

    /// <summary>Pokémon de Let's Go, Pikachu : 120 bonbons en Attaque, 40 en PV, entraînement ultime en Défense, Poing Boost… sans EV.</summary>
    internal static PB7 LetsGoPokemon(ushort species = Pidgey, uint pid = 0x223456F9)
    {
        var pk = new PB7
        {
            Species = species,
            Language = (int)LanguageID.French,
            EncryptionConstant = 0x77654321,
            PID = pid,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = "Ghalhyus",
            Version = GameVersion.GP,
            Ball = (byte)Ball.Poke,
            MetLocation = 3,
            MetLevel = 5,
            MetDate = new DateOnly(2018, 12, 6),
            Nature = Nature.Modest,
            OriginalTrainerFriendship = 180,
            AV_ATK = 120,
            AV_HP = 40,
            HeightScalar = 200,
            WeightScalar = 90,
        };
        (pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD) = (20, 4, 9, 17, 25, 3);
        pk.HT_DEF = true;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, pk.Language, 7);
        Finish(pk, 0);
        return pk;
    }

    private static void Finish(PKM pk, int slot)
    {
        (pk.Move1, pk.Move2, pk.Move1_PPUps, pk.Move2_PPUps) = (Tackle, pk is PB7 ? (ushort)0 : SmartStrike, 2, pk is PB7 ? 0 : 1);
        pk.CurrentLevel = 30;
        pk.Gender = pk.PersonalInfo.IsDualGender ? (byte)0 : pk.PersonalInfo.FixedGender();
        pk.RefreshAbility(slot);
        pk.HealPP();
        pk.ResetPartyStats();
        pk.RefreshChecksum();
    }

    private static TransferMemory MemoryOf(PKM source, PKM arrived) => new()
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

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    private static int[] Evs(PKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE];

    // ---------- Paires ----------

    [Fact]
    public void Gen7AndLetsGo_LeadToSixthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Y(), OmegaRuby() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    public void RealUltraSun_EverySixthGenerationPokemon_ArrivesAsItWas_AndComesBackIdentical(string to)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(UltraSun()), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Old(to)), to, out error), error);
        int moved = 0, species = 0, forms = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK7 { IsEgg: false } pk || session.IsLocked(box, slot))
                continue;
            if (pk.Species > 721)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                species++;
                continue;
            }
            if (pk.Form == 1 && pk.Species is Meowth or 88 or Raticate or 50) // d'Alola
            {
                Assert.Equal("Cette forme n'existe pas dans ce jeu.", session.TransferProblem(box, slot));
                forms++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK6>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.Form, pk.PID, pk.EncryptionConstant, pk.ID32, pk.EXP, pk.Nature, pk.Gender, pk.IsShiny, pk.Nickname, pk.OriginalTrainerName),
                (arrived.Species, arrived.Form, arrived.PID, arrived.EncryptionConstant, arrived.ID32, arrived.EXP, arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Nickname, arrived.OriginalTrainerName));
            Assert.Equal(Ivs(pk).Concat(Evs(pk)), Ivs(arrived).Concat(Evs(arrived)));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 621), arrived.Moves.Where(m => m != 0));
            Assert.True(arrived.ChecksumValid);

            // Retour : identique octet pour octet, aux attaques et à l'objet près (posés par le transfert).
            var back = TransferMemories.RestoreGen7(arrived, MemoryOf(pk, arrived));
            var (before, after) = (WithoutMoves(pk), WithoutMoves(back));
            Assert.Equal("", string.Join(" ", Enumerable.Range(8, before.Length - 8).Where(i => before[i] != after[i]).Select(i => $"{pk.Species} 0x{i:X2} {before[i]}->{after[i]}")));
            moved++;
        }
        Assert.True(moved > 35 && species > 5 && forms > 2, $"{moved} passés, {species} espèces et {forms} formes refusées");

        static byte[] WithoutMoves(PKM pk)
        {
            var copy = pk.Clone();
            copy.HeldItem = 0;
            copy.SetMoves([]);
            (copy.Move1_PPUps, copy.Move2_PPUps, copy.Move3_PPUps, copy.Move4_PPUps) = (0, 0, 0, 0);
            copy.HealPP();
            copy.RefreshChecksum();
            return BankService.StoredData(copy);
        }
    }

    [Fact]
    public void Pidgey_KeepsWhatTheSixthGenerationKnows()
    {
        var pk = Pokemon();
        var arrived = Arrive<PK6>(pk, Y());

        Assert.Equal((Pidgey, pk.PID, pk.EncryptionConstant, pk.EXP, Nature.Modest, KeenEye, "Abcdefghijkl", "Ghalhyus", 180),
            (arrived.Species, arrived.PID, arrived.EncryptionConstant, arrived.EXP, arrived.Nature, arrived.Ability, arrived.Nickname, arrived.OriginalTrainerName, arrived.OriginalTrainerFriendship));
        Assert.Equal((GameVersion.Y, 30001, 30, (byte)Ball.Poke, (byte)40, true), // reçu par échange, au niveau actuel
            (arrived.Version, arrived.MetLocation, arrived.MetLevel, arrived.Ball, arrived.ContestCool, arrived.RibbonChampionSinnoh));
        Assert.Equal(0b1001, arrived.MarkingValue); // rond et cœur, sans leurs couleurs
        Assert.Equal((0, 0, GroundTileType.None), ((int)arrived.TrainingBag, (int)arrived.TrainingBagHits, arrived.GroundTile)); // octets de la 7G
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal([0, 100, 0, 0, 60, 0], Evs(arrived));
    }

    [Fact]
    public void HyperTraining_BecomesRealPerfectIvs_AndComesBack()
    {
        var pk = Pokemon();
        var arrived = Arrive<PK6>(pk, Y());
        Assert.Equal([20, 31, 9, 25, 3, 31], Ivs(arrived));

        var back = Arrive<PK7>(arrived, UltraSun(), MemoryOf(pk, arrived));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(back));
        Assert.Equal((true, true, false), (back.HT_ATK, back.HT_SPE, back.HT_HP));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AbilityOfGen7_BecomesTheOneInTheSamePlace_AndComesBack(int slot)
    {
        var pk = Pokemon(Gengar, slot: slot);
        Assert.Equal(CursedBody, pk.Ability);
        var arrived = Arrive<PK6>(pk, Y());
        Assert.Equal((Levitate, pk.AbilityNumber), (arrived.Ability, arrived.AbilityNumber));
        Assert.Equal(CursedBody, Arrive<PK7>(arrived, UltraSun(), MemoryOf(pk, arrived)).Ability);
    }

    [Theory]
    [InlineData(Meowth, 1, false)] // d'Alola
    [InlineData(Raticate, 2, false)] // Dominant
    [InlineData(Pikachu, 1, false)] // casquette : le numéro du Pikachu Rockeur de la 6G
    [InlineData(Pikachu, 7, false)]
    [InlineData(Greninja, 1, false)] // Synergie
    [InlineData(Zygarde, 1, false)] // 10 %
    [InlineData(Zygarde, 3, false)] // 50 %, Rassemblement
    [InlineData(Vivillon, 5, true)]
    [InlineData(201, 27, true)] // Zarbi « ? »
    public void FormOfGen7_IsGreyed_OlderFormsArrive(ushort species, byte form, bool arrives)
    {
        foreach (var target in new[] { Y(), OmegaRuby() })
        {
            if (arrives)
                Assert.Equal(form, Arrive<PK6>(Pokemon(species, form: form), target).Form);
            else
                Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: form), target));
        }
    }

    [Fact]
    public void AlolanOrPartner_OfLetsGo_IsGreyedToo()
    {
        foreach (var (species, form) in new (ushort, byte)[] { (Meowth, 1), (Pikachu, 8), (133, 1) })
        {
            var pk = LetsGoPokemon(species);
            pk.Form = form;
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(pk, Y()));
        }
    }

    [Fact]
    public void EggOrChinese_IsRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg, Y()));
        foreach (var language in new[] { LanguageID.ChineseS, LanguageID.ChineseT })
        {
            var chinese = Pokemon();
            chinese.Language = (int)language;
            Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese, Y()));
        }
    }

    // ---------- Objets tenus ----------

    /// <summary>Ce Pokémon dans la première case d'Ultra-Soleil, ouverte avec cette cible.</summary>
    private static SaveSession Open(PKM pk, SaveFile target)
    {
        var source = UltraSun();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible.sav", out error), error);
        return session;
    }

    private static List<(InventoryType, int, int)> Bag(SaveFile sav) =>
        [.. sav.Inventory.Pouches.SelectMany(p => p.Items.Where(i => i.Count > 0).Select(i => (p.Type, i.Index, i.Count)))];

    [Fact]
    public void Leftovers_Stay_SeedGoesBackToTheBag_ZCrystalDisappears()
    {
        foreach (var (item, arrived, returned) in new[] { (Leftovers, Leftovers, 0), (ElectricSeed, 0, ElectricSeed), (NormaliumHeld, 0, 0) })
        {
            var pk = Pokemon();
            pk.SetMoves([Tackle]);
            pk.HeldItem = item;
            var session = Open(pk, Y());
            var bag = Bag(session.Save!);

            Assert.Null(session.TransferProblem(0, 0));
            Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

            var transfer = Assert.Single(session.Target!.Transfers);
            Assert.Equal((arrived, returned), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
            if (returned == 0)
                Assert.Equal(bag, Bag(session.Save!)); // rien ne s'ajoute : l'original du cristal y est déjà
            Assert.True(session.UndoTransfer(transfer));
            Assert.Equal(item, session.GetSlot(0, 0)!.HeldItem);
            Assert.Equal(bag, Bag(session.Save!));
        }
    }

    [Fact]
    public void ZCrystal_DisappearsTowardsTheOtherGenerationsToo_ButStaysInTheSeventh()
    {
        foreach (var target in new[] { SwitchSaves.Sword(), SwitchSaves.Scarlet(), SwitchSaves.LetsGo() })
        {
            var pk = Pokemon(Pikachu);
            pk.HeldItem = NormaliumHeld;
            Assert.Equal(0, Arrive<PKM>(pk, target).HeldItem);
            Assert.True(Open(pk, target).TryTransfer(0, 0, -1, -1, out var error), error);
        }
        var held = Pokemon();
        held.HeldItem = NormaliumHeld;
        Assert.Equal(NormaliumHeld, Arrive<PK7>(held, SwitchSaves.Sun()).HeldItem);
        held.HeldItem = 921; // Solgazélite, d'Ultra-Soleil seulement
        Assert.Equal(0, Arrive<PK7>(held, SwitchSaves.Sun()).HeldItem);
        Assert.Equal(921, held.HeldItem); // l'original n'est pas touché
    }

    [Fact]
    public void FairyArceus_IsNormalWithoutItsCrystal()
    {
        var pk = Pokemon(Arceus, form: 17);
        pk.HeldItem = FairiumHeld;
        Assert.Equal((0, 0), Arrive<PK6>(pk, Y()) is var arrived ? (arrived.HeldItem, arrived.Form) : default);
    }

    // ---------- Let's Go ----------

    [Fact]
    public void LetsGo_ArrivesWithoutEvs_AndGetsItsCandiesBack()
    {
        var pk = LetsGoPokemon();
        var arrived = Arrive<PK6>(pk, Y());
        var y = (SAV6)Y();
        Assert.Equal((pk.PID, pk.EncryptionConstant, pk.EXP, Nature.Modest, pk.Ability, GameVersion.Y, 30001, pk.Nickname, "Ghalhyus"),
            (arrived.PID, arrived.EncryptionConstant, arrived.EXP, arrived.Nature, arrived.Ability, arrived.Version, arrived.MetLocation, arrived.Nickname, arrived.OriginalTrainerName));
        Assert.Equal([0, 0, 0, 0, 0, 0], Evs(arrived));
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(arrived));
        Assert.Equal((y.ConsoleRegion, y.Country), (arrived.ConsoleRegion, arrived.Country));

        arrived.EV_ATK = 100;
        arrived.CurrentLevel = 40;
        var back = Arrive<PB7>(arrived, SwitchSaves.LetsGo(), MemoryOf(pk, arrived));
        Assert.Equal((120, 40, 200, true, GameVersion.GP, 3, 40), (back.AV_ATK, back.AV_HP, back.HeightScalar, back.HT_DEF, back.Version, back.MetLocation, back.CurrentLevel));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(back));
        Assert.Equal([0, 100, 0, 0, 0, 0], Evs(back)); // gagnés dans Y (2026-12-22)
    }

    [Fact]
    public void LetsGo_EvolvedInGen6_ComesBackEvolved_OrIsRefusedIfLetsGoDoesNotKnowIt()
    {
        var pk = LetsGoPokemon(Meowth);
        var arrived = Arrive<PK6>(pk, Y());
        arrived.Species = Persian;
        var back = Arrive<PB7>(arrived, SwitchSaves.LetsGo(), MemoryOf(pk, arrived));
        Assert.Equal((Persian, 120, "Persian"), (back.Species, back.AV_ATK, back.Nickname));

        pk = LetsGoPokemon(Golbat);
        arrived = Arrive<PK6>(pk, Y());
        arrived.Species = 169; // Nostenfer
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.LetsGo(), arrived, out var error, kept: MemoryOf(pk, arrived)));
        Assert.Equal(SaveSession.SpeciesAbsentRefusal, error);
    }

    // ---------- Souvenirs ----------

    internal static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var (file, save) in new[]
                 {
                     ("ultra-soleil.sav", UltraSun()), ("lets-go.sav", SwitchSaves.LetsGo("Lili", 777)), ("y.sav", Y()), ("rubis-omega.sav", OmegaRuby()),
                     ("noire-2.sav", SwitchSaves.Black2()), ("perle.sav", SwitchSaves.Old("perle.sav")), ("epee.sav", SwitchSaves.Sword("Nabil", 778)),
                 })
        {
            foreach (var (_, pokemon) in added.Where(a => a.File == file))
                save.SetBoxSlotAtIndex(pokemon, 0, 0);
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    /// <summary>Le Pokémon passe par ces sauvegardes, l'une après l'autre ; celui de la dernière, et son dernier transfert.</summary>
    internal static async Task<(PKM Arrived, PendingTransfer Transfer)> Travel(TestDatabase db, PKM pk, params string[] path)
    {
        (PKM Arrived, PendingTransfer Transfer) last = (pk, null!);
        for (var i = 1; i < path.Length; i++)
            last = await Gen4ToGen3TransferTests.Send(db, path[i - 1], path[i], PokemonFingerprint.Of(last.Arrived));
        return last;
    }

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    [InlineData("y.sav", "noire-2.sav", "rubis-omega.sav")]
    public async Task DownStepByStep_ThenStraightUp_IsTheGen7PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));

        var (back, transfer) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Ghalhyus", "Abcdefghijkl", true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName, pk.Nickname, pk.RibbonChampionAlola));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.Equal((original.HyperTrainFlags, original.MarkingValue), (pk.HyperTrainFlags, pk.MarkingValue));
        Assert.DoesNotContain(7, await Gen4ToGen3TransferTests.Generations(db));

        // Redescendu : toujours né en 7G pour la 6G.
        var (again, _) = await Travel(db, back, "ultra-soleil.sav", "y.sav");
        Assert.Equal((30001, GameVersion.Y, 31), (again.MetLocation, again.Version, again.IV_ATK));
    }

    [Fact]
    public async Task GoingFurther_IntoSword_IsTheGen7PokemonThatGoesUp()
    {
        var original = Pokemon(Pikachu);
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inSword, _) = await Travel(db, original, "ultra-soleil.sav", "y.sav", "epee.sav");
        Assert.Equal((GameVersion.US, (byte)Ball.Beast, 4), (inSword.Version, inSword.Ball, inSword.IV_ATK));
        Assert.Contains(7, await Gen4ToGen3TransferTests.Generations(db)); // retenu en montant, pour son retour en 7G (2026-12-21)
    }

    [Fact]
    public async Task LetsGo_ThroughYAndUltraSun_KeepsItsTraining_AndWaitsForItsCandies()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));

        var (inUltraSun, transfer) = await Travel(db, original, "lets-go.sav", "y.sav", "ultra-soleil.sav");
        var pk7 = Assert.IsType<PK7>(inUltraSun);
        Assert.Equal((TransferMemories.LetsGo, true), (transfer.Kept?.Generation, pk7.HT_DEF));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(pk7));

        // Redescendu : la 6G lui redonne 31 en Défense ; les deux souvenirs de la 7G attendent ensemble.
        var (inY, _) = await Travel(db, inUltraSun, "ultra-soleil.sav", "y.sav");
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(inY));
        Assert.Superset(new HashSet<int> { 7, TransferMemories.LetsGo }, (await Gen4ToGen3TransferTests.Generations(db)).ToHashSet());

        var (home, _) = await Travel(db, inY, "y.sav", "lets-go.sav");
        var pb7 = Assert.IsType<PB7>(home);
        Assert.Equal((120, 40, GameVersion.GP, 3), (pb7.AV_ATK, pb7.AV_HP, pb7.Version, pb7.MetLocation));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Theory]
    [InlineData("y.sav", "ultra-soleil.sav")] // Ultra-Soleil → Let's Go, sans repasser par la 6G
    [InlineData("y.sav", "noire-2.sav")]
    [InlineData("rubis-omega.sav")]
    public async Task LetsGo_ComesBackFromAnywhere_WithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var (home, _) = await Travel(db, original, ["lets-go.sav", .. path, "lets-go.sav"]);
        var pb7 = Assert.IsType<PB7>(home);
        Assert.Equal((120, 40, true, GameVersion.GP, original.PID), (pb7.AV_ATK, pb7.AV_HP, pb7.HT_DEF, pb7.Version, pb7.PID));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task LetsGo_ThroughY_IntoSword_IsTheLetsGoPokemon_WithItsNewEvs()
    {
        var original = LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));
        var (inSword, _) = await Travel(db, original, "lets-go.sav", "y.sav", "epee.sav");
        Assert.Equal((GameVersion.GP, 3, 4), (inSword.Version, inSword.MetLocation, inSword.IV_ATK));
        Assert.Contains(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db)); // ses bonbons l'attendent (2026-12-21)
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)] // allé dans Let's Go avant cette mémoire : ce que Let's Go garde
    public async Task PokemonOfY_ThroughLetsGo_ComesBackWithItsEvsAndItsOrigin(bool remembered)
    {
        var original = Gen6ToGen5TransferTests.Pokemon();
        using var db = await Stored(("y.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "y.sav", "lets-go.sav");
        if (!remembered)
        {
            await using var context = db.NewContext();
            await context.TransferMemories.ExecuteDeleteAsync();
        }

        var (back, _) = await Travel(db, inLetsGo, "lets-go.sav", "y.sav");

        var pk = Assert.IsType<PK6>(back);
        Assert.Equal((GameVersion.Y, 10, 5, remembered ? (byte)Ball.Dream : (byte)Ball.Poke, original.PID, original.Ability), (pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.PID, pk.Ability));
        Assert.Equal((Ivs(original), Evs(original)) is var (ivs, evs) ? [.. ivs, .. evs] : [], Ivs(pk).Concat(Evs(pk)));
        Assert.Equal(remembered ? (40, 77) : (0, 0), (pk.ContestCool, pk.OriginalTrainerAffection));
    }

    [Fact]
    public async Task LetsGo_SecondTripToY_FindsTheEvsOfTheFirst()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var (inY, _) = await Travel(db, original, "lets-go.sav", "y.sav");
        await using (var context = db.NewContext())
        {
            var row = await context.StoredSaves.SingleAsync(s => s.FileName == "y.sav");
            Assert.True(SaveUtil.TryGetSaveFile(row.Data.ToArray(), out var y, "y.sav"));
            var index = Enumerable.Range(0, y!.SlotCount).Single(i => y.GetBoxSlotAtIndex(i).PID == original.PID);
            var trained = y.GetBoxSlotAtIndex(index);
            trained.EV_SPE = 90; // joué dans Y
            y.SetBoxSlotAtIndex(trained, index);
            row.Data = SwitchSaves.File(y);
            await context.SaveChangesAsync();
        }
        var (again, _) = await Travel(db, inY, "y.sav", "lets-go.sav", "y.sav");
        Assert.Equal([0, 0, 0, 0, 0, 90], Evs(again));
        Assert.Equal([20, 4, 31, 25, 3, 17], Ivs(again));
    }

    [Fact]
    public async Task PokemonOfUltraSun_ThroughLetsGoAndY_IsItselfAgain()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (back, _) = await Travel(db, original, "ultra-soleil.sav", "lets-go.sav", "y.sav", "ultra-soleil.sav");
        var pk = Assert.IsType<PK7>(back);
        Assert.Equal((GameVersion.US, (byte)Ball.Beast, 10, true, true), (pk.Version, pk.Ball, pk.MetLocation, pk.RibbonChampionAlola, pk.HT_ATK));
        Assert.Equal(Ivs(original), Ivs(pk));
    }

    [Theory]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    [InlineData("ultra-soleil.sav", "y.sav")] // en X / Y, le costume attend encore
    [InlineData("noire-2.sav", "ultra-soleil.sav")]
    [InlineData("y.sav", "ultra-soleil.sav", "y.sav", "noire-2.sav")]
    public async Task CosplayPikachu_PutsItsCostumeBack_AfterGen7(params string[] path)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        using var db = await Stored(("rubis-omega.sav", original));

        var (back, _) = await Travel(db, original, ["rubis-omega.sav", .. path, "rubis-omega.sav"]);

        Assert.Equal((Pikachu, (byte)3, original.PID), (back.Species, back.Form, back.PID));
        Assert.DoesNotContain(6, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task PokemonBornInGen6_ComesBackAsItWas_AndLegal()
    {
        // Les vrais Pokémon de Y montent dans Ultra-Soleil et redescendent : légaux, au même lieu de capture.
        using var db = await Stored();
        var y = Y();
        var tested = 0;
        foreach (var original in y.BoxData.OfType<PK6>().Where(p => p.Species != 0 && !p.IsEgg).Take(6).ToList())
        {
            var (back, transfer) = await Travel(db, original, "y.sav", "ultra-soleil.sav", "y.sav");
            var pk = Assert.IsType<PK6>(back);
            Assert.Equal(6, transfer.Kept?.Generation);
            Assert.Equal((original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.HandlingTrainerMemory),
                (pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.HandlingTrainerMemory));
            Assert.Equal(new LegalityAnalysis(original).Valid, new LegalityAnalysis(pk).Valid);
            tested++;
        }
        Assert.Equal(6, tested);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        original.HeldItem = NormaliumHeld;
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "y.sav");
        var inY = Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID);
        Assert.Equal((0, 31), (inY.HeldItem, inY.IV_ATK));
        await arrive(db, inY, "ultra-soleil.sav");

        var back = Assert.IsType<PK7>(Gen5ToGen4TransferTests.Find(db, "ultra-soleil.sav", original.PID));
        Assert.Equal((4, true, (byte)Ball.Beast), (back.IV_ATK, back.HT_ATK, back.Ball));
    }

    [Fact]
    public void EvolvedInGen6_ComesBackEvolved_WithWhatItGained()
    {
        var pk = Pokemon(Pikachu);
        var arrived = Arrive<PK6>(pk, Y());
        arrived.Species = Raichu;
        arrived.CurrentLevel = 45;
        arrived.EV_SPE = 80;
        arrived.Nickname = "Pika";
        arrived.SetMoves([85]);

        var back = Arrive<PK7>(arrived, UltraSun(), MemoryOf(pk, Arrive<PK6>(pk, Y())));

        Assert.Equal((Raichu, (byte)0, 45, 80, "Pika", (ushort)85, (byte)Ball.Beast), (back.Species, back.Form, back.CurrentLevel, back.EV_SPE, back.Nickname, back.Move1, back.Ball));
    }
}
