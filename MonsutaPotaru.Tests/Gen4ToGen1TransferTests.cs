using Bunit;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen4ToGen2TransferTests;
using static MonsutaPotaru.Tests.Gen4ToGen3TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 4e génération (Diamant, Perle, Platine, HeartGold, SoulSilver) vers la 1re (Rouge, Bleu, Vert, Jaune),
/// qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19) : le 4G → 2G (<see cref="Gen4ToGen2TransferTests"/>) puis le
/// Time Capsule, objet toujours rendu au sac ; les mêmes souvenirs, rendus par tous les chemins de retour, et le bonheur et le
/// Pokérus dès une escale en 2G. Vraies sauvegardes de l'utilisateur : <c>perle.sav</c>, <c>heartgold.sav</c> et
/// <c>soulsilver.sav</c> en départ, <c>rouge.sav</c> en arrivée, <c>argent.sav</c>, <c>rouge-feu.sav</c> et <c>noir.sav</c>.
/// </summary>
public sealed class Gen4ToGen1TransferTests : PageTestContext
{
    private const ushort Tackle = 33;
    private const int Keen = 51, TangledFeet = 77, Leftovers = 234, GrassMail = 137;

    private static SaveFile Red() => SwitchSaves.Old("rouge.sav");

    private static SaveSession OpenPair(SaveFile source, string sourceFile, SaveFile target, string targetFile)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), sourceFile, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), targetFile, out error), error);
        return session;
    }

    [Fact]
    public void Gen4_LeadsToFirstGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new SaveFile[] { SwitchSaves.Old("perle.sav"), SwitchSaves.Old("soulsilver.sav"), new SAV4Pt() })
        {
            Assert.True(GenerationTransfer.CanTransfer(source, Red()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Red()));
            Assert.True(GenerationTransfer.CanTransfer(Red(), source));
        }
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    [InlineData("soulsilver.sav")]
    public void RealSave_EveryFirstGenerationSpecies_ArrivesInRed(string file)
    {
        var session = OpenPair(SwitchSaves.Old(file), file, Red(), "rouge.sav");
        var moved = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK4 { IsEgg: false } pk)
                continue;
            if (pk.Species > 151)
            {
                Assert.Equal($"Ce Pokémon n'existe pas dans cette génération (espèce n°{pk.Species}).", session.TransferProblem(box, slot));
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK1>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16, pk.OriginalTrainerName), (arrived.Species, arrived.EXP, arrived.TID16, arrived.OriginalTrainerName));
            var kept = pk.Moves.Where(m => m is > 0 and <= 165).ToList();
            Assert.Equal(kept.Count > 0 ? kept : LevelUpMoves(arrived), arrived.Moves.Where(m => m != 0));
            Assert.Equal(pk.HeldItem, transfer.ReturnedItem); // la 1G ne tient rien
            Assert.Equal(0, arrived.CatchRate);
            moved++;
        }
        Assert.True(moved > 0);
    }

    /// <summary>Les quatre dernières attaques apprises par niveau en 1G, quand aucune des siennes n'y existe.</summary>
    private static ushort[] LevelUpMoves(PK1 pk)
    {
        var moves = new ushort[4];
        GameData.GetLearnSource(GameVersion.RB).SetEncounterMoves(pk.Species, 0, pk.CurrentLevel, moves);
        return [.. moves.Where(m => m != 0)];
    }

    [Fact]
    public void RealHeartGold_SnorlaxWithOnlyRecentMoves_LearnsItsLevelUpMoves()
    {
        // Barrage (335), Roulade, Mâchouille et Giga Impact (416), coupés à un octet, donnaient Poudre Dodo (79) et
        // Conversion (160) ; ses attaques par niveau à la place : Repos, Plaquage, Armure, Damoclès
        var snorlax = SwitchSaves.Old("heartgold.sav").BoxData.Single(p => p.Species == 143 && p.HasMove(335) && p.HasMove(416));
        snorlax.HeldItem = 0;

        var arrived = SaveSession.PrepareFor(Red(), snorlax, out var error);

        Assert.True(arrived is not null, error);
        Assert.Equal([156, 34, 106, 38], arrived.Moves);
    }

    [Fact]
    public void HeldItemLetterEggKoreanAndJapanese_AreRefusedWhereTheyMustBe()
    {
        var (holder, writer, egg, korean, japanese) = (Pokemon(), Pokemon(), Pokemon(), Pokemon(), Pokemon());
        holder.HeldItem = Leftovers;
        writer.HeldItem = GrassMail;
        egg.IsEgg = true;
        korean.Language = (int)LanguageID.Korean;
        japanese.Language = (int)LanguageID.Japanese;
        foreach (var (pk, refusal) in new[]
                 {
                     (holder, "Objet tenu absent de ce jeu : Restes."), (egg, SaveSession.EggTransferRefusal),
                     (korean, SaveSession.Gen4KoreanToGameBoyRefusal), (japanese, SaveSession.Gen3RegionRefusal),
                 })
        {
            Assert.Null(SaveSession.PrepareFor(Red(), pk, out var error)); // stockage interne : pas de sac où rendre l'objet
            Assert.Equal(refusal, error);
        }
        Assert.Contains("ne peut pas revenir dans ton sac", OpenPair(PearlWith(writer), "perle.sav", Red(), "rouge.sav").TransferProblem(0, 0));
    }

    // ---------- Retours ----------

    [Theory]
    [InlineData("perle.sav", 4)]
    [InlineData("noir.sav", 5)]
    public async Task StraightBackUp_IsTheGen4PokemonAgain(string last, int format)
    {
        var original = Pokemon();
        using var db = await Stored(PearlWith(original), SwitchSaves.Old("rouge-feu.sav"));
        var (inRed, _) = await Send(db, "perle.sav", "rouge.sav", PokemonFingerprint.Of(original));
        Assert.Equal([Tackle], inRed.Moves.Where(m => m != 0));
        Assert.Equal([4], await Generations(db));
        Assert.Equal(1, await Gen3Count(db));

        var (back, _) = await Send(db, "rouge.sav", last, PokemonFingerprint.Of(inRed));

        Assert.Equal((format, GameVersion.P, original.PID, TangledFeet), (back.Format, back.Version, back.PID, back.Ability));
        Assert.Equal(format == 5 ? [2, 4] : [2], await Generations(db)); // celui de la Game Boy (2026-12-22) ; en 5G, il laisse son lieu de capture de la 4G (2026-12-19)
        Assert.Equal(0, await Gen3Count(db));
        if (back is PK4) // Poké Fret, vers la 5G, remet le bonheur à la valeur de base
            Assert.Equal((180, 1, 2), (back.OriginalTrainerFriendship, back.PokerusStrain, back.PokerusDays));
    }

    [Fact]
    public async Task StepByStep_EachGameShowsWhatItShould_ThenItIsItselfAgain()
    {
        // Rouge → Argent → Rouge Feu → Perle : bonheur et Pokérus dès la 2G, talent de son jeu d'origine en 1G et en 2G.
        var original = Pokemon();
        using var db = await Stored(PearlWith(original), SwitchSaves.Old("rouge-feu.sav"));
        var (inRed, _) = await Send(db, "perle.sav", "rouge.sav", PokemonFingerprint.Of(original));
        Assert.Equal(((byte)original.Nature, 0), await Filters(db, inRed));
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(inRed);
            Assert.Equal("Perle", (await context.PokemonOrigins.SingleAsync(o => o.Fingerprint == fingerprint)).GameName);
        }

        var (inSilver, _) = await Send(db, "rouge.sav", "argent.sav", PokemonFingerprint.Of(inRed));
        Assert.Equal((180, 1, 2), (inSilver.CurrentFriendship, inSilver.PokerusStrain, inSilver.PokerusDays));
        Assert.Equal(((byte)original.Nature, 0), await Filters(db, inSilver));

        var (inFireRed, _) = await Send(db, "argent.sav", "rouge-feu.sav", PokemonFingerprint.Of(inSilver));
        Assert.Equal((original.PID, GameVersion.FR), (inFireRed.PID, inFireRed.Version));
        Assert.Equal(((byte)original.Nature, Keen), await Filters(db, inFireRed));

        var (back, _) = await Send(db, "rouge-feu.sav", "perle.sav", PokemonFingerprint.Of(inFireRed));
        Assert.Equal((TangledFeet, original.MetLocation, original.Ball), (back.Ability, back.MetLocation, back.Ball));
        Assert.Equal([2], await Generations(db)); // celui qu'il était sur Game Boy (2026-12-22)
    }

    /// <summary>Nature et talent de ce Pokémon dans les filtres de « Ma collection ».</summary>
    private static async Task<(byte, int)> Filters(TestDatabase db, PKM pk)
    {
        await using var context = db.NewContext();
        var fingerprint = PokemonFingerprint.Of(pk);
        var row = await context.BankPokemon.SingleAsync(p => p.Fingerprint == fingerprint);
        return (row.Nature!.Value, row.Ability);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsBothMemories(bool gts)
    {
        using var db = await Stored(SwitchSaves.Old("perle.sav"), SwitchSaves.Old("rouge-feu.sav"));
        await (gts ? RetrieveFromGts(db, Pokemon(), "rouge.sav") : WithdrawFromStorage(db, Pokemon(), "rouge.sav"));
        Assert.Equal([4], await Generations(db));
        Assert.Equal(1, await Gen3Count(db));
    }

    // ---------- Page ----------

    private string Text(SaveSession session)
    {
        var dialog = Render<TransferConfirmation>(p => p.Add(c => c.Target, session.Target!).Add(c => c.Source, session.Save!).Add(c => c.SourceGameName, session.GameName));
        return string.Join(' ', dialog.Find(".card").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void Confirmation_SaysWhatIsKept_ThenWhatComesBackInGen2()
    {
        var original = Pokemon();
        original.HeldItem = Leftovers;
        var down = OpenPair(PearlWith(original), "perle.sav", Red(), "rouge.sav");
        Assert.True(down.TryTransfer(0, 0, -1, -1, out var error), error);
        var text = Text(down);
        Assert.Contains("les jeux Nintendo DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.Contains("Objet rendu à ton sac : Restes", text);
        Assert.Contains("rendus s'il revient en 4G : nature ", text);
        Assert.DoesNotContain("Sans retour", text);

        var transfer = Assert.Single(down.Target!.Transfers);
        var inRed = down.Target.GetSlot(transfer.Box, transfer.Slot)!;
        var gen3 = Gen3Memories.Of(Gen4Transfer.Stage(original, null), inRed);
        var red = Red();
        red.SetBoxSlotAtIndex(inRed, 0, 0);
        var up = OpenPair(red, "rouge.sav", SwitchSaves.Old("argent.sav"), "argent.sav");
        up.MemoriesOfGen3 = new Dictionary<string, Data.Gen3Memory> { [gen3.Fingerprint] = gen3 };
        Assert.True(up.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Contains("Retrouve ce qu'il avait en 4G : bonheur (180), Pokérus.", Text(up)); // jamais passé par la 3G
    }
}
