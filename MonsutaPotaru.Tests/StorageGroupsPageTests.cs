using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using Park = MonsutaPotaru.Components.Pages.Park;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Groupes du stockage interne dans les pages : « Mes groupes » (création, nom, suppression, déplacement), et le choix du
/// groupe dans « Dépôt / Retrait », les living dex globaux, « Ma collection », la GTS et le Parc.
/// </summary>
public sealed class StorageGroupsPageTests : PageTestContext
{
    private StorageGroupService Groups => Services.GetRequiredService<StorageGroupService>();
    private LivingDexService Dexes => Services.GetRequiredService<LivingDexService>();

    private async Task<int> Create(string name, string owner = "sacha")
    {
        var result = await Groups.CreateAsync(owner, name);
        Assert.True(result.Ok, result.Message);
        return result.Id!.Value;
    }

    private int? GroupOf(int pokemonId)
    {
        using var db = Db.NewContext();
        return db.BankPokemon.Single(p => p.Id == pokemonId).StorageGroupId;
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> ColumnSlots(IRenderedComponent<StorageGroups> cut, int side) =>
        cut.FindAll($".storage-column[data-side='{side}'] .box-grid .slot");

    private static List<string> GroupNames(IRenderedComponent<StorageGroups> cut) =>
        cut.FindAll(".storage-group strong").Select(s => s.TextContent).ToList();

    // ---------- « Mes groupes » ----------

    [Fact]
    public async Task Page_CreatesRenamesAndDeletesGroups()
    {
        var ids = AddToBank("sacha", 25, 133);
        var cut = Render<StorageGroups>();
        cut.WaitForAssertion(() => Assert.Equal(["Stockage interne"], GroupNames(cut)));
        Assert.Contains("2 Pokémon", cut.Find(".storage-group").TextContent);
        Assert.Empty(cut.Find(".storage-group").QuerySelectorAll("button")); // « Stockage interne » : ni renommé, ni supprimé

        await cut.Find(".storage-group-create input").ChangeAsync(new() { Value = "Chromas" });
        await cut.Find(".storage-group-create").SubmitAsync();
        cut.WaitForText("Groupe « Chromas » créé.");
        Assert.Equal(["Stockage interne", "Chromas"], GroupNames(cut));
        // Les deux colonnes montraient « Stockage interne » : celle de droite passe au nouveau groupe.
        Assert.Equal(["", $"groupe-{(await Groups.ListAsync("sacha"))[1].Id}"], cut.FindAll(".storage-column select").Select(s => s.GetAttribute("value")));
        await cut.Find(".storage-group-create input").ChangeAsync(new() { Value = "stockage interne" });
        await cut.Find(".storage-group-create").SubmitAsync();
        cut.WaitForText("« Stockage interne » est le nom du groupe par défaut : choisis-en un autre.");

        await cut.Click("Renommer");
        await cut.Find(".storage-group form input").ChangeAsync(new() { Value = "Chromatiques" });
        await cut.Find(".storage-group form").SubmitAsync();
        cut.WaitForText("Groupe « Chromas » renommé en « Chromatiques ».");
        Assert.Equal(["Stockage interne", "Chromatiques"], GroupNames(cut));

        // Un Pokémon et un living dex dans le groupe : la confirmation les annonce, puis le Pokémon revient.
        var shiny = (await Groups.ListAsync("sacha"))[1].Id!.Value;
        await Groups.MoveAsync("sacha", [ids[0]], shiny);
        await Dexes.CreateGlobalAsync("sacha", groupId: shiny);
        cut.Dispose();
        cut = Render<StorageGroups>();
        cut.WaitForText("Chromatiques");
        Assert.Contains("Living dex global", cut.FindAll(".storage-group")[1].TextContent);
        await cut.Click("Supprimer");
        cut.WaitForText("Le groupe « Chromatiques » va être supprimé. Son Pokémon ira dans « Stockage interne ». Son Living dex global sera supprimé aussi.");
        await cut.Click("Supprimer le groupe");
        cut.WaitForText("Groupe « Chromatiques » supprimé. Son Pokémon est dans « Stockage interne ». Son living dex a été supprimé.");
        Assert.Equal(["Stockage interne"], GroupNames(cut));
        Assert.Null(GroupOf(ids[0]));
        Assert.Empty(await Dexes.ListAsync("sacha"));
    }

    [Fact]
    public async Task Page_MovesPokemon_WithTheButtonAndByDragging()
    {
        var ids = AddToBank("sacha", 25, 133, 1);
        var shiny = await Create("Chromatiques");
        var cut = Render<StorageGroups>();
        // À gauche « Stockage interne », à droite le premier groupe créé.
        cut.WaitForAssertion(() => Assert.Equal(3, ColumnSlots(cut, 0).Count));
        Assert.Contains("Ce groupe est vide.", cut.Find(".storage-column[data-side='1']").TextContent);
        Assert.Equal($"groupe-{shiny}", cut.Find(".storage-column[data-side='1'] select").GetAttribute("value"));

        // Bouton : deux Pokémon choisis (Ctrl+clic) partent à droite.
        Assert.True(cut.Find(".storage-column[data-side='0'] .storage-move").HasAttribute("disabled"));
        await ColumnSlots(cut, 0)[0].ClickAsync(new());
        await ColumnSlots(cut, 0)[1].ClickAsync(new() { CtrlKey = true });
        Assert.Equal("Déplacer (2) →", cut.Find(".storage-column[data-side='0'] .storage-move").TextContent.Trim());
        await cut.Find(".storage-column[data-side='0'] .storage-move").ClickAsync(new());
        cut.WaitForText("2 Pokémon déplacés dans « Chromatiques ».");
        Assert.Equal((1, 2), (ColumnSlots(cut, 0).Count, ColumnSlots(cut, 1).Count));
        Assert.Equal(2, ids.Count(id => GroupOf(id) == shiny));

        // Glisser-déposer : de droite à gauche ; la colonne d'arrivée attend le Pokémon.
        await ColumnSlots(cut, 1)[0].DragStartAsync(new());
        Assert.Contains("drop-active", cut.Find(".storage-column[data-side='0']").ClassName);
        Assert.Contains("Lâche ici pour déplacer dans « Stockage interne »", cut.Markup);
        await cut.Find(".storage-column[data-side='0']").DropAsync(new());
        cut.WaitForText("1 Pokémon déplacé dans « Stockage interne ».");
        Assert.Equal((2, 1), (ColumnSlots(cut, 0).Count, ColumnSlots(cut, 1).Count));

        // Le même groupe des deux côtés : rien à déplacer ; recherche et sélection d'une page entière.
        await cut.Find(".storage-column[data-side='1'] select").ChangeAsync(new() { Value = "" });
        await cut.FindAll(".storage-column[data-side='0'] .btn-link")[0].ClickAsync(new());
        Assert.True(cut.Find(".storage-column[data-side='0'] .storage-move").HasAttribute("disabled"));
        Assert.Contains("Choisis un autre groupe", cut.Find(".storage-column[data-side='0'] .storage-move").GetAttribute("title"));
        await cut.Find(".storage-column[data-side='0'] input").InputAsync(new() { Value = "zzz" });
        cut.WaitForText("Aucun Pokémon ne correspond.");
    }

    [Fact]
    public async Task Page_ShowsTheCard_OnDoubleClick_AndSelectsARange()
    {
        AddToBank("sacha", 25, 133, 1);
        await Create("Chromatiques");
        var cut = Render<StorageGroups>();
        cut.WaitForAssertion(() => Assert.Equal(3, ColumnSlots(cut, 0).Count));
        await ColumnSlots(cut, 0)[0].ClickAsync(new());
        await ColumnSlots(cut, 0)[2].ClickAsync(new() { ShiftKey = true });
        Assert.Equal("Déplacer (3) →", cut.Find(".storage-column[data-side='0'] .storage-move").TextContent.Trim());
        await cut.Find("#groups-multi").ChangeAsync(new() { Value = true });
        await ColumnSlots(cut, 0)[1].ClickAsync(new());
        Assert.Equal("Déplacer (2) →", cut.Find(".storage-column[data-side='0'] .storage-move").TextContent.Trim());

        await ColumnSlots(cut, 0)[0].DoubleClickAsync(new());
        Assert.NotNull(cut.Find(".collection-dialog"));
        await cut.Click("Fermer");
        Assert.Empty(cut.FindAll(".collection-dialog"));
    }

    // ---------- « Dépôt / Retrait » ----------

    [Fact]
    public async Task Bank_DepositsIntoTheChosenGroup()
    {
        var shiny = await Create("Chromatiques");
        Assert.True((await StoredSaves.AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save())).Ok);
        var cut = Render<Bank>();
        await cut.Find("#bank-save").FocusInAsync(new());
        await cut.Find("#bank-save").InputAsync(new() { Value = "noir2" });
        await cut.Find(".save-combobox-list [role=option]").MouseDownAsync(new());
        cut.WaitForText("Sauvegarde ouverte");

        Assert.Equal(["Stockage interne (0)", "Chromatiques (0)"], cut.FindAll("#bank-group option").Select(o => o.TextContent));
        await cut.Find("#bank-group").ChangeAsync(new() { Value = $"groupe-{shiny}" });
        cut.WaitForText("Le groupe « Chromatiques » est vide.");
        await cut.FindAll(".row > section:first-child .box-grid .slot")[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        Assert.Contains("va dans « Chromatiques »", cut.Find(".pending-item .slot").GetAttribute("title"));
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur.");

        Assert.Single(cut.FindAll(".bank-zone .box-grid .slot")); // le groupe affiché
        Assert.Equal(["Pikachu"], (await Services.GetRequiredService<BankService>().ListAsync("sacha", groupId: shiny)).Select(p => p.SpeciesName));
        Assert.Empty(await Services.GetRequiredService<BankService>().ListAsync("sacha"));
    }

    // ---------- Living dex globaux ----------

    private static Task ChooseShinyGlobal(IRenderedComponent<LivingDexes> cut) =>
        cut.FindAll(".livingdex-game").First(l => l.TextContent.Contains("Living dex global chromatique")).QuerySelector("input")!
            .ChangeAsync(new() { Value = true });

    [Fact]
    public async Task LivingDexes_CreatesAGlobalOnAFreeGroup()
    {
        var shiny = await Create("Chromatiques");
        Assert.True((await Dexes.CreateGlobalAsync("sacha")).Ok); // « Stockage interne » est pris
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await cut.Click("Chromatique");
        await ChooseShinyGlobal(cut);
        cut.WaitForAssertion(() => Assert.Equal(["Chromatiques (0)"], cut.FindAll("#dexGroup option").Select(o => o.TextContent)));
        Assert.False(cut.Button("Créer").HasAttribute("disabled"));
        await cut.Click("Créer");
        var created = (await Dexes.ListAsync("sacha")).Single(d => d.Game.Game == LivingDexGame.GlobalShiny);
        Assert.Equal("Chromatiques, chromatiques", created.SaveLabel);
        Assert.Equal(shiny, (await Dexes.GetAsync("sacha", created.Id))!.StorageGroupId);
    }

    [Fact]
    public async Task LivingDexes_WithoutAFreeGroup_PointsToMyGroups()
    {
        Assert.True((await Dexes.CreateGlobalAsync("sacha")).Ok);
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");
        await cut.Click("Chromatique");
        await ChooseShinyGlobal(cut);
        cut.WaitForText("Tous tes groupes servent déjà à un living dex");
        Assert.NotNull(cut.Find("a[href='groupes']"));
        Assert.True(cut.Button("Créer").HasAttribute("disabled"));
    }

    [Fact]
    public async Task LivingDexPage_ChangesTheCountedGroup()
    {
        var dexGroup = await Create("Living dex");
        var taken = await Create("Chromatiques");
        var pikachu = AddToBank("sacha", 25)[0];
        await Groups.MoveAsync("sacha", [pikachu], dexGroup);
        var id = (await Dexes.CreateGlobalAsync("sacha")).Id!.Value;
        Assert.True((await Dexes.CreateGlobalAsync("sacha", shiny: true, groupId: taken)).Ok);

        var page = Render<LivingDexPage>(p => p.Add(x => x.Id, id));
        page.WaitForText("Pokémon de ton stockage interne, tous jeux confondus");
        // Ses choix : son groupe et les groupes libres (pas celui du global chromatique).
        Assert.Equal(["Stockage interne (0)", "Living dex (1)"], page.FindAll("#dexGroup option").Select(o => o.TextContent));
        await page.Find("#dexGroup").ChangeAsync(new() { Value = $"groupe-{dexGroup}" });
        page.WaitForText("Ce living dex compte maintenant les Pokémon du groupe « Living dex ».");
        Assert.Contains("Pokémon de ton groupe « Living dex », tous jeux confondus", page.Markup);
        Assert.Contains("1 / 1025", page.Markup);
    }

    // ---------- « Ma collection », GTS, Parc ----------

    [Fact]
    public async Task Collection_FiltersByGroup_AndNamesItInTheBubble()
    {
        var ids = AddToBank("sacha", 25, 133);
        var shiny = await Create("Chromatiques");
        await Groups.MoveAsync("sacha", [ids[1]], shiny);
        var cut = Render<Collection>();
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".collection .slot").Count));
        Assert.Equal(["Tout", "Stockage interne", "Groupe « Chromatiques »"], cut.FindAll(".collection-toolbar select.collection-filter option").Select(o => o.TextContent));

        await cut.Find(".collection-toolbar select.collection-filter").ChangeAsync(new() { Value = $"groupe-{shiny}" });
        Assert.Contains($"source=groupe-{shiny}", Services.GetRequiredService<NavigationManager>().Uri);
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".collection .slot")));
        Assert.EndsWith("— groupe « Chromatiques »", cut.Find(".collection .slot").GetAttribute("title"));
        await cut.Find(".collection-toolbar select.collection-filter").ChangeAsync(new() { Value = "banque" });
        cut.WaitForAssertion(() => Assert.DoesNotContain("groupe", cut.Find(".collection .slot").GetAttribute("title")));
    }

    [Fact]
    public async Task Gts_RetrievesIntoAGroup_AndThePickerListsTheGroups()
    {
        var ids = AddToBank("sacha", 25);
        var shiny = await Create("Chromatiques");
        var gts = Services.GetRequiredService<GtsService>();
        Assert.True((await gts.DepositAsync("sacha", ids[0], new GtsWanted(1))).Ok);
        var offer = (await gts.MyOffersAsync("sacha")).Single();
        Assert.True((await gts.CancelAsync("sacha", offer.Id)).Ok);

        var cut = Render<Gts>();
        cut.WaitForText("Boîte de réception");
        Assert.Equal(["Stockage interne", "Chromatiques"], cut.FindAll("select.gts-destination option").Select(o => o.TextContent));
        await cut.Find("select.gts-destination").ChangeAsync(new() { Value = $"groupe-{shiny}" });
        await cut.Click("Récupérer");
        cut.WaitForText("est dans ton groupe « Chromatiques ».");
        var back = (await Services.GetRequiredService<BankService>().ListAsync("sacha", groupId: shiny)).Single();

        // Le choix d'un Pokémon à déposer propose les groupes dans « Origine ».
        await cut.Click("Déposer un Pokémon");
        cut.WaitForAssertion(() => Assert.Contains("Groupe « Chromatiques »", cut.Find(".collection-toolbar select.collection-filter").TextContent));
        await cut.Find(".collection-toolbar select.collection-filter").ChangeAsync(new() { Value = "banque" });
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".collection-picker .slot")));
        await cut.Find(".collection-toolbar select.collection-filter").ChangeAsync(new() { Value = $"groupe-{shiny}" });
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".collection-picker .slot")));
        Assert.True(back.Id > 0);
    }

    [Fact]
    public async Task Gts_RefusesAGroupOfAnotherAccount()
    {
        var ids = AddToBank("sacha", 25);
        var hers = await Create("Les miens", "ondine");
        var gts = Services.GetRequiredService<GtsService>();
        Assert.True((await gts.DepositAsync("sacha", ids[0], new GtsWanted(1))).Ok);
        var offer = (await gts.MyOffersAsync("sacha")).Single();
        Assert.True((await gts.CancelAsync("sacha", offer.Id)).Ok);
        var item = (await gts.InboxAsync("sacha")).Single();

        Assert.Equal(StorageGroupService.MissingGroupMessage, (await gts.RetrieveAsync("sacha", item.Id, null, hers)).Message);
        Assert.Single(await gts.InboxAsync("sacha"));
    }

    [Fact]
    public async Task Park_ChooserFiltersByOrigin()
    {
        RealSavesTests.WebRootWithImages();
        var ids = AddToBank("sacha", 25, 133, 1);
        var shiny = await Create("Chromatiques");
        await Groups.MoveAsync("sacha", [ids[2]], shiny);
        var cut = Render<Park>();
        await cut.Click("Choisir des Pokémon");
        cut.WaitForAssertion(() => Assert.Equal(3, cut.FindAll(".park-candidates .slot").Count));
        Assert.Equal(["Toute la collection", "Stockage interne", "Groupe « Chromatiques »", "💾 Sauvegardes stockées"],
            cut.FindAll("select.park-origin option").Select(o => o.TextContent));
        await cut.Find("select.park-origin").ChangeAsync(new() { Value = $"groupe-{shiny}" });
        Assert.Single(cut.FindAll(".park-candidates .slot"));
        await cut.Find("select.park-origin").ChangeAsync(new() { Value = "banque" });
        Assert.Equal(2, cut.FindAll(".park-candidates .slot").Count);
        await cut.Find("select.park-origin").ChangeAsync(new() { Value = "sauvegardes" });
        Assert.Empty(cut.FindAll(".park-candidates .slot"));
    }
}
