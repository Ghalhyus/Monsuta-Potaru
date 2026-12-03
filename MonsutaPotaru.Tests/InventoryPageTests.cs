using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Inventaire » : totaux des Pokédollars et des PCo de toutes les sauvegardes (détail par sauvegarde), objets des
/// sauvegardes (onglets, sources, tris, grille), journal, crédit du mode debug.
/// </summary>
public sealed class InventoryPageTests : PageTestContext
{
    private const int PokeBall = 4, Potion = 17, RareCandy = 50, Nugget = 92, OranBerry = 155, Tm01 = 328, HoneClaws = 468; // CT01 de Noir 2 : Aiguisage

    /// <summary>Objets que <see cref="StoreWithItems"/> met dans le sac (clés du site : la CT est rangée par capacité).</summary>
    private static readonly Dictionary<int, int> SampleItems = new()
    {
        [Potion] = 5, [PokeBall] = 12, [RareCandy] = 3, [Nugget] = 2, [OranBerry] = 4, [SaveBag.MachineKey(HoneClaws)] = 1,
    };

    private Task<int> StoreWithItems(string owner = "sacha", string ot = "Ludo") =>
        StoreBw2(owner, ot, 100_000, (Potion, 5), (PokeBall, 12), (RareCandy, 3), (Nugget, 2), (OranBerry, 4), (Tm01, 1));

    private InventoryService InventoryService => Services.GetRequiredService<InventoryService>();

    private static string Normalize(string text) => PageTestExtensions.Normalize(text);

    /// <summary>Montant tel que <see cref="Normalize"/> le rend (espaces insécables remplacées).</summary>
    private static string Money(long amount) => Normalize(InventoryService.FormatMoney(amount));

    /// <summary>Noms des lignes du tableau affiché, dans l'ordre.</summary>
    private static List<string> RowNames(IRenderedComponent<Inventory> cut) =>
        cut.FindAll("tbody tr td:first-child").Select(td => Normalize(td.TextContent)).ToList();

    /// <summary>Stocke une sauvegarde de Noir 2 avec cet argent et ces PCo (métro de combat).</summary>
    private async Task<int> StoreWithBattlePoints(string owner, string ot, uint money, int battlePoints)
    {
        var sav = new PKHeX.Core.SAV5B2W2 { OT = ot, TID16 = 2222, SID16 = (ushort)(ot.Length * 7), PlayedHours = 3, Money = money };
        sav.BattleSubway.BP = battlePoints;
        var result = await StoredSaves.AddAsync(owner, $"{ot}.sav", sav.Write().ToArray());
        Assert.True(result.Ok, result.Message);
        return (await StoredSaves.ListAsync(owner)).Single(s => s.TrainerName == ot).Id;
    }

    /// <summary>Lignes du panneau de détail ouvert : libellé de la sauvegarde, son fichier (sans espace : il est sur la ligne du dessous) et montant.</summary>
    private static List<string> PanelRows(IRenderedComponent<Inventory> cut) =>
        cut.FindAll(".journal-panel li").Select(li => Normalize(li.TextContent)).ToList();

    [Fact]
    public async Task Totals_AddUpTheSaves_AndEachOneOpensItsDetail()
    {
        await StoreWithItems(); // 100 000 ₽, Noir 2 : 0 PCo
        await StoreWithBattlePoints("sacha", "Rival", 25_000, 48);
        await StoredSaves.AddAsync("sacha", "rouge.sav", await File.ReadAllBytesAsync(Path.Combine(AppContext.BaseDirectory, "Sauvegardes", "rouge.sav")));
        var red = (await StoredSaves.ListAsync("sacha")).Single(s => s.FileName == "rouge.sav");
        var redMoney = (await InventoryService.MoneyAsync("sacha")).Saves.Single(s => s.SaveId == red.Id).Money;
        Assert.True(redMoney > 0);
        var cut = Render<Inventory>();

        var totals = cut.FindAll(".inventory-total");
        Assert.Equal([$"Pokédollars {Money(125_000 + redMoney)}", "PCo 48 PCo"],
            totals.Select(t => Normalize(t.TextContent)));

        // Pokédollars : toutes les sauvegardes, de la plus riche à la moins riche ; un second clic ferme
        await cut.FindAll(".inventory-total")[0].ClickAsync(new());
        Assert.Equal("Pokédollars par sauvegarde", cut.Find(".journal-panel h2").TextContent);
        Assert.Equal("true", cut.FindAll(".inventory-total")[0].GetAttribute("aria-expanded"));
        var saves = (await InventoryService.MoneyAsync("sacha")).Saves;
        Assert.Equal(saves.OrderByDescending(s => s.Money).Select(s => $"{s.Label}{s.FileName} {Money(s.Money)}"), PanelRows(cut));
        Assert.Contains($"Jeu de génération 5 — RivalRival.sav {Money(25_000)}", PanelRows(cut));
        await cut.FindAll(".inventory-total")[0].ClickAsync(new());
        Assert.Empty(cut.FindAll(".journal-panel"));

        // PCo : seulement les jeux qui en ont (pas Rouge), puis fermeture par la croix
        await cut.FindAll(".inventory-total")[1].ClickAsync(new());
        Assert.Equal("PCo par sauvegarde", cut.Find(".journal-panel h2").TextContent);
        Assert.Equal(["Jeu de génération 5 — RivalRival.sav 48 PCo", "Jeu de génération 5 — LudoLudo.sav 0 PCo"], PanelRows(cut));
        await cut.Find(".journal-panel .btn-close").ClickAsync(new());
        Assert.Empty(cut.FindAll(".journal-panel"));
    }

    [Fact]
    public async Task Totals_WithoutSave_AreZero_AndTheJournalIsEmpty()
    {
        var cut = Render<Inventory>();
        Assert.Equal(["Pokédollars 0 ₽", "PCo 0 PCo"], cut.FindAll(".inventory-total").Select(t => Normalize(t.TextContent)));
        await cut.FindAll(".inventory-total")[0].ClickAsync(new());
        cut.WaitForText("Aucune sauvegarde stockée.");
        await cut.FindAll(".inventory-total")[1].ClickAsync(new());
        cut.WaitForText("Aucune sauvegarde d'un jeu qui a des PCo.");

        await cut.Click("Journal");
        cut.WaitForText("Aucune opération pour l'instant.");
        await cut.Click("Fermer le journal");
        Assert.DoesNotContain("Journal des opérations", cut.Text());
    }

    [Fact]
    public async Task Journal_ShowsAPayment_WithTheMoneyLeftInTheSave()
    {
        var saveId = await StoreWithItems();
        Assert.True((await Db.PayAsync("sacha", saveId, 30_000)).Ok);
        var cut = Render<Inventory>();
        Assert.Contains(Money(70_000), Normalize(cut.FindAll(".inventory-total")[0].TextContent));

        await cut.Click("Journal");
        cut.WaitForText("Journal des opérations");
        var journal = Normalize(cut.Find(".journal-panel").TextContent);
        Assert.Contains($"-{Money(30_000)}", journal);
        Assert.Contains("Jeu de génération 5 — Ludo", journal);
        Assert.Contains(Money(70_000), journal); // argent laissé dans la sauvegarde
    }

    [Fact]
    public async Task Storage_WithoutItems_SaysWhereTheyComeFrom_AndAnOldSourceShowsEverything()
    {
        // Ancienne adresse (« Interne » n'existe plus) : toutes les sauvegardes
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("inventaire?source=interne");
        var cut = Render<Inventory>();
        cut.WaitForText("Clique sur un objet pour voir dans quelles sauvegardes il se trouve.");
        Assert.Equal(["tout"], cut.FindAll("select.inventory-source option").Select(o => o.GetAttribute("value")));

        foreach (var category in ItemCategories.All)
        {
            await cut.InvokeAsync(() => cut.FindAll("[role=tab]").First(t => t.TextContent.Contains(category.Title)).ClickAsync(new()));
            cut.WaitForText(category.Empty);
        }
    }

    [Fact]
    public async Task Storage_ShowsEachTab_EachSource_SearchAndSorts()
    {
        var saveId = await StoreWithItems();
        var rival = await StoreBw2("sacha", "Rival");
        var cut = Render<Inventory>();
        cut.WaitForAssertion(() => Assert.Contains(cut.FindAll("select.inventory-source option"), o => o.GetAttribute("value") == $"sauvegarde-{saveId}"));

        // « Tout » (par défaut) : les objets des sauvegardes, chacun dans son onglet, cliquables pour voir où ils sont
        Task Tab(string title) => cut.InvokeAsync(() => cut.FindAll("[role=tab]").First(t => t.TextContent.Contains(title)).ClickAsync(new()));
        await Tab("CT");
        Assert.Contains("Aiguisage", Assert.Single(RowNames(cut))); // CT01 de Noir 2
        foreach (var (tab, names) in new (string, string[])[]
                 {
                     ("Pokéballs", ["Poké Ball"]), ("Baies", ["Baie Oran"]), ("Objets", ["Pépite"]), ("Médicaments", ["Potion", "Super Bonbon"]),
                 })
        {
            await Tab(tab);
            Assert.Equal(names, RowNames(cut).Order(StringComparer.Ordinal));
        }
        Assert.Contains("Clique sur un objet pour voir dans quelles sauvegardes il se trouve.", cut.Text());
        await cut.FindAll("table button.btn-link")[0].ClickAsync(new());
        cut.WaitForText("Total");
        Assert.Contains("Ludo", cut.Find(".journal-panel").TextContent);
        await cut.Find(".journal-panel .btn-close").ClickAsync(new());

        // Recherche sans accents, puis rien trouvé
        await cut.Find("input.inventory-search").InputAsync(new() { Value = "SUPER bonbon" });
        Assert.Equal(["Super Bonbon"], RowNames(cut));
        await cut.Find("input.inventory-search").InputAsync(new() { Value = "zzz" });
        cut.WaitForText("Rien ne correspond à « zzz »");
        await cut.Find("input.inventory-search").InputAsync(new() { Value = "" });

        // Tris des médicaments (5 Potion, 3 Super Bonbon) : nom, quantité, par défaut, chacun dans les deux sens
        Task SortBy(string sort) => cut.Find(".inventory-sort select").ChangeAsync(new() { Value = sort });
        Task Flip() => cut.Find(".inventory-sort button").ClickAsync(new());
        foreach (var (sort, ascending) in new[] { ("nom", new[] { "Potion", "Super Bonbon" }), ("quantite", ["Super Bonbon", "Potion"]) })
        {
            await SortBy(sort);
            Assert.Equal(ascending, RowNames(cut));
            await Flip();
            Assert.Equal(ascending.AsEnumerable().Reverse(), RowNames(cut));
            await Flip();
        }
        await SortBy("defaut");
        var byDefault = RowNames(cut);
        await Flip();
        Assert.Equal(byDefault.AsEnumerable().Reverse(), RowNames(cut));

        // Grille : colonnes au curseur, puis automatiques ; détail depuis une tuile
        await cut.Click("Grille");
        Assert.NotEmpty(cut.FindAll(".item-tile"));
        await cut.Find(".inventory-columns input").InputAsync(new() { Value = "4" });
        Assert.Contains("--item-columns: 4", cut.Markup);
        await cut.FindAll("button").First(b => b.TextContent.Trim() == "Auto").ClickAsync(new());
        Assert.DoesNotContain("--item-columns", cut.Markup); // colonnes selon la largeur de la fenêtre
        Assert.Empty(cut.FindAll(".item-grid-fixed"));
        await cut.Find(".item-tile-button").ClickAsync(new());
        cut.WaitForText("Total");
        await cut.Click("Liste");

        // Sac d'une seule sauvegarde (non cliquable), puis toutes de nouveau
        Assert.Equal(["tout", $"sauvegarde-{saveId}", $"sauvegarde-{rival}"], cut.FindAll("select.inventory-source option").Select(o => o.GetAttribute("value")));
        await cut.Find("select.inventory-source").ChangeAsync(new() { Value = $"sauvegarde-{saveId}" });
        cut.WaitForText("Copie de cette sauvegarde sur le serveur.");
        await cut.Click("Grille");
        Assert.NotEmpty(cut.FindAll("div.item-tile"));
        await cut.Click("Liste");
        await cut.Find("select.inventory-source").ChangeAsync(new() { Value = $"sauvegarde-{rival}" });
        cut.WaitForText("Rien dans cette catégorie dans le sac de cette sauvegarde.");
        await cut.Find("select.inventory-source").ChangeAsync(new() { Value = "tout" });
        cut.WaitForText("Clique sur un objet");
    }

    [Fact]
    public async Task Preferences_ViewFromTheBrowser_SortFromTheAccount()
    {
        await StoreWithItems();
        JSInterop.Setup<string?>("localStorage.getItem", "monsuta-potaru.inventaire.affichage").SetResult("grille");
        JSInterop.Setup<string?>("localStorage.getItem", "monsuta-potaru.inventaire.colonnes").SetResult("3");
        SetSorts("sacha", new SortPreferences { Inventory = new Dictionary<ItemCategory, ItemSort> { [ItemCategory.Medicine] = new(ItemSortBy.Quantity, true) } });
        Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>().NavigateTo("inventaire?onglet=medicaments&source=tout");
        var cut = Render<Inventory>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll(".item-tile")));
        Assert.Contains("--item-columns: 3", cut.Markup);
        Assert.Contains("↓ Décroissant", cut.Text());
        Assert.Equal(["Potion", "Super Bonbon"], cut.FindAll(".item-tile").Select(t => t.GetAttribute("title"))); // 5 puis 3

        // Colonnes automatiques : le navigateur dit combien il en tient (watchGridColumns), affiché à côté du curseur
        await cut.FindAll("button").First(b => b.TextContent.Trim() == "Auto").ClickAsync(new());
        await cut.Instance.OnGridColumnsChanged(5);
        Assert.Equal("Auto (5)", cut.Find(".inventory-columns .fw-semibold").TextContent);
        Assert.Equal("5", cut.Find(".inventory-columns input").GetAttribute("value"));
    }

    [Fact]
    public async Task Preferences_Unreadable_AreIgnored()
    {
        UpdateUser("sacha", u => u.SortPreferences = "pas du json"); // tris d'origine
        JSInterop.Setup<string?>("localStorage.getItem", "monsuta-potaru.inventaire.affichage").SetException(new Microsoft.JSInterop.JSException("bloqué"));
        await StoreWithItems();
        var cut = Render<Inventory>();
        cut.WaitForAssertion(() => Assert.NotEmpty(cut.FindAll("tbody tr")));
        Assert.Equal("true", cut.Button("Liste").GetAttribute("aria-pressed")); // affichage d'origine : la liste
        Assert.Empty(cut.FindAll(".item-tile"));
        Assert.Equal("defaut", cut.Find(".inventory-sort select").GetAttribute("value")); // tri d'origine
        Assert.Equal("↑ Croissant", cut.Find(".inventory-sort button").TextContent);
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Sort_FromTheAddress_ElseTheAccount_KeptPerTabForTheVisit()
    {
        await StoreWithItems();
        SetSorts("sacha", new SortPreferences { Inventory = new Dictionary<ItemCategory, ItemSort> { [ItemCategory.Berries] = new(ItemSortBy.Name) } });
        var navigation = Services.GetRequiredService<Microsoft.AspNetCore.Components.NavigationManager>();
        navigation.NavigateTo("inventaire?onglet=objets&tri=quantite&ordre=desc");
        var cut = Render<Inventory>();
        cut.WaitForText("Transfert entre sauvegardes");
        string Order() => cut.Find(".inventory-sort button").TextContent;
        Assert.Equal("↓ Décroissant", Order()); // l'adresse l'emporte

        // Le tri du compte (ici celui d'origine) n'est pas écrit dans l'adresse ; un autre, si
        await cut.Find(".inventory-sort select").ChangeAsync(new() { Value = "defaut" });
        Assert.DoesNotContain("tri=", navigation.Uri);
        Assert.Equal("↑ Croissant", Order());
        await cut.Find(".inventory-sort select").ChangeAsync(new() { Value = "nom" });
        Assert.Contains("tri=nom", navigation.Uri);

        // Baies : le tri du compte (par nom) ; le tri d'origine choisi s'écrit alors en entier
        await cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Baies")).ClickAsync(new());
        Assert.Contains("onglet=baies", navigation.Uri);
        Assert.DoesNotContain("tri=", navigation.Uri);
        Assert.Equal("↑ A → Z", Order());
        await cut.Find(".inventory-sort select").ChangeAsync(new() { Value = "defaut" });
        Assert.Contains("tri=defaut", navigation.Uri);

        // Retour aux objets : le tri choisi pendant la visite revient, dans l'adresse
        await cut.FindAll("[role=tab]").First(t => t.TextContent.Contains("Objets")).ClickAsync(new());
        Assert.Contains("tri=nom", navigation.Uri);
        Assert.Equal("↑ A → Z", Order());
        await cut.Find(".inventory-sort button").ClickAsync(new());
        Assert.Contains("ordre=desc", navigation.Uri);
    }

    [Fact]
    public async Task Visitor_SeesTheInventory_WithHisOwnSorts()
    {
        await StoreWithItems("ondine", "Ondine");
        SetSorts("sacha", new SortPreferences { Inventory = new Dictionary<ItemCategory, ItemSort> { [ItemCategory.Items] = new(ItemSortBy.Name, true) } });
        SetSorts("ondine", new SortPreferences { Inventory = new Dictionary<ItemCategory, ItemSort> { [ItemCategory.Items] = new(ItemSortBy.Quantity) } });
        var cut = Render<Inventory>(p => p.Add(c => c.Pseudo, "ondine"));
        cut.WaitForAssertion(() => Assert.Equal("↓ Z → A", cut.Find(".inventory-sort button").TextContent)); // ceux de sacha
    }

    [Fact]
    public async Task Debug_AddsMoney_ToTheChosenSave()
    {
        MakeAdmin("sacha");
        Assert.True((await Services.GetRequiredService<DebugService>().SetActiveAsync("sacha", true)).Ok);
        var saveId = await StoreWithItems();
        var cut = Render<Inventory>();
        cut.WaitForText("Mode debug");

        // Annuler, puis choisir la sauvegarde qui reçoit
        await cut.Click("+ 10 000 ₽");
        cut.WaitForText("Choisis la sauvegarde qui les reçoit");
        Assert.True(cut.Button("Ajouter").HasAttribute("disabled"));
        await cut.Click("Annuler");
        Assert.Empty(cut.FindAll(".dialog-panel"));
        await cut.Click("+ 10 000 ₽");
        Assert.Empty(cut.FindAll(".dialog-panel .payment-saves button[disabled]")); // prix nul : toutes se choisissent
        Assert.Empty(cut.FindAll(".dialog-panel .small.text-muted.mb-0")); // pas d'avertissement de paiement
        await cut.Find(".dialog-panel .payment-saves button").ClickAsync(new());
        await cut.Click("Ajouter");

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".dialog-panel")));
        Assert.StartsWith("Mode debug : 10 000 ₽ ajoutés à « Jeu de génération 5 — Ludo »", Normalize(cut.Find(".alert-success").TextContent));
        Assert.Contains(Money(110_000), Normalize(cut.FindAll(".inventory-total")[0].TextContent));
        Assert.Equal(110_000, (await InventoryService.MoneyAsync("sacha")).Saves.Single(s => s.SaveId == saveId).Money);
    }

    [Fact]
    public async Task Visitor_SeesAPublicInventory_ReadOnly()
    {
        await StoreWithItems("ondine", "Ondine");
        var cut = Render<Inventory>(p => p.Add(i => i.Pseudo, "ondine"));
        cut.WaitForText("Inventaire");
        Assert.False(cut.HasButton("Journal"));
        Assert.False(cut.HasButton("Transfert entre sauvegardes"));
        cut.WaitForAssertion(() => Assert.Equal(["Toutes les sauvegardes", "Jeu de génération 5 — Ondine"],
            cut.FindAll("select.inventory-source option").Select(o => o.TextContent.Trim()))); // sans le nom du fichier

        // Ses Pokédollars, par sauvegarde, sans les noms de ses fichiers
        Assert.Contains(Money(100_000), Normalize(cut.FindAll(".inventory-total")[0].TextContent));
        await cut.FindAll(".inventory-total")[0].ClickAsync(new());
        Assert.Equal([$"Jeu de génération 5 — Ondine {Money(100_000)}"], PanelRows(cut));
    }

    [Fact]
    public void Visitor_HiddenPlayer_ShowsNothing()
    {
        // Profil privé ou joueur inconnu : même réponse, qui ne dit pas si le joueur existe.
        UpdateUser("ondine", u => u.Audience = ProfileAudience.Nobody);
        var cut = Render<Inventory>(p => p.Add(i => i.Pseudo, "ondine"));
        cut.WaitForText("Joueur introuvable");
        Assert.Contains(PlayerService.HiddenMessage, cut.Text());
        Assert.DoesNotContain("Pokédollars", cut.Text());
        var unknown = Render<Inventory>(p => p.Add(i => i.Pseudo, "personne"));
        unknown.WaitForText("Joueur introuvable");
        Assert.Equal(cut.Text(), unknown.Text());
    }
}
