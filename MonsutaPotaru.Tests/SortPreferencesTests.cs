using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Préférences du compte (« Mon compte » → « Préférences ») : tris par défaut et disposition des écrans d'un combat. JSON
/// en base, lecture de l'adresse, service.
/// </summary>
public sealed class SortPreferencesTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha");

    public void Dispose() => _db.Dispose();

    private static SortPreferences Sample() => new()
    {
        Inventory = new Dictionary<ItemCategory, ItemSort>
        {
            [ItemCategory.Machines] = new(ItemSortBy.Name),
            [ItemCategory.Berries] = new(ItemSortBy.Quantity, Descending: true),
            [ItemCategory.Items] = default, // le tri d'origine n'est pas écrit
        },
        Collection = new(CollectionSortBy.Dex, Reversed: true),
        LivingDex = new(LivingDexSort.Completion, Descending: true),
        Completion = new(CompletionSort.Completion),
        CompletionPlaces = new(CompletionPlaceSort.Completion, Descending: true),
        Ribbons = new(RibbonSort.Completion),
    };

    [Fact]
    public void Json_KeepsEverySort_AndOnlyWhatDiffersFromTheSite()
    {
        var json = Sample().ToJson();
        Assert.Equal("""{"inventaire":{"ct":{"tri":"nom"},"baies":{"tri":"quantite","ordre":"desc"}},"collection":{"tri":"pokedex","ordre":"desc"},"livingdex":{"tri":"completion","ordre":"desc"},"completion":{"tri":"completion"},"completionLieux":{"tri":"completion","ordre":"desc"},"rubans":{"tri":"completion"}}""", json);
        var read = SortPreferences.FromJson(json);
        Assert.Equal(new ItemSort(ItemSortBy.Name), read.InventoryFor(ItemCategory.Machines));
        Assert.Equal(new ItemSort(ItemSortBy.Quantity, true), read.InventoryFor(ItemCategory.Berries));
        Assert.Equal(default, read.InventoryFor(ItemCategory.Items));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal(new LivingDexOrder(LivingDexSort.Completion, true), read.LivingDex);
        Assert.Equal(new CompletionOrder(CompletionSort.Completion), read.Completion);
        Assert.Equal(new CompletionPlaceOrder(CompletionPlaceSort.Completion, true), read.CompletionPlaces);
        Assert.Equal(new RibbonOrder(RibbonSort.Completion), read.Ribbons);
        Assert.Null(SortPreferences.Default.ToJson()); // tout d'origine : colonne vide
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pas du json")]
    [InlineData("null")]
    [InlineData("""{"inventaire":{"inconnu":{"tri":"nom"},"ct":null},"collection":{"tri":"pirate"},"completionLieux":{"tri":"pirate"}}""")]
    public void Json_UnreadableOrUnknown_GivesTheSiteSorts(string? json)
    {
        var read = SortPreferences.FromJson(json);
        Assert.Empty(read.Inventory);
        Assert.Equal(default, read.Collection);
        Assert.Equal(default, read.LivingDex);
        Assert.Equal(default, read.Completion);
        Assert.Equal(default, read.CompletionPlaces);
        Assert.Equal(BattleLayout.Hybrid, read.Battle);
        Assert.False(read.BattleEnlarged);
    }

    [Fact]
    public void Json_KeepsTheBattleLayout_WhenItIsNotTheSiteOne()
    {
        var sideBySide = new SortPreferences { Battle = BattleLayout.SideBySide };
        Assert.Equal("""{"combat":"cote"}""", sideBySide.ToJson());
        Assert.Equal(BattleLayout.SideBySide, SortPreferences.FromJson(sideBySide.ToJson()).Battle);
        Assert.Null(new SortPreferences { Battle = BattleLayout.Hybrid }.ToJson()); // d'origine (hybride) : colonne vide
        Assert.Equal(BattleLayout.Hybrid, SortPreferences.Default.Battle);
        Assert.Equal(BattleLayout.Hybrid, SortPreferences.FromJson("""{"combat":"pirate"}""").Battle); // trafiquée
        Assert.Equal(BattleLayout.Hybrid, SiteSorts.BattleLayoutFrom(null));
        Assert.Equal(BattleLayout.SideBySide, SiteSorts.BattleLayoutFrom("cote"));
        Assert.Equal("empile", SiteSorts.Slug(BattleLayout.Stacked));
        var stacked = new SortPreferences { Battle = BattleLayout.Stacked };
        Assert.Equal("""{"combat":"empile"}""", stacked.ToJson()); // comptes d'avant le 2026-11-14 (migration HybridBattleDefault)
        Assert.Equal(BattleLayout.Stacked, SortPreferences.FromJson(stacked.ToJson()).Battle);
        Assert.Equal(["Empilés", "Côte à côte", "Hybride"], SiteSorts.BattleLayoutChoices.Select(c => c.Label));
    }

    [Fact]
    public void Json_KeepsTheEnlargedScreens_OnlyWhenChosen()
    {
        var enlarged = new SortPreferences { BattleEnlarged = true };
        Assert.Equal("""{"combatAgrandi":true}""", enlarged.ToJson());
        Assert.True(SortPreferences.FromJson(enlarged.ToJson()).BattleEnlarged);
        Assert.Equal("""{"combat":"cote","combatAgrandi":true}""", (enlarged with { Battle = BattleLayout.SideBySide }).ToJson());
        Assert.Null(new SortPreferences { BattleEnlarged = false }.ToJson());
        Assert.False(SortPreferences.FromJson("""{"combatAgrandi":false}""").BattleEnlarged);
        Assert.False(SortPreferences.FromJson("""{"combatAgrandi":"oui"}""").BattleEnlarged); // trafiquée : illisible, réglages d'origine
    }

    [Fact]
    public void Json_KeepsTheCompletionView_OnlyWhenGrid()
    {
        var grid = new SortPreferences { CompletionView = CompletionStepsView.Grid };
        Assert.Equal("""{"completionVue":"grille"}""", grid.ToJson());
        Assert.Equal(CompletionStepsView.Grid, SortPreferences.FromJson(grid.ToJson()).CompletionView);
        Assert.Null(new SortPreferences { CompletionView = CompletionStepsView.List }.ToJson()); // la liste : réglage d'origine
        Assert.Equal(CompletionStepsView.List, SortPreferences.FromJson("""{"completionVue":"pirate"}""").CompletionView);
        Assert.Equal(["Liste", "Grille"], SiteSorts.CompletionViewChoices.Select(c => c.Label));
    }

    [Fact]
    public void Json_KeepsTheChessIdleChoice_OnlyWhenRefused()
    {
        Assert.True(SortPreferences.Default.ChessIdle); // animés par défaut
        var still = new SortPreferences { ChessIdle = false };
        Assert.Equal("""{"echecsRepos":false}""", still.ToJson());
        Assert.False(SortPreferences.FromJson(still.ToJson()).ChessIdle);
        Assert.Null(new SortPreferences { ChessIdle = true }.ToJson()); // animés : réglage d'origine
        Assert.True(SortPreferences.FromJson("""{"echecsRepos":true}""").ChessIdle);
        Assert.True(SortPreferences.FromJson("""{"combat":"cote"}""").ChessIdle);
        Assert.True(SortPreferences.FromJson("""{"echecsRepos":"non"}""").ChessIdle); // trafiquée : illisible, réglages d'origine
    }

    [Fact]
    public void Json_KeepsTheChessContrastChoice_OnlyWhenChosen()
    {
        Assert.False(SortPreferences.Default.ChessContrast); // filtres et boucliers par défaut
        var contrast = new SortPreferences { ChessContrast = true };
        Assert.Equal("""{"echecsContraste":true}""", contrast.ToJson());
        Assert.True(SortPreferences.FromJson(contrast.ToJson()).ChessContrast);
        Assert.Null(new SortPreferences { ChessContrast = false }.ToJson()); // réglage d'origine
        Assert.Equal("""{"echecsRepos":false,"echecsContraste":true}""", (contrast with { ChessIdle = false }).ToJson());
        Assert.False(SortPreferences.FromJson("""{"echecsContraste":false}""").ChessContrast);
        Assert.False(SortPreferences.FromJson("""{"echecsContraste":"oui"}""").ChessContrast); // trafiquée : réglages d'origine
    }

    [Fact]
    public void Json_KeepsTheCompactModes_OnlyWhenChosen()
    {
        Assert.False(SortPreferences.Default.LivingDexCompact); // cartes complètes par défaut
        Assert.False(SortPreferences.Default.CompletionCompact);
        var dex = new SortPreferences { LivingDexCompact = true };
        Assert.Equal("""{"livingdexCompact":true}""", dex.ToJson());
        Assert.Equal((true, false), (SortPreferences.FromJson(dex.ToJson()).LivingDexCompact, SortPreferences.FromJson(dex.ToJson()).CompletionCompact));
        var completion = new SortPreferences { CompletionCompact = true };
        Assert.Equal("""{"completionCompact":true}""", completion.ToJson());
        Assert.Equal((false, true), (SortPreferences.FromJson(completion.ToJson()).LivingDexCompact, SortPreferences.FromJson(completion.ToJson()).CompletionCompact));
        Assert.Null(new SortPreferences { LivingDexCompact = false, CompletionCompact = false }.ToJson()); // réglage d'origine
        Assert.False(SortPreferences.FromJson("""{"completionCompact":false}""").CompletionCompact);
        Assert.False(SortPreferences.FromJson("""{"livingdexCompact":"oui"}""").LivingDexCompact); // trafiquée : réglages d'origine
    }

    [Fact]
    public void Json_KeepsTheCondensedTrades_OnlyWhenChosen()
    {
        Assert.False(SortPreferences.Default.TradeCondensed); // grandes cases par défaut
        var condensed = new SortPreferences { TradeCondensed = true };
        Assert.Equal("""{"echangesCondenses":true}""", condensed.ToJson());
        Assert.True(SortPreferences.FromJson(condensed.ToJson()).TradeCondensed);
        Assert.Null(new SortPreferences { TradeCondensed = false }.ToJson()); // réglage d'origine
        Assert.False(SortPreferences.FromJson("""{"echangesCondenses":false}""").TradeCondensed);
        Assert.False(SortPreferences.FromJson("""{"echangesCondenses":"oui"}""").TradeCondensed); // trafiquée : réglages d'origine
    }

    [Fact]
    public void Json_KeepsTheSound_OnlyWhenItIsNotTheSiteOne()
    {
        Assert.Equal((50, false), (SortPreferences.Default.SoundVolume, SortPreferences.Default.SoundMuted)); // le volume d'avant le réglage
        Assert.Null(new SortPreferences { SoundVolume = 50, SoundMuted = false }.ToJson());
        var quiet = new SortPreferences { SoundVolume = 20 };
        Assert.Equal("""{"sonVolume":20}""", quiet.ToJson());
        Assert.Equal((20, false), (SortPreferences.FromJson(quiet.ToJson()).SoundVolume, SortPreferences.FromJson(quiet.ToJson()).SoundMuted));
        var off = new SortPreferences { SoundVolume = 0, SoundMuted = true };
        Assert.Equal("""{"sonVolume":0,"sonCoupe":true}""", off.ToJson());
        Assert.Equal((0, true), (SortPreferences.FromJson(off.ToJson()).SoundVolume, SortPreferences.FromJson(off.ToJson()).SoundMuted));
        // Trafiqués : le réglage d'origine pour la partie illisible seulement
        Assert.Equal(50, SortPreferences.FromJson("""{"sonVolume":101,"sonCoupe":true}""").SoundVolume);
        Assert.True(SortPreferences.FromJson("""{"sonVolume":101,"sonCoupe":true}""").SoundMuted);
        Assert.Equal(50, SortPreferences.FromJson("""{"sonVolume":-5}""").SoundVolume);
        Assert.Equal((50, false), (SortPreferences.FromJson("""{"sonVolume":"fort"}""").SoundVolume, SortPreferences.FromJson("""{"sonVolume":"fort"}""").SoundMuted)); // JSON illisible
    }

    [Fact]
    public async Task Service_SavesTheSound_WithoutTouchingTheRest_AndRefusesAnImpossibleVolume()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { ChessContrast = true })).Ok);
        var quiet = await service.SetSoundAsync("sacha", 30, false);
        Assert.Equal((true, "Volume du son : 30 %."), (quiet.Ok, quiet.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((30, false, true), (read.SoundVolume, read.SoundMuted, read.ChessContrast));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);

        var off = await service.SetSoundAsync("sacha", 30, true);
        Assert.Equal((true, "Son coupé."), (off.Ok, off.Message));
        Assert.Equal((30, true), ((await service.SortsAsync("sacha")).SoundVolume, (await service.SortsAsync("sacha")).SoundMuted));

        // Volume venu du navigateur, trafiqué : refusé, rien ne change
        foreach (var volume in new[] { -1, 101, int.MaxValue })
        {
            var refused = await service.SetSoundAsync("sacha", volume, false);
            Assert.Equal((false, "Le volume va de 0 à 100 %."), (refused.Ok, refused.Message));
        }
        Assert.Equal((30, true), ((await service.SortsAsync("sacha")).SoundVolume, (await service.SortsAsync("sacha")).SoundMuted));
        Assert.True((await service.SetSoundAsync("sacha", 100, false)).Ok); // les deux bouts sont permis
        Assert.True((await service.SetSoundAsync("sacha", 0, false)).Ok);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetSoundAsync("disparu", 40, false)).Message);
    }

    [Fact]
    public async Task Service_SavesTheCompactModes_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { ChessContrast = true })).Ok);
        var dex = await service.SetLivingDexCompactAsync("sacha", true);
        Assert.Equal((true, "Living dex en mode compact."), (dex.Ok, dex.Message));
        var completion = await service.SetCompletionCompactAsync("sacha", true);
        Assert.Equal((true, "Complétions en mode compact."), (completion.Ok, completion.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((true, true, true), (read.LivingDexCompact, read.CompletionCompact, read.ChessContrast));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);

        Assert.Equal("Living dex en affichage complet.", (await service.SetLivingDexCompactAsync("sacha", false)).Message);
        Assert.Equal((false, true), ((await service.SortsAsync("sacha")).LivingDexCompact, (await service.SortsAsync("sacha")).CompletionCompact));
        Assert.Equal("Complétions en affichage complet.", (await service.SetCompletionCompactAsync("sacha", false)).Message);
        Assert.False((await service.SortsAsync("sacha")).CompletionCompact);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetLivingDexCompactAsync("disparu", true)).Message);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetCompletionCompactAsync("disparu", true)).Message);
    }

    [Fact]
    public async Task Service_SavesTheCondensedTrades_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { CompletionCompact = true })).Ok);
        var condensed = await service.SetTradeCondensedAsync("sacha", true);
        Assert.Equal((true, "Échanges en affichage condensé."), (condensed.Ok, condensed.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((true, true), (read.TradeCondensed, read.CompletionCompact));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);

        Assert.Equal("Échanges en affichage détaillé.", (await service.SetTradeCondensedAsync("sacha", false)).Message);
        Assert.Equal((false, true), ((await service.SortsAsync("sacha")).TradeCondensed, (await service.SortsAsync("sacha")).CompletionCompact));
        Assert.Equal("Ce compte n'existe plus.", (await service.SetTradeCondensedAsync("disparu", true)).Message);
    }

    [Fact]
    public async Task Service_SavesTheChessContrast_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { ChessIdle = false })).Ok);
        var contrast = await service.SetChessContrastAsync("sacha", true);
        Assert.Equal((true, "Échecs en contraste élevé."), (contrast.Ok, contrast.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((true, false), (read.ChessContrast, read.ChessIdle));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal("Échecs sans contraste élevé.", (await service.SetChessContrastAsync("sacha", false)).Message);
        Assert.False((await service.SortsAsync("sacha")).ChessContrast);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetChessContrastAsync("disparu", true)).Message);
    }

    [Fact]
    public async Task Service_SavesTheChessIdleChoice_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { Battle = BattleLayout.SideBySide })).Ok);
        var still = await service.SetChessIdleAsync("sacha", false);
        Assert.Equal((true, "Pokémon des échecs figés au repos."), (still.Ok, still.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((false, BattleLayout.SideBySide), (read.ChessIdle, read.Battle));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal("Pokémon des échecs animés au repos.", (await service.SetChessIdleAsync("sacha", true)).Message);
        Assert.True((await service.SortsAsync("sacha")).ChessIdle);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetChessIdleAsync("disparu", false)).Message);
    }

    [Fact]
    public async Task Service_SavesTheCompletionView_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { Battle = BattleLayout.SideBySide })).Ok);
        var saved = await service.SetCompletionViewAsync("sacha", CompletionStepsView.Grid);
        Assert.Equal((true, "Affichage des étapes de complétion enregistré."), (saved.Ok, saved.Message));
        var read = await service.SortsAsync("sacha");
        Assert.Equal((CompletionStepsView.Grid, BattleLayout.SideBySide), (read.CompletionView, read.Battle));
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal("Ce compte n'existe plus.", (await service.SetCompletionViewAsync("disparu", CompletionStepsView.Grid)).Message);
    }

    [Fact]
    public async Task Service_SavesTheEnlargedScreens_WithoutTouchingTheRest()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample() with { Battle = BattleLayout.SideBySide })).Ok);
        var saved = await service.SetBattleEnlargedAsync("sacha", true);
        Assert.Equal((true, "Écrans de combat agrandis."), (saved.Ok, saved.Message));
        var read = await service.SortsAsync("sacha");
        Assert.True(read.BattleEnlarged);
        Assert.Equal(BattleLayout.SideBySide, read.Battle);
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal("Écrans de combat à leur taille normale.", (await service.SetBattleEnlargedAsync("sacha", false)).Message);
        Assert.False((await service.SortsAsync("sacha")).BattleEnlarged);

        Assert.Equal("Ce compte n'existe plus.", (await service.SetBattleEnlargedAsync("disparu", true)).Message);
    }

    [Fact]
    public async Task Service_SavesTheBattleLayout_WithoutTouchingTheSorts()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.True((await service.SetSortsAsync("sacha", Sample())).Ok);
        var saved = await service.SetBattleLayoutAsync("sacha", BattleLayout.SideBySide);
        Assert.True(saved.Ok);
        Assert.Equal("Disposition des écrans de combat enregistrée.", saved.Message);
        var read = await service.SortsAsync("sacha");
        Assert.Equal(BattleLayout.SideBySide, read.Battle);
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), read.Collection);
        Assert.Equal(new ItemSort(ItemSortBy.Name), read.InventoryFor(ItemCategory.Machines));

        var gone = await service.SetBattleLayoutAsync("disparu", BattleLayout.SideBySide);
        Assert.False(gone.Ok);
        Assert.Equal("Ce compte n'existe plus.", gone.Message);
    }

    [Fact]
    public void Address_ReadsEachPage_WithItsOwnDirection()
    {
        Assert.Null(SiteSorts.ItemFromQuery(new(null, null)));
        Assert.Equal(new ItemSort(ItemSortBy.Default, true), SiteSorts.ItemFromQuery(new(null, "desc")));
        Assert.Equal(new ItemSort(ItemSortBy.Default), SiteSorts.ItemFromQuery(new("pirate", "asc")));

        // Collection : « ordre » donne le sens réel ; l'arrivée est décroissante d'elle-même
        Assert.Null(SiteSorts.CollectionFromQuery(new(null, null)));
        Assert.Equal(new CollectionSort(CollectionSortBy.Arrival), SiteSorts.CollectionFromQuery(new("arrivee", null)));
        Assert.Equal(new CollectionSort(CollectionSortBy.Arrival), SiteSorts.CollectionFromQuery(new("arrivee", "desc")));
        Assert.Equal(new CollectionSort(CollectionSortBy.Arrival, true), SiteSorts.CollectionFromQuery(new(null, "asc")));
        Assert.Equal(new CollectionSort(CollectionSortBy.Name, true), SiteSorts.CollectionFromQuery(new("nom", "desc")));
        Assert.Equal(new SortQuery("arrivee", "asc"), SiteSorts.CollectionQuery(new(CollectionSortBy.Arrival, true)));
        Assert.Equal(new SortQuery("nom", "desc"), SiteSorts.CollectionQuery(new(CollectionSortBy.Name, true)));
        Assert.Equal(new SortQuery("pokedex", null), SiteSorts.CollectionQuery(new(CollectionSortBy.Dex)));
        Assert.True(SiteSorts.IsDescending(default));

        // Quantité : reconnue en mode compact seulement (ailleurs, et dans les préférences, comme une valeur inconnue)
        Assert.Equal(new CollectionSort(CollectionSortBy.Quantity), SiteSorts.CollectionFromQuery(new("quantite", null), compact: true));
        Assert.Equal(new CollectionSort(CollectionSortBy.Quantity, true), SiteSorts.CollectionFromQuery(new("quantite", "asc"), compact: true));
        Assert.Equal(new CollectionSort(CollectionSortBy.Arrival), SiteSorts.CollectionFromQuery(new("quantite", null)));
        Assert.True(SiteSorts.IsDescending(new(CollectionSortBy.Quantity)));
        Assert.Equal(new SortQuery("quantite", "asc"), SiteSorts.CollectionQuery(new(CollectionSortBy.Quantity, true)));
        Assert.Equal(new CollectionSort(), SortPreferences.FromJson("""{"collection":{"tri":"quantite"}}""").Collection);
        Assert.DoesNotContain(SiteSorts.CollectionChoices, c => c.By == CollectionSortBy.Quantity);

        Assert.Null(SiteSorts.LivingDexFromQuery(new(null, null)));
        Assert.Equal(new LivingDexOrder(LivingDexSort.Generation, true), SiteSorts.LivingDexFromQuery(new("generation", "desc")));
        Assert.Equal(new SortQuery("completion", null), SiteSorts.LivingDexQuery(new(LivingDexSort.Completion)));
        Assert.Null(SiteSorts.CompletionFromQuery(new(null, null)));
        Assert.Equal(new CompletionOrder(CompletionSort.Generation, true), SiteSorts.CompletionFromQuery(new("generation", "desc")));
        Assert.Equal(new CompletionOrder(), SiteSorts.CompletionFromQuery(new("pirate", null))); // trafiqué : le tri d'origine
        Assert.Equal(new SortQuery("completion", "desc"), SiteSorts.CompletionQuery(new(CompletionSort.Completion, true)));
        Assert.Null(SiteSorts.RibbonFromQuery(new(null, null)));
        Assert.Equal(new RibbonOrder(RibbonSort.Name, true), SiteSorts.RibbonFromQuery(new("nom", "desc")));
        Assert.Equal(new RibbonOrder(), SiteSorts.RibbonFromQuery(new("pirate", null))); // trafiqué : le tri d'origine
        Assert.Equal(new SortQuery("ajout", "desc"), SiteSorts.RibbonQuery(new(RibbonSort.Arrival, true)));
    }

    [Fact]
    public void Address_WritesNothingForTheAccountSort()
    {
        var accountDefault = new SortQuery("nom", null);
        Assert.Equal(new Dictionary<string, object?> { ["tri"] = null, ["ordre"] = null }, SiteSorts.AddressFor(new("nom", null), accountDefault));
        Assert.Equal(new Dictionary<string, object?> { ["tri"] = "arrivee", ["ordre"] = null }, SiteSorts.AddressFor(new("arrivee", null), accountDefault));
    }

    [Fact]
    public async Task Service_SavesAndReadsTheSorts_OfAnExistingAccount()
    {
        var service = new PreferencesService(_db.Factory);
        Assert.Same(SortPreferences.Default, await service.SortsAsync(null));
        Assert.Empty((await service.SortsAsync("sacha")).Inventory);

        var saved = await service.SetSortsAsync("sacha", Sample());
        Assert.True(saved.Ok);
        Assert.Equal("Préférences enregistrées.", saved.Message);
        Assert.Equal(new CollectionSort(CollectionSortBy.Dex, true), (await service.SortsAsync("sacha")).Collection);

        Assert.True((await service.SetSortsAsync("sacha", SortPreferences.Default)).Ok);
        using (var db = _db.NewContext())
            Assert.Null(db.Users.Single(u => u.Id == "sacha").SortPreferences); // tris d'origine : colonne vide

        var gone = await service.SetSortsAsync("disparu", Sample());
        Assert.False(gone.Ok);
        Assert.Equal("Ce compte n'existe plus.", gone.Message);
        Assert.Same(SortPreferences.Default, await service.SortsAsync("disparu"));
    }
}
