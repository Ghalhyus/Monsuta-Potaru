using System.Globalization;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// GTS (<see cref="GtsService"/>) : dépôt depuis une sauvegarde ou le stockage interne, recherche, échange (évolutions,
/// familles de jeux, critères revérifiés), boîte de réception (annulation, expiration, sauvegarde supprimée, récupération).
/// </summary>
public sealed class GtsServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine", "pierre");
    private readonly GtsEvents _events = new();
    private readonly GtsService _gts;
    private readonly StoredSaveService _saves;
    private readonly List<string> _notified = [];

    private const ushort Pikachu = 25, Charmander = 4, Kadabra = 64, Alakazam = 65, Machoke = 67, Machamp = 68, Staryu = 120,
        Chikorita = 152, Genesect = 649;

    private const string DownloadAdvice = "Télécharge cette sauvegarde (« Mes sauvegardes », ou « Récupérer » depuis ta 3DS) et remets-la dans ton jeu.";

    public GtsServiceTests()
    {
        _gts = _db.Gts(_events);
        _saves = _db.StoredSaves();
        _events.InboxChanged += _notified.Add;
        using var db = _db.NewContext();
        foreach (var user in db.Users)
            user.UserName = user.Id; // pseudo affiché sur les offres
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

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
        Assert.True(SaveUtil.TryGetSaveFile(save.Data.ToArray(), out var sav, save.FileName));
        return sav!;
    }

    /// <summary>Identifiant dans la collection du Pokémon de cette espèce (d'une sauvegarde, ou du stockage interne).</summary>
    private int BankId(string owner, ushort species, int? saveId = null)
    {
        using var db = _db.NewContext();
        return db.BankPokemon.Single(p => p.OwnerId == owner && p.Species == species && p.StoredSaveId == saveId).Id;
    }

    /// <summary>Met ce Pokémon (Noire 2) dans le stockage interne.</summary>
    private int AddToBank(string owner, ushort species, byte level = 30, int index = 50, bool egg = false)
    {
        var pk = SaveSessionTests.CreatePk5(species, level, owner, index);
        pk.IsEgg = egg;
        return AddToBank(owner, pk);
    }

    private int AddToBank(string owner, PKM pk)
    {
        using var db = _db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), pk, owner, DateTime.UtcNow);
        db.BankPokemon.Add(entry);
        db.SaveChanges();
        return entry.Id;
    }

    /// <summary>La copie de sécurité d'une sauvegarde (une seule opération par suffixe dans le test), relue.</summary>
    private SaveFile Backup(string owner, string suffix)
    {
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_db.BackupRoot, owner), $"*_stockee-{suffix}.sav"));
        Assert.True(SaveUtil.TryGetSaveFile(File.ReadAllBytes(file), out var sav, file));
        return sav!;
    }

    private void HideProfile(string userId)
    {
        using var db = _db.NewContext();
        db.Users.Single(u => u.Id == userId).Audience = ProfileAudience.Nobody;
        db.SaveChanges();
    }

    private List<GtsPokemon> Rows()
    {
        using var db = _db.NewContext();
        return db.GtsPokemon.AsNoTracking().OrderBy(g => g.Id).ToList();
    }

    [Fact]
    public async Task Deposit_FromASave_LeavesTheSave_MarksIt_AndStaysInTheAccount()
    {
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra));
        var kadabra = BankId("sacha", Kadabra, save);
        var usage = await _db.Bank().GetUsageAsync("sacha");

        var choice = await _gts.DepositChoiceAsync("sacha", kadabra);
        Assert.NotNull(choice);
        Assert.Null(choice.Problem);
        Assert.True(choice.FromSave);
        Assert.Equal("Noire, Blanche, Noire 2, Blanche 2", choice.Games);
        Assert.DoesNotContain(choice.Species, s => s.Id > 649); // espèces de la 5e génération au plus
        Assert.Equal(["Abo", "Abra", "Absol"], choice.Species.Take(3).Select(s => s.Name)); // ordre alphabétique

        var result = await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(Machoke, 20, 40)]);
        Assert.True(result.Ok, result.Message);
        var expires = Assert.Single(Rows()).ExpiresAt.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal($"Kadabra est sur la GTS jusqu'au {expires}, contre Machopeur, N.20 à 40. Il a quitté « Jeu de génération 5 — Sacha ». {DownloadAdvice}",
            result.Message);

        Assert.Equal(0, (await Read(save)).GetBoxSlotAtIndex(0, 0).Species); // la case est vide
        Assert.Equal(Kadabra, Backup("sacha", "gts-avant").GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(0, Backup("sacha", "gts-apres").GetBoxSlotAtIndex(0, 0).Species);
        var info = (await _saves.ListAsync("sacha")).Single();
        Assert.True(info.MustDownloadBeforeUpdate);
        Assert.Equal("un passage par la GTS", info.ServerChanges);
        Assert.Equal(usage, await _db.Bank().GetUsageAsync("sacha")); // il garde sa place dans la collection

        var offer = Assert.Single(await _gts.MyOffersAsync("sacha"));
        Assert.Equal("Kadabra", offer.Pokemon.Name);
        Assert.Equal("Machopeur, N.20 à 40", Assert.Single(offer.Wishes).Text);
        Assert.Equal("Jeu de génération 5 — Sacha", offer.Origin);
        Assert.False(offer.Owned); // sa propre offre : jamais « tu as ce Pokémon »
        Assert.Equal(GtsStatus.Offered, Assert.Single(Rows()).Status);

        // Une vieille copie de la sauvegarde (avec le Kadabra) est refusée : il est encore au compte, sur la GTS.
        var refused = await _saves.UpdateAsync("sacha", save, "b2.sav", SaveSessionTests.AddOneHourOfPlay(TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra)));
        Assert.False(refused.Ok);
    }

    [Fact]
    public async Task Deposit_ACopyOfAPokemonOnTheGts_IsRefusedAsADuplicate()
    {
        var bank = AddToBank("sacha", Kadabra);
        Assert.True((await _gts.DepositAsync("sacha", bank, [new GtsWanted(Machoke)])).Ok);
        using (var db = _db.NewContext())
            Assert.False(db.BankPokemon.Any(p => p.Id == bank)); // il a quitté le stockage interne

        // La sauvegarde d'où il venait, envoyée de nouveau : doublon (GTS).
        var sav = new SAV5B2W2 { OT = "sacha", TID16 = 12345, SID16 = 0, PlayedHours = 10 };
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(Kadabra, 30, "sacha", 50), 0, 0);
        var result = await _saves.AddAsync("sacha", "vieille.sav", sav.Write().ToArray());
        Assert.False(result.Ok);
        Assert.Contains("Kadabra N.30 (GTS)", result.Message);
    }

    [Fact]
    public async Task Deposit_Refusals()
    {
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Charmander, Kadabra, Staryu, Machoke, 1, 7));
        // Les offres d'Ondine ne comptent pas dans les cinq de Sacha.
        for (int i = 0; i < GtsService.MaxOffers; i++)
            Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Pikachu, 30, 100 + i), [new GtsWanted(Kadabra)])).Ok);

        // Le dernier Pokémon de l'équipe ne la quitte pas.
        Assert.Equal(new GtsResult(false, "C'est le dernier Pokémon (hors œufs) de l'équipe : il ne peut pas la quitter."),
            await _gts.DepositAsync("sacha", BankId("sacha", Pikachu, save), [new GtsWanted(Machoke)]));

        // Une espèce que le jeu ne connaît pas, un sexe que l'espèce n'a pas.
        var kadabra = BankId("sacha", Kadabra, save);
        var unknown = await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(900)]);
        Assert.False(unknown.Ok);
        Assert.EndsWith(" n'existe pas dans le jeu de ce Pokémon : choisis-en un autre.", unknown.Message);
        Assert.Equal(new GtsResult(false, "Stari n'a pas de sexe : choisis « Peu importe »."),
            await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(Staryu, Gender: 1)]));
        Assert.Equal(new GtsResult(false, "Tauros est toujours mâle."), await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(128, Gender: 1)]));
        Assert.Equal(new GtsResult(false, "Leveinard est toujours femelle."), await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(113, Gender: 0)]));
        var male = await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(Machoke, Gender: 1)]);
        Assert.True(male.Ok, male.Message); // Machopeur peut être femelle

        // Cinq offres au plus (la sauvegarde a été modifiée par le dépôt : on la relit à chaque fois).
        foreach (var species in new ushort[] { Charmander, Staryu, Machoke, 1 })
            Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", species, save), [new GtsWanted(Pikachu)])).Ok);
        Assert.Equal(new GtsResult(false, "Tu as déjà 5 offres sur la GTS : annule-en une, ou attends qu'elle se termine."),
            await _gts.DepositAsync("sacha", BankId("sacha", 7, save), [new GtsWanted(Pikachu)]));
        // Les plus récentes d'abord.
        Assert.Equal(new ushort[] { 1, Machoke, Staryu, Charmander, Kadabra }, (await _gts.MyOffersAsync("sacha")).Select(o => o.Pokemon.Species));
    }

    [Fact]
    public async Task Deposit_UpToThreeWishes_NeverTwiceTheSame()
    {
        var kadabra = AddToBank("sacha", Kadabra, 30, 1);
        Assert.Equal(new GtsResult(false, "Choisis le Pokémon que tu demandes en échange."), await _gts.DepositAsync("sacha", kadabra, []));
        Assert.Equal(new GtsResult(false, "Tu peux demander 3 Pokémon au plus."),
            await _gts.DepositAsync("sacha", kadabra, [new(Pikachu), new(Machoke), new(Staryu), new(Charmander)]));
        Assert.Equal(new GtsResult(false, "Deux de tes demandes sont identiques : change ou retire l'une d'elles."),
            await _gts.DepositAsync("sacha", kadabra, [new(Machoke, 20, 40), new(Pikachu), new(Machoke, 20, 40)]));
        // Chaque demande est vérifiée, pas seulement la première.
        Assert.Equal(new GtsResult(false, "Stari n'a pas de sexe : choisis « Peu importe »."),
            await _gts.DepositAsync("sacha", kadabra, [new(Pikachu), new(Staryu, Gender: 1)]));
        Assert.Empty(Rows());

        // La même espèce deux fois, avec d'autres critères : permis ; les demandes gardent leur ordre.
        var result = await _gts.DepositAsync("sacha", kadabra, [new(Machoke, 20, 40), new(Machoke, Shiny: true), new(Staryu)]);
        var expires = Assert.Single(Rows()).ExpiresAt.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal(new GtsResult(true,
            $"Kadabra est sur la GTS jusqu'au {expires}, contre « Machopeur, N.20 à 40 », « Machopeur, chromatique » ou « Stari »."), result);
        var offer = Assert.Single(await _gts.MyOffersAsync("sacha"));
        Assert.Equal(["Machopeur, N.20 à 40", "Machopeur, chromatique", "Stari"], offer.Wishes.Select(w => w.Text));
        Assert.Contains("/120", offer.Wishes[2].SpriteUrl);
    }

    [Fact]
    public async Task Accept_APokemonForAnyOfTheWishes()
    {
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Kadabra, 30, 1),
            [new(Machoke, 20, 40), new(Pikachu, Shiny: true), new(Staryu)])).Ok);
        var offerId = Rows().Single().Id;
        AddToBank("pierre", Staryu, 30, 2); // celui de Pierre ne compte pas pour Sacha
        var plain = AddToBank("sacha", Pikachu, 30, 3); // pas chromatique : ne répond à aucune demande
        Assert.False(Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: false)).Owned);
        Assert.Empty(await _gts.CandidatesAsync("sacha", offerId));

        // Un Stari répond à la troisième demande : l'offre est « à lui », seul ce Pokémon est proposé.
        var staryu = AddToBank("sacha", Staryu, 30, 4);
        Assert.True(Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true)).Owned);
        Assert.Equal([staryu], (await _gts.CandidatesAsync("sacha", offerId)).Select(c => c.BankId));

        // Le Pikachu, choisi quand même (identifiant venu du navigateur) : refusé, avec toutes les demandes.
        Assert.Equal(new GtsResult(false, "Ce Pokémon ne répond pas à la demande de l'offre (« Machopeur, N.20 à 40 », « Pikachu, chromatique » ou « Stari »)."),
            await _gts.AcceptAsync("sacha", offerId, plain));
        var accepted = await _gts.AcceptAsync("sacha", offerId, staryu);
        Assert.True(accepted.Ok, accepted.Message);
        Assert.Equal("Échange avec sacha : tu as reçu Stari contre ton Kadabra.", Assert.Single(await _gts.InboxAsync("ondine")).Note);
    }

    [Fact]
    public async Task Deposit_FromInternalStorage_TakesOnlyThatPokemon()
    {
        var kadabra = AddToBank("sacha", Kadabra, 30, 1);
        var staryu = AddToBank("sacha", Staryu, 30, 2);
        var hers = AddToBank("ondine", Kadabra, 30, 3);
        var egg = AddToBank("sacha", Pikachu, 1, 4, egg: true);

        var choice = await _gts.DepositChoiceAsync("sacha", kadabra);
        Assert.NotNull(choice);
        Assert.Equal((GtsService.InternalStorage, false, (string?)null, "Noire, Blanche, Noire 2, Blanche 2"),
            (choice.Origin, choice.FromSave, choice.Problem, choice.Games));
        Assert.Equal(Genesect, choice.Species.Max(s => s.Id)); // les espèces de son format (5e génération)
        Assert.Null(await _gts.DepositChoiceAsync("sacha", hers)); // pas le sien

        // Le Pokémon d'un autre compte (identifiant venu du navigateur), un œuf : refusés.
        Assert.Equal(new GtsResult(false, "Ce Pokémon n'est plus dans ta collection : recharge la page."),
            await _gts.DepositAsync("sacha", hers, [new GtsWanted(Machoke)]));
        Assert.Equal(new GtsResult(false, "Un œuf ne peut pas aller sur la GTS."), await _gts.DepositAsync("sacha", egg, [new GtsWanted(Machoke)]));

        // Genesect, dernière espèce de la 5e génération, peut être demandé.
        var result = await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(Genesect)]);
        var expires = Assert.Single(Rows()).ExpiresAt.ToLocalTime().ToString("dd/MM/yyyy", CultureInfo.GetCultureInfo("fr-FR"));
        Assert.Equal(new GtsResult(true, $"Kadabra est sur la GTS jusqu'au {expires}, contre Genesect."), result);
        using var db = _db.NewContext();
        Assert.Equal([staryu, hers, egg], db.BankPokemon.OrderBy(p => p.Id).Select(p => p.Id)); // seul le Kadabra est parti
    }

    [Fact]
    public async Task Deposit_APokemonMovedInItsSave_IsRefused()
    {
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra, Machoke));
        var kadabra = BankId("sacha", Kadabra, save);
        // Le Kadabra et le Machopeur échangent leurs cases sans que « Ma collection » soit relue (autre onglet...).
        await using (var db = _db.NewContext())
        {
            var stored = await db.StoredSaves.SingleAsync(s => s.Id == save);
            Assert.True(SaveUtil.TryGetSaveFile(stored.Data.ToArray(), out var sav, stored.FileName));
            var (first, second) = (sav!.GetBoxSlotAtIndex(0, 0), sav.GetBoxSlotAtIndex(0, 1));
            sav.SetBoxSlotAtIndex(second, 0, 0);
            sav.SetBoxSlotAtIndex(first, 0, 1);
            stored.Data = sav.Write().ToArray();
            await db.SaveChangesAsync();
        }
        Assert.Equal(new GtsResult(false, "Ce Pokémon a changé de place dans sa sauvegarde : recharge la page."),
            await _gts.DepositAsync("sacha", kadabra, [new GtsWanted(Pikachu)]));
        Assert.Empty(Rows());
    }

    [Fact]
    public async Task Deposit_FromTheParty_LeavesAPokemonThatIsNotAnEgg()
    {
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu, Kadabra, Machoke]));
        Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", Kadabra, save), [new GtsWanted(Pikachu)])).Ok);
        Assert.Equal([Pikachu, Machoke], (await Read(save)).PartyData.Select(p => p.Species)); // l'équipe se resserre

        // Avec seulement un œuf à côté, il est le dernier.
        var sav = new SAV5B2W2 { OT = "Ondine", TID16 = 2, SID16 = 1, PlayedHours = 10 };
        var egg = SaveSessionTests.CreatePk5(Pikachu, 1, "Ondine", 0);
        egg.IsEgg = true;
        sav.SetPartySlotAtIndex(egg, 0);
        sav.SetPartySlotAtIndex(SaveSessionTests.CreatePk5(Kadabra, 30, "Ondine", 1), 1);
        var hers = await Store("ondine", "b2.sav", sav.Write().ToArray());
        Assert.Equal(new GtsResult(false, "C'est le dernier Pokémon (hors œufs) de l'équipe : il ne peut pas la quitter."),
            await _gts.DepositAsync("ondine", BankId("ondine", Kadabra, hers), [new GtsWanted(Pikachu)]));
    }

    [Fact]
    public void PickProblem_GraysEggsAndSpecialPlaces()
    {
        BankListItem Item(bool egg, int? save, string? location) => new(1, 25, "Pikachu", "Pikachu", 5, false, egg, true, save, "", location);
        Assert.Null(GtsService.PickProblem(Item(false, null, null)));
        Assert.Null(GtsService.PickProblem(Item(false, 3, "Équipe 2")));
        Assert.Null(GtsService.PickProblem(Item(false, 3, "Ma boîte, case 12")));
        Assert.Contains("œuf", GtsService.PickProblem(Item(true, null, null)));
        Assert.Contains("ni dans l'équipe ni dans les boîtes", GtsService.PickProblem(Item(false, 3, "Pension 1")));
    }

    [Fact]
    public async Task Search_FiltersOthersOffers_ShowsWhoAndWhetherIOwnTheWantedPokemon()
    {
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Kadabra, 30, 1), [new GtsWanted(Machoke, 20, 40)])).Ok);
        Assert.True((await _gts.DepositAsync("pierre", AddToBank("pierre", Kadabra, 50, 2), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Kadabra, 30, 3), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Staryu, 10, 4), [new GtsWanted(Pikachu)])).Ok);
        HideProfile("pierre");

        // Jamais les siennes ; les plus récentes d'abord ; sans pseudo pour un profil caché.
        var all = await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: false);
        Assert.Equal(new (ushort, string?)[] { (Staryu, "ondine"), (Kadabra, null), (Kadabra, "ondine") }, all.Select(o => (o.Pokemon.Species, o.Pseudo)));
        Assert.Equal(50, Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(Kadabra, MinLevel: 50), onlyOwned: false)).Pokemon.Level);
        Assert.Equal(30, Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(Kadabra, MaxLevel: 30), onlyOwned: false)).Pokemon.Level);
        Assert.Empty(await _gts.SearchAsync("sacha", new GtsWanted(Kadabra, Shiny: true), onlyOwned: false));
        Assert.All(all, o => Assert.False(o.Owned));
        AddToBank("pierre", Machoke, 30, 6); // celui de Pierre ne compte pas pour Sacha
        Assert.Empty(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true));

        // Une offre seule, comme la recherche la montre : null pour la sienne ou une inconnue.
        var hersKadabra = all[2];
        var one = await _gts.OfferAsync("sacha", hersKadabra.Id);
        Assert.Equal((hersKadabra.Id, "ondine", false), (one!.Id, one.Pseudo, one.Owned));
        Assert.Null((await _gts.OfferAsync("sacha", all[1].Id))!.Pseudo);
        Assert.Null(await _gts.OfferAsync("ondine", hersKadabra.Id));
        Assert.Null(await _gts.OfferAsync("sacha", Rows().Max(r => r.Id) + 1));

        // Un Machopeur N.30 de 5e génération répond à l'offre d'Ondine ; un Pikachu de 4e génération à aucune (jeux de 5e).
        AddToBank("sacha", Machoke, 30, 5);
        using (var db = _db.NewContext())
        {
            var pk = new PK4 { Species = Pikachu, CurrentLevel = 10, OriginalTrainerName = "sacha", PID = 99 };
            db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), pk, "sacha", DateTime.UtcNow));
            db.SaveChanges();
        }
        var owned = await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true);
        var only = Assert.Single(owned);
        Assert.Equal("ondine", only.Pseudo);
        Assert.True(only.Owned);
        Assert.Equal("Machopeur, N.20 à 40", Assert.Single(only.Wishes).Text);
        Assert.True((await _gts.OfferAsync("sacha", hersKadabra.Id))!.Owned);
    }

    [Fact]
    public async Task GameBoy_AJapanesePokemon_CannotAnswerAnInternationalOffer()
    {
        static PK2 Gen2(ushort species, bool japanese)
        {
            var pk = new PK2(japanese) { Species = species, TID16 = 1 };
            pk.CurrentLevel = 10;
            return pk;
        }
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Gen2(Chikorita, false)), [new GtsWanted(Pikachu)])).Ok);
        var offerId = Rows().Single().Id;

        // Les Pikachu japonais (région lue dans leurs octets, 1re et 2e générations) ne peuvent pas échanger avec
        // l'international : grisés, pas « à toi ».
        var japanese = AddToBank("sacha", Gen2(Pikachu, true));
        var red = new PK1(true) { Species = Pikachu, TID16 = 1 };
        red.CurrentLevel = 10;
        var japaneseRed = AddToBank("sacha", red);
        Assert.Empty(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true));
        var grayed = await _gts.CandidatesAsync("sacha", offerId);
        Assert.Equal([japanese, japaneseRed], grayed.Select(c => c.BankId).Order());
        Assert.All(grayed, c => Assert.Equal("Ce Pokémon ne peut pas échanger avec les jeux de l'offre (Or, Argent, Cristal (et Rouge, Bleu, Jaune)).", c.Problem));

        AddToBank("sacha", Gen2(Pikachu, false));
        Assert.True(Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true)).Owned);
    }

    [Fact]
    public async Task Accept_FromASave_SwapsBothWays_EvolvesBoth_AndCountsInStats()
    {
        var hers = await Store("ondine", "b2.sav", TradeServiceTests.Bw2("Ondine", 2, [Pikachu], Kadabra));
        Assert.True((await _gts.DepositAsync("ondine", BankId("ondine", Kadabra, hers), [new GtsWanted(Machoke, 20, 40)])).Ok);
        var mine = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu, Machoke]));
        Assert.True((await _gts.DepositAsync("pierre", AddToBank("pierre", Staryu, 30, 9), [new GtsWanted(Pikachu)])).Ok);
        var offer = Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(Kadabra), onlyOwned: true));
        _notified.Clear();

        var candidate = Assert.Single(await _gts.CandidatesAsync("sacha", offer.Id));
        Assert.Null(candidate.Problem);
        Assert.Equal("Jeu de génération 5 — Sacha · Équipe 2", candidate.Origin);

        var preview = await _gts.PreviewAsync("sacha", offer.Id, candidate.BankId);
        Assert.Null(preview.Problem);
        Assert.Equal("Kadabra évoluera en Alakazam en arrivant dans « Jeu de génération 5 — Sacha ».", preview.ReceivedEvolution);
        Assert.Equal("Machopeur évoluera en Mackogneur en arrivant chez l'autre joueur.", preview.GivenEvolution);

        var result = await _gts.AcceptAsync("sacha", offer.Id, candidate.BankId);
        Assert.True(result.Ok, result.Message);
        Assert.Equal($"Échange réussi : tu as reçu Kadabra, qui a évolué en Alakazam dans « Jeu de génération 5 — Sacha ». {DownloadAdvice}", result.Message);
        // Animation de Sacha : son Machopeur part chez Ondine, le Kadabra arrive et évolue.
        var show = result.Show!;
        Assert.Equal(("ondine", "Machopeur", "Kadabra"), (show.Partner, show.Sent.Nickname, show.Received.Nickname));
        Assert.Equal("Alakazam", Assert.Single(show.Evolutions).EvolvedSpecies);

        Assert.Equal(Alakazam, (await Read(mine)).GetPartySlotAtIndex(1).Species); // à la place du Machopeur
        Assert.Equal(Machoke, Backup("sacha", "echange-avant").GetPartySlotAtIndex(1).Species);
        Assert.Equal(Alakazam, Backup("sacha", "echange-apres").GetPartySlotAtIndex(1).Species);
        var mineInfo = (await _saves.ListAsync("sacha")).Single();
        Assert.True(mineInfo.MustDownloadBeforeUpdate);
        Assert.True(mineInfo.PokemonTradedOnServer);
        Assert.Single(await _gts.MyOffersAsync("pierre")); // l'offre de Pierre reste en ligne
        Assert.Equal(0, await _gts.InboxCountAsync("sacha"));
        var inbox = Assert.Single(await _gts.InboxAsync("ondine"));
        Assert.Equal(GtsStatus.Received, inbox.Status);
        Assert.Equal(Machamp, inbox.Pokemon.Species);
        Assert.Equal("Échange avec sacha : tu as reçu Machopeur, qui a évolué en Mackogneur contre ton Kadabra.", inbox.Note);
        Assert.Equal(["ondine"], _notified);
        Assert.Equal(1, await _gts.InboxCountAsync("ondine"));
        Assert.Empty(await _gts.MyOffersAsync("ondine"));
        Assert.Equal(new TradeStats(1, 1), await _db.Trades().StatsAsync("ondine"));

        // L'offre n'est plus là : un second échange est refusé.
        var again = await _gts.AcceptAsync("pierre", offer.Id, AddToBank("pierre", Machoke));
        Assert.False(again.Ok);
        Assert.Contains("n'est plus disponible", again.Message);

        // Ondine voit l'échange en récupérant le Pokémon : son Kadabra part, le Machopeur arrive et évolue.
        var retrieved = await _gts.RetrieveAsync("ondine", inbox.Id, null);
        Assert.True(retrieved.Ok, retrieved.Message);
        var herShow = retrieved.Show!;
        Assert.Equal(("sacha", "Kadabra", "Machopeur"), (herShow.Partner, herShow.Sent.Nickname, herShow.Received.Nickname));
        Assert.Equal("Mackogneur", Assert.Single(herShow.Evolutions).EvolvedSpecies);
        Assert.EndsWith("/68.png", herShow.Received.EvolvedSpriteUrl);
    }

    [Fact]
    public async Task Accept_FromInternalStorage_KeepsBothFormats()
    {
        var bob = SaveSessionTests.CreatePk5(Staryu, 30, "ondine", 1);
        bob.SetNickname("Bob");
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", bob), [new GtsWanted(Pikachu)])).Ok);
        var pikachu = AddToBank("sacha", Pikachu, 30, 2);
        AddToBank("sacha", Charmander, 30, 3);
        var offer = Assert.Single(await _gts.SearchAsync("sacha", new GtsWanted(null), onlyOwned: true));
        HideProfile("sacha");

        Assert.Equal(new GtsPreview(null, null, null, "ton stockage interne"), await _gts.PreviewAsync("sacha", offer.Id, pikachu));
        var result = await _gts.AcceptAsync("sacha", offer.Id, pikachu);
        Assert.Equal("Échange réussi : tu as reçu Bob (Stari) dans ton stockage interne.", result.Message); // surnommé
        Assert.True(result.Ok);
        using (var db = _db.NewContext())
            Assert.Equal([Charmander, Staryu], db.BankPokemon.Where(p => p.OwnerId == "sacha").Select(p => p.Species).OrderBy(s => s));

        // Ondine ne voit pas le pseudo de Sacha (profil caché), ni d'évolution.
        var inbox = Assert.Single(await _gts.InboxAsync("ondine"));
        Assert.Equal(Pikachu, inbox.Pokemon.Species);
        Assert.Equal("Échange avec un dresseur : tu as reçu Pikachu contre ton Bob.", inbox.Note);
        Assert.Equal("un dresseur", (await _gts.RetrieveAsync("ondine", inbox.Id, null)).Show!.Partner);
    }

    [Fact]
    public async Task Accept_RechecksTheWantedPokemonAndTheGames()
    {
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Kadabra, 30, 1), [new GtsWanted(Machoke, 20, 40)])).Ok);
        var offerId = Rows().Single().Id;

        // Trop haut : pas dans la liste, et refusé si l'identifiant vient du navigateur.
        var tooHigh = AddToBank("sacha", Machoke, 50, 2);
        Assert.Empty(await _gts.CandidatesAsync("sacha", offerId));
        var refused = await _gts.AcceptAsync("sacha", offerId, tooHigh);
        Assert.False(refused.Ok);
        Assert.Contains("ne répond pas à la demande", refused.Message);

        // Un Machopeur de Platine (4e génération) : dans la liste, grisé.
        var platinum = await Store("sacha", "platine.sav", PlatinumWith(Machoke));
        var candidate = Assert.Single(await _gts.CandidatesAsync("sacha", offerId));
        Assert.Contains("ne peut pas échanger avec les jeux de l'offre", candidate.Problem);
        Assert.False((await _gts.AcceptAsync("sacha", offerId, candidate.BankId)).Ok);
        Assert.Equal(Machoke, (await Read(platinum)).GetBoxSlotAtIndex(0, 0).Species); // rien d'écrit

        // Le Pokémon d'un autre compte : refusé, même quand Sacha en a un qui convient (il n'est pas pris à la place).
        var good = AddToBank("sacha", Machoke, 30, 6);
        var hers = AddToBank("ondine", Machoke, 30, 3);
        Assert.Equal(new GtsResult(false, "Ce Pokémon n'est plus dans ta collection : choisis-en un autre."), await _gts.AcceptAsync("sacha", offerId, hers));

        // Une offre annulée n'est plus disponible, même si une autre est en ligne.
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Staryu, 30, 7), [new GtsWanted(Machoke)])).Ok);
        var cancelled = Rows().Max(r => r.Id);
        Assert.True((await _gts.CancelAsync("ondine", cancelled)).Ok);
        const string gone = "Cette offre n'est plus disponible (acceptée par quelqu'un d'autre, annulée ou expirée).";
        Assert.Empty(await _gts.CandidatesAsync("sacha", cancelled)); // pas les candidats de l'autre offre
        Assert.Equal(new GtsPreview(gone, null, null, ""), await _gts.PreviewAsync("sacha", cancelled, good));
        Assert.Equal(new GtsResult(false, gone), await _gts.AcceptAsync("sacha", cancelled, good));
        Assert.Equal(GtsStatus.Offered, Rows().Single(r => r.Id == offerId).Status);

        // Sa propre offre : introuvable.
        Assert.Empty(await _gts.CandidatesAsync("ondine", offerId));
    }

    /// <summary>Une Platine avec ce Pokémon (niveau 30) dans la boîte 1.</summary>
    private static byte[] PlatinumWith(ushort species)
    {
        Assert.True(SaveUtil.TryGetSaveFile(SaveSessionTests.CreatePlatinumSave(0), out var sav));
        var pk = new PK4 { Species = species, OriginalTrainerName = "Lucas", TID16 = 24680, SID16 = 13579, PID = 1234, Version = GameVersion.Pt, Language = 2 };
        pk.CurrentLevel = 30;
        pk.RefreshChecksum();
        sav!.SetBoxSlotAtIndex(pk, 0, 0);
        return sav.Write().ToArray();
    }

    [Fact]
    public async Task Cancel_Expiry_AndSaveDeletion_FillTheInbox()
    {
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Kadabra, Machoke));
        Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", Kadabra, save), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", Machoke, save), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Staryu), [new GtsWanted(Pikachu)])).Ok);
        var (kadabra, machoke, staryu) = (Rows()[0].Id, Rows()[1].Id, Rows()[2].Id);
        // Ondine : une offre venue d'une sauvegarde, et une annulée (dans sa boîte de réception).
        var hers = await Store("ondine", "b2.sav", TradeServiceTests.Bw2("Ondine", 2, [Pikachu], Kadabra));
        Assert.True((await _gts.DepositAsync("ondine", BankId("ondine", Kadabra, hers), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("ondine", AddToBank("ondine", Staryu, 30, 8), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.CancelAsync("ondine", Rows().Max(r => r.Id))).Ok);

        _notified.Clear();
        var cancel = await _gts.CancelAsync("sacha", staryu);
        Assert.Equal(new GtsResult(true, "Offre annulée : le Pokémon t'attend dans ta boîte de réception."), cancel);
        Assert.Equal(["sacha"], _notified);
        Assert.False((await _gts.CancelAsync("sacha", staryu)).Ok); // déjà annulée
        Assert.False((await _gts.CancelAsync("ondine", kadabra)).Ok); // pas la sienne

        using (var db = _db.NewContext())
        {
            db.GtsPokemon.Single(g => g.Id == kadabra).ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            db.SaveChanges();
        }
        Assert.Single(await _gts.SearchAsync("ondine", new GtsWanted(null), onlyOwned: false)); // l'offre expirée n'est plus cherchable
        Assert.Null(await _gts.OfferAsync("ondine", kadabra));
        _notified.Clear();
        await _gts.ExpireAsync();
        Assert.Equal(["sacha"], _notified); // seulement le compte dont une offre a expiré

        // La sauvegarde est supprimée (après téléchargement de la version modifiée) : l'offre du Machopeur est retirée,
        // pas celle du stockage interne, ni celle d'Ondine.
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Charmander, 30, 9), [new GtsWanted(Pikachu)])).Ok);
        Assert.Equal(new Dictionary<int, int> { [save] = 1 }, await _gts.OffersBySaveAsync("sacha"));
        Assert.NotNull(await _saves.DeleteAsync("sacha", save));
        Assert.Equal(Charmander, Assert.Single(await _gts.MyOffersAsync("sacha")).Pokemon.Species);
        Assert.Equal(Kadabra, Assert.Single(await _gts.MyOffersAsync("ondine")).Pokemon.Species);

        // Boîte de réception : les dernières arrivées d'abord.
        var inbox = await _gts.InboxAsync("sacha");
        Assert.Equal([machoke, kadabra, staryu], inbox.Select(i => i.Id));
        Assert.Equal(3, await _gts.InboxCountAsync("sacha"));
        Assert.Equal(Rows().Single(r => r.Id == staryu).ArrivedAt, inbox.Single(i => i.Id == staryu).ArrivedAt);
        Assert.Equal(GtsStatus.Cancelled, inbox.Single(i => i.Id == staryu).Status);
        Assert.Equal("Tu as annulé ton offre : Stari te revient.", inbox.Single(i => i.Id == staryu).Note);
        Assert.Equal("Personne n'a accepté ton offre en 30 jours : Kadabra te revient.", inbox.Single(i => i.Id == kadabra).Note);
        Assert.Equal(GtsStatus.SaveDeleted, inbox.Single(i => i.Id == machoke).Status);
        Assert.Equal("La sauvegarde « Jeu de génération 5 — Sacha » a été supprimée : ton offre est retirée.", inbox.Single(i => i.Id == machoke).Note);
        Assert.Contains("sacha", _notified);
    }

    [Fact]
    public async Task Retrieve_ToInternalStorage_OrToTheFirstFreeBoxSlotOfASave()
    {
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Kadabra, 30, 1), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Staryu, 30, 2), [new GtsWanted(Pikachu)])).Ok);
        foreach (var row in Rows())
            await _gts.CancelAsync("sacha", row.Id);
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], Charmander));
        var fireRed = await Store("sacha", "rouge-feu.sav", SwitchSaves.File(SwitchSaves.Old("rouge-feu.sav")));
        var hers = await Store("ondine", "b2.sav", TradeServiceTests.Bw2("Ondine", 2, [Pikachu]));

        var inbox = await _gts.InboxAsync("sacha");
        Assert.All(inbox, i => Assert.Equal(save, Assert.Single(i.Saves).SaveId)); // pas vers Rouge Feu (5e génération)
        var kadabra = inbox.Single(i => i.Pokemon.Species == Kadabra).Id;
        _notified.Clear();

        // La sauvegarde d'un autre compte (identifiant venu du navigateur) : refusée, rien n'y est écrit.
        Assert.Equal(new GtsResult(false, "Cette sauvegarde n'existe plus."), await _gts.RetrieveAsync("sacha", kadabra, hers));
        Assert.Equal(0, (await Read(hers)).GetBoxSlotAtIndex(0, 0).Species);

        var toSave = await _gts.RetrieveAsync("sacha", kadabra, save);
        Assert.True(toSave.Ok, toSave.Message);
        Assert.Equal($"Kadabra est arrivé dans « Jeu de génération 5 — Sacha » (boîte 1, case 2). {DownloadAdvice}", toSave.Message);
        Assert.Equal(Kadabra, (await Read(save)).GetBoxSlotAtIndex(0, 1).Species);
        Assert.Equal(0, Backup("sacha", "gts-avant").GetBoxSlotAtIndex(0, 1).Species);
        Assert.Equal(Kadabra, Backup("sacha", "gts-apres").GetBoxSlotAtIndex(0, 1).Species);
        var saveInfo = (await _saves.ListAsync("sacha")).Single(s => s.Id == save);
        Assert.True(saveInfo.MustDownloadBeforeUpdate);
        Assert.True(saveInfo.GtsChangedOnServer);

        var staryu = inbox.Single(i => i.Pokemon.Species == Staryu).Id;
        var toFireRed = await _gts.RetrieveAsync("sacha", staryu, fireRed);
        Assert.False(toFireRed.Ok);
        Assert.StartsWith("Stari ne peut pas aller dans « ", toFireRed.Message);
        Assert.False((await _gts.RetrieveAsync("ondine", staryu, null)).Ok); // pas sa boîte
        var toBank = await _gts.RetrieveAsync("sacha", staryu, null);
        Assert.True(toBank.Ok, toBank.Message);
        Assert.Equal("Stari est dans ton stockage interne.", toBank.Message);
        Assert.Null(toBank.Show); // offre annulée : pas d'échange à montrer
        Assert.Null(toSave.Show);
        Assert.Empty(await _gts.InboxAsync("sacha"));
        Assert.Empty(Rows());
        Assert.Equal(["sacha", "sacha"], _notified); // pastille du menu, après chaque récupération
        using var db = _db.NewContext();
        Assert.True(db.BankPokemon.Any(p => p.OwnerId == "sacha" && p.Species == Staryu && p.StoredSaveId == null));
    }

    [Fact]
    public async Task Retrieve_ToASaveWhoseFirstBoxIsFull_GoesToTheSecondBox_AndCanLeaveFromThere()
    {
        var box = Enumerable.Range(1, 30).Select(i => (ushort)i).ToArray();
        var save = await Store("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [Pikachu], box));
        Assert.True((await _gts.DepositAsync("sacha", AddToBank("sacha", Kadabra), [new GtsWanted(Pikachu)])).Ok);
        Assert.True((await _gts.CancelAsync("sacha", Rows().Single().Id)).Ok);

        var result = await _gts.RetrieveAsync("sacha", Assert.Single(await _gts.InboxAsync("sacha")).Id, save);
        Assert.Equal($"Kadabra est arrivé dans « Jeu de génération 5 — Sacha » (boîte 2, case 1). {DownloadAdvice}", result.Message);
        Assert.Equal(Kadabra, (await Read(save)).GetBoxSlotAtIndex(1, 0).Species);

        // Il repart de la boîte 2 (sa place dans « Ma collection » vient après les 30 de la boîte 1).
        Assert.True((await _gts.DepositAsync("sacha", BankId("sacha", Kadabra, save), [new GtsWanted(Pikachu)])).Ok);
        var sav = await Read(save);
        Assert.Equal(0, sav.GetBoxSlotAtIndex(1, 0).Species);
        Assert.Equal(30, sav.GetBoxSlotAtIndex(0, 29).Species); // la boîte 1 n'a pas bougé
    }

    [Fact]
    public void Describe_AndGames_ReadWell()
    {
        Assert.Equal("Pikachu ♀, N.10 à 20, chromatique, légal", GtsService.Describe(GtsWanted.Create(Pikachu, 20, 10, 1, true, true)));
        Assert.Equal("Pikachu, N.5 ou plus", GtsService.Describe(GtsWanted.Create(Pikachu, 5, 0, null, null, false)));
        Assert.Equal("Pikachu ♂, N.50, non chromatique", GtsService.Describe(GtsWanted.Create(Pikachu, 50, 50, 0, false, false)));
        Assert.Equal("Or, Argent, coréens", GtsService.Games(new TradeFamily(EntityContext.Gen2, GameBoyRegion.Korean)));
        Assert.Equal("Rouge, Bleu, Jaune (et Or, Argent, Cristal), japonais", GtsService.Games(new TradeFamily(EntityContext.Gen1, GameBoyRegion.Japanese)));
        Assert.Equal((ushort)29, GtsService.FindSpecies("nidoran♀"));
        Assert.Equal((ushort)133, GtsService.FindSpecies(" EVOLI "));
        Assert.Null(GtsService.FindSpecies("Pikachou"));
        Assert.Null(GtsService.FindSpecies("Pikachu", [new GtsSpecies(26, "Raichu")])); // seulement parmi celles données
        Assert.Equal("Or, Argent, Cristal (et Rouge, Bleu, Jaune)", GtsService.Games(new TradeFamily(EntityContext.Gen2, GameBoyRegion.International)));
        Assert.Equal("Bob (Pikachu)", new GtsPokemonView(Pikachu, "Bob", "Pikachu", 10, "", false, true, "").FullName);
        Assert.Equal("Pikachu", new GtsPokemonView(Pikachu, "Pikachu", "Pikachu", 10, "", false, true, "").FullName);
    }

    [Fact]
    public void Wanted_MatchesOnlyWithinItsCriteria()
    {
        Assert.Null(GtsWanted.Create(Pikachu, null, null, 2, null, false).Gender); // ni 0 ni 1 : peu importe
        var wanted = GtsWanted.Create(Pikachu, 10, 20, 1, true, true);
        Assert.True(wanted.Matches(Pikachu, 10, 1, true, true, false));
        Assert.True(wanted.Matches(Pikachu, 20, 1, true, true, false));
        Assert.False(wanted.Matches(Pikachu, 9, 1, true, true, false));
        Assert.False(wanted.Matches(Pikachu, 21, 1, true, true, false));
        Assert.False(wanted.Matches(Pikachu, 15, 0, true, true, false)); // mâle
        Assert.False(wanted.Matches(Pikachu, 15, 1, false, true, false)); // pas chromatique
        Assert.False(wanted.Matches(Pikachu, 15, 1, true, false, false)); // illégal
        Assert.False(wanted.Matches(Pikachu, 15, 1, true, true, true)); // œuf
        Assert.False(wanted.Matches(26, 15, 1, true, true, false)); // Raichu
    }
}
