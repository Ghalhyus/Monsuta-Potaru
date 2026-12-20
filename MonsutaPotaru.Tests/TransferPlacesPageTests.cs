using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Transfert » : chaque colonne montre un groupe du stockage interne ou une sauvegarde. Déplacements d'un groupe à
/// l'autre (en attente, puis validés), sauvegarde à droite, « Inverser », adresses (anciennes et trafiquées).
/// </summary>
public sealed class TransferPlacesPageTests : PageTestContext
{
    private StorageGroupService Groups => Services.GetRequiredService<StorageGroupService>();
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();
    private SaveSession Session => Services.GetRequiredService<SaveSession>();

    private async Task<int> CreateGroup(string name, string owner = "sacha") => (await Groups.CreateAsync(owner, name)).Id!.Value;

    private int? GroupOf(int pokemonId)
    {
        using var db = Db.NewContext();
        return db.BankPokemon.Single(p => p.Id == pokemonId).StorageGroupId;
    }

    private async Task<int> StoreBw2()
    {
        var stored = await StoredSaves.AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save());
        Assert.True(stored.Ok, stored.Message);
        return Db.StoredSaveId("sacha", "noir2.sav");
    }

    private static string Field(int side) => side == 0 ? "#transfert-gauche" : "#transfert-droite";

    private static string? Shown(IRenderedComponent<Bank> cut, int side) => cut.Find(Field(side)).GetAttribute("value");

    private static async Task Choose(IRenderedComponent<Bank> cut, int side, string place)
    {
        await cut.Find(Field(side)).FocusInAsync(new());
        await cut.Find($".save-combobox-list [data-place='{place}']").MouseDownAsync(new());
    }

    private static async Task<List<string?>> Options(IRenderedComponent<Bank> cut, int side)
    {
        await cut.Find(Field(side)).FocusInAsync(new());
        var places = cut.FindAll(".save-combobox-list [role=option]").Select(o => o.GetAttribute("data-place")).ToList();
        await cut.Find($"[data-side='{side}'] .save-combobox").FocusOutAsync(new());
        return places;
    }

    private static IReadOnlyList<IElement> Slots(IRenderedComponent<Bank> cut, int side) => cut.FindAll($"[data-side='{side}'] .box-grid .slot");

    private static List<string> Names(IRenderedComponent<Bank> cut, int side) =>
        Slots(cut, side).Select(s => s.GetAttribute("title")!).Where(t => t.Length > 0).ToList();

    private static IElement SwapButton(IRenderedComponent<Bank> cut) => cut.Find(".transfer-swap");

    // ---------- D'un groupe à l'autre ----------

    [Fact]
    public async Task GroupToGroup_WaitsForValidation_BothWays()
    {
        var ids = AddToBank("sacha", 25, 133, 1);
        var shiny = await CreateGroup("Chromatiques");
        await Groups.MoveAsync("sacha", [ids[2]], shiny);
        Navigation.NavigateTo("transfert?gauche=stockage"); // « Ranger » : le premier groupe créé en face
        var cut = Render<Bank>();
        cut.WaitForAssertion(() => Assert.Equal((2, 1), (Slots(cut, 0).Count, Slots(cut, 1).Count)));
        Assert.Equal(("Stockage interne", "Chromatiques"), (Shown(cut, 0), Shown(cut, 1)));

        // Bouton : deux Pokémon (Maj+clic) vers la droite ; en attente, rien n'a bougé en base.
        Assert.True(cut.Button("Déplacer (0) →").HasAttribute("disabled"));
        await Slots(cut, 0)[0].ClickAsync(new());
        await Slots(cut, 0)[1].ClickAsync(new() { ShiftKey = true });
        await cut.Click("Déplacer (2) →");
        cut.WaitForText("2 déplacements ajoutés aux modifications en attente.");
        Assert.Contains("⇄ Déplacés (2)", cut.Text());
        Assert.Contains("(« Stockage interne » → « Chromatiques »)", cut.FindAll(".pending-item .slot")[0].GetAttribute("title"));
        Assert.All(Slots(cut, 0), s => Assert.Contains("pending", s.ClassList));
        Assert.Equal("false", Slots(cut, 0)[0].GetAttribute("draggable"));
        Assert.All(ids.Take(2), id => Assert.Null(GroupOf(id)));
        // Déjà partis : ni « Tout sélectionner », ni un nouveau clic ne les reprennent.
        await cut.Buttons("Tout sélectionner")[0].ClickAsync(new());
        Assert.Empty(cut.Buttons("Déplacer (1) →"));
        // Aucune sauvegarde n'est en jeu : pas de mise en garde sur le téléchargement.
        Assert.Equal("Rien n'est enregistré tant que tu n'as pas validé.", cut.Find(".bank-commit-warning").TextContent.Trim());

        // Glissé dans l'autre sens, puis un déplacement annulé par « × ».
        await Slots(cut, 1)[0].DragStartAsync(new());
        Assert.Contains("drop-active", cut.Find("[data-side='0']").ClassName);
        Assert.Contains("Lâche ici pour déplacer dans « Stockage interne »", cut.Text());
        await cut.Find("[data-side='0']").DropAsync(new());
        cut.WaitForText("1 déplacement ajouté aux modifications en attente.");
        await cut.FindAll(".pending-undo")[0].ClickAsync(new());
        Assert.Equal(2, cut.FindAll(".pending-item").Count);

        await cut.Click("Valider");
        cut.WaitForText("2 Pokémon déplacés.");
        Assert.Equal(1, ids.Take(2).Count(id => GroupOf(id) == shiny));
        Assert.Null(GroupOf(ids[2]));
        Assert.Empty(cut.FindAll(".pending-item"));
        Assert.Empty(cut.Buttons("Télécharger"));
        Assert.Equal((2, 1), (Slots(cut, 0).Count, Slots(cut, 1).Count));
        Assert.False(Session.HasChanges);
    }

    [Fact]
    public async Task PendingMoves_AllowAnotherGroup_ButNoSave_AndSurviveAVisit()
    {
        var saveId = await StoreBw2();
        var ids = AddToBank("sacha", 1);
        var shiny = await CreateGroup("Chromatiques");
        var team = await CreateGroup("Équipe");
        Navigation.NavigateTo($"transfert?gauche=stockage&droite=groupe-{shiny}");
        var cut = Render<Bank>();
        cut.WaitForAssertion(() => Assert.Single(Slots(cut, 0)));
        Assert.Equal(["stockage", $"groupe-{shiny}", $"groupe-{team}", $"{saveId}"], await Options(cut, 0));
        await Choose(cut, 0, $"groupe-{shiny}"); // ce que montre l'autre colonne : les deux s'échangent
        cut.WaitForAssertion(() => Assert.Equal(("Chromatiques", "Stockage interne"), (Shown(cut, 0), Shown(cut, 1))));
        await Choose(cut, 0, "stockage");
        cut.WaitForAssertion(() => Assert.Equal(("Stockage interne", "Chromatiques"), (Shown(cut, 0), Shown(cut, 1))));

        await Slots(cut, 0)[0].ClickAsync(new());
        await cut.Click("Déplacer (1) →");
        cut.WaitForText("1 déplacement ajouté");
        Assert.Equal(["stockage", $"groupe-{shiny}", $"groupe-{team}"], await Options(cut, 0));
        Assert.Contains("Valide ou annule les modifications en attente pour choisir une sauvegarde.", cut.Text());
        await Choose(cut, 1, $"groupe-{team}");
        cut.WaitForAssertion(() => Assert.Equal("Équipe", Shown(cut, 1)));
        Assert.True(SwapButton(cut).HasAttribute("disabled"));
        Assert.Contains("→ « Chromatiques »", cut.Find(".pending-item .slot").GetAttribute("title")); // le groupe visé au moment du geste

        // Une adresse avec une sauvegarde est refusée tant que le déplacement attend.
        Navigation.NavigateTo($"transfert?gauche={saveId}");
        cut.WaitForText("Valide ou annule d'abord les modifications en attente.");
        Assert.False(Session.IsLoaded);

        // La page quittée puis rouverte : les colonnes et le déplacement sont toujours là.
        cut.Dispose();
        Navigation.NavigateTo("transfert");
        var back = Render<Bank>();
        back.WaitForAssertion(() => Assert.Equal(("Stockage interne", "Équipe"), (Shown(back, 0), Shown(back, 1))));
        Assert.Single(back.FindAll(".pending-item"));
        await back.Click("Tout annuler");
        back.WaitForText("Modifications annulées.");
        Assert.False(Session.HasChanges);
        Assert.Null(GroupOf(ids[0]));
    }

    [Fact]
    public async Task Validation_RefusedWhenTheGroupOrThePokemonIsGone()
    {
        var ids = AddToBank("sacha", 25, 133);
        var shiny = await CreateGroup("Chromatiques");
        Navigation.NavigateTo("transfert?gauche=stockage");
        var cut = Render<Bank>();
        cut.WaitForAssertion(() => Assert.Equal(2, Slots(cut, 0).Count));
        await cut.Buttons("Tout sélectionner")[0].ClickAsync(new());
        await cut.Click("Déplacer (2) →");
        cut.WaitForText("2 déplacements ajoutés");

        // Un Pokémon est parti (autre onglet) : aucun des deux ne bouge, et ils restent en attente.
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Remove(db.BankPokemon.Single(p => p.Id == ids[1]));
            db.SaveChanges();
        }
        await cut.Click("Valider");
        cut.WaitForText(StorageGroupService.MissingPokemonMessage);
        Assert.Null(GroupOf(ids[0]));
        Assert.Equal(2, cut.FindAll(".pending-item").Count);

        // Le groupe est supprimé : refusé aussi, et sa colonne ne montre plus rien de lui.
        await cut.FindAll(".pending-undo")[1].ClickAsync(new());
        Assert.True((await Groups.DeleteAsync("sacha", shiny)).Ok);
        await cut.Click("Valider");
        cut.WaitForText(StorageGroupService.MissingTargetMessage);
        Assert.Equal(TransferPlace.None, Session.Places.Right);
    }

    // ---------- Sauvegarde à droite, « Inverser » ----------

    [Fact]
    public async Task SaveOnTheRight_WithdrawsAndDeposits_LikeOnTheLeft()
    {
        var saveId = await StoreBw2();
        var ids = AddToBank("sacha", 1);
        var team = await CreateGroup("Équipe");
        await Groups.MoveAsync("sacha", [ids[0]], team);
        var cut = Render<Bank>();
        cut.WaitForText("Choisis une de tes sauvegardes stockées");
        Assert.True(SwapButton(cut).HasAttribute("disabled")); // rien à gauche

        await Choose(cut, 0, $"groupe-{team}");
        await Choose(cut, 1, $"{saveId}");
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.EndsWith($"gauche=groupe-{team}&droite={saveId}", Navigation.Uri);
        Assert.Equal(2, Names(cut, 1).Count);

        // Un retrait de gauche à droite, un dépôt de droite à gauche, dans la même validation.
        await Slots(cut, 0)[0].DragStartAsync(new());
        await Slots(cut, 1)[5].DropAsync(new());
        cut.WaitForText("Retrait ajouté aux modifications en attente");
        await Slots(cut, 1)[0].DragStartAsync(new());
        await cut.Find("[data-side='0']").DropAsync(new());
        cut.WaitForText("1 dépôt ajouté");
        Assert.Contains("va dans « Équipe »", cut.FindAll(".pending-item .slot")[0].GetAttribute("title"));
        Assert.True(cut.Find(Field(1)).HasAttribute("disabled"));
        Assert.False(cut.Find(Field(0)).HasAttribute("disabled"));
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur.");
        Assert.Equal(["Pikachu"], (await Services.GetRequiredService<BankService>().ListAsync("sacha", groupId: team)).Select(p => p.SpeciesName));
        Assert.Equal(2, Names(cut, 1).Count);

        // « Inverser » : la même sauvegarde, à gauche.
        await SwapButton(cut).ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Equal("Équipe", Shown(cut, 1)));
        Assert.Equal(2, Names(cut, 0).Count);
        Assert.Equal((saveId, TransferPlace.OfGroup(team)), (Session.StoredSaveId, Session.Places.Right));
        Assert.EndsWith($"gauche={saveId}&droite=groupe-{team}", Navigation.Uri);
    }

    [Fact]
    public async Task Swap_TwoSaves_OnlyWhenTheWayBackExists()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", SwitchSaves.Black().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "n2.sav", SwitchSaves.Black2().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.UltraSun().Write().ToArray())).Ok);
        int black = Db.StoredSaveId("sacha", "noir.sav"), black2 = Db.StoredSaveId("sacha", "n2.sav"), ultraSun = Db.StoredSaveId("sacha", "us.sav");
        Navigation.NavigateTo($"transfert?sauvegarde={black}&cible={black2}"); // ancienne adresse
        var cut = Render<Bank>();
        cut.WaitForText("Sauvegarde cible : Noire 2");

        await SwapButton(cut).ClickAsync(new());
        cut.WaitForAssertion(() => Assert.Equal((black2, black), (Session.StoredSaveId, Session.Target?.StoredSaveId)));
        cut.WaitForText("Sauvegarde cible : Noire —");
        Assert.EndsWith($"transfert?gauche={black2}&droite={black}", Navigation.Uri);

        // Noire 2 → Ultra-Soleil existe, Ultra-Soleil → Noire 2 non.
        await Choose(cut, 1, $"{ultraSun}");
        cut.WaitForText("Sauvegarde cible : Ultra-Soleil");
        Assert.True(SwapButton(cut).HasAttribute("disabled"));
        Assert.Contains("ne peuvent pas aller dans « Noire 2", SwapButton(cut).GetAttribute("title"));

        // Une autre sauvegarde à gauche, qui ne mène pas à celle de droite : elle s'ouvre, « Stockage interne » en face.
        await Choose(cut, 1, $"{black}");
        cut.WaitForText("Sauvegarde cible : Noire");
        Assert.DoesNotContain($"{black2}", await Options(cut, 1)); // la sauvegarde ouverte n'est pas sa propre cible
        await Choose(cut, 0, $"{ultraSun}");
        cut.WaitForText("L'autre colonne montre « Stockage interne ».");
        Assert.Equal((TransferPlace.OfSave(ultraSun), TransferPlace.DefaultGroup), Session.Places);
        Assert.Contains("n'est pas encore possible", cut.Find(".alert-warning li").TextContent);
    }

    [Fact]
    public async Task Swap_RealBlueAndRed_BothWays_AndBlueIsOfferedAsATarget()
    {
        // Bleu occidental : PKHeX le connaît sous la version « GN », qu'il nomme autrement que le site.
        var blue = await StoreReal("sacha", "bleu.sav");
        var red = await StoreReal("sacha", "rouge.sav");
        var silver = await StoreReal("sacha", "argent.sav");
        Navigation.NavigateTo($"transfert?gauche={blue}&droite={red}");
        var cut = Render<Bank>();
        cut.WaitForText("Sauvegarde cible : Rouge");
        Assert.False(SwapButton(cut).HasAttribute("disabled"), SwapButton(cut).GetAttribute("title"));

        await SwapButton(cut).ClickAsync(new());
        cut.WaitForText("Sauvegarde cible : Bleu");
        Assert.Equal((red, blue), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.False(SwapButton(cut).HasAttribute("disabled"), SwapButton(cut).GetAttribute("title"));
        Assert.Contains($"{blue}", await Options(cut, 1));

        await Choose(cut, 0, $"{silver}");
        cut.WaitForText("Sauvegarde ouverte : Argent");
        Assert.Contains($"{blue}", await Options(cut, 1));
    }

    // ---------- Adresses ----------

    [Fact]
    public async Task Address_RefusesWhatIsNotThePlayers()
    {
        AddToBank("ondine", 25);
        var hers = await CreateGroup("Les miens", "ondine");
        var mine = await CreateGroup("Équipe");
        Navigation.NavigateTo($"transfert?gauche=groupe-{hers}&droite=groupe-{mine}");
        var cut = Render<Bank>();
        cut.WaitForAssertion(() => Assert.Equal("Équipe", Shown(cut, 1)));
        Assert.Equal(TransferPlace.None, Session.Places.Left);
        Assert.Equal("", Shown(cut, 0));

        // Le même groupe des deux côtés.
        Navigation.NavigateTo($"transfert?gauche=groupe-{mine}&droite=groupe-{mine}");
        cut.WaitForText("Choisis deux groupes ou sauvegardes différents.");
        Assert.Equal(TransferPlace.None, Session.Places.Left);
    }

    [Theory]
    [InlineData("stockage", TransferPlaceKind.Group, null)]
    [InlineData("groupe-12", TransferPlaceKind.Group, 12)]
    [InlineData("34", TransferPlaceKind.Save, 34)]
    [InlineData("", TransferPlaceKind.None, null)]
    public void PlaceKey_ReadsBackWhatItWrites(string key, TransferPlaceKind kind, int? id)
    {
        var place = TransferPlace.Parse(key);
        Assert.Equal(new TransferPlace(kind, id), place);
        Assert.Equal(key, place.Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("-3")]
    [InlineData("groupe-")]
    [InlineData("groupe-x")]
    [InlineData("99999999999")]
    public void PlaceKey_Unreadable_ShowsNothing(string? key) => Assert.Equal(TransferPlace.None, TransferPlace.Parse(key));
}
