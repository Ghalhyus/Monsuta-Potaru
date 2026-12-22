using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen3TransferTests;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts d'Écarlate / Violet vers la 1re génération (Rouge, Bleu, Vert, Jaune), qu'aucun vrai jeu ne fait : la 9G → 2G puis le Time
/// Capsule, objet toujours rendu au sac ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins ;
/// confirmation. Vraies Rouge et Bleu ; les autres fabriquées. La 9G a alors toutes ses cibles plus anciennes.
/// </summary>
public sealed class Gen9ToGen1TransferTests : PageTestContext
{
    private const ushort Pikachu = 25, Raichu = 26, Growlithe = 58, Gengar = 94, Tauros = 128, Hoothoot = 163;
    private const ushort Tackle = 33, TeraBlast = 851;
    private const int Leftovers = 234;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static PK9 Pokemon(ushort species = Pikachu, uint pid = 0x523456F9, byte form = 0) => Gen9ToGen8TransferTests.Pokemon(species, pid, form);

    private static PK1 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(Red(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK1>(arrived);
    }

    private static string Refusal(PKM pk)
    {
        Assert.Null(SaveSession.PrepareFor(Red(), pk, out var error));
        return error;
    }

    // ---------- Paires et conversion ----------

    [Fact]
    public void ScarletAndViolet_LeadToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Scarlet(), SwitchSaves.Scarlet(version: GameVersion.VL) })
        foreach (var target in new[] { Red(), SwitchSaves.Old("bleu.sav") })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            Assert.Contains(GameVersion.YW, GenerationTransfer.TargetVersions(source));
        }
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var original = Pokemon();
        var arrived = Arrive(original);
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321, original.EXP), (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16, arrived.EXP));
        Assert.Equal([15, 4, 8, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]); // entraînement ultime : 15
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2), (arrived.EV_ATK, arrived.Move1_PPUps));

        original.SetMoves([TeraBlast]); // aucune ne reste : les dernières apprises par niveau en 1G
        Assert.InRange((int)Arrive(original).Move1, 1, 165);
    }

    [Fact]
    public void HeldItem_AlwaysGoesBackToTheBag()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", Refusal(pk)); // stockage interne : pas de sac où le rendre

        var scarlet = SwitchSaves.Scarlet();
        scarlet.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(scarlet), "ecarlate.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(Leftovers, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Equal(1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Leftovers));
    }

    [Fact]
    public void WhatTheFirstGenerationCannotHold_IsRefused()
    {
        foreach (var species in new[] { Tauros, Growlithe, Raichu }) // Paldea, Hisui, Alola
            Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(species, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Hoothoot}).", Refusal(Pokemon(Hoothoot)));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        var foreign = Pokemon();
        foreign.Language = (int)LanguageID.ChineseS;
        Assert.Equal(SaveSession.ChineseRefusal, Refusal(foreign));
        foreign.Language = (int)LanguageID.Korean;
        Assert.Equal(SaveSession.Gen4KoreanToGameBoyRefusal, Refusal(foreign));
        foreign.Language = (int)LanguageID.Japanese;
        Assert.Equal(SaveSession.Gen3RegionRefusal, Refusal(foreign));
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("rouge.sav")]
    [InlineData("rouge.sav", "argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav", "epee.sav")] // s'arrête partout
    [InlineData("rouge.sav", "perle.sav")]
    [InlineData("rouge.sav", "ultra-soleil.sav")]
    [InlineData("rouge.sav", "epee.sav")]
    [InlineData("rouge.sav", "argent.sav")]
    [InlineData("rouge.sav", "lets-go.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav", "rouge.sav")]
    public async Task BackUp_ByAnyPath_IsTheScarletPokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));

        var (back, transfer) = await Travel(db, original, ["ecarlate.sav", .. path, "ecarlate.sav"]);

        Assert.Equal((9, 9), (transfer.Kept?.Generation, transfer.Home));
        original.HeightScalar = original.Scale; // comme HOME
        original.RefreshChecksum();
        Assert.Equal(Gen9ToGen8TransferTests.Identity(original), Gen9ToGen8TransferTests.Identity(Assert.IsType<PK9>(back))); // IV et EV compris, pas ceux des DV
        Assert.Equal(original.CurrentFriendship, back.CurrentFriendship); // la 1G n'en a pas : le site l'a gardé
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
        var (inRed, _) = await Travel(db, original, "ecarlate.sav", "rouge.sav");
        Assert.Equal([4, 5, 6, 7, 9], await Kept(db)); // comme s'il s'était arrêté à chaque étape
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Écarlate", await origins.GameNameAsync(PokemonFingerprint.Of(inRed)));
        Assert.Equal("Timide", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inRed)));

        var (stopped, transfer) = await Travel(db, inRed, "rouge.sav", stop);

        Assert.Equal((9, Nature.Timid, attack, version), (transfer.Home, stopped.Nature, stopped.IV_ATK, stopped.Version));
    }

    [Fact]
    public async Task PokemonOfSword_ThroughScarletAndRed_FindsItsDynamaxLevelAgain()
    {
        var original = Gen8ToGen7TransferTests.Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var (back, _) = await Travel(db, original, "epee.sav", "ecarlate.sav", "rouge.sav", "epee.sav");
        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((true, (byte)7, Nature.Modest, GameVersion.SW, 4), (pk.CanGigantamax, pk.DynamaxLevel, pk.Nature, pk.Version, pk.IV_ATK));
    }

    [Theory]
    [InlineData("ecarlate.sav")]
    [InlineData("ecarlate.sav", "ultra-soleil.sav")]
    [InlineData("ecarlate.sav", "argent.sav")]
    public async Task PokemonBornInGen1_ThroughScarlet_ComesBackAsItWas(params string[] path)
    {
        using var db = await StoredWithOlder();
        var original = (PK1)Red().BoxData.First(p => p.Species != 0 && PersonalTable.SV.IsPresentInGame(p.Species, 0));
        var (back, _) = await Travel(db, original, ["rouge.sav", .. path, "rouge.sav"]);
        var pk = Assert.IsType<PK1>(back);
        Assert.Equal((original.Species, original.DV16, original.EXP, original.TID16, original.OriginalTrainerName, original.Nickname),
            (pk.Species, pk.DV16, pk.EXP, pk.TID16, pk.OriginalTrainerName, pk.Nickname));
    }

    // ---------- Même règle ailleurs, doublons, page ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await StoredWithOlder();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "rouge.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "rouge.sav"));
        Assert.Equal([4, 5, 6, 7, 9], await Kept(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("ecarlate.sav", original));
        await Travel(db, original, "ecarlate.sav", "rouge.sav");
        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Rouge — ", copy.StoredSaveLabel);
    }

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_SaysWhatChanges_ThenWhatComesBack()
    {
        var original = Pokemon(Gengar);
        original.HeldItem = Leftovers;
        using var db = await StoredWithOlder(("ecarlate.sav", original));

        var text = await Dialog(db, "ecarlate.sav", "rouge.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Objet rendu à ton sac : Restes", text);
        Assert.Contains("Son entraînement ultime (Attaque) comptera comme de vrais IV à 31 en 1G.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 9G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, type Téracristal Spectre, menthe (nature Timide), IV, EV, Ball, rubans et lieu de capture.", text);

        var (inRed, _) = await Travel(db, original, "ecarlate.sav", "rouge.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", await Dialog(db, "rouge.sav", "ecarlate.sav", inRed));
        Assert.Contains("Retrouve ce qu'il avait en 9G : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 9G.", await Dialog(db, "rouge.sav", "ultra-soleil.sav", inRed));
    }
}
