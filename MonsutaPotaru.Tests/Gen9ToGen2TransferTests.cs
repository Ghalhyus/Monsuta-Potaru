using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen3TransferTests;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 2e génération (Or, Argent, Cristal), qu'aucun vrai jeu ne fait : la 9G → 3G puis la 3G → 2G,
/// mêmes règles ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins, Rouge compris ; confirmation.
/// Vraies Argent, Rouge Feu et Rouge ; les autres fabriquées.
/// </summary>
public sealed class Gen9ToGen2TransferTests : PageTestContext
{
    private const ushort Pikachu = 25, Raichu = 26, Growlithe = 58, Gengar = 94, Wooper = 194, Ralts = 280;
    private const ushort Tackle = 33, FireBlast = 126, TakeDown = 36;
    private const int Leftovers = 234, LifeOrb = 270, CovertCloak = 1885;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK2 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(Silver(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK2>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error));
        return error;
    }

    // ---------- Paires et conversion ----------

    [Fact]
    public void ScarletAndViolet_LeadToSecondGenerationGames_NeverTheKoreanOnes()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.GD, GameVersion.SI, GameVersion.C }, GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
        }
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var original = Pokemon();
        original.HeldItem = Leftovers;
        var arrived = Arrive(original);
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321, original.EXP, original.IsShiny, original.Gender),
            (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16, arrived.EXP, arrived.IsShiny, arrived.Gender));
        // Attaque : 15, l'entraînement ultime valant un vrai IV à 31 ; les autres, la moitié des IV.
        Assert.Equal([15, 4, 8, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]);
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2, Leftovers), (arrived.EV_ATK, arrived.Move1_PPUps, SaveBag.HeldItem(arrived)));
    }

    /// <summary>Le numéro de la CT d'Écarlate qui apprend cette capacité.</summary>
    private static int Machine(ushort move) => ItemStorage9SV.Machine[PersonalInfo9SV.MachineMoves.IndexOf(move)];

    [Fact]
    public void HeldMachine_BecomesTheOneOfTheSameMove_OrIsRefusedFromStorage()
    {
        var pk = Pokemon();
        pk.HeldItem = Machine(FireBlast); // CT38 en 2G
        Assert.Equal(328 + 37, SaveBag.HeldItem(Arrive(pk)));
        pk.HeldItem = Machine(TakeDown); // CT001, sans équivalent en 2G : pas la CT01 (Dynamopoing)
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(pk));

        var diamond = Diamond();
        diamond.HeldItem = 337; // CT10 : Rengorgement dans Diamant Étincelant, Puissance Cachée de la 2G à la 4G
        Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(diamond));
    }

    [Fact]
    public void WhatTheSecondGenerationCannotHold_IsRefused()
    {
        foreach (var species in new[] { Wooper, Growlithe, Raichu }) // Paldea, Hisui, Alola
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Ralts}).", Refusal(Pokemon(Ralts)));
        foreach (var item in new[] { LifeOrb, CovertCloak }) // au stockage interne, pas de sac où les rendre
        {
            var holder = Pokemon();
            holder.HeldItem = item;
            Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(holder));
        }
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        var foreign = Pokemon();
        foreign.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(foreign));
        foreign.Language = (int)LanguageID.Korean;
        Assert.Equal("Un Pokémon coréen de la 4G à la 9G ne peut pas aller dans un jeu Game Boy.", Refusal(foreign));
        foreign.Language = (int)LanguageID.Japanese;
        Assert.Equal(SaveSession.Gen3RegionRefusal, Refusal(foreign));
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("argent.sav")]
    [InlineData("argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav", "epee.sav")] // s'arrête partout
    [InlineData("argent.sav", "perle.sav")]
    [InlineData("argent.sav", "ultra-soleil.sav")]
    [InlineData("argent.sav", "epee.sav")]
    [InlineData("argent.sav", "rouge.sav")]
    [InlineData("argent.sav", "rouge.sav", "argent.sav", "y.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav")]
    [InlineData("argent.sav", "lets-go.sav")]
    public async Task BackUp_ByAnyPath_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));

        var (back, transfer) = await Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        Assert.Equal((9, 9), (transfer.Kept?.Generation, transfer.Home));
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(Assert.IsType<PK9>(back))); // IV et EV compris, pas ceux des DV
        Assert.Equal(original.CurrentFriendship, back.CurrentFriendship);
        Assert.DoesNotContain(9, await Kept(db));
        Assert.Equal(0, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Theory]
    [InlineData("rouge-feu.sav", GameVersion.FR, 31)]
    [InlineData("perle.sav", GameVersion.P, 31)]
    [InlineData("noire-2.sav", GameVersion.B2, 31)]
    [InlineData("y.sav", GameVersion.Y, 31)]
    [InlineData("ultra-soleil.sav", GameVersion.US, 4)] // la 7G connaît l'entraînement ultime : ses vrais IV
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, GameVersion version, int attack)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var (inSilver, _) = await Travel(db, original, "ecarlate.sav", "argent.sav");
        Assert.Equal([4, 5, 6, 7, 9], await Kept(db)); // comme s'il s'était arrêté de la 7G à la 3G
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Écarlate", await origins.GameNameAsync(PokemonFingerprint.Of(inSilver)));
        Assert.Equal("Timide", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inSilver)));

        var (stopped, transfer) = await Travel(db, inSilver, "argent.sav", stop);

        Assert.Equal((9, Nature.Timid, attack, version), (transfer.Home, stopped.Nature, stopped.IV_ATK, stopped.Version));
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndSilver_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "argent.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ecarlate.sav", "epee.sav")]
    public async Task PokemonBornInGen2_ThroughScarlet_ComesBackAsItWas(params string[] path)
    {
        using var db = await StoredWithOlder();
        var original = (PK2)Silver().BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0 && PersonalTable.SV.IsPresentInGame(p.Species, 0) && PersonalTable.SWSH.IsPresentInGame(p.Species, 0));
        var (back, _) = await Travel(db, original, ["argent.sav", .. path, "argent.sav"]);
        var pk = Assert.IsType<PK2>(back);
        Assert.Equal((original.Species, original.DV16, original.EXP, original.TID16, original.OriginalTrainerName, original.Nickname, original.CurrentFriendship),
            (pk.Species, pk.DV16, pk.EXP, pk.TID16, pk.OriginalTrainerName, pk.Nickname, pk.CurrentFriendship));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await StoredWithOlder();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "argent.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "argent.sav"));
        Assert.Equal([4, 5, 6, 7, 9], await Kept(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopyIsRecognized_AndRibbonsAreFollowedAgainOnceBack()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inSilver, _) = await Travel(db, original, "ecarlate.sav", "argent.sav");
        await using (var context = db.NewContext())
            Assert.StartsWith("Argent — ", Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, inSilver, "argent.sav", "ecarlate.sav");
        Assert.StartsWith("Écarlate — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    // ---------- Page ----------

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_SaysWhatChanges_AndWhatIsKept()
    {
        var original = Pokemon(Gengar);
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        var text = await Dialog(db, "ecarlate.sav", "argent.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("S'appellera « Abcdefghij » en 2G : un surnom y a 10 lettres au plus.", text);
        Assert.Contains("Son entraînement ultime (Attaque) comptera comme de vrais IV à 31 en 2G.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 9G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, type Téracristal Spectre, menthe (nature Timide), IV, EV, Ball, rubans et lieu de capture.", text);

        var (inSilver, _) = await Travel(db, original, "ecarlate.sav", "argent.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", await Dialog(db, "argent.sav", "ecarlate.sav", inSilver));
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 9G.", await Dialog(db, "argent.sav", "ultra-soleil.sav", inSilver));

        var (inRed, _) = await Travel(db, inSilver, "argent.sav", "rouge.sav");
        Assert.Contains("Retrouve ce qu'il avait en 9G : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }
}
