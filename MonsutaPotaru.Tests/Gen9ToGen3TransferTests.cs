using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen3TransferTests;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 3e génération (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille), qu'aucun vrai jeu ne fait : la
/// 9G → 4G puis la 4G → 3G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins, Game
/// Boy comprise. Vraies Rouge Feu, Vert Feuille et Rubis ; les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen3TransferTests
{
    private const ushort Pikachu = 25, Raichu = 26, Growlithe = 58, Gengar = 94, Wooper = 194, Deoxys = 386, Turtwig = 387;
    private const ushort Tackle = 33;
    private const int Levitate = 26, Leftovers = 234, Gen3Leftovers = 200, LifeOrb = 270, Tm001 = 328, CovertCloak = 1885;

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK3 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(FireRed(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK3>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(FireRed(), pk, out var error));
        return error;
    }

    [Fact]
    public void ScarletAndViolet_LeadToThirdGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.R, GameVersion.S, GameVersion.E, GameVersion.FR, GameVersion.LG }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { FireRed(), SwitchSaves.Old("vert-feuille.sav"), SwitchSaves.Old("rubis.sav"), new SAV3E() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV3XD())); // ni XD, ni Colosseum
        }
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var original = Pokemon();
        original.HeldItem = Leftovers;
        var arrived = Arrive(original);
        Assert.Equal(arrived.PID, Arrive(original).PID); // annuler puis refaire redonne le même
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", (byte)Ball.Poke, original.Gender, original.IsShiny),
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Gender, arrived.IsShiny));
        Assert.Equal((GameVersion.FR, (ushort)254, (byte)30), (arrived.Version, arrived.MetLocation, arrived.MetLevel)); // « Échange in-game »
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal(Evs(original), Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, Gen3Leftovers), (arrived.Move1_PPUps, arrived.HeldItem)); // sous leur numéro de la 3G
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        var hisui = Pokemon();
        hisui.Ball = (byte)Ball.LAGreat;
        Assert.Equal((byte)Ball.Great, Arrive(hisui).Ball);
    }

    [Theory]
    [InlineData(LifeOrb)] // de la 4G
    [InlineData(CovertCloak)] // de la 9G
    [InlineData(Tm001)] // Bélier en 9G, Mitra-Poing en 3G
    public void HeldItemOfNewerGames_GoesBackToTheBag_OrIsRefusedFromStorage(int item)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk)); // au stockage interne, pas de sac où le rendre

        var source = SwitchSaves.Scarlet();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "ecarlate.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(FireRed()), "rouge-feu.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((0, item), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    [Fact]
    public void Refusals_AddUp_AndKorean()
    {
        foreach (var species in new[] { Wooper, Growlithe, Raichu }) // Paldea, Hisui, Alola
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Turtwig}).", Refusal(Pokemon(Turtwig)));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        var foreign = Pokemon();
        foreign.Language = (int)LanguageID.ChineseT;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(foreign));
        foreign.Language = (int)LanguageID.Korean;
        Assert.Equal(SaveSession.Gen4KoreanRefusal, Refusal(foreign));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("rouge-feu.sav")]
    [InlineData("rouge-feu.sav", "perle.sav")]
    [InlineData("rouge-feu.sav", "ultra-soleil.sav")]
    [InlineData("rouge-feu.sav", "epee.sav")]
    [InlineData("rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav", "epee.sav")] // s'arrête partout
    [InlineData("epee.sav", "ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav")]
    [InlineData("rouge-feu.sav", "argent.sav")]
    [InlineData("rouge-feu.sav", "rouge.sav")]
    [InlineData("rouge-feu.sav", "argent.sav", "perle.sav")]
    [InlineData("rouge-feu.sav", "lets-go.sav")]
    public async Task BackUp_ByAnyPath_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));

        var (back, transfer) = await Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        Assert.Equal((9, 9), (transfer.Kept?.Generation, transfer.Home));
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(Assert.IsType<PK9>(back)));
        Assert.Equal(original.CurrentFriendship, back.CurrentFriendship);
        Assert.DoesNotContain(9, await Kept(db));

        // Redescendu : né en 9G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "ecarlate.sav", "rouge-feu.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Timid, 31, GameVersion.FR), (again.Nature, again.IV_ATK, again.Version));
    }

    [Theory]
    [InlineData("perle.sav", 4, GameVersion.P, 31)]
    [InlineData("noire-2.sav", 5, GameVersion.B2, 31)]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var (stopped, transfer) = await Travel(db, original, "ecarlate.sav", "rouge-feu.sav", stop);
        Assert.Equal((generation, 9), (transfer.Kept?.Generation, transfer.Home)); // « jusqu'à son retour en 9G »
        Assert.Equal((Nature.Timid, version, attack), (stopped.Nature, stopped.Version, stopped.IV_ATK));
        Assert.Contains(9, await Kept(db));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("perle.sav", "ecarlate.sav")] // la 4G y laisse aussi un souvenir
    [InlineData("epee.sav", "ecarlate.sav")]
    public async Task PokemonBornInGen3_ThroughScarlet_GetsItsCaptureBack_Twice(params string[] path)
    {
        using var db = await Stored();
        var fireRed = FireRed();
        var original = fireRed.BoxData.First(p => p.Species is > 0 and <= 151 && p.HeldItem == 0).Clone();
        original.Species = Pikachu; // aucun de ceux de la vraie Rouge Feu ne va dans Écarlate
        original.Nickname = "PIKACHU";
        original.RefreshAbility(0);
        original.RefreshChecksum();
        fireRed.SetBoxSlotAtIndex(original, 0, 0);
        original = fireRed.GetBoxSlotAtIndex(0, 0);
        Assert.True((await db.StoredSaves().AddAsync("sacha", "rouge-feu.sav", SwitchSaves.File(fireRed))).Ok);
        var current = original;
        for (var i = 0; i < 2; i++)
        {
            (current, var down) = await Travel(db, current, ["rouge-feu.sav", .. path, "rouge-feu.sav"]);
            Assert.Equal(3, down.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature, original.CurrentFriendship),
                (current.PID, current.Version, current.MetLocation, current.MetLevel, current.Ball, current.Ability, current.Nature, current.CurrentFriendship));
        }
    }

    [Fact]
    public async Task DefenseDeoxys_FindsItsFormAgain()
    {
        var original = Pokemon(Deoxys, form: 2); // en 3G, le jeu lui donne la sienne
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var (back, _) = await Travel(db, original, "ecarlate.sav", "rouge-feu.sav", "ecarlate.sav");
        Assert.Equal((Deoxys, (byte)2, original.PID, Nature.Modest), (back.Species, back.Form, back.PID, back.Nature));
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndFireRed_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "rouge-feu.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK));
    }

    [Fact]
    public async Task ChangedPid_RibbonsOriginAndOldCopyStillFollow()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inFireRed, _) = await Travel(db, original, "ecarlate.sav", "rouge-feu.sav");
        Assert.NotEqual(original.PID, inFireRed.PID);
        Assert.StartsWith("Rouge Feu — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Écarlate", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(inFireRed)));
        await using (var context = db.NewContext())
            Assert.StartsWith("Rouge Feu — ", Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, inFireRed, "rouge-feu.sav", "ecarlate.sav");
        Assert.StartsWith("Écarlate — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "rouge-feu.sav");
        var inFireRed = Gen5ToGen4TransferTests.Find(db, "rouge-feu.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inFireRed.Nature, inFireRed.IV_ATK));
        await arrive(db, inFireRed, "ecarlate.sav");
        var back = Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID));
        Assert.Equal((Nature.Modest, MoveType.Ghost, 4), (back.Nature, back.TeraTypeOverride, back.IV_ATK));
    }
}
