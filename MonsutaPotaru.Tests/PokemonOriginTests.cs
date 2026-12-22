using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Vrai jeu d'origine des Pokémon de la 1re et de la 2e génération (choix de l'utilisateur, 2026-12-11) : le jeu exact d'une
/// sauvegarde Rouge / Bleu ou Or / Argent d'après les exclusivités du dresseur (<see cref="SaveVersion.GameBoyGame"/>),
/// écrit dans le Pokémon arrivé en 7e génération et suivantes (comme Poké Transporter), retenu par le site pour toutes
/// les autres (<see cref="PokemonOrigins"/>) et affiché sur la fiche. Vraies sauvegardes de l'utilisateur : <c>rouge.sav</c>,
/// <c>bleu.sav</c> (Bleu occidental : « Vert » pour PKHeX, même valeur), <c>argent.sav</c>, <c>rubis.sav</c>,
/// <c>ultra-soleil.sav</c>, <c>epee.sav</c> ; les autres fabriquées.
/// </summary>
public sealed class PokemonOriginTests : PageTestContext
{
    private const ushort Ekans = 23, Sandshrew = 27, Snorlax = 143, Ledyba = 165, Spinarak = 167;
    private const string Trainer = "SACHA";
    private const ushort TrainerId = 1234;

    /// <summary>Rouge / Bleu fabriqué (PKHeX ne sait pas lequel), de SACHA, un Ronflex dans l'équipe (sans lui, PKHeX ne le relirait pas).</summary>
    private static SAV1 RedOrBlue(PK1[] box, bool japanese = false)
    {
        var sav = new SAV1(japanese ? LanguageID.Japanese : LanguageID.French, GameVersion.RB) { OT = japanese ? "サトシ" : Trainer, TID16 = TrainerId };
        sav.SetPartySlotAtIndex(Gen1(sav, Snorlax), 0);
        for (var i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(box[i], 0, i);
        return sav;
    }

    /// <summary>Un Pokémon de la 1re génération, niveau 20, du dresseur de <paramref name="sav"/> (ou d'un autre).</summary>
    private static PK1 Gen1(SaveFile sav, ushort species, string? trainer = null)
    {
        var pk = new PK1(sav is SAV1 { Japanese: true }) { Species = species, OriginalTrainerName = trainer ?? sav.OT, TID16 = sav.TID16, Move1 = 33 };
        pk.CurrentLevel = 20;
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, sav.Language, 1);
        pk.HealPP();
        return pk;
    }

    private static SAV2 GoldOrSilver(params ushort[] species)
    {
        var sav = new SAV2(LanguageID.French, GameVersion.GS) { OT = Trainer, TID16 = TrainerId };
        for (var i = 0; i < species.Length; i++)
        {
            var pk = new PK2 { Species = species[i], OriginalTrainerName = Trainer, TID16 = TrainerId, Move1 = 33 };
            pk.CurrentLevel = 20;
            sav.SetBoxSlotAtIndex(pk, 0, i);
        }
        return sav;
    }

    private static byte[] Real(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", file));

    // ---------- Jeu exact d'une sauvegarde ----------

    [Theory]
    [InlineData(Ekans, GameVersion.RD)] // Abo : seulement dans Rouge
    [InlineData(Sandshrew, GameVersion.GN)] // Sabelette : seulement dans Bleu (« GN » pour PKHeX en Occident)
    [InlineData(Snorlax, GameVersion.RB)] // dans les deux : on ne sait pas
    public void GameBoyGame_RedOrBlue_FromTheTrainersExclusives(ushort species, GameVersion expected)
    {
        var sav = RedOrBlue([Gen1(new SAV1 { OT = Trainer, TID16 = TrainerId }, species)]);

        Assert.Equal(expected, SaveVersion.GameBoyGame(sav));
    }

    [Fact]
    public void GameBoyGame_MajorityWins_AndAnotherTrainersExclusiveDoesNotCount()
    {
        var probe = new SAV1 { OT = Trainer, TID16 = TrainerId };
        // Deux Abo du dresseur contre une Sabelette : Rouge. Des Sabelette reçues d'un autre dresseur ne comptent pas.
        var red = RedOrBlue([Gen1(probe, Ekans), Gen1(probe, Ekans), Gen1(probe, Sandshrew), Gen1(probe, Sandshrew, "ONDINE"), Gen1(probe, Sandshrew, "ONDINE")]);
        var tie = RedOrBlue([Gen1(probe, Ekans), Gen1(probe, Sandshrew)]);

        Assert.Equal(GameVersion.RD, SaveVersion.GameBoyGame(red));
        Assert.Equal(GameVersion.RB, SaveVersion.GameBoyGame(tie));
    }

    [Fact]
    public void GameBoyGame_JapaneseCartridge_KeepsItsGroup()
    {
        // Le Bleu japonais n'a pas les exclusivités du Bleu occidental : on ne devine pas.
        var probe = new SAV1(LanguageID.Japanese) { OT = "サトシ", TID16 = TrainerId };

        Assert.Equal(GameVersion.RB, SaveVersion.GameBoyGame(RedOrBlue([Gen1(probe, Ekans)], japanese: true)));
    }

    [Theory]
    [InlineData(Spinarak, GameVersion.GD)] // Mimigal : seulement dans Or
    [InlineData(Ledyba, GameVersion.SI)] // Coxy : seulement dans Argent
    [InlineData(Snorlax, GameVersion.GS)]
    public void GameBoyGame_GoldOrSilver_FromTheTrainersExclusives(ushort species, GameVersion expected) =>
        Assert.Equal(expected, SaveVersion.GameBoyGame(GoldOrSilver(species)));

    [Fact]
    public void GameBoyGame_RealSaves()
    {
        // Lu dans le fichier seul, PKHeX ne sait pas lequel (son nom n'y change rien) : les exclusivités tranchent. La
        // Sabelette et l'Ursaring d'argent.sav, attrapés par David, ne vivent que dans Or.
        Assert.Equal(GameVersion.RB, SwitchSaves.Old("rouge.sav").Version);
        Assert.Equal(GameVersion.RD, SaveVersion.GameBoyGame(SwitchSaves.Old("rouge.sav")));
        Assert.Equal(GameVersion.GN, SaveVersion.GameBoyGame(SwitchSaves.Old("bleu.sav")));
        Assert.Equal(GameVersion.GS, SwitchSaves.Old("argent.sav").Version);
        Assert.Equal(GameVersion.GD, SaveVersion.GameBoyGame(SwitchSaves.Old("argent.sav")));
        // Son nom, lui, dit Argent : il passe avant les exclusivités.
        Assert.Equal(GameVersion.SI, SaveVersion.GameBoyGame(SwitchSaves.Old("argent.sav"), "argent.sav"));
    }

    [Theory]
    [InlineData("Pokemon - Red Version (USA, Europe).sav", GameVersion.RD)]
    [InlineData("Pokémon - Version Bleue (France).sav", GameVersion.GN)]
    [InlineData("Pokemon - Blaue Edition (Germany).sav", GameVersion.GN)]
    [InlineData("Pokemon Edicion Roja.sav", GameVersion.RD)]
    [InlineData("pokemon_versione_blu.srm", GameVersion.GN)]
    [InlineData("rouge-bleu.sav", GameVersion.RB)] // les deux : on ne sait pas
    [InlineData("Pokemon Or.sav", GameVersion.RB)] // pas un jeu de ce groupe
    [InlineData("pokemon original.sav", GameVersion.RB)] // « or » seulement comme mot entier
    [InlineData("", GameVersion.RB)]
    public void GameBoyGame_RedOrBlue_FromTheFileName(string fileName, GameVersion expected) =>
        Assert.Equal(expected, SaveVersion.GameBoyGame(RedOrBlue([]), fileName));

    [Fact]
    public void GameBoyGame_FileName_BeatsTheExclusives()
    {
        // Un Abo du dresseur dirait Rouge ; le fichier dit Bleu.
        var sav = RedOrBlue([Gen1(new SAV1 { OT = Trainer, TID16 = TrainerId }, Ekans)]);

        Assert.Equal(GameVersion.GN, SaveVersion.GameBoyGame(sav, "bleu.sav"));
        Assert.Equal(GameVersion.RD, SaveVersion.GameBoyGame(sav, "partie.sav"));
    }

    [Theory]
    [InlineData("ポケットモンスター赤.sav", GameVersion.RD)]
    [InlineData("Pocket Monsters Midori.sav", GameVersion.GN)]
    [InlineData("ポケットモンスター青.sav", GameVersion.BU)] // le Bleu japonais
    [InlineData("partie.sav", GameVersion.RB)] // ni nom, ni exclusivités (pas comptées en japonais)
    public void GameBoyGame_JapaneseRedGreenOrBlue_FromTheFileName(string fileName, GameVersion expected) =>
        Assert.Equal(expected, SaveVersion.GameBoyGame(RedOrBlue([], japanese: true), fileName));

    [Theory]
    [InlineData("Pokemon - Silver Version (USA, Europe).sav", GameVersion.SI)]
    [InlineData("Pokémon - Version Or (France).sav", GameVersion.GD)]
    [InlineData("Pokemon - Silberne Edition (Germany).sav", GameVersion.SI)]
    [InlineData("Pokemon - Edicion Plata (Spain).sav", GameVersion.SI)]
    [InlineData("Pokemon - Versione Oro (Italy).sav", GameVersion.GD)]
    [InlineData("ポケットモンスター銀.sav", GameVersion.SI)]
    [InlineData("포켓몬스터 금.sav", GameVersion.GD)]
    [InlineData("Pokemon Or Argent.sav", GameVersion.GS)] // les deux, et aucune exclusivité
    public void GameBoyGame_GoldOrSilver_FromTheFileName(string fileName, GameVersion expected) =>
        Assert.Equal(expected, SaveVersion.GameBoyGame(GoldOrSilver(Snorlax), fileName));

    // ---------- Écrit dans le Pokémon dès la 7e génération ----------

    /// <summary>Tous les Pokémon des boîtes de <paramref name="file"/> transférés vers <paramref name="target"/>, tels qu'ils arrivent.</summary>
    private static List<PKM> TransferAll(byte[] source, string file, SaveFile target)
    {
        var session = new SaveSession();
        Assert.True(session.TryLoad(source, file, out var error), error);
        Assert.True(session.OpenTarget(99, 1, SwitchSaves.File(target), "cible", out error), error);
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
            if (session.GetSlot(box, slot) is not null && session.TransferProblem(box, slot) is null)
                Assert.True(session.TryTransfer(box, slot, -1, -1, out error), error);
        Assert.NotEmpty(session.Target!.Transfers);
        return [.. session.Target.Transfers.Select(t => session.Target.GetSlot(t.Box, t.Slot)!)];
    }

    [Theory]
    [InlineData("rouge.sav", "ultra-soleil.sav", GameVersion.RD)]
    [InlineData("bleu.sav", "epee.sav", GameVersion.GN)]
    [InlineData("argent.sav", "ultra-soleil.sav", GameVersion.SI)] // le nom du fichier passe avant les exclusivités
    [InlineData("argent.sav", "epee.sav", GameVersion.SI)]
    public void Transfer_IntoSeventhGenerationOrLater_NotesTheGameBoyGame(string file, string target, GameVersion expected)
    {
        // Comme Poké Transporter depuis la Console virtuelle : le jeu d'origine est la cartouche d'où part le Pokémon.
        var arrived = TransferAll(Real(file), file, SwitchSaves.Old(target));

        Assert.All(arrived, pk => Assert.Equal(expected, pk.Version));
    }

    [Fact]
    public void Transfer_IntoScarlet_NotesTheGameBoyGame()
    {
        var arrived = TransferAll(Real("rouge.sav"), "rouge.sav", SwitchSaves.Scarlet());

        Assert.All(arrived, pk => Assert.Equal(GameVersion.RD, pk.Version));
    }

    [Fact]
    public void Transfer_UnknownGameOrLetsGo_NotesTheArrivalGame()
    {
        // Rouge ou Bleu sans indice : le jeu d'arrivée, comme avant. Let's Go : tout y vient de Pokémon GO.
        var unknown = TransferAll(SwitchSaves.File(RedOrBlue([Gen1(new SAV1 { OT = Trainer, TID16 = TrainerId }, Snorlax)])), "source", SwitchSaves.UltraSun());
        var intoLetsGo = TransferAll(Real("rouge.sav"), "rouge.sav", SwitchSaves.LetsGo());

        Assert.All(unknown, pk => Assert.Equal(GenerationTransfer.LearnVersion(SwitchSaves.UltraSun()), pk.Version));
        Assert.All(intoLetsGo, pk => Assert.Contains(pk.Version, new[] { GameVersion.GP, GameVersion.GE }));
    }

    // ---------- Retenu par le site ----------

    private async Task<Dictionary<string, (int Version, string Name)>> OriginsAsync()
    {
        await using var db = Db.NewContext();
        return await db.PokemonOrigins.ToDictionaryAsync(o => o.Fingerprint, o => (o.Version, o.GameName));
    }

    [Theory]
    [InlineData("rouge.sav", GameVersion.RD, "Rouge")]
    [InlineData("bleu.sav", GameVersion.GN, "Bleu")]
    [InlineData("argent.sav", GameVersion.SI, "Argent")]
    public async Task Store_GameBoySave_RemembersItsGameForEveryPokemon(string file, GameVersion version, string name)
    {
        await StoreReal("sacha", file);

        var origins = await OriginsAsync();
        var pokemon = StoredSaveService.ReadAllPokemon(SwitchSaves.Old(file)).Select(p => PokemonFingerprint.Of(p.Pokemon)).Distinct().ToList();
        Assert.NotEmpty(pokemon);
        Assert.All(pokemon, fp => Assert.Equal(((int)version, name), origins[fp]));
    }

    [Fact]
    public async Task Store_NewerSave_RemembersNothing()
    {
        await StoreReal("sacha", "rubis.sav");

        Assert.Empty(await OriginsAsync());
    }

    [Fact]
    public async Task Record_GroupBecomesExact_ButAKnownGameStays()
    {
        // Rouge / Bleu d'abord (aucun indice), puis la même partie avec un Abo du dresseur : Rouge. Le même Pokémon vu
        // ensuite dans Or / Argent garde Rouge.
        var probe = new SAV1 { OT = Trainer, TID16 = TrainerId };
        var snorlax = Gen1(probe, Snorlax);
        await using (var db = Db.NewContext())
        {
            await PokemonOrigins.RecordSaveAsync(db, RedOrBlue([snorlax]), "partie.sav", [snorlax], DateTime.UtcNow);
            Assert.Equal("Rouge / Bleu", (await OriginsAsync())[PokemonFingerprint.Of(snorlax)].Name);
            await PokemonOrigins.RecordSaveAsync(db, RedOrBlue([snorlax, Gen1(probe, Ekans)]), "partie.sav", [snorlax], DateTime.UtcNow);
            await PokemonOrigins.RecordSaveAsync(db, GoldOrSilver(Spinarak), "partie.sav", [snorlax.ConvertToPK2()], DateTime.UtcNow);
        }

        Assert.Equal(((int)GameVersion.RD, "Rouge"), (await OriginsAsync())[PokemonFingerprint.Of(snorlax)]);
    }

    /// <summary>Ouvre la sauvegarde stockée <paramref name="file"/> de sacha dans « Transfert », avec <paramref name="target"/> comme cible.</summary>
    private async Task<SaveSession> OpenStoredPair(string file, string target)
    {
        var session = await Db.OpenStoredAsync("sacha", file, Real(file));
        Assert.True((await Db.StoredSaves().AddAsync("sacha", target, Real(target))).Ok);
        Assert.Null(await Db.Bank().OpenTargetAsync("sacha", Db.StoredSaveId("sacha", target), session));
        return session;
    }

    private async Task<PKM> TransferFirstAndCommit(SaveSession session)
    {
        var (box, slot) = FirstPokemon(session);
        Assert.True(session.TryTransfer(box, slot, -1, -1, out var error), error);
        var transfer = Assert.Single(session.Target!.Transfers);
        var arrived = session.Target.GetSlot(transfer.Box, transfer.Slot)!;
        await Db.Bank().CommitAsync("sacha", session);
        return arrived;
    }

    private static (int Box, int Slot) FirstPokemon(SaveSession session)
    {
        for (var box = 0; box < session.Save!.BoxCount; box++)
        for (var slot = 0; slot < session.Save.BoxSlotCount; slot++)
            if (session.GetSlot(box, slot) is not null)
                return (box, slot);
        throw new InvalidOperationException("Aucun Pokémon dans les boîtes.");
    }

    /// <summary>La case « Jeu d'origine » de la fiche.</summary>
    private static string OriginShown(IRenderedComponent<PokemonCard> card) =>
        card.FindAll(".pokemon-fact").Single(f => f.QuerySelector("dt")!.TextContent == "Jeu d'origine").QuerySelector("dd")!.TextContent.Trim();

    [Fact]
    public async Task Commit_FromRedIntoRuby_RemembersRed_AndTheCardShowsIt()
    {
        // La 3G ne connaît pas les jeux Game Boy : le Pokémon note le jeu d'arrivée, Rubis (reconnu d'après les Pokémon de
        // rubis.sav : PKHeX ne lit que « Rubis / Saphir »), le site retient Rouge, et sa fiche l'affiche.
        var arrived = await TransferFirstAndCommit(await OpenStoredPair("rouge.sav", "rubis.sav"));

        Assert.Equal(GameVersion.R, arrived.Version);
        Assert.Equal(((int)GameVersion.RD, "Rouge"), (await OriginsAsync())[PokemonFingerprint.Of(arrived)]);
        var card = Render<PokemonCard>(p => p.Add(c => c.Pokemon, Services.GetRequiredService<PokemonInfo>().Describe(arrived, false)));
        card.WaitForAssertion(() => Assert.Equal("Rouge", OriginShown(card)));
    }

    [Fact]
    public async Task Commit_FromRedIntoSilver_TheCardShowsRed()
    {
        // 1G → 2G : le Pokémon ne note aucun jeu (PKHeX dit « Or / Argent / Cristal »), son empreinte ne change pas.
        var arrived = await TransferFirstAndCommit(await OpenStoredPair("rouge.sav", "argent.sav"));

        var card = Render<PokemonCard>(p => p.Add(c => c.Pokemon, Services.GetRequiredService<PokemonInfo>().Describe(arrived, true)));
        card.WaitForAssertion(() => Assert.Equal("Rouge", OriginShown(card)));
    }

    [Fact]
    public async Task Withdraw_RedPokemonFromInternalStorage_IntoUltraSun_NotesRed()
    {
        // Déposé depuis Rouge, puis retiré dans Ultra-Soleil : le site sait d'où il vient.
        var red = await Db.OpenStoredAsync("sacha", "rouge.sav", Real("rouge.sav"));
        var (box, slot) = FirstPokemon(red);
        Assert.True(red.TryDeposit(box, slot, out var error), error);
        await Db.Bank().CommitAsync("sacha", red);
        int bankId;
        await using (var db = Db.NewContext())
            bankId = db.BankPokemon.Single(p => p.OwnerId == "sacha" && p.StoredSaveId == null).Id;
        var sun = await Db.OpenStoredAsync("sacha", "ultra-soleil.sav", Real("ultra-soleil.sav"));
        await using (var db = Db.NewContext())
            Assert.True(sun.TryWithdraw(db.BankPokemon.Single(p => p.Id == bankId), -1, -1, out error), error);

        var withdrawal = Assert.Single(sun.Withdrawals);
        var arrived = sun.GetSlot(withdrawal.Box, withdrawal.Slot)!;
        Assert.Equal(GameVersion.RD, arrived.Version);
        await Db.Bank().CommitAsync("sacha", sun);
        Assert.Equal("Rouge", (await OriginsAsync())[PokemonFingerprint.Of(arrived)].Name);
    }

    // ---------- Nature d'un Pokémon venu de la 3G, sans talent en 1G et en 2G ----------

    [Fact]
    public async Task Gen3PokemonInSilver_ShowsAndFiltersItsGen3Nature_WithoutAnyAbility()
    {
        // Bug signalé le 2026-12-18 : en 2G, la fiche et les filtres donnaient la nature tirée de l'expérience (celle d'un
        // transfert sans souvenir), alors que le Pokémon retrouvera la sienne en revenant en 3G (souvenir de la 3G). Son talent, lui,
        // ne se voit pas en 1G et en 2G, qui n'en ont pas, comme un Pokémon qui y est né (demandé le 2026-12-19).
        var snorlax = new PK3
        {
            Species = 143, Language = (int)LanguageID.French, PID = 0x12345678, TID16 = 4321, SID16 = 1234, OriginalTrainerName = "SACHA",
            Version = GameVersion.FR, Move1 = 33,
        };
        snorlax.CurrentLevel = 30;
        snorlax.Nickname = "RONFLEX";
        snorlax.RefreshAbility(1);
        snorlax.HealPP();
        snorlax.RefreshChecksum();
        var fireRed = SwitchSaves.Old("rouge-feu.sav");
        fireRed.SetBoxSlotAtIndex(snorlax, 0, 0);
        var session = await Db.OpenStoredAsync("sacha", "rouge-feu.sav", SwitchSaves.File(fireRed));
        Assert.True((await Db.StoredSaves().AddAsync("sacha", "argent.sav", Real("argent.sav"))).Ok);
        Assert.Null(await Db.Bank().OpenTargetAsync("sacha", Db.StoredSaveId("sacha", "argent.sav"), session));
        var arrived = await TransferFirstAndCommit(session);
        Assert.NotEqual((int)snorlax.Nature, (int)(arrived.EXP % 25)); // sinon le test ne distinguerait rien

        var info = Services.GetRequiredService<PokemonInfo>();
        var fingerprint = PokemonFingerprint.Of(arrived);
        await using (var db = Db.NewContext())
        {
            var row = await db.BankPokemon.SingleAsync(p => p.Fingerprint == fingerprint);
            Assert.Equal(((byte?)snorlax.Nature, 0), (row.Nature, row.Ability));
        }
        Assert.DoesNotContain(snorlax.Ability, await Db.Bank().ListAbilitiesAsync("sacha")); // pas proposé par le filtre « Talent »
        var card = Render<PokemonCard>(p => p.Add(c => c.Pokemon, info.Describe(arrived, false)).Add(c => c.OwnerId, "sacha"));
        card.WaitForAssertion(() => Assert.StartsWith(info.NatureName((byte)snorlax.Nature), Fact(card, "Nature")));
        Assert.Equal("?", Fact(card, "Talent"));
        // Le même chez un autre joueur (empreinte fabriquée) : la nature de son expérience, pas celle que le site garde pour Sacha.
        Assert.DoesNotContain(info.NatureName((byte)snorlax.Nature),
            Fact(Render<PokemonCard>(p => p.Add(c => c.Pokemon, info.Describe(arrived, false)).Add(c => c.OwnerId, "ondine")), "Nature"));
        var native = SwitchSaves.Old("argent.sav").BoxData.First(p => p.Species != 0);
        Assert.Equal("?", Fact(Render<PokemonCard>(p => p.Add(c => c.Pokemon, info.Describe(native, false))), "Talent")); // né en 2G : pareil

        // Une ligne enregistrée avant (nature tirée de l'expérience, talent de la 3G) est corrigée au démarrage.
        await using (var db = Db.NewContext())
        {
            await db.BankPokemon.Where(p => p.Fingerprint == fingerprint).ExecuteUpdateAsync(u => u.SetProperty(p => p.Nature, (byte)0).SetProperty(p => p.Ability, snorlax.Ability));
            await Gen3Memories.FillNaturesAsync(db);
            var row = await db.BankPokemon.AsNoTracking().SingleAsync(p => p.Fingerprint == fingerprint);
            Assert.Equal(((byte?)snorlax.Nature, 0), (row.Nature, row.Ability));
        }
    }

    /// <summary>La valeur d'une case de la fiche (« Nature », « Talent »…).</summary>
    private static string Fact(IRenderedComponent<PokemonCard> card, string label) =>
        card.FindAll(".pokemon-fact").Single(f => f.QuerySelector("dt")!.TextContent == label).QuerySelector("dd")!.TextContent.Trim();
}
