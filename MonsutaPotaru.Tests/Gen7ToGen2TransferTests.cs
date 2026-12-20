using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 7e génération (Let's Go compris) vers la 2e (Or, Argent, Cristal), qu'aucun vrai jeu ne fait (2026-12-20) : la
/// 7G → 6G, puis les règles de la 6G jusqu'à la 2G ; souvenirs écrits comme s'il s'était arrêté à chaque étape, rendus par tous les
/// chemins. Vraies sauvegardes de l'utilisateur : <c>ultra-soleil.sav</c> en départ, <c>argent.sav</c> en arrivée ; Let's Go
/// fabriquée.
/// </summary>
public sealed class Gen7ToGen2TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Meowth = 52, Gengar = 94, Unown = 201, Wurmple = 265;
    private const ushort Tackle = 33;
    private const int KeenEye = 51, Leftovers = 234, LifeOrb = 270, NormaliumZ = 776;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static PK7 Pokemon(ushort species = Pidgey, byte form = 0) => Gen7ToGen6TransferTests.Pokemon(species, form: form);

    private static PB7 LetsGoPokemon() => Gen7ToGen6TransferTests.LetsGoPokemon();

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

    private static int[] Ivs(PKM pk) => [pk.IV_HP, pk.IV_ATK, pk.IV_DEF, pk.IV_SPA, pk.IV_SPD, pk.IV_SPE];

    /// <summary>Les sauvegardes de <see cref="Gen7ToGen6TransferTests.Stored"/>, et Rouge Feu, Argent et Rouge.</summary>
    private static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = await Gen7ToGen6TransferTests.Stored(added);
        foreach (var file in new[] { "rouge-feu.sav", "argent.sav", "rouge.sav" })
        {
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Travel(TestDatabase db, PKM pk, params string[] path) => Gen7ToGen6TransferTests.Travel(db, pk, path);

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen7AndLetsGo_LeadToSecondGenerationGames_NeverTheKoreanOnes()
    {
        foreach (var source in new[] { SwitchSaves.UltraSun(), SwitchSaves.Sun(), SwitchSaves.LetsGo() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.GD, GameVersion.SI, GameVersion.C }, GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
            Assert.False(GenerationTransfer.CanTransfer(source, SwitchSaves.Old("rouge.sav"))); // la 1G : à son tour
        }
    }

    [Fact]
    public void RealUltraSun_EverySecondGenerationPokemon_ArrivesAsItWas()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.UltraSun()), "ultra-soleil.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK7 { IsEgg: false } pk || session.IsLocked(box, slot))
                continue;
            if (pk.Species > 251 || (pk.Form != 0 && pk.Species != Unown))
            {
                Assert.Equal(pk.Species > 251 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = pk.Clone();
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK2>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16, pk.IsShiny, pk.Gender, pk.CurrentFriendship),
                (arrived.Species, arrived.EXP, arrived.TID16, arrived.IsShiny, arrived.Gender, arrived.CurrentFriendship));
            var known = pk.Moves.Where(m => m is > 0 and <= 251).ToList();
            if (known.Count > 0) // sinon, ses dernières attaques apprises par niveau en 2G
                Assert.Equal(known, arrived.Moves.Where(m => m != 0));
            Assert.NotEqual(0, arrived.Move1);
            moved++;
        }
        Assert.True(moved > 10 && refused > 15, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void TheFiveSteps_ApplyTheirRules()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        var arrived = Arrive(pk);
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321), (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16));
        // Attaque et Vitesse : 15, l'entraînement ultime valant de vrais IV à 31 ; les autres, la moitié des IV.
        Assert.Equal([15, 4, 15, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]);
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2, Leftovers), (arrived.EV_ATK, arrived.Move1_PPUps, SaveBag.HeldItem(arrived)));

        var letsGo = Arrive(LetsGoPokemon());
        Assert.Equal((0, 15), (letsGo.EVTotal, letsGo.IV_DEF)); // ses bonbons restent dans son souvenir
    }

    [Fact]
    public void WhatTheSecondGenerationCannotHold_IsRefused()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1)));
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Unown, form: 26)));
        Assert.Equal((byte)7, Arrive(Pokemon(Unown, form: 7)).Form);
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Wurmple}).", Refusal(Pokemon(Wurmple)));
        var holder = Pokemon();
        holder.HeldItem = LifeOrb; // au stockage interne, pas de sac où la rendre
        Assert.Equal("Objet tenu absent de ce jeu : Orbe Vie.", Refusal(holder));
        holder.HeldItem = NormaliumZ; // une copie, qui disparaît
        Assert.Equal(0, Arrive(holder).HeldItem);
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), LetsGoPokemon() })
        {
            pk.Language = (int)LanguageID.ChineseS;
            Assert.Equal(SaveSession.ChineseRefusal, Refusal(pk));
            pk.Language = (int)LanguageID.Korean;
            Assert.Equal("Un Pokémon coréen de la 4G à la 7G ne peut pas aller dans un jeu Game Boy.", Refusal(pk));
            pk.Language = (int)LanguageID.Japanese;
            Assert.Equal(SaveSession.Gen3RegionRefusal, Refusal(pk));
        }
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("argent.sav")]
    [InlineData("argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")]
    [InlineData("argent.sav", "perle.sav")]
    [InlineData("argent.sav", "rouge.sav")]
    [InlineData("argent.sav", "rouge.sav", "argent.sav", "y.sav")]
    [InlineData("y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav")]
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
        var (inSilver, _) = await Travel(db, original, "ultra-soleil.sav", "argent.sav");
        Assert.Equal([4, 5, 6, 7], await Generations(db)); // comme s'il s'était arrêté en 6G, en 5G, en 4G et en 3G
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Ultra-Soleil", await origins.GameNameAsync(PokemonFingerprint.Of(inSilver)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync(PokemonFingerprint.Of(inSilver)));

        var (arrived, transfer) = await Travel(db, inSilver, "argent.sav", stop);

        Assert.Equal((7, Nature.Modest, 31, version), (transfer.Home, arrived.Nature, arrived.IV_ATK, arrived.Version));
    }

    [Theory]
    [InlineData("argent.sav", "lets-go.sav")]
    [InlineData("argent.sav", "rouge-feu.sav", "lets-go.sav")]
    [InlineData("argent.sav", "rouge.sav", "lets-go.sav")]
    [InlineData("argent.sav", "ultra-soleil.sav", "argent.sav", "lets-go.sav")]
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
    public async Task PokemonBornInGen2_ThroughGen7_ComesBackAsItWas(string gen7)
    {
        using var db = await Stored();
        var original = (PK2)Silver().BoxData.First(p => p.Species is > 0 and <= 151 && p.HeldItem == 0);
        var (back, _) = await Travel(db, original, "argent.sav", gen7, "argent.sav");
        var pk = Assert.IsType<PK2>(back);
        Assert.Equal((original.Species, original.DV16, original.EXP, original.TID16, original.OriginalTrainerName, original.Nickname),
            (pk.Species, pk.DV16, pk.EXP, pk.TID16, pk.OriginalTrainerName, pk.Nickname));
    }

    [Fact]
    public async Task PokemonBornInGen3_ThroughUltraSun_GetsItsCaptureBackInGen3()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0);
        using var db = await Stored();
        var (back, _) = await Travel(db, original, "rouge-feu.sav", "ultra-soleil.sav", "argent.sav", "rouge-feu.sav");
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version), (back.PID, back.MetLocation, back.MetLevel, back.Version));
    }

    // ---------- Même règle ailleurs, doublons ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "argent.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "argent.sav"));

        Assert.Equal([4, 5, 6, 7], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task FormerPid_IsFoundAgain_SoAnOldCopyIsRecognized()
    {
        var original = Pokemon();
        using var db = await Stored(("ultra-soleil.sav", original));
        await Travel(db, original, "ultra-soleil.sav", "argent.sav");

        await using var context = db.NewContext();
        var copy = Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)]));
        Assert.StartsWith("Argent — ", copy.StoredSaveLabel);
    }

    // ---------- Page ----------

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_FromUltraSun_SaysWhatChanges_AndWhatIsKept()
    {
        var original = Pokemon(Gengar);
        original.HeldItem = NormaliumZ;
        original.HyperTrainFlags = 0;
        (original.HT_HP, original.HT_ATK, original.HT_SPD) = (true, true, true);
        original.RefreshChecksum();
        using var db = await Stored(("ultra-soleil.sav", original));
        var text = await Dialog(db, "ultra-soleil.sav", "argent.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Part sans son cristal Z (Normazélite)", text);
        Assert.Contains("S'appellera « Abcdefghij » en 2G : un surnom y a 10 lettres au plus.", text);
        // Les PV et la Défense Spéciale n'ont pas de DV à eux en 2G.
        Assert.Contains("Son entraînement ultime (Attaque) comptera comme de vrais IV à 31 en 2G.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 7G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inSilver, _) = await Travel(db, original, "ultra-soleil.sav", "argent.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 7G : nature Modeste, talent Corps Maudit.", await Dialog(db, "argent.sav", "ultra-soleil.sav", inSilver));
        Assert.Contains("Aura en 6G la nature Modeste, talent Lévitation ; le site garde le reste jusqu'à son retour en 7G.", await Dialog(db, "argent.sav", "y.sav", inSilver));
    }

    [Fact]
    public async Task Confirmation_FromLetsGo_NamesTheGame_AndItsCandies()
    {
        var original = LetsGoPokemon();
        using var db = await Stored(("lets-go.sav", original));
        var text = await Dialog(db, "lets-go.sav", "argent.sav", original);
        Assert.Contains("Let's Go, Pikachu n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Game Boy.", text);
        Assert.Contains("Son entraînement ultime (Défense) comptera comme de vrais IV à 31 en 2G.", text);
        Assert.Contains("Arrivera avec 0 EV : la 2G ne connaît pas ses bonbons.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient dans Let's Go : nature Modeste, ", text);
        Assert.Contains("entraînement ultime, bonbons, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inRed, _) = await Travel(db, original, "lets-go.sav", "argent.sav", "rouge.sav");
        Assert.Contains("Retrouve ce qu'il avait dans Let's Go : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }
}
