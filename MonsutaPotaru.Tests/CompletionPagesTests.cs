using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>Pages « Complétion (100 %) » : liste (création) et une complétion (sections, filtres, étapes ratées, suppression).</summary>
public sealed class CompletionPagesTests : PageTestContext
{
    private CompletionService Completions => Services.GetRequiredService<CompletionService>();
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    /// <summary>Complétion de Rouge sur la vraie sauvegarde de Rouge de ce compte.</summary>
    private async Task<int> RedCompletion(string owner = "sacha")
    {
        var saveId = await StoreReal(owner, "rouge.sav");
        var created = await Completions.CreateAsync(owner, saveId, LivingDexGame.Red);
        Assert.True(created.Ok, created.Message);
        return created.Id!.Value;
    }

    [Fact]
    public async Task List_CreatesACompletion_OnAStoredSave()
    {
        Db.OpenAllTheMons(); // ouvert : All the Mons est parmi les jeux proposés
        await StoreReal("sacha", "rouge.sav");
        var cut = Render<CompletionList>();
        cut.WaitForText("Tu n'as aucune sauvegarde de suivie.");

        await cut.Click("+ Ajouter une sauvegarde");
        cut.WaitForText("Nouvelle complétion");
        Assert.True(cut.Button("Créer").HasAttribute("disabled"));
        await cut.Click("Annuler");
        await cut.Click("+ Ajouter une sauvegarde");

        // Générations repliées au départ (9, de Rouge à Écarlate / Violet : 37 jeux, puis Minecraft : All the Mons),
        // dépliées une à une par leur titre
        Assert.Empty(cut.FindAll("input[name=completionGame]"));
        Assert.Equal(10, cut.FindAll(".livingdex-generation-toggle").Count);
        Assert.Equal("▸1re génération (3 jeux)", cut.FindAll(".livingdex-generation-toggle")[0].TextContent.Trim());
        foreach (var toggle in Enumerable.Range(0, 10))
            await cut.FindAll(".livingdex-generation-toggle")[toggle].ClickAsync(new());
        Assert.Equal(38, cut.FindAll("input[name=completionGame]").Count);

        // Jaune : pas de sauvegarde ; Rouge : la sauvegarde proposée d'office
        await cut.FindAll("input[name=completionGame]")[2].ChangeAsync(new() { Value = true });
        cut.WaitForText("Aucune sauvegarde de Pokémon Jaune disponible");
        await cut.FindAll("input[name=completionGame]")[0].ChangeAsync(new() { Value = true });
        cut.WaitForAssertion(() => Assert.Contains("rouge.sav", cut.Find("#completionSave").TextContent));
        // Repliée, la 1re génération montre encore le jeu choisi
        await cut.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());
        Assert.Equal(36, cut.FindAll("input[name=completionGame]").Count);
        Assert.Equal("false", cut.FindAll(".livingdex-generation-toggle")[0].GetAttribute("aria-expanded"));
        await cut.Find("#completionSave").ChangeAsync(new() { Value = "0" });
        Assert.True(cut.Button("Créer").HasAttribute("disabled"));
        await cut.Find("#completionSave").ChangeAsync(new() { Value = cut.Find("#completionSave option").GetAttribute("value") });
        await cut.Click("Créer");
        Assert.Contains("completion/", Navigation.Uri);

        // La carte : progression globale et par section ; Rouge est grisé à la création suivante
        var list = Render<CompletionList>();
        list.WaitForText("35,8 %");
        Assert.Contains("Histoire 64,7 %", list.Text());
        Assert.Contains("rouge.sav", list.Text());
        await list.Click("+ Ajouter une sauvegarde");
        await list.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());
        list.WaitForText("Pokémon Rouge (déjà créée)");
        Assert.Equal("Tu as déjà cette complétion", list.Find("label.taken").GetAttribute("title"));
    }

    [Fact]
    public async Task List_RecognisedSaveFirst_TheOtherGameStillOffered()
    {
        // PKHeX lit les deux comme « Rouge / Bleu » ; le site reconnaît Rouge et Bleu (noms des fichiers, Pokémon)
        await StoreReal("sacha", "bleu.sav");
        await StoreReal("sacha", "rouge.sav");
        var cut = Render<CompletionList>();
        await cut.Click("+ Ajouter une sauvegarde");
        await cut.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());

        string[] Offered() => [.. cut.FindAll("#completionSave option").Select(o => o.TextContent)];
        await cut.FindAll("input[name=completionGame]")[0].ChangeAsync(new() { Value = true }); // Rouge
        cut.WaitForAssertion(() => Assert.Equal(["Rouge — Red · rouge.sav", "Bleu — Ghal · bleu.sav"], Offered()));
        await cut.FindAll("input[name=completionGame]")[1].ChangeAsync(new() { Value = true }); // Bleu
        cut.WaitForAssertion(() => Assert.Equal(["Bleu — Ghal · bleu.sav", "Rouge — Red · rouge.sav"], Offered()));
        Assert.Equal(cut.Find("#completionSave option").GetAttribute("value"), cut.Find("#completionSave").GetAttribute("value"));
    }

    [Fact]
    public async Task List_CreationRefused_SaysWhy()
    {
        var saveId = await StoreReal("sacha", "rouge.sav");
        var cut = Render<CompletionList>();
        await cut.Click("+ Ajouter une sauvegarde");
        await cut.FindAll(".livingdex-generation-toggle")[0].ClickAsync(new());
        await cut.FindAll("input[name=completionGame]")[1].ChangeAsync(new() { Value = true }); // Bleu
        cut.WaitForAssertion(() => Assert.False(cut.Button("Créer").HasAttribute("disabled")));
        await Completions.CreateAsync("sacha", saveId, LivingDexGame.Red); // créée entre-temps (autre onglet)
        await cut.Click("Créer");
        cut.WaitForText("Cette sauvegarde a déjà une complétion.");
        await cut.Find(".alert .btn-close").ClickAsync(new());
        Assert.DoesNotContain("alert-danger", cut.Markup);
    }

    [Fact]
    public async Task Page_SectionsFiltersAndDelete()
    {
        var id = await RedCompletion();
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Contains("35,8 %", cut.Text());
        Assert.Equal(["Histoire", "Pokédex", "Dresseurs", "Objets", "Rencontres uniques"],
            cut.FindAll(".completion-section strong").Select(s => s.TextContent));
        // Histoire (par défaut) : une ligne par lieu, repliée, avec son avancement ; aucune étape à l'ouverture
        var argenta = cut.FindAll(".completion-chapter-head").Single(h => h.TextContent.Contains("Argenta"));
        Assert.Equal("1 / 1", argenta.QuerySelector(".completion-chapter-count")!.TextContent);
        Assert.Equal("false", argenta.QuerySelector(".completion-chapter-toggle")!.GetAttribute("aria-expanded"));
        Assert.Empty(cut.FindAll(".completion-step"));
        Assert.True(cut.Button("Tout replier").HasAttribute("disabled"));

        // Tout déplier : tous les lieux de la section dans l'adresse, puis les étapes, faites ou à faire
        var chapters = cut.FindAll(".completion-chapter").Count;
        await cut.Click("Tout déplier");
        Assert.Contains("ouverts=" + string.Join(",", Enumerable.Range(0, chapters)), Uri.UnescapeDataString(Navigation.Uri));
        var open = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        open.WaitForText("Badge Prisme (Érika)");
        Assert.NotEmpty(open.FindAll(".completion-step.done"));
        Assert.NotEmpty(open.FindAll(".completion-step.missing"));
        Assert.True(open.Button("Tout déplier").HasAttribute("disabled"));
        await open.Click("Tout replier");
        Assert.DoesNotContain("ouverts=", Navigation.Uri);

        // Boutons : section et filtre dans l'adresse
        await cut.Click("Dresseurs");
        Assert.Contains("section=dresseurs", Navigation.Uri);
        await cut.Click("Manquantes");
        Assert.Contains("filtre=manquants", Navigation.Uri);
        await cut.Click("Histoire");
        Assert.DoesNotContain("section=", Navigation.Uri);
        await cut.Click("Toutes");
        Assert.DoesNotContain("filtre=", Navigation.Uri);

        // Suppression : confirmation, annulation, puis pour de bon
        await cut.Click("Supprimer cette complétion");
        cut.WaitForText("La complétion sera supprimée");
        await cut.Click("Annuler");
        await cut.Click("Supprimer cette complétion");
        await cut.Find(".alert .btn-danger").ClickAsync(new());
        Assert.EndsWith("completion", Navigation.Uri);
        Assert.Empty(await Completions.ListAsync("sacha"));
    }

    [Theory]
    [InlineData("?section=pokedex", "#025")]
    [InlineData("?section=pokedex&filtre=faits", "#0")]
    [InlineData("?section=dresseurs&filtre=faits", "Rattata, Abo (niv. 11)")]
    [InlineData("?section=objets&filtre=manquants", "CS04 Force")]
    [InlineData("?section=rencontres", "Canarticho (contre Piafabec)")]
    public async Task Page_FromTheAddress(string query, string expected)
    {
        var id = await RedCompletion();
        Navigation.NavigateTo($"completion/{id}{query}&ouverts={EveryChapter}");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText(expected);
        if (query.Contains("pokedex"))
        {
            Assert.Equal(query.Contains("faits") ? 47 : 151, cut.FindAll(".completion-dex .livingdex-slot img[data-remplacement]").Count);
            Assert.Empty(cut.FindAll(".completion-dex-pips")); // une étape par espèce : pas de pastilles
        }
    }

    [Fact]
    public async Task Pokedex_LegendsArceus_OneSlotPerSpecies_WithItsThreeSteps()
    {
        // Légendes Arceus fabriquée : Brindibou et Keunotor capturés (recherche à faire), les autres jamais capturés. Une
        // recherche finie ne se fabrique pas (PKHeX ne fait le rapport que dans une vraie sauvegarde) : voir
        // CompletionGen8Tests.LegendsArceus_DexSlots_OneSlotPerSpecies_KeptWhileAStepIsShown
        var sav = (SAV8LA)SwitchSaves.Arceus();
        sav.PokedexSave.SetPokeObtainFlags(722, 0, 1); // SetCaught ne fait rien dans Légendes Arceus
        sav.PokedexSave.SetPokeObtainFlags(399, 0, 1);
        Assert.True((await StoredSaves.AddAsync("sacha", "legendes-arceus.sav", SwitchSaves.File(sav))).Ok);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.LegendsArceus)).Id!.Value;

        // Une case par espèce de Hisui, trois pastilles ; le compte reste celui des étapes (trois par espèce)
        Navigation.NavigateTo($"completion/{id}?section=pokedex");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("#722");
        var slots = cut.FindAll(".completion-dex .livingdex-slot");
        Assert.Equal(242, slots.Count);
        Assert.Equal("Toutes (726)", cut.Button("Toutes").TextContent.Trim());
        var rowlet = slots.Single(s => s.TextContent.Contains("#722"));
        Assert.DoesNotContain("missing", rowlet.ClassList);
        Assert.Equal("#722 Brindibou — capturé : fait, recherche au niveau 10 : à faire, Parfait : à faire", rowlet.GetAttribute("title"));
        Assert.Equal(["done", "missing", "missing"], rowlet.QuerySelectorAll(".completion-dex-pips span").Select(p => p.ClassName));
        var pikachu = slots.Single(s => s.TextContent.Contains("#025"));
        Assert.Contains("missing", pikachu.ClassList); // grisé tant qu'il n'est pas capturé
        Assert.Equal(["missing", "missing", "missing"], pikachu.QuerySelectorAll(".completion-dex-pips span").Select(p => p.ClassName));

        // Manquants : tant qu'une étape manque (toutes ici), avec ses trois pastilles ; faits : au moins une étape faite
        Navigation.NavigateTo($"completion/{id}?section=pokedex&filtre=manquants");
        var missing = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        missing.WaitForText("#722");
        Assert.Equal(242, missing.FindAll(".completion-dex .livingdex-slot").Count);
        Assert.Equal(["done", "missing", "missing"], missing.FindAll(".completion-dex .livingdex-slot")
            .Single(s => s.TextContent.Contains("#722")).QuerySelectorAll(".completion-dex-pips span").Select(p => p.ClassName));
        Navigation.NavigateTo($"completion/{id}?section=pokedex&filtre=faits");
        var done = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        done.WaitForText("#722");
        Assert.Equal(["#399", "#722"], done.FindAll(".completion-dex .livingdex-slot > span:not(.completion-dex-pips)").Select(s => s.TextContent));
    }

    [Fact]
    public async Task Page_SecondGeneration_SixSectionsAndUnown()
    {
        var saveId = await StoreReal("sacha", "argent.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Silver)).Id!.Value;
        Navigation.NavigateTo($"completion/{id}?section=quetes&ouverts={EveryChapter}");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Pokémon Argent");
        Assert.Contains("Chaque section compte pour un sixième du total.", cut.Text());
        Assert.Equal(6, cut.FindAll(".completion-section").Count);
        Assert.Contains("Capturer Zarbi Z", cut.Text());
        // Chaque Zarbi a l'image de sa lettre (sprites d'Argent)
        Assert.Contains(cut.FindAll(".completion-step img"), i => i.GetAttribute("src") == "images/livingdex/argent/201-z.png");
    }

    [Fact]
    public async Task Page_MissedSteps_AndAnUnreadableSave()
    {
        // Rouge, Giovanni vaincu à la Sylphe SARL sans les Rockets : 30 Rockets ratés (la sauvegarde modifiée en mémoire)
        var data = await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav"));
        Assert.True(SaveUtil.TryGetSaveFile(data, out var sav, "rouge.sav"));
        var giovanni = Gen1CompletionData.RedBlue.Single(r => r.Label == "Libérer la Sylphe SARL (Giovanni vaincu)");
        ((SAV1)sav!).SetEventFlag(int.Parse(giovanni.Done[2..]), true);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge.sav", sav.Write().ToArray())).Ok);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Red)).Id!.Value;

        Navigation.NavigateTo($"completion/{id}?section=dresseurs&filtre=manquants&ouverts={EveryChapter}");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("30 ratés");
        Assert.Equal(30, cut.FindAll(".completion-step.missed").Count);
        Assert.Contains("raté", cut.Find(".completion-step.missed .badge").TextContent);

        // En grille : 30 cases rouges, la bulle dit pourquoi
        await cut.Click("Grille");
        Assert.Equal(30, cut.FindAll(".completion-tile.missed").Count);
        Assert.EndsWith("— raté : plus faisable dans cette partie", cut.Find(".completion-tile.missed").GetAttribute("title"));
        Assert.Equal("✗", cut.Find(".completion-tile.missed .completion-mark").TextContent);

        // Sauvegarde illisible : la page le dit, sans étapes
        using (var db = Db.NewContext())
        {
            db.StoredSaves.Single(s => s.Id == saveId).Data = new byte[16];
            db.SaveChanges();
        }
        Navigation.NavigateTo($"completion/{id}?filtre=faits");
        var broken = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        broken.WaitForText("ne se lit plus");
        Assert.Contains("Rien de fait dans cette section", broken.Text());
        Navigation.NavigateTo($"completion/{id}?filtre=manquants");
        var done = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        done.WaitForText("Section Histoire terminée");

        var missing = Render<CompletionPage>(p => p.Add(x => x.Id, 9999));
        missing.WaitForText("Cette complétion n'existe plus.");
    }

    /// <summary>Lieu de la carte, par le nom que lisent la bulle et le lecteur d'écran (« Argenta : 1 / 2 objectifs faits »).</summary>
    private static AngleSharp.Dom.IElement MapZone(IRenderedComponent<CompletionPage> cut, string zone) =>
        cut.FindAll(".completion-map-zone").Single(z => z.GetAttribute("aria-label")!.StartsWith(zone + " : ", StringComparison.Ordinal));

    [Fact]
    public async Task Map_ColorsEachPlace_LinksToThePlace()
    {
        var id = await RedCompletion();
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Empty(cut.FindAll(".completion-map"));
        // Sous le titre, la carte à gauche de la suppression
        Assert.Equal(["Carte de Kanto", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Kanto");
        Assert.Contains("carte=kanto", Navigation.Uri);

        // Carte ouverte, aucun lieu choisi : la carte seule, pas de sections ni d'étapes
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu pour voir ce qu'il y reste à faire.");
        Assert.Contains("Clique sur un lieu", map.Find(".completion-map-detail").TextContent);
        Assert.Empty(map.FindAll(".completion-section"));
        Assert.Empty(map.FindAll(".completion-chapter"));
        Assert.Equal("true", map.Button("Toute la partie").GetAttribute("aria-pressed"));
        // Villes, routes et pastilles des donjons des routes : ceux des villes sont dans leur ville
        Assert.Equal(43, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(42, map.FindAll("a.completion-map-zone").Count); // Route 7 : rien à faire
        Assert.DoesNotContain(map.FindAll(".completion-map-zone"), z => z.GetAttribute("aria-label")!.StartsWith("Sylphe SARL", StringComparison.Ordinal));
        var moon = MapZone(map, "Mont Sélénite");
        Assert.Contains("spot", moon.ClassList);
        Assert.NotNull(moon.QuerySelector("circle.completion-map-shape"));
        Assert.Contains("carte=kanto&lieu=mont-selenite", moon.GetAttribute("href"));
        Assert.Equal("Mont Sélénite", moon.QuerySelector("text.completion-map-label.spot")!.TextContent);

        // Couleurs : toutes les étapes du lieu, toutes sections confondues (rouge.sav, 4 badges)
        Assert.Contains("done", MapZone(map, "Route 6").ClassList);
        Assert.Equal("Route 6 : 6 / 6 objectifs faits", MapZone(map, "Route 6").GetAttribute("aria-label"));
        Assert.Contains("low", MapZone(map, "Safrania").ClassList); // avec les 51 étapes de la Sylphe SARL
        Assert.Equal("Safrania : 0 / 69 objectifs faits", MapZone(map, "Safrania").QuerySelector("title")!.TextContent);
        Assert.Contains("half", MapZone(map, "Argenta").ClassList);
        Assert.EndsWith("/ 1 objectif fait", MapZone(map, "Plateau Indigo").GetAttribute("aria-label")); // un seul : au singulier
        var route7 = MapZone(map, "Route 7");
        Assert.Equal("g", route7.LocalName);
        Assert.Contains("empty", route7.ClassList);
        Assert.Equal("Route 7 : rien à faire", route7.GetAttribute("aria-label"));
        Assert.Contains("carte=kanto&lieu=carmin-sur-mer", MapZone(map, "Carmin sur Mer").GetAttribute("href"));
        Assert.Empty(map.FindAll(".completion-map-zone.selected"));

        // Toute la partie : la carte se referme, la page habituelle revient
        await map.Click("Toute la partie");
        Assert.DoesNotContain("carte=", Navigation.Uri);
    }

    [Fact]
    public async Task Map_APlace_ItsSectionsWithoutThePokedex_ItsBuildingsAsCategories()
    {
        var id = await RedCompletion();
        Navigation.NavigateTo($"completion/{id}?carte=1&lieu=safrania&section=pokedex");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("0 / 69");
        // À droite de la carte : le lieu, ses sections et ses étapes
        var detail = cut.Find(".completion-map-layout > .completion-map-detail");
        Assert.NotNull(cut.Find(".completion-map-layout > .completion-map"));
        Assert.Equal("Safrania", detail.QuerySelector("h2")!.TextContent);
        Assert.Contains("0 / 69", cut.Find(".completion-map-zone-head").TextContent);
        Assert.Equal("location", MapZone(cut, "Safrania").GetAttribute("aria-current"));
        Assert.Contains("selected", MapZone(cut, "Safrania").ClassList);
        // Le Pokédex n'a pas de lieu : jamais là, même demandé dans l'adresse (la première section du lieu à la place)
        Assert.Equal(["Histoire", "Dresseurs", "Objets", "Rencontres uniques"],
            detail.QuerySelectorAll(".completion-section strong").Select(s => s.TextContent));
        Assert.Equal("true", cut.FindAll(".completion-section")[0].GetAttribute("aria-pressed"));
        Assert.Empty(cut.FindAll(".completion-dex"));
        Assert.NotNull(detail.QuerySelector(".completion-chapters"));
        // Histoire : l'arène de la ville, puis la Sylphe SARL, une catégorie
        Assert.Equal(["Arène", "Sylphe SARL"], cut.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent));

        // Dresseurs : ceux de la ville par sous-lieu, puis la Sylphe SARL ; la section reste dans le lieu
        await cut.Click("Dresseurs");
        Assert.Contains("lieu=safrania", Navigation.Uri);
        Assert.Contains("section=dresseurs", Navigation.Uri);
        Navigation.NavigateTo($"completion/{id}?carte=1&lieu=safrania&section=dresseurs&ouverts=2");
        var trainers = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        trainers.WaitForText("Sylphe SARL");
        Assert.Equal(["Dojo", "Arène", "Sylphe SARL"], trainers.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent));
        // Sylphe SARL ouverte : ses 31 dresseurs, étage par étage, l'étage écrit à côté
        Assert.Equal(31, trainers.FindAll(".completion-step").Count);
        Assert.EndsWith("· 1er étage", trainers.FindAll(".completion-step")[0].TextContent.Trim());
        Assert.EndsWith("· 10e étage", trainers.FindAll(".completion-step")[^1].TextContent.Trim());

        // Un donjon d'une route : sa pastille, ses étapes seulement
        Navigation.NavigateTo($"completion/{id}?carte=1&lieu=mont-selenite");
        var moon = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        moon.WaitForText("Mont Sélénite");
        Assert.Equal("Mont Sélénite", moon.Find(".completion-map-detail h2").TextContent);
        Assert.Contains("selected", MapZone(moon, "Mont Sélénite").ClassList);

        // Un bâtiment d'une ville n'est pas un lieu de la carte : ignoré dans l'adresse
        Navigation.NavigateTo($"completion/{id}?carte=1&lieu=sylphe-sarl");
        var building = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        building.WaitForText("Clique sur un lieu");

        // Un lieu inconnu : ignoré (la carte reste ouverte, sans lieu)
        Navigation.NavigateTo($"completion/{id}?carte=1&lieu=atlantide");
        var unknown = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        unknown.WaitForText("Clique sur un lieu");
        Assert.Empty(unknown.FindAll(".completion-map-zone.selected"));
    }

    [Fact]
    public async Task Map_APlace_ItsCategoriesOpenByDefault_InEachOfItsSections()
    {
        var id = await RedCompletion();
        Navigation.NavigateTo($"completion/{id}?carte=kanto");
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // Le lien d'un lieu déplie toutes les catégories de sa première section (demande de l'utilisateur)
        Navigation.NavigateTo(MapZone(map, "Safrania").GetAttribute("href")!);
        var town = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        town.WaitForText("Sylphe SARL");
        Assert.Equal(["Arène", "Sylphe SARL"], town.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent));
        Assert.All(town.FindAll(".completion-chapter-toggle"), t => Assert.Equal("true", t.GetAttribute("aria-expanded")));
        Assert.NotEmpty(town.FindAll(".completion-step"));
        // Une autre section du lieu : dépliée aussi
        await town.Click("Dresseurs");
        Assert.Contains("section=dresseurs", Navigation.Uri);
        var trainers = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        trainers.WaitForText("Sylphe SARL");
        Assert.Equal(3, trainers.FindAll(".completion-chapter-toggle").Count);
        Assert.All(trainers.FindAll(".completion-chapter-toggle"), t => Assert.Equal("true", t.GetAttribute("aria-expanded")));
        // « Tout replier » reste possible, et toute la partie garde ses lieux repliés
        await trainers.Click("Tout replier");
        Assert.DoesNotContain("ouverts=", Navigation.Uri);
        Navigation.NavigateTo($"completion/{id}?section=dresseurs");
        var whole = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        whole.WaitForText("Sauvegarde :");
        Assert.All(whole.FindAll(".completion-chapter-toggle"), t => Assert.Equal("false", t.GetAttribute("aria-expanded")));
    }

    [Fact]
    public async Task Map_SecondGeneration_JohtoAndKanto_OneButtonEach()
    {
        var saveId = await StoreReal("sacha", "argent.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Silver)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        // Deux cartes, Johto puis Kanto, à gauche de la suppression
        Assert.Equal(["Carte de Johto", "Carte de Kanto", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Johto");
        Assert.Contains("carte=johto", Navigation.Uri);

        // Johto ouverte : son bouton la referme, celui de Kanto reste pour passer à l'autre carte
        var johto = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        johto.WaitForText("Clique sur un lieu");
        Assert.Equal("Carte de Johto", johto.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(["Toute la partie", "Carte de Kanto"], johto.FindAll(".completion-map-button").Select(b => b.TextContent.Trim()));
        Assert.Equal(["true", "false"], johto.FindAll(".completion-map-button").Select(b => b.GetAttribute("aria-pressed")));
        // 20 routes, 10 villes, 10 pastilles (le Lac Colère compris) ; les bâtiments des villes dans leur ville
        Assert.Equal(40, johto.FindAll(".completion-map-zone").Count);
        Assert.Empty(johto.FindAll("g.completion-map-zone")); // tout a un objectif
        Assert.DoesNotContain(johto.FindAll(".completion-map-zone"), z => z.GetAttribute("aria-label")!.StartsWith("Tour Radio", StringComparison.Ordinal));
        Assert.Contains("carte=johto&lieu=mont-creuset", MapZone(johto, "Mont Creuset").GetAttribute("href"));
        Assert.Contains("half", MapZone(johto, "Bourg Geon").ClassList); // argent.sav : au moins la moitié faite
        Assert.Throws<InvalidOperationException>(() => MapZone(johto, "Argenta")); // Kanto n'est pas sur Johto

        // Kanto : la Route 28 et le Mont Argenté ; Lavanville et cinq routes sans objectif, en gris
        await johto.Click("Carte de Kanto");
        Assert.Contains("carte=kanto", Navigation.Uri);
        var kanto = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        kanto.WaitForText("Clique sur un lieu");
        Assert.Equal(["Carte de Johto", "Toute la partie"], kanto.FindAll(".completion-map-button").Select(b => b.TextContent.Trim()));
        Assert.Equal(45, kanto.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Lavanville", "Route 16", "Route 22", "Route 23", "Route 24", "Route 6", "Route 7"],
            kanto.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")![..z.GetAttribute("aria-label")!.IndexOf(" :", StringComparison.Ordinal)]).Order(StringComparer.Ordinal));
        Assert.Contains("carte=kanto&lieu=mont-argente", MapZone(kanto, "Mont Argenté").GetAttribute("href"));
        await kanto.Click("Toute la partie");
        Assert.DoesNotContain("carte=", Navigation.Uri);
    }

    [Fact]
    public async Task Map_SecondGeneration_APlace_OfItsMap_RadioTowerFloorsGoingUp()
    {
        var saveId = await StoreReal("sacha", "argent.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Silver)).Id!.Value;
        // Un lieu sans carte dans l'adresse : la carte qui l'a (Argenta : Kanto)
        Navigation.NavigateTo($"completion/{id}?lieu=argenta");
        var pewter = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        pewter.WaitForText("Argenta");
        Assert.Equal("Carte de Kanto", pewter.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal("Argenta", pewter.Find(".completion-map-detail h2").TextContent);

        // Doublonville, ses dresseurs : la Tour Radio étage par étage, en montant
        Navigation.NavigateTo($"completion/{id}?carte=johto&lieu=doublonville&section=dresseurs");
        var goldenrod = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        goldenrod.WaitForText("Doublonville");
        Assert.Contains("selected", MapZone(goldenrod, "Doublonville").ClassList);
        var places = goldenrod.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).ToList();
        Assert.Equal(["Tour Radio, rez-de-chaussée", "Tour Radio, 1er étage", "Tour Radio, 2e étage", "Tour Radio, 3e étage",
            "Tour Radio, 4e étage"], places.Where(p => p.StartsWith("Tour Radio", StringComparison.Ordinal)));

        // Rosalia, ses objets : la ville, puis la Tour Cendrée et la Tour Ferraille, des catégories
        Navigation.NavigateTo($"completion/{id}?carte=johto&lieu=rosalia&section=objets");
        var ecruteak = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        ecruteak.WaitForText("Tour Ferraille");
        Assert.Equal("Tour Ferraille", ecruteak.FindAll(".completion-chapter-toggle span:last-child")[^1].TextContent);
    }

    [Fact]
    public async Task Map_ThirdGeneration_Hoenn_ChenalsAndPlacesInside()
    {
        var saveId = await StoreReal("sacha", "rubis.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Ruby)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Hoenn", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Hoenn");
        Assert.Contains("carte=hoenn", Navigation.Uri);

        // 34 routes et chenaux, 16 villes, 20 pastilles ; le Chenal 122 seul sans objectif (le Mont Mémoria a sa pastille)
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        Assert.Equal("Carte de Hoenn", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(70, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Chenal 122 : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Contains("carte=hoenn&lieu=chenal-128", MapZone(map, "Chenal 128").GetAttribute("href"));
        Assert.Equal("128", MapZone(map, "Chenal 128").QuerySelector("text")!.TextContent);
        Assert.Throws<InvalidOperationException>(() => MapZone(map, "Zone de Combat")); // Émeraude seulement
        Assert.Contains("done", MapZone(map, "Route 101").ClassList); // rubis.sav : le premier Pokémon reçu, rien d'autre
        Assert.Contains("low", MapZone(map, "Mérouville").ClassList);

        // Nénucrique, ses objets : la ville, puis la Planque, une catégorie, ses sous-sols dans l'ordre
        Navigation.NavigateTo($"completion/{id}?carte=hoenn&lieu=nenucrique&section=objets");
        var lilycove = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        lilycove.WaitForText("Nénucrique");
        Assert.Contains("selected", MapZone(lilycove, "Nénucrique").ClassList);
        var places = lilycove.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).ToList();
        Assert.Equal("Nénucrique", places[0]);
        Assert.Equal("Planque", places[^1]);
    }

    [Fact]
    public async Task Map_FireRed_KantoAndTheSeviiIslands()
    {
        var saveId = await StoreReal("sacha", "rouge-feu.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.FireRed)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Kanto", "Carte des Îles Sevii", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte des Îles Sevii");
        Assert.Contains("carte=iles-sevii", Navigation.Uri);

        // 17 chemins sans numéro, 7 îles, 8 pastilles, tous avec des objectifs
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        Assert.Equal("Carte des Îles Sevii", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(32, map.FindAll(".completion-map-zone").Count);
        Assert.Empty(map.FindAll("g.completion-map-zone"));
        Assert.Contains("carte=iles-sevii&lieu=canyon-sesor", MapZone(map, "Canyon Sesor").GetAttribute("href"));
        Assert.Equal("", MapZone(map, "Canyon Sesor").QuerySelector("text")!.TextContent); // rien d'écrit sur un chemin
        Assert.All(map.FindAll(".completion-map-zone"), z => Assert.Contains("low", z.ClassList)); // rouge-feu.sav : rien aux îles
        Assert.Equal("Île 4 : 0 / 8 objectifs faits", MapZone(map, "Île 4").GetAttribute("aria-label")); // la Grotte de Glace comprise

        // L'Île 4 : la ville, puis la Grotte de Glace, une catégorie
        Navigation.NavigateTo($"completion/{id}?carte=iles-sevii&lieu=ile-4");
        var four = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        four.WaitForText("Île 4");
        Assert.Contains("selected", MapZone(four, "Île 4").ClassList);
        Assert.Equal("Grotte de Glace", four.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).Last());

        // Kanto : 25 routes (dont les Chenaux 19 à 21), 11 villes, 6 pastilles
        Navigation.NavigateTo($"completion/{id}?carte=kanto");
        var kanto = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        kanto.WaitForText("Clique sur un lieu");
        Assert.Equal(42, kanto.FindAll(".completion-map-zone").Count);
        Assert.Equal("20", MapZone(kanto, "Chenal 20").QuerySelector("text")!.TextContent);
        Assert.Empty(kanto.FindAll("g.completion-map-zone"));
        // rouge-feu.sav : le début du jeu (la Forêt de Jade presque finie)
        Assert.Contains("half", MapZone(kanto, "Forêt de Jade").ClassList);
        Assert.Contains("half", MapZone(kanto, "Bourg Palette").ClassList);
        Assert.Contains("low", MapZone(kanto, "Jadielle").ClassList);
        Assert.Equal("Carmin sur Mer : 0 / 39 objectifs faits", MapZone(kanto, "Carmin sur Mer").GetAttribute("aria-label")); // L'Océane comprise
    }

    [Fact]
    public async Task Map_FourthGeneration_Sinnoh_PlacesInsideTheirTownOrLake()
    {
        var saveId = await StoreReal("sacha", "perle.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Pearl)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Sinnoh", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Sinnoh");
        Assert.Contains("carte=sinnoh", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 30 routes et chenaux, le Mont Couronné (un chemin sans numéro), 18 villes, 18 pastilles (Diamant et Perle), tous avec des objectifs
        Assert.Equal("Carte de Sinnoh", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(67, map.FindAll(".completion-map-zone").Count);
        Assert.Empty(map.FindAll("g.completion-map-zone"));
        Assert.Contains("carte=sinnoh&lieu=chenal-223", MapZone(map, "Chenal 223").GetAttribute("href"));
        Assert.Equal("223", MapZone(map, "Chenal 223").QuerySelector("text")!.TextContent);
        Assert.Throws<InvalidOperationException>(() => MapZone(map, "Paradis Fleuri")); // Platine seulement
        // perle.sav : trois badges, la Route 205 finie, rien encore au Mont Couronné
        Assert.Contains("done", MapZone(map, "Route 205").ClassList);
        Assert.Contains("half", MapZone(map, "Vestigion").ClassList);
        Assert.Contains("low", MapZone(map, "Mont Couronné").ClassList);
        Assert.Contains("done", MapZone(map, "Café").ClassList);

        // Le Lac Courage, ses dresseurs : le lac, puis le Restaurant, une catégorie
        Navigation.NavigateTo($"completion/{id}?carte=sinnoh&lieu=lac-courage&section=dresseurs");
        var valor = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        valor.WaitForText("Lac Courage");
        Assert.Contains("selected", MapZone(valor, "Lac Courage").ClassList);
        var places = valor.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).ToList();
        Assert.Equal("Lac Courage", places[0]);
        Assert.Equal("Restaurant", places[^1]);
    }

    [Fact]
    public async Task Map_FifthGeneration_Unova_BuildingsInsideTheirTown()
    {
        var saveId = await StoreReal("sacha", "noir.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Black)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte d'Unys", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte d'Unys");
        Assert.Contains("carte=unys", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 18 routes (dont le Chenal 17), 6 chemins sans numéro (les ponts, la Forêt d'Empoigne), 15 villes, 16 pastilles ;
        // Arabelle, le Pont Sagiciel et le Pont Yoneuve en gris
        Assert.Equal("Carte d'Unys", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(55, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Pont Sagiciel : rien à faire", "Pont Yoneuve : rien à faire", "Arabelle : rien à faire"],
            map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Contains("carte=unys&lieu=chenal-17", MapZone(map, "Chenal 17").GetAttribute("href"));
        Assert.Equal("", MapZone(map, "Pont du Hameau").QuerySelector("text")!.TextContent); // rien d'écrit sur un chemin
        Assert.Throws<InvalidOperationException>(() => MapZone(map, "Forêt Blanche")); // Blanche seulement
        // noir.sav : la Ligue battue, l'après-Ligue à peine commencé
        Assert.Contains("done", MapZone(map, "Volucité").ClassList);
        Assert.Contains("half", MapZone(map, "Ligue Pokémon").ClassList);
        Assert.Contains("low", MapZone(map, "Ville Noire").ClassList);
        Assert.Equal("Méanville : 31 / 145 objectifs faits", MapZone(map, "Méanville").GetAttribute("aria-label")); // les parures du Music-Hall comprises

        // Méanville, ses quêtes : la ville, puis le Music-Hall et le Métro de Combat, une catégorie chacun
        Navigation.NavigateTo($"completion/{id}?carte=unys&lieu=meanville&section=quetes");
        var nimbasa = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        nimbasa.WaitForText("Méanville");
        Assert.Contains("selected", MapZone(nimbasa, "Méanville").ClassList);
        Assert.Equal(["Music-Hall", "Métro de Combat"], nimbasa.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).TakeLast(2));
    }

    [Fact]
    public async Task Map_FifthGeneration_Unova2_TheNewTownsOfTheSouthWest()
    {
        var saveId = await StoreReal("sacha", "noire-2.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Black2)).Id!.Value;
        Navigation.NavigateTo($"completion/{id}?carte=unys");
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 22 routes (dont les Chenaux 17 et 21), 9 chemins sans numéro, 20 villes, 19 pastilles ; le Pont Ferroviaire en gris
        Assert.Equal("Carte d'Unys", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(70, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Pont Ferroviaire : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Throws<InvalidOperationException>(() => MapZone(map, "Route 10")); // plus de Route 10 en Noire 2 / Blanche 2
        Assert.Equal("", MapZone(map, "Aquatube").QuerySelector("text")!.TextContent); // un chemin sans numéro
        // noire-2.sav : le sud-ouest commencé, rien encore à Papeloa ni sur la Route Bardane
        Assert.Contains("half", MapZone(map, "Ondes-sur-Mer").ClassList);
        Assert.Contains("done", MapZone(map, "Grotte Parsemille").ClassList);
        Assert.Contains("low", MapZone(map, "Papeloa").ClassList);
        Assert.Equal("Route Bardane : 0 / 24 objectifs faits", MapZone(map, "Route Bardane").GetAttribute("aria-label")); // les Ruines Enfouies comprises

        // Ondes-sur-Mer : la ville, puis le port et la Z.I., une catégorie chacun (l'histoire et les objets)
        Navigation.NavigateTo($"completion/{id}?carte=unys&lieu=ondes-sur-mer&section=objets");
        var virbank = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        virbank.WaitForText("Ondes-sur-Mer");
        Assert.Contains("selected", MapZone(virbank, "Ondes-sur-Mer").ClassList);
        Assert.Equal("Z.I. d'Ondes-sur-Mer", virbank.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).Last());
    }

    [Fact]
    public async Task Map_SixthGeneration_Kalos_PlacesInsideIllumis()
    {
        var saveId = await StoreReal("sacha", "y.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Y)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Kalos", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Kalos");
        Assert.Contains("carte=kalos", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 22 routes et la Route Victoire (un chemin sans numéro), 17 villes, 13 pastilles ; Bourg Croquis et la Route 1 en gris
        Assert.Equal("Carte de Kalos", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(53, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Route 1 : rien à faire", "Bourg Croquis : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Equal("", MapZone(map, "Route Victoire").QuerySelector("text")!.TextContent);
        Assert.Contains("carte=kalos&lieu=illumis", MapZone(map, "Illumis").GetAttribute("href"));
        // y.sav : le début de l'aventure (Quarellis fini, Neuvartault à moitié, rien encore à Relifac-le-Haut)
        Assert.Contains("done", MapZone(map, "Quarellis").ClassList);
        Assert.Contains("half", MapZone(map, "Neuvartault").ClassList);
        Assert.Contains("low", MapZone(map, "Relifac-le-Haut").ClassList);
        Assert.Equal("Illumis : 8 / 56 objectifs faits", MapZone(map, "Illumis").GetAttribute("aria-label")); // le labo, la gare et les Labos Lysandre compris

        // Illumis, son histoire : la ville, puis le labo, la gare, les Labos Lysandre et le repaire, une catégorie chacun
        Navigation.NavigateTo($"completion/{id}?carte=kalos&lieu=illumis&section=histoire");
        var lumiose = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        lumiose.WaitForText("Illumis");
        Assert.Contains("selected", MapZone(lumiose, "Illumis").ClassList);
        Assert.Equal(["Illumis (labo)", "Labo Platane", "Gare du TMV (Illumis)", "Labos Lysandre", "Repaire Team Flare"],
            lumiose.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).TakeLast(5));
    }

    [Fact]
    public async Task Map_LetsGo_TheKantoOfRedAndBlue_ItsNames_TheExpertsAtTheirPlace()
    {
        // Une sauvegarde de Let's Go Pikachu fabriquée : l'Expert Bulbizarre (Route 4) battu
        var sav = (SAV7b)SwitchSaves.LetsGo();
        sav.EventWork.SetTitleFlag(1);
        var added = await StoredSaves.AddAsync("sacha", "lets-go.sav", sav.Write().ToArray());
        Assert.True(added.Ok, added.Message);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.LetsGoPikachu)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Kanto", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Kanto");
        Assert.Contains("carte=kanto", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 25 routes, 11 villes, 7 pastilles ; la Route 1 en gris (aucun objectif dans Let's Go)
        Assert.Equal(43, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Route 1 : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Equal("20", MapZone(map, "Chenal 20").QuerySelector("text")!.TextContent);
        Assert.Contains("carte=kanto&lieu=grotte-taupiqueur", MapZone(map, "Grotte Taupiqueur").GetAttribute("href"));
        Assert.Equal("Route 4 : 1 / 13 objectifs faits", MapZone(map, "Route 4").GetAttribute("aria-label")); // ses 5 Experts compris

        // La Route 4, ses quêtes : l'Expert Bulbizarre, fait
        Navigation.NavigateTo($"completion/{id}?carte=kanto&lieu=route-4&section=quetes&ouverts={EveryChapter}");
        var route4 = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        route4.WaitForText("Battre l'Expert Bulbizarre");
        Assert.Contains("selected", MapZone(route4, "Route 4").ClassList);
        Assert.DoesNotContain("Battre l'Expert Taupiqueur", route4.Markup); // dans la Grotte Taupiqueur
    }

    [Fact]
    public async Task Map_BrilliantDiamond_TheSinnohOfDiamondAndPearl_ItsNames_TheContestsInUnionpolis()
    {
        // Une sauvegarde de Diamant Étincelant fabriquée : le badge de Pierrick, le Concours Beauté au rang Master
        var sav = (SAV8BS)SwitchSaves.BrilliantDiamond();
        sav.FlagWork.SetSystemFlag(124, true);
        sav.FlagWork.SetSystemFlag(10, true);
        var added = await StoredSaves.AddAsync("sacha", "diamant-etincelant.sav", SwitchSaves.File(sav));
        Assert.True(added.Ok, added.Message);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.BrilliantDiamond)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Sinnoh", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Sinnoh");
        Assert.Contains("carte=sinnoh", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 30 routes et chenaux, le Mont Couronné, 18 villes, 18 pastilles ; la Route 201 en gris (aucun objectif)
        Assert.Equal(67, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Route 201 : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Contains("carte=sinnoh&lieu=parc-rosa-rugosa", MapZone(map, "Parc Rosa Rugosa").GetAttribute("href"));
        Assert.Throws<InvalidOperationException>(() => MapZone(map, "Café")); // Diamant et Perle seulement
        Assert.Contains("low", MapZone(map, "Charbourg").ClassList); // son arène, faite, parmi ses objets

        // Unionpolis, ses quêtes : les concours, celui de la Beauté fait
        Navigation.NavigateTo($"completion/{id}?carte=sinnoh&lieu=unionpolis&section=quetes&ouverts={EveryChapter}");
        var hearthome = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        hearthome.WaitForText("Super Show Concours Beauté : rang Master");
        Assert.Contains("selected", MapZone(hearthome, "Unionpolis").ClassList);
        Assert.Contains("Super Show Concours Grâce : rang Master", hearthome.Markup);
        Assert.DoesNotContain("Zarbi A", hearthome.Markup); // aux Ruines de Bonville
    }

    [Fact]
    public async Task Map_LegendsArceus_Hisui_FiveRegionsAsSurfaces_TheWispsInTheirRegion()
    {
        // Une sauvegarde de Légendes Arceus fabriquée : 2 Flammes Étranges des Plaines Obsidiennes trouvées
        var sav = (SAV8LA)SwitchSaves.Arceus();
        var block = sav.Accessor.GetBlock(0x8B18AC32);
        block.ChangeStoredType(SCTypeCode.UInt32);
        block.SetValue(2u);
        var added = await StoredSaves.AddAsync("sacha", "legendes-arceus.sav", SwitchSaves.File(sav));
        Assert.True(added.Ok, added.Message);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.LegendsArceus)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Hisui", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Hisui");
        Assert.Contains("carte=hisui", Navigation.Uri);

        // Les cinq régions en surfaces coupées à la côte, Rusti-Cité en carré
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        Assert.Equal("regions", map.Find(".completion-map svg").GetAttribute("class")); // le nom des régions en grand
        Assert.Equal(5, map.FindAll(".completion-map-fill").Count);
        Assert.Equal(5, map.FindAll(".completion-map-zone.area .completion-map-edge[clip-path]").Count);
        Assert.Equal(6, map.FindAll(".completion-map-zone").Count);
        Assert.Contains("carte=hisui&lieu=cote-lazuli", MapZone(map, "Côte Lazuli").GetAttribute("href"));
        Assert.StartsWith("Plaines Obsidiennes : 2 / ", MapZone(map, "Plaines Obsidiennes").GetAttribute("aria-label"));
        Assert.Contains("low", MapZone(map, "Plaines Obsidiennes").ClassList);

        // Les Plaines Obsidiennes, leurs quêtes : les deux premières Flammes faites, les Zarbi des Plaines
        Navigation.NavigateTo($"completion/{id}?carte=hisui&lieu=plaines-obsidiennes&section=quetes&ouverts={EveryChapter}");
        var plains = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        plains.WaitForText("Flamme Étrange n° 3 (Plaines Obsidiennes)");
        Assert.Contains("selected", MapZone(plains, "Plaines Obsidiennes").ClassList);
        Assert.Contains("Zarbi E", plains.Markup);
        Assert.DoesNotContain("Flamme Étrange n° 1 (Marais Carmin)", plains.Markup);
    }

    [Fact]
    public async Task Map_Scarlet_PaldeaKitakamiAndTheTerarium_MesaledoWithItsAcademy()
    {
        var added = await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()));
        Assert.True(added.Ok, added.Message);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Scarlet)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Paldea", "Carte de Septentria", "Carte du Terra-Dôme", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Paldea");
        Assert.Contains("carte=paldea", Navigation.Uri);

        // Paldea : 22 zones et 4 mers en surfaces (seules les zones coupées à la côte), 12 villes, 14 pastilles ; rien de
        // fait dans une partie neuve : tout en rouge
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        Assert.Equal(26, map.FindAll(".completion-map-fill").Count);
        Assert.Equal(22, map.FindAll(".completion-map-zone.area .completion-map-edge[clip-path]").Count);
        Assert.Equal(52, map.FindAll(".completion-map-zone").Count);
        Assert.Contains("carte=paldea&lieu=zone-sud-no-1", MapZone(map, "Zone Sud nº 1").GetAttribute("href"));
        Assert.Contains("low", MapZone(map, "Mesaledo").ClassList);

        // Mesaledo : ses étapes, puis l'Académie Orange ; la revanche de Pania dans ses quêtes
        Navigation.NavigateTo($"completion/{id}?carte=paldea&lieu=mesaledo&ouverts={EveryChapter}");
        var town = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        town.WaitForText("Pouvoir chevaucher Koraidon");
        Assert.Contains("selected", MapZone(town, "Mesaledo").ClassList);
        Assert.Contains("Battre Cassiopée (Pania), cheffe de la Team Star", town.Markup);
        Navigation.NavigateTo($"completion/{id}?carte=paldea&lieu=mesaledo&section=quetes&ouverts={EveryChapter}");
        var quests = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        quests.WaitForText("Revanche contre Pania");

        // Le Terra-Dôme : ses quatre biomes, l'Institut Myrtille (le Club de la Ligue dedans)
        Navigation.NavigateTo($"completion/{id}?carte=terra-dome&lieu=institut-myrtille&section=quetes&ouverts={EveryChapter}");
        var dome = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        dome.WaitForText("Club de la Ligue");
        Assert.Equal(4, dome.FindAll(".completion-map-fill").Count);
        Assert.Contains("selected", MapZone(dome, "Institut Myrtille").ClassList);
    }

    [Fact]
    public async Task Map_SixthGeneration_OmegaRubyHoenn_TheMiragesInTheSea()
    {
        var saveId = await StoreReal("sacha", "rubis-omega.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.OmegaRuby)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Hoenn", "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Hoenn");
        Assert.Contains("carte=hoenn", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 34 routes et chenaux, la Route Victoire (un chemin sans numéro), 17 villes, 31 pastilles (dont les dix mirages) ;
        // le Chenal 122 et Rosyères en gris
        Assert.Equal("Carte de Hoenn", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(83, map.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Chenal 122 : rien à faire", "Rosyères : rien à faire"], map.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Contains("carte=hoenn&lieu=plaine-sans-nom", MapZone(map, "Plaine sans Nom").GetAttribute("href"));
        // rubis-omega.sav : la Ligue battue, l'après-Ligue commencé
        Assert.Contains("done", MapZone(map, "Route Victoire").ClassList);
        Assert.Contains("half", MapZone(map, "Atalanopolis").ClassList);
        Assert.Contains("low", MapZone(map, "Pacifiville").ClassList);
        Assert.Equal("Sentier Sinuroc : 22 / 37 objectifs faits", MapZone(map, "Sentier Sinuroc").GetAttribute("aria-label")); // la Planque Magma comprise

        // Atalanopolis, ses objets : la ville, puis son arène et la Grotte Origine, une catégorie chacune
        Navigation.NavigateTo($"completion/{id}?carte=hoenn&lieu=atalanopolis&section=objets");
        var sootopolis = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        sootopolis.WaitForText("Atalanopolis");
        Assert.Contains("selected", MapZone(sootopolis, "Atalanopolis").ClassList);
        Assert.Equal("Grotte Origine", sootopolis.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent).Last());
    }

    [Fact]
    public async Task Map_SeventhGeneration_Sun_OneMapPerIsland_CurvedRoads_ZygardeAtItsPlace()
    {
        // Une sauvegarde de Soleil fabriquée (aucune vraie dans le dépôt) : la Cellule Zygarde n° 3 (Route 1, de jour) ramassée
        var sav = (SAV7SM)SwitchSaves.Sun(); // avec son pied « BEEF », sans lequel SaveUtil ne la reconnaît pas
        sav.EventWork.SetZygardeCell(2, 2);
        var added = await StoredSaves.AddAsync("sacha", "soleil.sav", sav.Write().ToArray());
        Assert.True(added.Ok, added.Message);
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Sun)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Mele-Mele", "Carte d'Akala", "Carte d'Ula-Ula", "Carte de Poni", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte d'Akala");
        Assert.Contains("carte=akala", Navigation.Uri);

        Navigation.NavigateTo($"completion/{id}?carte=mele-mele");
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // Mele-Mele : 3 routes et 2 chemins en courbes, 2 villes, 10 pastilles, toutes avec des objectifs
        Assert.Equal("Carte de Mele-Mele", map.Find(".completion-map svg").GetAttribute("aria-label"));
        // Ses proportions (23 × 20 cases), qui bornent sa largeur pour qu'elle tienne en hauteur dans la fenêtre
        Assert.Equal("--map-ratio: 1.15", map.Find(".completion-map svg").GetAttribute("style"));
        Assert.Equal(17, map.FindAll(".completion-map-zone").Count);
        Assert.Empty(map.FindAll("g.completion-map-zone"));
        Assert.Equal(5, map.FindAll(".completion-map-zone.road").Count);
        Assert.StartsWith("M 11 7.25 C ", MapZone(map, "Route 1").QuerySelector("path")!.GetAttribute("d"));
        // Le numéro d'une route en courbe, écrit après les jonctions ; un chemin n'en a pas
        Assert.Equal(["1", "2", "3"], map.FindAll(".completion-map-label.road").Select(t => t.TextContent));
        Assert.Equal(5, map.FindAll(".completion-map-joint").Count);
        // La Route 1 compte ses quatre cellules de Zygarde (rangées sous « Zygarde » dans les tables)
        Assert.Equal("Route 1 : 1 / 34 objectifs faits", MapZone(map, "Route 1").GetAttribute("aria-label"));
        Assert.Contains("low", MapZone(map, "Route 1").ClassList);

        // La page de la Route 1, ses quêtes : la cellule, de jour, faite
        Navigation.NavigateTo($"completion/{id}?carte=mele-mele&lieu=route-1&section=quetes&ouverts={EveryChapter}");
        var route1 = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        route1.WaitForText("Cellule Zygarde n° 3");
        Assert.Contains("selected", MapZone(route1, "Route 1").ClassList);
        Assert.Contains("jour", route1.Markup);
        Assert.DoesNotContain("Cellule Zygarde n° 15", route1.Markup); // celle de la Route 4, à Akala
    }

    [Fact]
    public async Task Map_SeventhGeneration_UltraSun_FiveMaps_TheUltraSpace()
    {
        var saveId = await StoreReal("sacha", "ultra-soleil.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.UltraSun)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Mele-Mele", "Carte d'Akala", "Carte d'Ula-Ula", "Carte de Poni", "Carte de l'Ultra-Dimension",
            "Supprimer cette complétion"], cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de l'Ultra-Dimension");
        Assert.Contains("carte=ultra-dimension", Navigation.Uri);

        // L'Ultra-Dimension : huit pastilles sur fond violet nuit, leur nom écrit ; rien de fait au début d'Akala
        var space = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        space.WaitForText("Clique sur un lieu");
        Assert.Equal("space", space.Find(".completion-map svg").GetAttribute("class"));
        Assert.Equal(8, space.FindAll(".completion-map-zone.spot").Count);
        Assert.Contains("Ultra-Mégalopole", space.FindAll(".completion-map-label.spot").Select(t => t.TextContent));
        Assert.All(space.FindAll(".completion-map-zone"), z => Assert.Contains("low", z.ClassList));

        // Mele-Mele d'Ultra : la Plage Big Wave en plus, les Abords d'Ekaeka en gris (rangés dans la Route 1)
        Navigation.NavigateTo($"completion/{id}?carte=mele-mele");
        var mele = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        mele.WaitForText("Clique sur un lieu");
        Assert.Equal(["Abords d'Ekaeka : rien à faire"], mele.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Contains("carte=mele-mele&lieu=plage-big-wave", MapZone(mele, "Plage Big Wave").GetAttribute("href"));
        Assert.Contains("half", MapZone(mele, "Lili'i").ClassList); // ultra-soleil.sav : le début d'Akala, Lili'i à moitié
    }

    [Fact]
    public async Task Map_EighthGeneration_Sword_GalarScrolls_OpenZonesAsSurfaces_TheSeasOfTheIsleOfArmor()
    {
        var saveId = await StoreReal("sacha", "epee.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.Sword)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Galar", "Carte de l'Isolarmure", "Carte de Couronneige", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Galar");
        Assert.Contains("carte=galar", Navigation.Uri);

        // Galar défile (plus haute que l'écran) ; les zones des Terres Sauvages en surfaces coupées à la côte : leur couleur
        // dessous, leur lien par-dessus ; grises sans objectif
        var galar = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        galar.WaitForText("Clique sur un lieu");
        Assert.Equal("completion-map scroll", galar.Find("figure").GetAttribute("class"));
        Assert.Single(galar.FindAll("clipPath#completion-map-clip"));
        Assert.Equal(18, galar.FindAll(".completion-map-fill").Count);
        Assert.Equal(18, galar.FindAll(".completion-map-zone.area .completion-map-edge[clip-path]").Count); // la forme coupée, pas le nom
        Assert.Empty(galar.FindAll("[clip-path] .completion-map-label"));
        Assert.Equal("g", MapZone(galar, "Plaine Rocheuse").TagName.ToLowerInvariant());
        Assert.Contains("carte=galar&lieu=prairie-entre-ponts", MapZone(galar, "Prairie Entre-Ponts").GetAttribute("href"));
        Assert.Equal("Prairie Entre-Ponts", MapZone(galar, "Prairie Entre-Ponts").QuerySelector(".completion-map-label.area")!.TextContent);
        Assert.Contains("half", MapZone(galar, "Paddoxton").ClassList); // epee.sav : 3 badges, Paddoxton à moitié

        // L'Isolarmure : ses mers sous la terre, le Taupiqueur d'Alola dans ses zones (epee.sav n'a pas le DLC : tout est à faire)
        Navigation.NavigateTo($"completion/{id}?carte=isolarmure&lieu=plaine-salutation");
        var isle = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        isle.WaitForText("Plaine Salutation");
        Assert.Null(isle.Find("figure").GetAttribute("class")!.Split(' ').FirstOrDefault(c => c == "scroll"));
        Assert.Equal(4, isle.FindAll(".completion-map-zone.water").Count);
        Assert.Equal("location", MapZone(isle, "Plaine Salutation").GetAttribute("aria-current"));
        Assert.All(isle.FindAll(".completion-map-zone"), z => Assert.Contains("low", z.ClassList));
        // Ses étapes, celles du Dojo de la Maîtrise et ses 18 Taupiqueur d'Alola
        var plain = Gen8CompletionData.Sword.Count(r => r.Section != CompletionSection.Pokedex && (r.Zone is "Plaine Salutation" or "Dojo de la Maîtrise"
            || (r.Zone == "Taupiqueur d'Alola" && r.Detail == "Plaine Salutation")));
        Assert.Equal($"Plaine Salutation : 0 / {plain} objectifs faits", MapZone(isle, "Plaine Salutation").GetAttribute("aria-label"));

        // Couronneige : ses zones et la Mer Banquise ; le Grand Antre Dynamax compte dans le Plateau Beau-Gant
        Navigation.NavigateTo($"completion/{id}?carte=couronneige");
        var tundra = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        tundra.WaitForText("Clique sur un lieu");
        Assert.Equal(15, tundra.FindAll(".completion-map-zone.area").Count);
        Assert.Single(tundra.FindAll(".completion-map-zone.water"));
        var plateau = Gen8CompletionData.Sword.Count(r => r.Section != CompletionSection.Pokedex && r.Zone is "Plateau Beau-Gant" or "Grand Antre Dynamax");
        Assert.Equal($"Plateau Beau-Gant : 0 / {plateau} objectifs faits", MapZone(tundra, "Plateau Beau-Gant").GetAttribute("aria-label"));
    }

    [Fact]
    public async Task Map_HeartGold_JohtoAndKanto()
    {
        var saveId = await StoreReal("sacha", "heartgold.sav");
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.HeartGold)).Id!.Value;
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Sauvegarde :");
        Assert.Equal(["Carte de Johto", "Carte de Kanto", "Supprimer cette complétion"],
            cut.FindAll(".livingdex-header .btn").Select(b => b.TextContent.Trim()));
        await cut.Click("Carte de Johto");
        Assert.Contains("carte=johto", Navigation.Uri);

        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        map.WaitForText("Clique sur un lieu");
        // 22 routes et chenaux, 10 villes, 18 pastilles, tous avec des objectifs
        Assert.Equal("Carte de Johto", map.Find(".completion-map svg").GetAttribute("aria-label"));
        Assert.Equal(50, map.FindAll(".completion-map-zone").Count);
        Assert.Empty(map.FindAll("g.completion-map-zone"));
        Assert.Equal("41", MapZone(map, "Chenal 41").QuerySelector("text")!.TextContent);
        // heartgold.sav : Ligue et Red battus ; la Route 31 finie, Mauville à moitié, presque rien sur l'Aquaria
        Assert.Contains("done", MapZone(map, "Route 31").ClassList);
        Assert.Contains("half", MapZone(map, "Mauville").ClassList);
        Assert.Contains("low", MapZone(map, "Aquaria").ClassList);

        // Rosalia : la ville, puis ses tours, une catégorie chacune ; Raikou et Entei (errants) dans la Tour Cendrée
        Navigation.NavigateTo($"completion/{id}?carte=johto&lieu=rosalia&section=rencontres");
        var ecruteak = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        ecruteak.WaitForText("Rosalia");
        Assert.Contains("selected", MapZone(ecruteak, "Rosalia").ClassList);
        Assert.Equal(["Tour Cendrée", "Tour Carillon"], ecruteak.FindAll(".completion-chapter-toggle span:last-child").Select(s => s.TextContent));

        // Kanto (la forme de la carte d'Or, Argent et Cristal) : 25 routes (dont les Chenaux 19 à 21), 11 villes, 8 pastilles ;
        // Lavanville et les Routes 16, 22, 24 en gris
        Navigation.NavigateTo($"completion/{id}?carte=kanto");
        var kanto = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        kanto.WaitForText("Clique sur un lieu");
        Assert.Equal(44, kanto.FindAll(".completion-map-zone").Count);
        Assert.Equal(["Route 16 : rien à faire", "Route 22 : rien à faire", "Route 24 : rien à faire", "Lavanville : rien à faire"],
            kanto.FindAll("g.completion-map-zone").Select(z => z.GetAttribute("aria-label")));
        Assert.Throws<InvalidOperationException>(() => MapZone(kanto, "Rosalia")); // sur la carte de Johto
    }

    /// <summary>Noms des jeux des cartes, dans l'ordre affiché.</summary>
    private static List<string> CardGames(IRenderedComponent<CompletionList> cut) =>
        [.. cut.FindAll(".livingdex-card strong").Select(s => s.TextContent)];

    [Fact]
    public async Task List_Sort_ByGenerationOrCompletion()
    {
        await RedCompletion();
        var silver = await StoreReal("sacha", "argent.sav");
        Assert.True((await Completions.CreateAsync("sacha", silver, LivingDexGame.Silver)).Ok);
        var y = await StoreReal("sacha", "y.sav");
        Assert.True((await Completions.CreateAsync("sacha", y, LivingDexGame.Y)).Ok);
        var listed = await Completions.ListAsync("sacha");
        var byGame = listed.Select(c => c.Game.Name).ToList();
        var byCompletion = CompletionGames.Sort(listed, CompletionSort.Completion, false).Select(c => c.Game.Name).ToList();
        Assert.NotEqual(byGame, byCompletion); // sinon le test ne prouve rien
        for (var i = 1; i < listed.Count; i++)
            Assert.True(CompletionProgress.CompareAverages(listed.Single(c => c.Game.Name == byCompletion[i - 1]).Progress,
                listed.Single(c => c.Game.Name == byCompletion[i]).Progress) <= 0);

        // Par génération (le tri d'origine), puis l'inverse ; par complétion dans les deux sens
        var cut = Render<CompletionList>();
        cut.WaitForAssertion(() => Assert.Equal(byGame, CardGames(cut)));
        Assert.Equal("Ordre croissant", cut.Find(".livingdex-choice button[aria-label]").GetAttribute("aria-label"));
        await cut.Find(".livingdex-choice button[aria-label]").ClickAsync(new());
        Assert.Contains("tri=generation&ordre=desc", Navigation.Uri);
        var descending = Render<CompletionList>();
        descending.WaitForAssertion(() => Assert.Equal(Enumerable.Reverse(byGame), CardGames(descending)));
        await descending.Find("#completionSort").ChangeAsync(new() { Value = "completion" });
        Assert.Contains("tri=completion&ordre=desc", Navigation.Uri);
        var bestFirst = Render<CompletionList>();
        bestFirst.WaitForAssertion(() => Assert.Equal(Enumerable.Reverse(byCompletion), CardGames(bestFirst)));
        Navigation.NavigateTo("completion?tri=completion");
        var worstFirst = Render<CompletionList>();
        worstFirst.WaitForAssertion(() => Assert.Equal(byCompletion, CardGames(worstFirst)));

        // Tri du compte : appliqué sans tri dans l'adresse, et pas écrit quand on y revient
        SetSorts("sacha", new SortPreferences { Completion = new(CompletionSort.Completion, true) });
        Navigation.NavigateTo("completion");
        var fromAccount = Render<CompletionList>();
        fromAccount.WaitForAssertion(() => Assert.Equal(Enumerable.Reverse(byCompletion), CardGames(fromAccount)));
        await fromAccount.Find("#completionSort").ChangeAsync(new() { Value = "generation" });
        Assert.Contains("tri=generation&ordre=desc", Navigation.Uri);
        Navigation.NavigateTo("completion?tri=generation&ordre=desc");
        var back = Render<CompletionList>();
        back.WaitForAssertion(() => Assert.NotEmpty(back.FindAll(".livingdex-card")));
        await back.Find("#completionSort").ChangeAsync(new() { Value = "completion" });
        Assert.DoesNotContain("tri=", Navigation.Uri);
    }

    [Fact]
    public void Sort_ComparesTheExactAverage_AndKeepsTheGameOrderOnTies()
    {
        static CompletionProgress Of(params (int Done, int Total)[] sections) =>
            new([.. sections.Select(s => new CompletionSectionProgress(CompletionSection.Story, s.Done, 0, s.Total))]);
        // 1 / 3 et 2 / 6 : égales ; 333 / 1000 : affichée « 33,3 % » aussi, mais moins
        var third = Of((1, 3), (1, 3));
        var same = Of((2, 6), (0, 0)); // une section vide ne compte pas
        var less = Of((333, 1000));
        Assert.Equal(0, CompletionProgress.CompareAverages(third, same));
        Assert.True(CompletionProgress.CompareAverages(less, third) < 0);
        Assert.Equal(third.Percent, less.Percent);
        Assert.Equal(0, CompletionProgress.CompareAverages(Of(), Of((0, 5))));

        static CompletionSummary Card(LivingDexGame game, CompletionProgress p) => new(0, LivingDexGames.Get(game), "", "", p);
        var cards = new[] { Card(LivingDexGame.Y, third), Card(LivingDexGame.Red, same), Card(LivingDexGame.Gold, less) };
        Assert.Equal([LivingDexGame.Gold, LivingDexGame.Red, LivingDexGame.Y],
            CompletionGames.Sort(cards, CompletionSort.Completion, false).Select(c => c.Game.Game));
        Assert.Equal([LivingDexGame.Red, LivingDexGame.Y, LivingDexGame.Gold],
            CompletionGames.Sort(cards, CompletionSort.Completion, true).Select(c => c.Game.Game));
        Assert.Equal([LivingDexGame.Y, LivingDexGame.Gold, LivingDexGame.Red],
            CompletionGames.Sort(cards, CompletionSort.Generation, true).Select(c => c.Game.Game));
    }

    [Fact]
    public void SortPlaces_ByExactShare_AdventureOrderOnTies_InBothDirections()
    {
        // Lieux dans l'ordre de l'aventure : A 1 / 3, B 2 / 6 (égal à A), C 0 / 2, D 2 / 2
        static CompletionStep Step(string zone, bool done) =>
            new(CompletionSection.Story, zone, null, zone, done ? CompletionState.Done : CompletionState.Missing, 0, 0);
        var steps = new List<CompletionStep>();
        foreach (var (zone, done, total) in new[] { ("A", 1, 3), ("B", 2, 6), ("C", 0, 2), ("D", 2, 2) })
            steps.AddRange(Enumerable.Range(0, total).Select(i => Step(zone, i < done)));
        var places = CompletionGames.Places(steps);
        Assert.Equal([0, 1, 2, 3], places.Select(p => p.Index));
        Assert.Equal([1, 2, 0, 2], places.Select(p => p.Done));
        Assert.Equal(0, CompletionPlace.CompareShares(places[0], places[1]));

        static string Order(IEnumerable<CompletionPlace> p) => string.Concat(p.Select(x => x.Zone));
        var shuffled = new[] { places[3], places[1], places[0], places[2] };
        Assert.Equal("ABCD", Order(CompletionGames.SortPlaces(shuffled, new())));
        Assert.Equal("DCBA", Order(CompletionGames.SortPlaces(shuffled, new(Descending: true))));
        Assert.Equal("CABD", Order(CompletionGames.SortPlaces(shuffled, new(CompletionPlaceSort.Completion))));
        Assert.Equal("DABC", Order(CompletionGames.SortPlaces(shuffled, new(CompletionPlaceSort.Completion, true))));

        // Adresse : une valeur inconnue (trafiquée) donne l'ordre de l'aventure ; rien dans l'adresse : null (celui du compte)
        Assert.Null(SiteSorts.CompletionPlaceFromQuery(new(null, null)));
        Assert.Equal(new CompletionPlaceOrder(CompletionPlaceSort.Completion, true), SiteSorts.CompletionPlaceFromQuery(new("completion", "desc")));
        Assert.Equal(new CompletionPlaceOrder(), SiteSorts.CompletionPlaceFromQuery(new("pirate", "pirate")));
        Assert.Equal(new SortQuery("defaut", "desc"), SiteSorts.CompletionPlaceQuery(new(Descending: true)));
    }

    [Fact]
    public async Task Page_PlacesSorted_FromTheAddressOrTheViewersAccount()
    {
        var id = await RedCompletion();
        static List<string> Places(IRenderedComponent<CompletionPage> cut) =>
            [.. cut.FindAll(".completion-chapter-toggle").Select(b => b.TextContent.Replace("▸", "").Replace("▾", "").Trim())];
        static double Share(AngleSharp.Dom.IElement head)
        {
            var parts = head.QuerySelector(".completion-chapter-count")!.TextContent.Split(" / ");
            return double.Parse(parts[0]) / double.Parse(parts[1]);
        }

        // Par défaut : l'ordre de l'aventure, croissant
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Argenta");
        var adventure = Places(cut);
        Assert.Equal("defaut", cut.Find("#placeSort").GetAttribute("value"));
        Assert.Equal("↑", cut.Find("#placeSort + button").TextContent);

        // Par complétion : choisi dans la liste, gardé dans l'adresse (le sens ne change pas)
        await cut.Find("#placeSort").ChangeAsync(new() { Value = "completion" });
        Assert.Contains("tri=completion", Navigation.Uri);
        Assert.DoesNotContain("ordre=", Navigation.Uri);
        await cut.Find("#placeSort + button").ClickAsync(new());
        Assert.Contains("ordre=desc", Navigation.Uri);

        // Par complétion croissante : les moins avancés d'abord ; décroissante : l'inverse, à égalité dans l'ordre de l'aventure
        Navigation.NavigateTo($"completion/{id}?section=objets&tri=completion");
        var ascending = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        ascending.WaitForText("Bourg Palette");
        var shares = ascending.FindAll(".completion-chapter-head").Select(Share).ToList();
        Assert.Equal(shares.Order(), shares);
        Assert.True(shares[0] < shares[^1]);
        Navigation.NavigateTo($"completion/{id}?section=objets&tri=completion&ordre=desc");
        var descending = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        descending.WaitForText("Bourg Palette");
        Assert.Equal(shares.OrderDescending(), descending.FindAll(".completion-chapter-head").Select(Share));
        Assert.Equal("↓", descending.Find("#placeSort + button").TextContent);

        // Un lieu ouvert le reste quel que soit le tri (rang de l'aventure)
        Navigation.NavigateTo($"completion/{id}?ouverts=0&tri=defaut&ordre=desc");
        var reversed = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        reversed.WaitForText("Argenta");
        Assert.Equal(Enumerable.Reverse(adventure), Places(reversed));
        var first = reversed.FindAll(".completion-chapter").Single(c => c.ClassList.Contains("open"));
        Assert.Contains(adventure[0], first.TextContent);

        // Sans tri dans l'adresse : celui du compte qui regarde ; le choisir à nouveau vide l'adresse
        SetSorts("sacha", new SortPreferences { CompletionPlaces = new(CompletionPlaceSort.Default, true) });
        Navigation.NavigateTo($"completion/{id}");
        var fromAccount = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        fromAccount.WaitForText("Argenta");
        Assert.Equal(Enumerable.Reverse(adventure), Places(fromAccount));
        await fromAccount.Find("#placeSort + button").ClickAsync(new());
        Assert.Contains("tri=defaut", Navigation.Uri); // croissant : plus celui du compte, écrit en entier
        Navigation.NavigateTo($"completion/{id}?tri=defaut");
        var ascendingAgain = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        ascendingAgain.WaitForText("Argenta");
        await ascendingAgain.Find("#placeSort + button").ClickAsync(new());
        Assert.DoesNotContain("tri=", Navigation.Uri);

        // Le Pokédex n'a pas de tri
        Navigation.NavigateTo($"completion/{id}?section=pokedex");
        var dex = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        dex.WaitForText("#151");
        Assert.Empty(dex.FindAll("#placeSort"));
    }

    [Fact]
    public async Task AllTheMons_CreatedOnAStoredWorld_QuestsAdvancementsAndPokedex()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var stored = await Db.StoredSaves().AddAsync("sacha", "Kantalia.zip", CobblemonTests.World());
        Assert.True(stored.Ok, stored.Message);
        var cut = Render<CompletionList>();
        await cut.Click("+ Ajouter une sauvegarde");
        // Le groupe « Minecraft », après les générations
        var minecraft = cut.FindAll(".livingdex-generation-toggle")[^1];
        Assert.Equal("▸Minecraft (1 modpack)", minecraft.TextContent.Trim());
        await minecraft.ClickAsync(new());
        await cut.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons")).QuerySelector("input")!.ChangeAsync(new() { Value = true });
        cut.WaitForAssertion(() => Assert.Contains("Kantalia", cut.Find("#completionSave").TextContent));
        await cut.Click("Créer");
        Assert.Contains("completion/", Navigation.Uri);

        // La carte : chaque section compte pour un tiers
        var list = Render<CompletionList>();
        list.WaitForText("1,1 %");
        Assert.Contains("Quêtes 1,3 %", list.Text());
        Assert.Contains("Succès 1,9 %", list.Text());
        Assert.Contains("Pokédex 0,0 %", list.Text());
        Assert.Equal("1,1 %, moyenne des sections", list.Find(".livingdex-card [role=progressbar]").GetAttribute("aria-valuetext"));

        // La page : trois sections, les quêtes d'abord, par chapitre, le Pokédex en dernier
        var id = (await Completions.ListAsync("sacha")).Single().Id;
        var page = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        page.WaitForText("Sauvegarde : Kantalia · Kantalia.zip");
        Assert.Contains("Chaque section compte pour un tiers du total.", page.Text());
        Assert.Equal(["Quêtes", "Succès", "Pokédex"], page.FindAll(".completion-section strong").Select(s => s.TextContent));
        Assert.Contains("62 / 4656", page.Find(".completion-section").TextContent);
        // Les chapitres, repliés : titre, avancement, barre ; aucune étape affichée
        Assert.Equal(70, page.FindAll(".completion-chapter").Count); // 71 chapitres, « Intro » n'avait que sa note de licence
        Assert.Empty(page.FindAll(".completion-step, .completion-tile"));
        var welcome = page.FindAll(".completion-chapter-head")[0];
        Assert.Equal("Bienvenue", welcome.QuerySelector(".completion-chapter-toggle")!.TextContent.Replace("▸", "").Trim());
        Assert.Equal("1 / 5", welcome.QuerySelector(".completion-chapter-count")!.TextContent);
        Assert.Equal("false", welcome.QuerySelector("button")!.GetAttribute("aria-expanded"));
        Assert.Contains(page.FindAll(".completion-chapter-toggle"), b => b.TextContent.Contains("Cobblemon — Evolution"));

        // Un clic déplie (gardé dans l'adresse), un autre replie
        await page.FindAll(".completion-chapter-toggle")[0].ClickAsync(new());
        Assert.Contains("ouverts=0", Navigation.Uri);
        Navigation.NavigateTo($"completion/{id}?ouverts=0,10");
        var open = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        open.WaitForText("Bienvenue dans All The Mods 10!");
        Assert.Equal(AllTheMonsCompletionData.Quests.Count(q => q.Chapter is 0 or 10), open.FindAll(".completion-step").Count); // Bienvenue et Cobblemon — Evolution
        Assert.Equal("true", open.Find(".completion-chapter-toggle").GetAttribute("aria-expanded"));
        await open.FindAll(".completion-chapter-toggle")[0].ClickAsync(new());
        Assert.Contains("ouverts=10", Navigation.Uri);
        Assert.DoesNotContain("ouverts=0", Navigation.Uri);

        // Changer de section replie tout
        await open.Click("Succès");
        Assert.Contains("section=succes", Navigation.Uri);
        Assert.DoesNotContain("ouverts=", Navigation.Uri);
        await open.Click("Quêtes");
        Assert.DoesNotContain("section=", Navigation.Uri);

        // Filtre : seuls les chapitres qui ont des étapes à montrer ; une quête cachée pas faite garde son secret
        Navigation.NavigateTo($"completion/{id}?section=succes&filtre=faits&ouverts=0");
        var advancements = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        advancements.WaitForText("L'âge de pierre");
        Assert.Equal(5, advancements.FindAll(".completion-step.done").Count); // Minecraft : 5 succès sur 17
        Assert.True(advancements.FindAll(".completion-chapter").Count < 50);
        Assert.DoesNotContain("Bienvenue dans All The Mods 10!", advancements.Text());
        Navigation.NavigateTo($"completion/{id}?ouverts=5"); // Allthemodium : le trident secret
        var secret = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        secret.WaitForText(AllTheMonsCompletion.HiddenQuest);
        Assert.DoesNotContain("Allthemodium Alloy Trident", secret.Text());

        // Le Pokédex : grille d'images, sans tri ni lieux ; capturé, seulement vu, espèces du modpack
        await secret.Click("Pokédex");
        Assert.Contains("section=pokedex", Navigation.Uri);
        var dex = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        dex.WaitForText("#9902");
        Assert.Empty(dex.FindAll("#placeSort, .completion-chapter"));
        var slots = dex.FindAll(".completion-dex .livingdex-slot");
        Assert.Equal(1027, slots.Count);
        Assert.Equal(["#653 Feunnec — capturé"], slots.Where(s => !s.ClassList.Contains("missing")).Select(s => s.GetAttribute("title")));
        Assert.Contains(slots, s => s.GetAttribute("title") == "#133 Évoli — vu, pas encore capturé");
        Assert.Contains(slots, s => s.GetAttribute("title") == "#025 Pikachu — pas encore capturé");
        Assert.Equal("minecraft/pokemon/piglich.png", slots[^2].QuerySelector("img")!.GetAttribute("src"));
        Assert.Equal(GlobalLivingDex.Sprite(GlobalLivingDex.Slots(LivingDexMode.National)[0]), slots[0].QuerySelector("img")!.GetAttribute("src"));
    }

    [Fact]
    public async Task AllTheMons_ListOrGrid_KeptInTheViewersPreferences()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        Assert.True((await Db.StoredSaves().AddAsync("ondine", "Kantalia.zip", CobblemonTests.World())).Ok);
        var saveId = (await Db.StoredSaves().ListAsync("ondine")).Single().Id;
        var id = (await Completions.CreateAsync("ondine", saveId, LivingDexGame.AllTheMons)).Id!.Value;
        var preferences = Services.GetRequiredService<PreferencesService>();

        // Chez un autre joueur : le réglage est celui du joueur connecté (sacha), liste au départ
        Navigation.NavigateTo($"joueurs/ondine/completion/{id}?ouverts=0");
        var page = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        page.WaitForText("Bienvenue dans All The Mods 10!");
        Assert.Equal("true", page.Button("Liste").GetAttribute("aria-pressed"));
        Assert.Empty(page.FindAll(".completion-grid"));

        // Grille : des cases, faites ou à faire ; enregistrée dans le compte de sacha, pas dans celui d'ondine
        await page.Click("Grille");
        Assert.Equal(5, page.FindAll(".completion-grid .completion-tile").Count);
        Assert.Single(page.FindAll(".completion-tile.done"));
        Assert.Equal("true", page.Button("Grille").GetAttribute("aria-pressed"));
        Assert.Equal(CompletionStepsView.Grid, (await preferences.SortsAsync("sacha")).CompletionView);
        Assert.Equal(CompletionStepsView.List, (await preferences.SortsAsync("ondine")).CompletionView);
        var again = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        again.WaitForAssertion(() => Assert.NotEmpty(again.FindAll(".completion-tile")));

        await again.Click("Liste");
        Assert.Equal(CompletionStepsView.List, (await preferences.SortsAsync("sacha")).CompletionView);
        Assert.Empty(again.FindAll(".completion-tile"));

        // Le Pokédex d'un jeu garde sa grille d'images : ni lieux ni bouton Liste / Grille
        var red = await RedCompletion();
        Navigation.NavigateTo($"completion/{red}?section=pokedex");
        var dex = Render<CompletionPage>(p => p.Add(x => x.Id, red));
        dex.WaitForText("#151");
        Assert.False(dex.HasButton("Grille"));
        Assert.False(dex.HasButton("Tout déplier"));
        Assert.Empty(dex.FindAll(".completion-chapter"));
    }

    [Fact]
    public async Task Game_Grid_TilesWithTheirPokemonAndDetail()
    {
        await Services.GetRequiredService<PreferencesService>().SetCompletionViewAsync("sacha", CompletionStepsView.Grid);
        var id = await RedCompletion();

        // Rencontres uniques en grille : l'image du Pokémon (silhouette s'il manque), le texte et sa précision dessous
        Navigation.NavigateTo($"completion/{id}?section=rencontres&ouverts={EveryChapter}");
        var cut = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        cut.WaitForText("Canarticho (contre Piafabec)");
        Assert.Empty(cut.FindAll(".completion-step"));
        var tiles = cut.FindAll(".completion-grid .completion-tile");
        Assert.NotEmpty(tiles);
        Assert.All(tiles, t => Assert.NotNull(t.QuerySelector("img[data-remplacement]")));

        // Objets : la précision du lieu (« sous-sol 2 », « caché ») dans la case et dans sa bulle
        Navigation.NavigateTo($"completion/{id}?section=objets&ouverts={EveryChapter}");
        var items = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        items.WaitForText("CS04 Force");
        var detailed = items.FindAll(".completion-tile").First(t => t.QuerySelector(".completion-tile-detail") is not null);
        var detail = detailed.QuerySelector(".completion-tile-detail")!.TextContent;
        Assert.EndsWith($" · {detail}", detailed.GetAttribute("title"));
        Assert.Empty(items.FindAll(".completion-tile img")); // un objet n'a pas d'image de Pokémon
    }

    /// <summary>« ?ouverts= » de tous les lieux d'une section (un rang de trop ne gêne pas).</summary>
    private static readonly string EveryChapter = string.Join(",", Enumerable.Range(0, 300));

    [Fact]
    public async Task AllTheMons_WorldWithoutProgress_SaysToSendItAgain()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var files = CobblemonTests.Unzip(CobblemonTests.RealZip());
        files.Remove($"advancements/{CobblemonTests.Player}.json");
        files.Remove($"ftbquests/{CobblemonTests.Player}.snbt");
        Assert.True((await Db.StoredSaves().AddAsync("sacha", "Kantalia.zip", CobblemonTests.Zip([.. files.Select(f => (f.Key, f.Value))]))).Ok);
        var saveId = (await Db.StoredSaves().ListAsync("sacha")).Single().Id;
        var id = (await Completions.CreateAsync("sacha", saveId, LivingDexGame.AllTheMons)).Id!.Value;

        var page = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        page.WaitForText(CompletionService.NoProgressNotice);
        Assert.Contains("0,0 %", page.Text());
        // Sur sa page publique (ce que voient les autres), pas ce conseil : ils ne peuvent rien y faire
        var visitor = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "sacha"));
        visitor.WaitForText("Sauvegarde : Kantalia");
        Assert.DoesNotContain(CompletionService.NoProgressNotice, visitor.Text());
    }

    [Fact]
    public async Task AllTheMons_WithoutAWorld_SaysSo()
    {
        Db.OpenAllTheMons(); // ouvert : All the Mons est proposé
        var cut = Render<CompletionList>();
        await cut.Click("+ Ajouter une sauvegarde");
        await cut.FindAll(".livingdex-generation-toggle")[^1].ClickAsync(new());
        await cut.FindAll(".livingdex-game").Single(l => l.TextContent.Contains("All the Mons")).QuerySelector("input")!.ChangeAsync(new() { Value = true });
        cut.WaitForText("Aucun monde All the Mons disponible : stocke ton monde dans");
        Assert.Contains(cut.FindAll(".help-tip-bubble"), b => b.TextContent == "Un monde qui a déjà sa complétion ne compte pas.");
    }

    [Fact]
    public async Task List_CompactMode_HidesTheSaveAndTheSections_KeptInTheAccount()
    {
        var id = await RedCompletion();
        var preferences = Services.GetRequiredService<PreferencesService>();
        var cut = Render<CompletionList>();
        cut.WaitForText("35,8 %");
        Assert.False(cut.Find("#completion-compact").HasAttribute("checked"));
        Assert.Contains("rouge.sav", cut.Find(".livingdex-card").TextContent);
        Assert.Contains("Histoire 64,7 %", cut.Text());

        // Compact : ni fichier ni sections, mais le jeu et la progression totale ; enregistré dans le compte
        await cut.Find("#completion-compact").ChangeAsync(new() { Value = true });
        var card = cut.Find(".livingdex-card").TextContent;
        Assert.DoesNotContain("rouge.sav", card);
        Assert.Empty(cut.FindAll(".completion-card-sections"));
        Assert.Contains("Pokémon Rouge", card);
        Assert.Contains("35,8 %", cut.Text());
        Assert.True((await preferences.SortsAsync("sacha")).CompletionCompact);
        Assert.False((await preferences.SortsAsync("sacha")).LivingDexCompact); // chaque page son réglage

        // Rouverte : compacte d'office ; la page d'une complétion, elle, ne change pas
        var again = Render<CompletionList>();
        again.WaitForAssertion(() => Assert.True(again.Find("#completion-compact").HasAttribute("checked")));
        Assert.DoesNotContain("rouge.sav", again.Find(".livingdex-card").TextContent);
        var page = Render<CompletionPage>(p => p.Add(x => x.Id, id));
        page.WaitForText("rouge.sav");

        await again.Find("#completion-compact").ChangeAsync(new() { Value = false });
        Assert.Contains("Histoire 64,7 %", again.Text());
        Assert.False((await preferences.SortsAsync("sacha")).CompletionCompact);
    }

    [Fact]
    public async Task Visitor_CompactMode_IsTheViewersSetting()
    {
        await RedCompletion("ondine");
        SetSorts("sacha", new SortPreferences { CompletionCompact = true });
        var preferences = Services.GetRequiredService<PreferencesService>();
        var trainer = (await Completions.ListAsync("ondine")).Single().PublicSaveLabel;
        var list = Render<CompletionList>(p => p.Add(x => x.Pseudo, "ondine"));
        list.WaitForAssertion(() => Assert.True(list.Find("#completion-compact").HasAttribute("checked")));
        Assert.DoesNotContain(trainer, list.Find(".livingdex-card").TextContent);
        Assert.Empty(list.FindAll(".completion-card-sections"));

        // L'interrupteur change le réglage de sacha (qui regarde), pas celui d'ondine
        await list.Find("#completion-compact").ChangeAsync(new() { Value = false });
        Assert.Contains(trainer, list.Find(".livingdex-card").TextContent);
        Assert.NotEmpty(list.FindAll(".completion-card-sections"));
        Assert.False((await preferences.SortsAsync("sacha")).CompletionCompact);
        await list.Find("#completion-compact").ChangeAsync(new() { Value = true });
        Assert.True((await preferences.SortsAsync("sacha")).CompletionCompact);
        Assert.False((await preferences.SortsAsync("ondine")).CompletionCompact);
    }

    [Fact]
    public async Task Visitor_SeesPublicCompletions()
    {
        var id = await RedCompletion("ondine");
        var list = Render<CompletionList>(p => p.Add(x => x.Pseudo, "ondine"));
        list.WaitForAssertion(() => Assert.NotEmpty(list.FindAll(".livingdex-card")));
        Assert.False(list.HasButton("+ Ajouter une sauvegarde"));
        Assert.DoesNotContain("rouge.sav", list.Text()); // pas de nom de fichier pour les autres
        Assert.Contains($"joueurs/ondine/completion/{id}", list.Find(".livingdex-card").GetAttribute("href"));
        var page = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        page.WaitForText("Sauvegarde :");
        Assert.DoesNotContain("rouge.sav", page.Text());
        Assert.False(page.HasButton("Supprimer cette complétion"));
        // La carte aussi, ses lieux sur la page de la joueuse
        Navigation.NavigateTo($"joueurs/ondine/completion/{id}?carte=1");
        var map = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        map.WaitForText("Clique sur un lieu");
        Assert.Contains($"joueurs/ondine/completion/{id}?carte=kanto&lieu=argenta", MapZone(map, "Argenta").GetAttribute("href"));

        var none = Render<CompletionList>(p => p.Add(x => x.Pseudo, "pierre"));
        none.WaitForText("pierre n'a aucune sauvegarde de suivie.");
        UpdateUser("ondine", u => u.PublicPages = PublicPages.All & ~PublicPages.Completion); // page décochée
        var hidden = Render<CompletionList>(p => p.Add(x => x.Pseudo, "ondine"));
        hidden.WaitForAssertion(() => Assert.DoesNotContain("complétion", hidden.Text()));
        var hiddenPage = Render<CompletionPage>(p => p.Add(x => x.Id, id).Add(x => x.Pseudo, "ondine"));
        hiddenPage.WaitForAssertion(() => Assert.DoesNotContain("Sauvegarde", hiddenPage.Text()));
    }
}
