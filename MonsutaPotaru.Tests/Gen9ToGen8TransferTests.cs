using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes
/// Arceus), comme par Pokémon HOME (choix de l'utilisateur, 2026-12-21) : Pokémon légal à l'arrivée, formes absentes refusées,
/// Dialga et Palkia Originels normaux, CT tenue rendue au sac ; le Pokémon de la 9G rendu au retour, et celui de la 8G retenu dès
/// sa montée (<see cref="Gen9Transfer"/>, <see cref="TransferMemories"/>). Et les seize espèces dont Légendes Arceus n'a que la
/// forme de Hisui, refusées à tort jusque-là. Sauvegardes fabriquées (<see cref="SwitchSaves"/>), sauf Ultra-Soleil.
/// </summary>
public sealed class Gen9ToGen8TransferTests
{
    private const ushort Growlithe = 58, Voltorb = 100, Tauros = 128, Eevee = 133, Wooper = 194, Pikachu = 25, Raichu = 26, Gallade = 475, Dialga = 483,
        Palkia = 484, Giratina = 487, Arceus = 493, Basculin = 550, Zorua = 570, Sprigatito = 906, Magikarp = 129;
    private const ushort Tackle = 33, ThunderShock = 84, TeraBlast = 851;
    private const int Leftovers = 234, FistPlate = 303, Tm001 = 328, AdamantCrystal = 1777;
    private const int Sharpness = 292, Steadfast = 80;

    private static SaveFile Gen8(string game) => game switch
    {
        "Épée" => SwitchSaves.Sword("Nabil", 778),
        "Bouclier" => SwitchSaves.Sword("Nabil", 778, GameVersion.SH),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond("Lucas", 780),
        "Perle Scintillante" => SwitchSaves.BrilliantDiamond("Lucas", 780, GameVersion.SP),
        _ => SwitchSaves.Arceus("Rei", 779),
    };

    /// <summary>
    /// Pokémon d'Écarlate de « Ghalhyus », niveau 30, surnommé : type Téracristal changé en Spectre, nature Modeste changée en Timide
    /// par une menthe, Rêve Ball, ruban Maître de Paldea, entraînement ultime en Attaque, EV, Charge et Téra Explosion.
    /// </summary>
    internal static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen8ToGen7TransferTests.Fill(new PK9
    {
        Version = GameVersion.SL,
        Ball = (byte)Ball.Dream,
        TeraTypeOriginal = MoveType.Electric,
        TeraTypeOverride = MoveType.Ghost,
        ObedienceLevel = 5,
        Scale = 200,
        RibbonChampionPaldea = true,
    }, species, pid, form, TeraBlast);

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

    // ---------- Espèces dont Légendes Arceus n'a que la forme de Hisui (bug corrigé le 2026-12-21) ----------

    [Theory]
    [InlineData(Growlithe, 1)]
    [InlineData(Voltorb, 1)]
    [InlineData(Zorua, 1)]
    [InlineData(Basculin, 2)]
    public void HisuiOnlySpecies_GoIntoLegendsArceus_FromStorageAndFromScarlet(ushort species, byte form)
    {
        var arceus = Gen8("Légendes Arceus");
        Assert.Equal((species, form), (Arrive<PA8>(Gen8ToGen7TransferTests.Legends(species, form: form), arceus).Species, form));
        var fromScarlet = Arrive<PA8>(Pokemon(species, form: form), arceus);
        Assert.Equal((species, form), (fromScarlet.Species, fromScarlet.Form));
    }

    [Fact]
    public void KantoGrowlithe_IntoLegendsArceus_IsRefusedForItsForm_AndAbsentSpeciesForItself()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Growlithe), Gen8("Légendes Arceus")));
        Assert.Equal("Cette espèce n'existe pas dans ce jeu.", Refusal(Pokemon(Tauros), Gen8("Légendes Arceus")));
    }

    // ---------- Paires ----------

    [Theory]
    [InlineData("Épée")]
    [InlineData("Bouclier")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Perle Scintillante")]
    [InlineData("Légendes Arceus")]
    public void ScarletAndViolet_LeadToTheEighthGeneration_LikeHome_AndBack(string game)
    {
        var target = Gen8(game);
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Contains(target.Version, GenerationTransfer.TargetVersions(source));
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.CanTransfer(target, source));
            Assert.False(GenerationTransfer.ArrivesIllegal(source, target)); // le vrai HOME le fait
        }
        Assert.False(GenerationTransfer.CanTransfer(SwitchSaves.Scarlet(), SwitchSaves.Old("rouge-feu.sav"))); // pas encore plus bas que la 4G
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Légendes Arceus")]
    public void CaughtInScarlet_ArrivesLegal_WithItsTrackerItsIdentityAndItsMint(string game)
    {
        foreach (var species in new[] { Pikachu, Eevee, Gallade })
        {
            var scarlet = SwitchSaves.Scarlet();
            var original = SwitchSaves.Legal(scarlet, species);
            original.StatAlignment = Nature.Timid;
            var target = Gen8(game);

            target.SetBoxSlotAtIndex(Arrive<PKM>(original, target), 0, 0);

            var arrived = target.GetBoxSlotAtIndex(0, 0);
            Assert.Empty(SwitchSaves.Illegalities(arrived));
            Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
            Assert.Equal((original.PID, original.EncryptionConstant, original.Nature, Nature.Timid, original.EXP, original.OriginalTrainerName),
                (arrived.PID, arrived.EncryptionConstant, arrived.Nature, arrived.StatAlignment, arrived.EXP, arrived.OriginalTrainerName));
            Assert.Equal(Gen8ToGen7TransferTests.Ivs(original), Gen8ToGen7TransferTests.Ivs(arrived));
        }
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Légendes Arceus")]
    public void MovesOfTheGameStay_TheOthersAreForgotten(string game)
    {
        var arrived = Arrive<PKM>(Pokemon(), Gen8(game));
        Assert.Equal((Tackle, (ushort)0, 2), (arrived.Move1, arrived.Move2, arrived.Move1_PPUps));
        var onlyTeraBlast = Pokemon();
        onlyTeraBlast.SetMoves([TeraBlast]);
        var relearnt = Arrive<PKM>(onlyTeraBlast, Gen8(game));
        Assert.NotEqual(0, relearnt.Move1);
        Assert.DoesNotContain(TeraBlast, relearnt.Moves);
    }

    [Fact]
    public void AbilityAbsentFromTheGame_BecomesTheOneOfTheSameSlot()
    {
        var pk = Pokemon(Gallade);
        (pk.Ability, pk.AbilityNumber) = (Sharpness, 2);
        foreach (var game in new[] { "Épée", "Diamant Étincelant", "Légendes Arceus" })
        {
            var arrived = Arrive<PKM>(pk, Gen8(game));
            Assert.Equal((Steadfast, 2), (arrived.Ability, arrived.AbilityNumber));
        }
    }

    [Fact]
    public void HisuiBall_IsAPokeBallInSword_AndStaysElsewhere()
    {
        var pk = Pokemon();
        pk.Ball = (byte)Ball.LAUltra;
        Assert.Equal((byte)Ball.Poke, Arrive<PK8>(pk, Gen8("Épée")).Ball);
        Assert.Equal((byte)Ball.LAUltra, Arrive<PB8>(pk, Gen8("Diamant Étincelant")).Ball);
        Assert.Equal((byte)Ball.LAUltra, Arrive<PA8>(pk, Gen8("Légendes Arceus")).Ball);
    }

    [Fact]
    public void EggsAndFormsOfPaldeaAreRefused()
    {
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg, Gen8("Épée")));
        foreach (var game in new[] { "Épée", "Diamant Étincelant" })
        {
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Wooper, form: 1), Gen8(game)));
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Tauros, form: 1), Gen8(game)));
            Assert.Equal("Cette espèce n'existe pas dans ce jeu.", Refusal(Pokemon(Sprigatito), Gen8(game)));
        }
    }

    [Theory]
    [InlineData(Dialga)]
    [InlineData(Palkia)]
    public void OriginDragons_AreNormalOutsideLegendsArceus(ushort species)
    {
        foreach (var game in new[] { "Épée", "Diamant Étincelant" })
        {
            Assert.Equal(0, Arrive<PKM>(Pokemon(species, form: 1), Gen8(game)).Form);
            Assert.Equal(0, Arrive<PKM>(Gen8ToGen7TransferTests.Legends(species, form: 1), Gen8(game)).Form);
        }
        Assert.Equal(1, Arrive<PA8>(Pokemon(species, form: 1), Gen8("Légendes Arceus")).Form);
        Assert.Equal(0, Arrive<PK9>(Gen8ToGen7TransferTests.Legends(species, form: 1), SwitchSaves.Scarlet()).Form); // sans son cristal
    }

    [Fact]
    public void ArceusKeepsTheTypeOfItsPlate_AndGiratinaLosesItsOriginWithoutItsCore()
    {
        var arceus = Pokemon(Arceus, form: 1);
        arceus.HeldItem = FistPlate;
        var inDiamond = Arrive<PB8>(arceus, Gen8("Diamant Étincelant"));
        Assert.Equal((1, FistPlate), (inDiamond.Form, inDiamond.HeldItem));

        var giratina = Arrive<PB8>(Pokemon(Giratina, form: 1), Gen8("Diamant Étincelant"));
        Assert.Equal(0, giratina.Form);
        Assert.True(((IPersonalAbility12H)giratina.PersonalInfo).GetIndexOfAbility(giratina.Ability) >= 0);
    }

    // ---------- Objet tenu ----------

    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (var i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.Open(1, 1, SwitchSaves.File(source), "depart", out var error), error);
        Assert.True(session.OpenTarget(2, 1, SwitchSaves.File(target), "arrivee", out error), error);
        return session;
    }

    private static T Holding<T>(T pk, int item) where T : PKM
    {
        pk.HeldItem = item;
        pk.RefreshChecksum();
        return pk;
    }

    [Fact]
    public void Transfer_KeepsAKnownItem_AndGivesTheOthersBackToTheBag()
    {
        var session = OpenPair(SwitchSaves.Scarlet(), Gen8("Diamant Étincelant"), Holding(Pokemon(), Leftovers), Holding(Pokemon(pid: 0x623456F9), Tm001),
            Holding(Pokemon(Dialga, 0x723456F9, 1), AdamantCrystal));

        Assert.True(session.TryTransfer(0, 0, -1, 0, out var error), error);
        Assert.True(session.TryTransfer(0, 1, -1, 0, out error), error);

        var transfers = session.Target!.Transfers;
        Assert.Equal((0, Leftovers), (transfers[0].ReturnedItem, session.Target.GetSlot(0, 0)!.HeldItem));
        // La CT001 d'Écarlate (Bélier) n'est pas la CT01 de Diamant Étincelant (Mitra-Poing), sous le même numéro.
        Assert.Equal((Tm001, 0), (transfers[1].ReturnedItem, session.Target.GetSlot(0, 1)!.HeldItem));
        Assert.Equal(1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(SaveBag.BagKey(session.Save!, Tm001)));
        Assert.True(session.UndoTransfer(transfers[1]));
        Assert.Equal(Tm001, session.GetSlot(0, 1)!.HeldItem);
    }

    [Fact]
    public void Transfer_IntoLegendsArceus_GivesEveryItemBack()
    {
        var session = OpenPair(SwitchSaves.Scarlet(), Gen8("Légendes Arceus"), Holding(Pokemon(), Leftovers));
        Assert.True(session.TryTransfer(0, 0, -1, 0, out var error), error);
        Assert.Equal((Leftovers, 0), (session.Target!.Transfers[0].ReturnedItem, session.Target.GetSlot(0, 0)!.HeldItem));
    }

    [Fact]
    public void MachineHeldInBrilliantDiamond_DoesNotBecomeAnotherOneInScarlet()
    {
        var session = OpenPair(Gen8("Diamant Étincelant"), SwitchSaves.Scarlet(), Holding(Gen8ToGen7TransferTests.Diamond(), Tm001));
        Assert.True(session.TryTransfer(0, 0, -1, 0, out var error), error);
        Assert.Equal((Tm001, 0), (session.Target!.Transfers[0].ReturnedItem, session.Target.GetSlot(0, 0)!.HeldItem));
    }

    [Theory]
    [InlineData("perle.sav", "ecarlate.sav", Tm001, true)] // Mitra-Poing en 4G, Bélier en 9G
    [InlineData("ecarlate.sav", "perle.sav", Tm001, true)]
    [InlineData("rouge-feu.sav", "ecarlate.sav", 289, true)] // la CT01 de la 3G, sous son numéro
    [InlineData("perle.sav", "diamant.sav", 337, true)] // CT10 : Puissance Cachée, Rengorgement
    [InlineData("perle.sav", "diamant.sav", Tm001, false)] // CT01 : Mitra-Poing dans les deux
    [InlineData("rouge-feu.sav", "diamant.sav", 298, true)] // la CT10 de la 3G
    [InlineData("rouge-feu.sav", "diamant.sav", 289, false)]
    [InlineData("rouge-feu.sav", "perle.sav", 289, false)]
    public void HeldMachine_NeverChangesItsMove(string from, string to, int item, bool returned)
    {
        SaveFile Save(string file) => file switch { "ecarlate.sav" => SwitchSaves.Scarlet(), "diamant.sav" => Gen8("Diamant Étincelant"), _ => SwitchSaves.Old(file) };
        var source = Save(from);
        var pk = source is SAV9SV ? Pokemon() : source.BoxData.First(p => p.Species is not 0 && !p.IsEgg).Clone();
        pk.Species = Pikachu; // présent partout
        pk.RefreshAbility(0);
        source.SetBoxSlotAtIndex(Holding(pk, item), 0, 0);
        var session = new SaveSession();
        Assert.True(session.Open(1, 1, SwitchSaves.File(source), from, out var error), error);
        Assert.True(session.OpenTarget(2, 1, SwitchSaves.File(Save(to)), to, out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var national = SaveBag.HeldItem(transfer.Original);
        Assert.Equal(returned ? (national, 0) : (0, national), (transfer.ReturnedItem, session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem));
    }

    // ---------- Sauvegarde d'exemple et vraies sauvegardes ----------

    /// <summary>
    /// Écarlate avec des Pokémon légaux qui couvrent les cas de la 9G → 8G, dans l'ordre : Pikachu au type Téracristal changé, Évoli
    /// tenant des Restes, Gallame à la menthe et à l'Incisif de la 9G, Magicarpe tenant une CT, Axoloto de Paldea, Poussacha, Caninos de
    /// Hisui et Dialga Originel tenant son cristal (venus de Légendes Arceus).
    /// </summary>
    internal static SaveFile ScarletSample()
    {
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        var arceus = Gen8("Légendes Arceus");
        PKM FromHisui(ushort species, byte form) => Arrive<PK9>(SwitchSaves.Legal(arceus, species, form), scarlet);
        var pikachu = (PK9)SwitchSaves.Legal(scarlet, Pikachu);
        pikachu.TeraTypeOverride = MoveType.Ghost;
        var gallade = SwitchSaves.Legal(scarlet, Gallade);
        gallade.StatAlignment = Nature.Jolly;
        gallade.RefreshAbility(1); // Incisif
        var dialga = FromHisui(Dialga, 0);
        (dialga.Form, dialga.HeldItem) = (1, AdamantCrystal);
        PKM[] pokemon = [pikachu, Holding(SwitchSaves.Legal(scarlet, Eevee), Leftovers), gallade, Holding(SwitchSaves.Legal(scarlet, Magikarp), Tm001),
            SwitchSaves.Legal(scarlet, Wooper, 1), SwitchSaves.Legal(scarlet, Sprigatito), FromHisui(Growlithe, 1), dialga];
        for (var slot = 0; slot < pokemon.Length; slot++)
            scarlet.SetBoxSlotAtIndex(pokemon[slot], 0, slot);
        return scarlet;
    }

    [Theory]
    [InlineData("Épée", new[] { 4, 5, 6 })]
    [InlineData("Diamant Étincelant", new[] { 4, 5, 6 })]
    [InlineData("Légendes Arceus", new[] { 4, 5 })] // il a le Caninos de Hisui
    public void ScarletSample_IsLegal_AndGreysWhatTheGameLacks(string game, int[] refused)
    {
        var scarlet = ScarletSample();
        var session = OpenPair(scarlet, Gen8(game));
        var slots = Enumerable.Range(0, 8).ToList();
        Assert.All(slots, i => Assert.Empty(SwitchSaves.Illegalities(scarlet.GetBoxSlotAtIndex(0, i))));
        Assert.Equal(refused, slots.Where(i => session.TransferProblem(0, i) is not null));
        foreach (var slot in slots.Except(refused))
        {
            Assert.True(session.TryTransfer(0, slot, 0, slot, out var error), error);
            Assert.Empty(SwitchSaves.Illegalities(session.Target!.GetSlot(0, slot)!));
        }
    }

    /// <summary>Tout ce que le Pokémon est, sans ce qu'un voyage change toujours : traceur HOME, dernier dresseur, attaques, PP et objet.</summary>
    internal static List<string> Identity(PKM pk)
    {
        string[] moving = ["Tracker", "HandlingTrainer", "CurrentHandler", "CurrentFriendship", "Move", "HeldItem", "SpriteItem", "Checksum", "FileName", "IsUntraded", "Data", "Stat_", "PartyStats", "HeightScalar"];
        return [.. pk.GetType().GetProperties().Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && (p.PropertyType.IsPrimitive || p.PropertyType.IsEnum || p.PropertyType == typeof(string)))
            .Where(p => !moving.Any(m => p.Name.StartsWith(m, StringComparison.Ordinal))).Select(p => $"{p.Name}={p.GetValue(pk)}").Order(StringComparer.Ordinal)];
    }

    [Fact]
    public void RealPokemonOfSword_ThroughScarlet_ComeBackIdentical()
    {
        var sword = SwitchSaves.Old("epee.sav");
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        var travelled = 0;
        foreach (var pk in sword.BoxData.Where(p => p.Species != 0 && !p.IsEgg).ToList())
        {
            var leaving = Holding(pk.Clone(), 0);
            if (SaveSession.PrepareFor(scarlet, leaving, out _) is not { } climbed)
                continue; // espèce absente d'Écarlate
            scarlet.SetBoxSlotAtIndex(climbed, 0, 0);
            var inScarlet = scarlet.GetBoxSlotAtIndex(0, 0);
            sword.SetBoxSlotAtIndex(Arrive<PK8>(inScarlet, sword, Gen8ToGen7TransferTests.MemoryOf(leaving, inScarlet)), 0, 0);
            Assert.Equal(Identity(leaving), Identity(sword.GetBoxSlotAtIndex(0, 0)));
            travelled++;
        }
        Assert.True(travelled >= 10, $"{travelled} Pokémon d'epee.sav vont dans Écarlate.");
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Légendes Arceus")]
    public void PokemonCaughtInScarlet_ThroughEveryGame_ComeBackIdentical(string game)
    {
        var (scarlet, target, legal) = (SwitchSaves.Scarlet("Menzi", 781), Gen8(game), 0);
        foreach (var species in new ushort[] { Pikachu, Eevee, Gallade, 92, 215, 280, 443, 447, 453 })
        {
            var original = (PK9)SwitchSaves.Legal(scarlet, species);
            target.SetBoxSlotAtIndex(Arrive<PKM>(original, target), 0, 0);
            var there = target.GetBoxSlotAtIndex(0, 0);
            Assert.Empty(SwitchSaves.Illegalities(there));
            scarlet.SetBoxSlotAtIndex(Arrive<PK9>(there, scarlet, Gen8ToGen7TransferTests.MemoryOf(original, there)), 0, 0);
            var back = (PK9)scarlet.GetBoxSlotAtIndex(0, 0);
            // HOME remplace la taille cachée par celle que le jeu montre : sans cela, PKHeX le juge illégal (vu dans le navigateur, 2026-12-21).
            Assert.Equal((original.Scale, original.Scale), (back.Scale, back.HeightScalar));
            Assert.Equal(Identity(original), Identity(back));
            if (there.Moves.SequenceEqual(original.Moves)) // une attaque oubliée peut suffire à le rendre illégal
            {
                Assert.Empty(SwitchSaves.Illegalities(back));
                legal++;
            }
        }
        Assert.NotEqual(0, legal);
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("diamant.sav")]
    [InlineData("legendes.sav")]
    [InlineData("epee.sav", "legendes.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")] // de la 7G droit en 9G
    [InlineData("diamant.sav", "ultra-soleil.sav", "epee.sav")]
    [InlineData("epee.sav", "y.sav")]
    public async Task Down_ThenUp_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("ecarlate.sav", original));

        var (back, transfer) = await Gen8ToGen7TransferTests.Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        var pk = Assert.IsType<PK9>(back);
        Assert.Equal(9, transfer.Kept?.Generation);
        Assert.Equal((MoveType.Electric, MoveType.Ghost, (byte)5, (byte)200, true), (pk.TeraTypeOriginal, pk.TeraTypeOverride, pk.ObedienceLevel, pk.Scale, pk.RibbonChampionPaldea));
        Assert.Equal((original.PID, Nature.Modest, Nature.Timid, (byte)Ball.Dream, (ushort)10, GameVersion.SL, "Abcdefghijkl"),
            (pk.PID, pk.Nature, pk.StatAlignment, pk.Ball, pk.MetLocation, pk.Version, pk.Nickname));
        Assert.Equal(Gen8ToGen7TransferTests.Ivs(original).Concat(Gen8ToGen7TransferTests.Evs(original)), Gen8ToGen7TransferTests.Ivs(pk).Concat(Gen8ToGen7TransferTests.Evs(pk)));
        Assert.Equal(original.HyperTrainFlags, pk.HyperTrainFlags);
        Assert.DoesNotContain(9, await Gen8ToGen7TransferTests.Kept(db));
    }

    [Fact]
    public async Task FromSword_ClimbedToScarlet_ComesBackAsItWas_GigantamaxIncluded()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("epee.sav", original));

        var (back, transfer) = await Gen8ToGen7TransferTests.Travel(db, original, "epee.sav", "ecarlate.sav", "epee.sav");

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal(8, transfer.Kept?.Generation);
        Assert.Equal((true, (byte)7, (ushort)10, GameVersion.SW, Nature.Modest, Nature.Timid, 0xABCDEFul),
            (pk.CanGigantamax, pk.DynamaxLevel, pk.MetLocation, pk.Version, pk.Nature, pk.StatAlignment, pk.Tracker));
        Assert.Equal([9], await Gen8ToGen7TransferTests.Kept(db)); // celui de la 8G a servi
    }

    [Fact]
    public async Task FromLegendsArceus_ClimbedToScarlet_FindsItsEffortLevelsAgain()
    {
        var original = Gen8ToGen7TransferTests.Legends();
        using var db = await Gen8ToGen7TransferTests.Stored(("legendes.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, "legendes.sav", "ecarlate.sav", "legendes.sav");
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)3, (byte)Ball.LAGreat), (pk.IsAlpha, pk.GV_ATK, pk.GV_HP, pk.Ball));
    }

    /// <summary>
    /// Le niveau Dynamax et le facteur Gigamax reviennent toujours dans Épée / Bouclier, quels que soient les jeux traversés (choix de
    /// l'utilisateur, 2026-12-21) : le site retient le Pokémon de chaque jeu de la 8G.
    /// </summary>
    [Theory]
    [InlineData("legendes.sav")]
    [InlineData("diamant.sav")]
    [InlineData("legendes.sav", "diamant.sav")]
    [InlineData("ecarlate.sav", "legendes.sav")]
    [InlineData("ecarlate.sav", "legendes.sav", "ecarlate.sav")]
    [InlineData("legendes.sav", "ultra-soleil.sav")]
    [InlineData("legendes.sav", "ultra-soleil.sav", "ecarlate.sav")]
    [InlineData("diamant.sav", "y.sav", "legendes.sav")]
    [InlineData("ultra-soleil.sav", "legendes.sav")]
    public async Task FromSword_ThroughOtherGames_FindsItsDynamaxLevelAgain(params string[] path)
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("epee.sav", original));

        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, Nature.Timid, (byte)Ball.Dream, GameVersion.SW, (ushort)10, "Abcdefghijkl"),
            (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.StatAlignment, pk.Ball, pk.Version, pk.MetLocation, pk.Nickname));
        Assert.Equal(original.HyperTrainFlags, pk.HyperTrainFlags);
        Assert.DoesNotContain(8, await Gen8ToGen7TransferTests.Kept(db)); // revenu dans Épée : son souvenir a servi
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("ecarlate.sav", "epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    public async Task FromLegendsArceus_ThroughSword_FindsItsEffortLevelsAndItsBallAgain(params string[] path)
    {
        var original = Gen8ToGen7TransferTests.Legends();
        using var db = await Gen8ToGen7TransferTests.Stored(("legendes.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, ["legendes.sav", .. path, "legendes.sav"]);
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)3, (byte)Ball.LAGreat), (pk.IsAlpha, pk.GV_ATK, pk.GV_HP, pk.Ball));
    }

    [Fact]
    public async Task ChangedInLegendsArceus_ThenBackInSword_KeepsWhatItGained()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Gen8ToGen7TransferTests.Stored(("epee.sav", original));
        var (inHisui, _) = await Gen8ToGen7TransferTests.Travel(db, original, "epee.sav", "legendes.sav");
        var memory = Gen8ToGen7TransferTests.MemoryOf(original, inHisui);
        (inHisui.StatAlignment, inHisui.CurrentLevel, inHisui.Species, inHisui.Nickname) = (Nature.Jolly, 45, Raichu, "Pika");
        inHisui.RefreshAbility(0);

        var back = Arrive<PK8>(inHisui, Gen8("Épée"), memory);

        Assert.Equal((Raichu, (byte)45, Nature.Modest, Nature.Jolly, "Pika", (byte)7), (back.Species, back.CurrentLevel, back.Nature, back.StatAlignment, back.Nickname, back.DynamaxLevel));
    }

    [Theory]
    [InlineData("Légendes Arceus")]
    [InlineData("Diamant Étincelant")]
    public void RealPokemonOfSword_ThroughAnotherGen8Game_ComeBackIdentical_AndStayLegal(string game)
    {
        var (sword, there) = (SwitchSaves.Old("epee.sav"), Gen8(game));
        var travelled = 0;
        foreach (var pk in sword.BoxData.Where(p => p.Species != 0 && !p.IsEgg).ToList())
        {
            var leaving = Holding(pk.Clone(), 0);
            if (SaveSession.PrepareFor(there, leaving, out _) is not { } arrived)
                continue; // espèce absente de ce jeu
            there.SetBoxSlotAtIndex(arrived, 0, 0);
            var visitor = there.GetBoxSlotAtIndex(0, 0);
            sword.SetBoxSlotAtIndex(Arrive<PK8>(visitor, sword, Gen8ToGen7TransferTests.MemoryOf(leaving, visitor)), 0, 0);
            var back = sword.GetBoxSlotAtIndex(0, 0);
            Assert.Equal(Identity(leaving), Identity(back));
            if (SwitchSaves.Illegalities(leaving).Count == 0 && visitor.Moves.Order().SequenceEqual(leaving.Moves.Order()))
                Assert.Empty(SwitchSaves.Illegalities(back)); // un Pokémon de raid à 0 de niveau Dynamax ne le serait pas
            travelled++;
        }
        Assert.True(travelled >= 10, $"{travelled} Pokémon d'epee.sav vont dans {game}.");
    }

    [Fact]
    public async Task ThroughSwordThenLegendsArceus_KeepsWhatOnlySwordHadLost()
    {
        // Vu dans le navigateur (2026-12-21) : parti du souvenir d'Épée, il arrivait dans Légendes Arceus avec la Poké Ball et le talent d'Épée.
        var original = Pokemon();
        original.Ball = (byte)Ball.LAOrigin;
        using var db = await Gen8ToGen7TransferTests.Stored(("ecarlate.sav", original));
        var (inHisui, _) = await Gen8ToGen7TransferTests.Travel(db, original, "ecarlate.sav", "epee.sav", "ecarlate.sav", "legendes.sav");
        Assert.Equal((byte)Ball.LAOrigin, Assert.IsType<PA8>(inHisui).Ball);
    }

    [Fact]
    public async Task PokemonOfUltraSun_ThroughScarletAndSword_ComesHomeAsItWas()
    {
        var original = Gen7ToGen6TransferTests.Pokemon(Pikachu);
        using var db = await Gen8ToGen7TransferTests.Stored(("ultra-soleil.sav", original));
        var (back, _) = await Gen8ToGen7TransferTests.Travel(db, original, "ultra-soleil.sav", "ecarlate.sav", "epee.sav", "ultra-soleil.sav");
        var pk = Assert.IsType<PK7>(back);
        Assert.Equal((GameVersion.US, (ushort)10, original.Ball, original.ConsoleRegion, true), (pk.Version, pk.MetLocation, pk.Ball, pk.ConsoleRegion, pk.RibbonChampionAlola));
    }

    [Fact]
    public void ChangedInSword_ThenBackInScarlet_KeepsItsMintItsAbilitySlotAndItsLevel()
    {
        var original = Pokemon(Gallade);
        (original.Ability, original.AbilityNumber) = (Sharpness, 2);
        var inSword = Arrive<PK8>(original, Gen8("Épée"));
        var memory = Gen8ToGen7TransferTests.MemoryOf(original, inSword);

        Assert.Equal((Sharpness, (byte)5), (Arrive<PK9>(inSword, SwitchSaves.Scarlet(), memory) is var same ? (same.Ability, same.ObedienceLevel) : default));

        (inSword.StatAlignment, inSword.HT_HP, inSword.CurrentLevel) = (Nature.Jolly, true, 45);
        inSword.RefreshAbility(2); // Patch Talent
        inSword.SetMarking(1, MarkingColor.Pink);
        var back = Arrive<PK9>(inSword, SwitchSaves.Scarlet(), memory);
        Assert.Equal((Nature.Modest, Nature.Jolly, true, true, (byte)45, (byte)45), (back.Nature, back.StatAlignment, back.HT_HP, back.HT_ATK, back.CurrentLevel, back.ObedienceLevel));
        Assert.Equal((back.PersonalInfo.GetAbilityAtIndex(2), 4, MarkingColor.Pink), (back.Ability, back.AbilityNumber, back.GetMarking(1)));
    }

    [Fact]
    public void EvolvedInSword_ComesBackEvolved_WithWhatItGained()
    {
        var original = Pokemon();
        var inSword = Arrive<PK8>(original, Gen8("Épée"));
        var memory = Gen8ToGen7TransferTests.MemoryOf(original, inSword);
        (inSword.Species, inSword.Nickname, inSword.EV_SPE) = (Raichu, "Pika", 80);
        inSword.RefreshAbility(0);
        inSword.SetMoves([ThunderShock]);

        var back = Arrive<PK9>(inSword, SwitchSaves.Scarlet(), memory);

        Assert.Equal((Raichu, "Pika", 80, ThunderShock, MoveType.Ghost), (back.Species, back.Nickname, back.EV_SPE, back.Move1, back.TeraTypeOverride));
        Assert.Equal(back.PersonalInfo.GetAbilityAtIndex(0), back.Ability);
    }

    [Fact]
    public void OriginDialga_ThroughDiamond_WaitsForItsCrystal()
    {
        var original = Pokemon(Dialga, form: 1);
        var inDiamond = Arrive<PB8>(original, Gen8("Diamant Étincelant"));
        Assert.Equal(0, Arrive<PK9>(inDiamond, SwitchSaves.Scarlet(), Gen8ToGen7TransferTests.MemoryOf(original, inDiamond)).Form);
    }

    [Fact]
    public void OriginGiratina_BackWithoutItsCore_HasTheAbilityOfItsNormalForm()
    {
        const int levitate = 26, pressure = 46;
        var original = Pokemon(Giratina, form: 1);
        Assert.Equal(levitate, original.Ability);
        var inDiamond = Arrive<PB8>(original, Gen8("Diamant Étincelant"));
        var back = Arrive<PK9>(inDiamond, SwitchSaves.Scarlet(), Gen8ToGen7TransferTests.MemoryOf(original, inDiamond));
        Assert.Equal(((byte)0, pressure), (back.Form, back.Ability));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon(Eevee);
        using var db = await Gen8ToGen7TransferTests.Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;

        await arrive(db, original, "epee.sav");
        var inSword = Assert.IsType<PK8>(Gen5ToGen4TransferTests.Find(db, "epee.sav", original.PID));
        Assert.NotEqual(0ul, inSword.Tracker);
        await arrive(db, inSword, "ecarlate.sav");

        var back = Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID));
        Assert.Equal((MoveType.Ghost, (byte)200), (back.TeraTypeOverride, back.Scale));
    }
}
