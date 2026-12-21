using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 6e génération (X, Y, Rubis Oméga, Saphir Alpha), qu'aucun vrai jeu ne fait : la 9G → 7G
/// (<see cref="Gen8Transfer.Stage"/>) puis la 7G → 6G, mêmes règles ; souvenirs écrits comme s'il s'était arrêté en 7G, rendus par tous
/// les chemins. Vraies Y et Rubis Oméga ; les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen6TransferTests
{
    private const ushort Pikachu = 25, Raichu = 26, Wooper = 194, Growlithe = 58, Gengar = 94, Gallade = 475, Dialga = 483, Arceus = 493, Oricorio = 741;
    private const ushort Tackle = 33;
    private const int Levitate = 26, CursedBody = 130, Steadfast = 80, Sharpness = 292;
    private const int Leftovers = 234, FistPlate = 303, Tm001 = 328, ElectricSeed = 881, CovertCloak = 1885;

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK6 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? SwitchSaves.Y(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK6>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.Y(), pk, out var error));
        return error;
    }

    [Fact]
    public void ScarletAndViolet_LeadToSixthGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.X, GameVersion.Y, GameVersion.OR, GameVersion.AS }, GenerationTransfer.TargetVersions(source).ToHashSet());
            foreach (var target in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
            {
                Assert.True(GenerationTransfer.CanTransfer(source, target));
                Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
                Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            }
        }
    }

    [Fact]
    public void BothSteps_ApplyTheirRules()
    {
        // Menthe en vraie nature, IV entraîné à 31, attaque de la 9G oubliée ; talents de la 9G et de la 7G remplacés.
        var original = Pokemon();
        var arrived = Arrive(original);
        Assert.Equal((original.PID, Nature.Timid, "Abcdefghijkl", "Ghalhyus", (byte)Ball.Dream, GameVersion.Y, (ushort)30001, (byte)30),
            (arrived.PID, arrived.Nature, arrived.Nickname, arrived.OriginalTrainerName, arrived.Ball, arrived.Version, arrived.MetLocation, arrived.MetLevel));
        Assert.Equal([20, 31, 9, 25, 3, 17], Ivs(arrived));
        Assert.Equal(Evs(original), Evs(arrived));
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        var y = (SAV6)SwitchSaves.Y();
        Assert.Equal((y.ConsoleRegion, y.Country), (arrived.ConsoleRegion, arrived.Country));

        var gengar = Pokemon(Gengar);
        Assert.Equal((CursedBody, Levitate), (gengar.Ability, Arrive(gengar).Ability));
        var gallade = Pokemon(Gallade);
        (gallade.Ability, gallade.AbilityNumber, gallade.Ball) = (Sharpness, 2, (byte)Ball.LAHeavy);
        var inY = Arrive(gallade);
        Assert.Equal((Steadfast, (byte)Ball.Heavy), (inY.Ability, inY.Ball));
    }

    [Fact]
    public void Refusals_AddUp()
    {
        foreach (var (species, form) in new (ushort, byte)[] { (Wooper, 1), (Growlithe, 1), (Raichu, 1), (Pikachu, 1) }) // Paldea, Hisui, Alola, casquette
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: form)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Oricorio}).", Refusal(Pokemon(Oricorio)));
        var chinese = Pokemon();
        chinese.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(chinese));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
    }

    [Fact]
    public void FormsGivenByAnItem_FollowTheSixthGeneration()
    {
        var plate = Pokemon(Arceus, form: 1);
        plate.HeldItem = FistPlate;
        var held = Arrive(plate);
        Assert.Equal((1, FistPlate), (held.Form, held.HeldItem));
        Assert.Equal(0, Arrive(Pokemon(Dialga, form: 1)).Form);
    }

    [Theory]
    [InlineData(Leftovers, Leftovers, 0)]
    [InlineData(Tm001, 0, Tm001)]
    [InlineData(ElectricSeed, 0, ElectricSeed)] // de la 7G
    [InlineData(CovertCloak, 0, CovertCloak)] // de la 9G
    public void HeldItem_Stays_OrGoesBackToTheBag(int item, int arrived, int returned)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        var source = SwitchSaves.Scarlet();
        source.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), "ecarlate.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(SwitchSaves.Y()), "y.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        Assert.Equal((arrived, returned), (session.Target.GetSlot(transfer.Box, transfer.Slot)!.HeldItem, transfer.ReturnedItem));
    }

    // ---------- Souvenirs ----------

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    [InlineData("y.sav", "ultra-soleil.sav")] // s'arrête en 7G au retour
    [InlineData("y.sav", "ultra-soleil.sav", "y.sav")]
    [InlineData("y.sav", "lets-go.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    [InlineData("y.sav", "epee.sav")]
    [InlineData("epee.sav", "y.sav", "legendes.sav")]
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

        // Redescendu : toujours né en 9G pour la 6G.
        var (again, _) = await Travel(db, back, "ecarlate.sav", "y.sav");
        Assert.Equal(((ushort)30001, GameVersion.Y, 31), (again.MetLocation, again.Version, again.IV_ATK));
    }

    [Fact]
    public async Task StoppingInTheSeventh_ItArrivesThereForTheFirstTime()
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));
        var (inUltraSun, transfer) = await Travel(db, original, "ecarlate.sav", "y.sav", "ultra-soleil.sav");
        var pk = Assert.IsType<PK7>(inUltraSun);
        Assert.Equal((7, 9), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((Nature.Timid, GameVersion.US, (ushort)30001, 4, true), (pk.Nature, pk.Version, pk.MetLocation, pk.IV_ATK, pk.HT_ATK));
        Assert.Contains(9, await Kept(db)); // le reste l'attend en 9G
    }

    [Fact]
    public async Task StraightFromYIntoSword_ArrivesAsByHome()
    {
        var original = Pokemon();
        using var db = await Stored(("ecarlate.sav", original));
        var (inSword, _) = await Travel(db, original, "ecarlate.sav", "y.sav", "epee.sav");
        var direct = SaveSession.PrepareFor(SwitchSaves.Sword("Nabil", 778), original, out _)!;
        Assert.Equal((direct.Version, direct.MetLocation, Nature.Modest, Nature.Timid, 4), (inSword.Version, inSword.MetLocation, inSword.Nature, inSword.StatAlignment, inSword.IV_ATK));
        Assert.Contains(9, await Kept(db));
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndY_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await Stored(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "y.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ultra-soleil.sav", "ecarlate.sav")]
    [InlineData("epee.sav", "ecarlate.sav")]
    public async Task RealPokemonOfY_ThroughScarlet_ComesBackAsItWas_AndLegal(params string[] path)
    {
        using var db = await Stored();
        var originals = SwitchSaves.Y().BoxData.OfType<PK6>().Where(p => p.Species != 0 && !p.IsEgg && PersonalTable.SV.IsPresentInGame(p.Species, p.Form)
            && PersonalTable.SWSH.IsPresentInGame(p.Species, p.Form)).Take(3).ToList();
        foreach (var original in originals)
        {
            var (back, transfer) = await Travel(db, original, ["y.sav", .. path, "y.sav"]);
            var pk = Assert.IsType<PK6>(back);
            Assert.Equal(6, transfer.Kept?.Generation);
            Assert.Equal((original.PID, original.Version, original.MetLocation, original.MetLevel, original.Ball, original.Ability, original.Nature),
                (pk.PID, pk.Version, pk.MetLocation, pk.MetLevel, pk.Ball, pk.Ability, pk.Nature));
            Assert.Equal((original.ConsoleRegion, original.Country, original.Region, original.OriginalTrainerAffection), (pk.ConsoleRegion, pk.Country, pk.Region, pk.OriginalTrainerAffection));
            Assert.Equal(SwitchSaves.Illegalities(original), SwitchSaves.Illegalities(pk));
        }
        Assert.Equal(3, originals.Count);
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "y.sav")] // en X / Y, le costume attend encore
    public async Task CosplayPikachu_PutsItsCostumeBack_AfterScarlet(params string[] path)
    {
        var original = Gen6ToGen5TransferTests.Pokemon(Pikachu, gender: 1);
        (original.Version, original.Form) = (GameVersion.OR, 3);
        using var db = await Stored(("rubis-omega.sav", original));
        var (back, _) = await Travel(db, original, ["rubis-omega.sav", .. path, "rubis-omega.sav"]);
        Assert.Equal((Pikachu, (byte)3, original.PID, GameVersion.OR), (back.Species, back.Form, back.PID, back.Version));
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughScarletAndY_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await Stored(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "ecarlate.sav", "y.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_SameRules_AndBack(bool gts)
    {
        var original = Pokemon();
        using var db = await Stored();
        var arrive = gts ? (Func<TestDatabase, PKM, string, Task>)Gen4ToGen3TransferTests.RetrieveFromGts : Gen4ToGen3TransferTests.WithdrawFromStorage;
        await arrive(db, original, "y.sav");
        var inY = Gen5ToGen4TransferTests.Find(db, "y.sav", original.PID);
        Assert.Equal((Nature.Timid, 31), (inY.Nature, inY.IV_ATK));
        await arrive(db, inY, "ecarlate.sav");
        var back = Assert.IsType<PK9>(Gen5ToGen4TransferTests.Find(db, "ecarlate.sav", original.PID));
        Assert.Equal((Nature.Modest, MoveType.Ghost, 4), (back.Nature, back.TeraTypeOverride, back.IV_ATK));
    }
}
