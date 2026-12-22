using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 4e génération (Diamant, Perle, Platine, HeartGold, SoulSilver) vers la 3e (Rubis, Saphir, Émeraude, Rouge
/// Feu, Vert Feuille), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19) : conversion du site
/// (<see cref="Gen4Transfer"/>), tout ce que la 3G sait garder l'est, Zarbi garde sa lettre ; deux souvenirs
/// (<see cref="TransferMemories"/>) : le Pokémon de la 4G, qu'il redevient en y remontant (même après la 2G), et le lieu de
/// capture d'un Pokémon né en 3G, retenu dès sa montée. Vraies sauvegardes de l'utilisateur : <c>perle.sav</c>,
/// <c>heartgold.sav</c> et <c>soulsilver.sav</c> en départ, <c>rouge-feu.sav</c> en arrivée, <c>argent.sav</c> et
/// <c>noir.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen4ToGen3TransferTests
{
    private const ushort Pidgey = 16, Mew = 151, Pichu = 172, Unown = 201, Deoxys = 386;
    private const ushort Tackle = 33, BodySlam = 34, Roost = 355;
    private const int Keen = 51, TangledFeet = 77;

    /// <summary>Objets de la 4e génération : Restes, CT06, Orbe Vie (absent de la 3G), Lettre Herbe.</summary>
    private const int Leftovers = 234, Tm06 = 333, LifeOrb = 270, GrassMail = 137;

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

    /// <summary>
    /// Roucool de Perle, niveau 30, de SACHA, Pieds Confus (ajouté en 4G), Sombre Ball, Ruban de Sinnoh, bonheur 180, Pokérus,
    /// Charge (2 PP Plus) et Atterrissage (355, la première attaque de la 4G).
    /// </summary>
    internal static PK4 Pokemon(ushort species = Pidgey, uint pid = 0x12345679)
    {
        var pk = new PK4
        {
            Species = species,
            Language = (int)LanguageID.French, // avant les noms : il décide de leur alphabet
            PID = pid,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = "SACHA",
            OriginalTrainerGender = 1,
            Version = GameVersion.P,
            Ball = (byte)Ball.Dusk,
            MetLocation = 16,
            MetLevel = 5,
            MetDate = new DateOnly(2008, 5, 6),
            Move1 = Tackle,
            Move2 = Roost,
            Move1_PPUps = 2,
            OriginalTrainerFriendship = 180,
            PokerusStrain = 1,
            PokerusDays = 2,
            ContestCool = 40,
            RibbonChampionSinnoh = true,
            RibbonEffort = true,
            RibbonG3Cool = true,
            RibbonG3CoolSuper = true,
        };
        pk.IV_HP = 20; pk.IV_ATK = 31; pk.IV_DEF = 9; pk.IV_SPE = 17; pk.IV_SPA = 25; pk.IV_SPD = 3;
        pk.EV_ATK = 100; pk.EV_SPD = 60;
        pk.CurrentLevel = 30;
        pk.Gender = EntityGender.GetFromPIDAndRatio(pid, pk.PersonalInfo.Gender); // noté à part en 4G, lu dans le PID en 3G
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, pk.Language, 4);
        pk.Ability = species == Pidgey ? TangledFeet : pk.PersonalInfo.Ability1;
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    private static PK3 Arrive(PKM pk, SaveFile? to = null, TransferMemory? kept = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? FireRed(), pk, out var error, kept: kept);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK3>(arrived);
    }

    /// <summary>Le souvenir que le site écrit quand <paramref name="source"/> devient <paramref name="arrived"/>.</summary>
    internal static TransferMemory MemoryOf(PKM source, PKM arrived) => new()
    {
        Fingerprint = PokemonFingerprint.Of(arrived), Generation = source.Format, Data = BankService.StoredData(source), Nickname = arrived.Nickname,
    };

    // ---------- Paires ----------

    [Fact]
    public void Gen4_LeadsToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new SaveFile[] { Pearl(), SwitchSaves.Old("heartgold.sav"), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, FireRed()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, FireRed())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(FireRed(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3RSBox())); // ni Pokémon Box, ni Colosseum, ni XD
        }
        Assert.Null(SaveSession.PrepareFor(new SAV3RSBox(), Pokemon(), out _));
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    [InlineData("soulsilver.sav")]
    public void RealSave_EveryThirdGenerationSpecies_ArrivesAsItWas(string file)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(file)), file, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(FireRed()), "rouge-feu.sav", out error), error);
        var moved = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK4 { IsEgg: false } pk)
                continue;
            if (pk.Species > 386)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK3>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.ID32, pk.Language), (arrived.Species, arrived.EXP, arrived.ID32, arrived.Language));
            Assert.Equal((pk.Nature, pk.Gender, pk.IsShiny, pk.Form), (arrived.Nature, arrived.Gender, arrived.IsShiny, arrived.Form));
            Assert.Equal((pk.Nickname, pk.OriginalTrainerName, pk.OriginalTrainerGender), (arrived.Nickname, arrived.OriginalTrainerName, arrived.OriginalTrainerGender));
            Assert.Equal((pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPE, pk.IV_SPA, pk.IV_SPD),
                (arrived.IV_HP, arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA, arrived.IV_SPD));
            Assert.Equal((pk.EV_HP, pk.EV_ATK, pk.EV_SPE), (arrived.EV_HP, arrived.EV_ATK, arrived.EV_SPE));
            Assert.True(pk.Species == Unown || pk.PID == arrived.PID);
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 354), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(moved > 0);
    }

    [Fact]
    public void Pidgey_KeepsWhatTheThirdGenerationKnows_ChangesItsAbilityAndBall()
    {
        var pk = Pokemon();
        var arrived = Arrive(pk);

        Assert.Equal((pk.PID, pk.ID32, "SACHA", pk.Nickname, 30), (arrived.PID, arrived.ID32, arrived.OriginalTrainerName, arrived.Nickname, arrived.CurrentLevel));
        Assert.Equal((100, 60, 180, 1, 2, 40), (arrived.EV_ATK, arrived.EV_SPD, arrived.OriginalTrainerFriendship, arrived.PokerusStrain, arrived.PokerusDays, arrived.ContestCool));
        Assert.Equal(Keen, arrived.Ability); // Pieds Confus n'existe qu'en 4G
        Assert.Equal((byte)Ball.Poke, arrived.Ball); // pas de Sombre Ball en 3G
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.True(arrived.RibbonEffort);
        Assert.Equal(2, arrived.RibbonCountG3Cool); // Normal puis Super
        Assert.Equal((GameVersion.FR, 254, 30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange in-game »
        Assert.True(TransferMemories.HasGen4Ribbons(pk));
        pk.RibbonChampionSinnoh = false;
        Assert.False(TransferMemories.HasGen4Ribbons(pk)); // les autres existent en 3G
    }

    [Fact]
    public void Geodude_KeepsTheSecondAbilityTheThirdGenerationHas()
    {
        const ushort geodude = 74;
        const int sturdy = 5;
        var pk = Pokemon(geodude);
        pk.Ability = sturdy;

        Assert.Equal(sturdy, Arrive(pk).Ability);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Unown_KeepsItsLetterNatureAndColour_WithAnotherPid_GetsItsOwnBack(bool shiny)
    {
        for (byte letter = 0; letter < 28; letter++)
        {
            var pk = Pokemon(Unown, shiny ? (uint)((4321 ^ 1234 ^ 0x1234) << 16 | 0x1234) : 0x12345678);
            pk.Form = letter;

            var arrived = Arrive(pk);

            Assert.Equal((letter, pk.Nature, shiny), (arrived.Form, arrived.Nature, arrived.IsShiny));
            Assert.Equal(arrived.PID, Arrive(pk).PID); // annuler puis refaire redonne le même
            var back = Assert.IsType<PK4>(SaveSession.PrepareFor(Pearl(), arrived, out var error, kept: MemoryOf(pk, arrived)));
            Assert.Equal((pk.PID, letter), (back.PID, back.Form));
        }
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("argent.sav")] // par l'étape de la 3G
    public async Task Unown_WithALetterThatDoesNotExist_IsRefused_InsteadOfSearchingForever(string target)
    {
        // La 4G note la forme sur 5 bits (0 à 31) pour 28 lettres : une sauvegarde trafiquée peut en donner une autre.
        for (byte form = 28; form < 32; form++)
        {
            // Les jeux plus récents passent par la même étape.
            foreach (PKM pk in new PKM[] { Pokemon(Unown), Gen5ToGen4TransferTests.Pokemon(Unown), Gen7ToGen6TransferTests.Pokemon(Unown) })
            {
                pk.Form = form;

                var (arrived, error) = await Task.Run(() => (SaveSession.PrepareFor(SwitchSaves.Old(target), pk, out var refusal), refusal))
                    .WaitAsync(TimeSpan.FromSeconds(20)); // la recherche d'un PID ne finissait jamais

                Assert.Null(arrived);
                Assert.Equal("Cette forme n'existe pas dans ce jeu.", error);
            }
        }
    }

    [Fact]
    public void MewAndDeoxys_ObeyInTheThirdGeneration()
    {
        Assert.True(Arrive(Pokemon(Mew)).FatefulEncounter);
        Assert.True(Arrive(Pokemon(Deoxys)).FatefulEncounter);
        Assert.False(Arrive(Pokemon()).FatefulEncounter);
    }

    // ---------- Objet tenu ----------

    [Theory]
    [InlineData(Leftovers)]
    [InlineData(Tm06)]
    public void HeldItemOfTheThirdGeneration_StaysUnderItsOwnNumber(int item)
    {
        var pk = Pokemon();
        pk.HeldItem = item;

        Assert.Equal(ItemConverter.GetItemOld3((ushort)item), Arrive(pk).HeldItem);
    }

    [Fact]
    public void LifeOrb_GoesBackToTheBag_WithdrawalRefusesIt_LetterIsGreyed()
    {
        var (holder, writer) = (Pokemon(), Pokemon(pid: 0x22345679));
        holder.HeldItem = LifeOrb;
        writer.HeldItem = GrassMail;
        var pearl = Pearl();
        pearl.SetBoxSlotAtIndex(holder, 0, 0);
        pearl.SetBoxSlotAtIndex(writer, 0, 1);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(pearl), "perle.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(FireRed()), "rouge-feu.sav", out error), error);
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(LifeOrb);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(LifeOrb, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(LifeOrb));
        Assert.Contains("ne peut pas revenir dans ton sac", session.TransferProblem(0, 1));

        Assert.Null(SaveSession.PrepareFor(FireRed(), holder, out error)); // stockage interne : pas de sac
        Assert.StartsWith("Objet tenu absent de ce jeu : ", error);
    }

    // ---------- Refus ----------

    [Fact]
    public void EggSpikyPichuAndKorean_AreRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        var pichu = Pokemon(Pichu);
        pichu.Form = 1;
        var korean = Pokemon();
        korean.Language = (int)LanguageID.Korean;
        foreach (var (pk, refusal) in new[]
                 { (egg, SaveSession.EggTransferRefusal), (pichu, SaveSession.SpikyPichuRefusal), (korean, SaveSession.Gen4KoreanRefusal) })
        {
            Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error));
            Assert.Equal(refusal, error);
        }
    }

    // ---------- Souvenir de la 4G ----------

    [Fact]
    public void BackIntoGen4_WithItsMemory_IsTheSamePokemon_WithWhatItGainedInGen3()
    {
        var original = Pokemon();
        var inFireRed = Arrive(original);
        var memory = MemoryOf(original, inFireRed);
        inFireRed.EXP += 5_000;
        inFireRed.EV_ATK = 120;
        inFireRed.OriginalTrainerFriendship = 255;
        inFireRed.RibbonArtist = true;
        inFireRed.SetMoves([Tackle, BodySlam]); // Plaquage d'un donneur de capacités de Rouge Feu

        var back = Assert.IsType<PK4>(SaveSession.PrepareFor(Pearl(), inFireRed, out var error, kept: memory));
        Assert.Equal((original.PID, original.Ability, original.Ball, original.MetLocation, original.MetLevel, original.MetDate, original.Version),
            (back.PID, back.Ability, back.Ball, back.MetLocation, back.MetLevel, back.MetDate, back.Version));
        Assert.True(back is { RibbonChampionSinnoh: true, RibbonEffort: true, RibbonArtist: true, RibbonG3CoolSuper: true, RibbonG3CoolHyper: false });
        Assert.Equal((inFireRed.EXP, 120, 255), (back.EXP, back.EV_ATK, back.OriginalTrainerFriendship));
        Assert.Equal([Tackle, BodySlam], back.Moves.Where(m => m != 0)); // Atterrissage ne revient pas

        // A évolué et a été renommé en 3G.
        inFireRed.Species = 17;
        inFireRed.Nickname = "ZZZ";
        back = Assert.IsType<PK4>(SaveSession.PrepareFor(Pearl(), inFireRed, out error, kept: memory));
        Assert.Equal((17, "ZZZ", TangledFeet), (back.Species, back.Nickname, back.Ability));

        // Vers la 5G : par la 4G, puis Poké Fret ; sans souvenir, un Pokémon du Parc des Amis.
        Assert.Equal(GameVersion.P, SaveSession.PrepareFor(SwitchSaves.Old("noir.sav"), inFireRed, out error, kept: memory)!.Version);
        Assert.Equal((55, Keen), SaveSession.PrepareFor(Pearl(), inFireRed, out error) is { } plain ? (plain.MetLocation, plain.Ability) : default);
    }

    [Fact]
    public void PokemonBornInGen3_GetsItsCaptureBack_AndIsLegalAgain()
    {
        // Un vrai Pokémon de Rouge Feu, monté en 4G (Parc des Amis) puis redescendu.
        var original = FireRed().BoxData.OfType<PK3>().First(p => p.Species != 0 && new LegalityAnalysis(p).Valid);
        var inPearl = Assert.IsType<PK4>(SaveSession.PrepareFor(Pearl(), original.Clone(), out var error));
        Assert.Equal(55, inPearl.MetLocation);

        var back = Arrive(inPearl, kept: MemoryOf(original, inPearl));
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version, original.Ball),
            (back.PID, back.MetLocation, back.MetLevel, back.Version, back.Ball));
        Assert.True(new LegalityAnalysis(back).Valid, new LegalityAnalysis(back).Report());

        var without = Arrive(inPearl);
        Assert.Equal((254, original.Version), (without.MetLocation, without.Version)); // le jeu d'origine, lui, reste
    }

    // ---------- Validé dans « Transfert » ----------

    /// <summary>Ouvre une sauvegarde stockée de sacha avec une autre en cible, y envoie ce Pokémon et valide.</summary>
    internal static async Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, string fingerprint)
    {
        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", from), session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", to), session));
        var (box, slot) = (from b in Enumerable.Range(0, session.Save!.BoxCount)
                           from s in Enumerable.Range(0, session.Save.BoxSlotCount)
                           where session.GetSlot(b, s) is { } p && PokemonFingerprint.Of(p) == fingerprint
                           select (b, s)).Single();
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!.Clone();
        await db.Bank().CommitAsync("sacha", session);
        return (arrived, transfer);
    }

    internal static async Task<TestDatabase> Stored(SaveFile pearl, SaveFile fireRed)
    {
        var db = new TestDatabase("sacha");
        foreach (var (file, save) in new[] { ("perle.sav", pearl), ("rouge-feu.sav", fireRed), ("argent.sav", SwitchSaves.Old("argent.sav")), ("rouge.sav", SwitchSaves.Old("rouge.sav")), ("noir.sav", SwitchSaves.Old("noir.sav")) })
            Assert.True((await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        return db;
    }

    internal static async Task<List<int>> Generations(TestDatabase db)
    {
        await using var context = db.NewContext();
        return await context.TransferMemories.Select(m => m.Generation).Order().ToListAsync();
    }

    [Theory]
    [InlineData("perle.sav", 4)]
    [InlineData("noir.sav", 5)]
    public async Task DownToGen2_ThenStraightUp_IsTheGen4PokemonAgain(string last, int format)
    {
        // 4G → 3G → 2G, puis directement vers la 4G ou la 5G : les deux souvenirs s'enchaînent. Zarbi, dont le PID change en 3G.
        var original = Pokemon(Unown, 0x12345678);
        original.Form = 5;
        var pearl = Pearl();
        pearl.SetBoxSlotAtIndex(original, 0, 0);
        using var db = await Stored(pearl, FireRed());

        var (inFireRed, _) = await Send(db, "perle.sav", "rouge-feu.sav", PokemonFingerprint.Of(original));
        Assert.Equal([4], await Generations(db));
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(inFireRed);
            Assert.Equal("Perle", (await context.PokemonOrigins.SingleAsync(o => o.Fingerprint == fingerprint)).GameName);
        }
        var (inSilver, _) = await Send(db, "rouge-feu.sav", "argent.sav", PokemonFingerprint.Of(inFireRed));
        Assert.Equal([4], await Generations(db));

        var (back, transfer) = await Send(db, "argent.sav", last, PokemonFingerprint.Of(inSilver));

        Assert.Equal(4, transfer.Kept?.Generation);
        Assert.Equal((format, GameVersion.P, original.PID, 5), (back.Format, back.Version, back.PID, back.Form));
        Assert.Equal(format == 5 ? [2, 4] : [2], await Generations(db)); // celui de la Game Boy (2026-12-22) ; en 5G, il laisse son lieu de capture de la 4G (2026-12-19)
    }

    [Fact]
    public async Task PokemonBornInGen3_GoesUpAndDownTwice_AlwaysGetsItsCaptureBack()
    {
        var fireRed = FireRed();
        var original = fireRed.BoxData.OfType<PK3>().First(p => p.Species != 0);
        using var db = await Stored(Pearl(), fireRed);
        var fingerprint = PokemonFingerprint.Of(original); // la même en 3G et en 4G

        for (var i = 0; i < 2; i++)
        {
            await Send(db, "rouge-feu.sav", "perle.sav", fingerprint);
            Assert.Equal([3], await Generations(db));
            var (back, _) = await Send(db, "perle.sav", "rouge-feu.sav", fingerprint);
            Assert.Equal((original.MetLocation, original.MetLevel), (back.MetLocation, back.MetLevel));
            Assert.Equal([4], await Generations(db));
        }
    }

    // ---------- Même règle ailleurs ----------

    /// <summary>Sort ce Pokémon du stockage interne vers la première case libre de cette sauvegarde.</summary>
    internal static async Task WithdrawFromStorage(TestDatabase db, PKM pk, string file)
    {
        await using var context = db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), pk, "sacha", DateTime.UtcNow);
        context.BankPokemon.Add(entry);
        await context.SaveChangesAsync();
        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", file), session));
        Assert.True(session.TryWithdraw(entry, -1, -1, out var error), error);
        await db.Bank().CommitAsync("sacha", session);
    }

    /// <summary>Récupère ce Pokémon de la boîte de réception de la GTS dans cette sauvegarde.</summary>
    internal static async Task RetrieveFromGts(TestDatabase db, PKM pk, string file)
    {
        await using var context = db.NewContext();
        var row = new GtsPokemon
        {
            OwnerId = "sacha", Status = GtsStatus.Cancelled, Data = BankService.StoredData(pk), Context = (byte)pk.Context, Extension = pk.Extension,
            Species = pk.Species, Nickname = pk.Nickname, Fingerprint = PokemonFingerprint.Of(pk),
        };
        context.GtsPokemon.Add(row);
        await context.SaveChangesAsync();
        var result = await db.Gts().RetrieveAsync("sacha", row.Id, db.StoredSaveId("sacha", file));
        Assert.True(result.Ok, result.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_IntoFireRed_ThenIntoPearl_IsTheGen4PokemonAgain(bool gts)
    {
        using var db = await Stored(Pearl(), FireRed());
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)RetrieveFromGts : WithdrawFromStorage;
        var original = Pokemon();

        await arrive(db, original, "rouge-feu.sav");
        Assert.Equal([4], await Generations(db));
        var inFireRed = Find<PK3>(db, "rouge-feu.sav", original.PID);
        Assert.Equal(Keen, inFireRed.Ability);

        await arrive(db, inFireRed, "perle.sav");
        Assert.Empty(await Generations(db));
        var back = Find<PK4>(db, "perle.sav", original.PID);
        Assert.Equal((TangledFeet, original.MetLocation, true), (back.Ability, back.MetLocation, back.RibbonChampionSinnoh));
    }

    private static T Find<T>(TestDatabase db, string file, uint pid) where T : PKM
    {
        Assert.True(SaveUtil.TryGetSaveFile(db.StoredData(db.StoredSaveId("sacha", file)), out var sav));
        return Assert.IsType<T>(Assert.Single(sav!.BoxData, p => p.PID == pid));
    }
}
