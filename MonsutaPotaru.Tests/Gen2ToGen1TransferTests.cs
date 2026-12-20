using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 2e génération (Or, Argent, Cristal) vers la 1re (Rouge, Bleu, Vert, Jaune), par le Time Capsule (choix
/// de l'utilisateur, 2026-12-18) : conversion de PKHeX, espèces de la 1G seulement, attaques de la 2G oubliées (comme le
/// transfert montant), objet tenu rendu au sac de la 2G (taux de capture 0 : il ne tiendra rien s'il revient), même règle
/// au retrait du stockage interne (objet tenu : refusé, faute de sac). Bonheur, Pokérus et données de capture de Cristal
/// retenus par le site (<see cref="Gen2Memories"/>) et rendus quand le Pokémon quitte la 1G. Vraies sauvegardes de
/// l'utilisateur : <c>argent.sav</c> en départ, <c>rouge.sav</c> en arrivée, <c>rouge-feu.sav</c> pour la suite ; Ronflex
/// de Cristal fabriqué.
/// </summary>
public sealed class Gen2ToGen1TransferTests
{
    private const ushort Snorlax = 143, Doduo = 84, Pursuit = 228;
    private const ushort Tackle = 33, Curse = 174;

    /// <summary>Restes, au numéro de la 4e génération et suivantes (celui du sac).</summary>
    private const int Leftovers = 234;

    /// <summary>Objets d'Or / Argent / Cristal sans équivalent ensuite : Lettre Fleur, ADN Berzerk.</summary>
    private const int FlowerMail = 158, BerserkGene = 152;

    private static int Gen2Item(int item) => ItemConverter.GetItemOld2((ushort)item);

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    /// <summary>
    /// Ronflex niveau 30 de « SACHA », comme capturé dans Cristal : Restes tenus, bonheur 200, Pokérus, données de capture,
    /// Charge (1G) et Malédiction (2G), PP Plus sur Charge.
    /// </summary>
    private static PK2 CrystalSnorlax(bool japanese = false)
    {
        var pk = new PK2(japanese)
        {
            Species = Snorlax,
            HeldItem = Gen2Item(Leftovers),
            OriginalTrainerName = japanese ? "サトシ" : "SACHA",
            TID16 = 4321,
            Move1 = Tackle,
            Move2 = Curse,
            Move1_PPUps = 2,
            CurrentFriendship = 200,
            PokerusStrain = 1,
            PokerusDays = 3,
            MetLocation = 5,
            MetLevel = 20,
            MetTimeOfDay = 1,
            OriginalTrainerGender = 1,
        };
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Snorlax, japanese ? (int)LanguageID.Japanese : (int)LanguageID.French, 2);
        pk.HealPP();
        return pk;
    }

    private static PK2 Without(PK2 pk, int item = 0)
    {
        var copy = (PK2)pk.Clone();
        copy.HeldItem = item;
        return copy;
    }

    /// <summary><paramref name="source"/> avec <paramref name="pokemon"/> au début de sa première boîte, ouvert, et <paramref name="target"/> comme cible.</summary>
    private static SaveSession OpenPair(SaveFile source, SaveFile target, params PKM[] pokemon)
    {
        for (int i = 0; i < pokemon.Length; i++)
            source.SetBoxSlotAtIndex(pokemon[i], 0, i);
        var session = new SaveSession();
        Assert.True(session.TryLoad(source.Write().ToArray(), "source", out var error), error);
        Assert.True(session.OpenTarget(99, 1, target.Write().ToArray(), "cible", out error), error);
        return session;
    }

    private static PKM Arrived(SaveSession session, PendingTransfer transfer) => session.Target!.GetSlot(transfer.Box, transfer.Slot)!;

    /// <summary>Restes dans le sac de la sauvegarde ouverte.</summary>
    private static int LeftoversInBag(SaveSession session) => SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Leftovers);

    // ---------- Paires ----------

    [Fact]
    public void Gen2_LeadsToFirstGenerationGames_AndBack()
    {
        var silver = Silver();
        Assert.Superset(new HashSet<GameVersion> { GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB },
            GenerationTransfer.TargetVersions(silver).ToHashSet());
        foreach (var target in new SaveFile[] { Red(), SwitchSaves.Old("bleu.sav"), new SAV1(LanguageID.French, GameVersion.YW) })
        {
            Assert.True(GenerationTransfer.CanTransfer(silver, target));
            Assert.False(GenerationTransfer.ArrivesIllegal(silver, target)); // le vrai Time Capsule
            Assert.True(GenerationTransfer.CanTransfer(target, silver)); // le retour existe : plus de « sans retour »
        }
        // Or / Argent coréens n'ont pas de Time Capsule, dans aucun sens.
        Assert.False(GenerationTransfer.CanTransfer(new SAV2(LanguageID.Korean, GameVersion.GS), Red()));
        Assert.False(GenerationTransfer.CanTransfer(new SAV2(LanguageID.Korean, GameVersion.GS), new SAV1(LanguageID.Japanese, GameVersion.RD)));
    }

    // ---------- Conversion ----------

    [Fact]
    public void RealSilver_EveryFirstGenerationPokemon_ArrivesInRed()
    {
        // Les espèces de la 1G passent (identité, DV, expérience, surnom gardés ; attaques de la 2G oubliées, les autres
        // dans leur ordre ; légal s'il l'était) ; celles de la 2G sont grisées.
        var session = OpenPair(Silver(), Red());
        var source = session.Save!;
        var moving = new List<PK2>();
        for (var box = 0; box < source.BoxCount; box++)
        for (var slot = 0; slot < source.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK2 pk)
                continue;
            if (pk.Species > 151)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                continue;
            }
            moving.Add((PK2)pk.Clone());
            Assert.Null(session.TransferProblem(box, slot));
        }
        // Les boîtes de la 2G sont des listes : un départ fait remonter les suivants, on transfère donc par empreinte.
        foreach (var pk in moving)
        {
            var (box, slot) = Find(session, pk);
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        }

        Assert.Contains(moving, p => p.Species == Doduo && p.Moves.Contains(Pursuit)); // le Dodu d'argent.sav connaît Poursuite
        var arrived = session.Target!.Transfers.Select(t => Arrived(session, t)).ToList();
        Assert.Equal(moving.Count, arrived.Count);
        for (var i = 0; i < moving.Count; i++)
        {
            var (from, to) = (moving[i], Assert.IsType<PK1>(arrived[i]));
            Assert.Equal((from.Species, from.EXP, from.Nickname, from.OriginalTrainerName, from.TID16, from.DV16),
                (to.Species, to.EXP, to.Nickname, to.OriginalTrainerName, to.TID16, to.DV16));
            Assert.Equal(from.Moves.Where(m => m is > 0 and <= 165), to.Moves.Where(m => m != 0));
            Assert.Equal(0, to.CatchRate); // aucun objet tenu : rien au retour en 2G
            Assert.Equal(new LegalityAnalysis(from).Valid, new LegalityAnalysis(to).Valid);
        }
    }

    private static (int Box, int Slot) Find(SaveSession session, PKM pk)
    {
        var fingerprint = PokemonFingerprint.Of(pk);
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
            if (session.GetSlot(box, slot) is { } here && PokemonFingerprint.Of(here) == fingerprint)
                return (box, slot);
        throw new InvalidOperationException("Pokémon introuvable.");
    }

    [Fact]
    public void CrystalSnorlax_GivesItsLeftoversBackToTheBag_ForgetsCurse_KeepsItsPpUps()
    {
        var session = OpenPair(Silver(), Red(), CrystalSnorlax());
        var before = LeftoversInBag(session);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = Assert.IsType<PK1>(Arrived(session, transfer));

        Assert.Equal(Leftovers, transfer.ReturnedItem);
        Assert.Equal(before + 1, LeftoversInBag(session));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal(0, arrived.CatchRate); // l'objet est au sac : rien au retour en 2G
        Assert.Null(transfer.Restored); // le souvenir ne se rend qu'en quittant la 1G

        // Annulé : le Ronflex retrouve ses Restes, le sac les rend.
        Assert.True(session.UndoTransfer(transfer));
        Assert.Equal(before, LeftoversInBag(session));
        Assert.Equal(Gen2Item(Leftovers), session.GetSlot(0, 0)!.HeldItem);
    }

    [Fact]
    public void OnlySecondGenerationMoves_LearnsItsLastLevelUpMovesOfTheFirstGeneration()
    {
        var pk = Without(CrystalSnorlax());
        pk.SetMoves([Curse]);

        var arrived = SaveSession.PrepareFor(Red(), pk, out var error);

        Assert.True(arrived is not null, error);
        Assert.Contains(arrived.Moves, m => m != 0);
        Assert.All(arrived.Moves, m => Assert.InRange(m, 0, 165));
    }

    [Theory]
    [InlineData(FlowerMail, "Une Lettre ne peut pas quitter la 2e génération : retire-la d'abord dans le jeu.")]
    [InlineData(BerserkGene, "Son objet (ADN Berzerk) ne peut pas revenir dans ton sac : retire-le d'abord dans le jeu.")]
    public void LetterOrItemUnknownToTheBag_IsGreyed(int item, string refusal)
    {
        var session = OpenPair(Silver(), Red(), Without(CrystalSnorlax(), item));

        Assert.Equal(refusal, session.TransferProblem(0, 0));
        Assert.False(session.TryTransfer(0, 0, -1, -1, out var error));
        Assert.Equal(refusal, error);
        Assert.Empty(session.Target!.Transfers);
    }

    [Fact]
    public void EggJapaneseOrKorean_IsRefused()
    {
        var egg = Without(CrystalSnorlax());
        egg.IsEgg = true;
        Assert.Null(SaveSession.PrepareFor(Red(), egg, out var error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);

        // Le Time Capsule n'échange pas entre une cartouche japonaise et une non japonaise, ni depuis Or / Argent coréens.
        // PKHeX reconnaît une cartouche coréenne à l'alphabet du nom du dresseur (premier octet de 1 à 11).
        var korean = Without(CrystalSnorlax());
        korean.OriginalTrainerTrash[0] = 0x01;
        Assert.True(korean.Korean);
        foreach (var (pk, target) in new (PKM, SaveFile)[]
                 { (Without(CrystalSnorlax(japanese: true)), Red()), (Without(CrystalSnorlax()), new SAV1(LanguageID.Japanese, GameVersion.RD)), (korean, Red()) })
        {
            Assert.Null(GenerationTransfer.Convert(pk, target, out var result));
            Assert.Equal(EntityConverterResult.IncompatibleLanguageGB, result);
            Assert.Null(SaveSession.PrepareFor(target, pk, out error));
            Assert.Equal(SaveSession.TimeCapsuleRegionRefusal, error);
        }
        Assert.NotNull(SaveSession.PrepareFor(new SAV1(LanguageID.Japanese, GameVersion.RD), Without(CrystalSnorlax(japanese: true)), out _));
    }

    [Fact]
    public void Withdraw_HoldingAnItem_IsRefused_WithoutIt_ForgetsCurse()
    {
        // Retrait du stockage interne : pas de sac où rendre l'objet.
        Assert.Null(SaveSession.PrepareFor(Red(), CrystalSnorlax(), out var error));
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", error);

        var arrived = SaveSession.PrepareFor(Red(), Without(CrystalSnorlax()), out error);
        Assert.True(arrived is not null, error);
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
    }

    // ---------- Souvenir de la 2G ----------

    [Fact]
    public void BackIntoGen2_WithItsMemory_GetsFriendshipPokerusAndCaughtDataBack_NeverTheItem()
    {
        var original = CrystalSnorlax();
        var inRed = SaveSession.PrepareFor(Red(), Without(original), out var error);
        Assert.True(inRed is not null, error);
        var memory = Gen2Memories.Of(original);

        var back = Assert.IsType<PK2>(SaveSession.PrepareFor(Silver(), inRed, out error, memory: memory));
        Assert.Equal((200, original.PokerusState, original.CaughtData), (back.CurrentFriendship, back.PokerusState, back.CaughtData));
        Assert.Equal(0, back.HeldItem);
        Assert.Equal([Tackle], back.Moves.Where(m => m != 0)); // Malédiction ne revient pas (choix de l'utilisateur)

        // Sans souvenir : ce que donne le vrai Time Capsule.
        var forgotten = Assert.IsType<PK2>(SaveSession.PrepareFor(Silver(), inRed, out error));
        Assert.Equal((70, 0, 0), (forgotten.CurrentFriendship, forgotten.PokerusState, forgotten.CaughtData));

        // Vers la 3G, par l'étape 2G : le bonheur et le Pokérus de la 2G reviennent aussi.
        var inFireRed = SaveSession.PrepareFor(SwitchSaves.Old("rouge-feu.sav"), inRed, out error, memory: memory);
        Assert.True(inFireRed is not null, error);
        Assert.Equal(200, inFireRed.OriginalTrainerFriendship);
        Assert.Equal((original.PokerusStrain, original.PokerusDays), (inFireRed.PokerusStrain, inFireRed.PokerusDays));
    }

    [Fact]
    public void Describe_NamesOnlyWhatThePokemonHas()
    {
        Assert.Equal("bonheur (200), Pokérus, données de capture", Gen2Memories.Describe(Gen2Memories.Of(CrystalSnorlax())));
        var plain = new PK2 { Species = Snorlax, CurrentFriendship = 70 };
        Assert.Equal("bonheur (70)", Gen2Memories.Describe(Gen2Memories.Of(plain)));
    }

    private static byte[] Real(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    /// <summary>argent.sav avec le Ronflex de Cristal au début de sa première boîte.</summary>
    private static byte[] SilverWithSnorlax()
    {
        var silver = Silver();
        silver.SetBoxSlotAtIndex(CrystalSnorlax(), 0, 0);
        return silver.Write().ToArray();
    }

    [Fact]
    public async Task Commit_IntoRed_RemembersGen2Data_ThenBackIntoSilver_GivesItBackAndForgetsIt()
    {
        using var db = new TestDatabase("sacha");
        var silver = await db.OpenStoredAsync("sacha", "argent.sav", SilverWithSnorlax());
        Assert.True((await db.StoredSaves().AddAsync("sacha", "rouge.sav", Real("rouge.sav"))).Ok);
        var redId = db.StoredSaveId("sacha", "rouge.sav");
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", redId, silver));
        Assert.True(silver.TryTransfer(0, 0, -1, -1, out var error), error);
        var fingerprint = PokemonFingerprint.Of(CrystalSnorlax());
        await db.Bank().CommitAsync("sacha", silver);

        await using (var context = db.NewContext())
        {
            var memory = await context.Gen2Memories.SingleAsync();
            Assert.Equal((fingerprint, 200, CrystalSnorlax().PokerusState, CrystalSnorlax().CaughtData),
                (memory.Fingerprint, memory.Friendship, memory.Pokerus, memory.CaughtData));
        }

        // Rouge ouvert, Argent en cible : le Ronflex retrouve son souvenir, qui disparaît à la validation.
        var red = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", redId, red));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", "argent.sav"), red));
        var (box, slot) = Find(red, CrystalSnorlax());
        Assert.True(red.TryTransfer(box, slot, -1, -1, out error), error);
        var transfer = Assert.Single(red.Target!.Transfers);
        Assert.NotNull(transfer.Restored);
        var back = Assert.IsType<PK2>(Arrived(red, transfer));
        Assert.Equal((200, CrystalSnorlax().CaughtData), (back.CurrentFriendship, back.CaughtData));
        await db.Bank().CommitAsync("sacha", red);

        await using (var context = db.NewContext())
            Assert.Empty(await context.Gen2Memories.ToListAsync());
    }
}
