using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Règle des living dex d'un jeu (choix de l'utilisateur, 2026-12-19) : un Pokémon capturé dans un jeu d'une génération plus
/// récente que celle de la sauvegarde ne compte pas (<see cref="LivingDexGames.TooRecent"/>), et sa case dit pourquoi.
/// </summary>
public sealed class LivingDexOriginTests : PageTestContext
{
    private const ushort Pikachu = 25, Kadabra = 64, Mew = 151;

    private LivingDexService Dexes => Services.GetRequiredService<LivingDexService>();

    private static string Note(string game) => $"celui de la sauvegarde vient d'un jeu plus récent ({game}), il ne compte pas";

    private static byte[] Real(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    /// <summary>Vraie sauvegarde, avec ces Pokémon dans ses premières cases vides (et sans autre exemplaire de leur espèce).</summary>
    private static byte[] With(string file, params PKM[] added)
    {
        Assert.True(SaveUtil.TryGetSaveFile(Real(file), out var sav, file));
        foreach (var i in Enumerable.Range(0, sav.SlotCount).Where(i => added.Any(p => p.Species == sav.GetBoxSlotAtIndex(i).Species)))
            sav.SetBoxSlotAtIndex(sav.BlankPKM, i);
        var free = Enumerable.Range(0, sav.SlotCount).Where(i => sav.GetBoxSlotAtIndex(i).Species == 0).ToList();
        for (var n = 0; n < added.Length; n++)
            sav.SetBoxSlotAtIndex(added[n], free[n]);
        return sav.Write().ToArray();
    }

    private static PK5 Gen5(ushort species, GameVersion caughtIn, int index, bool shiny = false)
    {
        var pk = SaveSessionTests.CreatePk5(species, 30, "Ludo", index);
        pk.Version = caughtIn;
        if (shiny)
            pk.SetIsShiny(true);
        pk.RefreshChecksum();
        return pk;
    }

    private static PK8 Gen8(ushort species, GameVersion caughtIn, ushort metLocation, uint pid)
    {
        var pk = new PK8
        {
            Species = species, Version = caughtIn, MetLocation = metLocation, Language = (int)LanguageID.French,
            OriginalTrainerName = "Celestia", TID16 = 4242, PID = pid, MetLevel = 50, Move1 = 33,
        };
        pk.CurrentLevel = 50;
        pk.ClearNickname();
        pk.RefreshChecksum();
        return pk;
    }

    private async Task<int> Create(LivingDexGame game, string file, byte[] data, bool shiny = false)
    {
        var stored = await StoredSaves.AddAsync("sacha", file, data);
        Assert.True(stored.Ok, stored.Message);
        var dex = await Dexes.CreateAsync("sacha", Db.StoredSaveId("sacha", file), game, shiny);
        Assert.True(dex.Ok, dex.Message);
        return dex.Id!.Value;
    }

    private async Task<LivingDexEntry> Entry(int dex, ushort species, LivingDexMode mode = LivingDexMode.National) =>
        (await Dexes.GetAsync("sacha", dex, mode))!.Entries.First(e => e.Species == species);

    [Theory]
    [InlineData(LivingDexGame.Black, GameVersion.FR, false)] // Rouge Feu → Noire : l'exemple de l'utilisateur
    [InlineData(LivingDexGame.Black, GameVersion.W2, false)] // même génération
    [InlineData(LivingDexGame.Black, GameVersion.SN, true)] // Soleil → Noire : l'autre exemple
    [InlineData(LivingDexGame.Black, GameVersion.Any, false)] // inconnu : il compte
    [InlineData(LivingDexGame.LetsGoPikachu, GameVersion.GO, false)] // Pokémon GO n'a pas de génération
    [InlineData(LivingDexGame.UltraSun, GameVersion.GP, false)] // Let's Go est de la 7e
    [InlineData(LivingDexGame.Red, GameVersion.GS, true)] // Or / Argent, sans savoir lequel
    [InlineData(LivingDexGame.Sword, GameVersion.PLA, false)]
    [InlineData(LivingDexGame.Sword, GameVersion.ZA, true)]
    public void TooRecent_ComparesTheGenerations(LivingDexGame game, GameVersion caughtIn, bool expected) =>
        Assert.Equal(expected, LivingDexGames.TooRecent(LivingDexGames.Get(game), caughtIn));

    [Fact]
    public void CaughtIn_SwordShield_ReadsTheRealGameInTheMetLocation()
    {
        Assert.Equal(GameVersion.SL, PokemonOrigins.CaughtIn(Gen8(Pikachu, GameVersion.SW, LocationsHOME.SWSL, 1)));
        Assert.Equal(GameVersion.SW, PokemonOrigins.CaughtIn(Gen8(Pikachu, GameVersion.SW, 30, 1)));
        Assert.Equal(GameVersion.Any, PokemonOrigins.CaughtIn(new PK2 { Species = Pikachu })); // la 2G ne le dit pas
    }

    [Fact]
    public async Task Black_CountsAFireRedPokemon_ButNotASunOne_AndTheCardsFollow()
    {
        var id = await Create(LivingDexGame.Black, "noir.sav",
            With("noir.sav", Gen5(Pikachu, GameVersion.FR, 1), Gen5(Kadabra, GameVersion.SN, 2)));

        Assert.True((await Entry(id, Pikachu)).Owned);
        foreach (var mode in new[] { LivingDexMode.National, LivingDexMode.Complete })
        {
            var kadabra = await Entry(id, Kadabra, mode);
            Assert.Equal((false, Note("Soleil, 7G")), (kadabra.Owned, kadabra.Note));
        }
        Assert.Null((await Entry(id, Mew)).Note); // manquant tout court

        // Vue générale et statistiques : le même compte que la page
        var owned = (await Dexes.GetAsync("sacha", id))!.Owned;
        Assert.Equal(owned, Assert.Single(await Dexes.ListAsync("sacha")).Owned);
        Assert.Equal(owned, Assert.Single(await Dexes.ProgressAsync("sacha")).Modes.Single(m => m.Mode == LivingDexMode.National).Owned);
    }

    [Fact]
    public async Task AnotherCopyFromAnOlderGame_FillsTheSlot()
    {
        var id = await Create(LivingDexGame.Black, "noir.sav",
            With("noir.sav", Gen5(Kadabra, GameVersion.SN, 1), Gen5(Kadabra, GameVersion.B, 2)));

        var kadabra = await Entry(id, Kadabra);
        Assert.True(kadabra.Owned);
        Assert.Null(kadabra.Note);
        using var db = Db.NewContext();
        Assert.Equal((int)GameVersion.B, db.BankPokemon.Single(p => p.Id == kadabra.BankId).OriginVersion); // pas le premier, de Soleil
    }

    [Fact]
    public async Task Shiny_FollowsTheSameRule()
    {
        const ushort Snivy = 495, Tepig = 498;
        var id = await Create(LivingDexGame.Black, "noir.sav",
            With("noir.sav", Gen5(Snivy, GameVersion.B, 1, shiny: true), Gen5(Tepig, GameVersion.SN, 2, shiny: true)), shiny: true);

        Assert.True((await Entry(id, Snivy)).Owned);
        var tepig = await Entry(id, Tepig);
        Assert.Equal((false, Note("Soleil, 7G")), (tepig.Owned, tepig.Note));
    }

    [Fact]
    public async Task Sword_DoesNotCountAScarletPokemon_ThatHomeWroteAsSword()
    {
        var id = await Create(LivingDexGame.Sword, "epee.sav", With("epee.sav",
            Gen8(Pikachu, GameVersion.SW, LocationsHOME.SWSL, 0x70700001), Gen8(Mew, GameVersion.SW, 30, 0x70700002)));

        var pikachu = await Entry(id, Pikachu);
        Assert.Equal((false, Note("Écarlate, 9G")), (pikachu.Owned, pikachu.Note));
        Assert.True((await Entry(id, Mew)).Owned);
    }

    [Fact]
    public async Task Red_DoesNotCountASilverPokemon_ReceivedByTimeCapsule()
    {
        // Rouge échange son Mew contre celui d'Argent : en 1re génération, seul le souvenir du site dit d'où il vient
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav",
            With("argent.sav", new PK2 { Species = Mew, CurrentLevel = 30, Move1 = 1, OriginalTrainerName = "Ludo", TID16 = 1 }))).Ok);
        var red = await Create(LivingDexGame.Red, "rouge.sav", Real("rouge.sav"));
        Assert.True((await Entry(red, Mew)).Owned);
        var (silverSave, redSave) = (Db.StoredSaveId("sacha", "argent.sav"), Db.StoredSaveId("sacha", "rouge.sav"));
        var trades = Db.Trades();
        var mew = (await trades.CandidatesAsync("sacha", silverSave, "sacha", redSave)).Single(c => c.Species == Mew);
        var sent = (await trades.CandidatesAsync("sacha", redSave, "sacha", silverSave)).Single(c => c.Species == Mew);
        var outcome = await trades.ExecuteInternalAsync("sacha", redSave, sent, silverSave, mew);
        Assert.True(outcome.Ok, outcome.FirstMessage);

        var missing = await Entry(red, Mew);
        Assert.Equal((false, Note("Argent, 2G")), (missing.Owned, missing.Note));

        // Sur la page : la raison au survol de la case
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, red));
        page.WaitForAssertion(() => Assert.EndsWith($"manquant : {Note("Argent, 2G")}",
            page.FindAll(".livingdex-slot").Single(s => s.GetAttribute("title")!.Contains("Mew ")).GetAttribute("title")));
    }

    [Theory]
    [InlineData("rouge-feu.sav", "argent.sav", LivingDexGame.Silver, "3G")] // la 2G ne dit pas d'où vient un Pokémon
    [InlineData("perle.sav", "rouge-feu.sav", LivingDexGame.FireRed, "4G")] // la 3G ne connaît pas Perle : il y note un jeu de la 3G
    [InlineData("noire-2.sav", "perle.sav", LivingDexGame.Pearl, "5G")]
    public async Task APokemonSentDownByTheSite_DoesNotCount(string source, string target, LivingDexGame game, string generation)
    {
        var from = await StoreReal("sacha", source);
        var dex = await Create(game, target, Real(target));
        var missing = (await Dexes.GetAsync("sacha", dex))!.Entries.Where(e => !e.Owned).Select(e => e.Species).ToHashSet();
        var bank = Services.GetRequiredService<BankService>();
        var session = new SaveSession();
        Assert.Null(await bank.OpenAsync("sacha", from, session));
        Assert.Null(await bank.OpenTargetAsync("sacha", Db.StoredSaveId("sacha", target), session));

        // Le premier Pokémon qui peut descendre, capturé dans un jeu de sa génération et dont l'espèce manque à l'arrivée
        var (box, slot, species) = (from b in Enumerable.Range(0, session.BoxCount)
                                    from i in Enumerable.Range(0, session.SlotCount(b))
                                    let pk = session.GetSlot(b, i)
                                    where pk is not null && missing.Contains(pk.Species) && pk.Version.Generation == pk.Format
                                        && session.TransferProblem(b, i) is null
                                    select (b, i, pk.Species)).First();
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        await bank.CommitAsync("sacha", session);

        var entry = await Entry(dex, species);
        Assert.False(entry.Owned);
        Assert.Matches($"jeu plus récent \\(.+, {generation}\\), il ne compte pas$", entry.Note);
    }

    [Fact]
    public async Task Creation_HelpOfTheChosenGame_GivesTheRule_ButNotForTheGlobal()
    {
        const string rule = "Un Pokémon capturé dans un jeu d'une génération plus récente ne compte pas.";
        await StoreReal("sacha", "noir.sav");
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        var global = cut.FindAll(".livingdex-game input")[0];
        await global.ChangeAsync(new() { Value = true });
        cut.WaitForText("Un groupe ne sert qu'à un living dex.");
        Assert.DoesNotContain(rule, cut.Text());

        var black = LivingDexGames.Get(LivingDexGame.Black);
        await cut.FindAll(".livingdex-generation-toggle").First(t => t.TextContent.Contains("5e")).ClickAsync(new());
        await cut.FindAll(".livingdex-game").First(l => l.TextContent.Contains(black.Name)).QuerySelector("input")!.ChangeAsync(new() { Value = true });
        cut.WaitForText(rule);
    }

    [Fact]
    public async Task Global_CountsEveryOrigin()
    {
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), Gen5(Kadabra, GameVersion.SN, 1), "sacha", DateTime.UtcNow));
            db.SaveChanges();
        }
        var id = (await Dexes.CreateGlobalAsync("sacha")).Id!.Value;

        Assert.True((await Entry(id, Kadabra)).Owned);
    }

    [Fact]
    public async Task FillOriginVersions_ReadsTheStoredBytes_OfOlderPokemon()
    {
        using var db = Db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), Gen5(Kadabra, GameVersion.FR, 1), "sacha", DateTime.UtcNow);
        Assert.Equal((int)GameVersion.FR, entry.OriginVersion);
        entry.OriginVersion = null; // comme avant la migration OriginVersion
        var unreadable = new BankPokemon { OwnerId = "sacha", Data = [1, 2, 3], DepositedAt = DateTime.UtcNow };
        db.BankPokemon.AddRange(entry, unreadable);
        await db.SaveChangesAsync();

        await BankService.FillOriginVersionsAsync(db);

        Assert.Equal((int)GameVersion.FR, db.BankPokemon.Single(p => p.Id == entry.Id).OriginVersion);
        Assert.Equal(0, db.BankPokemon.Single(p => p.Id == unreadable.Id).OriginVersion); // inconnu, pas relu à chaque démarrage
    }
}
