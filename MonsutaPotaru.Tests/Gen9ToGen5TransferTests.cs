using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 5e génération (Noire, Blanche, Noire 2, Blanche 2), qu'aucun vrai jeu ne fait : la 9G → 6G
/// puis la 6G → 5G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins, même quand le
/// PID change. Vraies Noire et Noire 2 ; les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen5TransferTests
{
    private const ushort Pikachu = 25, Raichu = 26, Wooper = 194, Growlithe = 58, Gengar = 94, Dialga = 483, Arceus = 493, Keldeo = 647, Froakie = 656;
    private const ushort Tackle = 33;
    private const int Levitate = 26, Leftovers = 234, FlamePlate = 298, FistPlate = 303, Tm001 = 328, CovertCloak = 1885, AssaultVest = 640;

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK5 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? SwitchSaves.Black2(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK5>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Black2(), pk, out var error));
        return error;
    }

    [Fact]
    public void ScarletAndViolet_LeadToFifthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.B, GameVersion.W, GameVersion.B2, GameVersion.W2 }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { SwitchSaves.Black(), SwitchSaves.Black2() })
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
        Assert.Equal((Nature.Timid, "Abcdefghij", "Ghalhyu", GameVersion.B2, (ushort)30002, (byte)30, original.Gender, original.IsShiny),
            (arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Version, arrived.MetLocation, arrived.MetLevel, arrived.Gender, arrived.IsShiny));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal(Evs(original), Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal(Levitate, Arrive(Pokemon(Gengar)).Ability);
        var hisui = Pokemon();
        hisui.Ball = (byte)Ball.LAUltra;
        Assert.Equal((byte)Ball.Ultra, Arrive(hisui).Ball);
    }

    [Fact]
    public void Refusals_AddUp()
    {
        foreach (var species in new[] { Wooper, Growlithe, Raichu }) // Paldea, Hisui, Alola
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Froakie}).", Refusal(Pokemon(Froakie)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseT;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void Forms_FollowTheFifthGeneration()
    {
        var arceus = Pokemon(Arceus, form: 9);
        arceus.HeldItem = FlamePlate;
        var fire = Arrive(arceus);
        Assert.Equal((FlamePlate, (byte)9), (fire.HeldItem, fire.Form));
        Assert.Equal(0, Arrive(Pokemon(Dialga, form: 1)).Form);
        Assert.Equal(1, Arrive(Pokemon(Keldeo, form: 1)).Form);
        Assert.Equal(0, Arrive(Pokemon(Keldeo, form: 1), SwitchSaves.Black()).Form); // forme ajoutée par Noire 2
    }

    [Theory]
    [InlineData(Leftovers, Leftovers, 0)]
    [InlineData(FistPlate, FistPlate, 0)]
    [InlineData(Tm001, 0, Tm001)]
    [InlineData(AssaultVest, 0, AssaultVest)] // de la 6G
    [InlineData(CovertCloak, 0, CovertCloak)] // de la 9G
    public void HeldItem_Stays_OrGoesBackToTheBag(int item, int arrived, int returned)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        var source = SwitchSaves.Scarlet();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "ecarlate.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Black2()), "noire-2.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((arrived, returned), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("noire-2.sav")]
    [InlineData("noire-2.sav", "y.sav")] // s'arrête en 6G, puis en 7G, au retour
    [InlineData("noire-2.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "y.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "rubis-omega.sav", "noire-2.sav")]
    [InlineData("noire-2.sav", "lets-go.sav")]
    [InlineData("noire-2.sav", "epee.sav")]
    [InlineData("epee.sav", "noire-2.sav", "legendes.sav")]
    public async Task Down_ThenUp_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));

        var (back, transfer) = await Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        Assert.Equal((9, 9), (transfer.Kept?.Generation, transfer.Home));
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(Assert.IsType<PK9>(back)));
        Assert.DoesNotContain(9, await Kept(db));

        // Redescendu : toujours né en 9G pour la 5G.
        var (again, _) = await Travel(db, back, "ecarlate.sav", "noire-2.sav");
        Assert.Equal(((ushort)30002, GameVersion.B2, 31), (again.MetLocation, again.Version, again.IV_ATK));
    }

    [Fact]
    public async Task ResoluteKeldeo_ThroughBlack_FindsItsFormAgain()
    {
        var original = Pokemon(Keldeo, form: 1);
        using var db = await Stored(("ecarlate.sav", original));
        Assert.True((await db.StoredSaves().AddAsync("sacha", "noir.sav", SwitchSaves.File(SwitchSaves.Black()))).Ok);
        var (inBlack, _) = await Travel(db, original, "ecarlate.sav", "noir.sav");
        Assert.Equal(0, inBlack.Form);
        var (back, _) = await Travel(db, inBlack, "noir.sav", "ecarlate.sav");
        Assert.Equal(1, back.Form);
    }

    [Theory]
    [InlineData("y.sav", 6, GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", 7, GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, int generation, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));
        var (stopped, transfer) = await Travel(db, original, "ecarlate.sav", "noire-2.sav", stop);
        Assert.Equal((generation, 9), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, "Abcdefghijkl", "Ghalhyus", Nature.Timid, version, (ushort)30001, attack),
            (stopped.PID, stopped.Nickname, stopped.OriginalTrainerName, stopped.Nature, stopped.Version, stopped.MetLocation, stopped.IV_ATK));
        Assert.Contains(9, await Kept(db)); // le reste l'attend en 9G
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndBlack2_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Stored(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "noire-2.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4, "Abcdefghijkl"), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK, pk.Nickname));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ecarlate.sav", "y.sav")]
    public async Task RealPokemonOfBlack2_ThroughScarlet_ComesBackAsItWas_AndLegal(params string[] path)
    {
        using var db = await Stored();
        var originals = SwitchSaves.Black2().BoxData.OfType<PK5>()
            .Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SV.IsPresentInGame(p.Species, p.Form)).Take(5).ToList();
        foreach (var original in originals)
        {
            var (back, _) = await Travel(db, original, ["noire-2.sav", .. path, "noire-2.sav"]);
            var pk = Assert.IsType<PK5>(back);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(5, originals.Count);
    }

    /// <summary>
    /// Un vrai Pokémon de la 4G ou de la 5G, monté sur Switch, revenu, puis monté sur 3DS, y a la région de la console : sans elle, PKHeX
    /// le juge illégal (bug vu dans le navigateur, 2026-12-21 ; droit de la 5G à la 6G, il l'a toujours eue).
    /// </summary>
    [Theory]
    [InlineData("noire-2.sav", "ecarlate.sav", "y.sav")]
    [InlineData("noire-2.sav", "epee.sav", "y.sav")]
    [InlineData("noire-2.sav", "epee.sav", "ultra-soleil.sav")]
    [InlineData("noire-2.sav", "lets-go.sav", "y.sav")]
    [InlineData("perle.sav", "epee.sav", "y.sav")]
    [InlineData("perle.sav", "epee.sav", "ultra-soleil.sav")]
    public async Task BackFromTheSwitch_ThenOnThe3ds_HasTheRegionOfItsConsole(string home, string via, string to)
    {
        using var db = await Stored();
        var table = via switch { "lets-go.sav" => (IPersonalTable)PersonalTable.GG, "epee.sav" => PersonalTable.SWSH, _ => PersonalTable.SV };
        var original = SwitchSaves.Old(home).BoxData.First(p => p.Species != 0 && !p.IsEgg && table.IsPresentInGame(p.Species, p.Form));
        var (arrived, _) = await Travel(db, original, home, via, home, to);
        var console = (IRegionOrigin)SwitchSaves.Old(to);
        var region = (IRegionOrigin)arrived;
        Assert.Equal((console.ConsoleRegion, console.Country, console.Region), (region.ConsoleRegion, region.Country, region.Region));
        if (to == "y.sav") // la console de cette Ultra-Soleil (Amériques, pays France) est jugée illégale pour tous ses Pokémon
            Assert.DoesNotContain(SwitchSaves.Illegalities(arrived), i => i.StartsWith("Geography", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        // Le PID change en 5G (sexe, talent) : la vieille copie d'Écarlate a encore l'ancien.
        var original = Pokemon(pid: 0x12345601);
        using var db = await Stored(("ecarlate.sav", original));
        var (inBlack2, _) = await Travel(db, original, "ecarlate.sav", "noire-2.sav");
        Assert.NotEqual(original.PID, inBlack2.PID);
        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Noire 2 — ", copy.StoredSaveLabel);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "noire-2.sav");
        var inBlack2 = Gen5ToGen4TransferTests.Find(db, "noire-2.sav", Arrive(original).PID);
        Assert.Equal((Nature.Timid, 31), (inBlack2.Nature, inBlack2.IV_ATK));
        await arrive(db, inBlack2, "ecarlate.sav");
        var back = Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID));
        Assert.Equal((Nature.Modest, MoveType.Ghost, 4), (back.Nature, back.TeraTypeOverride, back.IV_ATK));
    }
}
