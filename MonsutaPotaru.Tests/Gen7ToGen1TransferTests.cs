using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Let's Go compris) vers la 1re (Rouge, Bleu, Vert, Jaune), qu'aucun vrai jeu ne fait
/// (2026-12-20) : la 7G → 2G (<see cref="Gen7ToGen2TransferTests"/>) puis le Time Capsule, avec les mêmes souvenirs. Vraies
/// sauvegardes de l'utilisateur : <c>ultra-soleil.sav</c> en départ, <c>rouge.sav</c> en arrivée ; Let's Go fabriquée.
/// </summary>
public sealed class Gen7ToGen1TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Meowth = 52, Gengar = 94, Hoothoot = 163;
    private const ushort Tackle = 33;
    private const int KeenEye = 51, Leftovers = 234, NormaliumZ = 776;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static PK7 Pokemon(ushort species = Pidgey, byte form = 0) => Gen7ToGen6TransferTests.Pokemon(species, form: form);

    private static PB7 LetsGoPokemon() => Gen7ToGen6TransferTests.LetsGoPokemon();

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

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    private static Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added) => Gen7ToGen2TransferTests.Stored(added);

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Travel(TestDatabase db, PKM pk, params string[] path) => Gen7ToGen6TransferTests.Travel(db, pk, path);

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen7AndLetsGo_LeadToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        foreach (var target in new[] { Red(), SwitchSaves.Old("bleu.sav") })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
            Assert.Contains(GameVersion.YW, GenerationTransfer.TargetVersions(source));
        }
    }

    [Fact]
    public void RealUltraSun_EveryFirstGenerationPokemon_ArrivesInRed()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.UltraSun()), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK7 { IsEgg: false } pk || session.IsLocked(box, slot))
                continue;
            if (pk.Species > 151 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 151 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK1>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            var known = pk.Moves.Where(m => m is > 0 and <= 165).ToList();
            if (known.Count > 0) // sinon, ses dernières attaques apprises par niveau en 1G
                Assert.Equal(known, arrived.Moves.Where(m => m != 0));
            Assert.InRange((int)arrived.Move1, 1, 165);
            Assert.Equal(GenerationTransfer.LosesZCrystal(pk, Red()) ? 0 : pk.HeldItem, transfer.ReturnedItem); // la 1G ne tient rien
            moved++;
        }
        Assert.True(moved > 5 && refused > 20, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void TheSixSteps_ApplyTheirRules()
    {
        var arrived = Arrive(Pokemon());
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321), (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16));
        Assert.Equal([15, 4, 15, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]); // entraînement ultime : 15
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2), (arrived.EV_ATK, arrived.Move1_PPUps));

        var letsGo = Arrive(LetsGoPokemon());
        Assert.Equal((0, 15), (letsGo.EVTotal, letsGo.IV_DEF)); // ses bonbons restent dans son souvenir
    }

    [Fact]
    public void HeldZCrystal_Disappears_WithoutBeingReturned()
    {
        // Choix de l'utilisateur (2026-12-20) : ce n'est qu'une copie ; la 1G ne tient pourtant aucun objet.
        var pk = Pokemon();
        pk.HeldItem = NormaliumZ;
        Assert.True(GenerationTransfer.LosesZCrystal(pk, Red()));
        Arrive(pk); // depuis le stockage interne, sans sac

        var session = new SaveSession();
        var ultraSun = SwitchSaves.UltraSun();
        ultraSun.SetBoxSlotAtIndex(pk, 0, 0);
        Assert.True(session.TryLoad(SwitchSaves.File(ultraSun), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(0, Assert.Single(session.Target!.Transfers).ReturnedItem);
    }

    [Fact]
    public void WhatTheFirstGenerationCannotHold_IsRefused()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1)));
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Hoothoot}).", Refusal(Pokemon(Hoothoot)));
        var holder = Pokemon();
        holder.HeldItem = Leftovers; // stockage interne : pas de sac où rendre l'objet
        Assert.Equal("Objet tenu absent de ce jeu : Restes.", Refusal(holder));
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), LetsGoPokemon() })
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
    [InlineData("rouge.sav", "argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")]
    [InlineData("rouge.sav", "perle.sav")]
    [InlineData("rouge.sav", "argent.sav")]
    [InlineData("y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav", "rouge.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen7PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));

        var (back, transfer) = await Travel(db, original, ["ultra-soleil.sav", .. path, "ultra-soleil.sav"]);

        var pk = Assert.IsType<PK7>(back);
        Assert.Equal(7, transfer.Kept?.Generation);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, KeenEye, (byte)Ball.Beast, 10, GameVersion.US, "Ghalhyus", "Abcdefghijkl", true),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version, pk.OriginalTrainerName, pk.Nickname, pk.RibbonChampionAlola));
        Assert.Equal(Ivs(original), Ivs(pk)); // pas ceux des DV
        Assert.Equal((original.HyperTrainFlags, original.EV_ATK), (pk.HyperTrainFlags, pk.EV_ATK));
        Assert.DoesNotContain(7, await Generations(db));
        Assert.Equal(0, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Theory]
    [InlineData("rouge-feu.sav", GameVersion.FR)]
    [InlineData("perle.sav", GameVersion.P)]
    [InlineData("noire-2.sav", GameVersion.B2)]
    [InlineData("y.sav", GameVersion.Y)]
    public async Task StoppingOnTheWayUp_ItArrivesThereForTheFirstTime(string stop, GameVersion version)
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        var (inRed, _) = await Travel(db, original, "ultra-soleil.sav", "rouge.sav");
        Assert.Equal([4, 5, 6, 7], await Generations(db)); // comme s'il s'était arrêté à chaque étape
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Ultra-Soleil", await origins.GameNameAsync(PokemonFingerprint.Of(inRed)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inRed)));

        var (arrived, transfer) = await Travel(db, inRed, "rouge.sav", stop);

        Assert.Equal((7, Nature.Modest, 31, version), (transfer.Home, arrived.Nature, arrived.IV_ATK, arrived.Version));
    }

    [Theory]
    [InlineData("rouge.sav", "lets-go.sav")]
    [InlineData("rouge.sav", "argent.sav", "lets-go.sav")]
    [InlineData("rouge.sav", "ultra-soleil.sav", "rouge.sav", "lets-go.sav")]
    public async Task FromLetsGo_WithoutEvs_ComesBackWithItsCandies(params string[] path)
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));

        var (back, _) = await Travel(db, original, ["lets-go.sav", .. path]);

        var home = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, true, GameVersion.GP, original.PID), (home.AV_ATK, home.AV_HP, home.HT_DEF, home.Version, home.PID));
        Assert.Equal([20, 4, 9, 25, 3, 17], Ivs(home));
        Assert.DoesNotContain(TransferMemories.LetsGo, await Generations(db));
    }

    [Theory]
    [InlineData("ultra-soleil.sav")]
    [InlineData("lets-go.sav")]
    public async Task PokemonBornInGen1_ThroughGen7_ComesBackAsItWas(string gen7)
    {
        using var db = await Stored();
        var original = (PK1)Red().BoxData.First(p => p.Species != 0);
        var (back, _) = await Travel(db, original, "rouge.sav", gen7, "rouge.sav");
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
        using var db = await Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "rouge.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "rouge.sav"));

        Assert.Equal([4, 5, 6, 7], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        await Travel(db, original, "ultra-soleil.sav", "rouge.sav");

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Rouge — ", copy.StoredSaveLabel);
    }

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_SaysWhatChanges_ThenWhatComesBack()
    {
        var original = Pokemon(Gengar);
        original.HeldItem = NormaliumZ;
        var letsGo = LetsGoPokemon();
        using var db = await Stored(("ultra-soleil.sav", original), ("lets-go.sav", letsGo));

        var text = await Dialog(db, "ultra-soleil.sav", "rouge.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Part sans son cristal Z (Normazélite) : ce n'est qu'une copie, l'original reste dans ton sac.", text);
        Assert.DoesNotContain("Objet rendu", text);
        Assert.Contains("Son entraînement ultime (Attaque, Vitesse) comptera comme de vrais IV à 31 en 1G.", text);
        Assert.Contains("rendus s'il revient en 7G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, IV, EV, Ball, rubans et lieu de capture.", text);

        text = await Dialog(db, "lets-go.sav", "rouge.sav", letsGo);
        Assert.Contains("n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Game Boy.", text);
        Assert.Contains("Arrivera avec 0 EV : la 1G ne connaît pas ses bonbons.", text);

        var (inRed, _) = await Travel(db, original, "ultra-soleil.sav", "rouge.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 7G : nature Modeste, talent Corps Maudit.", await Dialog(db, "rouge.sav", "ultra-soleil.sav", inRed));
        Assert.Contains("Retrouve ce qu'il avait en 7G : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }
}
