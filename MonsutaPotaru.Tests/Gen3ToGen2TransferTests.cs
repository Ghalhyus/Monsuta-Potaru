using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 3e génération (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille) vers la 2e (Or, Argent, Cristal),
/// qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-18) : conversion du site (<see cref="Gen3Transfer"/>), DV
/// tirés des IV et ajustés pour garder chromatique, lettre de Zarbi et sexe, expérience de stats = EV², attaques de la 3G
/// oubliées, objet traduit ou rendu au sac de la 3G ; le Pokémon de la 3G est retenu par le site
/// (<see cref="Gen3Memories"/>) et redevient lui-même en quittant la 2G. Vraies sauvegardes de l'utilisateur :
/// <c>rouge-feu.sav</c> et <c>vert-feuille.sav</c> en départ, <c>argent.sav</c> en arrivée, <c>noir.sav</c>
/// pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen3ToGen2TransferTests
{
    private const ushort Snorlax = 143, Cyndaquil = 155, Unown = 201;
    private const ushort Tackle = 33, Toxic = 92, ShadowBall = 247, Overheat = 315;
    private const ushort TrainerId = 4321, SecretId = 1234;

    /// <summary>Objets au numéro de la 4e génération et suivantes : Restes, Baie Oran, Bandeau Choix, CT06 (Toxik).</summary>
    private const int Leftovers = 234, OranBerry = 155, ChoiceBand = 220;

    private static int Gen2Item(int item) => ItemConverter.GetItemOld2((ushort)item);

    private static int Gen3Item(int item) => ItemConverter.GetItemOld3((ushort)item);

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    /// <summary>
    /// Un Pokémon de Rouge Feu, niveau 30, de « SACHA » (ID 4321, ID secret 1234), français, Super Ball, lieu 101, IV et EV
    /// variés, Charge et Surchauffe (3G), Charge avec 2 PP Plus, du <paramref name="pid"/> donné.
    /// </summary>
    private static PK3 Pokemon(ushort species = Snorlax, uint pid = 0x12345678, int language = (int)LanguageID.French)
    {
        var pk = new PK3
        {
            Species = species,
            PID = pid,
            Language = language, // avant les noms : il décide de leur alphabet
            TID16 = TrainerId,
            SID16 = SecretId,
            OriginalTrainerName = language == (int)LanguageID.Japanese ? "サトシ" : "SACHA",
            Version = GameVersion.FR,
            Ball = (byte)Ball.Great,
            MetLocation = 101,
            MetLevel = 20,
            Move1 = Tackle,
            Move2 = Overheat,
            Move1_PPUps = 2,
            EV_HP = 10,
            EV_ATK = 255,
            EV_DEF = 0,
            EV_SPE = 100,
            EV_SPA = 4,
            EV_SPD = 60,
            OriginalTrainerFriendship = 180,
        };
        pk.SetIVs([20, 31, 9, 17, 25, 3]);
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, language, 3);
        pk.RefreshChecksum();
        pk.HealPP();
        return pk;
    }

    /// <summary>Un PID chromatique pour SACHA dont l'octet bas donne le sexe (<paramref name="low"/> &lt; 31 : femelle à 87,5 % de mâles).</summary>
    private static uint ShinyPid(ushort low) => (uint)((TrainerId ^ SecretId ^ low) << 16 | low);

    [Fact]
    public void OnlyThirdGenerationMoves_LearnsItsLastLevelUpMoves_NotTheMoveOfTheTruncatedNumber()
    {
        // Surchauffe (315) sur un octet donnait 59 : Ronflex arrivait avec Blizzard, qu'il n'a jamais appris
        var pk = Pokemon();
        pk.SetMoves([Overheat]);

        var arrived = Arrive(pk);

        // Amnésie, Boul'Armure, Cognobidon et Coup d'Boule : ses quatre dernières attaques par niveau d'Argent, au niveau 30
        Assert.Equal<ushort>([29, 111, 133, 187], [.. arrived.Moves.Order()]);
        Assert.Equal((0, 0, 0, 0), (arrived.Move1_PPUps, arrived.Move2_PPUps, arrived.Move3_PPUps, arrived.Move4_PPUps));
    }

    private static PK2 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Silver(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK2>(arrived);
    }

    // ---------- Paires ----------

    [Fact]
    public void Gen3_LeadsToSecondGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new SaveFile[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS))); // aucun jeu de la 3G en coréen
        }
        Assert.False(GenerationTransfer.CanTransfer(new SAV3XD(), Silver())); // ni Colosseum, ni XD, ni Pokémon Box au départ
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("vert-feuille.sav")] // rubis.sav n'a de Pokémon que dans son équipe, qui ne passe pas par « Transfert »
    public void RealSave_EverySecondGenerationSpecies_ArrivesInSilver(string file)
    {
        // Les espèces de la 2G passent : identité, expérience, apparence (chromatique, sexe, Zarbi) gardées, DV au plus
        // près des IV, expérience de stats = EV², attaques de la 3G oubliées ; les autres sont grisées.
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(file)), file, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        var moved = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK3 { IsEgg: false } pk)
                continue;
            if (pk.Species > 251)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), error);
            var arrived = Assert.IsType<PK2>(session.Target!.GetSlot(session.Target.Transfers[^1].Box, session.Target.Transfers[^1].Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            Assert.Equal(pk.IsShiny, arrived.IsShiny);
            Assert.Equal(pk.Species == Unown ? pk.Form : 0, arrived.Form);
            Assert.Equal(pk.EV_ATK * pk.EV_ATK, arrived.EV_ATK);
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 251), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(moved > 0);
    }

    [Fact]
    public void Snorlax_KeepsItsIdentity_DvsFromIvs_StatExperienceFromEvs_ForgetsOverheat()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);

        Assert.Equal((Snorlax, pk.EXP, TrainerId, "SACHA", "RONFLEX"), (arrived.Species, arrived.EXP, arrived.TID16, arrived.OriginalTrainerName, arrived.Nickname));
        Assert.Equal(pk.Gender, arrived.Gender);
        Assert.False(arrived.IsShiny);
        // IV ÷ 2 : Attaque 15, Défense 4, Vitesse 8, Spécial (Attaque Spéciale) 12, sauf si le sexe demande une autre Attaque.
        Assert.Equal((4, 8, 12), (arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPC));
        Assert.Equal((100, 65_025, 0, 10_000, 3_600), (arrived.EV_HP, arrived.EV_ATK, arrived.EV_DEF, arrived.EV_SPE, arrived.EV_SPC));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal(180, arrived.CurrentFriendship);
    }

    [Fact]
    public void PokemonFromGen2_GetsItsVeryDvsBack()
    {
        // Un Pokémon monté de la 2G a IV = DV × 2 + 1 : il retrouve exactement ses DV, chromatique compris.
        var original = new PK2 { Species = Snorlax, DV16 = 0xAAAA, OriginalTrainerName = "SACHA", TID16 = TrainerId, Move1 = Tackle };
        original.CurrentLevel = 30;
        Assert.True(original.IsShiny);
        var inFireRed = SaveSession.PrepareFor(FireRed(), original, out var error);
        Assert.True(inFireRed is not null, error);

        Assert.Equal(original.DV16, Arrive(inFireRed).DV16);
    }

    [Fact]
    public void ShinyFemaleCyndaquil_StaysShiny_TheGen2CannotKeepHerFemale()
    {
        // En 2G, une espèce à 87,5 % de mâles n'a pas de femelle chromatique : le chromatique passe avant le sexe.
        var pk = Pokemon(Cyndaquil, ShinyPid(0x10));
        Assert.True(pk.IsShiny);
        Assert.Equal(1, pk.Gender);

        var arrived = Arrive(pk);

        Assert.True(arrived.IsShiny);
        Assert.Equal(0, arrived.Gender);
    }

    [Fact]
    public void Unown_KeepsItsLetter_ExceptTheTwoAddedByTheThirdGeneration()
    {
        for (var letter = 0; letter < 28; letter++)
        {
            var pid = 0u;
            while (EntityPID.GetUnownForm3(pid) != letter)
                pid += 0x01010101;
            var pk = Pokemon(Unown, pid);
            if (letter < 26)
            {
                Assert.Equal(letter, Arrive(pk).Form);
                continue;
            }
            Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error)); // « ! » et « ? »
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", error);
        }
    }

    [Fact]
    public void Gen2Rules_ForShinyAndUnownLetter_AreThoseOfPkhex()
    {
        var probe = new PK2 { Species = Unown };
        for (var dvs = 0; dvs <= ushort.MaxValue; dvs += 7)
        {
            probe.DV16 = (ushort)dvs;
            Assert.Equal(probe.Form, Gen3Transfer.UnownLetter(dvs >> 12, dvs >> 8 & 15, dvs >> 4 & 15, dvs & 15));
        }
    }

    // ---------- Objet tenu ----------

    [Theory]
    [InlineData(Leftovers, Leftovers)]
    [InlineData(OranBerry, OranBerry)] // la « Baie » d'Or / Argent / Cristal
    public void HeldItemOfTheSecondGeneration_StaysOnIt(int item, int expected)
    {
        var pk = Pokemon();
        pk.HeldItem = Gen3Item(item);

        Assert.Equal(Gen2Item(expected), Arrive(pk).HeldItem);
    }

    [Fact]
    public void HeldTm_BecomesTheSecondGenerationTmOfTheSameMove()
    {
        var pk = Pokemon();
        pk.HeldItem = Gen3Item(333); // CT06 (Toxik) en 3G et en 2G
        var toxic = Arrive(pk);
        Assert.Equal("CT06", GameInfo.GetStrings("fr").GetItemStrings(EntityContext.Gen2)[toxic.HeldItem]);

        pk.HeldItem = Gen3Item(330); // CT03 de la 3G (Vibraqua) : aucune CT de la 2G ne l'apprend, refusé faute de sac
        Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error));
        Assert.StartsWith("Objet tenu absent de ce jeu", error);
    }

    [Fact]
    public void ChoiceBand_GoesBackToTheBagOfTheThirdGeneration()
    {
        var holder = Pokemon();
        holder.HeldItem = Gen3Item(ChoiceBand);
        var fireRed = FireRed();
        fireRed.SetBoxSlotAtIndex(holder, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(fireRed), "rouge-feu.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(ChoiceBand);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(ChoiceBand, transfer.ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(ChoiceBand));
        Assert.Equal(0, session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem);
    }

    [Fact]
    public void Letter_IsRefused()
    {
        var pk = Pokemon();
        pk.HeldItem = 121; // Lettre Orange, numéro de la 3G
        Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);
    }

    // ---------- Refus ----------

    [Fact]
    public void EggJapaneseOrKorean_IsRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Null(SaveSession.PrepareFor(Silver(), egg, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);

        foreach (var (pk, target) in new (PKM, SaveFile)[]
                 { (Pokemon(language: (int)LanguageID.Japanese), Silver()), (Pokemon(), new SAV2(LanguageID.Japanese, GameVersion.C)), (Pokemon(), new SAV2(LanguageID.Korean, GameVersion.GS)) })
        {
            Assert.Null(SaveSession.PrepareFor(target, pk, out error));
            Assert.Equal(SaveSession.Gen3RegionRefusal, error);
        }
        Assert.Equal("サトシ", Arrive(Pokemon(language: (int)LanguageID.Japanese), new SAV2(LanguageID.Japanese, GameVersion.C)).OriginalTrainerName);
    }

    // ---------- Souvenir de la 3G ----------

    [Fact]
    public void BackIntoGen3_WithItsMemory_IsTheSamePokemon_WithWhatItGainedInGen2()
    {
        var original = Pokemon();
        original.RibbonChampionG3 = true;
        var inSilver = Arrive(original);
        var memory = Gen3Memories.Of(original, inSilver);
        inSilver.EXP += 5_000; // a gagné des niveaux en 2G
        inSilver.SetMoves([Tackle, ShadowBall]);
        inSilver.CurrentFriendship = 255;

        var back = Assert.IsType<PK3>(SaveSession.PrepareFor(FireRed(), inSilver, out var error, gen3: memory));
        Assert.Equal((original.PID, original.SID16, original.Ball, original.MetLocation, original.Version, original.Language),
            (back.PID, back.SID16, back.Ball, back.MetLocation, back.Version, back.Language));
        Assert.Equal(original.IV32, back.IV32);
        Assert.Equal((original.EV_ATK, original.EV_SPD), (back.EV_ATK, back.EV_SPD));
        Assert.True(back.RibbonChampionG3);
        Assert.Equal((inSilver.EXP, 255), (back.EXP, back.OriginalTrainerFriendship));
        Assert.Equal([Tackle, ShadowBall], back.Moves.Where(m => m != 0));
        Assert.Equal("RONFLEX", back.Nickname);
        Assert.False(back.IsNicknamed);

        // Renommé en 2G : son nouveau surnom le suit.
        inSilver.Nickname = "ZZZ";
        Assert.Equal("ZZZ", SaveSession.PrepareFor(FireRed(), inSilver, out _, gen3: memory)!.Nickname);

        // Vers la 5G : par la 3G, comme un Pokémon de la 3G (Parc des Amis puis Poké Transfer).
        var black = SaveSession.PrepareFor(SwitchSaves.Old("noir.sav"), inSilver, out error, gen3: memory);
        Assert.True(black is not null, error);
        Assert.Equal((original.PID, original.IV_ATK), (black.PID, black.IV_ATK));

        // Sans souvenir : la conversion de la 2G (nouveau PID).
        Assert.NotEqual(original.PID, SaveSession.PrepareFor(FireRed(), inSilver, out _)!.PID);
    }

    private static byte[] FireRedWithSnorlax()
    {
        var fireRed = FireRed();
        fireRed.SetBoxSlotAtIndex(Pokemon(), 0, 0);
        return SwitchSaves.File(fireRed);
    }

    [Fact]
    public async Task Commit_IntoSilver_RemembersTheGen3Pokemon_AndItsGame_ThenBack_ItIsItselfAgain()
    {
        using var db = new TestDatabase("sacha");
        var fireRed = await db.OpenStoredAsync("sacha", "rouge-feu.sav", FireRedWithSnorlax());
        Assert.True((await db.StoredSaves().AddAsync("sacha", "argent.sav", SwitchSaves.File(Silver()))).Ok);
        var silverId = db.StoredSaveId("sacha", "argent.sav");
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", silverId, fireRed));
        Assert.True(fireRed.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(fireRed.Target!.Transfers);
        var inSilver = fireRed.Target.GetSlot(transfer.Box, transfer.Slot)!;
        var fingerprint = PokemonFingerprint.Of(inSilver);
        await db.Bank().CommitAsync("sacha", fireRed);

        await using (var context = db.NewContext())
        {
            var memory = await context.Gen3Memories.SingleAsync();
            Assert.Equal((fingerprint, Pokemon().PID), (memory.Fingerprint, new PK3(memory.Data).PID));
            // Le site sait d'où il vient : la sauvegarde d'Argent ne prend pas sa place.
            Assert.Equal("Rouge Feu", (await context.PokemonOrigins.SingleAsync(o => o.Fingerprint == fingerprint)).GameName);
        }

        var silver = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", silverId, silver));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", "rouge-feu.sav"), silver));
        var (box, slot) = (from b in Enumerable.Range(0, silver.Save!.BoxCount)
                           from s in Enumerable.Range(0, silver.Save.BoxSlotCount)
                           where silver.GetSlot(b, s) is { } p && PokemonFingerprint.Of(p) == fingerprint
                           select (b, s)).Single();
        Assert.True(silver.TryTransfer(box, slot, -1, -1, out error), error);
        var back = Assert.Single(silver.Target!.Transfers);
        Assert.NotNull(back.Restored3);
        Assert.Equal(Pokemon().PID, silver.Target.GetSlot(back.Box, back.Slot)!.PID);
        await db.Bank().CommitAsync("sacha", silver);

        await using (var context = db.NewContext())
            Assert.Empty(await context.Gen3Memories.ToListAsync());
    }
}
