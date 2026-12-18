using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>Échanges : sauvegardes compatibles, Pokémon proposés, échange des deux sauvegardes, évolutions, statistiques.</summary>
public sealed class TradeServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine", "pierre");
    private readonly TradeService _trades;
    private readonly StoredSaveService _saves;

    public TradeServiceTests()
    {
        _trades = _db.Trades();
        _saves = _db.StoredSaves();

        // Sacha et Ondine sont amis (une ligne par compte, comme FriendService) ; Pierre n'est l'ami de personne.
        using var db = _db.NewContext();
        db.Friendships.AddRange(
            new Friendship { UserId = "sacha", FriendId = "ondine", Since = DateTime.UtcNow },
            new Friendship { UserId = "ondine", FriendId = "sacha", Since = DateTime.UtcNow });
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    /// <summary>Noire 2 de <paramref name="ot"/> : l'équipe, puis la boîte 1 (Pokémon propres au dresseur : pas de doublons).</summary>
    internal static byte[] Bw2(string ot, ushort tid, ushort[] party, params ushort[] box)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = tid, SID16 = 1, PlayedHours = 10 };
        var n = 0;
        for (int i = 0; i < party.Length; i++)
            sav.SetPartySlotAtIndex(SaveSessionTests.CreatePk5(party[i], 30, ot, n++), i);
        for (int i = 0; i < box.Length; i++)
            sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(box[i], 30, ot, n++), 0, i);
        return sav.Write().ToArray();
    }

    private async Task<int> Store(string owner, string file, byte[] data)
    {
        var result = await _saves.AddAsync(owner, file, data);
        Assert.True(result.Ok, result.Message);
        return (await _saves.ListAsync(owner)).Single(s => s.FileName == file).Id;
    }

    private async Task<SaveFile> Read(int saveId)
    {
        await using var db = _db.NewContext();
        var save = await db.StoredSaves.SingleAsync(s => s.Id == saveId);
        Assert.True(SaveUtil.TryGetSaveFile(save.Data.ToArray(), out var sav));
        return sav!;
    }

    [Fact]
    public async Task SavePairs_OnlySameGeneration()
    {
        var sachaB2 = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25]));
        await Store("sacha", "platine.sav", SaveSessionTests.CreatePlatinumSave(3));
        var ondineB2 = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133]));

        var pair = Assert.Single(await _trades.SavePairsAsync("sacha", "ondine")); // Platine (4e) ne va pas avec Noire 2 (5e)
        Assert.Equal((sachaB2, ondineB2), (pair.Mine.Id, pair.Theirs.Id));
    }

    [Fact]
    public async Task PublicSaves_EachWithItsFamily_OnlyThePlayers()
    {
        var b2 = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25]));
        var platinum = await Store("sacha", "platine.sav", SaveSessionTests.CreatePlatinumSave(3));
        await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133]));

        var saves = await _trades.PublicSavesAsync("sacha");
        Assert.Equal([(platinum, EntityContext.Gen4), (b2, EntityContext.Gen5)],
            saves.Select(p => (p.Save.Id, p.Family.Context)).OrderBy(p => p.Context).ToList());
        Assert.Empty(await _trades.PublicSavesAsync("pierre"));
    }

    [Fact]
    public async Task PublicPair_WithoutFriendship_ButStillCompatibleAndOwned()
    {
        var sachaB2 = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25]));
        var sachaPlatinum = await Store("sacha", "platine.sav", SaveSessionTests.CreatePlatinumSave(3));
        var pierreB2 = await Store("pierre", "b2.sav", Bw2("Pierre", 3, [74]));

        var pair = await _trades.PublicPairAsync("sacha", sachaB2, "pierre", pierreB2); // pas amis : « Recommencer » un échange public
        Assert.Equal((sachaB2, pierreB2, "Pierre"), (pair!.Mine.Id, pair.Theirs.Id, pair.Theirs.TrainerName));
        Assert.Null(await _trades.PublicPairAsync("sacha", sachaPlatinum, "pierre", pierreB2)); // plus compatibles
        Assert.Null(await _trades.PublicPairAsync("sacha", pierreB2, "pierre", sachaB2)); // sauvegardes d'un autre compte
        Assert.Null(await _trades.PublicPairAsync("sacha", sachaB2, "sacha", sachaB2));
    }

    [Fact]
    public async Task SavePairs_NothingFromSomeoneWhoIsNotAFriend()
    {
        await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25]));
        await Store("pierre", "b2.sav", Bw2("Pierre", 3, [74]));

        // Identifiant envoyé par un navigateur modifié : les sauvegardes de Pierre (jeu, dresseur) ne sortent pas.
        Assert.Empty(await _trades.SavePairsAsync("sacha", "pierre"));
        Assert.Empty(await _trades.SavePairsAsync("pierre", "sacha"));
        Assert.Empty(await _trades.SavePairsAsync("sacha", "sacha"));
    }

    [Fact]
    public async Task Trade_SwapsThePokemon_EvolvesKadabra_AndCountsStats()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25, 4], 64)); // Pikachu, Salamèche ; Kadabra en boîte
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [120], 7));   // Stari ; Carapuce en boîte

        // Ondine veut le Kadabra de Sacha ; Sacha veut le Stari d'Ondine.
        var sachaOffers = await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave);
        Assert.Equal([25, 4, 64], sachaOffers.Select(c => (int)c.Species));
        var kadabra = sachaOffers.Single(c => c.Species == 64);
        Assert.Equal("Boîte 1, case 1", kadabra.Location);
        var staryu = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 120);

        var outcome = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, kadabra), new TradeSide("ondine", ondineSave, staryu));
        Assert.True(outcome.Ok, outcome.FirstMessage);
        Assert.Equal("Échange réussi : tu as reçu Stari dans « Jeu de génération 5 — Sacha ». " + Download, outcome.FirstMessage);
        Assert.Equal("Échange réussi : tu as reçu Kadabra, qui a évolué en Alakazam dans « Jeu de génération 5 — Ondine ». " + Download,
            outcome.SecondMessage);

        // Animation : chacun voit le Pokémon qu'il envoie et celui qu'il reçoit ; seule Ondine voit l'évolution (de son Kadabra).
        var sachaShow = outcome.FirstShow!;
        Assert.Equal(("ondine", "Kadabra", "Stari"), (sachaShow.Partner, sachaShow.Sent.Nickname, sachaShow.Received.Nickname));
        Assert.Empty(sachaShow.Evolutions);
        Assert.EndsWith("/64.png", sachaShow.Sent.SpriteUrl);
        var ondineShow = outcome.SecondShow!;
        Assert.Equal(("sacha", "Stari", "Kadabra"), (ondineShow.Partner, ondineShow.Sent.Nickname, ondineShow.Received.Nickname));
        var evolution = Assert.Single(ondineShow.Evolutions);
        Assert.Equal("Alakazam", evolution.EvolvedSpecies);
        Assert.EndsWith("/64.png", evolution.SpriteUrl); // image avant l'évolution
        Assert.EndsWith("/65.png", evolution.EvolvedSpriteUrl);

        var sacha = await Read(sachaSave);
        Assert.Equal(120, sacha.GetBoxSlotAtIndex(0, 0).Species); // le Stari à la place du Kadabra
        var ondine = await Read(ondineSave);
        var alakazam = ondine.GetPartySlotAtIndex(0);
        Assert.Equal(65, alakazam.Species); // Kadabra a évolué en arrivant, à la place du Stari dans l'équipe
        Assert.Equal("Ludo", alakazam.OriginalTrainerName); // dresseur d'origine inchangé (CreatePk5 : « Ludo »), pas celui d'Ondine
        Assert.True(ondine.GetCaught(65));

        // Collection relue et sauvegardes « modifiées sur le serveur », à télécharger.
        await using (var db = _db.NewContext())
        {
            Assert.True(await db.BankPokemon.AnyAsync(p => p.StoredSaveId == ondineSave && p.Species == 65));
            Assert.False(await db.BankPokemon.AnyAsync(p => p.StoredSaveId == sachaSave && p.Species == 64));
        }
        var info = (await _saves.ListAsync("ondine")).Single();
        Assert.True(info.MustDownloadBeforeUpdate);
        Assert.Equal("un échange de Pokémon", info.ServerChanges);

        // Copies de sécurité de chacun, avant (son Pokémon encore là) et après (celui reçu à sa place).
        Assert.Equal(64, Backup("sacha", "echange-avant").GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(120, Backup("sacha", "echange-apres").GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(120, Backup("ondine", "echange-avant").GetPartySlotAtIndex(0).Species);
        Assert.Equal(65, Backup("ondine", "echange-apres").GetPartySlotAtIndex(0).Species);

        Assert.Equal(new TradeStats(1, 1), await _trades.StatsAsync("sacha"));
        Assert.Equal(new TradeStats(1, 1), await _trades.StatsAsync("ondine"));
    }

    /// <summary>Fin des messages d'un échange réussi.</summary>
    private const string Download = "Télécharge cette sauvegarde (« Mes sauvegardes », ou « Récupérer » depuis ta 3DS) et remets-la dans ton jeu.";

    /// <summary>La copie de sécurité d'une sauvegarde (une seule par suffixe dans le test), relue.</summary>
    private SaveFile Backup(string owner, string suffix)
    {
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_db.BackupRoot, owner), $"*_stockee-{suffix}.sav"));
        Assert.True(SaveUtil.TryGetSaveFile(File.ReadAllBytes(file), out var sav, file));
        return sav!;
    }

    /// <summary>La sauvegarde <paramref name="data"/> avec un œuf (Évoli de <paramref name="ot"/>) dans la boîte 1, case <paramref name="slot"/>.</summary>
    internal static byte[] WithEgg(byte[] data, string ot, int slot, bool shiny = false)
    {
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
        var egg = SaveSessionTests.CreatePk5(133, 1, ot, 50 + slot);
        egg.IsEgg = true;
        if (shiny)
            egg.SetShiny();
        egg.RefreshChecksum();
        sav!.SetBoxSlotAtIndex(egg, 0, slot);
        return sav.Write().ToArray();
    }

    [Fact]
    public async Task Candidates_ShowWhereAndWhatEachPokemonIs_AnEggStaysAnEgg()
    {
        var data = Bw2("Sacha", 1, [25, 4], 64);
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
        var bob = SaveSessionTests.CreatePk5(7, 30, "Sacha", 20);
        bob.SetNickname("Bob");
        bob.RefreshChecksum();
        sav!.SetBoxSlotAtIndex(bob, 1, 3);
        var sachaSave = await Store("sacha", "b2.sav", WithEgg(sav.Write().ToArray(), "Sacha", 1, shiny: true));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [120]));

        var candidates = await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave);
        // Un œuf chromatique ne se montre pas comme tel : ni nom, ni espèce, ni niveau, ni éclat.
        Assert.Equal([
            ("Équipe 1", "Pikachu", "Pikachu", 30, false, false),
            ("Équipe 2", "Salamèche", "Salamèche", 30, false, false),
            ("Boîte 1, case 1", "Kadabra", "Kadabra", 30, false, false),
            ("Boîte 1, case 2", "Œuf", "", 0, true, false),
            ("Boîte 2, case 4", "Bob", "Carapuce", 30, false, false),
        ], candidates.Select(c => (c.Location, c.Name, c.SpeciesName, c.Level, c.IsEgg, c.IsShiny)));
    }

    [Fact]
    public async Task Trade_NamesNicknamesEggsAndAPartnerWithoutPseudo()
    {
        var data = Bw2("Sacha", 1, [25], 4);
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav));
        var bob = sav!.GetBoxSlotAtIndex(0, 0);
        bob.SetNickname("Bob");
        bob.RefreshChecksum();
        sav.SetBoxSlotAtIndex(bob, 0, 0);
        var sachaSave = await Store("sacha", "b2.sav", sav.Write().ToArray());
        var ondineSave = await Store("ondine", "b2.sav", WithEgg(Bw2("Ondine", 2, [120]), "Ondine", 0));
        await using (var db = _db.NewContext())
        {
            db.Users.Single(u => u.Id == "ondine").UserName = "ondine@exemple.fr"; // pas encore de pseudo
            await db.SaveChangesAsync();
        }
        var salameche = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 4);
        var egg = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.IsEgg);

        var outcome = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, salameche), new TradeSide("ondine", ondineSave, egg));

        Assert.Equal("Échange réussi : tu as reçu un œuf dans « Jeu de génération 5 — Sacha ». " + Download, outcome.FirstMessage);
        Assert.Equal("Échange réussi : tu as reçu Bob (Salamèche) dans « Jeu de génération 5 — Ondine ». " + Download, outcome.SecondMessage);
        Assert.Equal(("ton ami", "sacha"), (outcome.FirstShow!.Partner, outcome.SecondShow!.Partner));
    }

    [Fact]
    public async Task Trade_AnEggForAPartyPokemon_OnlyIfTheTeamKeepsAnother()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4)); // Pikachu seul dans l'équipe
        var ondineSave = await Store("ondine", "b2.sav", WithEgg(Bw2("Ondine", 2, [120]), "Ondine", 0));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var egg = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.IsEgg);

        var refused = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu), new TradeSide("ondine", ondineSave, egg));
        Assert.Equal(TradeOutcome.Failed("Une équipe garderait seulement des œufs : choisis un autre Pokémon."), refused);
        Assert.Equal(25, (await Read(sachaSave)).GetPartySlotAtIndex(0).Species);

        // Avec Salamèche dans l'équipe, Pikachu peut partir contre l'œuf.
        var withTwo = await Store("sacha", "w2.sav", Bw2("Regis", 3, [25, 4]));
        var otherPikachu = (await _trades.CandidatesAsync("sacha", withTwo, "ondine", ondineSave)).Single(c => c.Species == 25);
        var outcome = await _trades.ExecuteAsync(new TradeSide("sacha", withTwo, otherPikachu), new TradeSide("ondine", ondineSave, egg));
        Assert.True(outcome.Ok, outcome.FirstMessage);
        var after = await Read(withTwo);
        Assert.Equal((true, 4), (after.GetPartySlotAtIndex(0).IsEgg, (int)after.GetPartySlotAtIndex(1).Species));
    }

    [Fact]
    public async Task Trade_RefusesAnEmptySlot_OrASlotOutsideTheSave()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [120], 7));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var staryu = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 120);

        // Navigateur modifié : Ondine « donne » une case vide de sa boîte, avec l'empreinte de ce vide, ou une case qui n'existe pas.
        var ondine = await Read(ondineSave);
        var empty = staryu with { Slot = new TradeSlot(0, 5), Fingerprint = PokemonFingerprint.Of(ondine.GetBoxSlotAtIndex(0, 5)) };
        TradeSlot[] outside = [TradeSlot.Party(1), TradeSlot.Party(-1), new(ondine.BoxCount, 0), new(0, ondine.BoxSlotCount), new(0, -1)];
        foreach (var gives in outside.Select(slot => staryu with { Slot = slot }).Prepend(empty))
        {
            var refused = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu), new TradeSide("ondine", ondineSave, gives));
            Assert.Equal(TradeOutcome.Failed("Une des sauvegardes a changé depuis le choix (mise à jour, autre échange) : choisis de nouveau."), refused);
        }
        // Et du côté de celui qui demande l'échange : Sacha « donne » une case vide de sa boîte pour avoir le Stari.
        var sachaEmpty = pikachu with { Slot = new TradeSlot(0, 5), Fingerprint = PokemonFingerprint.Of((await Read(sachaSave)).GetBoxSlotAtIndex(0, 5)) };
        Assert.Equal(TradeOutcome.Failed("Une des sauvegardes a changé depuis le choix (mise à jour, autre échange) : choisis de nouveau."),
            await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, sachaEmpty), new TradeSide("ondine", ondineSave, staryu)));
        Assert.Equal(120, (await Read(ondineSave)).GetPartySlotAtIndex(0).Species); // le Stari n'est pas parti
        Assert.Equal(25, (await Read(sachaSave)).GetPartySlotAtIndex(0).Species); // Pikachu n'est pas parti
        Assert.Equal(new TradeStats(0, 0), await _trades.StatsAsync("sacha"));
    }

    [Fact]
    public async Task Trade_RefusesTheSaveOfAnotherAccount_OnTheFirstSide()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [120], 7));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var staryu = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 120);

        // Pierre envoie l'identifiant de la sauvegarde de Sacha comme si c'était la sienne.
        var refused = await _trades.ExecuteAsync(new TradeSide("pierre", sachaSave, pikachu), new TradeSide("ondine", ondineSave, staryu));
        Assert.Equal(TradeOutcome.Failed("Une des deux sauvegardes n'existe plus : l'échange est annulé.", retry: false), refused);
        Assert.Equal(25, (await Read(sachaSave)).GetPartySlotAtIndex(0).Species);
    }

    [Fact]
    public async Task Trade_SaveChangedElsewhereMeanwhile_NothingWritten()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [120], 7));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var staryu = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 120);

        var trades = _db.Trades(new InventoryServiceTests.BumpSaveVersionBeforeWrite());
        var refused = await trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu), new TradeSide("ondine", ondineSave, staryu));

        Assert.Equal(TradeOutcome.Failed("Une des sauvegardes vient d'être modifiée ailleurs : choisis de nouveau."), refused);
        Assert.Equal(25, (await Read(sachaSave)).GetPartySlotAtIndex(0).Species);
        Assert.Equal(120, (await Read(ondineSave)).GetPartySlotAtIndex(0).Species);
        Assert.Equal(new TradeStats(0, 0), await _trades.StatsAsync("sacha"));
        Assert.Empty(Directory.GetFiles(_db.BackupRoot, "*echange-apres*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Stats_CountTradesAndDistinctPartners_OfThisPlayerOnly()
    {
        await using (var db = _db.NewContext())
        {
            db.TradeRecords.AddRange(
                new TradeRecord { FirstId = "sacha", SecondId = "ondine", FirstGave = 25, SecondGave = 120 },
                new TradeRecord { FirstId = "sacha", SecondId = "pierre", FirstGave = 4, SecondGave = 74 },
                new TradeRecord { FirstId = "ondine", SecondId = "sacha", FirstGave = 7, SecondGave = 1 },
                new TradeRecord { FirstId = "ondine", SecondId = "pierre", FirstGave = 54, SecondGave = 95 });
            await db.SaveChangesAsync();
        }

        Assert.Equal(new TradeStats(3, 2), await _trades.StatsAsync("sacha"));
        Assert.Equal(new TradeStats(3, 2), await _trades.StatsAsync("ondine"));
        Assert.Equal(new TradeStats(2, 2), await _trades.StatsAsync("pierre"));
    }

    [Fact]
    public async Task Trade_RefusesAPokemonReplaced_UnderTheSameIdentity()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133], 7));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var eevee = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 133);

        // Après le choix d'Ondine, Sacha met à jour sa sauvegarde : un Magicarpe à la place de Pikachu, avec ses PID et ID.
        var sav = await Read(sachaSave);
        var magikarp = sav.GetPartySlotAtIndex(0);
        magikarp.Species = 129;
        magikarp.RefreshChecksum();
        sav.SetPartySlotAtIndex(magikarp, 0);
        await using (var db = _db.NewContext())
        {
            var save = await db.StoredSaves.SingleAsync(s => s.Id == sachaSave);
            save.Data = sav.Write().ToArray();
            await db.SaveChangesAsync();
        }

        var swapped = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu), new TradeSide("ondine", ondineSave, eevee));
        Assert.Equal(TradeOutcome.Failed("Une des sauvegardes a changé depuis le choix (mise à jour, autre échange) : choisis de nouveau."), swapped);
        Assert.Equal(133, (await Read(ondineSave)).GetPartySlotAtIndex(0).Species); // Ondine garde Évoli
    }

    [Fact]
    public async Task Card_ShowsTheChosenPokemon_AsItIsInItsSave()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133], 7));
        var offered = await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave);
        var squirtle = offered.Single(c => c.Species == 7);

        // Double clic de Sacha sur la Carapuce d'Ondine : sa fiche, lue dans la boîte 1 de sa sauvegarde
        var card = await _trades.CardAsync("ondine", ondineSave, "sacha", sachaSave, squirtle);
        Assert.NotNull(card);
        Assert.Equal((7, "Carapuce", 30, "Ludo", "12345"), (card.Species, card.SpeciesName, card.Level, card.OriginalTrainer, card.TrainerId));
        Assert.Equal(133, (await _trades.CardAsync("ondine", ondineSave, "sacha", sachaSave, offered.Single(c => c.Species == 133)))!.Species);
    }

    [Fact]
    public async Task Card_Refused_WhenThePokemonChanged_OrTheSavesCannotTradeAnymore()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133], 7));
        var eevee = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 133);

        Assert.Null(await _trades.CardAsync("ondine", ondineSave, "sacha", sachaSave, eevee with { Fingerprint = "autre" })); // changé depuis la liste
        Assert.Null(await _trades.CardAsync("ondine", ondineSave, "sacha", sachaSave, eevee with { Slot = new TradeSlot(0, 5) })); // case vide
        Assert.Null(await _trades.CardAsync("sacha", ondineSave, "sacha", sachaSave, eevee)); // sauvegarde d'un autre compte
        Assert.Null(await _trades.CardAsync("ondine", ondineSave, "sacha", 999, eevee)); // sauvegarde supprimée
    }

    [Fact]
    public async Task Candidates_DoNotShowWhatIsInAnEgg()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var sav = new SAV5B2W2 { OT = "Ondine", TID16 = 2, SID16 = 1, PlayedHours = 10 };
        var egg = SaveSessionTests.CreatePk5(147, 1, "Ondine", 9);
        egg.IsEgg = true;
        egg.SetIsShiny(true);
        egg.RefreshChecksum();
        sav.SetPartySlotAtIndex(SaveSessionTests.CreatePk5(133, 30, "Ondine", 8), 0);
        sav.SetPartySlotAtIndex(egg, 1);
        var ondineSave = await Store("ondine", "b2.sav", sav.Write().ToArray());

        // Sacha choisit parmi les Pokémon d'Ondine : l'œuf ne dit ni son espèce (Minidraco), ni s'il est chromatique.
        var shown = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.IsEgg);
        Assert.Equal(("Œuf", "", false, PokemonSprites.EggUrl), (shown.Name, shown.SpeciesName, shown.IsShiny, shown.SpriteUrl));
    }

    [Fact]
    public async Task Trade_RefusesAPokemonThatChanged_OrAMissingSave()
    {
        var sachaSave = await Store("sacha", "b2.sav", Bw2("Sacha", 1, [25], 4));
        var ondineSave = await Store("ondine", "b2.sav", Bw2("Ondine", 2, [133], 7));
        var pikachu = (await _trades.CandidatesAsync("sacha", sachaSave, "ondine", ondineSave)).Single(c => c.Species == 25);
        var eevee = (await _trades.CandidatesAsync("ondine", ondineSave, "sacha", sachaSave)).Single(c => c.Species == 133);

        // Empreinte d'un autre Pokémon : la sauvegarde a changé depuis le choix.
        var stale = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu with { Fingerprint = "autre" }), new TradeSide("ondine", ondineSave, eevee));
        Assert.False(stale.Ok);
        Assert.True(stale.Retry);
        Assert.Equal(new TradeStats(0, 0), await _trades.StatsAsync("sacha"));
        Assert.Equal(25, (await Read(sachaSave)).GetPartySlotAtIndex(0).Species); // rien n'a bougé

        var missing = await _trades.ExecuteAsync(new TradeSide("sacha", sachaSave, pikachu), new TradeSide("ondine", 999, eevee));
        Assert.False(missing.Ok);
        Assert.False(missing.Retry);
    }

    [Theory]
    [InlineData(95, 233, 0, 208, true)]   // Onix + Peau Métal → Steelix, objet consommé
    [InlineData(95, 0, 0, null, false)]    // Onix sans objet : rien
    [InlineData(64, 229, 0, null, false)]  // Kadabra + Pierre Stase : rien
    [InlineData(64, 0, 0, 65, false)]      // Kadabra → Alakazam
    [InlineData(588, 0, 616, 589, false)]  // Carabing contre Escargaume → Lançargot
    [InlineData(588, 0, 25, null, false)]  // Carabing contre autre chose : rien
    [InlineData(616, 0, 588, 617, false)]  // Escargaume contre Carabing → Limaspeed
    [InlineData(616, 0, 616, null, false)] // Escargaume contre Escargaume : rien
    public void EvolveByTrade_FollowsTheGameRules(ushort species, int item, ushort partner, int? expected, bool itemUsed)
    {
        var pk = SaveSessionTests.CreatePk5(species, 30);
        pk.HeldItem = item;
        Assert.Equal(expected, (int?)TradeService.EvolveByTrade(pk, partner));
        if (expected is { } evolved)
        {
            Assert.Equal(evolved, pk.Species);
            Assert.Equal(itemUsed ? 0 : item, pk.HeldItem);
            Assert.Equal(new PokemonInfo().Describe(pk).SpeciesName, pk.Nickname); // sans surnom : le nom de la nouvelle espèce
        }
    }

    [Fact]
    public void EvolveByTrade_GivesTheTalentAndStatsOfTheNewSpecies()
    {
        // Hypocéan (Point Poison, 1er talent) + Écaille Draco → Hyporoi, avec son 1er talent (Glissade) et ses stats.
        var pk = SaveSessionTests.CreatePk5(117, 30);
        pk.HeldItem = 235;
        pk.SetNickname("Bulle");

        Assert.Equal((ushort)230, TradeService.EvolveByTrade(pk, 25));
        Assert.Equal((230, 0, (int)Ability.SwiftSwim, "Bulle"), (pk.Species, pk.HeldItem, pk.Ability, pk.Nickname)); // surnom gardé
        var expected = pk.Clone();
        expected.ResetPartyStats();
        Assert.True(pk.Stat_HPMax > 0);
        Assert.Equal((expected.Stat_HPMax, expected.Stat_ATK, expected.Stat_SPA), (pk.Stat_HPMax, pk.Stat_ATK, pk.Stat_SPA));
    }
}
