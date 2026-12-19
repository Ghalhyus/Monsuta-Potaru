using Bunit;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Page « Échanges » : deux amis sur la même page (même TradeHub), demande, choix, validation, annulations.</summary>
public sealed class TradesPageTests : PageTestContext
{
    private async Task<(IRenderedComponent<Trades> Sacha, IRenderedComponent<Trades> Ondine)> Requested()
    {
        await MakeFriends("sacha", "ondine");
        await StoreBw2("sacha", "Sacha");
        await StoreBw2("ondine", "Ondine");
        var sacha = Render<Trades>();
        var ondine = RenderAs<Trades>("ondine");
        sacha.WaitForText("Choisis un ami");
        await sacha.Find("select.trade-friend").ChangeAsync(new() { Value = "ondine" });
        sacha.WaitForText("Proposer l'échange");
        await sacha.Click("Proposer l'échange");
        sacha.WaitForText("En attente de la réponse de ondine");
        ondine.WaitForText("te propose un échange");
        return (sacha, ondine);
    }

    [Fact]
    public async Task Request_IsRefused_ToAFriendWhoRemovedYou()
    {
        await MakeFriends("sacha", "ondine");
        await StoreBw2("sacha", "Sacha");
        await StoreBw2("ondine", "Ondine");
        var sacha = Render<Trades>();
        var ondine = RenderAs<Trades>("ondine");
        await sacha.Find("select.trade-friend").ChangeAsync(new() { Value = "ondine" });
        sacha.WaitForText("Proposer l'échange");

        // Ondine retire Sacha de ses amis : sa page, ouverte avant, propose encore l'échange, le serveur le refuse.
        Assert.True((await Services.GetRequiredService<FriendService>().RemoveAsync("ondine", "sacha")).Ok);
        await sacha.Click("Proposer l'échange");
        sacha.WaitForText("ne peuvent plus échanger ensemble");
        Assert.DoesNotContain("te propose un échange", ondine.Text());
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Trade_BothChoose_ThenBothConfirm()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        ondine.WaitForText("Pokémon de sacha que ta sauvegarde peut recevoir");

        await sacha.Find(".trade-candidate").ClickAsync(new());
        ondine.WaitForAssertion(() => Assert.DoesNotContain("n'a pas encore choisi", ondine.Text()));
        await ondine.Find(".trade-candidate").ClickAsync(new());
        sacha.WaitForText("Valider l'échange");

        // Un refus ramène au choix ; puis les deux valident
        await sacha.Click("Refuser");
        sacha.WaitForText("Choisis ci-dessous");
        await sacha.Find(".trade-candidate").ClickAsync(new());
        await ondine.Find(".trade-candidate").ClickAsync(new());
        sacha.WaitForText("Valider l'échange");
        await sacha.Click("Valider l'échange");
        ondine.WaitForText("sacha a validé.");
        await ondine.Click("Valider l'échange");
        sacha.WaitForAssertion(() => Assert.True(sacha.HasButton("Nouvel échange")), TimeSpan.FromSeconds(10));
        ondine.WaitForAssertion(() => Assert.True(ondine.HasButton("Nouvel échange")));

        // Chacun voit son animation : ce qu'il envoie à l'autre, ce qu'il reçoit ; « Passer » la ferme pour de bon.
        Assert.Contains("à ondine.", sacha.Find(".trade-show").TextContent);
        Assert.Contains("ondine t'envoie", sacha.Find(".trade-show").TextContent);
        Assert.Contains("à sacha.", ondine.Find(".trade-show").TextContent);
        await sacha.Click("Passer");
        Assert.Empty(sacha.FindAll(".trade-show"));
        sacha.Render();
        Assert.Empty(sacha.FindAll(".trade-show"));
        Assert.Single(ondine.FindAll(".trade-show"));
        // « Nouvel échange » d'abord, « Mes sauvegardes » juste après
        Assert.Equal("Nouvel échange", sacha.Find("a.btn[href='sauvegardes']").PreviousElementSibling?.TextContent.Trim());
        await sacha.Click("Nouvel échange");
        sacha.WaitForText("Nouvel échange");
    }

    [Fact]
    public async Task Grid_Condensed_SavedInTheAccount_AndTheFriendsCardWithoutTrainerId()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        Assert.Equal(2, sacha.FindAll(".trade-candidate").Count); // grandes cases par défaut
        Assert.False(sacha.Find("#picker-condense").HasAttribute("checked"));

        // « Condenser » : la vue de « Ma collection » (nom et place dans la bulle), gardé dans le compte
        await sacha.ChangeOn("#picker-condense", true);
        Assert.Empty(sacha.FindAll(".trade-candidate"));
        var slots = sacha.FindAll(".picker-collection .slot");
        Assert.Equal(["Pikachu · N.5 · Boîte 1, case 1", "Salamèche · N.12 · Boîte 1, case 2"], slots.Select(s => s.GetAttribute("title")));
        Assert.Equal(["N.5", "N.12"], slots.Select(s => s.QuerySelector(".lvl")!.TextContent));
        Assert.True(sacha.Find("#picker-condense").HasAttribute("checked"));
        var preferences = Services.GetRequiredService<PreferencesService>();
        Assert.True((await preferences.SortsAsync("sacha")).TradeCondensed);
        Assert.False((await preferences.SortsAsync("ondine")).TradeCondensed);

        // Un clic choisit le Pokémon, encadré comme dans « Ma collection »
        await sacha.ClickOn(".picker-collection .slot", 1);
        sacha.WaitForAssertion(() => Assert.Contains("Salamèche", sacha.Find(".picker-collection .slot.selected").GetAttribute("title")));
        ondine.WaitForAssertion(() => Assert.DoesNotContain("n'a pas encore choisi", ondine.Text()));

        // Double clic : la fiche du Pokémon d'Ondine, comme dans sa collection (sans l'ID de son dresseur)
        await sacha.DoubleClickOn(".picker-collection .slot", 0);
        var dialog = sacha.Find(".collection-dialog");
        Assert.Contains("Pikachu", dialog.TextContent);
        Assert.Contains("Ludo", dialog.TextContent); // son dresseur d'origine
        Assert.DoesNotContain("12345", dialog.TextContent);
        await sacha.InvokeAsync(() => dialog.QuerySelector("button.btn-secondary")!.ClickAsync(new()));
        Assert.Empty(sacha.FindAll(".collection-dialog"));

        // Rouverte, la page reprend l'affichage condensé ; « Condenser » de nouveau : les grandes cases
        await sacha.ChangeOn("#picker-condense", false);
        Assert.Equal(2, sacha.FindAll(".trade-candidate").Count);
        Assert.False((await preferences.SortsAsync("sacha")).TradeCondensed);
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task DoubleClick_OnTheChosenPokemon_KeepsTheOtherPlayersValidation()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        await sacha.ClickOn(".trade-candidate");
        await ondine.ClickOn(".trade-candidate");
        ondine.WaitForText("Valider l'échange");
        await ondine.Click("Valider l'échange");
        sacha.WaitForText("ondine a validé.");

        // Sacha double-clique sur le Pokémon qu'il a choisi pour revoir sa fiche : la validation d'Ondine tient
        await sacha.DoubleClickOn(".trade-candidate");
        await sacha.ClickOn(".trade-candidate");
        Assert.Contains("Pikachu", sacha.Find(".collection-dialog").TextContent);
        Assert.Contains("ondine a validé.", sacha.Text());
        Assert.Contains("✓ Validé", ondine.Text());

        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task AfterValidating_TheCardsStillOpen_ButTheChoiceStays()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        await ondine.ClickOn(".trade-candidate");
        await sacha.ClickOn(".trade-candidate", 0);
        sacha.WaitForText("Valider l'échange");
        await sacha.Click("Valider l'échange");
        ondine.WaitForText("sacha a validé.");

        // Salamèche double-cliqué : sa fiche s'ouvre, mais Sacha veut toujours Pikachu et sa validation tient
        Assert.Equal("true", sacha.FindAll(".trade-candidate")[1].GetAttribute("aria-disabled"));
        await sacha.DoubleClickOn(".trade-candidate", 1);
        await sacha.ClickOn(".trade-candidate", 1);
        Assert.Contains("Salamèche", sacha.Find(".collection-dialog").TextContent);
        Assert.Contains("Pikachu", sacha.Find(".trade-candidate.selected").TextContent);
        Assert.Contains("sacha a validé.", ondine.Text());
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Grid_CondensedFromTheStart_WhenTheAccountChoseIt()
    {
        SetSorts("sacha", new SortPreferences { TradeCondensed = true });
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        Assert.Equal(2, sacha.FindAll(".picker-collection .slot").Count);
        ondine.WaitForText("Pokémon de sacha que ta sauvegarde peut recevoir");
        Assert.Equal(2, ondine.FindAll(".trade-candidate").Count); // le réglage de Sacha seulement
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task SearchAndChips_FilterTheFriendsPokemon()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        Assert.Equal(2, sacha.FindAll(".trade-candidate").Count); // Pikachu et Salamèche

        await sacha.Find(".picker-toolbar > input").InputAsync(new() { Value = "SALA" });
        Assert.Contains("Salamèche", Assert.Single(sacha.FindAll(".trade-candidate")).TextContent);
        await sacha.Find(".picker-toolbar > input").InputAsync(new() { Value = "" });

        await sacha.Click("+ Filtre");
        await sacha.Click("Niveau");
        await sacha.Find("input[aria-label='Niveau minimal']").ChangeAsync(new() { Value = "10" });
        await sacha.Find(".trade-candidate").ClickAsync(new());
        sacha.WaitForAssertion(() => Assert.Contains("Salamèche", sacha.Find(".trade-candidate.selected").TextContent));
        await sacha.Find("input[aria-label='Niveau minimal']").ChangeAsync(new() { Value = "50" });
        sacha.WaitForText("Aucun Pokémon ne correspond.");
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Request_Refused_ThenCancelled()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Refuser");
        sacha.WaitForText("Retour à l'accueil");
        // « Nouvel échange » d'abord, comme aux échecs et au cache-cache
        var labels = sacha.FindAll(".btn").Select(b => b.TextContent.Trim()).ToList();
        Assert.Equal(labels.IndexOf("Nouvel échange") + 1, labels.IndexOf("Retour à l'accueil"));
        await sacha.Click("Nouvel échange");

        await sacha.Find("select.trade-friend").ChangeAsync(new() { Value = "ondine" });
        await sacha.Click("Proposer l'échange");
        sacha.WaitForText("En attente");
        await sacha.Click("Annuler l'échange");
        ondine.WaitForAssertion(() => Assert.DoesNotContain("te propose un échange", ondine.Text()));
        await sacha.Click("Nouvel échange");
        await sacha.Find("select.trade-friend").ChangeAsync(new() { Value = "" });
    }

    [Fact]
    public async Task LeavingThePage_AsksFirst_ThenCancelsTheTrade()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Choisis ci-dessous");
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("amis"); // « confirm » répond non (JavaScript simulé)
        Assert.Contains("Choisis ci-dessous", sacha.Text());
        JSInterop.Setup<bool>("confirm", _ => true).SetResult(true);
        navigation.NavigateTo("amis");
        ondine.WaitForText("sacha a quitté l'échange.");
        await DisposeComponentsAsync();
    }

    /// <summary>Un échange fait jusqu'au bout, les deux pages sur l'écran de fin.</summary>
    private async Task<(IRenderedComponent<Trades> Sacha, IRenderedComponent<Trades> Ondine)> Traded()
    {
        var (sacha, ondine) = await Requested();
        await ondine.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        ondine.WaitForText("Pokémon de sacha que ta sauvegarde peut recevoir");
        await sacha.Find(".trade-candidate").ClickAsync(new());
        ondine.WaitForAssertion(() => Assert.DoesNotContain("n'a pas encore choisi", ondine.Text()));
        await ondine.Find(".trade-candidate").ClickAsync(new());
        sacha.WaitForText("Valider l'échange");
        await sacha.Click("Valider l'échange");
        ondine.WaitForText("sacha a validé.");
        await ondine.Click("Valider l'échange");
        sacha.WaitForAssertion(() => Assert.True(sacha.HasButton("Recommencer avec ondine")), TimeSpan.FromSeconds(10));
        ondine.WaitForAssertion(() => Assert.True(ondine.HasButton("Recommencer avec sacha")));
        return (sacha, ondine);
    }

    [Fact]
    public async Task Rematch_IsAcceptedFromTheEndScreen_SameSaves()
    {
        var (sacha, ondine) = await Traded();
        var saves = ondine.Find("p.small.text-muted").TextContent; // « Ta sauvegarde : … · Sa sauvegarde : … »
        await sacha.Click("Recommencer avec ondine");
        sacha.WaitForText("En attente de la réponse de ondine");
        Assert.Contains("Demande envoyée à ondine", sacha.Text());

        // Ondine, toujours sur son écran de fin : la proposition s'y affiche, sans passer par la liste
        ondine.WaitForAssertion(() => Assert.Contains("sacha te propose de recommencer l'échange", ondine.Find(".trade-rematch-offer").TextContent));
        Assert.False(ondine.HasButton("Recommencer avec sacha")); // accepter revient au même
        await ondine.Find(".trade-rematch-accept").ClickAsync(new());
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        ondine.WaitForText("Pokémon de sacha que ta sauvegarde peut recevoir");
        Assert.Equal(saves, ondine.Find("p.small.text-muted").TextContent); // les mêmes sauvegardes
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Rematch_Refused_ThenNotOfferedAgain()
    {
        var (sacha, ondine) = await Traded();
        await ondine.Click("Recommencer avec sacha");
        sacha.WaitForAssertion(() => Assert.Single(sacha.FindAll(".trade-rematch-offer")));
        await sacha.Find(".trade-rematch-refuse").ClickAsync(new());
        ondine.WaitForText("sacha a refusé la demande d'échange.");
        Assert.False(ondine.HasButton("Recommencer avec sacha")); // une demande refusée ne se relance pas
        sacha.WaitForAssertion(() => Assert.Empty(sacha.FindAll(".trade-rematch-offer")));
        Assert.True(sacha.HasButton("Recommencer avec ondine")); // lui peut encore proposer
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task Rematch_AfterTheyAreNoLongerFriends_SaysSo()
    {
        var (sacha, ondine) = await Traded();
        await using (var context = Db.NewContext())
        {
            context.Friendships.RemoveRange(context.Friendships);
            await context.SaveChangesAsync();
        }
        await sacha.Click("Recommencer avec ondine");
        sacha.WaitForText("ne peuvent plus échanger ensemble");
        Assert.Empty(ondine.FindAll(".trade-rematch-offer"));
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task WithoutFriend_OrMatchingSave_SaysSo()
    {
        var alone = Render<Trades>();
        alone.WaitForText("Il te faut un ami pour lui proposer un échange");
        await MakeFriends("sacha", "pierre");
        var cut = Render<Trades>();
        await cut.Find("select.trade-friend").ChangeAsync(new() { Value = "pierre" });
        cut.WaitForText("aucune paire de sauvegardes stockées qui puissent échanger");
    }

    // ---------- Échanges publics (joueurs qui ne sont pas amis) ----------

    private async Task<int> StorePlatinum(string owner)
    {
        var result = await StoredSaves.AddAsync(owner, "platine.sav", SaveSessionTests.CreatePlatinumSave(3));
        Assert.True(result.Ok, result.Message);
        return (await StoredSaves.ListAsync(owner)).Single(s => s.FileName == "platine.sav").Id;
    }

    /// <summary>Sacha ouvre un échange public (Noire 2) ; Ondine (Noire 2) le voit, Pierre (Perle seulement) non.</summary>
    private async Task<(IRenderedComponent<Trades> Sacha, IRenderedComponent<Trades> Ondine, IRenderedComponent<Trades> Pierre)> Opened()
    {
        await StoreBw2("sacha", "Sacha");
        await StoreBw2("ondine", "Ondine");
        await StoreReal("pierre", "perle.sav");
        var sacha = Render<Trades>();
        var ondine = RenderAs<Trades>("ondine");
        var pierre = RenderAs<Trades>("pierre");
        ondine.WaitForText("Aucun échange public avec un jeu compatible");
        sacha.WaitForText("Ouvrir l'échange public");
        await sacha.ChangeOn(".trade-open-message", "Je cherche un Ectoplasma");
        await sacha.Click("Ouvrir l'échange public");
        sacha.WaitForText("Personne n'a encore demandé à échanger avec toi.");
        Assert.Contains("Ton message : « Je cherche un Ectoplasma »", sacha.Text());
        ondine.WaitForAssertion(() => Assert.Contains("« Je cherche un Ectoplasma »", ondine.Find(".trade-public").TextContent)); // en direct
        Assert.Contains("— Sacha", ondine.Find(".trade-public").TextContent);
        Assert.Empty(pierre.FindAll(".trade-public")); // aucun de ses jeux n'échange avec Noire 2
        return (sacha, ondine, pierre);
    }

    [Fact]
    public async Task PublicTrade_RequestedAccepted_Traded_ThenRematched_WithoutBeingFriends()
    {
        var (sacha, ondine, _) = await Opened();
        await ondine.Click("Demander à échanger");
        ondine.WaitForText("En attente de la réponse de sacha");
        sacha.WaitForAssertion(() => Assert.Matches("ondine veut échanger avec sa sauvegarde « [^»]+ — Ondine ».",
            PageTestExtensions.Normalize(sacha.Find(".trade-join-request").TextContent)));

        await sacha.Click("Accepter");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        ondine.WaitForText("Pokémon de sacha que ta sauvegarde peut recevoir");
        Assert.Contains("Échange avec ondine", sacha.Text());
        Assert.Contains("Échange avec sacha", ondine.Text());
        await sacha.ClickOn(".trade-candidate");
        ondine.WaitForAssertion(() => Assert.DoesNotContain("n'a pas encore choisi", ondine.Text()));
        await ondine.ClickOn(".trade-candidate");
        sacha.WaitForText("Valider l'échange");
        await sacha.Click("Valider l'échange");
        ondine.WaitForText("sacha a validé.");
        await ondine.Click("Valider l'échange");
        sacha.WaitForAssertion(() => Assert.True(sacha.HasButton("Recommencer avec ondine")), TimeSpan.FromSeconds(10));
        await using (var db = Db.NewContext())
            Assert.Equal(1, await db.TradeRecords.CountAsync()); // compté dans les statistiques

        // « Recommencer » sans être amis : la paire est relue sans exiger d'amitié
        await sacha.Click("Recommencer avec ondine");
        sacha.WaitForText("En attente de la réponse de ondine");
        ondine.WaitForAssertion(() => Assert.Single(ondine.FindAll(".trade-rematch-offer")));
        await ondine.ClickOn(".trade-rematch-accept");
        sacha.WaitForText("Pokémon de ondine que ta sauvegarde peut recevoir");
        await DisposeComponentsAsync();
    }

    [Fact]
    public async Task PublicTrade_RequestRefused_ThenClosed_LeavesTheListLive()
    {
        var (sacha, ondine, _) = await Opened();
        await ondine.Click("Demander à échanger");
        sacha.WaitForAssertion(() => Assert.Single(sacha.FindAll(".trade-join-request")));
        await sacha.Click("Refuser");
        ondine.WaitForText("sacha a refusé ta demande.");
        Assert.Single(ondine.FindAll(".trade-public")); // toujours ouvert : elle peut redemander

        await ondine.Click("Demander à échanger");
        ondine.WaitForText("En attente de la réponse de sacha");
        await ondine.Click("Annuler ma demande");
        ondine.WaitForText("Ta demande est annulée.");
        sacha.WaitForText("Personne n'a encore demandé à échanger avec toi.");

        await ondine.Click("Demander à échanger");
        sacha.WaitForAssertion(() => Assert.Single(sacha.FindAll(".trade-join-request")));
        await sacha.Click("Fermer l'échange public");
        sacha.WaitForText("Ton échange public est fermé.");
        Assert.True(sacha.HasButton("Ouvrir l'échange public")); // la page reste là, on peut le rouvrir
        ondine.WaitForText("sacha a fermé son échange public.");
        ondine.WaitForAssertion(() => Assert.Empty(ondine.FindAll(".trade-public")));
    }

    [Fact]
    public async Task PublicTrade_JoinerPicksAmongHisCompatibleSaves_AndForgedSavesAreRefused()
    {
        var (sacha, ondine, pierre) = await Opened();
        await StoreBw2("ondine", "Misty");
        var platinum = await StorePlatinum("ondine");
        var pierreSave = (await StoredSaves.ListAsync("pierre")).Single().Id;

        // Ses sauvegardes sont relues à chaque demande : une première demande (puis annulée) montre les nouvelles
        await ondine.Click("Demander à échanger");
        await ondine.Click("Annuler ma demande");
        ondine.WaitForAssertion(() => Assert.Single(ondine.FindAll(".trade-public-save")));
        Assert.Equal(2, ondine.FindAll(".trade-public-save option").Count); // ses deux Noire 2, pas Platine
        await ondine.ChangeOn(".trade-public-save", pierreSave.ToString()); // valeur trafiquée : la sauvegarde de Pierre
        await ondine.Click("Demander à échanger");
        ondine.WaitForText("Cette sauvegarde ne peut pas échanger : choisis-en une autre.");
        await ondine.ChangeOn(".trade-public-save", platinum.ToString()); // la sienne, mais pas compatible
        await ondine.Click("Demander à échanger");
        ondine.WaitForText("Ta sauvegarde « Platine");
        Assert.Contains("ne peut pas échanger avec celle de sacha", ondine.Text());
        Assert.Empty(sacha.FindAll(".trade-join-request"));

        var misty = (await StoredSaves.ListAsync("ondine")).Single(s => s.TrainerName == "Misty").Id;
        await ondine.ChangeOn(".trade-public-save", misty.ToString());
        await ondine.Click("Demander à échanger");
        sacha.WaitForAssertion(() => Assert.Contains(" — Misty »", sacha.Find(".trade-join-request").TextContent));

        // Ouverture avec une sauvegarde d'un autre compte : refusée, rien d'ouvert
        await pierre.ChangeOn(".trade-open-save", misty.ToString());
        await pierre.Click("Ouvrir l'échange public");
        pierre.WaitForText("Cette sauvegarde ne peut pas échanger : choisis-en une autre.");
        Assert.True(pierre.HasButton("Ouvrir l'échange public"));
        await DisposeComponentsAsync();
    }
}
