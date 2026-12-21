using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen7ToGen6TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de Let's Go vers Soleil, Lune, Ultra-Soleil et Ultra-Lune, qu'aucun vrai jeu ne fait et que PKHeX ne sait pas faire
/// (2026-12-21) : comme depuis la 8G (<see cref="Gen8Transfer"/>), sans EV, formes d'Alola gardées, attaques de partenaire oubliées ;
/// bonbons, taille et poids gardés par le site et rendus dans Let's Go ; un Pokémon de la 7G ou de la 6G redevient celui qu'il
/// était ; confirmation. Vraies Ultra-Soleil et Y ; Let's Go et Épée fabriquées.
/// </summary>
public sealed class LetsGoToGen7TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Pikachu = 25, Raichu = 26, Meltan = 808;
    private const ushort Tackle = 33, ZippyZap = 729;
    private const int KeenEye = 51;

    private static PK7 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(SwitchSaves.UltraSun(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK7>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(SwitchSaves.UltraSun(), pk, out var error));
        return error;
    }

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    private static int[] Evs(PKM pk) => [pk.EV_HP, pk.EV_ATK, pk.EV_DEF, pk.EV_SPA, pk.EV_SPD, pk.EV_SPE];

    // ---------- Paire et conversion ----------

    [Fact]
    public void LetsGo_LeadsToSunAndUltraSun_ArrivingIllegal_AndBack()
    {
        foreach (var target in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun() })
        {
            Assert.True(GenerationTransfer.CanTransfer(SwitchSaves.LetsGo(), target));
            Assert.True(GenerationTransfer.ArrivesIllegal(SwitchSaves.LetsGo(), target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, SwitchSaves.LetsGo()));
        }
        Assert.Superset(new HashSet<GameVersion> { GameVersion.SN, GameVersion.MN, GameVersion.US, GameVersion.UM },
            GenerationTransfer.TargetVersions(SwitchSaves.LetsGo()).ToHashSet());
    }

    [Fact]
    public void BornInLetsGo_ArrivesAsReceivedByTrade_WithoutEvs()
    {
        var original = LetsGoPokemon();
        original.Move2 = ZippyZap; // attaque de partenaire, que la 7G n'a pas
        original.RefreshChecksum();

        var arrived = Arrive(original);

        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Poke, "Ghalhyus", 4321, 180),
            (arrived.PID, arrived.EncryptionConstant, arrived.Nature, arrived.Ability, arrived.Ball, arrived.OriginalTrainerName, (int)arrived.TID16, (int)arrived.OriginalTrainerFriendship));
        Assert.Equal((GameVersion.US, 30001, 30), (arrived.Version, (int)arrived.MetLocation, (int)arrived.MetLevel));
        Assert.Equal(Ivs(original), Ivs(arrived));
        Assert.Equal((true, 0), (arrived.HT_DEF, arrived.EVTotal)); // ses bonbons restent dans son souvenir
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.NotEqual(0, arrived.ConsoleRegion); // celle de la sauvegarde d'arrivée
    }

    [Fact]
    public void AlolanForm_IsKept_ButPartnerAndMeltan_AreRefused()
    {
        var raichu = LetsGoPokemon(Raichu);
        raichu.Form = 1;
        raichu.RefreshChecksum();
        Assert.Equal(1, Arrive(raichu).Form);

        var partner = LetsGoPokemon(Pikachu);
        partner.Form = 8;
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(partner));
        Assert.Equal("Cette espèce n'existe pas dans ce jeu.", Refusal(LetsGoPokemon(Meltan)));
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData]
    [InlineData("y.sav")]
    [InlineData("epee.sav")]
    [InlineData("y.sav", "noire-2.sav")]
    public async Task LetsGo_ThroughUltraSun_ComesBackWithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon(Pikachu); // Épée n'a pas de Roucool
        using var db = await Stored(("lets-go.sav", original));
        var (inUltraSun, _) = await Travel(db, original, "lets-go.sav", "ultra-soleil.sav");
        Assert.Contains(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));

        var (home, _) = await Travel(db, inUltraSun, ["ultra-soleil.sav", .. path, "lets-go.sav"]);

        var pb7 = Assert.IsType<PB7>(home);
        Assert.Equal((120, 40, true, GameVersion.GP, 3, original.PID), (pb7.AV_ATK, pb7.AV_HP, pb7.HT_DEF, pb7.Version, (int)pb7.MetLocation, pb7.PID));
        Assert.Equal((original.HeightScalar, original.WeightScalar), (pb7.HeightScalar, pb7.WeightScalar));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    [Fact]
    public async Task PokemonOfUltraSun_ThroughLetsGo_IsItselfAgain()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "ultra-soleil.sav", "lets-go.sav");

        var (back, transfer) = await Travel(db, inLetsGo, "lets-go.sav", "ultra-soleil.sav");

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Abcdefghijkl", true, 40, (byte)2),
            (pk.PID, pk.Nature, pk.Ability, pk.Ball, (int)pk.MetLocation, pk.Version, pk.Nickname, pk.RibbonChampionAlola, (int)pk.ContestCool, pk.ConsoleRegion));
        Assert.Equal(Ivs(original), Ivs(pk));
        Assert.Equal(Evs(original), Evs(pk)); // Let's Go n'a pas d'EV : ceux de la 7G
        Assert.Equal((original.HyperTrainFlags, original.MarkingValue), (pk.HyperTrainFlags, pk.MarkingValue));
        Assert.DoesNotContain(7, await Gen4ToGen3TransferTests.Generations(db));
        Assert.Contains(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db)); // ses bonbons l'attendent
    }

    [Fact]
    public async Task PokemonOfY_ThroughLetsGo_ArrivesAsByPokemonBank_ThenIsItselfAgainInY()
    {
        var original = Gen6ToGen5TransferTests.Pokemon();
        using var db = await Stored(("y.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "y.sav", "lets-go.sav");

        var (inUltraSun, transfer) = await Travel(db, inLetsGo, "lets-go.sav", "ultra-soleil.sav");
        Assert.Equal(6, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.Version, original.MetLocation), (inUltraSun.PID, inUltraSun.Version, inUltraSun.MetLocation));
        Assert.Equal(Evs(original), Evs(inUltraSun));

        var (inY, _) = await Travel(db, inUltraSun, "ultra-soleil.sav", "y.sav");
        Assert.Equal((original.PID, original.Version, original.MetLocation), (inY.PID, inY.Version, inY.MetLocation));
        Assert.Equal(Evs(original), Evs(inY));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsItsCandies(bool gts)
    {
        using var db = await Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, LetsGoPokemon(), "ultra-soleil.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, LetsGoPokemon(), "ultra-soleil.sav"));
        Assert.Contains(TransferMemories.LetsGo, await Gen4ToGen3TransferTests.Generations(db));
    }

    // ---------- Confirmation ----------

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_SaysWhatChanges_ThenWhatComesBack()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));

        var text = await Dialog(db, "lets-go.sav", "ultra-soleil.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Nintendo 3DS.", text);
        Assert.DoesNotContain("retour", text);
        Assert.Contains("Arrivera avec 0 EV : la 7G ne connaît pas ses bonbons.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient dans Let's Go : lieu et date de capture, bonbons, taille et poids.", text);

        var (inUltraSun, _) = await Travel(db, original, "lets-go.sav", "ultra-soleil.sav");
        Assert.Contains("Redevient le Pokémon qu'il était dans Let's Go", await Dialog(db, "ultra-soleil.sav", "lets-go.sav", inUltraSun));
    }

    [Fact]
    public async Task Confirmation_OfAPokemonOfUltraSun_SaysItIsItselfAgain()
    {
        var original = Pokemon(Pidgey);
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inLetsGo, _) = await Travel(db, original, "ultra-soleil.sav", "lets-go.sav");

        var text = await Dialog(db, "lets-go.sav", "ultra-soleil.sav", inLetsGo);
        Assert.Contains("Redevient le Pokémon qu'il était en 7G : nature Modeste, talent Regard Vif.", text);
        Assert.DoesNotContain("Transfert impossible", text);
        Assert.DoesNotContain("0 EV", text);
    }
}
