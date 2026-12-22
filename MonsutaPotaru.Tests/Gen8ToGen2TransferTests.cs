using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen8ToGen7TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 8e génération (Épée / Bouclier, Diamant Étincelant / Perle Scintillante, Légendes Arceus) vers la 2e (Or,
/// Argent, Cristal), qu'aucun vrai jeu ne fait (2026-12-21) : la 8G → 7G, puis les règles de la 7G jusqu'à la 2G ; souvenirs
/// écrits comme s'il s'était arrêté à chaque étape, rendus par tous les chemins, même après la 1G. Vraies sauvegardes de
/// l'utilisateur : <c>epee.sav</c> en départ, <c>argent.sav</c> en arrivée ; les autres fabriquées.
/// </summary>
public sealed class Gen8ToGen2TransferTests : PageTestContext
{
    private const ushort Pikachu = 25, Meowth = 52, Ponyta = 77, Gengar = 94, Unown = 201, Wurmple = 265;
    private const ushort Tackle = 33;
    private const int Leftovers = 234, HeavyDutyBoots = 1120, LifeOrb = 270;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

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

    private static Task<TestDatabase> StoredWithOlder(params (string File, PKM Pokemon)[] added) => Gen8ToGen3TransferTests.StoredWithOlder(added);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen8_LeadsToSecondGenerationGames_NeverTheKoreanOnes()
    {
        foreach (var source in new[] { SwitchSaves.Sword(), SwitchSaves.BrilliantDiamond(), SwitchSaves.Arceus() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.GD, GameVersion.SI, GameVersion.C }, GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
        }
    }

    [Fact]
    public void RealSword_EverySecondGenerationPokemon_ArrivesAsItWas()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old("epee.sav")), "epee.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK8 pk)
                continue;
            if (pk.Species > 251 || pk.Form != 0)
            {
                Assert.Equal(pk.Species > 251 ? $"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species})." : "Cette forme n'existe pas dans ce jeu.",
                    session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            pk = (PK8)pk.Clone();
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
        Assert.True(moved > 20 && refused > 90 && moved + refused == 135, $"{moved} passés, {refused} refusés");
    }

    [Fact]
    public void EveryStep_AppliesItsRules()
    {
        var pk = Pokemon();
        pk.HeldItem = Leftovers;
        var arrived = Arrive(pk);
        Assert.Equal(("Abcdefghij", "Ghalhyu", 4321), (arrived.Nickname, arrived.OriginalTrainerName, arrived.TID16));
        // Attaque : 15, l'entraînement ultime valant un vrai IV à 31 ; les autres, la moitié des IV.
        Assert.Equal([15, 4, 8, 12], [arrived.IV_ATK, arrived.IV_DEF, arrived.IV_SPE, arrived.IV_SPA]);
        Assert.Equal([Tackle], arrived.Moves.Where(m => m != 0));
        Assert.Equal((100 * 100, 2, Leftovers), (arrived.EV_ATK, arrived.Move1_PPUps, SaveBag.HeldItem(arrived)));
    }

    [Fact]
    public void WhatTheSecondGenerationCannotHold_IsRefused()
    {
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Ponyta, form: 1))); // de Galar
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Pokemon(Meowth, form: 1))); // d'Alola
        Assert.Equal("Cette forme n'existe pas dans ce jeu.", Refusal(Diamond(Unown, form: 26)));
        Assert.Equal((byte)7, Arrive(Diamond(Unown, form: 7)).Form);
        Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{Wurmple}).", Refusal(Pokemon(Wurmple)));
        foreach (var item in new[] { LifeOrb, HeavyDutyBoots }) // au stockage interne, pas de sac où les rendre
        {
            var holder = Pokemon();
            holder.HeldItem = item;
            Assert.StartsWith("Objet tenu absent de ce jeu : ", Refusal(holder));
        }
        var egg = Pokemon();
        egg.IsEgg = true;
        Assert.Equal(SaveSession.EggTransferRefusal, Refusal(egg));
        foreach (var pk in new PKM[] { Pokemon(), Legends(), Diamond() })
        {
            pk.Language = (int)LanguageID.ChineseS;
            Assert.Equal(SaveSession.ChineseRefusal, Refusal(pk));
            pk.Language = (int)LanguageID.Korean;
            Assert.Equal("Un Pokémon coréen de la 4G à la 9G ne peut pas aller dans un jeu Game Boy.", Refusal(pk));
            pk.Language = (int)LanguageID.Japanese;
            Assert.Equal(SaveSession.Gen3RegionRefusal, Refusal(pk));
        }
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("argent.sav")]
    [InlineData("argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav", "ultra-soleil.sav")] // s'arrête partout
    [InlineData("argent.sav", "perle.sav")]
    [InlineData("argent.sav", "ultra-soleil.sav")]
    [InlineData("argent.sav", "rouge.sav")]
    [InlineData("argent.sav", "rouge.sav", "argent.sav", "y.sav")]
    [InlineData("ultra-soleil.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav")]
    [InlineData("argent.sav", "lets-go.sav")]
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
        var (inSilver, _) = await Travel(db, original, "epee.sav", "argent.sav");
        Assert.Equal([4, 5, 6, 7, 8], await Kept(db)); // comme s'il s'était arrêté de la 7G à la 3G
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Épée", await origins.GameNameAsync(PokemonFingerprint.Of(inSilver)));
        Assert.Equal("Timide", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inSilver)));

        var (stopped, transfer) = await Travel(db, inSilver, "argent.sav", stop);

        Assert.Equal((8, Nature.Timid, attack, version), (transfer.Home, stopped.Nature, stopped.IV_ATK, stopped.Version));
    }

    [Fact]
    public async Task FromLegendsArceus_ThroughSilver_IsABaronAgain()
    {
        var original = Legends();
        using var db = await StoredWithOlder(("legendes.sav", original));
        var (back, _) = await Travel(db, original, "legendes.sav", "argent.sav", "legendes.sav");
        var pk = Assert.IsType<PA8>(back);
        Assert.Equal((true, (byte)5, (byte)Ball.LAGreat, GameVersion.PLA), (pk.IsAlpha, pk.GV_ATK, pk.Ball, pk.Version));
    }

    [Theory]
    [InlineData("epee.sav")]
    [InlineData("epee.sav", "ultra-soleil.sav")]
    public async Task PokemonBornInGen2_ThroughGen8_ComesBackAsItWas(params string[] path)
    {
        using var db = await StoredWithOlder();
        var original = (PK2)Silver().BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0 && PersonalTable.SWSH.IsPresentInGame(p.Species, 0));
        var (back, _) = await Travel(db, original, ["argent.sav", .. path, "argent.sav"]);
        var pk = Assert.IsType<PK2>(back);
        Assert.Equal((original.Species, original.DV16, original.EXP, original.TID16, original.OriginalTrainerName, original.Nickname),
            (pk.Species, pk.DV16, pk.EXP, pk.TID16, pk.OriginalTrainerName, pk.Nickname));
    }

    [Fact]
    public async Task PokemonBornInGen3_ThroughSword_GetsItsCaptureBackInGen3()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0 && PersonalTable.SWSH.IsPresentInGame(p.Species, 0));
        using var db = await StoredWithOlder();
        var (back, _) = await Travel(db, original, "rouge-feu.sav", "epee.sav", "argent.sav", "rouge-feu.sav");
        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version), (back.PID, back.MetLocation, back.MetLevel, back.Version));
    }

    [Fact]
    public async Task PokemonOfLetsGo_ThroughGen8AndSilver_FindsItsCandiesAgain()
    {
        var original = Gen7ToGen6TransferTests.LetsGoPokemon(Pikachu);
        using var db = await StoredWithOlder(("lets-go.sav", original));
        var (back, _) = await Travel(db, original, "lets-go.sav", "epee.sav", "argent.sav", "lets-go.sav");
        var pk = Assert.IsType<PB7>(back);
        Assert.Equal((120, 40, GameVersion.GP, original.PID), ((int)pk.AV_ATK, (int)pk.AV_HP, pk.Version, pk.PID));
    }

    // ---------- Même règle ailleurs, doublons ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await StoredWithOlder();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "argent.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "argent.sav"));

        Assert.Equal([4, 5, 6, 7, 8], await Kept(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopyIsRecognized_AndRibbonsAreFollowedAgainOnceBack()
    {
        var original = Pokemon();
        using var db = await StoredWithOlder(("epee.sav", original));
        var ribbons = new RibbonService(db.Factory, NullLogger<RibbonService>.Instance);
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(original);
            Assert.True((await ribbons.AddAsync("sacha", context.BankPokemon.Single(p => p.Fingerprint == fingerprint).Id)).Ok);
        }

        var (inSilver, _) = await Travel(db, original, "epee.sav", "argent.sav");
        await using (var context = db.NewContext())
            Assert.StartsWith("Argent — ", Assert.Single(await PokemonFingerprint.FindAsync(context, "sacha", [PokemonFingerprint.Of(original)])).StoredSaveLabel);

        await Travel(db, inSilver, "argent.sav", "epee.sav");
        Assert.StartsWith("Épée — ", Assert.Single(await ribbons.ListAsync("sacha")).Location);
    }

    // ---------- Page ----------

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_FromSword_SaysWhatChanges_AndWhatIsKept()
    {
        var original = Pokemon(Gengar);
        using var db = await StoredWithOlder(("epee.sav", original));
        var text = await Dialog(db, "epee.sav", "argent.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("S'appellera « Abcdefghij » en 2G : un surnom y a 10 lettres au plus.", text);
        Assert.Contains("Son entraînement ultime (Attaque) comptera comme de vrais IV à 31 en 2G.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 8G : nature Modeste, talent Corps Maudit, surnom entier, nom entier du dresseur, entraînement ultime, menthe (nature Timide), facteur Gigamax, niveau Dynamax, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inSilver, _) = await Travel(db, original, "epee.sav", "argent.sav");
        Assert.Contains("Redevient le Pokémon qu'il était en 8G : nature Modeste, talent Corps Maudit.", await Dialog(db, "argent.sav", "epee.sav", inSilver));
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 8G.", await Dialog(db, "argent.sav", "ultra-soleil.sav", inSilver));

        var (inRed, _) = await Travel(db, inSilver, "argent.sav", "rouge.sav");
        Assert.Contains("Retrouve ce qu'il avait en 8G : bonheur (", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }

    [Fact]
    public async Task Confirmation_FromLegendsArceus_NamesItsBaronStatus_WithoutMint()
    {
        var original = Legends();
        original.StatAlignment = original.Nature;
        original.RefreshChecksum();
        using var db = await StoredWithOlder(("legendes.sav", original));
        var text = await Dialog(db, "legendes.sav", "argent.sav", original);
        Assert.Contains("statut de Baron, niveaux d'effort, IV, EV, Ball, rubans et lieu de capture.", text);
        Assert.DoesNotContain("menthe", text);
    }
}
