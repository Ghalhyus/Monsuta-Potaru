using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts entre jeux de la même génération (choix de l'utilisateur, 2026-12-08), de la 1re à la 9e :
/// <list type="bullet">
/// <item>même format (Rouge → Bleu, Noire → Noire 2, Y → Rubis Oméga, Épée → Bouclier…) : règles de HOME sur la page
/// « Transfert » seulement (attaques interdites retirées, traceur HOME en 8G et 9G, objet inconnu rendu au sac) ; le retrait
/// du stockage interne garde le Pokémon tel quel ;</item>
/// <item>la 8e génération entre elle (Épée, Diamant Étincelant, Légendes Arceus) : comme HOME, dans tous les sens ;</item>
/// <item>Soleil / Lune / Ultra → Let's Go : comme depuis la 6e (illégal à l'arrivée). Let's Go → 7G : PKHeX ne sait pas
/// (« NoTransferRoute »), refusé.</item>
/// </list>
/// Vraies sauvegardes de l'utilisateur (<see cref="SwitchSaves.Old"/>, <see cref="SwitchSaves.Black"/>…) et sauvegardes
/// Switch fabriquées (autre dresseur pour la cible : <c>tid: 1</c>).
/// </summary>
public sealed class SameGenerationTransferTests
{
    private const int Leftovers = 234;
    private const ushort Pikachu = 25, Patrat = 504;
    private const ushort Tackle = 33, Leer = 43, HydroPump = 56;

    /// <summary>Une sauvegarde de ce jeu : vraie jusqu'à la 7e génération, fabriquée ensuite (cible : autre dresseur).</summary>
    private static SaveFile Game(string game) => game switch
    {
        "Noire" => SwitchSaves.Black(),
        "Noire 2" => SwitchSaves.Black2(),
        "Y" => SwitchSaves.Y(),
        "Rubis Oméga" => SwitchSaves.OmegaRuby(),
        "Ultra-Soleil" => SwitchSaves.UltraSun(),
        "Let's Go" => SwitchSaves.LetsGo(),
        "Let's Go Évoli" => SwitchSaves.LetsGo(tid: 1, version: GameVersion.GE),
        "Épée" => SwitchSaves.Sword(),
        "Bouclier" => SwitchSaves.Sword(tid: 1, version: GameVersion.SH),
        "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(),
        "Perle Scintillante" => SwitchSaves.BrilliantDiamond(tid: 1, version: GameVersion.SP),
        "Légendes Arceus" => SwitchSaves.Arceus(),
        "Écarlate" => SwitchSaves.Scarlet(),
        "Violet" => SwitchSaves.Scarlet(tid: 1, version: GameVersion.VL),
        _ => SwitchSaves.Old(game),
    };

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
    [InlineData("rouge.sav", "bleu.sav")]
    [InlineData("argent.sav", "argent.sav")]
    [InlineData("rubis.sav", "rouge-feu.sav")]
    [InlineData("vert-feuille.sav", "rubis.sav")]
    [InlineData("perle.sav", "heartgold.sav")]
    [InlineData("soulsilver.sav", "perle.sav")]
    [InlineData("Noire", "Noire 2")]
    [InlineData("Y", "Rubis Oméga")]
    [InlineData("Ultra-Soleil", "Let's Go")]
    [InlineData("Let's Go", "Let's Go Évoli")]
    [InlineData("Épée", "Bouclier")]
    [InlineData("Épée", "Diamant Étincelant")]
    [InlineData("Diamant Étincelant", "Légendes Arceus")]
    [InlineData("Légendes Arceus", "Épée")]
    [InlineData("Diamant Étincelant", "Perle Scintillante")]
    [InlineData("Écarlate", "Violet")]
    public void SameGeneration_IsATarget(string from, string to)
    {
        var source = Game(from);
        var target = Game(to);

        Assert.True(GenerationTransfer.CanTransfer(source, target));
        Assert.Contains(target.Version, GenerationTransfer.TargetVersions(source));
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
    }

    [Theory]
    [InlineData("Let's Go", "Ultra-Soleil", "Le transfert de Let's Go, Pikachu vers Ultra-Soleil n'est pas encore possible.")]
    [InlineData("Écarlate", "Diamant Étincelant", "Le transfert d'Écarlate vers Diamant Étincelant n'est pas encore possible.")]
    [InlineData("Ultra-Soleil", "perle.sav", "Le transfert d'Ultra-Soleil vers Perle n'est pas encore possible.")] // reconnue d'après ses Pokémon
    [InlineData("Ultra-Soleil", "Noire", "Le transfert d'Ultra-Soleil vers Noire n'est pas encore possible.")]
    public void OlderGenerationOrLetsGoInto7G_Refused(string from, string to, string message)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(Game(from)), "source", out var error), error);

        Assert.False(session.OpenTarget(99, 1, SwitchSaves.File(Game(to)), "cible", out error));
        Assert.Equal(message, error);
        Assert.Null(session.Target);
    }

    // ---------- Même format : règles de HOME sur la page « Transfert » ----------

    [Theory]
    [InlineData("rouge.sav", "bleu.sav")]
    [InlineData("argent.sav", "argent.sav")]
    [InlineData("vert-feuille.sav", "rouge-feu.sav")]
    [InlineData("heartgold.sav", "perle.sav")]
    [InlineData("soulsilver.sav", "heartgold.sav")]
    [InlineData("Noire", "Noire 2")]
    [InlineData("Noire 2", "Noire")]
    [InlineData("Y", "Rubis Oméga")]
    public void Transfer_EveryRealPokemon_SameFormat_ArrivesWithItsItem_LegalStaysLegal(string from, string to)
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
        Assert.NotEmpty(originals);
        Assert.True(SaveUtil.TryGetSaveFile(target.Write(), out var reread));
        foreach (var (original, transfer) in originals.Zip(target.Transfers))
        {
            Assert.Equal(0, transfer.ReturnedItem);
            var arrived = reread!.GetBoxSlotAtIndex(transfer.Box, transfer.Slot);
            Assert.Equal(target.Save.PKMType, arrived.GetType());
            Assert.Equal((original.Species, original.Form, original.HeldItem), (arrived.Species, arrived.Form, arrived.HeldItem));
            if (!new LegalityAnalysis(original).Valid)
                continue;
            Assert.Equal(Moves(original), Moves(arrived));
            Assert.Empty(SwitchSaves.Illegalities(arrived));
        }
    }

    /// <summary>Ratentif légal de Noire avec Charge et Hydrocanon (qu'il ne peut pas apprendre).</summary>
    private static PKM PatratWithIllegalMove()
    {
        var pk = SwitchSaves.Legal(SwitchSaves.Black(), Patrat);
        pk.SetMoves([Tackle, HydroPump]);
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    [Fact]
    public void Transfer_SameFormat_KeepsMovesOfTheGame_EvenIfTheSpeciesCannotLearnThem()
    {
        var session = OpenPair(SwitchSaves.Black(), SwitchSaves.Black2(), PatratWithIllegalMove());

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal([Tackle, HydroPump], Moves(session.Target.GetSlot(transfer.Box, transfer.Slot)!)); // choix de l'utilisateur, 2026-12-20
    }

    private const ushort Groudon = 383, PrecipiceBlades = 619;

    [Fact]
    public void Transfer_OmegaRubyGroudonIntoY_ForgetsPrecipiceBlades_AbsentFromXY()
    {
        // Lame Pangéenne (619) n'existe que depuis Rubis Oméga / Saphir Alpha : X / Y s'arrêtent à 617. PKHeX la juge
        // valide pour ce Groudon : elle doit partir quand même, le Pokémon passe.
        var ruby = SwitchSaves.OmegaRuby();
        var groudon = SwitchSaves.Legal(ruby, Groudon);
        Assert.Contains(PrecipiceBlades, Moves(groudon));
        var y = SwitchSaves.Y();
        var session = OpenPair(ruby, y, groudon);

        Assert.Null(session.TransferProblem(0, 0));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        Assert.Equal(Moves(groudon).Where(m => m != PrecipiceBlades), Moves(arrived));
        Assert.All(Moves(arrived), m => Assert.True(m <= y.MaxMoveID));
    }

    [Fact]
    public void Transfer_OnlyMovesAbsentFromXY_GetsLevelUpMoves()
    {
        var ruby = SwitchSaves.OmegaRuby();
        var groudon = SwitchSaves.Legal(ruby, Groudon);
        groudon.SetMoves([PrecipiceBlades]);
        groudon.HealPP();
        groudon.RefreshChecksum();
        var y = SwitchSaves.Y();
        var session = OpenPair(ruby, y, groudon);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.NotEmpty(Moves(arrived));
        Assert.All(Moves(arrived), m => Assert.True(m <= y.MaxMoveID));
    }

    [Fact]
    public void Transfer_EveryRealPokemon_OmegaRubyIntoY()
    {
        var source = SwitchSaves.OmegaRuby();
        var y = SwitchSaves.Y();
        var session = OpenPair(source, y);
        int passed = 0;
        for (int box = 0; box < source.BoxCount; box++)
        for (int slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { Species: not 0 } pk)
                continue;
            Assert.Null(session.TransferProblem(box, slot));
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
            var transfer = session.Target!.Transfers[^1];
            Assert.Equal(pk.Species == Pikachu ? 0 : pk.Form, session.Target.GetSlot(transfer.Box, transfer.Slot)!.Form); // Pikachu Cosplay : forme absente de X / Y
            passed++;
        }

        Assert.True(passed > 100);
        Assert.All(session.Target!.Transfers, t => Assert.All(Moves(session.Target.GetSlot(t.Box, t.Slot)!), m => Assert.True(m <= y.MaxMoveID)));
    }

    [Fact]
    public void Withdrawal_OmegaRubyGroudonIntoY_ForgetsOnlyPrecipiceBlades()
    {
        // Retrait du stockage interne (et boîte de réception de la GTS) : seules les attaques absentes du jeu partent.
        var groudon = SwitchSaves.Legal(SwitchSaves.OmegaRuby(), Groudon);
        groudon.Move1 = HydroPump; // que Groudon ne peut pas apprendre : gardée au retrait
        groudon.RefreshChecksum();
        Assert.Contains(PrecipiceBlades, Moves(groudon));
        var y = SwitchSaves.Y();

        var withdrawn = SaveSession.PrepareFor(y, groudon, out var error);

        Assert.True(withdrawn is not null, error);
        Assert.Equal(Moves(groudon).Where(m => m != PrecipiceBlades), Moves(withdrawn!));
        Assert.Contains(PrecipiceBlades, Moves(groudon)); // l'original n'est pas touché
    }

    [Fact]
    public void InternalTrade_OmegaRubyGroudonIntoY_ForgetsOnlyPrecipiceBlades()
    {
        // Échange interne (et échanges entre amis, GTS) : même règle que le retrait.
        var groudon = SwitchSaves.Legal(SwitchSaves.OmegaRuby(), Groudon);
        groudon.Move1 = HydroPump; // que Groudon ne peut pas apprendre : gardée
        groudon.RefreshChecksum();
        var y = SwitchSaves.Y();

        var received = TradeService.ConvertFor(groudon, y);

        Assert.NotNull(received);
        Assert.Equal(Moves(groudon).Where(m => m != PrecipiceBlades), Moves(received));
        Assert.Contains(PrecipiceBlades, Moves(groudon)); // l'original n'est pas touché

        groudon.SetMoves([PrecipiceBlades]);
        var onlyAbsent = TradeService.ConvertFor(groudon, y);
        Assert.NotNull(onlyAbsent);
        Assert.NotEmpty(Moves(onlyAbsent));
        Assert.All(Moves(onlyAbsent), m => Assert.True(m <= y.MaxMoveID));
    }

    [Fact]
    public void Withdrawal_OnlyMovesAbsentFromXY_GetsLevelUpMoves()
    {
        var groudon = SwitchSaves.Legal(SwitchSaves.OmegaRuby(), Groudon);
        groudon.SetMoves([PrecipiceBlades]);
        groudon.RefreshChecksum();
        var y = SwitchSaves.Y();

        var withdrawn = SaveSession.PrepareFor(y, groudon, out var error);

        Assert.True(withdrawn is not null, error);
        Assert.NotEmpty(Moves(withdrawn!));
        Assert.All(Moves(withdrawn!), m => Assert.True(m <= y.MaxMoveID));
    }

    [Fact]
    public void Withdrawal_SameFormat_KeepsThePokemonAsItIs()
    {
        // Retrait du stockage interne vers un jeu du même format : rien ne change (les règles de HOME ne servent qu'au transfert).
        var pk = PatratWithIllegalMove();

        var withdrawn = SaveSession.PrepareFor(SwitchSaves.Black2(), pk, out var error);

        Assert.True(withdrawn is not null, error);
        Assert.Equal([Tackle, HydroPump], Moves(withdrawn!));
    }

    [Fact]
    public void Transfer_SwordToShield_GetsHomeTracker_KeepsItem()
    {
        var sword = SwitchSaves.Sword();
        var pikachu = SwitchSaves.Legal(sword, Pikachu);
        pikachu.HeldItem = Leftovers;
        pikachu.RefreshChecksum();
        Assert.Equal(0ul, ((IHomeTrack)pikachu).Tracker);
        var session = OpenPair(sword, Game("Bouclier"), pikachu);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Equal(Leftovers, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    // ---------- La 8e génération entre elle, comme HOME ----------

    [Theory]
    [InlineData("Épée", "Diamant Étincelant")]
    [InlineData("Diamant Étincelant", "Épée")]
    [InlineData("Légendes Arceus", "Épée")]
    [InlineData("Épée", "Légendes Arceus")]
    [InlineData("Diamant Étincelant", "Légendes Arceus")]
    public void Transfer_BetweenEighthGenerationGames_LikeHome(string from, string to)
    {
        var source = Game(from);
        var target = to switch
        {
            "Épée" => SwitchSaves.Sword(tid: 1),
            "Diamant Étincelant" => SwitchSaves.BrilliantDiamond(tid: 1),
            _ => SwitchSaves.Arceus(tid: 1),
        };
        var session = OpenPair(source, target, SwitchSaves.Legal(source, Pikachu));

        Assert.Null(session.TransferProblem(0, 0));
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.Equal(target.PKMType, arrived.GetType());
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public void Transfer_SwordIntoArceus_ItemBackToBag()
    {
        // Légendes Arceus n'a pas d'objet tenu.
        var sword = SwitchSaves.Sword();
        var pikachu = SwitchSaves.Legal(sword, Pikachu);
        pikachu.HeldItem = Leftovers;
        pikachu.RefreshChecksum();
        var session = OpenPair(sword, SwitchSaves.Arceus(tid: 1), pikachu);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        Assert.Equal(Leftovers, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Equal(0, session.Target.GetSlot(0, 0)!.HeldItem);
    }

    [Fact]
    public void Withdrawal_FromBrilliantDiamondIntoSword_HomeTrackerAndItem()
    {
        // Même conversion partout entre formats différents : retrait du stockage interne, GTS, Échange interne.
        var pikachu = SwitchSaves.Legal(SwitchSaves.BrilliantDiamond(), Pikachu);
        pikachu.HeldItem = Leftovers;
        pikachu.RefreshChecksum();
        var sword = SwitchSaves.Sword(tid: 1);

        var converted = SaveSession.PrepareFor(sword, pikachu, out var error);

        Assert.True(converted is not null, error);
        Assert.NotEqual(0ul, ((IHomeTrack)converted!).Tracker);
        Assert.Equal(Leftovers, converted.HeldItem);
        Assert.Equal(Leftovers, TradeService.ConvertFor(pikachu, sword)!.HeldItem);
    }

    // ---------- Soleil / Lune / Ultra → Let's Go ----------

    [Fact]
    public void Transfer_UltraSunIntoLetsGo_ArrivesIllegal_WithLetsGoMoves()
    {
        var us = SwitchSaves.UltraSun();
        Assert.True(GenerationTransfer.ArrivesIllegal(us, SwitchSaves.LetsGo()));
        Assert.False(GenerationTransfer.ArrivesIllegal(SwitchSaves.Y(), SwitchSaves.OmegaRuby()));
        var session = OpenPair(us, SwitchSaves.LetsGo(), SwitchSaves.Legal(us, Pikachu), SwitchSaves.Legal(us, 722));

        Assert.Equal(SaveSession.SpeciesAbsentRefusal, session.TransferProblem(0, 1)); // Brindibou : absent de Let's Go
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);

        var arrived = session.Target!.GetSlot(0, 0)!;
        Assert.IsType<PB7>(arrived);
        Assert.NotEmpty(Moves(arrived));
    }
}
