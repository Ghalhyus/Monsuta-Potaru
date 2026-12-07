using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X / Y, Rubis Oméga / Saphir Alpha) vers la 7e : Soleil / Lune / Ultra, comme par
/// Pokémon Bank (pas de traceur HOME, objet tenu gardé), et Let's Go (choix de l'utilisateur, aucun vrai jeu ne le fait :
/// tout y arrive illégal pour PKHeX, l'objet retourne au sac, seules les attaques que l'espèce apprend dans Let's Go
/// restent). Vraies sauvegardes de l'utilisateur : <c>y.sav</c>, <c>rubis-omega.sav</c>, <c>ultra-soleil.sav</c>.
/// </summary>
public sealed class Gen6TransferTests : IDisposable
{
    private const int Leftovers = 234;
    private const ushort Pikachu = 25, Fennekin = 653;
    private const ushort TailWhip = 39, ThunderShock = 84, Feint = 364, Nuzzle = 609;

    /// <summary>Case du Pikachu Cosplay (forme 1) dans la boîte 1 de <c>rubis-omega.sav</c>.</summary>
    private const int CosplaySlot = 20;

    private readonly TestDatabase _db = new("sacha");

    public void Dispose() => _db.Dispose();

    /// <summary>Une sauvegarde de ce jeu : sources de la 6e génération, cibles de la 7e.</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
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
    public void TargetVersions_FromGen6_AreSunMoonUltraAndLetsGo()
    {
        var expected = new[] { GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM, GameVersion.GP, GameVersion.GE };

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(SwitchSaves.Y()).Order());
        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(SwitchSaves.OmegaRuby()).Order());
    }

    [Fact]
    public void OpenTarget_FromY_RefusesNewerGenerationsForNow()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Y()), "y", out var error), error);

        Assert.False(session.OpenTarget(2, 1, SwitchSaves.File(SwitchSaves.Sword()), "epee", out error));
        Assert.Equal("Le transfert d'Y vers Épée n'est pas encore possible.", error);
        Assert.True(session.OpenTarget(3, 1, SwitchSaves.File(SwitchSaves.UltraSun()), "us", out error), error);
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
    public void TransferProblem_CosplayPikachu_GreyedInFrench(string target)
    {
        var session = OpenPair(SwitchSaves.OmegaRuby(), Game(target));
        Assert.Equal((Pikachu, (byte)1), (session.GetSlot(0, CosplaySlot)!.Species, session.GetSlot(0, CosplaySlot)!.Form));

        Assert.Equal(SaveSession.CosplayPikachuRefusal, session.TransferProblem(0, CosplaySlot));
        Assert.False(session.TryTransfer(0, CosplaySlot, -1, -1, out var error));
        Assert.Equal(SaveSession.CosplayPikachuRefusal, error);
    }

    [Fact]
    public void InternalTrade_FromYIntoUltraSun_KeepsItem_NoHomeTracker()
    {
        var converted = TradeService.ConvertFor(Holding(SwitchSaves.Legal(SwitchSaves.Y(), Pikachu), Leftovers), SwitchSaves.UltraSun());

        Assert.NotNull(converted);
        Assert.IsType<PK7>(converted);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Vers Let's Go ----------

    [Fact]
    public void Transfer_FromYIntoLetsGo_KeepsLearnableMoves_ItemBackToBag()
    {
        var y = SwitchSaves.Y();
        var before = SaveBag.ReadItems(y, BagPlace.Bag).GetValueOrDefault(Leftovers);
        // Câlinerie et Ruse n'existent pas pour Pikachu dans Let's Go : elles partent, les autres restent dans leur ordre.
        var session = OpenPair(y, SwitchSaves.LetsGo(), Holding(YPikachu(Nuzzle, TailWhip, Feint, ThunderShock), Leftovers));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.IsType<PB7>(arrived);
        Assert.Equal(Pikachu, arrived.Species);
        Assert.Equal([TailWhip, ThunderShock], Moves(arrived));
        Assert.Equal(arrived.GetMovePP(TailWhip, 0), arrived.Move1_PP);
        Assert.Equal(0, arrived.HeldItem);
        Assert.Equal(Leftovers, transfer.ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag)[Leftovers]);
    }

    [Fact]
    public void Transfer_FromYIntoLetsGo_NoLearnableMoveLeft_TakesLevelUpMoves()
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
        // Ultra-Soleil garde les Restes ; Let's Go n'a pas d'objet tenu : ils reviennent dans le sac de Y.
        var returned = game == "Let's Go" ? 1 : 0;
        Assert.Equal(Leftovers * (1 - returned), arrived.HeldItem);
        Assert.Equal(leftovers + returned, SaveBag.ReadItems(source, BagPlace.Bag).GetValueOrDefault(Leftovers));
    }
}
