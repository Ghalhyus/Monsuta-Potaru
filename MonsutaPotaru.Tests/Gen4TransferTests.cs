using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 4e génération (Diamant / Perle, Platine, HeartGold / SoulSilver) vers la 5e (Noire / Blanche, Noire 2 /
/// Blanche 2), comme par Poké Transfer, avec deux choix de l'utilisateur (2026-12-09) : <b>objet tenu gardé</b> s'il
/// existe en 5G (le vrai jeu le renvoie au sac ; une CT tenue, possible en 4G seulement, retourne au sac) et <b>CS
/// gardées</b> (le vrai jeu refuse un Pokémon qui en connaît ; PKHeX le juge légal en 5G). Œufs et Pichu Troizépi refusés,
/// comme dans le vrai jeu ; pas de traceur HOME.
/// Vraies sauvegardes de l'utilisateur : <c>perle.sav</c>, <c>heartgold.sav</c>, <c>soulsilver.sav</c> (sources),
/// <c>noir.sav</c>, <c>noire-2.sav</c> (cibles) ; Platine fabriquée (<see cref="SaveSessionTests.CreatePlatinumSave"/>).
/// </summary>
public sealed class Gen4TransferTests
{
    private const ushort Pichu = 172, Bidoof = 399;
    private const ushort Tackle = 33;
    private const int Leftovers = 234, Tm01 = 328;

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
        _ => SwitchSaves.Black(),
    };

    private static ushort[] Moves(PKM pk) => [.. new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)];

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
    public void TargetVersions_FromGen4_AreFourthAndFifthGenerationGames(string game)
    {
        GameVersion[] expected =
        [
            GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS, GameVersion.DP, GameVersion.HGSS,
            GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(Game(game)).Order());
        Assert.True(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Black()));
        Assert.False(GenerationTransfer.CanTransfer(SwitchSaves.Black(), Game(game))); // pas encore de retour : « sans retour »
        Assert.False(GenerationTransfer.ArrivesIllegal(Game(game), SwitchSaves.Black2()));
        Assert.False(GenerationTransfer.CanTransfer(Game(game), SwitchSaves.Y())); // 4G → 6G : plus tard
    }

    // ---------- Tous les vrais Pokémon ----------

    [Theory]
    [InlineData("Perle", "Noire")]
    [InlineData("HeartGold", "Noire")]
    [InlineData("SoulSilver", "Noire 2")]
    [InlineData("Platine", "Noire 2")]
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
            Assert.IsType<PK5>(arrived);
            Assert.Equal(original.Species, arrived.Species);
            Assert.Equal(original.PID, arrived.PID);
            Assert.Equal(original.HeldItem, arrived.HeldItem + transfer.ReturnedItem);
            Assert.Equal(Moves(original), Moves(arrived)); // CS comprises (choix de l'utilisateur)
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    [Fact]
    public void Transfer_FromPearl_PokemonKnowingHiddenMoves_KeepThem()
    {
        // Le vrai Poké Transfer les refuse ; l'utilisateur a choisi de les laisser passer (PKHeX les juge légaux en 5G).
        var session = OpenPair(Game("Perle"), SwitchSaves.Black());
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

    [Fact]
    public void Transfer_HeldTm_GoesBackToSourceBag()
    {
        // Une CT se tient en 4G, pas en 5G : elle retourne dans le sac de HeartGold, le Pokémon passe sans elle.
        var hg = Game("HeartGold");
        var key = SaveBag.BagKey(hg, Tm01);
        Assert.NotEqual(Tm01, key); // le sac range les CT par capacité
        var before = SaveBag.ReadItems(hg).GetValueOrDefault(key);
        var session = OpenPair(hg, SwitchSaves.Black(), HoldingBidoof(hg, Tm01));

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal(Tm01, transfer.ReturnedItem);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(0, arrived.HeldItem);
        Assert.Equal(Bidoof, arrived.Species);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));

        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(Tm01, session.GetSlot(0, 0)!.HeldItem);
        Assert.Equal(before, SaveBag.ReadItems(session.Save!).GetValueOrDefault(key));
    }

    [Fact]
    public void Withdrawal_FromBank_Gen4IntoBlack_KeepsItem_RefusesHeldTm()
    {
        var hg = Game("HeartGold");
        var black = SwitchSaves.Black();

        var converted = SaveSession.PrepareFor(black, HoldingBidoof(hg, Leftovers), out var error);
        Assert.True(converted is not null, error);
        black.SetBoxSlotAtIndex(converted, 0, 0);
        var arrived = black.GetBoxSlotAtIndex(0, 0);
        Assert.IsType<PK5>(arrived);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Equal([Tackle], Moves(arrived));
        Assert.Empty(SwitchSaves.Illegalities(arrived));

        // Depuis le stockage interne, pas de sac de départ où rendre la CT : refusé.
        Assert.Null(SaveSession.PrepareFor(black, HoldingBidoof(hg, Tm01), out error));
        Assert.Equal("Objet tenu absent de ce jeu : CT01.", error);
    }

    [Fact]
    public void InternalTrade_FromHeartGoldIntoBlack_KeepsItem()
    {
        var converted = TradeService.ConvertFor(HoldingBidoof(Game("HeartGold"), Leftovers), SwitchSaves.Black());

        Assert.IsType<PK5>(converted);
        Assert.Equal(Leftovers, converted.HeldItem);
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

    [Fact]
    public void SpikyEaredPichu_RefusedInFrench()
    {
        // Le Pichu Troizépi (événement de HeartGold / SoulSilver) n'existe qu'en 4G : le vrai Poké Transfer le refuse.
        var hg = Game("HeartGold");
        var pichu = SwitchSaves.Legal(hg, Pichu);
        pichu.Form = 1;
        pichu.RefreshChecksum();
        var session = OpenPair(hg, SwitchSaves.Black(), pichu);

        Assert.Equal(SaveSession.SpikyPichuRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.SpikyPichuRefusal, error);
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Black(), pichu, out error));
        Assert.Equal(SaveSession.SpikyPichuRefusal, error);
    }
}
