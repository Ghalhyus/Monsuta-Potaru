using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 4e génération (Diamant / Perle, Platine, HeartGold / SoulSilver) vers la 5e (Noire / Blanche, Noire 2 /
/// Blanche 2), comme par Poké Transfer, vers la 6e (X / Y, Rubis Oméga / Saphir Alpha), puis par Poké Transporter, et vers
/// la 7e (Soleil / Lune / Ultra), puis par Pokémon Bank, et vers la 8e (Épée, Diamant Étincelant, Légendes Arceus) et
/// Écarlate / Violet, puis par HOME (traceur HOME, espèces absentes grisées, attaques interdites retirées), avec deux choix de l'utilisateur (2026-12-09) : <b>objet tenu gardé</b> s'il existe dans le jeu (le vrai jeu le renvoie
/// au sac ; une CT tenue, possible en 4G seulement, ou un Multi Exp, objet rare en 6G, retourne au sac) et <b>CS
/// gardées</b> (le vrai jeu refuse un Pokémon qui en connaît ; PKHeX le juge légal en 5G et en 6G, mais sa conversion vers
/// la 6G les retire). Œufs et Pichu Troizépi refusés, comme dans le vrai jeu ; pas de traceur HOME. Vers Let's Go (choix
/// de l'utilisateur, aucun vrai jeu ne le fait, comme depuis la 5G et la 6G) : seules ses espèces, illégales à l'arrivée,
/// objet rendu au sac, attaques qui existent dans Let's Go.
/// Vraies sauvegardes de l'utilisateur : <c>perle.sav</c>, <c>heartgold.sav</c>, <c>soulsilver.sav</c> (sources),
/// <c>noir.sav</c>, <c>noire-2.sav</c>, <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c> (cibles) ; Let's Go,
/// 8e génération, Écarlate et Platine fabriquées
/// (<see cref="SaveSessionTests.CreatePlatinumSave"/>).
/// </summary>
public sealed class Gen4TransferTests
{
    private const ushort Pichu = 172, Bidoof = 399;
    private const ushort Tackle = 33;
    private const int Leftovers = 234, Tm01 = 328, ExpShare = 216, GrowthMulch = 95, OddKeystone = 111;

    private const ushort Spinda = 327;

    /// <summary>Les CS de la 4e génération : Coupe, Vol, Surf, Force, Anti-Brume, Éclate-Roc, Cascade, Escalade, Siphon.</summary>
    private static readonly ushort[] HiddenMoves = [15, 19, 57, 70, 432, 249, 127, 431, 250];

    /// <summary>Une sauvegarde de ce jeu : vraie, sauf Platine (fabriquée, 50 Pokémon légaux).</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Perle" => SwitchSaves.Old("perle.sav"),
        "HeartGold" => SwitchSaves.Old("heartgold.sav"),
        "SoulSilver" => SwitchSaves.Old("soulsilver.sav"),
        "Platine" => SaveUtil.GetSaveFile(SaveSessionTests.CreatePlatinumSave())!,
        "Noire 2" => SwitchSaves.Black2(),
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Let's Go" => SwitchSaves.LetsGo(),
        "Épée" => SwitchSaves.Sword(),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => SwitchSaves.Black(),
    };

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];

    /// <summary>
    /// Les attaques que PKHeX reproche au Pokémon : gardées au transfert parce qu'elles existent dans le jeu, même si
    /// l'espèce ne les y apprend pas (choix de l'utilisateur, 2026-12-20).
    /// </summary>
    private static ushort[] RejectedMoves(PKM pk)
    {
        var checks = new LegalityAnalysis(pk).Info.Moves;
        ushort[] moves = [pk.Move1, pk.Move2, pk.Move3, pk.Move4];
        return [.. moves.Where((move, i) => move != 0 && !checks[i].Valid)];
    }

    /// <summary>
    /// Arrivé légal, sauf les attaques qu'il connaissait déjà et que son espèce n'apprend pas dans ce jeu : PKHeX ne
    /// retrouve alors plus sa rencontre (Roulade du Ronflex de heartgold.sav, vers Écarlate : rencontre, PID et Ball
    /// reprochés) ; sans elles, rien d'autre ne doit lui être reproché.
    /// </summary>
    private static void AssertLegalExceptKeptMoves(PKM original, PKM arrived)
    {
        var rejected = RejectedMoves(arrived);
        Assert.All(rejected, move => Assert.Contains(move, Moves(original)));
        var withoutThem = arrived.Clone();
        withoutThem.SetMoves([.. Moves(arrived).Except(rejected)]);
        Assert.Empty(SwitchSaves.Illegalities(withoutThem));
    }

    /// <summary>Keunotor légal de HeartGold, avec Charge, tenant <paramref name="item"/>.</summary>
    private static PKM HoldingBidoof(SaveFile sav, int item)
    {
        var pk = SwitchSaves.Legal(sav, Bidoof);
        pk.SetMoves([Tackle]);
        pk.HealPP();
        pk.HeldItem = item;
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Ouvre <paramref name="source"/> (avec <paramref name="pokemon"/> dans ses premières cases) et choisit la cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
        return session;
    }

    // ---------- Paires ----------

    [Theory]
    [InlineData("Perle")]
    [InlineData("HeartGold")]
    [InlineData("SoulSilver")]
    [InlineData("Platine")]
    public void TargetVersions_FromGen4_AreFirstToEighthGenerationGamesAndScarletViolet(string game)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB, // 4G → 1G (2026-12-19)
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS, // 4G → 2G (2026-12-19)
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG, // 4G → 3G (2026-12-19)
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS,
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2,
            GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS,
            GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE,
            GameVersion.SW, GameVersion.SH, GameVersion.BD, GameVersion.SP, GameVersion.PLA, GameVersion.SL, GameVersion.VL,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(Game(game)).Order());
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Black()));
        Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.Black(), Game(game))); // 5G → 4G existe (2026-12-19)
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Black2()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Y()));
        Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.Y(), Game(game))); // 6G → 4G existe (2026-12-20)
        Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.UltraSun(), Game(game))); // 7G → 4G existe (2026-12-20)
        Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.Sword(), Game(game))); // 8G → 4G existe (2026-12-21)
        Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.Scarlet(), Game(game))); // la 9G aussi, depuis le 2026-12-21
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.OmegaRuby()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.UltraSun()));
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.UltraSun()));
        Assert.True(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.LetsGo()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Sword()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.BrilliantDiamond()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Arceus()));
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Sword()));
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Scarlet()));
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Scarlet()));
    }

    // ---------- Tous les vrais Pokémon ----------

    [Theory]
    [InlineData("Perle", "Noire")]
    [InlineData("HeartGold", "Noire")]
    [InlineData("SoulSilver", "Noire 2")]
    [InlineData("Platine", "Noire 2")]
    [InlineData("Perle", "Y")]
    [InlineData("HeartGold", "Rubis Oméga")]
    [InlineData("SoulSilver", "Y")]
    [InlineData("Platine", "Rubis Oméga")]
    [InlineData("Perle", "Ultra-Soleil")]
    [InlineData("HeartGold", "Ultra-Soleil")]
    [InlineData("SoulSilver", "Ultra-Soleil")]
    [InlineData("Platine", "Ultra-Soleil")]
    public void Transfer_AllPokemon_ArriveLegal_WithItemsAndMoves(string from, string to)
    {
        var session = OpenPair(Game(from), Game(to));
        var save = session.Save!;
        for (int box = 0; box < save.BoxCount; box++)
        for (int slot = 0; slot < save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            if (pk.IsEgg)
            {
                Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(box, slot));
                continue;
            }
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        var target = session.Target!;
        Assert.NotEmpty(target.Transfers);
        foreach (var transfer in target.Transfers)
        {
            var original = transfer.Original;
            var arrived = target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.Equal(target.Save.PKMType, arrived.GetType());
            Assert.Equal(original.Species, arrived.Species);
            Assert.Equal(original.PID, arrived.PID);
            Assert.Equal(original.HeldItem, arrived.HeldItem + transfer.ReturnedItem);
            // CS comprises (choix de l'utilisateur), Escalade aussi (Typhlosion de heartgold.sav) : elle existe dans ces jeux.
            Assert.Equal(Moves(original), Moves(arrived));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Theory]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    public void Transfer_FromPearl_PokemonKnowingHiddenMoves_KeepThem(string to)
    {
        // Le vrai Poké Transfer les refuse ; l'utilisateur a choisi de les laisser passer (PKHeX les juge légaux en 5G et
        // en 6G ; sa conversion vers la 6G les retire, le site les remet).
        var session = OpenPair(Game("Perle"), Game(to));
        var save = session.Save!;
        var withHm = Enumerable.Range(0, save.SlotCount)
            .Select(i => (Box: i / save.BoxSlotCount, Slot: i % save.BoxSlotCount))
            .Where(s => session.GetSlot(s.Box, s.Slot) is { IsEgg: false } pk && pk.Moves.Any(m => HiddenMoves.Contains(m)))
            .ToList();
        Assert.NotEmpty(withHm);

        foreach (var (box, slot) in withHm)
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);

        foreach (var transfer in session.Target!.Transfers)
        {
            var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.Contains(arrived.Moves.ToArray(), m => HiddenMoves.Contains(m));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    // ---------- Objet tenu ----------

    [Theory]
    [InlineData(Tm01, "Noire")]
    [InlineData(Tm01, "Y")]
    [InlineData(ExpShare, "Rubis Oméga")]
    [InlineData(GrowthMulch, "Y")]
    [InlineData(OddKeystone, "Rubis Oméga")]
    [InlineData(Tm01, "Ultra-Soleil")]
    [InlineData(ExpShare, "Ultra-Soleil")]
    public void Transfer_HeldItemUnknownToTarget_GoesBackToSourceBag(int item, string to)
    {
        // Une CT se tient en 4G, pas après ; le Multi Exp devient un objet rare en 6G, les engrais (Fertipousse) et la Clé
        // de Voûte ne s'y tiennent plus : l'objet retourne dans le sac de HeartGold, le Pokémon passe sans lui.
        var hg = Game("HeartGold");
        var key = SaveBag.BagKey(hg, item);
        if (item == Tm01)
            Assert.NotEqual(Tm01, key); // le sac range les CT par capacité
        var before = SaveBag.ReadItems(hg).GetValueOrDefault(key);
        var session = OpenPair(hg, Game(to), HoldingBidoof(hg, item));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(item, transfer.ReturnedItem);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(0, arrived.HeldItem);
        Assert.Equal(Bidoof, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(item, session.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(before, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));
    }

    [Fact]
    public void Transfer_ExpShareIntoBlack_KeptHeld()
    {
        // Le Multi Exp se tient encore en 5G.
        var hg = Game("HeartGold");
        var session = OpenPair(hg, SwitchSaves.Black(), HoldingBidoof(hg, ExpShare));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(0, transfer.ReturnedItem);
        Assert.Equal(ExpShare, session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem);
    }

    [Theory]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    public void Withdrawal_FromBank_Gen4_KeepsItem_RefusesHeldTm(string to)
    {
        var hg = Game("HeartGold");
        var target = Game(to);

        var converted = SaveSession.PrepareFor(target, HoldingBidoof(hg, Leftovers), out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Leftovers, arrived.HeldItem); // la conversion de PKHeX vers la 6G le retire
        Assert.Equal([Tackle], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        // Depuis le stockage interne, pas de sac de départ où rendre la CT : refusé.
        Assert.Null(SaveSession.PrepareFor(target, HoldingBidoof(hg, Tm01), out error));
        Assert.Equal("Objet tenu absent de ce jeu : CT01.", error);
    }

    [Theory]
    [InlineData("Noire")]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    public void InternalTrade_FromHeartGold_KeepsItem(string to)
    {
        var target = Game(to);
        var converted = TradeService.ConvertFor(HoldingBidoof(Game("HeartGold"), Leftovers), target);

        Assert.NotNull(converted);
        Assert.Equal(target.PKMType, converted.GetType());
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Vers Let's Go (aucun vrai jeu ne le fait) ----------

    [Fact]
    public void Transfer_FromHeartGoldIntoLetsGo_OnlyLetsGoSpecies_ItemBackToBag()
    {
        var source = Game("HeartGold");
        var expected = source.BoxData.Count(p => p.Species != 0 && !p.IsEgg && PersonalTable.GG.IsPresentInGame(p.Species, p.Form));
        var session = OpenPair(source, SwitchSaves.LetsGo());
        int passed = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            if (!PersonalTable.GG.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(box, slot));
                continue;
            }
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
            passed++;
        }

        var target = session.Target!;
        Assert.Equal(expected, passed);
        Assert.Contains(target.Transfers, t => t.ReturnedItem != 0);
        foreach (var transfer in target.Transfers)
        {
            var arrived = target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.IsType<PB7>(arrived);
            Assert.Equal(0, arrived.HeldItem);
            Assert.Equal(transfer.Original.HeldItem, transfer.ReturnedItem);
            Assert.NotEmpty(Moves(arrived)); // PKHeX n'en laisse aucune
            Assert.NotEmpty(SwitchSaves.Illegalities(arrived)); // aucun vrai jeu ne fait ce transfert
        }
    }

    [Fact]
    public void Withdrawal_FromBank_Gen4IntoLetsGo_RefusesHeldItem()
    {
        // Let's Go n'a pas d'objet tenu : depuis le stockage interne, pas de sac de départ où le rendre.
        var hg = Game("HeartGold");
        var pk = hg.BoxData.First(p => p is { Species: not 0, HeldItem: not 0 } && PersonalTable.GG.IsPresentInGame(p.Species, p.Form));

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.LetsGo(), pk, out var error));
        Assert.StartsWith("Objet tenu absent de ce jeu", error);
    }

    // ---------- Refus ----------

    [Fact]
    public void Egg_GreyedInFrench()
    {
        var hg = Game("HeartGold");
        var egg = SwitchSaves.Legal(hg, Bidoof);
        egg.IsEgg = true;
        egg.RefreshChecksum();
        var session = OpenPair(hg, SwitchSaves.Black(), egg);

        Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    [Theory]
    [InlineData("Noire")]
    [InlineData("Rubis Oméga")]
    [InlineData("Ultra-Soleil")]
    public void SpikyEaredPichu_RefusedInFrench(string to)
    {
        // Le Pichu Troizépi (événement de HeartGold / SoulSilver) n'existe qu'en 4G : le vrai Poké Transfer le refuse.
        var hg = Game("HeartGold");
        var pichu = SwitchSaves.Legal(hg, Pichu);
        pichu.Form = 1;
        pichu.RefreshChecksum();
        var session = OpenPair(hg, Game(to), pichu);

        Assert.Equal(SaveSession.SpikyPichuRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.SpikyPichuRefusal, error);
        Assert.Null(SaveSession.PrepareFor(Game(to), pichu, out error));
        Assert.Equal(SaveSession.SpikyPichuRefusal, error);
    }

    // ---------- Vers la 8e génération et Écarlate / Violet (puis par HOME) ----------

    [Theory]
    [InlineData("Perle", "Épée")]
    [InlineData("HeartGold", "Épée")]
    [InlineData("SoulSilver", "Épée")]
    [InlineData("Platine", "Épée")]
    [InlineData("Perle", "Diamant Étincelant")]
    [InlineData("HeartGold", "Diamant Étincelant")]
    [InlineData("SoulSilver", "Diamant Étincelant")]
    [InlineData("Platine", "Diamant Étincelant")]
    [InlineData("Perle", "Légendes Arceus")]
    [InlineData("HeartGold", "Légendes Arceus")]
    [InlineData("Platine", "Légendes Arceus")]
    [InlineData("Perle", "Écarlate")]
    [InlineData("HeartGold", "Écarlate")]
    [InlineData("SoulSilver", "Écarlate")]
    [InlineData("Platine", "Écarlate")]
    public void Transfer_EveryPokemon_IntoHomeGame_ArrivesLegal_WithHomeTracker_AbsentSpeciesGreyed(string from, string to)
    {
        var source = Game(from);
        var target = Game(to);
        var session = OpenPair(source, target);
        int present = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0, IsEgg: false } pk)
                continue;
            if (!target.Personal.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(box, slot));
                continue;
            }
            if (pk.Species == Spinda && target is SAV8BS) // le jeu l'a, mais PKHeX refuse de l'y envoyer (heartgold.sav)
            {
                Assert.NotNull(session.TransferProblem(box, slot));
                continue;
            }
            present++;
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        var transfers = session.Target!.Transfers;
        Assert.NotEqual(0, present);
        Assert.Equal(present, transfers.Count);
        Assert.True(SaveUtil.TryGetSaveFile(session.Target.Write(), out var reread));
        foreach (var transfer in transfers)
        {
            var arrived = reread!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal(transfer.Original.Species, arrived.Species);
            Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
            // L'objet tenu suit le Pokémon si le jeu le connaît, sinon il retourne au sac (Légendes Arceus n'en a pas).
            Assert.Equal(transfer.Original.HeldItem, arrived.HeldItem + transfer.ReturnedItem);
            Assert.NotEmpty(Moves(arrived));
            AssertLegalExceptKeptMoves(transfer.Original, arrived);
        }
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Écarlate")]
    public void Withdrawal_FromBank_Gen4IntoHomeGame_KeepsItem_GetsHomeTracker(string to)
    {
        var hg = Game("HeartGold");
        var target = Game(to);
        var pk = hg.BoxData.First(p => p is { Species: not 0, HeldItem: not 0, IsEgg: false }
            && target.Personal.IsPresentInGame(p.Species, p.Form) && GenerationTransfer.KeepsHeldItem(target, p.HeldItem));

        var converted = SaveSession.PrepareFor(target, pk, out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(pk.HeldItem, arrived.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        var trade = TradeService.ConvertFor(pk, Game(to));
        Assert.NotNull(trade);
        Assert.NotEqual(0ul, ((IHomeTrack)trade).Tracker);
    }
}
