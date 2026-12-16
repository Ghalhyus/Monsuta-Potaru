using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// All the Mons fermé par défaut (« Gestion des droits », <see cref="SiteFeatures.AllTheMons"/>) : le serveur refuse les
/// mondes et ce qui s'en sert, les pages n'en montrent rien, même chez un autre joueur qui en a. Les administrateurs l'ont
/// toujours. Ici « sacha » (connecté) est un joueur ; « ondine », administratrice, a un monde, son living dex et sa
/// complétion All the Mons.
/// </summary>
public sealed class AllTheMonsAccessTests : PageTestContext
{
    private LivingDexService Dexes => Services.GetRequiredService<LivingDexService>();
    private CompletionService Completions => Services.GetRequiredService<CompletionService>();
    private MenuRightsService Rights => Services.GetRequiredService<MenuRightsService>();
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    private const string UnknownFile = "Fichier non reconnu comme une sauvegarde Pokémon.";

    /// <summary>Monde de « ondine » (administratrice : il est accepté) avec son living dex et sa complétion All the Mons.</summary>
    private async Task<(int Dex, int Completion)> OndineWithAWorld()
    {
        MakeAdmin("ondine");
        var stored = await StoredSaves.AddAsync("ondine", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("piglich", 1)));
        Assert.True(stored.Ok, stored.Message);
        var world = (await StoredSaves.ListAsync("ondine")).Single().Id;
        var dex = await Dexes.CreateAsync("ondine", world, LivingDexGame.AllTheMons);
        Assert.True(dex.Ok, dex.Message);
        var completion = await Completions.CreateAsync("ondine", world, LivingDexGame.AllTheMons);
        Assert.True(completion.Ok, completion.Message);
        AddToBank("ondine", 25); // et un Pokémon des jeux, qui reste visible
        return ((await Dexes.ListAsync("ondine")).Single().Id, (await Completions.ListAsync("ondine")).Single().Id);
    }

    // --- Serveur ---

    [Fact]
    public async Task World_RefusedLikeAnUnknownFile_ToAPlayer_AcceptedFromAnAdministrator()
    {
        var refused = await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World());

        Assert.False(refused.Ok);
        Assert.Equal(UnknownFile, refused.Message); // rien sur Minecraft
        Assert.Empty(await StoredSaves.ListAsync("sacha"));

        // Une sauvegarde de jeu mise à jour avec un monde : même refus
        Assert.True((await StoredSaves.AddAsync("sacha", "b2.sav", TradeServiceTests.Bw2("Sacha", 1, [25]))).Ok);
        var save = (await StoredSaves.ListAsync("sacha")).Single().Id;
        var update = await StoredSaves.UpdateAsync("sacha", save, "Kantalia.zip", CobblemonTests.World());
        Assert.Equal(UnknownFile, update.Message);

        MakeAdmin("ondine");
        Assert.True((await StoredSaves.AddAsync("ondine", "Kantalia.zip", CobblemonTests.World())).Ok);
    }

    [Fact]
    public async Task World_AcceptedFromAPlayer_OnceOpened()
    {
        Db.OpenAllTheMons();

        var stored = await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World());

        Assert.True(stored.Ok, stored.Message);
    }

    /// <summary>Un joueur qui a stocké un monde pendant qu'All the Mons lui était ouvert, puis plus.</summary>
    [Fact]
    public async Task LivingDexAndCompletion_AllTheMons_RefusedOnceClosed()
    {
        Db.OpenAllTheMons();
        Assert.True((await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World())).Ok);
        var world = (await StoredSaves.ListAsync("sacha")).Single().Id;
        MakeAdmin("ondine");
        Assert.True((await Rights.SaveAsync("ondine", MenuRights.AllOpen)).Ok); // refermé

        var dex = await Dexes.CreateAsync("sacha", world, LivingDexGame.AllTheMons);
        var completion = await Completions.CreateAsync("sacha", world, LivingDexGame.AllTheMons);

        Assert.Equal((false, "Ce jeu n'a pas de living dex."), (dex.Ok, dex.Message));
        Assert.Equal((false, CompletionService.NoCompletionMessage), (completion.Ok, completion.Message));
        Assert.Empty(await Dexes.ListAsync("sacha"));
        Assert.Empty(await Completions.ListAsync("sacha"));

        Db.OpenAllTheMons(); // rouvert : les mêmes demandes passent
        Assert.True((await Dexes.CreateAsync("sacha", world, LivingDexGame.AllTheMons)).Ok);
        Assert.True((await Completions.CreateAsync("sacha", world, LivingDexGame.AllTheMons)).Ok);
    }

    [Fact]
    public async Task Statistics_LeaveAllTheMonsOut_ForThoseWithoutIt()
    {
        await OndineWithAWorld();
        var stats = Services.GetRequiredService<StatisticsService>();

        Assert.Equal(1, (await stats.LivingDexAsync("ondine")).Normal.General.Count);
        Assert.Equal(0, (await stats.LivingDexAsync("ondine", allTheMons: false)).Normal.General.Count);
        var withIt = await stats.CompletionsAsync("ondine");
        Assert.Equal(1, withIt.General.Count);
        Assert.Contains(withIt.Sections, s => CompletionSections.IsModpack(s.Section)); // quêtes et succès d'All the Mons
        var without = await stats.CompletionsAsync("ondine", allTheMons: false);
        Assert.Equal(0, without.General.Count);
        Assert.DoesNotContain(without.Sections, s => CompletionSections.IsModpack(s.Section));
    }

    // --- Ses propres pages ---

    [Fact]
    public void Saves_NoWorldButton_NorHelp()
    {
        var cut = Render<Saves>();

        cut.WaitForText("+ Ajouter une sauvegarde");
        Assert.Empty(cut.FindComponents<WorldFolderPicker>());
        Assert.DoesNotContain("Minecraft", cut.Markup);
        Assert.DoesNotContain("All the Mons", cut.Markup);
    }

    [Fact]
    public void Transfer_WithoutSaves_TalksOnlyOfGames()
    {
        var cut = Render<Bank>();

        cut.WaitForText("Ajoute ta sauvegarde de jeu dans Mes sauvegardes.");
        Assert.DoesNotContain("Minecraft", cut.Markup);
    }

    [Fact]
    public async Task LivingDexes_NoAllTheMons_ToCreate_NorInTheUltimateMessage()
    {
        var cut = Render<LivingDexes>();
        await cut.Click("+ Créer un living dex");

        Assert.Equal(9, cut.FindAll(".livingdex-generation-toggle").Count); // pas de groupe « Minecraft »
        Assert.DoesNotContain("All the Mons", cut.Markup);
        Assert.DoesNotContain("Minecraft", cut.Markup);

        await Dexes.CreateGlobalAsync("sacha", shiny: true); // un living dex, pour voir le message du filtre
        Navigation.NavigateTo("livingdex?filtre=normaux&mode=ultime");
        var list = Render<LivingDexes>();
        list.WaitForText("Seuls les living dex globaux ont le mode Ultime : crée-en un");
    }

    [Fact]
    public async Task Completions_NoAllTheMons_ToCreate_NorInTheHelp()
    {
        var cut = Render<CompletionList>();
        cut.WaitForText("Jeux : de Rouge / Bleu à Écarlate / Violet");
        Assert.DoesNotContain("All the Mons", cut.Markup); // l'aide ne le cite pas

        await cut.Click("+ Ajouter une sauvegarde");

        Assert.Equal(9, cut.FindAll(".livingdex-generation-toggle").Count); // pas de groupe « Minecraft »
        Assert.DoesNotContain("All the Mons", cut.Markup);
    }

    // --- Pages d'un autre joueur qui a All the Mons ---

    [Fact]
    public async Task OtherPlayer_HisMinecraftPokemon_LivingDexAndCompletion_AreHidden()
    {
        var (dex, completion) = await OndineWithAWorld();

        var collection = Render<Collection>(p => p.Add(x => x.Pseudo, "ondine"));
        collection.WaitForAssertion(() => Assert.Single(collection.FindAll(".collection .slot"))); // Pikachu, pas Piglich
        Assert.DoesNotContain("Kantalia", collection.Markup); // ni son monde dans le filtre des origines

        var dexes = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "ondine"));
        dexes.WaitForText("ondine n'a pas encore de living dex.");
        var dexPage = Render<LivingDexPage>(p => p.Add(x => x.Id, dex).Add(x => x.Pseudo, "ondine"));
        dexPage.WaitForText("Ce living dex n'existe plus.");

        var completions = Render<CompletionList>(p => p.Add(x => x.Pseudo, "ondine"));
        completions.WaitForText("ondine n'a aucune sauvegarde de suivie.");
        var completionPage = Render<CompletionPage>(p => p.Add(x => x.Id, completion).Add(x => x.Pseudo, "ondine"));
        completionPage.WaitForText("Cette complétion n'existe plus.");
        Assert.DoesNotContain("All the Mons", completionPage.Markup);
    }

    [Fact]
    public async Task OtherPlayer_AllTheMonsOpened_ShowsThem()
    {
        var (dex, _) = await OndineWithAWorld();
        Db.OpenAllTheMons(); // avant la première lecture des droits par une page

        int minecraft;
        using (var db = Db.NewContext())
            minecraft = db.BankPokemon.Count(p => p.OwnerId == "ondine" && p.Extension == CobblemonPokemon.Extension);
        Assert.True(minecraft > 0);

        var collection = Render<Collection>(p => p.Add(x => x.Pseudo, "ondine"));
        collection.WaitForAssertion(() => Assert.Equal(1 + minecraft, collection.FindAll(".collection .slot").Count));

        var dexes = Render<LivingDexes>(p => p.Add(x => x.Pseudo, "ondine"));
        dexes.WaitForAssertion(() => Assert.Contains("All the Mons", dexes.Find(".livingdex-card").TextContent));
        var dexPage = Render<LivingDexPage>(p => p.Add(x => x.Id, dex).Add(x => x.Pseudo, "ondine"));
        dexPage.WaitForText("Sauvegarde : Kantalia");
    }
}
