using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) vers la 6e (X / Y, Rubis Oméga / Saphir Alpha) et
/// la 7e (Soleil / Lune / Ultra), comme par Poké Transporter et Pokémon Bank : pas de traceur HOME, attaques gardées, et
/// <b>objet tenu gardé</b> (choix de l'utilisateur, le vrai Poké Transporter le renvoie au sac ; la conversion de PKHeX le
/// retire toujours). Vers Let's Go (choix de l'utilisateur, aucun vrai jeu ne le fait) : seules les espèces de Let's Go,
/// illégales à l'arrivée, objet rendu au sac, attaques que l'espèce apprend dans Let's Go. Vers la 8e (Épée, Diamant
/// Étincelant, Légendes Arceus) et Écarlate / Violet, comme par Pokémon Bank puis HOME : traceur HOME, objet gardé ou rendu
/// au sac, attaques interdites retirées, espèces absentes grisées.
/// Vraies sauvegardes de l'utilisateur : <c>noir.sav</c>, <c>noire-2.sav</c> (sources, Pokémon tous légaux), <c>y.sav</c>,
/// <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c> (cibles) ; sauvegardes fabriquées (<see cref="SwitchSaves"/>).
/// </summary>
public sealed class Gen5TransferTests
{
    private const int Leftovers = 234;
    private const ushort Patrat = 504;
    private const ushort Tackle = 33, Leer = 43;

    /// <summary>Une vraie sauvegarde de ce jeu.</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Noire" => SwitchSaves.Black(),
        "Noire 2" => SwitchSaves.Black2(),
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Let's Go" => SwitchSaves.LetsGo(),
        "Épée" => SwitchSaves.Sword(),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => SwitchSaves.UltraSun(),
    };

    /// <summary>Ratentif légal de ce jeu de la 5e génération, tenant des Restes, avec Charge et Groz'Yeux.</summary>
    private static PKM HoldingPatrat(SaveFile sav)
    {
        var pk = SwitchSaves.Legal(sav, Patrat);
        pk.SetMoves([Tackle, Leer]);
        pk.HealPP();
        pk.HeldItem = Leftovers;
        pk.RefreshChecksum();
        Assert.Empty(SwitchSaves.Illegalities(pk));
        return pk;
    }

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];

    /// <summary>Ouvre <paramref name="source"/> (avec <paramref name="pokemon"/> dans ses premières cases) et choisit la cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
        return session;
    }

    // ---------- Paires ----------

    [Theory]
    [InlineData("Noire")]
    [InlineData("Noire 2")]
    public void TargetVersions_FromGen5_AreFirstToEighthGenerationGamesAndScarletViolet(string game)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB, // 5G → 1G (2026-12-19)
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS, // 5G → 2G (2026-12-19)
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG, // 5G → 3G (2026-12-19)
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS, // 5G → 4G (2026-12-19)
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2,
            GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS,
            GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE,
            GameVersion.SW, GameVersion.SH, GameVersion.BD, GameVersion.SP, GameVersion.PLA, GameVersion.SL, GameVersion.VL,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(Game(game)).Order());
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Y()));
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.UltraSun()));
        Assert.True(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.LetsGo()));
    }

    [Fact]
    public void OpenTarget_FromBlack_SameAndNewerGenerations()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Black()), "noir", out var error), error);

        Assert.True(session.OpenTarget(3, 1, SwitchSaves.File(SwitchSaves.Black2()), "n2", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(4, 1, SwitchSaves.File(SwitchSaves.Y()), "y", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(5, 1, SwitchSaves.File(SwitchSaves.UltraSun()), "us", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(6, 1, SwitchSaves.File(SwitchSaves.LetsGo()), "lgpe", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(7, 1, SwitchSaves.File(SwitchSaves.Sword()), "epee", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(8, 1, SwitchSaves.File(SwitchSaves.Scarlet()), "ecarlate", out error), error);
    }

    // ---------- Retrait du stockage interne, Échange interne ----------

    [Theory]
    [InlineData("Noire", "Y")]
    [InlineData("Noire", "Rubis Oméga")]
    [InlineData("Noire 2", "Y")]
    [InlineData("Noire 2", "Rubis Oméga")]
    [InlineData("Noire", "Ultra-Soleil")]
    [InlineData("Noire 2", "Ultra-Soleil")]
    public void Withdrawal_FromGen5_StaysLegal_WithItemAndMoves(string from, string to)
    {
        var target = Game(to);

        var converted = SaveSession.PrepareFor(target, HoldingPatrat(Game(from)), out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Patrat, arrived.Species);
        Assert.Equal(Leftovers, arrived.HeldItem); // PKHeX seul le retire
        Assert.Equal([Tackle, Leer], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Theory]
    [InlineData("Y")]
    [InlineData("Ultra-Soleil")]
    public void InternalTrade_FromBlack_KeepsItem(string to)
    {
        var target = Game(to);
        var converted = TradeService.ConvertFor(HoldingPatrat(SwitchSaves.Black()), target);

        Assert.NotNull(converted);
        Assert.Equal(target.PKMType, converted.GetType());
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    [Fact]
    public void Withdrawal_FromBlack2IntoLetsGo_RefusesItemUnknownToLetsGo()
    {
        // Let's Go n'a pas d'objet tenu : depuis le stockage interne, pas de sac de départ où le rendre.
        var pk = LetsGoSpecies(SwitchSaves.Black2()).First(p => p.HeldItem != 0);
        var item = new PokemonInfo().ItemName(pk.HeldItem);

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.LetsGo(), pk, out var error));
        Assert.Equal($"Objet tenu absent de ce jeu : {item}.", error);
    }

    // ---------- Page « Transfert » : sauvegarde vers sauvegarde ----------

    [Theory]
    [InlineData("Noire", "Y")]
    [InlineData("Noire", "Rubis Oméga")]
    [InlineData("Noire 2", "Y")]
    [InlineData("Noire 2", "Rubis Oméga")]
    [InlineData("Noire", "Ultra-Soleil")]
    [InlineData("Noire 2", "Ultra-Soleil")]
    public void Transfer_EveryRealPokemon_ArrivesLegal_WithItemAndMoves(string from, string to)
    {
        var source = Game(from);
        var session = OpenPair(source, Game(to));
        var originals = new List<PKM>();
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
            originals.Add(pk);
        }

        var target = session.Target!;
        Assert.Equal(originals.Count, target.Transfers.Count);
        Assert.Contains(originals, pk => pk.HeldItem != 0);
        Assert.True(SaveUtil.TryGetSaveFile(target.Write(), out var reread));
        foreach (var (original, transfer) in originals.Zip(target.Transfers))
        {
            Assert.Equal(0, transfer.ReturnedItem);
            var arrived = reread!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal((original.Species, original.Form), (arrived.Species, arrived.Form));
            Assert.Equal(original.HeldItem, arrived.HeldItem);
            Assert.Equal(Moves(original), Moves(arrived));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Fact]
    public void TransferProblem_Egg_GreyedInFrench()
    {
        var black = SwitchSaves.Black();
        var egg = SwitchSaves.Legal(black, Patrat);
        egg.IsEgg = true;
        egg.RefreshChecksum();
        var session = OpenPair(black, SwitchSaves.Y(), egg);

        Assert.Equal(SaveSession.EggTransferRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);
    }

    // ---------- Vers Let's Go (aucun vrai jeu ne le fait) ----------

    /// <summary>Les Pokémon des boîtes de <paramref name="sav"/> dont l'espèce existe dans Let's Go.</summary>
    private static List<PKM> LetsGoSpecies(SaveFile sav) =>
        [.. sav.BoxData.Where(p => p.Species != 0 && PersonalTable.GG.IsPresentInGame(p.Species, p.Form))];

    [Fact]
    public void Transfer_FromBlack2IntoLetsGo_OnlyLetsGoSpecies_ItemBackToBag_LearnableMoves()
    {
        var source = SwitchSaves.Black2();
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
        Assert.Equal(LetsGoSpecies(SwitchSaves.Black2()).Count, passed);
        Assert.Contains(target.Transfers, t => t.ReturnedItem != 0);
        foreach (var transfer in target.Transfers)
        {
            var arrived = target.GetSlot(transfer.Box, transfer.Slot)!;
            Assert.IsType<PB7>(arrived);
            Assert.Equal(0, arrived.HeldItem);
            Assert.Equal(transfer.Original.HeldItem, transfer.ReturnedItem);
            Assert.NotEmpty(Moves(arrived)); // PKHeX n'en laisse aucune
            Assert.NotEmpty(SwitchSaves.Illegalities(arrived)); // Ball : aucun vrai jeu ne fait ce transfert
        }
    }

    // ---------- Vers la 8e génération et Écarlate / Violet (Pokémon Bank puis HOME) ----------

    /// <summary>Le premier Pokémon des boîtes de Noire 2 dont l'espèce existe dans <paramref name="target"/> et qui tient un objet.</summary>
    private static PKM HolderPresentIn(SaveFile target) =>
        SwitchSaves.Black2().BoxData.First(p => p is { Species: not 0, HeldItem: not 0 } && target.Personal.IsPresentInGame(p.Species, p.Form));

    [Theory]
    [InlineData("Épée")]
    [InlineData("Écarlate")]
    public void Withdrawal_FromBlack2IntoHomeGame_StaysLegal_WithHomeTrackerAndItem(string to)
    {
        var target = Game(to);
        var pk = HolderPresentIn(target);

        var converted = SaveSession.PrepareFor(target, pk, out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(pk.Species, arrived.Species);
        Assert.Equal(pk.HeldItem, arrived.HeldItem); // PKHeX seul le retire
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Écarlate")]
    public void InternalTrade_FromBlack2IntoHomeGame_GetsTrackerAndItem(string to)
    {
        var target = Game(to);
        var pk = HolderPresentIn(target);

        var converted = TradeService.ConvertFor(pk, target);

        Assert.NotNull(converted);
        Assert.Equal(pk.HeldItem, converted.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)converted).Tracker);
    }

    [Fact]
    public void Withdrawal_FromBlack2IntoArceus_RefusesHeldItem()
    {
        // Légendes Arceus n'a pas d'objet tenu : depuis le stockage interne, pas de sac de départ où le rendre.
        var pk = SwitchSaves.Black2().BoxData.First(p => p.Species != 0 && PersonalTable.LA.IsPresentInGame(p.Species, p.Form));
        pk.HeldItem = Leftovers;
        pk.RefreshChecksum();

        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Arceus(), pk, out var error));
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", error);
    }

    [Theory]
    [InlineData("Noire", "Épée")]
    [InlineData("Noire 2", "Épée")]
    [InlineData("Noire 2", "Diamant Étincelant")]
    [InlineData("Noire", "Légendes Arceus")]
    [InlineData("Noire 2", "Légendes Arceus")]
    [InlineData("Noire", "Écarlate")]
    [InlineData("Noire 2", "Écarlate")]
    public void Transfer_EveryRealPokemonOfTheGame_ArrivesLegal_AbsentSpeciesGreyed(string from, string to)
    {
        var source = Game(from);
        var target = Game(to);
        var session = OpenPair(source, target);
        int present = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            if (!target.Personal.IsPresentInGame(pk.Species, pk.Form))
            {
                Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(box, slot));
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
            // L'objet tenu suit le Pokémon si le jeu le connaît (Épée, Diamant Étincelant, Écarlate), sinon il retourne au sac (Légendes Arceus).
            Assert.Equal(transfer.Original.HeldItem, arrived.HeldItem + transfer.ReturnedItem);
            Assert.NotEmpty(Moves(arrived));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }
}
