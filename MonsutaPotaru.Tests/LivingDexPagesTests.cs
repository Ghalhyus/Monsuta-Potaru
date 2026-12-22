using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Pages « Living dex » : liste (création, modes, tri) et un living dex (filtres, fiche, colonnes, suppression).</summary>
public sealed class LivingDexPagesTests : PageTestContext
{
    private LivingDexService Dexes => Services.GetRequiredService<LivingDexService>();
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public async Task List_CreatesTheGlobalLivingDex()
    {
        AddToBank("sacha", 25, 133);
        var cut = Render<LivingDexes>();
        cut.WaitForText("Tu n'as pas encore de living dex.");

        await cut.Click("+ Créer un living dex");
        cut.WaitForText("Nouveau living dex");
        Assert.True(cut.Button("Créer").HasAttribute("disabled"));
        await cut.Click("Annuler");
        await cut.Click("+ Créer un living dex");

        // Générations dépliées puis repliées ; un jeu sans sauvegarde
        foreach (var toggle in cut.FindAll(".livingdex-generation-toggle").Select((_, i) => i).ToList())
            await cut.FindAll(".livingdex-generation-toggle")[toggle].ClickAsync(new());
        await cut.FindAll("input[name=dexGame]")[1].ChangeAsync(new() { Value = true });
        cut.WaitForText("disponible");
        await cut.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());

        // Le global chromatique (type « Chromatique »), puis le global (« Normal »)
        await cut.Click("Chromatique");
        await cut.FindAll("input[name=dexGame]")[0].ChangeAsync(new() { Value = true });
        cut.WaitForText("Seuls tes chromatiques comptent");
        await cut.Click("Chromatique"); // déjà choisi : rien ne change
        cut.WaitForText("Seuls tes chromatiques comptent");
        await cut.Click("Normal");
        Assert.DoesNotContain("Seuls tes chromatiques comptent", cut.Markup); // jeu oublié
        await cut.FindAll("input[name=dexGame]")[0].ChangeAsync(new() { Value = true });
        cut.WaitForText("Les chromatiques n'y comptent pas");
        await cut.Click("Créer");
        Assert.Contains("livingdex/", Navigation.Uri);
        Assert.Single(await Dexes.ListAsync("sacha"));
    }

    [Fact]
    public async Task List_RecognisedSaveFirst_TheOtherGameStillOffered()
    {
        await StoreReal("sacha", "bleu.sav");
        var red = await StoreReal("sacha", "rouge.sav");
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await cut.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());
        var redGame = cut.FindAll(".livingdex-game").First(l => l.TextContent.Contains("Pokémon Rouge")).QuerySelector("input")!;
        await redGame.ChangeAsync(new() { Value = true });
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll("#dexSave option").Count));
        Assert.Contains("rouge.sav", cut.Find("#dexSave option").TextContent); // reconnue : d'abord, choisie d'office
        Assert.Equal(red.ToString(), cut.Find("#dexSave").GetAttribute("value"));
    }

    [Fact]
    public async Task List_CreatesAGameLivingDex_OnAStoredSave()
    {
        var saveId = await StoreReal("sacha", "noir.sav");
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        var candidate = (await Dexes.ListCandidatesAsync("sacha")).Single();
        var game = candidate.Games[0];
        var generation = LivingDexGames.Get(game).Generation;
        await cut.FindAll(".livingdex-generation-toggle")[generation - 1].ClickAsync(new());
        var radio = cut.FindAll(".livingdex-game").First(l => l.TextContent.Contains(LivingDexGames.Get(game).Name)).QuerySelector("input")!;
        await radio.ChangeAsync(new() { Value = true });
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("#dexSave")));
        await cut.Find("#dexSave").ChangeAsync(new() { Value = saveId.ToString() });
        await cut.Find("#dexSave").ChangeAsync(new() { Value = "pas un nombre" });
        await cut.Find("#dexSave").ChangeAsync(new() { Value = saveId.ToString() });
        await cut.Click("Créer");
        Assert.Contains("livingdex/", Navigation.Uri);
    }

    [Fact]
    public async Task FirstGeneration_ShownOnlyInRegional_WithKantoNumbers()
    {
        var saveId = await StoreReal("sacha", "rouge.sav");
        var id = (await Dexes.CreateAsync("sacha", saveId, LivingDexGame.Red)).Id!.Value;
        var list = Render<LivingDexes>();
        list.WaitForText("Les living dex de 1re génération n'ont que le mode Régional : choisis « Régional » pour les voir.");
        Assert.Empty(list.FindAll(".livingdex-card"));
        await list.Click("Complet");
        list.WaitForText("n'ont que le mode Régional");
        await list.Click("Régional");
        list.WaitForAssertion(() => Assert.Single(list.FindAll(".livingdex-card")));
        Assert.DoesNotContain(" seul", list.Find(".livingdex-card").TextContent);
        Assert.Contains("mode=regional", list.Find(".livingdex-card").GetAttribute("href"));

        // Sa page, même demandée en National : le Pokédex de Kanto, sans boutons de mode.
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
        page.WaitForAssertion(() => Assert.Equal(151, page.FindAll(".livingdex-slot").Count));
        Assert.StartsWith("Kanto #001 Bulbizarre (national #001)", page.Find(".livingdex-slot").GetAttribute("title"));
        Assert.False(page.HasButton("National"));
    }

    [Fact]
    public async Task List_CreatesAShinyLivingDex_AndFiltersTheCards()
    {
        await StoreReal("sacha", "noir.sav");
        await Dexes.CreateGlobalAsync("sacha");
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await cut.Click("Chromatique");

        // Pas de 1re génération (aucun chromatique) ; la jaquette porte le Charme Chroma.
        Assert.DoesNotContain(cut.FindAll(".livingdex-generation-toggle"), t => t.TextContent.Contains("1re"));
        var black = LivingDexGames.Get(LivingDexGame.Black, shiny: true);
        await cut.FindAll(".livingdex-generation-toggle")[black.Generation - 2].ClickAsync(new());
        Assert.NotEmpty(cut.FindAll(".livingdex-game .livingdex-shiny-cover"));
        var radio = cut.FindAll(".livingdex-game").First(l => l.TextContent.Contains(black.Name)).QuerySelector("input")!;
        await radio.ChangeAsync(new() { Value = true });
        cut.WaitForText("Seuls les chromatiques de la sauvegarde comptent");
        cut.WaitForAssertion(() => Assert.NotNull(cut.Find("#dexSave")));
        await cut.Click("Créer");
        Assert.Contains("livingdex/", Navigation.Uri);
        var shiny = (await Dexes.ListAsync("sacha")).Single(d => d.Game.Shiny);
        Assert.Equal(black.Name, shiny.Game.Name);

        // Page du chromatique : un seul mode (pas de boutons), ses seuls chromatiques.
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, shiny.Id));
        page.WaitForText("seulement ses chromatiques");
        Assert.False(page.HasButton("National"));
        Assert.NotNull(page.Find(".livingdex-shiny-cover"));

        // Vue générale : filtre Tous / Normaux / Chromatiques, dans l'adresse ; en National, « Régional seul ».
        Navigation.NavigateTo("livingdex?filtre=chromatiques");
        var list = Render<LivingDexes>();
        list.WaitForAssertion(() => Assert.Single(list.FindAll(".livingdex-card")));
        Assert.Contains("Régional seul", list.Text());
        Assert.Contains("mode=regional", list.Find(".livingdex-card").GetAttribute("href"));
        await list.Click("Normaux");
        Assert.EndsWith("filtre=normaux", Navigation.Uri);
        await list.Click("Tous");
        Assert.DoesNotContain("filtre", Navigation.Uri);

        Navigation.NavigateTo("livingdex?filtre=normaux");
        list = Render<LivingDexes>();
        list.WaitForAssertion(() => Assert.Equal(["Living dex global"], list.FindAll(".livingdex-card strong").Select(s => s.TextContent)));
        Navigation.NavigateTo("livingdex?filtre=chromatiques&mode=ultime");
        list = Render<LivingDexes>();
        list.WaitForText("Seul le living dex global chromatique a le mode Ultime : crée-en un");
        Navigation.NavigateTo("livingdex");
        list = Render<LivingDexes>();
        list.WaitForAssertion(() => Assert.Equal(2, list.FindAll(".livingdex-card").Count));

        // La création grise le jeu déjà pris en chromatique, pas en normal.
        await list.Click("+ Créer un living dex");
        await list.Click("Chromatique");
        await list.FindAll(".livingdex-generation-toggle")[black.Generation - 2].ClickAsync(new());
        Assert.Contains("(déjà créé)", list.FindAll(".livingdex-game").First(l => l.TextContent.Contains(black.Name)).TextContent);
        await list.Click("Normal"); // la 5e génération reste dépliée
        Assert.DoesNotContain("(déjà créé)", list.FindAll(".livingdex-game").First(l => l.TextContent.Contains("Pokémon Noire")).TextContent);
    }

    [Fact]
    public async Task List_EmptyFilter_SaysSo()
    {
        Db.OpenAllTheMons(); // ouvert : le message du mode Ultime cite All the Mons
        await Dexes.CreateGlobalAsync("sacha", shiny: true);
        Navigation.NavigateTo("livingdex?filtre=normaux");
        var cut = Render<LivingDexes>();
        cut.WaitForText("Aucun living dex normal : crée-en un");
        Navigation.NavigateTo("livingdex?filtre=normaux&mode=ultime");
        cut = Render<LivingDexes>();
        cut.WaitForText("Seuls les living dex globaux et All the Mons ont le mode Ultime");

        await Dexes.DeleteAsync("sacha", (await Dexes.ListAsync("sacha")).Single().Id);
        AddToBank("sacha", 25);
        await Dexes.CreateGlobalAsync("sacha");
        Navigation.NavigateTo("livingdex?filtre=chromatiques");
        cut = Render<LivingDexes>();
        cut.WaitForText("Aucun living dex chromatique : crée-en un");
    }

    [Fact]
    public async Task List_ShowsEachMode_AndSort()
    {
        AddToBank("sacha", 25, 133);
        await Dexes.CreateGlobalAsync("sacha");
        await Dexes.CreateGlobalAsync("sacha", shiny: true);
        await StoreReal("sacha", "noir.sav");
        var candidate = (await Dexes.ListCandidatesAsync("sacha")).Single();
        Assert.True((await Dexes.CreateAsync("sacha", candidate.SaveId, candidate.Games[0])).Ok);

        foreach (var query in new[] { "", "?mode=regional", "?mode=complet", "?mode=ultime&tri=completion&ordre=desc" })
        {
            Navigation.NavigateTo("livingdex" + query);
            var cut = Render<LivingDexes>();
            cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".livingdex-card")));
            await cut.FindAll(".livingdex-choice button")[3].ClickAsync(new()); // Régional (après Tous / Normaux / Chromatiques)
            await cut.Find("#dexSort").ChangeAsync(new() { Value = "completion" });
            await cut.Find(".livingdex-choice button[aria-label]").ClickAsync(new());
        }
        // La fenêtre de création marque les jeux déjà pris
        var list = Render<LivingDexes>();
        await list.Click("+ Créer un living dex");
        list.WaitForText("(déjà créé)");
    }

    [Fact]
    public async Task List_SortFromTheAccount_UnlessTheAddressSaysOtherwise()
    {
        await Dexes.CreateGlobalAsync("sacha");
        SetSorts("sacha", new SortPreferences { LivingDex = new(LivingDexSort.Completion, true) });
        var cut = Render<LivingDexes>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".livingdex-card")));
        Assert.Equal("Ordre décroissant", cut.Find(".livingdex-choice button[aria-label]").GetAttribute("aria-label"));

        // Un autre tri s'écrit en entier dans l'adresse ; celui du compte n'y est pas écrit
        await cut.Find("#dexSort").ChangeAsync(new() { Value = "generation" });
        Assert.Contains("tri=generation&ordre=desc", Navigation.Uri);
        Navigation.NavigateTo("livingdex?tri=generation");
        var byGeneration = Render<LivingDexes>();
        byGeneration.WaitForAssertion(() => Assert.Equal("Ordre croissant", byGeneration.Find(".livingdex-choice button[aria-label]").GetAttribute("aria-label")));
        await byGeneration.Find("#dexSort").ChangeAsync(new() { Value = "completion" });
        Assert.Contains("tri=completion", Navigation.Uri);
        Assert.DoesNotContain("ordre=", Navigation.Uri);
        Navigation.NavigateTo("livingdex?tri=completion");
        var ascending = Render<LivingDexes>();
        ascending.WaitForAssertion(() => Assert.NotEmpty(ascending.FindAll(".livingdex-card")));
        await ascending.Find(".livingdex-choice button[aria-label]").ClickAsync(new());
        Assert.DoesNotContain("tri=", Navigation.Uri);
    }

    [Fact]
    public async Task List_CompactMode_HidesTheSaveFile_KeptInTheAccount()
    {
        await StoreReal("sacha", "noir.sav");
        var candidate = (await Dexes.ListCandidatesAsync("sacha")).Single();
        var id = (await Dexes.CreateAsync("sacha", candidate.SaveId, candidate.Games[0])).Id!.Value;
        var summary = (await Dexes.ListAsync("sacha")).Single();
        var preferences = Services.GetRequiredService<PreferencesService>();
        var cut = Render<LivingDexes>();
        cut.WaitForAssertion(() => Assert.Contains("noir.sav", cut.Find(".livingdex-card").TextContent));
        Assert.False(cut.Find("#livingdex-compact").HasAttribute("checked"));

        // Compact : plus de fichier, mais le jeu et la progression ; enregistré dans le compte
        await cut.Find("#livingdex-compact").ChangeAsync(new() { Value = true });
        var card = cut.Find(".livingdex-card").TextContent;
        Assert.DoesNotContain("noir.sav", card);
        Assert.Contains(summary.Game.Name, card);
        Assert.Contains($"{summary.Owned} / {summary.Total}", card);
        Assert.True((await preferences.SortsAsync("sacha")).LivingDexCompact);
        Assert.False((await preferences.SortsAsync("sacha")).CompletionCompact); // chaque page son réglage

        // Rouverte : compacte d'office ; la page d'un living dex, elle, ne change pas
        var again = Render<LivingDexes>();
        again.WaitForAssertion(() => Assert.True(again.Find("#livingdex-compact").HasAttribute("checked")));
        Assert.DoesNotContain("noir.sav", again.Find(".livingdex-card").TextContent);
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
        page.WaitForText("noir.sav");

        await again.Find("#livingdex-compact").ChangeAsync(new() { Value = false });
        Assert.Contains("noir.sav", again.Find(".livingdex-card").TextContent);
        Assert.False((await preferences.SortsAsync("sacha")).LivingDexCompact);
    }

    [Fact]
    public async Task Visitor_CompactMode_IsTheViewersSetting()
    {
        await StoreReal("ondine", "noir.sav");
        var candidate = (await Dexes.ListCandidatesAsync("ondine")).Single();
        Assert.True((await Dexes.CreateAsync("ondine", candidate.SaveId, candidate.Games[0])).Ok);
        var trainer = (await Dexes.ListAsync("ondine")).Single().PublicSaveLabel;
        SetSorts("sacha", new SortPreferences { LivingDexCompact = true });
        var preferences = Services.GetRequiredService<PreferencesService>();
        var list = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "ondine"));
        list.WaitForAssertion(() => Assert.True(list.Find("#livingdex-compact").HasAttribute("checked")));
        Assert.DoesNotContain(trainer, list.Find(".livingdex-card").TextContent);

        // L'interrupteur change le réglage de sacha (qui regarde), pas celui d'ondine
        await list.Find("#livingdex-compact").ChangeAsync(new() { Value = false });
        Assert.Contains(trainer, list.Find(".livingdex-card").TextContent);
        Assert.False((await preferences.SortsAsync("sacha")).LivingDexCompact);
        await list.Find("#livingdex-compact").ChangeAsync(new() { Value = true });
        Assert.True((await preferences.SortsAsync("sacha")).LivingDexCompact);
        Assert.False((await preferences.SortsAsync("ondine")).LivingDexCompact);
    }

    [Fact]
    public async Task List_CreationRefused_SaysWhy()
    {
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await Dexes.CreateGlobalAsync("sacha"); // créé entre-temps (autre onglet)
        await cut.FindAll("input[name=dexGame]")[0].ChangeAsync(new() { Value = true });
        await cut.Click("Créer");
        cut.WaitForAssertion(() => Assert.Contains("alert-danger", cut.Markup));
        await cut.Find(".alert .btn-close").ClickAsync(new());
    }

    [Fact]
    public async Task Page_FiltersCardColumnsAndDelete()
    {
        AddToBank("sacha", 25, 133);
        var id = (await Dexes.CreateGlobalAsync("sacha")).Id!.Value;
        var cut = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Pokémon de ton stockage interne");

        // Fiche d'un Pokémon possédé
        await cut.Find("button.livingdex-slot").ClickAsync(new());
        cut.WaitForText("Fermer");
        await cut.Click("Fermer");
        await cut.Find("button.livingdex-slot").ClickAsync(new());
        await cut.Find(".collection-backdrop").ClickAsync(new());

        // Modes et filtres (dans l'adresse), colonnes
        await cut.Buttons("Ultime")[0].ClickAsync(new());
        await cut.Buttons("Manquants")[0].ClickAsync(new());
        await cut.Buttons("Tous")[0].ClickAsync(new());
        await cut.Find(".collection-columns input").InputAsync(new() { Value = "5" });
        await cut.Find(".collection-columns input").ChangeAsync(new() { Value = "5" });
        await cut.Instance.OnScreenSizeChanged(1);

        // Suppression : confirmation, annulation, puis pour de bon
        await cut.Click("Supprimer ce living dex");
        cut.WaitForText("Le living dex sera supprimé");
        await cut.Click("Annuler");
        await cut.Click("Supprimer ce living dex");
        await cut.Find(".alert .btn-danger").ClickAsync(new());
        Assert.EndsWith("livingdex", Navigation.Uri);
        Assert.Empty(await Dexes.ListAsync("sacha"));
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Page_FromTheAddress_AndForAGame()
    {
        var shiny = (await Dexes.CreateGlobalAsync("sacha", shiny: true)).Id!.Value;
        foreach (var query in new[] { "?filtre=manquants&mode=ultime", "?filtre=possedes&colonnes=8" })
        {
            Navigation.NavigateTo($"livingdex/{shiny}{query}");
            var page = Render<LivingDexPage>(p => p.Add(x => x.Id, shiny));
            page.WaitForText("chromatiques");
        }

        await StoreReal("sacha", "noir.sav");
        var candidate = (await Dexes.ListCandidatesAsync("sacha")).Single();
        var id = (await Dexes.CreateAsync("sacha", candidate.SaveId, candidate.Games[0])).Id!.Value;
        foreach (var query in new[] { "?mode=regional", "?filtre=possedes", "?filtre=manquants" })
        {
            Navigation.NavigateTo($"livingdex/{id}{query}");
            var cut = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
            cut.WaitForText("Sauvegarde :");
            if (cut.FindAll("button.livingdex-slot").Count > 0)
            {
                await cut.Find("button.livingdex-slot").ClickAsync(new());
                cut.WaitForText("Fermer");
            }
        }

        var missing = Render<LivingDexPage>(p => p.Add(x => x.Id, 9999));
        missing.WaitForText("Ce living dex n'existe plus.");
    }

    [Fact]
    public async Task Visitor_SeesPublicLivingDexes()
    {
        AddToBank("ondine", 120);
        var id = (await Dexes.CreateGlobalAsync("ondine")).Id!.Value;
        var list = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "ondine"));
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll(".livingdex-card")));
        Assert.False(list.HasButton("+ Créer un living dex"));
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        page.WaitForText("du stockage interne de ondine");
        Assert.False(page.HasButton("Supprimer ce living dex"));

        var none = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "pierre"));
        none.WaitForText("pierre n'a pas encore de living dex.");
        UpdateUser("pierre", u => u.Audience = ProfileAudience.Nobody);
        var hidden = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "pierre"));
        hidden.WaitForAssertion(() => Assert.DoesNotContain("living dex", hidden.Text()));
        var hiddenPage = Render<LivingDexPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "pierre"));
        hiddenPage.WaitForAssertion(() => Assert.DoesNotContain("Living dex", hiddenPage.Text()));
    }

    [Fact]
    public async Task Visitor_OpensNoCard_OnceThePageIsClosedToIt()
    {
        AddToBank("ondine", 120, 121);
        var id = (await Dexes.CreateGlobalAsync("ondine")).Id!.Value;
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        page.WaitForAssertion(() => Assert.Equal(2, page.FindAll("button.livingdex-slot").Count));
        await page.Find("button.livingdex-slot").ClickAsync(new());
        page.WaitForText("Fermer");
        await page.Click("Fermer");

        // Nom devenu interdit depuis l'ouverture de la page : ce Pokémon ne se montre plus aux autres.
        using (var db = Db.NewContext())
            db.BankPokemon.Where(b => b.Species == 120).ExecuteUpdate(b => b.SetProperty(x => x.NameHidden, true));
        await page.Find("button.livingdex-slot").ClickAsync(new());
        Assert.DoesNotContain("Fermer", page.Text());

        // Profil fermé depuis : plus rien, pas même la grille.
        UpdateUser("ondine", u => u.Audience = ProfileAudience.Nobody);
        await page.FindAll("button.livingdex-slot")[1].ClickAsync(new());
        page.WaitForAssertion(() => Assert.Empty(page.FindAll(".livingdex-slot")));
        Assert.DoesNotContain("Fermer", page.Text());
    }

    [Fact]
    public async Task List_CreatesTheAllTheMonsLivingDex_OnAStoredWorld()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var stored = await Db.StoredSaves().AddAsync("sacha", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("piglich", 1)));
        Assert.True(stored.Ok, stored.Message);
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");

        // Le groupe « Minecraft », après les générations ; pas parmi les chromatiques
        var minecraft = cut.FindAll(".livingdex-generation-toggle")[^1];
        Assert.Equal("▸Minecraft (1 modpack)", minecraft.TextContent.Trim());
        await minecraft.ClickAsync(new());
        var radio = cut.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons")).QuerySelector("input")!;
        Assert.Equal("minecraft/all-the-mons.png", cut.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons"))
            .QuerySelector("img")!.GetAttribute("src"));
        await radio.ChangeAsync(new() { Value = true });
        cut.WaitForText("Il compte l'équipe et le PC d'un de tes mondes Minecraft stockés");
        cut.WaitForAssertion(() => Assert.Contains("Kantalia", cut.Find("#dexSave").TextContent));
        await cut.Click("Créer");
        Assert.Contains("livingdex/", Navigation.Uri);

        // Sa page : la sauvegarde, les modes du global, Piglich possédé avec son image
        var id = (await Dexes.ListAsync("sacha")).Single().Id;
        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
        page.WaitForText("Sauvegarde : Kantalia · Kantalia.zip");
        Assert.True(page.HasButton("Complet") && page.HasButton("Ultime"));
        Assert.Contains(page.FindAll(".livingdex-slot img"), img => img.GetAttribute("src") == "minecraft/pokemon/piglich.png");

        // Plus de monde libre : le jeu est grisé, rien à choisir
        var list = Render<LivingDexes>();
        await list.Click("+ Créer un living dex");
        await list.FindAll(".livingdex-generation-toggle")[^1].ClickAsync(new());
        Assert.Contains("(déjà créé)", list.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons")).TextContent);
        await list.Click("Chromatique");
        Assert.DoesNotContain(list.FindAll(".livingdex-generation-toggle"), t => t.TextContent.Contains("Minecraft"));
    }

    [Fact]
    public async Task List_AllTheMons_WithoutAWorld_SaysSo()
    {
        Db.OpenAllTheMons(); // ouvert : All the Mons est proposé
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await cut.FindAll(".livingdex-generation-toggle")[^1].ClickAsync(new());
        await cut.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons")).QuerySelector("input")!.ChangeAsync(new() { Value = true });
        cut.WaitForText("Aucun monde All the Mons disponible : stockes-en un dans");
    }
}
