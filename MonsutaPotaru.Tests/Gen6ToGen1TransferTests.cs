using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 6e génération (X, Y, Rubis Oméga, Saphir Alpha) vers la 1re (Rouge, Bleu, Vert, Jaune), qu'aucun vrai jeu
/// ne fait (choix de l'utilisateur, 2026-12-20) : le 6G → 2G (<see cref="Gen6ToGen2TransferTests"/>) puis le Time Capsule, avec
/// les mêmes souvenirs. Vraies sauvegardes de l'utilisateur : <c>y.sav</c> et <c>rubis-omega.sav</c> en départ,
/// <c>rouge.sav</c> en arrivée, <c>argent.sav</c>, <c>rouge-feu.sav</c>, <c>perle.sav</c> et <c>noire-2.sav</c> pour la suite ;
/// Pokémon fabriqués (<see cref="Gen6ToGen5TransferTests.Pokemon"/>).
/// </summary>
public sealed class Gen6ToGen1TransferTests : PageTestContext
{
    private const ushort Pidgey = 16, Pikachu = 25, Hoothoot = 163;
    private const ushort Tackle = 33;
    private const int BigPecks = 145;
    private const int Leftovers = 234;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static PK6 Pokemon(ushort species = Pidgey, byte gender = 0) => Gen6ToGen5TransferTests.Pokemon(species, gender: gender);

    private static Task<(PKM Arrived, PendingTransfer Transfer)> Send(TestDatabase db, string from, string to, PKM pk) =>
        Gen5ToGen3TransferTests.Send(db, from, to, pk);

    private static Task<List<int>> Generations(TestDatabase db) => Gen4ToGen3TransferTests.Generations(db);

    // ---------- Paires et conversion ----------

    [Fact]
    public void Gen6_LeadsToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new[] { SwitchSaves.Y(), SwitchSaves.OmegaRuby() })
        foreach (var target in new[] { Red(), SwitchSaves.Old("bleu.sav") })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, target));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, target)); // aucun vrai jeu ne le fait
            Assert.True(GenerationTransfer.CanTransfer(target, source)); // le retour existe
        }
    }

    [Theory]
    [InlineData("y.sav")]
    [InlineData("rubis-omega.sav")]
    public void RealSave_EveryFirstGenerationSpecies_ArrivesInRed(string from)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(from)), from, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Red()), "rouge.sav", out error), error);
        int moved = 0, refused = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK6 { IsEgg: false } pk)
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
            Assert.Equal((pk.Species, pk.EXP, pk.TID16), (arrived.Species, arrived.EXP, arrived.TID16));
            Assert.Equal(pk.OriginalTrainerName[..Math.Min(7, pk.OriginalTrainerName.Length)], arrived.OriginalTrainerName);
            var known = pk.Moves.Where(m => m is > 0 and <= 165).ToList();
            if (known.Count > 0) // sinon, ses dernières attaques apprises par niveau en 1G
                Assert.Equal(known, arrived.Moves.Where(m => m != 0));
            Assert.InRange((int)arrived.Move1, 1, 165);
            Assert.Equal(pk.HeldItem, transfer.ReturnedItem); // la 1G ne tient rien
            moved++;
        }
        Assert.True(moved > 5 && refused > 0);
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
    [InlineData("y.sav")] // tout droit
    [InlineData("argent.sav", "rouge-feu.sav", "perle.sav", "noire-2.sav", "y.sav")] // pas à pas : chaque jeu est nouveau pour lui
    [InlineData("perle.sav", "y.sav")]
    public async Task BackUp_ByAnyPath_IsTheGen6PokemonAgain(params string[] path)
    {
        var original = Pokemon();
        using var db = await Gen6ToGen2TransferTests.Stored(("y.sav", original));
        var (current, _) = await Send(db, "y.sav", "rouge.sav", original);
        Assert.Equal([Tackle], current.Moves.Where(m => m != 0));
        Assert.Equal([4, 5, 6], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
        var origins = new PokemonOriginService(db.Factory);
        Assert.Equal("Y", await origins.GameNameAsync(PokemonFingerprint.Of(current)));
        Assert.Equal("Modeste", await origins.Gen3NatureAsync("sacha", PokemonFingerprint.Of(current)));

        var from = "rouge.sav";
        foreach (var to in path)
        {
            (current, var climbing) = await Send(db, from, to, current);
            Assert.Equal(6, climbing.Home);
            if (to != "argent.sav")
                Assert.Equal(Nature.Modest, current.Nature);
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

    // ---------- Même règle ailleurs, doublons, page ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsEveryMemory(bool gts)
    {
        using var db = await Gen6ToGen2TransferTests.Stored();
        await (gts ? Gen4ToGen3TransferTests.RetrieveFromGts(db, Pokemon(), "rouge.sav") : Gen4ToGen3TransferTests.WithdrawFromStorage(db, Pokemon(), "rouge.sav"));

        Assert.Equal([4, 5, 6], await Generations(db));
        Assert.Equal(1, await Gen4ToGen2TransferTests.Gen3Count(db));
    }

    [Fact]
    public async Task OldCopy_IsRefused_EvenFromGen1()
    {
        var original = Pokemon();
        using var db = await Gen6ToGen2TransferTests.Stored(("y.sav", original));
        await Send(db, "y.sav", "rouge.sav", original);

        var refused = await Gen5ToGen4TransferTests.StoreOldCopy(db, SwitchSaves.OmegaRuby(), original);

        Assert.Equal(StoreStatus.Duplicate, refused.Status);
        Assert.Contains("N.30 (Rouge — ", refused.Message);
    }

    [Fact]
    public async Task Confirmation_SaysWhatIsKept_ThenWhatComesBack()
    {
        var original = Pokemon(Pikachu, gender: 1);
        original.Version = GameVersion.OR;
        original.Form = 3;
        original.HeldItem = Leftovers;
        using var db = await Gen6ToGen2TransferTests.Stored(("rubis-omega.sav", original));
        var text = await Gen5ToGen2TransferTests.Dialog(this, db, "rubis-omega.sav", "rouge.sav", original);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Objet rendu à ton sac : Restes", text);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 1G : un nom y a 7 lettres au plus.", text);
        Assert.Contains("Sera un Pikachu normal, jusqu'à son retour dans Rubis Oméga / Saphir Alpha.", text);
        Assert.Contains("rendus s'il revient en 6G : nature Modeste, talent Paratonnerre, surnom entier, nom entier du dresseur, costume, IV, EV, Ball, rubans et lieu de capture.", text);

        var (inRed, _) = await Send(db, "rubis-omega.sav", "rouge.sav", original);
        text = await Gen5ToGen2TransferTests.Dialog(this, db, "rouge.sav", "rubis-omega.sav", inRed);
        Assert.Contains("Redevient le Pokémon qu'il était en 6G : nature Modeste, talent Paratonnerre.", text);
        Assert.Contains("Remet son costume de Pikachu Cosplay.", text);
        Assert.Contains("Retrouve ce qu'il avait en 6G : bonheur (70).", await Gen5ToGen2TransferTests.Dialog(this, db, "rouge.sav", "argent.sav", inRed));
    }
}
