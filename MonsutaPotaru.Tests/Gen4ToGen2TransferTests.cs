using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;
using PKHeX.Core;
using static MonsutaPotaru.Tests.Gen4ToGen3TransferTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Transferts de la 4e génération (Diamant, Perle, Platine, HeartGold, SoulSilver) vers la 2e (Or, Argent, Cristal), qu'aucun
/// vrai jeu ne fait (choix de l'utilisateur, 2026-12-19) : la conversion 4G → 3G (<see cref="Gen4Transfer"/>) puis 3G → 2G
/// (<see cref="Gen3Transfer"/>), les deux souvenirs retenus comme s'il s'était arrêté en 3G ; en 2G, la fiche et les filtres
/// montrent le talent de son jeu d'origine. Vraies sauvegardes de l'utilisateur : <c>perle.sav</c>, <c>heartgold.sav</c> et
/// <c>soulsilver.sav</c> en départ, <c>argent.sav</c> en arrivée, <c>rouge-feu.sav</c> et <c>noir.sav</c> pour la suite.
/// </summary>
public sealed class Gen4ToGen2TransferTests : PageTestContext
{
    private const ushort Pichu = 172, Unown = 201;
    private const int Keen = 51, TangledFeet = 77;
    private const int Leftovers = 234, Tm06 = 333, LifeOrb = 270, GrassMail = 137;

    private static SaveFile Silver() => SwitchSaves.Old("argent.sav");

    private static SaveFile FireRed() => SwitchSaves.Old("rouge-feu.sav");

    private static PK2 Arrive(PKM pk, SaveFile? to = null)
    {
        var arrived = SaveSession.PrepareFor(to ?? Silver(), pk, out var error);
        Assert.True(arrived is not null, error);
        return Assert.IsType<PK2>(arrived);
    }

    // ---------- Conversion ----------

    [Fact]
    public void Gen4_LeadsToSecondGenerationGames_ArrivingIllegal_AndBack()
    {
        foreach (var source in new SaveFile[] { SwitchSaves.Old("perle.sav"), SwitchSaves.Old("heartgold.sav"), new SAV4Pt() })
        {
            Assert.Superset(new HashSet<GameVersion> { GameVersion.GD, GameVersion.SI, GameVersion.C }, GenerationTransfer.TargetVersions(source).ToHashSet());
            Assert.True(GenerationTransfer.CanTransfer(source, Silver()));
            Assert.True(GenerationTransfer.ArrivesIllegal(source, Silver()));
            Assert.True(GenerationTransfer.CanTransfer(Silver(), source));
            Assert.False(GenerationTransfer.CanTransfer(source, new SAV2(LanguageID.Korean, GameVersion.GS)));
        }
    }

    [Theory]
    [InlineData("perle.sav")]
    [InlineData("heartgold.sav")]
    [InlineData("soulsilver.sav")]
    public void RealSave_EverySecondGenerationSpecies_ArrivesInSilver(string file)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(SwitchSaves.Old(file)), file, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);
        var moved = 0;
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
        {
            if (session.GetSlot(box, slot) is not PK4 { IsEgg: false } pk)
                continue;
            if (pk.Species > 251)
            {
                Assert.NotNull(session.TransferProblem(box, slot));
                continue;
            }
            Assert.True(session.TryTransfer(box, slot, -1, -1, out error), $"{pk.Species} : {error}");
            var transfer = session.Target!.Transfers[^1];
            var arrived = Assert.IsType<PK2>(session.Target.GetSlot(transfer.Box, transfer.Slot));
            Assert.Equal((pk.Species, pk.EXP, pk.TID16, pk.OriginalTrainerName), (arrived.Species, arrived.EXP, arrived.TID16, arrived.OriginalTrainerName));
            Assert.Equal((pk.IsShiny, pk.Gender, pk.Form), (arrived.IsShiny, arrived.Gender, arrived.Form));
            Assert.Equal((pk.EV_ATK * pk.EV_ATK, pk.OriginalTrainerFriendship), (arrived.EV_ATK, arrived.CurrentFriendship));
            Assert.Equal(pk.Moves.Where(m => m is > 0 and <= 251), arrived.Moves.Where(m => m != 0));
            moved++;
        }
        Assert.True(moved > 0);
    }

    [Theory]
    [InlineData(Leftovers)]
    [InlineData(Tm06)]
    public void HeldItemOfTheSecondGeneration_StaysUnderItsOwnNumber(int item)
    {
        var pk = Pokemon();
        pk.HeldItem = item;
        Assert.Equal(ItemConverter.GetItemOld2((ushort)item), Arrive(pk).HeldItem);
    }

    [Fact]
    public void LifeOrb_GoesBackToTheBag_LetterIsGreyed()
    {
        var (holder, writer) = (Pokemon(), Pokemon(pid: 0x22345679));
        holder.HeldItem = LifeOrb;
        writer.HeldItem = GrassMail;
        var pearl = SwitchSaves.Old("perle.sav");
        pearl.SetBoxSlotAtIndex(holder, 0, 0);
        pearl.SetBoxSlotAtIndex(writer, 0, 1);
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(pearl), "perle.sav", out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(Silver()), "argent.sav", out error), error);

        Assert.True(session.TryTransfer(0, 0, -1, -1, out error), error);
        Assert.Equal(LifeOrb, Assert.Single(session.Target!.Transfers).ReturnedItem);
        Assert.Contains("ne peut pas revenir dans ton sac", session.TransferProblem(0, 1));
        Assert.Null(SaveSession.PrepareFor(Silver(), holder, out error)); // stockage interne : pas de sac
        Assert.StartsWith("Objet tenu absent de ce jeu : ", error);
    }

    [Fact]
    public void WhatTheSecondGenerationCannotHold_IsRefused()
    {
        var (egg, pichu, exclamation, korean, japanese) = (Pokemon(), Pokemon(Pichu), Pokemon(Unown), Pokemon(), Pokemon());
        egg.IsEgg = true;
        pichu.Form = 1;
        exclamation.Form = 26;
        korean.Language = (int)LanguageID.Korean;
        japanese.Language = (int)LanguageID.Japanese;
        foreach (var (pk, refusal) in new[]
                 {
                     (egg, SaveSession.EggTransferRefusal), (pichu, SaveSession.SpikyPichuRefusal), (exclamation, "Cette forme n'existe pas dans ce jeu."),
                     (korean, SaveSession.Gen4KoreanToGameBoyRefusal), (japanese, SaveSession.Gen3RegionRefusal),
                 })
        {
            Assert.Null(SaveSession.PrepareFor(Silver(), pk, out var error));
            Assert.Equal(refusal, error);
        }
        Assert.Null(SaveSession.PrepareFor(new SAV2(LanguageID.Japanese, GameVersion.C), Pokemon(), out var region));
        Assert.Equal(SaveSession.Gen3RegionRefusal, region);
    }

    // ---------- Retours ----------

    internal static SaveFile PearlWith(PKM pk)
    {
        var pearl = SwitchSaves.Old("perle.sav");
        pearl.SetBoxSlotAtIndex(pk, 0, 0);
        return pearl;
    }

    internal static async Task<int> Gen3Count(TestDatabase db)
    {
        await using var context = db.NewContext();
        return await context.Gen3Memories.CountAsync();
    }

    [Theory]
    [InlineData("perle.sav", 4)]
    [InlineData("noir.sav", 5)]
    public async Task StraightBackUp_IsTheGen4PokemonAgain(string last, int format)
    {
        var original = Pokemon(Unown, 0x12345678);
        original.Form = 5;
        using var db = await Stored(PearlWith(original), FireRed());

        var (inSilver, _) = await Send(db, "perle.sav", "argent.sav", PokemonFingerprint.Of(original));
        Assert.Equal(5, inSilver.Form);
        Assert.Equal([4], await Generations(db));
        Assert.Equal(1, await Gen3Count(db)); // comme s'il s'était arrêté en 3G
        await using (var context = db.NewContext())
        {
            var fingerprint = PokemonFingerprint.Of(inSilver);
            Assert.Equal("Perle", (await context.PokemonOrigins.SingleAsync(o => o.Fingerprint == fingerprint)).GameName);
        }

        var (back, _) = await Send(db, "argent.sav", last, PokemonFingerprint.Of(inSilver));
        Assert.Equal((format, GameVersion.P, original.PID, 5), (back.Format, back.Version, back.PID, back.Form));
        Assert.Equal(format == 5 ? [2, 4] : [2], await Generations(db)); // celui de la Game Boy (2026-12-22) ; en 5G, il laisse son lieu de capture de la 4G (2026-12-19)
        Assert.Equal(0, await Gen3Count(db));
    }

    [Fact]
    public async Task BackThroughGen3_ArrivesThereForTheFirstTime_ThenIsTheGen4PokemonAgain()
    {
        var original = Pokemon();
        using var db = await Stored(PearlWith(original), FireRed());
        var (inSilver, _) = await Send(db, "perle.sav", "argent.sav", PokemonFingerprint.Of(original));

        var (inFireRed, _) = await Send(db, "argent.sav", "rouge-feu.sav", PokemonFingerprint.Of(inSilver));
        Assert.Equal((original.PID, Keen, GameVersion.FR, 254), (inFireRed.PID, inFireRed.Ability, inFireRed.Version, inFireRed.MetLocation));
        Assert.Equal([2, 4], await Generations(db)); // le souvenir de la 4G attend

        var (back, _) = await Send(db, "rouge-feu.sav", "perle.sav", PokemonFingerprint.Of(inFireRed));
        Assert.Equal((TangledFeet, original.MetLocation, original.Ball), (back.Ability, back.MetLocation, back.Ball));
        Assert.Equal([2], await Generations(db)); // celui qu'il était sur Game Boy (2026-12-22)
    }

    [Fact]
    public async Task PokemonBornInGen3_DownFromGen4ToGen2_GetsItsCaptureBackInGen3()
    {
        var fireRed = FireRed();
        var original = fireRed.BoxData.OfType<PK3>().First(p => p.Species is > 0 and <= 251);
        using var db = await Stored(SwitchSaves.Old("perle.sav"), fireRed);
        var fingerprint = PokemonFingerprint.Of(original);
        await Send(db, "rouge-feu.sav", "perle.sav", fingerprint);

        var (inSilver, _) = await Send(db, "perle.sav", "argent.sav", fingerprint);
        var (back, _) = await Send(db, "argent.sav", "rouge-feu.sav", PokemonFingerprint.Of(inSilver));

        Assert.Equal((original.PID, original.MetLocation, original.MetLevel, original.Version), (back.PID, back.MetLocation, back.MetLevel, back.Version));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FromStorageOrGts_KeepsBothMemories(bool gts)
    {
        using var db = await Stored(SwitchSaves.Old("perle.sav"), FireRed());
        await (gts ? RetrieveFromGts(db, Pokemon(), "argent.sav") : WithdrawFromStorage(db, Pokemon(), "argent.sav"));
        Assert.Equal([4], await Generations(db));
        Assert.Equal(1, await Gen3Count(db));
    }

    // ---------- Talent et nature affichés ----------

    /// <summary>La nature et le talent de la collection et de la fiche, pour ce Pokémon rangé dans une sauvegarde stockée.</summary>
    private async Task<(int Nature, int Ability)> Shown(TestDatabase db, PKM pk)
    {
        await using var context = db.NewContext();
        var fingerprint = PokemonFingerprint.Of(pk);
        var row = await context.BankPokemon.SingleAsync(p => p.Fingerprint == fingerprint);
        var info = Services.GetRequiredService<PokemonInfo>();
        var origins = new PokemonOriginService(db.Factory);
        if (await origins.Gen3NatureAsync("sacha", fingerprint) is { } nature)
            Assert.Equal(info.NatureName((byte)row.Nature!), nature);
        return (row.Nature!.Value, row.Ability);
    }

    [Fact]
    public async Task Ability_IsTheRealOneInItsGame_AndNoneInGen2()
    {
        // Choix de l'utilisateur (2026-12-19) : Pieds Confus en 4G, Regard Vif en 3G (qui n'a pas l'autre), aucun en 2G.
        var original = Pokemon();
        var nature = (int)original.Nature;
        using var db = await Stored(PearlWith(original), FireRed());
        Assert.Equal((nature, TangledFeet), await Shown(db, original));

        var (inSilver, _) = await Send(db, "perle.sav", "argent.sav", PokemonFingerprint.Of(original));
        Assert.Equal((nature, 0), await Shown(db, inSilver));
        var (inFireRed, _) = await Send(db, "argent.sav", "rouge-feu.sav", PokemonFingerprint.Of(inSilver));
        Assert.Equal((nature, Keen), await Shown(db, inFireRed));
        (inSilver, _) = await Send(db, "rouge-feu.sav", "argent.sav", PokemonFingerprint.Of(inFireRed)); // descendu par la 3G
        Assert.Equal((nature, 0), await Shown(db, inSilver));

        // Une ligne enregistrée avant (avec un talent) est corrigée au démarrage.
        await using var context = db.NewContext();
        var fingerprint = PokemonFingerprint.Of(inSilver);
        await context.BankPokemon.Where(p => p.Fingerprint == fingerprint).ExecuteUpdateAsync(u => u.SetProperty(p => p.Ability, Keen));
        await Gen3Memories.FillNaturesAsync(context);
        Assert.Equal((nature, 0), await Shown(db, inSilver));
    }

    // ---------- Page ----------

    [Fact]
    public void Confirmation_SaysWhatIsKept_ThenWhatComesBack()
    {
        var original = Pokemon();
        var down = OpenPair(PearlWith(original), "perle.sav", Silver(), "argent.sav");
        Assert.True(down.TryTransfer(0, 0, -1, -1, out var error), error);
        var text = Text(down);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo DS n'échangent pas avec ceux de la Game Boy.", text);
        Assert.DoesNotContain("Sans retour", text);
        Assert.Contains("Attaques oubliées : Atterrissage", text);
        Assert.Contains(", talent Pieds Confus, IV, EV, Ball, rubans et lieu de capture.", text);
        Assert.Contains("rendus s'il revient en 4G : nature ", text);
        Assert.DoesNotContain("Sera un", text); // ni chromatique, ni Zarbi : son sexe est gardé

        // De la 2G vers la 3G : il y arrive pour la première fois, illégal ; vers la 4G, il redevient lui-même.
        var stage = Gen4Transfer.Stage(original, null);
        var inSilver = Arrive(original);
        var gen3 = Gen3Memories.Of(stage, inSilver);
        var silver = Silver();
        silver.SetBoxSlotAtIndex(inSilver, 0, 0);
        var kept = MemoryOf(original, stage);
        foreach (var (target, file, expected, illegal) in new[]
                 {
                     (FireRed(), "rouge-feu.sav", ", talent Regard Vif ; le site garde le reste jusqu'à son retour en 4G.", true),
                     (SwitchSaves.Old("perle.sav"), "perle.sav", "Redevient le Pokémon qu'il était en 4G : nature ", false),
                 })
        {
            var up = OpenPair(silver, "argent.sav", target, file);
            up.MemoriesOfGen3 = new Dictionary<string, Data.Gen3Memory> { [gen3.Fingerprint] = gen3 };
            up.KeptMemories = new Dictionary<(string, int), Data.TransferMemory> { [(kept.Fingerprint, 4)] = kept };
            Assert.True(up.TryTransfer(0, 0, -1, -1, out error), error);
            text = Text(up);
            Assert.Contains(expected, text);
            Assert.Equal(illegal, text.Contains("Transfert impossible dans le vrai jeu", StringComparison.Ordinal));
            Assert.DoesNotContain("Sans retour", text);
        }
    }

    private static SaveSession OpenPair(SaveFile source, string sourceFile, SaveFile target, string targetFile)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(SwitchSaves.File(source), sourceFile, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), targetFile, out error), error);
        return session;
    }

    private string Text(SaveSession session)
    {
        var dialog = Render<TransferConfirmation>(p => p.Add(c => c.Target, session.Target!).Add(c => c.Source, session.Save!).Add(c => c.SourceGameName, session.GameName));
        return string.Join(' ', dialog.Find(".card").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
