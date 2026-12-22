using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 1re (Rouge,
/// Bleu, Vert, Jaune), qu'aucun vrai jeu ne fait (2026-12-21) : la 8G → 2G (<see cref="Gen8ToGen2TransferTests"/>) puis le Time
/// Capsule, avec les mêmes souvenirs. Vraies sauvegardes de l'utilisateur : <c>epee.sav</c> en départ, <c>rouge.sav</c> en
/// arrivée ; les autres fabriquées.
/// </summary>
public sealed class Gen8ToGen1TransferTests : PageTestContext
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Hoothoot = 163;
    private const ushort Tackle = 33;
    private const int Leftovers = 234;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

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

    private static Task<TestDatabase> StoredWithOlder(params (string File, PKM Pokemon)[] added) => Gen8ToGen3TransferTests.StoredWithOlder(added);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen8_LeadsToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        foreach (var target in new[] { Red(), SwitchSaves.Old("bleu.sav") })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            Assert.Contains(GameVersion.YW, GenerationTransfer.TargetVersions(source));
        }
    }

    [Fact]
    public void RealSword_EveryFirstGenerationPokemon_ArrivesInRed()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old("epee.sav")), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK8 pk)
                continue;
            if (pk.Species > 151 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 151 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK1>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            var known = pk.Moves.Where(m => m is > 0 and <= 165).ToList();
            if (known.Count > 0) // sinon, ses dernières attaques apprises par niveau en 1G
                Assert.Equal(known, arrived.Moves.Where(m => m != 0));
            Assert.InRange((int)arrived.Move1, 1, 165);
            Assert.Equal(pk.HeldItem, transfer.ReturnedItem); // la 1G ne tient rien
            moved++;
        }
        Assert.True(moved > 10 && refused > 100 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var arrived = Arrive(Pokemon());
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321), (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16));
        Assert.Equal([15, 4, 8, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]); // entraînement ultime : 15
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2), (arrived.EV_ATK, arrived.Move1_PPUps));
    }

    [Fact]
    public void HeldItem_AlwaysGoesBackToTheBag()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", Refusal(pk)); // stockage interne : pas de sac où le rendre

        var sword = SwitchSaves.Sword();
        sword.SetBoxSlotAtIndex(pk, 0, 0);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(sword), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(Leftovers, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Equal(1, SaveBag.ReadItems(session.Save!, BagPlace.Bag).GetValueOrDefault(Leftovers));
    }

    [Fact]
    public void WhatTheFirstGenerationCannotHold_IsRefused()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Hoothoot}).", Refusal(Pokemon(Hoothoot)));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), Legends(), Diamond() })
        {
            pk.Language = (int)LanguageID.ChineseS;
            Assert.Equal(SaveSession.ChineseRefusal, Refusal(pk));
            pk.Language = (int)LanguageID.Korean;
            Assert.Equal(SaveSession.Gen4KoreanToGameBoyRefusal, Refusal(pk));
            pk.Language = (int)LanguageID.Japanese;
            Assert.Equal(SaveSession.Gen3RegionRefusal, Refusal(pk));
        }
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("rouge.sav")]
    [InlineData("rouge.sav", "argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav")] // s'arrête partout
    [InlineData("rouge.sav", "perle.sav")]
    [InlineData("rouge.sav", "ultra-soleil.sav")]
    [InlineData("rouge.sav", "argent.sav")]
    [InlineData("rouge.sav", "lets-go.sav")]
    [InlineData("ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav", "rouge.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen8PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));

        var (back, transfer) = await Travel(db, original, ["epee.sav", .. path, "epee.sav"]);

        var pk = Assert.IsType<PK8>(back);
        Assert.Equal((8, 8), (transfer.Kept?.Generation, transfer.Home));
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, Nature.Timid, (ushort)10, GameVersion.SW, true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.StatAlignment, pk.MetLocation, pk.Version, pk.CanGigantamax));
        Assert.Equal(("Abcdefghijkl", "Ghalhyus", (byte)Ball.Dream, true, original.HyperTrainFlags), (pk.Nickname, pk.OriginalTrainerName, pk.Ball, pk.RibbonChampionGalar, pk.HyperTrainFlags));
        Assert.Equal(Ivs(original).Concat(Evs(original)), Ivs(pk).Concat(Evs(pk))); // pas ceux des DV
        Assert.DoesNotContain(8, await Kept(db));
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
        using var db = await StoredWithOlder(("epee.sav", original));
        var (inRed, _) = await Travel(db, original, "epee.sav", "rouge.sav");
        Assert.Equal([4, 5, 6, 7, 8], await Kept(db)); // comme s'il s'était arrêté à chaque étape
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Épée", await origins.GameNameAsync(PokemonFingerprint.Of(inRed)));
        Assert.Equal("Timide", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inRed)));

        var (stopped, transfer) = await Travel(db, inRed, "rouge.sav", stop);

        Assert.Equal((8, Nature.Timid, attack, version), (transfer.Home, stopped.Nature, stopped.IV_ATK, stopped.Version));
    }

    [Theory]
    [InlineData("legendes.sav")]
    [InlineData("diamant.sav")]
    public async Task OtherGamesOfGen8_FindTheirPokemonAgain(string game)
    {
        PKM original = game == "legendes.sav" ? Legends() : Diamond();
        using var db = await StoredWithOlder((game, original));
        var (back, _) = await Travel(db, original, game, "rouge.sav", game);
        Assert.Equal((original.GetType(), original.PID, original.Ball, original.Version, original.MetLocation), (back.GetType(), back.PID, back.Ball, back.Version, back.MetLocation));
        Assert.Equal(original is PA8, back is PA8 { IsAlpha: true, GV_ATK: 5 });
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughGen8AndRed_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await StoredWithOlder(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "epee.sav", "rouge.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    [InlineData("epee.sav", "argent.sav")]
    public async Task PokemonBornInGen1_ThroughGen8_ComesBackAsItWas(params string[] path)
    {
        using var db = await StoredWithOlder();
        var original = (PK1)Red().BoxData.First(p => p.Species != 0 && PersonalTable.SWSH.IsPresentInGame(p.Species, 0));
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

        Assert.Equal([4, 5, 6, 7, 8], await Kept(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        await Travel(db, original, "epee.sav", "rouge.sav");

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
        using var db = await StoredWithOlder(("epee.sav", original));

        var text = await Dialog(db, "epee.sav", "rouge.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Objet rendu à ton sac : Restes", text);
        Assert.Contains("Son entraînement ultime (Attaque) comptera comme de vrais IV à 31 en 1G.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 8G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, menthe (nature Timide), facteur Gigamax, niveau Dynamax, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inRed, _) = await Travel(db, original, "epee.sav", "rouge.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 8G : nature Modeste, talent Corps Maudit.", await Dialog(db, "rouge.sav", "epee.sav", inRed));
        Assert.Contains("Retrouve ce qu'il avait en 8G : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 8G.", await Dialog(db, "rouge.sav", "ultra-soleil.sav", inRed));
    }
}
