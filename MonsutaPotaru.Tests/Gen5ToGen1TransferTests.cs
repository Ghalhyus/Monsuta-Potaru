using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 5e génération (Noire, Blanche, Noire 2, Blanche 2) vers la 1re (Rouge, Bleu, Vert, Jaune), qu'aucun vrai
/// jeu ne fait (choix de l'utilisateur, 2026-12-19) : le 5G → 2G (<see cref="Gen5ToGen2TransferTests"/>) puis le Time Capsule.
/// Vraies sauvegardes de l'utilisateur : <c>noire-2.sav</c> en départ, <c>rouge.sav</c> en arrivée, <c>argent.sav</c>,
/// <c>rouge-feu.sav</c>, <c>perle.sav</c> et <c>y.sav</c> pour la suite ; Pokémon fabriqués.
/// </summary>
public sealed class Gen5ToGen1TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Hoothoot = 163;
    private const ushort Tackle = 33;
    private const int KeenEye = 51, BigPecks = 145;
    private const int Leftovers = 234;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static PK5 Pokemon(ushort species = Pidgey) => Gen5ToGen4TransferTests.Pokemon(species);

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen5ToGen3TransferTests.Send(db, from, to, pk);

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    [Fact]
    public void Gen5_LeadsToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Black2(), SwitchSaves.Black(), new SAV5BW(), new SAV5B2W2() })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, Red()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Red()));
            Assert.True(GenerationTransfer.CanTransfer(Red(), source));
        }
    }

    [Fact]
    public void RealBlack2_EveryFirstGenerationSpecies_ArrivesInRed()
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Black2()), "noire-2.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK5 { IsEgg: false } pk)
                continue;
            if (pk.Species > 151)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                refused++;
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK1>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16, pk.OriginalTrainerName), (arrived.Species, arrived.EXP, arrived.TID16, arrived.OriginalTrainerName));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 165), arrived.Moves.Where(m => m != 0));
            Assert.Equal(pk.HeldItem, transfer.ReturnedItem); // la 1G ne tient rien
            moved++;
        }
        Assert.True(moved > 0 && refused > 0);
    }

    [Fact]
    public void WhatTheFirstGenerationCannotHold_IsRefused()
    {
        var (holder, egg, korean, japanese) = (Pokemon(), Pokemon(), Pokemon(), Pokemon());
        holder.HeldItem = Leftovers;
        egg.IsEgg = true;
        korean.Language = (int)LanguageID.Korean;
        japanese.Language = (int)LanguageID.Japanese;
        foreach (var (pk, refusal) in new[]
                 {
                     (holder, "Objet tenu absent de ce jeu : Restes."), // stockage interne : pas de sac où rendre l'objet
                     (egg, SaveSession.EggTransferRefusal), (korean, SaveSession.Gen4KoreanToGameBoyRefusal), (japanese, SaveSession.Gen3RegionRefusal),
                     (Pokemon(Hoothoot), "Ce Pokémon n'existe pas dans cette génération (espèce n°163)."),
                 })
        {
            Assert.Null(SaveSession.PrepareFor(Red(), pk, out var error));
            Assert.Equal(refusal, error);
        }
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("noire-2.sav", 5)]
    [InlineData("y.sav", 6)]
    public async Task StraightBackUp_IsTheGen5PokemonAgain(string last, int format)
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (inRed, _) = await Send(db, "noire-2.sav", "rouge.sav", original);
        Assert.Equal([Tackle], inRed.Moves.Where(m => m != 0));
        Assert.Equal([4, 5], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Noire 2", await origins.GameNameAsync(PokemonFingerprint.Of(inRed)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(inRed)));

        var (back, up) = await Send(db, "rouge.sav", last, inRed);

        Assert.Equal((5, 5), (up.Kept?.Generation, up.Home));
        Assert.Equal((format, original.PID, Nature.Modest, BigPecks, original.Ball, GameVersion.B2), (back.Format, back.PID, back.Nature, back.Ability, back.Ball, back.Version));
        Assert.Equal((original.IV_ATK, original.EV_ATK), (back.IV_ATK, back.EV_ATK)); // pas ceux des DV
        Assert.Equal(format >= 6, (await Generations(db)).Contains(5)); // rendu ; en 6G et après, il en laisse un autre (2026-12-20 : éclat de N, rubans de concours)
        Assert.Equal(0, await Gen4ToGen2TransferTests.Gen3Count(db));
        if (back is PK5) // Poké Transporter, vers la 6G, remet le bonheur à la valeur de base
            Assert.Equal((180, 1, 2), (back.OriginalTrainerFriendship, back.PokerusStrain, back.PokerusDays));
    }

    [Fact]
    public async Task StepByStep_EachGameIsNew_UntilGen5()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var (current, _) = await Send(db, "noire-2.sav", "rouge.sav", original);
        (current, _) = await Send(db, "rouge.sav", "argent.sav", current);
        Assert.Equal((180, 1), (current.CurrentFriendship, current.PokerusStrain)); // dès la 2G
        (current, _) = await Send(db, "argent.sav", "rouge-feu.sav", current);
        Assert.Equal((GameVersion.FR, Nature.Modest, KeenEye), (current.Version, current.Nature, current.Ability));
        (current, _) = await Send(db, "rouge-feu.sav", "perle.sav", current);
        Assert.Equal((GameVersion.P, Nature.Modest, KeenEye), (current.Version, current.Nature, current.Ability));
        (current, _) = await Send(db, "perle.sav", "noire-2.sav", current);
        Assert.Equal((original.PID, BigPecks, original.MetLocation, GameVersion.B2), (current.PID, current.Ability, current.MetLocation, current.Version));
    }

    // ---------- Même règle ailleurs, doublons, page ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await Gen5ToGen4TransferTests.Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "rouge.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "rouge.sav"));

        Assert.Equal([4, 5], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopy_IsRefused_EvenFromGen1()
    {
        var original = Pokemon();
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        await Send(db, "noire-2.sav", "rouge.sav", original);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.Black(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Rouge — ", refused.Message);
    }

    [Fact]
    public async Task Confirmation_SaysWhatIsKept_ThenWhatComesBack()
    {
        var original = Pokemon();
        original.HeldItem = Leftovers;
        using var db = await Gen5ToGen4TransferTests.Stored(("noire-2.sav", original));
        var text = await Gen5ToGen2TransferTests.Dialog(this, db, "noire-2.sav", "rouge.sav", original);
        Assert.Contains("les jeux Nintendo DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Objet rendu à ton sac : Restes", text);
        Assert.Contains("rendus s'il revient en 5G : nature Modeste, talent Cœur de Coq, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inRed, _) = await Send(db, "noire-2.sav", "rouge.sav", original);
        Assert.Contains("Redevient le Pokémon qu'il était en 5G : nature Modeste, talent Cœur de Coq.", await Gen5ToGen2TransferTests.Dialog(this, db, "rouge.sav", "noire-2.sav", inRed));
        Assert.Contains("Retrouve ce qu'il avait en 5G : bonheur (180), Pokérus.", await Gen5ToGen2TransferTests.Dialog(this, db, "rouge.sav", "argent.sav", inRed));
    }
}
