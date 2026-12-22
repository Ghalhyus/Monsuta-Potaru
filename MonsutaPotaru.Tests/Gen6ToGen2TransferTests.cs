using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X, Y, Rubis Oméga, Saphir Alpha) vers la 2e (Or, Argent, Cristal), qu'aucun vrai jeu ne
/// fait (choix de l'utilisateur, 2026-12-20) : 6G → 5G, 5G → 4G, 4G → 3G puis 3G → 2G enchaînés, quatre souvenirs écrits comme
/// s'il s'était arrêté à chaque étape. Vraies sauvegardes de l'utilisateur : <c>y.sav</c> et <c>rubis-omega.sav</c> en départ,
/// <c>argent.sav</c> en arrivée, <c>rouge.sav</c>, <c>rouge-feu.sav</c>, <c>perle.sav</c> et <c>noire-2.sav</c> pour la suite ;
/// Pokémon fabriqués (<see cref="Gen6ToGen5TransferTests.Pokemon"/>).
/// </summary>
public sealed class Gen6ToGen2TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Pikachu = 25, Unown = 201, Wurmple = 265;
    private const ushort Tackle = 33, Headbutt = 29;
    private const int BigPecks = 145;
    private const int Leftovers = 234, LifeOrb = 270;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static PK6 Pokemon(ushort species = Pidgey, uint pid = 0x123456F9, int slot = 2, byte gender = 0) =>
        Gen6ToGen5TransferTests.Pokemon(species, pid, slot, gender);

    private static PK2 Arrive(PKM pk)
    {
        var arrived = SaveSession.PrepareFor(Silver(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK2>(arrived);
    }

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen6_LeadsToSecondGenerationGames_NeverTheKoreanOnes()
    {
        foreach (var source in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
        }
    }

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    public void RealSave_EverySecondGenerationSpecies_ArrivesAsItWas(string from)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(from)), from, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK6 { IsEgg: false } pk)
                continue;
            if (pk.Species > 251)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK2>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            Assert.Equal(pk.OriginalTrainerName[..Math.Min(7, pk.OriginalTrainerName.Length)], arrived.OriginalTrainerName);
            Assert.Equal((pk.IsShiny, pk.Gender, pk.CurrentFriendship), (arrived.IsShiny, arrived.Gender, arrived.CurrentFriendship));
            var known = pk.Moves.Where(m => m is > 0 and <= 251).ToList();
            if (known.Count > 0) // sinon, ses dernières attaques apprises par niveau en 2G
                Assert.Equal(known, arrived.Moves.Where(m => m != 0));
            Assert.NotEqual(0, arrived.Move1);
            moved++;
        }
        Assert.True(moved > 10 && refused > 0);
    }

    [Fact]
    public void Unown_KeepsItsLetter()
    {
        for (byte letter = 0; letter < 26; letter++)
        {
            var pk = Pokemon(Unown, slot: 0);
            pk.Form = letter;
            Assert.Equal(letter, Arrive(pk).Form);
        }
    }

    [Fact]
    public void EveryHeldItemOfOmegaRuby_IsTheSameInSilver_OrIsReturned()
    {
        List<int> kept = [];
        foreach (var item in SwitchSaves.OmegaRuby().HeldItems)
        {
            var pk = Pokemon();
            pk.HeldItem = item;
            if (item == 0 || !GenerationTransfer.KeepsHeldItemOf(pk, Silver()))
                continue;
            var arrived = Arrive(pk);
            Assert.Equal(item, SaveBag.HeldItem(arrived)); // son numéro national, relu depuis la 2G
            kept.Add(item);
        }
        Assert.Contains(Leftovers, kept);
        Assert.DoesNotContain(LifeOrb, kept);
        Assert.True(kept.Count > 50);
    }

    [Fact]
    public void WhatTheSecondGenerationCannotHold_IsRefused()
    {
        var (egg, exclamation, korean, japanese, holder) = (Pokemon(), Pokemon(Unown, slot: 0), Pokemon(), Pokemon(), Pokemon());
        egg.IsEgg = true;
        exclamation.Form = 26;
        korean.Language = (int)LanguageID.Korean;
        japanese.Language = (int)LanguageID.Japanese;
        holder.HeldItem = LifeOrb;
        foreach (var (pk, refusal) in new[]
                 {
                     (egg, SaveSession.EggTransferRefusal), (exclamation, "Cette forme n'existe pas dans ce jeu."),
                     (korean, SaveSession.Gen4KoreanToGameBoyRefusal), (japanese, SaveSession.Gen3RegionRefusal),
                     (holder, "Objet tenu absent de ce jeu : Orbe Vie."), // depuis le stockage interne : pas de sac
                     (Pokemon(Wurmple), "Ce Pokémon n'existe pas dans cette génération (espèce n°265)."),
                 })
        {
            Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error));
            Assert.Equal(refusal, error);
        }
    }

    // ---------- Retours ----------

    internal static async Task<TestDatabase> Stored(params (string File, PKM Pokemon)[] added)
    {
        var db = new TestDatabase("sacha");
        foreach (var file in new[] { "rubis-omega.sav", "y.sav", "noire-2.sav", "perle.sav", "rouge-feu.sav", "argent.sav", "rouge.sav" })
        {
            var save = SwitchSaves.Old(file);
            foreach (var (_, pokemon) in added.Where(a => a.File == file))
                save.SetBoxSlotAtIndex(pokemon, 0, 0);
            var result = await db.StoredSaves().AddAsync("sacha", file, SwitchSaves.File(save));
            Assert.True(result.Ok, result.Message);
        }
        return db;
    }

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen5ToGen3TransferTests.Send(db, from, to, pk);

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    [Theory]
    [InlineData("y.sav")] // tout droit
    [InlineData("rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")] // pas à pas : chaque jeu est nouveau pour lui
    [InlineData("rouge.sav", "argent.sav", "noire-2.sav", "y.sav")] // par la 1G
    [InlineData("rouge.sav", "y.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen6PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        var (current, _) = await Send(db, "y.sav", "argent.sav", original);
        Assert.Equal([4, 5, 6], await Generations(db)); // comme s'il s'était arrêté en 5G, en 4G et en 3G
        var friendship = current.CurrentFriendship; // celui du dresseur actuel : celui de Y
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Y", await origins.GameNameAsync(PokemonFingerprint.Of(current)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(current)));

        var from = "argent.sav";
        foreach (var to in path)
        {
            (current, var climbing) = await Send(db, from, to, current);
            if (to != "rouge.sav")
                Assert.Equal(6, climbing.Home);
            if (to == "argent.sav")
                Assert.Equal(friendship, current.CurrentFriendship); // rendu dès l'escale en 2G
            from = to;
        }

        var pk = Assert.IsType<PK6>(current);
        Assert.Equal((original.PID, original.EncryptionConstant, Nature.Modest, BigPecks, original.Ball, original.MetLocation, GameVersion.Y),
            (pk.PID, pk.EncryptionConstant, pk.Nature, pk.Ability, pk.Ball, pk.MetLocation, pk.Version));
        Assert.Equal((original.Nickname, "Ghalhyus", true), (pk.Nickname, pk.OriginalTrainerName, pk.RibbonChampionKalos));
        Assert.Equal((original.IV_ATK, original.EV_ATK), (pk.IV_ATK, pk.EV_ATK)); // pas ceux des DV
        Assert.DoesNotContain(6, await Generations(db));
        Assert.Equal(0, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task WhatItGainedInGen2_IsKept()
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        var (arrived, _) = await Send(db, "y.sav", "argent.sav", original);
        var inSilver = Assert.IsType<PK2>(arrived);
        await using var context = db.NewContext();
        var gen3 = await Gen3Memories.OfAsync(context, "sacha", inSilver);
        var past = new PokemonPast(Gen3: gen3, Kept: await TransferMemories.OfAsync(context, "sacha", inSilver, gen3, SwitchSaves.Y()));
        inSilver.EXP += 5_000;
        inSilver.Species = 17;
        inSilver.Nickname = "ZZZ";
        inSilver.SetMoves([Tackle, Headbutt]); // Coup d'Boule, que Roucoups n'apprend pas en 6G

        var back = Assert.IsType<PK6>(SaveSession.PrepareFor(SwitchSaves.Y(), inSilver, past, out var error));

        Assert.Empty(error);
        Assert.Equal((17, "ZZZ", inSilver.EXP, BigPecks, original.PID), (back.Species, back.Nickname, back.EXP, back.Ability, back.PID));
        Assert.Equal([Tackle, Headbutt], back.Moves.Where(m => m != 0));
    }

    [Fact]
    public async Task PokemonBornInGen3_DownFromGen6_GetsItsCaptureBackInGen3()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0);
        using var db = await Stored();
        var (current, _) = await Send(db, "rouge-feu.sav", "y.sav", original);

        (current, _) = await Send(db, "y.sav", "argent.sav", current);
        var (back, _) = await Send(db, "argent.sav", "rouge-feu.sav", current);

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

        Assert.Equal([4, 5, 6], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopy_IsRefused_EvenFromGen2()
    {
        var original = Pokemon();
        using var db = await Stored(("y.sav", original));
        await Send(db, "y.sav", "argent.sav", original);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.OmegaRuby(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Argent — ", refused.Message);
    }

    // ---------- Page ----------

    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Gen5ToGen2TransferTests.Dialog(this, db, from, to, pk);

    [Fact]
    public async Task Confirmation_SaysWhatIsKept_AndWhereItComesFrom()
    {
        var original = Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        using var db = await Stored(("rubis-omega.sav", original));
        var text = await Dialog(db, "rubis-omega.sav", "argent.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Attaques oubliées : Camaraderie", text);
        Assert.Contains("S'appellera « Abcdefghij » en 2G : un surnom y a 10 lettres au plus.", text);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 2G : un nom y a 7 lettres au plus.", text);
        Assert.Contains("Sera un Pikachu normal, jusqu'à son retour dans Rubis Oméga / Saphir Alpha.", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 6G : nature Modeste, talent Paratonnerre, surnom entier, nom entier du dresseur, costume, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inSilver, _) = await Send(db, "rubis-omega.sav", "argent.sav", original);
        text = await Dialog(db, "argent.sav", "rubis-omega.sav", inSilver);
        Assert.Contains("Redevient le Pokémon qu'il était en 6G : nature Modeste, talent Paratonnerre.", text);
        Assert.Contains("Remet son costume de Pikachu Cosplay.", text);
        Assert.Contains("Aura en 5G la nature Modeste, talent Paratonnerre ; le site garde le reste jusqu'à son retour en 6G.", await Dialog(db, "argent.sav", "noire-2.sav", inSilver));
        Assert.Contains("Aura en 4G la nature Modeste, talent Statik ; le site garde le reste jusqu'à son retour en 6G.", await Dialog(db, "argent.sav", "perle.sav", inSilver));
        Assert.Contains("Aura en 3G la nature Modeste, talent Statik ; le site garde le reste jusqu'à son retour en 6G.", await Dialog(db, "argent.sav", "rouge-feu.sav", inSilver));

        var (inRed, _) = await Send(db, "argent.sav", "rouge.sav", inSilver);
        Assert.Contains("Retrouve ce qu'il avait en 6G : bonheur (70).", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }
}
