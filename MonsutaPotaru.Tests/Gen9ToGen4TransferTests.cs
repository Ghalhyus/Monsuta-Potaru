using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 4e génération (Diamant, Perle, Platine, HeartGold, SoulSilver), qu'aucun vrai jeu ne fait : la
/// 9G → 5G puis la 5G → 4G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins, même
/// quand le PID change. Vraies Perle, HeartGold et SoulSilver ; les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen4TransferTests
{
    private const ushort Pikachu = 25, Growlithe = 58, Raichu = 26, Gengar = 94, Wooper = 194, Rotom = 479, Dialga = 483, Arceus = 493, Snivy = 495;
    private const ushort Tackle = 33;
    private const int Levitate = 26, Leftovers = 234, FlamePlate = 298, Tm001 = 328, CovertCloak = 1885;

    private static SaveFile Pearl() => SwitchSaves.Old("perle.sav");

    private static SaveFile HeartGold() => SwitchSaves.Old("heartgold.sav");

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK4 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Pearl(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK4>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(Pearl(), pk, out var error));
        return error;
    }

    [Fact]
    public void ScarletAndViolet_LeadToFourthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.D, GameVersion.P, GameVersion.Pt, GameVersion.HG, GameVersion.SS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { Pearl(), HeartGold(), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var original = Pokemon();
        var arrived = Arrive(original);
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", (byte)Ball.Poke, GameVersion.P, (byte)30, original.Gender, original.IsShiny), // la Rêve Ball est de la 5G
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Version, arrived.MetLevel, arrived.Gender, arrived.IsShiny));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal(Evs(original), Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((2, true), (arrived.Move1_PPUps, arrived.RibbonChampionSinnoh));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        var hisui = Pokemon();
        hisui.Ball = (byte)Ball.LAGreat;
        Assert.Equal((byte)Ball.Great, Arrive(hisui).Ball);
    }

    [Fact]
    public void Refusals_AddUp()
    {
        foreach (var species in new[] { Wooper, Growlithe, Raichu }) // Paldea, Hisui, Alola
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Snivy}).", Refusal(Pokemon(Snivy)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void HeldItemAndForm_FollowTheFourthGeneration()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal(Leftovers, Arrive(pk).HeldItem);
        foreach (var item in new[] { Tm001, CovertCloak }) // au stockage interne, pas de sac où les rendre
        {
            pk.HeldItem = item;
            Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk));
        }

        var arceus = Pokemon(Arceus, form: 9);
        arceus.HeldItem = FlamePlate; // la 4G compte un type « ??? » de plus
        var fire = Arrive(arceus);
        Assert.Equal((FlamePlate, (byte)10), (fire.HeldItem, fire.Form));
        Assert.Equal(0, Arrive(Pokemon(Dialga, form: 1)).Form);
        Assert.Equal(0, Arrive(Pokemon(Rotom, form: 2)).Form); // Perle n'a pas ses formes
        Assert.Equal(2, Arrive(Pokemon(Rotom, form: 2), HeartGold()).Form);
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("perle.sav", "noire-2.sav")]
    [InlineData("perle.sav", "y.sav")]
    [InlineData("perle.sav", "ultra-soleil.sav")]
    [InlineData("perle.sav", "epee.sav")]
    [InlineData("perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav", "epee.sav")] // s'arrête partout
    [InlineData("epee.sav", "ultra-soleil.sav", "noire-2.sav", "perle.sav")]
    [InlineData("perle.sav", "lets-go.sav")]
    public async Task BackUp_ByAnyPath_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));

        var (back, transfer) = await Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        Assert.Equal((9, 9), (transfer.Kept?.Generation, transfer.Home));
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(Assert.IsType<PK9>(back)));
        Assert.Equal(original.CurrentFriendship, back.CurrentFriendship);
        Assert.DoesNotContain(9, await Kept(db));

        // Redescendu : né en 9G, il n'a toujours pas de vrai lieu de capture plus bas.
        var (again, second) = await Travel(db, back, "ecarlate.sav", "perle.sav");
        Assert.Null(second.Kept);
        Assert.Equal((Nature.Timid, 31, GameVersion.P), (again.Nature, again.IV_ATK, again.Version));
    }

    [Fact]
    public async Task WashRotom_ThroughPearl_FindsItsFormAgain()
    {
        var original = Pokemon(Rotom, form: 2);
        using var db = await Stored(("ecarlate.sav", original));
        var (back, _) = await Travel(db, original, "ecarlate.sav", "perle.sav", "ecarlate.sav");
        Assert.Equal(2, back.Form);
    }

    [Theory]
    [InlineData("noire-2.sav", 5, GameVersion.B2, 31)]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));
        var (stopped, transfer) = await Travel(db, original, "ecarlate.sav", "perle.sav", stop);
        Assert.Equal((generation, 9), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((Nature.Timid, version, attack), (stopped.Nature, stopped.Version, stopped.IV_ATK));
        Assert.Contains(9, await Kept(db)); // le reste l'attend en 9G
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndPearl_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Stored(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "perle.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ecarlate.sav", "noire-2.sav")]
    public async Task RealPokemonOfPearl_ThroughScarlet_GetsItsCaptureBack(params string[] path)
    {
        using var db = await Stored();
        var originals = Pearl().BoxData.OfType<PK4>()
            .Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SV.IsPresentInGame(p.Species, p.Form)).Take(5).ToList();
        foreach (var original in originals)
        {
            var (back, transfer) = await Travel(db, original, ["perle.sav", .. path, "perle.sav"]);
            var pk = Assert.IsType<PK4>(back);
            Assert.Equal(4, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.GroundTile, original.CurrentFriendship),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.GroundTile, pk.CurrentFriendship));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(5, originals.Count);
    }

    [Fact]
    public async Task ChangedPid_RibbonsOriginAndOldCopyStillFollow()
    {
        var original = Pokemon(pid: 0x123456F9);
        using var db = await Stored(("ecarlate.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (below, _) = await Travel(db, original, "ecarlate.sav", "perle.sav");
        Assert.NotEqual(original.PID, below.PID);
        Assert.StartsWith("Perle — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
        Assert.Equal("Écarlate", await new PokemonOriginService(db.Factory).GameNameAsync(PokemonFingerprint.Of(below)));
        await using (var context = db.NewContext()) // la vieille copie d'Écarlate a encore l'ancien PID
            Assert.StartsWith("Perle — ", Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, below, "perle.sav", "ecarlate.sav");
        Assert.StartsWith("Écarlate — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "perle.sav");
        var inPearl = Gen5ToGen4TransferTests.Find(db, "perle.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inPearl.Nature, inPearl.IV_ATK));
        await arrive(db, inPearl, "ecarlate.sav");
        var back = Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID));
        Assert.Equal((Nature.Modest, MoveType.Ghost, 4), (back.Nature, back.TeraTypeOverride, back.IV_ATK));
    }
}
