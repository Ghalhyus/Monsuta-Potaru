using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire / Blanche, Noire 2 / Blanche 2) vers la 6e (X / Y, Rubis Oméga / Saphir Alpha),
/// comme par Poké Transporter et Pokémon Bank : pas de traceur HOME, attaques gardées, et <b>objet tenu gardé</b> (choix de
/// l'utilisateur, le vrai Poké Transporter le renvoie au sac ; la conversion de PKHeX le retire toujours).
/// Vraies sauvegardes de l'utilisateur : <c>noir.sav</c>, <c>noire-2.sav</c> (sources, Pokémon tous légaux), <c>y.sav</c>,
/// <c>rubis-omega.sav</c> (cibles).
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
    public void TargetVersions_FromGen5_AreSixthGenerationGames(string game)
    {
        GameVersion[] expected = [GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(Game(game)).Order());
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Y()));
    }

    [Fact]
    public void OpenTarget_FromBlack_SixthGenerationOnly()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Black()), "noir", out var error), error);

        Assert.False(session.OpenTarget(2, 1, SwitchSaves.File(SwitchSaves.UltraSun()), "us", out error));
        Assert.Equal("Le transfert de Noire vers Ultra-Soleil n'est pas encore possible.", error);
        Assert.False(session.OpenTarget(3, 1, SwitchSaves.File(SwitchSaves.Black2()), "n2", out error));
        Assert.True(session.OpenTarget(4, 1, SwitchSaves.File(SwitchSaves.Y()), "y", out error), error);
    }

    // ---------- Retrait du stockage interne, Échange interne ----------

    [Theory]
    [InlineData("Noire", "Y")]
    [InlineData("Noire", "Rubis Oméga")]
    [InlineData("Noire 2", "Y")]
    [InlineData("Noire 2", "Rubis Oméga")]
    public void Withdrawal_FromGen5IntoGen6_StaysLegal_WithItemAndMoves(string from, string to)
    {
        var target = Game(to);

        var converted = SaveSession.PrepareFor(target, HoldingPatrat(Game(from)), out var error);
        Assert.True(converted is not null, error);
        target.SetBoxSlotAtIndex(converted, 0, 0);

        var arrived = target.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK6>(arrived);
        Assert.Equal(Patrat, arrived.Species);
        Assert.Equal(Leftovers, arrived.HeldItem); // PKHeX seul le retire
        Assert.Equal([Tackle, Leer], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void InternalTrade_FromBlackIntoY_KeepsItem()
    {
        var converted = TradeService.ConvertFor(HoldingPatrat(SwitchSaves.Black()), SwitchSaves.Y());

        Assert.NotNull(converted);
        Assert.IsType<PK6>(converted);
        Assert.Equal(Leftovers, converted.HeldItem);
    }

    // ---------- Page « Transfert » : sauvegarde vers sauvegarde ----------

    [Theory]
    [InlineData("Noire", "Y")]
    [InlineData("Noire", "Rubis Oméga")]
    [InlineData("Noire 2", "Y")]
    [InlineData("Noire 2", "Rubis Oméga")]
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
}
