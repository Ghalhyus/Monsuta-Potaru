using Bunit;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire, Blanche, Noire 2, Blanche 2) vers la 2e (Or, Argent, Cristal), qu'aucun vrai jeu ne
/// fait (choix de l'utilisateur, 2026-12-19) : 5G → 4G, 4G → 3G puis 3G → 2G enchaînés, trois souvenirs écrits comme s'il
/// s'était arrêté à chaque étape. Vraies sauvegardes de l'utilisateur : <c>noire-2.sav</c> en départ, <c>argent.sav</c> en
/// arrivée, <c>rouge.sav</c>, <c>rouge-feu.sav</c>, <c>perle.sav</c> et <c>y.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen5ToGen2TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Unown = 201, Wurmple = 265;
    private const ushort Tackle = 33, Headbutt = 29;
    private const int KeenEye = 51, BigPecks = 145;
    private const int Leftovers = 234, LifeOrb = 270;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static PK5 Pokemon(ushort species = Pidgey, uint pid = 0x12345679) => Gen5ToGen4TransferTests.Pokemon(species, pid, Nature.Modest);

    private static PK2 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Silver(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK2>(arrived);
    }

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen5ToGen3TransferTests.Send(db, from, to, pk);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen5_LeadsToSecondGenerationGames_NeverTheKoreanOnes()
    {
        foreach (var source in new[] { SwitchSaves.Black2(), SwitchSaves.Black(), new SAV5BW(), new SAV5B2W2() })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver())); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source)); // le retour existe
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
        }
    }

    [Fact]
    public void RealBlack2_EverySecondGenerationSpecies_ArrivesAsItWas()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Black2()), "noire-2.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK5 { IsEgg: false } pk)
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
            Assert.Equal((pk.Species, pk.EXP, pk.TID16, pk.OriginalTrainerName), (arrived.Species, arrived.EXP, arrived.TID16, arrived.OriginalTrainerName));
            Assert.Equal((pk.IsShiny, pk.Gender, pk.OriginalTrainerFriendship), (arrived.IsShiny, arrived.Gender, arrived.CurrentFriendship));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 251), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(moved > 0 && refused > 0);
    }

    [Fact]
    public void Unown_KeepsItsLetter()
    {
        for (byte letter = 0; letter < 26; letter++)
        {
            var pk = Pokemon(Unown);
            pk.Form = letter;
            Assert.Equal(letter, Arrive(pk).Form);
        }
    }

    [Fact]
    public void EveryHeldItemOfBlack2_IsTheSameInSilver_OrIsReturned()
    {
        List<int> kept = [];
        foreach (var item in SwitchSaves.Black2().HeldItems)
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
        var (egg, exclamation, korean, japanese, holder) = (Pokemon(), Pokemon(Unown), Pokemon(), Pokemon(), Pokemon());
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

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    [Theory]
    [InlineData("noire-2.sav", 5)]
    [InlineData("y.sav", 6)]
    public async Task StraightBackUp_IsTheGen5PokemonAgain(string last, int format)
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (inSilver, _) = await Send(db, "noire-2.sav", "argent.sav", original);
        Assert.Equal([4, 5], await Generations(db)); // comme s'il s'était arrêté en 4G et en 3G
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Noire 2", await origins.GameNameAsync(PokemonFingerprint.Of(inSilver)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inSilver)));

        var (back, up) = await Send(db, "argent.sav", last, inSilver);

        Assert.Equal((5, 5), (up.Kept?.Generation, up.Home));
        Assert.Equal((format, original.PID, Nature.Modest, BigPecks, original.Ball, GameVersion.B2), (back.Format, back.PID, back.Nature, back.Ability, back.Ball, back.Version));
        Assert.Equal((original.IV_ATK, original.EV_ATK), (back.IV_ATK, back.EV_ATK)); // pas ceux des DV
        Assert.Equal(format >= 6, (await Generations(db)).Contains(5)); // rendu ; en 6G et après, il en laisse un autre (2026-12-20 : éclat de N, rubans de concours)
        Assert.Equal(0, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task StepByStep_EachGameIsNew_UntilGen5()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (inSilver, _) = await Send(db, "noire-2.sav", "argent.sav", original);
        // Par la 1G : à son retour en 2G, le bonheur et le Pokérus qu'il avait en 5G.
        var (inRed, _) = await Send(db, "argent.sav", "rouge.sav", inSilver);
        var (again, climbing) = await Send(db, "rouge.sav", "argent.sav", inRed);
        Assert.Equal((5, 180, 1), (climbing.Home, again.CurrentFriendship, again.PokerusStrain));

        var (inFireRed, _) = await Send(db, "argent.sav", "rouge-feu.sav", again);
        Assert.Equal((GameVersion.FR, 254, Nature.Modest, KeenEye), (inFireRed.Version, inFireRed.MetLocation, inFireRed.Nature, inFireRed.Ability));
        var (inPearl, _) = await Send(db, "rouge-feu.sav", "perle.sav", inFireRed);
        Assert.Equal((GameVersion.P, 2001, Nature.Modest, KeenEye), (inPearl.Version, inPearl.MetLocation, inPearl.Nature, inPearl.Ability));
        var (back, _) = await Send(db, "perle.sav", "noire-2.sav", inPearl);
        Assert.Equal((original.PID, BigPecks, original.MetLocation, GameVersion.B2), (back.PID, back.Ability, back.MetLocation, back.Version));
    }

    [Fact]
    public async Task WhatItGainedInGen2_IsKept()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (arrived, _) = await Send(db, "noire-2.sav", "argent.sav", original);
        var inSilver = Assert.IsType<PK2>(arrived);
        await using var context = db.NewContext();
        var gen3 = await Gen3Memories.OfAsync(context, "sacha", inSilver);
        var past = new PokemonPast(Gen3: gen3, Kept: await TransferMemories.OfAsync(context, "sacha", inSilver, gen3, SwitchSaves.Black2()));
        inSilver.EXP += 5_000;
        inSilver.Species = 17;
        inSilver.Nickname = "ZZZ";
        inSilver.SetMoves([Tackle, Headbutt]); // Coup d'Boule, que Roucoups n'apprend pas en 5G

        var back = Assert.IsType<PK5>(SaveSession.PrepareFor(SwitchSaves.Black2(), inSilver, past, out var error));

        Assert.Equal((17, "ZZZ", inSilver.EXP, BigPecks, original.PID), (back.Species, back.Nickname, back.EXP, back.Ability, back.PID));
        Assert.Equal([Tackle, Headbutt], back.Moves.Where(m => m != 0));
    }

    [Fact]
    public async Task PokemonBornInGen3_DownFromGen5_GetsItsCaptureBackInGen3()
    {
        var original = SwitchSaves.Old("rouge-feu.sav").BoxData.First(p => p.Species is > 0 and <= 251 && p.HeldItem == 0);
        using var db = await Gen5ToGen4TransferTests.Stored();
        await Send(db, "rouge-feu.sav", "noire-2.sav", original);

        var (inSilver, _) = await Send(db, "noire-2.sav", "argent.sav", original); // même empreinte en 3G et en 5G
        var (back, _) = await Send(db, "argent.sav", "rouge-feu.sav", inSilver);

        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version), (back.PID, back.MetLocation, back.MetLevel, back.Version));
    }

    // ---------- Même règle ailleurs, doublons ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await Gen5ToGen4TransferTests.Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "argent.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "argent.sav"));

        Assert.Equal([4, 5], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopy_IsRefused_EvenFromGen2()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        await Send(db, "noire-2.sav", "argent.sav", original);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.Black(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Argent — ", refused.Message);
    }

    // ---------- Page ----------

    [Fact]
    public async Task Confirmation_SaysWhatIsKept_AndWhereItComesFrom()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var text = await Dialog(db, "noire-2.sav", "argent.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Attaques oubliées : Aire d’Herbe", text);
        Assert.Contains("Gardés par le site, rendus s'il revient en 5G : nature Modeste, talent Cœur de Coq, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inSilver, _) = await Send(db, "noire-2.sav", "argent.sav", original);
        Assert.Contains("Redevient le Pokémon qu'il était en 5G : nature Modeste, talent Cœur de Coq.", await Dialog(db, "argent.sav", "noire-2.sav", inSilver));
        Assert.Contains("Aura en 4G la nature Modeste, talent Regard Vif ; le site garde le reste jusqu'à son retour en 5G.", await Dialog(db, "argent.sav", "perle.sav", inSilver));
        text = await Dialog(db, "argent.sav", "rouge-feu.sav", inSilver);
        Assert.Contains("Aura en 3G la nature Modeste, talent Regard Vif ; le site garde le reste jusqu'à son retour en 5G.", text);
        Assert.Contains("Transfert impossible dans le vrai jeu", text);

        var (inRed, _) = await Send(db, "argent.sav", "rouge.sav", inSilver);
        Assert.Contains("Retrouve ce qu'il avait en 5G : bonheur (180), Pokérus.", await Dialog(db, "rouge.sav", "argent.sav", inRed));
    }

    /// <summary>La confirmation de ce transfert, sans le valider.</summary>
    private Task<string> Dialog(TestDatabase db, string from, string to, PKM pk) => Dialog(this, db, from, to, pk);

    internal static async Task<string> Dialog(BunitContext page, TestDatabase db, string from, string to, PKM pk)
    {
        var session = new SaveSession();
        Assert.Null(await db.Bank().OpenAsync("sacha", db.StoredSaveId("sacha", from), session));
        Assert.Null(await db.Bank().OpenTargetAsync("sacha", db.StoredSaveId("sacha", to), session));
        var fingerprint = PokemonFingerprint.Of(pk);
        var (box, slot) = (from b in Enumerable.Range(0, session.Save!.BoxCount)
                           from s in Enumerable.Range(0, session.Save.BoxSlotCount)
                           where session.GetSlot(b, s) is { } p && PokemonFingerprint.Of(p) == fingerprint
                           select (b, s)).First();
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        var dialog = page.Render<TransferConfirmation>(p => p.Add(c => c.Target, session.Target!).Add(c => c.Source, session.Save!).Add(c => c.SourceGameName, session.GameName));
        return string.Join(' ', dialog.Find(".card").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
