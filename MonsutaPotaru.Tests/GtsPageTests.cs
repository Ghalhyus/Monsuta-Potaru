using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « GTS » : dépôt depuis la collection (grisés, critères), recherche, échange par un autre joueur, boîte de réception
/// tenue à jour en direct, récupération ; et l'annonce des offres dans la confirmation de suppression d'une sauvegarde.
/// </summary>
public sealed class GtsPageTests : PageTestContext
{
    private GtsService Gts => Services.GetRequiredService<GtsService>();

    private static Task Slot<T>(IRenderedComponent<T> cut, string name) where T : IComponent =>
        cut.FindAll(".collection-picker .slot").First(s => (s.GetAttribute("title") ?? "").Contains(name)).ClickAsync(new());

    [Fact]
    public async Task Deposit_Search_Accept_AndRetrieve()
    {
        // Sacha dépose le Kadabra de sa Noire 2 contre un Machopeur.
        Assert.True((await StoredSaves.AddAsync("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [25], 64))).Ok);
        var cut = Render<Gts>();
        cut.WaitForText("Aucune offre en ligne.");
        Assert.Contains("0 / 5", cut.Text());
        await cut.Click("Déposer un Pokémon");
        cut.WaitForText("1. Choisis le Pokémon à déposer");
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        cut.WaitForAssertion(() => Assert.Equal(2, cut.FindAll(".collection-picker .slot").Count));
        await cut.Find(".collection-toolbar input").InputAsync(new ChangeEventArgs { Value = "kada" }); // la recherche de « Ma collection »
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".collection-picker .slot")));
        // Double clic : la fiche complète du Pokémon, comme dans « Ma collection » ; « Fermer » la referme
        await cut.DoubleClickOn(".collection-picker .slot");
        var card = cut.Find(".collection-dialog");
        Assert.Contains("Kadabra", card.TextContent);
        Assert.Contains("Ludo (12345)", card.TextContent);
        await cut.InvokeAsync(() => card.QuerySelector("button.btn-secondary")!.ClickAsync(new()));
        Assert.Empty(cut.FindAll(".collection-dialog"));
        await Slot(cut, "Kadabra");
        await cut.Click("Valider");

        cut.WaitForText("2. Choisis les Pokémon demandés");
        Assert.Contains("Jeu de génération 5 — Sacha · pour : Noire, Blanche, Noire 2, Blanche 2", cut.Text());
        Assert.Contains("ton jeu l'a encore", cut.Text());
        await cut.Click("Déposer");
        cut.WaitForText("Choisis le Pokémon que tu demandes en échange.");
        await cut.Find("#gts-wanted-0-species").InputAsync(new ChangeEventArgs { Value = "machopeur" });
        await cut.FindAll("input.gts-level")[0].ChangeAsync(new ChangeEventArgs { Value = "20" });
        await cut.Click("Déposer");
        cut.WaitForText("Kadabra est sur la GTS jusqu'au");
        Assert.Contains("1 / 5", cut.Text());
        Assert.Contains("Machopeur, N.20 ou plus", cut.Text());

        // Ondine le trouve, avec un Machopeur N.30 du stockage interne, et un N.25 dans son groupe « Combat ».
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Add(BankService.CreateEntry(new PokemonInfo(), SaveSessionTests.CreatePk5(67, 30, "ondine", 1), "ondine", DateTime.UtcNow));
            var fighters = new StorageGroup { OwnerId = "ondine", Name = "Combat", CreatedAt = DateTime.UtcNow };
            db.StorageGroups.Add(fighters);
            db.SaveChanges();
            var inGroup = BankService.CreateEntry(new PokemonInfo(), SaveSessionTests.CreatePk5(67, 25, "ondine", 2), "ondine", DateTime.UtcNow.AddDays(-1));
            inGroup.StorageGroupId = fighters.Id;
            db.BankPokemon.Add(inGroup);
            db.SaveChanges();
        }
        UpdateUser("ondine", u => u.UserName = "Ondine");
        UpdateUser("sacha", u => u.UserName = "Sacha");
        var hers = RenderAs<Gts>("ondine");
        await hers.Click("Rechercher une offre");
        hers.WaitForText("Tu as ce Pokémon");
        Assert.Contains("De Sacha", hers.Text());
        await hers.Find("#gts-search-species").InputAsync(new ChangeEventArgs { Value = "Pikachou" });
        await hers.Click("Chercher");
        hers.WaitForText("« Pikachou » n'est pas un Pokémon");
        await hers.Find("#gts-search-species").InputAsync(new ChangeEventArgs { Value = "Kadabra" });
        await hers.Click("Chercher");
        hers.WaitForText("1 offre.");
        await hers.Click("Échanger");
        hers.WaitForText("Choisis le Pokémon que tu donnes");
        // Double clic : la fiche complète de son Machopeur ; « Condenser » : la vue de « Ma collection »
        await hers.DoubleClickOn(".trade-candidate");
        Assert.Contains("Machopeur", hers.Find(".collection-dialog").TextContent);
        Assert.Contains("Ludo (12345)", hers.Find(".collection-dialog").TextContent);
        await hers.InvokeAsync(() => hers.Find(".collection-dialog button.btn-secondary").ClickAsync(new()));
        await hers.ChangeOn("#picker-condense", true);
        Assert.Equal(["Machopeur · N.30 ♂ · Stockage interne", "Machopeur · N.25 ♂ · Stockage interne"],
            hers.FindAll(".picker-collection .slot").Select(s => s.GetAttribute("title"))); // arrivée : le plus récent d'abord
        // « Origine », comme « Ma collection » : le stockage interne, puis ses groupes ; une valeur trafiquée vaut « Tout »
        Assert.Equal(["Tout", "Stockage interne", "Groupe « Combat »"],
            hers.FindAll(".picker-toolbar select.collection-filter option").Select(o => o.TextContent));
        var combat = hers.FindAll(".picker-toolbar select.collection-filter option")[2].GetAttribute("value");
        await hers.ChangeOn(".picker-toolbar select.collection-filter", combat);
        Assert.Contains("N.25", Assert.Single(hers.FindAll(".picker-collection .slot")).GetAttribute("title"));
        await hers.ChangeOn(".picker-toolbar select.collection-filter", PickerView.BankOrigin);
        Assert.Contains("N.30", Assert.Single(hers.FindAll(".picker-collection .slot")).GetAttribute("title"));
        await hers.ChangeOn(".picker-toolbar select.collection-filter", "pirate");
        Assert.Equal(2, hers.FindAll(".picker-collection .slot").Count);
        await hers.ChangeOn("#picker-condense", false);
        // En grandes cases aussi
        await hers.ChangeOn(".picker-toolbar select.collection-filter", combat);
        Assert.Contains("N.25", Assert.Single(hers.FindAll(".trade-candidate")).TextContent);
        await hers.ChangeOn(".picker-toolbar select.collection-filter", "");
        await hers.FindAll(".trade-candidate").First(b => b.TextContent.Contains("N.30")).ClickAsync(new());
        await hers.Click("Valider");
        hers.WaitForText("Kadabra évoluera en Alakazam en arrivant dans ton stockage interne.");
        Assert.DoesNotContain("ton jeu n'a pas encore", hers.Text()); // rien à télécharger : stockage interne
        await hers.Click("Échanger");
        hers.WaitForText("Échange réussi : tu as reçu Kadabra, qui a évolué en Alakazam dans ton stockage interne.");
        Assert.Contains("Félicitations ! Ton Kadabra a évolué en Alakazam !", hers.Find(".trade-show").TextContent);
        await hers.Click("Passer");
        Assert.Empty(hers.FindAll(".trade-show"));

        // La page de Sacha se met à jour : le Machopeur l'attend ; il le récupère dans le stockage interne.
        cut.WaitForText("Boîte de réception");
        Assert.Contains("Échange avec Ondine : tu as reçu Machopeur, qui a évolué en Mackogneur contre ton Kadabra.", cut.Text());
        Assert.Contains("0 / 5", cut.Text());
        Assert.Empty(cut.FindAll(".trade-show")); // l'animation attend la récupération
        await cut.Click("Récupérer");
        cut.WaitForText("Mackogneur est dans ton stockage interne.");
        var show = PageTestExtensions.Normalize(cut.Find(".trade-show").TextContent);
        Assert.Contains("Envoi de Kadabra à Ondine.", show);
        Assert.Contains("Ondine t'envoie Machopeur.", show);
        Assert.Contains("Félicitations ! Ton Machopeur a évolué en Mackogneur !", show);
        Assert.DoesNotContain("Boîte de réception", cut.Text());
    }

    /// <summary>L'onglet ouvert, et les blocs qu'il montre.</summary>
    private static (string Tab, string Blocks) Shown(IRenderedComponent<Gts> cut) =>
        (PageTestExtensions.Normalize(cut.Find(".gts-tabs [aria-selected=true]").TextContent),
            string.Join(' ', cut.FindAll(".gts-inbox, .gts-mine, .gts-search").Select(b => b.ClassList.First(c => c.StartsWith("gts-")))));

    [Fact]
    public async Task Tabs_SeparateMyOffersFromTheOthers_AndCountTheInbox()
    {
        var mine = AddToBank("sacha", 25, 64);
        var theirs = AddToBank("ondine", 120)[0];
        Assert.True((await Gts.DepositAsync("sacha", mine[0], [new GtsWanted(1)])).Ok);
        Assert.True((await Gts.DepositAsync("ondine", theirs, [new GtsWanted(64)])).Ok);

        // « Mes offres » d'abord : les miennes seulement, rien dans la boîte de réception
        var cut = Render<Gts>();
        cut.WaitForText("1 / 5");
        Assert.Equal(("Mes offres", "gts-mine"), Shown(cut));
        Assert.Contains("Pikachu", cut.Text());
        Assert.DoesNotContain("Stari", cut.Text());

        // « Rechercher une offre » : celles des autres
        await cut.Click("Rechercher une offre");
        cut.WaitForText("1 offre.");
        Assert.Equal(("Rechercher une offre", "gts-search"), Shown(cut));
        Assert.Contains("Stari", cut.Find(".gts-results").TextContent);
        Assert.DoesNotContain("Pikachu", cut.Find(".gts-results").TextContent);
        Assert.False(cut.HasButton("Déposer un Pokémon"));

        // Une offre qui se termine pendant ce temps : la pastille de « Mes offres », sans changer d'onglet
        Assert.True((await Gts.CancelAsync("sacha", Rows<GtsPokemon>().Single(g => g.OwnerId == "sacha").Id)).Ok);
        cut.WaitForAssertion(() => Assert.Equal("1", cut.Find(".gts-tabs .badge").TextContent));
        Assert.Equal("Rechercher une offre", Shown(cut).Tab);

        // Les critères restent d'un onglet à l'autre, et la recherche est refaite : une offre de plus entre-temps
        await cut.Find("#gts-search-species").InputAsync(new ChangeEventArgs { Value = "Salamèche" });
        await cut.Click("Chercher");
        cut.WaitForText("Aucune offre ne correspond.");
        await cut.Click("Mes offres");
        Assert.Equal(("Mes offres 1", "gts-inbox gts-mine"), Shown(cut));
        Assert.True((await Gts.DepositAsync("ondine", AddToBank("ondine", 4)[0], [new GtsWanted(1)])).Ok);
        await cut.Click("Rechercher une offre");
        cut.WaitForText("1 offre.");
        Assert.Equal("Salamèche", cut.Find("#gts-search-species").GetAttribute("value"));
    }

    [Fact]
    public async Task Accept_Abandoned_ComesBackToTheSearch()
    {
        AddToBank("sacha", 64);
        Assert.True((await Gts.DepositAsync("ondine", AddToBank("ondine", 120)[0], [new GtsWanted(64)])).Ok);
        var cut = Render<Gts>();
        await cut.Click("Rechercher une offre");
        cut.WaitForText("Tu as ce Pokémon");
        await cut.Click("Échanger");
        cut.WaitForText("Choisis le Pokémon que tu donnes");
        Assert.Empty(cut.FindAll(".gts-tabs")); // pendant les étapes, pas d'onglets

        await cut.Click("Retour");

        Assert.Equal(("Rechercher une offre", "gts-search"), Shown(cut));
    }

    [Fact]
    public async Task Deposit_SeveralWishes_AddedRemoved_AndShownWithOr()
    {
        AddToBank("sacha", 64);
        var cut = Render<Gts>();
        cut.WaitForText("Mes offres");
        await cut.Click("Déposer un Pokémon");
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".collection-picker .slot")));
        await Slot(cut, "Kadabra");
        await cut.Click("Valider");
        cut.WaitForText("2. Choisis les Pokémon demandés");
        Assert.Single(cut.FindAll(".gts-wish-form"));
        Assert.Empty(cut.FindAll(".gts-remove-wish")); // la première demande ne se retire pas

        // Trois demandes au plus : le bouton disparaît à la troisième.
        await cut.Click("+ Ajouter une autre demande");
        await cut.Click("+ Ajouter une autre demande");
        Assert.Equal(3, cut.FindAll(".gts-wish-form").Count);
        Assert.Empty(cut.FindAll(".gts-add-wish"));
        await cut.Find("#gts-wanted-0-species").InputAsync(new ChangeEventArgs { Value = "Machopeur" });
        await cut.Find("#gts-wanted-1-species").InputAsync(new ChangeEventArgs { Value = "Pikachu" });
        await cut.Click("Déposer");
        cut.WaitForText("Demande 3 : choisis le Pokémon que tu demandes en échange.");

        // Retirer la deuxième : la troisième (vide) prend sa place, la première garde son espèce.
        await cut.ClickOn(c => c.Find("[aria-label='Retirer la demande 2']"));
        Assert.Equal(2, cut.FindAll(".gts-wish-form").Count);
        Assert.Equal("Machopeur", cut.Find("#gts-wanted-0-species").GetAttribute("value"));
        Assert.Equal("", cut.Find("#gts-wanted-1-species").GetAttribute("value") ?? "");
        Assert.Single(cut.FindAll(".gts-add-wish"));
        await cut.Find("#gts-wanted-1-species").InputAsync(new ChangeEventArgs { Value = "Stari" });
        await cut.Click("Déposer");
        cut.WaitForText("Kadabra est sur la GTS jusqu'au");
        Assert.Contains("contre « Machopeur » ou « Stari ».", cut.Text());
        var wishes = cut.FindAll(".gts-mine .gts-wish");
        Assert.Equal(["Machopeur", "ou Stari"], wishes.Select(w => PageTestExtensions.Normalize(w.TextContent)));

        // Ondine a un Stari : l'offre est « à elle ».
        AddToBank("ondine", 120);
        var hers = RenderAs<Gts>("ondine");
        await hers.Click("Rechercher une offre");
        hers.WaitForText("Tu as ce Pokémon");
        Assert.Equal(2, hers.FindAll(".gts-results .gts-wish").Count);
    }

    [Fact]
    public async Task Picker_GraysEggs_AndCancelSendsToTheInbox()
    {
        var ids = AddToBank("sacha", 25, 133);
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Single(p => p.Id == ids[1]).IsEgg = true;
            db.SaveChanges();
        }
        var cut = Render<Gts>();
        cut.WaitForText("Mes offres");
        await cut.Click("Déposer un Pokémon");
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".collection-picker .slot.locked")));
        Assert.Contains($"--columns: {Components.Shared.GridColumns.ForScreen(0)}", cut.Find(".collection-picker").GetAttribute("style")); // JavaScript simulé : largeur 0
        await cut.Find(".collection-columns input").InputAsync(new ChangeEventArgs { Value = "4" }); // le curseur, comme « Ma collection »
        Assert.Contains("--columns: 4", cut.Find(".collection-picker").GetAttribute("style"));
        await cut.Find(".collection-picker .slot.locked").ClickAsync(new());
        cut.WaitForText("Un œuf ne peut pas aller sur la GTS.");
        Assert.True(cut.Button("Valider").HasAttribute("disabled"));
        await cut.Click("Retour");
        await cut.Click("Déposer un Pokémon");
        cut.WaitForAssertion(() => Assert.Contains("--columns: 4", cut.Find(".collection-picker").GetAttribute("style"))); // gardé par la page
        await cut.Click("Retour");

        Assert.True((await Gts.DepositAsync("sacha", ids[0], [new GtsWanted(1)])).Ok);
        cut.Dispose();
        cut = Render<Gts>();
        cut.WaitForText("Bulbizarre");
        await cut.Click("Annuler");
        cut.WaitForText("Offre annulée");
        cut.WaitForText("Tu as annulé ton offre : Pikachu te revient.");
    }

    [Fact]
    public async Task Saves_DeleteConfirmation_AnnouncesTheGtsOffers()
    {
        var save = await StoreBw2("sacha");
        int pikachu;
        using (var db = Db.NewContext())
            pikachu = db.BankPokemon.Single(p => p.StoredSaveId == save && p.Species == 25).Id;
        Assert.True((await Gts.DepositAsync("sacha", pikachu, [new GtsWanted(1)])).Ok);
        var cut = Render<Saves>();
        await cut.Click("Supprimer");
        cut.WaitForText("Son offre de la GTS sera retirée (leur Pokémon ira dans ta boîte de réception).");
        await cut.Click("Télécharger et supprimer");
        cut.WaitForAssertion(() => Assert.Empty(Rows<StoredSave>()));
        Assert.Equal(GtsStatus.SaveDeleted, Assert.Single(Rows<GtsPokemon>()).Status);
    }
}
