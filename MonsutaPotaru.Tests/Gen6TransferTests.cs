using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) vers la 7e : Soleil / Lune / Ultra, comme par
/// Pokémon Bank (pas de traceur HOME, objet tenu gardé), et Let's Go (choix de l'utilisateur, aucun vrai jeu ne le fait :
/// tout y arrive illégal pour PKHeX, l'objet retourne au sac, seules les attaques qui existent dans Let's Go
/// restent) ; et vers la 8e (Épée, Diamant Étincelant, Légendes Arceus) et Écarlate / Violet, comme par Pokémon Bank puis
/// HOME (traceur HOME).
/// Vraies sauvegardes de l'utilisateur : <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c> ; sauvegardes
/// Switch fabriquées : <see cref="SwitchSaves"/>.
/// </summary>
public sealed class Gen6TransferTests : IDisposable
{
    private const int Leftovers = 234;
    private const ushort Pikachu = 25, Fennekin = 653, Bunnelby = 659;
    private const ushort TailWhip = 39, ThunderShock = 84, Feint = 364, Nuzzle = 609;

    /// <summary>Case du Pikachu Cosplay (forme 1) dans la boîte 1 de <c>rubis-omega.sav</c>.</summary>
    private const int CosplaySlot = 20;

    private readonly TestDatabase _db = new("sacha");

    public void Dispose() => _db.Dispose();

    /// <summary>Une sauvegarde de ce jeu : sources de la 6e génération, cibles de la 7e, de la 8e et Écarlate.</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Épée" => SwitchSaves.Sword(),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        _ => SwitchSaves.LetsGo(),
    };

    private static PKM Holding(PKM pk, int item)
    {
        pk.HeldItem = item;
        pk.RefreshChecksum();
        return pk;
    }

    /// <summary>Pikachu légal de Y, avec ces attaques à la place des siennes.</summary>
    private static PKM YPikachu(params ushort[] moves)
    {
        var pk = SwitchSaves.Legal(SwitchSaves.Y(), Pikachu);
        pk.SetMoves(moves);
        pk.HealPP();
        pk.RefreshChecksum();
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

    [Fact]
    public void TargetVersions_FromGen6_AreFirstToEighthGenerationGamesAndScarletViolet()
    {
        var expected = new[]
        {
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB, // 2026-12-20 : Gen6ToGen1TransferTests
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS, // 2026-12-20 : Gen6ToGen2TransferTests
            GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG, GameVersion.RS, GameVersion.FRLG, // 2026-12-20 : Gen6ToGen3TransferTests
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS, // 2026-12-20 : Gen6ToGen4TransferTests
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2, // et Gen6ToGen5TransferTests
            GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS,
            GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE,
            GameVersion.SW, GameVersion.SH, GameVersion.BD, GameVersion.SP, GameVersion.PLA, GameVersion.SL, GameVersion.VL,
        };

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(SwitchSaves.Y()).Order());
        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(SwitchSaves.OmegaRuby()).Order());
    }

    [Fact]
    public void OpenTarget_FromY_SameOlderAndNewerGenerationsAccepted()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Y()), "y", out var error), error);

        Assert.True(session.OpenTarget(4, 1, SwitchSaves.File(SwitchSaves.Old("rouge.sav")), "rouge", out error), error); // toutes les plus anciennes depuis le 2026-12-20
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(2, 1, SwitchSaves.File(SwitchSaves.OmegaRuby()), "ro", out error), error);
        Assert.True(session.CloseTarget());
        Assert.True(session.OpenTarget(3, 1, SwitchSaves.File(SwitchSaves.Scarlet()), "ecarlate", out error), error);
    }

    [Fact]
    public void ArrivesIllegal_OnlyFromGen6IntoLetsGo()
    {
        Assert.True(GenerationTransfer.ArrivesIllegal(SwitchSaves.Y(), SwitchSaves.LetsGo()));
        Assert.False(GenerationTransfer.ArrivesIllegal(SwitchSaves.Y(), SwitchSaves.UltraSun()));
        Assert.False(GenerationTransfer.ArrivesIllegal(SwitchSaves.LetsGo(), SwitchSaves.Sword()));
    }

    // ---------- Vers Soleil / Lune / Ultra (Pokémon Bank) ----------

    [Fact]
    public void Withdrawal_FromYIntoUltraSun_StaysLegal_WithItemAndMoves()
    {
        var pk = Holding(YPikachu(TailWhip, ThunderShock), Leftovers);
        var us = SwitchSaves.UltraSun();

        var converted = SaveSession.PrepareFor(us, pk, out var error);
        Assert.True(converted is not null, error);
        us.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = us.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK7>(arrived);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Equal([TailWhip, ThunderShock], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Transfer_FromYIntoUltraSunBox_Legal_ItemKept()
    {
        var y = SwitchSaves.Y();
        var session = OpenPair(y, SwitchSaves.UltraSun(), Holding(SwitchSaves.Legal(y, Fennekin), Leftovers));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Null(session.GetSlot(0, 0));
        var target = session.Target!;
        var (box, slot) = (target.Transfers[0].Box, target.Transfers[0].Slot);
        var arrived = target.GetSlot(box, slot)!;
        Assert.Equal(Fennekin, arrived.Species);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Equal(0, target.Transfers[0].ReturnedItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(target.Write(), out var reread));
        Assert.Empty(SwitchSaves.Illegalities(reread!.GetBoxSlotAtIndex(box, slot)));
    }

    [Fact]
    public void Transfer_FromOmegaRuby_IllegalRealPokemonPassesAnyway()
    {
        // Les vrais Pokémon de Rubis Oméga sont illégaux pour PKHeX (région de la console) : choix de l'utilisateur, ils passent.
        var session = OpenPair(SwitchSaves.OmegaRuby(), SwitchSaves.UltraSun());
        var original = session.GetSlot(0, 0)!;
        Assert.NotEmpty(SwitchSaves.Illegalities(original));

        Assert.Null(session.TransferProblem(0, 0));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(original.Species, arrived.Species);
        Assert.Equal(original.HeldItem, arrived.HeldItem);
    }

    [Theory]
    [InlineData("Ultra-Soleil")]
    [InlineData("Let's Go")]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Écarlate")]
    public void CosplayPikachu_LeavesItsCostume_AndKeepsItsKnownMoves(string target)
    {
        var session = OpenPair(SwitchSaves.OmegaRuby(), Game(target));
        Assert.Equal((Pikachu, (byte)1), (session.GetSlot(0, CosplaySlot)!.Species, session.GetSlot(0, CosplaySlot)!.Form));

        // Choix de l'utilisateur, 2026-12-20 (refusé avant, comme par la vraie Pokémon Bank) : un Pikachu normal, qui garde
        // Poing Météore, l'attaque de son costume, partout où elle existe (pas dans Let's Go).
        Assert.Null(session.TransferProblem(0, CosplaySlot));
        Assert.True(session.TryTransfer(0, CosplaySlot, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal((Pikachu, (byte)0, transfer.Original.PID), (arrived.Species, arrived.Form, arrived.PID));
        Assert.Equal((byte)1, transfer.Original.Form); // l'original n'est pas touché
        Assert.Contains((ushort)98, arrived.Moves); // Vive-Attaque
        Assert.Equal(target != "Let's Go", arrived.Moves.Contains((ushort)309));
    }

    [Fact]
    public void InternalTrade_FromYIntoUltraSun_KeepsItem_NoHomeTracker()
    {
        var converted = TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.Y(), Pikachu), Leftovers), SwitchSaves.UltraSun());

        Assert.NotNull(converted);
        Assert.IsType<PK7>(converted);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Vers la 8e génération et Écarlate / Violet (Pokémon Bank puis HOME) ----------

    [Theory]
    [InlineData("Y", "Épée")]
    [InlineData("Y", "Diamant Étincelant")]
    [InlineData("Y", "Légendes Arceus")]
    [InlineData("Rubis Oméga", "Épée")]
    [InlineData("Rubis Oméga", "Diamant Étincelant")]
    [InlineData("Rubis Oméga", "Légendes Arceus")]
    [InlineData("Y", "Écarlate")]
    [InlineData("Rubis Oméga", "Écarlate")]
    public void Withdrawal_FromGen6IntoHomeGame_StaysLegal_WithHomeTracker(string from, string to)
    {
        var pk = SwitchSaves.Legal(Game(from), Pikachu);
        var target = Game(to);

        var converted = SaveSession.PrepareFor(target, pk, out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.Equal(Pikachu, arrived.Species);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Theory]
    [InlineData("Épée")]
    [InlineData("Diamant Étincelant")]
    [InlineData("Légendes Arceus")]
    public void Transfer_FromYIntoGen8Box_Legal_AbsentSpeciesGreyed(string game)
    {
        // Feunnec (6G) n'est dans aucun jeu de la 8e génération.
        var y = SwitchSaves.Y();
        var session = OpenPair(y, Game(game), SwitchSaves.Legal(y, Fennekin), SwitchSaves.Legal(y, Pikachu));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 0));
        Assert.Null(session.TransferProblem(0, 1));
        Assert.True(session.TryTransfer(0, 1, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.Equal(Pikachu, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(session.Target.Write(), out var reread));
        Assert.Empty(SwitchSaves.Illegalities(reread!.GetBoxSlotAtIndex(0, 0)));
    }

    [Fact]
    public void Transfer_FromYIntoScarletBox_Legal_ItemKept_AbsentSpeciesGreyed()
    {
        // Feunnec est dans Écarlate (Le Disque Indigo), pas Sapereau.
        var y = SwitchSaves.Y();
        var session = OpenPair(y, SwitchSaves.Scarlet(), SwitchSaves.Legal(y, Bunnelby), Holding(SwitchSaves.Legal(y, Fennekin), Leftovers));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 0));
        Assert.Null(session.TransferProblem(0, 1));
        Assert.True(session.TryTransfer(0, 1, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.IsType<PK9>(arrived);
        Assert.Equal(Fennekin, arrived.Species);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(session.Target.Write(), out var reread));
        Assert.Empty(SwitchSaves.Illegalities(reread!.GetBoxSlotAtIndex(0, 0)));
    }

    [Fact]
    public void Transfer_FromY_ItemKeptInSword_BackToBagForArceus()
    {
        // Légendes Arceus n'a pas d'objet tenu : les Restes retournent dans le sac de Y.
        var sword = OpenPair(SwitchSaves.Y(), SwitchSaves.Sword(), Holding(YPikachu(ThunderShock), Leftovers));
        Assert.True(sword.TryTransfer(0, 0, -1, -1, out var error), error);
        Assert.Equal(Leftovers, sword.Target!.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(0, sword.Target.Transfers[0].ReturnedItem);

        var y = SwitchSaves.Y();
        var before = SaveBag.ReadItems(y, BagPlace.Bag).GetValueOrDefault(Leftovers);
        var arceus = OpenPair(y, SwitchSaves.Arceus(), Holding(YPikachu(ThunderShock), Leftovers));
        Assert.True(arceus.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(0, arceus.Target!.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(Leftovers, arceus.Target.Transfers[0].ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(arceus.Save!, BagPlace.Bag)[Leftovers]);
    }

    [Fact]
    public void Transfer_FromOmegaRubyIntoSword_IllegalRealPokemonPassesAnyway()
    {
        // Pikachu (boîte 3, case 4) : les vrais Pokémon de Rubis Oméga sont illégaux pour PKHeX (région de la console).
        var session = OpenPair(SwitchSaves.OmegaRuby(), SwitchSaves.Sword());
        var original = session.GetSlot(2, 3)!;
        Assert.Equal(Pikachu, original.Species);
        Assert.NotEmpty(SwitchSaves.Illegalities(original));

        Assert.Null(session.TransferProblem(2, 3));
        Assert.True(session.TryTransfer(2, 3, -1, -1, out var error), error);
        Assert.Equal(Pikachu, session.Target!.GetSlot(0, 0)!.Species);
        Assert.NotEqual(0ul, ((IHomeTrack)session.Target.GetSlot(0, 0)!).Tracker);
    }

    [Fact]
    public void InternalTrade_FromYIntoScarlet_GetsTrackerAndItem()
    {
        var converted = TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.Y(), Pikachu), Leftovers), SwitchSaves.Scarlet());

        Assert.NotNull(converted);
        Assert.IsType<PK9>(converted);
        Assert.NotEqual(0ul, ((IHomeTrack)converted).Tracker);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    [Fact]
    public void InternalTrade_FromYIntoSword_GetsTrackerAndItem()
    {
        var converted = TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.Y(), Pikachu), Leftovers), SwitchSaves.Sword());

        Assert.NotNull(converted);
        Assert.IsType<PK8>(converted);
        Assert.NotEqual(0ul, ((IHomeTrack)converted).Tracker);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Vers Let's Go ----------

    [Fact]
    public void Transfer_FromYIntoLetsGo_KeepsMovesOfTheGame_ItemBackToBag()
    {
        var y = SwitchSaves.Y();
        var before = SaveBag.ReadItems(y, BagPlace.Bag).GetValueOrDefault(Leftovers);
        // Frotte-Frimousse n'existe pas dans Let's Go : elle part ; Ruse y existe, même si Pikachu ne l'y apprend pas : elle reste.
        var session = OpenPair(y, SwitchSaves.LetsGo(), Holding(YPikachu(Nuzzle, TailWhip, Feint, ThunderShock), Leftovers));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.IsType<PB7>(arrived);
        Assert.Equal(Pikachu, arrived.Species);
        Assert.Equal([TailWhip, Feint, ThunderShock], Moves(arrived));
        Assert.Equal(arrived.GetMovePP(TailWhip, 0), arrived.Move1_PP);
        Assert.Equal(0, arrived.HeldItem);
        Assert.Equal(Leftovers, transfer.ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag)[Leftovers]);
    }

    [Fact]
    public void Transfer_FromYIntoLetsGo_NoMoveLeft_TakesLevelUpMoves()
    {
        // La conversion de PKHeX vers Let's Go laisse le Pokémon sans aucune attaque.
        var session = OpenPair(SwitchSaves.Y(), SwitchSaves.LetsGo(), YPikachu(Nuzzle));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var moves = Moves(session.Target.GetSlot(transfer.Box, transfer.Slot)!);
        Assert.Contains(ThunderShock, moves);
        Assert.DoesNotContain(Nuzzle, moves);
    }

    [Fact]
    public void TransferProblem_IntoLetsGo_GreysSpeciesAbsentFromLetsGo()
    {
        var y = SwitchSaves.Y();
        var session = OpenPair(y, SwitchSaves.LetsGo(), SwitchSaves.Legal(y, Fennekin), SwitchSaves.Legal(y, Pikachu));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 0));
        Assert.Null(session.TransferProblem(0, 1));
    }

    [Fact]
    public void Withdrawal_FromYIntoLetsGo_RefusesItemUnknownToLetsGo()
    {
        // Le stockage interne n'a pas de sac où rendre l'objet : le retrait est refusé, comme pour HOME.
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.LetsGo(), Holding(YPikachu(ThunderShock), Leftovers), out var error));
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", error);

        var converted = SaveSession.PrepareFor(SwitchSaves.LetsGo(), YPikachu(ThunderShock), out error);
        Assert.True(converted is not null, error);
        Assert.Equal([ThunderShock], Moves(converted));
    }

    // ---------- Validation ----------

    [Theory]
    [InlineData("Ultra-Soleil", "us.sav")]
    [InlineData("Let's Go", "lgpe.sav")]
    [InlineData("Épée", "epee.sav")]
    [InlineData("Légendes Arceus", "pla.sav")]
    [InlineData("Écarlate", "ecarlate.sav")]
    public async Task Commit_FromY_RewritesBothSaves(string game, string file)
    {
        var y = SwitchSaves.Y();
        var leftovers = SaveBag.ReadItems(y, BagPlace.Bag).GetValueOrDefault(Leftovers);
        y.SetBoxSlotAtIndex(Holding(SwitchSaves.Legal(y, Pikachu), Leftovers), 0, 0);
        var session = await _db.OpenStoredAsync("sacha", "y.sav", y.Write().ToArray());
        Assert.True((await _db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(Game(game)))).Ok);
        int sourceId = _db.StoredSaveId("sacha", "y.sav"), targetId = _db.StoredSaveId("sacha", file);
        Assert.Null(await _db.Bank().OpenTargetAsync("sacha", targetId, session));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = session.Target!.Transfers[0];

        await _db.Bank().CommitAsync("sacha", session);

        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(sourceId), out var source));
        Assert.Equal(0, source!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.True(SaveUtil.TryGetSaveFile(_db.StoredData(targetId), out var target));
        var arrived = target!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
        Assert.Equal(Pikachu, arrived.Species);
        // Ultra-Soleil, Épée et Écarlate gardent les Restes ; Let's Go et Légendes Arceus n'ont pas d'objet tenu : ils reviennent dans le sac de Y.
        var returned = game is "Let's Go" or "Légendes Arceus" ? 1 : 0;
        Assert.Equal(Leftovers * (1 - returned), arrived.HeldItem);
        Assert.Equal(leftovers + returned, SaveBag.ReadItems(source, BagPlace.Bag).GetValueOrDefault(Leftovers));
    }
}
