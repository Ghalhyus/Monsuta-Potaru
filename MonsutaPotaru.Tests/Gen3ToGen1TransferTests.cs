using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 3e génération (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille) vers la 1re (Rouge, Bleu, Vert,
/// Jaune), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-18) : la conversion 3G → 2G du site
/// (<see cref="Gen3Transfer"/>), puis le Time Capsule ; attaques absentes de la 1G oubliées, objet tenu toujours rendu au
/// sac de la 3G ; le Pokémon de la 3G retenu par le site (<see cref="Gen3Memories"/>), qu'il redevient en revenant en 3G,
/// et dont il reprend le bonheur et le Pokérus dès une escale en 2G. Vraies sauvegardes de l'utilisateur :
/// <c>rouge-feu.sav</c> et <c>vert-feuille.sav</c> en départ, <c>rouge.sav</c> en arrivée, <c>argent.sav</c> pour
/// l'escale ; Pokémon fabriqués.
/// </summary>
public sealed class Gen3ToGen1TransferTests
{
    private const ushort Snorlax = 143, Tackle = 33, Curse = 174, Overheat = 315;
    private const int Leftovers = 234;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    /// <summary>Ronflex de Rouge Feu, niveau 30, de SACHA, bonheur 180, Pokérus, Charge, Malédiction (2G) et Surchauffe (3G).</summary>
    private static PK3 Snorlax3(int language = (int)LanguageID.French, int item = 0)
    {
        var pk = new PK3
        {
            Species = Snorlax,
            Language = language, // avant les noms : il décide de leur alphabet
            PID = 0x12345678,
            TID16 = 4321,
            SID16 = 1234,
            OriginalTrainerName = language == (int)LanguageID.Japanese ? "サトシ" : "SACHA",
            Version = GameVersion.FR,
            Ball = (byte)Ball.Great,
            MetLocation = 101,
            Move1 = Tackle,
            Move2 = Curse,
            Move3 = Overheat,
            Move1_PPUps = 2,
            EV_ATK = 100,
            OriginalTrainerFriendship = 180,
            PokerusStrain = 1,
            PokerusDays = 2,
            HeldItem = item == 0 ? 0 : ItemConverter.GetItemOld3((ushort)item),
        };
        pk.SetIVs([20, 31, 9, 17, 25, 3]);
        pk.CurrentLevel = 30;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(Snorlax, language, 3);
        pk.RefreshChecksum();
        pk.HealPP();
        return pk;
    }

    private static PK1 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Red(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK1>(arrived);
    }

    [Fact]
    public void Gen3_LeadsToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new SaveFile[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), new SAV3E() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.RD, GameVersion.GN, GameVersion.BU, GameVersion.YW, GameVersion.RB },
                GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Red()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Red())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Red(), source)); // le retour existe
        }
    }

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("vert-feuille.sav")]
    public void RealSave_EveryFirstGenerationSpecies_ArrivesInRed(string file)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(file)), file, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        var moved = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK3 { IsEgg: false } pk)
                continue;
            if (pk.Species > 151)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), error);
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK1>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 165), arrived.Moves.Where(m => m != 0));
            Assert.Equal(0, arrived.CatchRate);
            moved++;
        }
        Assert.True(moved > 0);
    }

    [Fact]
    public void Snorlax_KeepsItsIdentity_ForgetsCurseAndOverheat_StatExperienceFromEvs()
    {
        var arrived = Arrive(Snorlax3());

        Assert.Equal((Snorlax, "SACHA", "RONFLEX", (ushort)4321), (arrived.Species, arrived.OriginalTrainerName, arrived.Nickname, arrived.TID16));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(2, arrived.Move1_PPUps);
        Assert.Equal(10_000, arrived.EV_ATK);
        Assert.Equal((4, 8, 12), (arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPC)); // IV ÷ 2
    }

    [Fact]
    public void Leftovers_GoBackToTheBagOfTheThirdGeneration_WithdrawalRefusesThem()
    {
        var fireRed = FireRed();
        fireRed.SetBoxSlotAtIndex(Snorlax3(item: Leftovers), 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(fireRed), "rouge-feu.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        var before = SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Leftovers);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(Leftovers, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Equal(before + 1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Leftovers));

        // Retrait du stockage interne : pas de sac où rendre l'objet.
        Assert.Null(SaveSession.PrepareFor(Red(), Snorlax3(item: Leftovers), out error));
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", error);
    }

    [Fact]
    public void LetterEggAndJapanese_AreRefused()
    {
        var letter = Snorlax3();
        letter.HeldItem = 121; // Lettre Orange, numéro de la 3G
        Assert.Null(SaveSession.PrepareFor(Red(), letter, out var error));
        Assert.Equal(GenerationTransfer.MailRefusal, error);

        var egg = Snorlax3();
        egg.IsEgg = true;
        Assert.Null(SaveSession.PrepareFor(Red(), egg, out error));
        Assert.Equal(SaveSession.EggTransferRefusal, error);

        Assert.Null(SaveSession.PrepareFor(Red(), Snorlax3((int)LanguageID.Japanese), out error));
        Assert.Equal(SaveSession.Gen3RegionRefusal, error);
        Assert.Null(SaveSession.PrepareFor(new SAV1(LanguageID.Japanese, GameVersion.RD), Snorlax3(), out error));
        Assert.Equal(SaveSession.Gen3RegionRefusal, error);
        Assert.Equal("サトシ", Arrive(Snorlax3((int)LanguageID.Japanese), new SAV1(LanguageID.Japanese, GameVersion.RD)).OriginalTrainerName);
    }

    [Fact]
    public void WithItsMemory_BackIntoGen3_IsItselfAgain_AndAStopInGen2_GivesFriendshipAndPokerusBack()
    {
        var original = Snorlax3();
        var inRed = Arrive(original);
        var memory = Gen3Memories.Of(original, inRed);

        // Retour en 3G directement depuis la 1G : le même Pokémon, avec son bonheur de la 3G.
        var back = Assert.IsType<PK3>(SaveSession.PrepareFor(FireRed(), inRed, out var error, gen3: memory));
        Assert.Equal((original.PID, original.SID16, original.Ball, original.IV32), (back.PID, back.SID16, back.Ball, back.IV32));
        Assert.Equal(180, back.OriginalTrainerFriendship);
        Assert.Equal([Tackle], back.Moves.Where(m => m != 0));

        // Escale en 2G : bonheur et Pokérus de la 3G (le vrai Time Capsule donnerait 70 et rien).
        var inSilver = Assert.IsType<PK2>(SaveSession.PrepareFor(SwitchSaves.Old("argent.sav"), inRed, out error, gen3: memory));
        Assert.Equal((180, original.PokerusStrain, original.PokerusDays), (inSilver.CurrentFriendship, inSilver.PokerusStrain, inSilver.PokerusDays));
        var without = Assert.IsType<PK2>(SaveSession.PrepareFor(SwitchSaves.Old("argent.sav"), inRed, out error));
        Assert.Equal((70, 0), (without.CurrentFriendship, without.PokerusState));

        // Puis de la 2G vers la 3G : toujours le même Pokémon.
        Assert.Equal(original.PID, SaveSession.PrepareFor(FireRed(), inSilver, out error, gen3: memory)!.PID);
        Assert.Equal("bonheur (180), Pokérus", Gen3Memories.DescribeInGen2(memory));
    }

    [Fact]
    public async Task Commit_IntoRed_RemembersTheGen3Pokemon_ThenThroughSilver_BackIntoFireRed()
    {
        using var db = new TestDatabase("sacha");
        var fireRedSave = FireRed();
        fireRedSave.SetBoxSlotAtIndex(Snorlax3(), 0, 0);
        var fireRed = await db.OpenStoredAsync("sacha", "rouge-feu.sav", SwitchSaves.File(fireRedSave));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "rouge.sav", SwitchSaves.File(Red()))).Ok);
        Assert.True((await db.StoredSaves().AddAsync("sacha", "argent.sav", SwitchSaves.File(SwitchSaves.Old("argent.sav")))).Ok);
        var redId = db.StoredSaveId("sacha", "rouge.sav");
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", redId, fireRed));
        Assert.True(fireRed.TryTransfer(0, 0, -1, -1, out var error), error);
        var transfer = Assert.Single(fireRed.Target!.Transfers);
        var fingerprint = PokemonFingerprint.Of(fireRed.Target.GetSlot(transfer.Box, transfer.Slot)!);
        await db.Bank().CommitAsync("sacha", fireRed);
        await using (var context = db.NewContext())
        {
            Assert.Equal(fingerprint, (await context.Gen3Memories.SingleAsync()).Fingerprint);
            Assert.Equal("Rouge Feu", (await context.PokemonOrigins.SingleAsync(o => o.Fingerprint == fingerprint)).GameName);
        }

        // Rouge → Argent : escale en 2G, le souvenir reste ; il y retrouve son bonheur.
        var red = await OpenWithTarget(db, redId, db.StoredSaveId("sacha", "argent.sav"));
        var toSilver = TransferSnorlax(red, fingerprint);
        Assert.NotNull(toSilver.Restored3);
        Assert.Equal(180, red.Target!.GetSlot(toSilver.Box, toSilver.Slot)!.CurrentFriendship);
        await db.Bank().CommitAsync("sacha", red);
        await using (var context = db.NewContext())
            Assert.Single(await context.Gen3Memories.ToListAsync());

        // Argent → Rouge Feu : il redevient le Ronflex de la 3G, le souvenir disparaît.
        var silver = await OpenWithTarget(db, db.StoredSaveId("sacha", "argent.sav"), db.StoredSaveId("sacha", "rouge-feu.sav"));
        var home = TransferSnorlax(silver, fingerprint);
        Assert.Equal(Snorlax3().PID, silver.Target!.GetSlot(home.Box, home.Slot)!.PID);
        await db.Bank().CommitAsync("sacha", silver);
        await using (var context = db.NewContext())
            Assert.Empty(await context.Gen3Memories.ToListAsync());
    }

    private static async Task<SaveSession> OpenWithTarget(TestDatabase db, int saveId, int targetId)
    {
        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", saveId, session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", targetId, session));
        return session;
    }

    private static PendingTransfer TransferSnorlax(SaveSession session, string fingerprint)
    {
        var (box, slot) = (from b in Enumerable.Range(0, session.Save!.BoxCount)
                           from s in Enumerable.Range(0, session.Save.BoxSlotCount)
                           where session.GetSlot(b, s) is { } p && PokemonFingerprint.Of(p) == fingerprint
                           select (b, s)).Single();
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        return session.Target!.Transfers[^1];
    }
}
