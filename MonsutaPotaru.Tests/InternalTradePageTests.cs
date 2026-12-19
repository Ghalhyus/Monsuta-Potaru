using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>Page « Échange interne » : les deux sauvegardes, le Pokémon envoyé, le reçu, la confirmation, et les retours.</summary>
public sealed class InternalTradePageTests : PageTestContext
{
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    /// <summary>Noire 2 de Sacha (Pikachu dans l'équipe, Kadabra en boîte) et de Regis (Stari, Carapuce en boîte).</summary>
    private async Task<(int Sacha, int Regis)> StoreTwo()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "sacha.sav", TradeServiceTests.Bw2("Sacha", 1, [25], 64))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "regis.sav", TradeServiceTests.Bw2("Regis", 2, [120], 7))).Ok);
        var saves = await StoredSaves.ListAsync("sacha");
        return (saves.Single(s => s.FileName == "sacha.sav").Id, saves.Single(s => s.FileName == "regis.sav").Id);
    }

    private static Task Pick<T>(IRenderedComponent<T> cut, string name) where T : IComponent =>
        cut.FindAll(".trade-candidate").First(b => b.TextContent.Contains(name)).ClickAsync(new());

    private async Task<SaveFile> Read(int saveId)
    {
        await using var db = Db.NewContext();
        var save = await db.StoredSaves.SingleAsync(s => s.Id == saveId);
        Assert.True(SaveUtil.TryGetSaveFile(save.Data.ToArray(), out var sav, save.FileName));
        return sav!;
    }

    [Fact]
    public async Task FullTrade_WithBackAtEachStep()
    {
        var (sacha, regis) = await StoreTwo();
        await StoreReal("sacha", "soulsilver.sav"); // seule de sa génération : grisée
        var cut = Render<InternalTrade>();

        // 1. Les deux sauvegardes
        cut.WaitForText("1. Choisis les deux sauvegardes");
        Assert.Contains("(aucune sauvegarde compatible)", cut.Find("select.internal-trade-first").TextContent);
        Assert.True(cut.Find("select.internal-trade-second").HasAttribute("disabled"));
        await cut.Find("select.internal-trade-first").ChangeAsync(new() { Value = sacha.ToString() });
        Assert.Equal(2, cut.FindAll("select.internal-trade-second option").Count); // « Choisis… » et Regis, pas elle-même
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        await cut.Find("select.internal-trade-second").ChangeAsync(new() { Value = regis.ToString() });
        await cut.Click("Valider");
        Assert.EndsWith($"echange-interne?de={sacha}&vers={regis}", Navigation.Uri);

        // 2. Le Pokémon envoyé ; Retour garde les deux sauvegardes
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        await cut.Click("Retour");
        cut.WaitForText("1. Choisis les deux sauvegardes");
        Assert.Equal(regis.ToString(), cut.Find("select.internal-trade-second").GetAttribute("value"));
        await cut.Click("Valider");
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        await Pick(cut, "Kadabra");

        // 3. Le Pokémon reçu ; Retour garde le Kadabra
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        Assert.Contains("en échange de Kadabra", cut.Text());
        await cut.Click("Retour");
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        Assert.Contains("Kadabra", cut.Find(".trade-candidate.selected").TextContent);
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        await Pick(cut, "Stari");

        // 4. Confirmation, évolution annoncée ; Retour garde le Stari
        await cut.Click("Valider");
        cut.WaitForText("Kadabra évoluera en Alakazam");
        await cut.Click("Retour");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        Assert.Contains("Stari", cut.Find(".trade-candidate.selected").TextContent);
        await cut.Click("Valider");
        cut.WaitForText("4. Confirme l'échange");
        await cut.Click("Échanger");
        cut.WaitForText("Échange réussi");
        Assert.Contains("a reçu Kadabra, qui a évolué en Alakazam", cut.Text());

        // Animation : envoi, arrivée, puis l'évolution du Kadabra (le joueur la voit aussi) ; « Passer » la ferme.
        var show = PageTestExtensions.Normalize(cut.Find(".trade-show").TextContent);
        Assert.Contains("Envoi de Kadabra à « Jeu de génération 5 — Regis ».", show);
        Assert.Contains("« Jeu de génération 5 — Regis » t'envoie Stari.", show);
        Assert.Contains("Hein ? Kadabra évolue !", show);
        Assert.Contains("Félicitations ! Ton Kadabra a évolué en Alakazam !", show);
        Assert.Equal(2, cut.FindAll(".trade-show [data-acteur='evolution-0'] img").Count); // avant, après
        await cut.Click("Passer");
        Assert.Empty(cut.FindAll(".trade-show"));

        Assert.Equal(120, (await Read(sacha)).GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(65, (await Read(regis)).GetPartySlotAtIndex(0).Species);

        // « Nouvel échange » d'abord, « Mes sauvegardes » juste après
        Assert.Equal("Nouvel échange", cut.Find("a.btn[href='sauvegardes']").PreviousElementSibling?.TextContent.Trim());
        // Nouvel échange : retour aux sauvegardes, toujours choisies ; elles sont maintenant à télécharger.
        await cut.Click("Nouvel échange");
        cut.WaitForText("1. Choisis les deux sauvegardes");
        cut.WaitForText("pas encore téléchargée");
    }

    [Fact]
    public async Task SearchAndChips_FilterTheGrid_AndStayAtTheirStep()
    {
        var (sacha, regis) = await StoreTwo();
        Navigation.NavigateTo($"echange-interne?de={sacha}&vers={regis}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        Assert.Equal(2, cut.FindAll(".trade-candidate").Count);

        // Recherche de « Ma collection » : espèce ou surnom, sans accent ; plus la place dans la sauvegarde.
        await cut.Find(".picker-toolbar > input").InputAsync(new() { Value = "kada" });
        Assert.Contains("Kadabra", Assert.Single(cut.FindAll(".trade-candidate")).TextContent);
        await cut.Find(".picker-toolbar > input").InputAsync(new() { Value = "boite 1" });
        cut.WaitForText("Aucun Pokémon ne correspond.");
        await cut.Find(".picker-toolbar > input").InputAsync(new() { Value = "" });

        // Pastille « Type : Électrik » : il reste Pikachu ; le Pokémon choisi reste choisi même caché.
        await Pick(cut, "Kadabra");
        await cut.Click("+ Filtre");
        await cut.Click("Type");
        await cut.FindAll(".filter-popover label").First(l => l.TextContent.Contains("Électrik")).QuerySelector("input")!.ChangeAsync(new() { Value = true });
        Assert.Contains("Pikachu", Assert.Single(cut.FindAll(".trade-candidate")).TextContent);
        Assert.Contains("Kadabra", cut.Find(".internal-trade-choice").TextContent);

        // L'étape 3 a ses propres filtres ; au retour, ceux de l'étape 2 sont toujours là.
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        Assert.Equal(2, cut.FindAll(".trade-candidate").Count);
        await cut.Click("Retour");
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        Assert.Contains("Électrik", cut.Find(".filter-chip.active").TextContent);
        Assert.Contains("Pikachu", Assert.Single(cut.FindAll(".trade-candidate")).TextContent);
    }

    [Fact]
    public async Task PairInTheAddress_FromAnotherAccount_IsRefused()
    {
        var (sacha, _) = await StoreTwo();
        var hers = await StoreBw2("ondine", "Ondine");
        Navigation.NavigateTo($"echange-interne?de={sacha}&vers={hers}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("Ces deux sauvegardes ne peuvent pas échanger");
        cut.WaitForText("1. Choisis les deux sauvegardes");
        Assert.Equal(sacha.ToString(), cut.Find("select.internal-trade-first").GetAttribute("value"));

        // Valeur trafiquée dans la liste : la sauvegarde d'Ondine n'est pas retenue.
        await cut.Find("select.internal-trade-second").ChangeAsync(new() { Value = hers.ToString() });
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        await cut.Find("select.internal-trade-first").ChangeAsync(new() { Value = hers.ToString() });
        Assert.True(cut.Find("select.internal-trade-second").HasAttribute("disabled"));
    }

    [Fact]
    public async Task WithoutCompatibleSaves_SaysSo()
    {
        await StoreBw2("sacha", "Sacha");
        await StoreReal("sacha", "soulsilver.sav");
        var cut = Render<InternalTrade>();
        cut.WaitForText("Il te faut deux sauvegardes stockées qui peuvent échanger");
    }

    [Fact]
    public async Task ASaveThatChanged_SendsBackToTheChoice()
    {
        var (sacha, regis) = await StoreTwo();
        Navigation.NavigateTo($"echange-interne?de={sacha}&vers={regis}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        await Pick(cut, "Pikachu");
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        await Pick(cut, "Carapuce");
        await cut.Click("Valider");
        cut.WaitForText("4. Confirme l'échange");

        // La sauvegarde de Regis est mise à jour entre-temps (sa boîte change) : on rechoisit.
        var other = TradeServiceTests.Bw2("Regis", 2, [120]);
        await using (var db = Db.NewContext())
        {
            var save = await db.StoredSaves.SingleAsync(s => s.Id == regis);
            save.Data = other;
            await db.SaveChangesAsync();
        }
        await cut.Click("Échanger");
        cut.WaitForText("a changé depuis le choix");
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        Assert.Empty(cut.FindAll(".trade-candidate.selected"));

        // Une sauvegarde supprimée : retour aux sauvegardes.
        await Pick(cut, "Pikachu");
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        await Pick(cut, "Stari");
        await using (var db = Db.NewContext())
        {
            db.StoredSaves.Remove(await db.StoredSaves.SingleAsync(s => s.Id == regis));
            await db.SaveChangesAsync();
        }
        await cut.Click("Valider");
        cut.WaitForText("n'existe plus");
        cut.WaitForText("Il te faut deux sauvegardes stockées");
    }

    [Fact]
    public async Task AnEggThatWouldLeaveOnlyEggs_IsGreyed()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "sacha.sav", TradeServiceTests.Bw2("Sacha", 1, [25]))).Ok);
        var data = TradeServiceTests.Bw2("Regis", 2, [120]);
        Assert.True(SaveUtil.TryGetSaveFile(data, out var regisSave));
        var egg = SaveSessionTests.CreatePk5(133, 1, "Regis", 9);
        egg.IsEgg = true;
        egg.RefreshChecksum();
        regisSave!.SetBoxSlotAtIndex(egg, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "regis.sav", regisSave.Write().ToArray())).Ok);
        var saves = await StoredSaves.ListAsync("sacha");
        Navigation.NavigateTo($"echange-interne?de={saves[0].Id}&vers={saves[1].Id}");

        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        await Pick(cut, "Pikachu");
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        var eggButton = cut.FindAll(".trade-candidate").Single(b => b.TextContent.Contains("Œuf"));
        Assert.Equal("true", eggButton.GetAttribute("aria-disabled"));
        Assert.Contains("garderait seulement des œufs", eggButton.GetAttribute("title"));
        Assert.Equal(PokemonSprites.EggUrl, eggButton.QuerySelector("img")!.GetAttribute("src")); // l'image de l'œuf, pas celle d'Évoli

        // Grisé, il ne se choisit pas, mais sa fiche s'ouvre (sans rien de son contenu : c'est un œuf)
        await cut.InvokeAsync(() => cut.FindAll(".trade-candidate").Single(b => b.TextContent.Contains("Œuf")).ClickAsync(new()));
        Assert.Empty(cut.FindAll(".trade-candidate.selected"));
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        await cut.InvokeAsync(() => cut.FindAll(".trade-candidate").Single(b => b.TextContent.Contains("Œuf")).DoubleClickAsync(new()));
        Assert.DoesNotContain("Évoli", cut.Find(".collection-dialog").TextContent);
        Assert.Contains("Œuf", cut.Find(".collection-dialog").TextContent);

        // Condensé : une petite case grisée, la raison dans sa bulle
        await cut.ChangeOn("#picker-condense", true);
        var eggSlot = cut.FindAll(".picker-collection .slot").Single(s => s.GetAttribute("title")!.StartsWith("Œuf"));
        Assert.Contains("locked", eggSlot.ClassName);
        Assert.Contains("garderait seulement des œufs", eggSlot.GetAttribute("title"));
    }

    [Fact]
    public async Task DoubleClick_ShowsTheFullCard_OfEachSidesPokemon()
    {
        var (sacha, regis) = await StoreTwo();
        Navigation.NavigateTo($"echange-interne?de={sacha}&vers={regis}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");

        // Ses propres Pokémon : la fiche complète, ID du dresseur compris ; le double clic choisit aussi le Pokémon
        await cut.DoubleClickOn(".trade-candidate", 1);
        await cut.ClickOn(".trade-candidate", 1);
        var dialog = cut.Find(".collection-dialog");
        Assert.Contains("Kadabra", dialog.TextContent);
        Assert.Contains("Ludo (12345)", dialog.TextContent);
        Assert.Contains("Kadabra", cut.Find(".trade-candidate.selected").TextContent);
        await cut.InvokeAsync(() => cut.Find(".collection-dialog button.btn-secondary").ClickAsync(new()));

        // Étape 3 : ceux de la seconde sauvegarde, lus dans celle-ci
        await cut.Click("Valider");
        cut.WaitForText("3. Choisis le Pokémon reçu");
        await cut.ChangeOn("#picker-condense", true);
        await cut.DoubleClickOn(".picker-collection .slot", 1);
        Assert.Contains("Ludo (12345)", cut.Find(".collection-dialog").TextContent);
        Assert.Contains("Carapuce", cut.Find(".collection-dialog").TextContent);
    }

    [Fact]
    public async Task Condensed_HasTheCollectionBar_SortCompactFoldersColumnsAndSearch()
    {
        // Sacha : Pikachu dans l'équipe, puis en boîte Kadabra, Pikachu, Bulbizarre ; son compte trie « Ma collection » par numéro
        Assert.True((await StoredSaves.AddAsync("sacha", "sacha.sav", TradeServiceTests.Bw2("Sacha", 1, [25], 64, 25, 1))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "regis.sav", TradeServiceTests.Bw2("Regis", 2, [120], 7))).Ok);
        var saves = await StoredSaves.ListAsync("sacha");
        SetSorts("sacha", new SortPreferences { TradeCondensed = true, Collection = new(CollectionSortBy.Dex) });
        Navigation.NavigateTo($"echange-interne?de={saves.Single(s => s.FileName == "sacha.sav").Id}&vers={saves.Single(s => s.FileName == "regis.sav").Id}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        string[] Shown() => [.. cut.FindAll(".picker-collection .slot").Select(s => s.GetAttribute("title")!.Split(" · ")[0])];

        // La barre de « Ma collection », sans « Origine » (une seule sauvegarde) ; le tri du compte
        Assert.Empty(cut.FindAll(".picker-toolbar select.collection-filter"));
        Assert.Equal(["Tri : Arrivée", "Tri : Nom", "Tri : N° Pokédex"], cut.FindAll(".picker-toolbar .collection-sort option").Select(o => o.TextContent));
        Assert.Equal("pokedex", cut.Find(".picker-toolbar .collection-sort select").GetAttribute("value"));
        Assert.Equal(["Bulbizarre", "Pikachu", "Pikachu", "Kadabra"], Shown());
        await cut.ChangeOn(".picker-toolbar .collection-sort select", "nom");
        Assert.Equal(["Bulbizarre", "Kadabra", "Pikachu", "Pikachu"], Shown());
        await cut.ClickOn(".picker-toolbar .collection-sort button");
        Assert.Equal("↓ Z → A", cut.Find(".picker-toolbar .collection-sort button").TextContent.Trim());
        Assert.Equal(["Pikachu", "Pikachu", "Kadabra", "Bulbizarre"], Shown());
        await cut.ChangeOn(".picker-toolbar .collection-sort select", "arrivee");
        Assert.Equal(["Pikachu", "Kadabra", "Pikachu", "Bulbizarre"], Shown()); // l'ordre de la sauvegarde : équipe, puis boîtes

        // « Condenser » a pris la place de « Mode compact », juste après le tri : pas de dossiers, pas de quantité
        Assert.Empty(cut.FindAll("#picker-compact, .picker-collection .slot.folder"));
        Assert.NotNull(cut.Find(".picker-toolbar .collection-sort + .collection-compact #picker-condense"));
        Assert.Equal("Condenser", cut.Find("label[for=picker-condense]").TextContent);
        await cut.ClickOn(".picker-collection .slot", 2);
        Assert.Contains("Pikachu", cut.Find(".internal-trade-choice").TextContent);

        // Colonnes au curseur (bornées), recherche
        await cut.InvokeAsync(() => cut.Find(".picker-toolbar input[type=range]").InputAsync(new ChangeEventArgs { Value = "7" }));
        Assert.Contains("--columns: 7", cut.Find(".picker-collection").GetAttribute("style"));
        await cut.InvokeAsync(() => cut.Find(".picker-toolbar input[type=range]").InputAsync(new ChangeEventArgs { Value = "99" }));
        Assert.Contains("--columns: 20", cut.Find(".picker-collection").GetAttribute("style"));
        await cut.InputOn(".picker-toolbar > input", "kada");
        Assert.Equal(["Kadabra"], Shown());
        await cut.InputOn(".picker-toolbar > input", "zzz");
        Assert.Contains("Aucun Pokémon ne correspond.", cut.Text());

        // La recherche vaut aussi en grandes cases
        await cut.ChangeOn("#picker-condense", false);
        Assert.Empty(cut.FindAll(".trade-candidate"));
        await cut.InputOn(".picker-toolbar > input", "bulbi");
        Assert.Contains("Bulbizarre", Assert.Single(cut.FindAll(".trade-candidate")).TextContent);
    }

    [Fact]
    public async Task LargeCells_HaveTheSameBarAndSort_WithoutColumns()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "sacha.sav", TradeServiceTests.Bw2("Sacha", 1, [25], 64, 1))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "regis.sav", TradeServiceTests.Bw2("Regis", 2, [120], 7))).Ok);
        var saves = await StoredSaves.ListAsync("sacha");
        SetSorts("sacha", new SortPreferences { Collection = new(CollectionSortBy.Dex) });
        Navigation.NavigateTo($"echange-interne?de={saves.Single(s => s.FileName == "sacha.sav").Id}&vers={saves.Single(s => s.FileName == "regis.sav").Id}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");
        string[] Shown() => [.. cut.FindAll(".trade-candidate .trade-candidate-name").Select(n => n.TextContent)];
        string[] Bar() => [.. cut.FindAll(".picker-toolbar input:not([type=range]), .picker-toolbar select, .picker-toolbar button").Select(e => e.GetAttribute("aria-label") ?? e.Id ?? e.TextContent.Trim())];

        // Le tri du compte, puis celui choisi dans la barre, gardé en passant d'un affichage à l'autre
        Assert.Equal(["Bulbizarre", "Pikachu", "Kadabra"], Shown());
        await cut.ChangeOn(".picker-toolbar .collection-sort select", "nom");
        Assert.Equal(["Bulbizarre", "Kadabra", "Pikachu"], Shown());
        await cut.ClickOn(".picker-toolbar .collection-sort button");
        Assert.Equal(["Pikachu", "Kadabra", "Bulbizarre"], Shown());

        // La même barre que condensé, sauf le réglage des colonnes
        Assert.Empty(cut.FindAll(".picker-toolbar .collection-columns"));
        var large = Bar();
        await cut.ChangeOn("#picker-condense", true);
        Assert.NotNull(cut.Find(".picker-toolbar .collection-columns input[type=range]"));
        Assert.Equal(["Pikachu", "Kadabra", "Bulbizarre"], cut.FindAll(".picker-collection .slot").Select(s => s.GetAttribute("title")!.Split(" · ")[0]));
        Assert.Equal(large, Bar());
    }

    [Fact]
    public async Task DoubleClick_OnAPokemonThatChangedSinceTheList_SaysSo()
    {
        var (sacha, regis) = await StoreTwo();
        Navigation.NavigateTo($"echange-interne?de={sacha}&vers={regis}");
        var cut = Render<InternalTrade>();
        cut.WaitForText("2. Choisis le Pokémon envoyé");

        // Kadabra quitte la sauvegarde (mise à jour depuis le jeu) après l'affichage de la liste
        var sav = await Read(sacha);
        sav.SetBoxSlotAtIndex(sav.BlankPKM, 0, 0);
        await using (var db = Db.NewContext())
        {
            (await db.StoredSaves.SingleAsync(s => s.Id == sacha)).Data = sav.Write().ToArray();
            await db.SaveChangesAsync();
        }
        await cut.DoubleClickOn(".trade-candidate", 1);
        Assert.Empty(cut.FindAll(".collection-dialog"));
        Assert.Contains("Ce Pokémon a changé depuis l'affichage de la liste", cut.Text());
    }
}
