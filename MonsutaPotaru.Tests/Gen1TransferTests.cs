using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 1re génération (Rouge, Bleu, Vert, Jaune) vers la 2e (Or, Argent, Cristal), comme par le vrai Time
/// Capsule (choix de l'utilisateur, 2026-12-11) : conversion de PKHeX, objet tenu tiré du taux de capture (un Ronflex arrive
/// avec des Restes), toutes les attaques gardées, Pokémon légal à l'arrivée ; pas d'échange entre une cartouche japonaise et
/// une non japonaise, ni vers Or / Argent coréens ; « sans retour » tant que 2G → 1G n'existe pas. Vraies sauvegardes de
/// l'utilisateur : <c>rouge.sav</c> et <c>bleu.sav</c> en départ, <c>argent.sav</c> en arrivée ; Rouge japonais fabriqué.
/// </summary>
public sealed class Gen1TransferTests
{
    private const ushort Snorlax = 143, Onix = 95, Pikachu = 25;
    private const ushort Tackle = 33, Peck = 64, Thunderbolt = 85, ThunderShock = 84;

    /// <summary>Objets au numéro de la 4e génération et suivantes : la « Baie » et la « Baie Amère » d'Or / Argent / Cristal, les Restes.</summary>
    private const int OranBerry = 155, PersimBerry = 156, Leftovers = 234;

    private static int Gen2Item(int item) => ItemConverter.GetItemOld2((ushort)item);

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    /// <summary>Ronflex niveau 30 de « SACHA » (taux de capture 25, comme dans le jeu), Charge et Picpic (que Ronflex n'apprend pas).</summary>
    private static PK1 Pokemon(bool japanese = false)
    {
        var pk = new PK1(japanese)
        {
            Species = Snorlax,
            CatchRate = 25,
            OriginalTrainerName = japanese ? "サトシ" : "SACHA",
            TID16 = 4321,
            Move1 = Tackle,
            Move2 = Peck,
            Move1_PPUps = 2,
        };
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Snorlax, japanese ? (int)LanguageID.Japanese : (int)LanguageID.French, 1);
        pk.HealPP();
        return pk;
    }

    /// <summary>Rouge (japonais si <paramref name="japanese"/>) avec <paramref name="pokemon"/> dans sa première boîte, ouvert, et Argent comme cible.</summary>
    private static SaveSession OpenPair(SaveFile source, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, Silver().Write().ToArray(), "cible", out error), error);
        return session;
    }

    private static PKM Arrived(SaveSession session, PendingTransfer transfer) => session.Target!.GetSlot(transfer.Box, transfer.Slot)!;

    // ---------- Paires ----------

    public static TheoryData<SaveFile> Sources() =>
        [SwitchSaves.Old("rouge.sav"), SwitchSaves.Old("bleu.sav"), new SAV1(LanguageID.French, GameVersion.YW), new SAV1(LanguageID.Japanese, GameVersion.GN)];

    [Theory]
    [MemberData(nameof(Sources))]
    public void TargetVersions_FromGen1_AreItsOwnAndSecondGenerationGames(SaveFile source)
    {
        GameVersion[] expected =
        [
            GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB,
            GameVersion.GD, GameVersion.SI, GameVersion.C, GameVersion.GS,
        ];

        Assert.Equal(expected.Order(), GenerationTransfer.TargetVersions(source).Order());
        foreach (var target in new SaveFile[] { Silver(), new SAV2(LanguageID.French, GameVersion.C), new SAV2(LanguageID.Japanese, GameVersion.GS) })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.False(GenerationTransfer.ArrivesIllegal(source, target)); // le vrai Time Capsule
            Assert.False(GenerationTransfer.CanTransfer(target, source)); // pas encore de retour : « sans retour »
        }
        Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS))); // pas de Time Capsule
        Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Old("rouge-feu.sav"))); // la 3G viendra ensuite
    }

    // ---------- Conversion ----------

    [Theory]
    [InlineData("rouge.sav")]
    [InlineData("bleu.sav")]
    public void RealSave_EveryPokemon_ArrivesAsByTheTimeCapsule(string file)
    {
        // Tous les Pokémon des boîtes passent : identité, DV, expérience et attaques gardés ; objet d'après le taux de
        // capture ; légal à l'arrivée s'il l'était au départ (le Mew de l'utilisateur ne l'est pas).
        var session = OpenPair(SwitchSaves.Old(file));
        var source = session.Save!;
        var moving = new List<PKM>();
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not { } pk)
                continue;
            moving.Add(pk.Clone());
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        Assert.NotEmpty(moving);
        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        Assert.Equal(moving.Count, arrived.Count);
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = ((PK1)moving[i], arrived[i]);
            Assert.IsType<PK2>(to);
            Assert.Equal((from.Species, from.EXP, from.Nickname, from.OriginalTrainerName, from.TID16),
                (to.Species, to.EXP, to.Nickname, to.OriginalTrainerName, to.TID16));
            Assert.Equal((from.IV_ATK, from.IV_DEF, from.IV_SPE, from.IV_SPA), (to.IV_ATK, to.IV_DEF, to.IV_SPE, to.IV_SPA));
            Assert.Equal(from.Moves, to.Moves);
            Assert.NotEqual(0, to.HeldItem); // un objet pour chaque taux de capture de ces sauvegardes
            Assert.Equal(new LegalityAnalysis(from).Valid, new LegalityAnalysis(to).Valid);
        }
        var onix = arrived.First(p => p.Species == Onix);
        Assert.Equal(Gen2Item(PersimBerry), onix.HeldItem); // taux de capture 45 : « Baie Amère »
        Assert.Contains(arrived, p => p.HeldItem == Gen2Item(OranBerry)); // 255 et 190 : « Baie »
        Assert.All(session.Target.Transfers, t => Assert.Equal(0, t.ReturnedItem));
    }

    [Fact]
    public void Snorlax_ArrivesHoldingLeftovers_KeepsEveryMove()
    {
        // Taux de capture 25 → Restes, comme dans le vrai jeu ; Picpic reste, bien que Ronflex ne l'apprenne pas.
        var session = OpenPair(SwitchSaves.Old("rouge.sav"), Pokemon());
        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = Arrived(session, transfer);

        Assert.Equal(Gen2Item(Leftovers), arrived.HeldItem);
        Assert.Equal([Tackle, Peck], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal(0, transfer.ReturnedItem);
        Assert.Equal(70, arrived.CurrentFriendship); // bonheur de base de l'espèce, comme le Time Capsule
    }

    [Fact]
    public void ThunderboltPikachu_FromInternalStorage_IntoSilver_AsByTheTimeCapsule()
    {
        // Retrait du stockage interne : même conversion (objet tiré du taux de capture).
        var pk = new PK1 { Species = Pikachu, CatchRate = 190, OriginalTrainerName = "SACHA", TID16 = 1, Move1 = ThunderShock, Move2 = Thunderbolt };
        pk.CurrentLevel = 30;

        var arrived = SaveSession.PrepareFor(Silver(), pk, out var error);

        Assert.True(arrived is not null, error);
        Assert.Equal(Gen2Item(OranBerry), arrived.HeldItem);
        Assert.Equal([ThunderShock, Thunderbolt], arrived.Moves.Where(m => m != 0));
    }

    // ---------- Langues ----------

    [Fact]
    public void JapanesePokemon_IntoInternationalSilver_IsGreyed()
    {
        // Rouge japonais → Argent français : le vrai Time Capsule refuse ; le Pokémon est grisé avec la raison.
        var japanese = new SAV1(LanguageID.Japanese, GameVersion.RD);
        japanese.SetPartySlotAtIndex(Pokemon(japanese: true), 0); // vide, la sauvegarde n'est pas relue par PKHeX
        var session = OpenPair(japanese, Pokemon(japanese: true));

        Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, error);
        Assert.Empty(session.Target!.Transfers);
    }

    [Fact]
    public void InternationalPokemon_IntoJapaneseOrKoreanGame_IsRefused()
    {
        foreach (var target in new SaveFile[] { new SAV2(LanguageID.Japanese, GameVersion.C), new SAV2(LanguageID.Korean, GameVersion.GS) })
        {
            Assert.Null(GenerationTransfer.Convert(Pokemon(), target, out var result));
            Assert.Equal(EntityConverterResult.IncompatibleLanguageGB, result);
            Assert.Null(SaveSession.PrepareFor(target, Pokemon(), out var error));
            Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, error);
        }
        Assert.NotNull(SaveSession.PrepareFor(new SAV2(LanguageID.Japanese, GameVersion.C), Pokemon(japanese: true), out _));
    }
}
