using PKHeX.Core;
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

    // ---------- Deux sauvegardes : les deux sens, un seul à la fois ----------

    /// <summary>Les cases de la sauvegarde d'arrivée sont-elles dans cette colonne ?</summary>
    private static bool ArrivesIn(IRenderedComponent<Bank> cut, int side) => cut.FindAll($"[data-side='{side}'] .transfer-target-grid").Count == 1;

    /// <summary>La ligne de cette place dans la liste de la colonne : « Épée — Ghal » et « epee.sav (5G → 8G) ».</summary>
    private static async Task<string> OptionText(IRenderedComponent<Bank> cut, int side, string place)
    {
        await cut.Find(Field(side)).FocusInAsync(new());
        var text = cut.Find($".save-combobox-list [data-place='{place}']").TextContent;
        await cut.Find($"[data-side='{side}'] .save-combobox").FocusOutAsync(new());
        return text;
    }

    [Fact]
    public async Task TwoSaves_EitherWay_OneDirectionAtATime()
    {
        // Choix de l'utilisateur (2026-12-20) : entre deux sauvegardes, on glisse dans un sens ou dans l'autre, comme avec un groupe,
        // mais un seul sens jusqu'à la validation. Vraies sauvegardes de Bleu et de Rouge, qui échangent dans les deux sens.
        var blue = await StoreReal("sacha", "bleu.sav");
        var red = await StoreReal("sacha", "rouge.sav");
        Navigation.NavigateTo($"transfert?gauche={blue}&droite={red}");
        var cut = Render<Bank>();
        cut.WaitForText("Autre sauvegarde : Rouge");
        Assert.DoesNotContain("Ma sauvegarde", cut.Markup);
        Assert.DoesNotContain("Sauvegarde cible", cut.Markup);
        Assert.StartsWith("Bleu — ", cut.Find("[data-side='0'] .block-title").TextContent.Trim());
        Assert.StartsWith("Rouge — ", cut.Find("[data-side='1'] .block-title").TextContent.Trim());
        Assert.True(ArrivesIn(cut, 1));

        // Un transfert de gauche à droite : l'autre sens est refusé, en cliquant comme en glissant.
        await Slots(cut, 0)[0].DragStartAsync(new());
        await cut.Find("[data-side='1'] .transfer-target-grid").DropAsync(new());
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        var occupied = Slots(cut, 1).First(s => s.GetAttribute("title")!.Length > 0 && !s.ClassList.Contains("pending"));
        await occupied.ClickAsync(new());
        cut.WaitForText("Un seul sens à la fois : valide ou annule d'abord les modifications en attente.");
        await Slots(cut, 1)[0].DragStartAsync(new());
        await cut.Find("[data-side='0']").DropAsync(new());
        Assert.Equal((blue, red), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.Single(cut.FindAll(".pending-item .slot"));

        // Tout annulé : un clic sur un Pokémon de Rouge change de sens, et le sélectionne.
        await cut.Click("Tout annuler");
        await Slots(cut, 1)[0].ClickAsync(new());
        cut.WaitForText("Les Pokémon vont maintenant de « Rouge — ");
        Assert.Equal((red, blue), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.True(ArrivesIn(cut, 0));
        Assert.Contains("⇄ Transférer (1)", cut.Markup);
        Assert.EndsWith($"gauche={blue}&droite={red}", Navigation.Uri); // les colonnes n'ont pas bougé
        Assert.StartsWith("Bleu — ", cut.Find("[data-side='0'] .block-title").TextContent.Trim());
        Assert.Contains($"{blue}", await Options(cut, 0)); // Bleu est proposé comme cible de Rouge

        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(blue), out var written));
        var before = SwitchSaves.Old("bleu.sav");
        Assert.Equal(before.BoxData.Count(p => p.Species != 0) + 1, written!.BoxData.Count(p => p.Species != 0));

        // « Inverser » : le sens suit les colonnes, rien n'est rouvert.
        await SwapButton(cut).ClickAsync(new());
        cut.WaitForAssertion(() => Assert.True(ArrivesIn(cut, 1)));
        Assert.Equal((red, blue), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.EndsWith($"gauche={red}&droite={blue}", Navigation.Uri);
    }

    [Fact]
    public async Task TwoSaves_DraggingFromTheOtherSave_ChangesDirection()
    {
        var blackSave = SwitchSaves.Black();
        blackSave.SetBoxSlotAtIndex(SwitchSaves.Legal(blackSave, 504), 0, 0); // Ratentif
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", blackSave.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "n2.sav", SwitchSaves.Black2().Write().ToArray())).Ok);
        int black = Db.StoredSaveId("sacha", "noir.sav"), black2 = Db.StoredSaveId("sacha", "n2.sav");
        Navigation.NavigateTo($"transfert?sauvegarde={black2}&cible={black}"); // ancienne adresse
        var cut = Render<Bank>();
        cut.WaitForText("Autre sauvegarde : Noire");

        // Ratentif de Noire glissé dans une case vide de Noire 2.
        await cut.Find("[data-side='0'] .box-nav select").ChangeAsync(new() { Value = "20" }); // la vraie Noire 2 a ses premières boîtes pleines
        var empty = Slots(cut, 0).ToList().FindIndex(s => s.GetAttribute("title")!.Length == 0);
        await Slots(cut, 1)[0].DragStartAsync(new());
        await Slots(cut, 0)[empty].DropAsync(new());
        cut.WaitForText("Transfert ajouté aux modifications en attente (");
        Assert.Equal((black, black2), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.True(ArrivesIn(cut, 0));
        Assert.Contains($"case {empty + 1})", cut.Find(".pending-item .slot").GetAttribute("title"));
        Assert.Contains("pending", Slots(cut, 0)[empty].ClassList);
    }

    [Fact]
    public async Task TwoSaves_TheOtherSave_GreysWhatCannotComeBack()
    {
        // Demande de l'utilisateur (2026-12-20) : dans la sauvegarde d'arrivée aussi, les Pokémon qui ne peuvent pas faire le
        // trajet inverse sont grisés. Vraies sauvegardes : de Bleu (1G) vers Y (6G) ; une espèce d'après Mew ne va pas en 1G.
        var blue = await StoreReal("sacha", "bleu.sav");
        var y = await StoreReal("sacha", "y.sav");
        Navigation.NavigateTo($"transfert?gauche={blue}&droite={y}");
        var cut = Render<Bank>();
        cut.WaitForText("Autre sauvegarde : Y");
        var slots = Slots(cut, 1).Where(s => s.GetAttribute("title")!.Length > 0).ToList();
        var refused = slots.Where(s => s.ClassList.Contains("locked")).ToList();
        Assert.NotEmpty(refused);
        Assert.Contains(slots, s => !s.ClassList.Contains("locked")); // ceux de la 1G peuvent venir
        Assert.All(refused, s => Assert.EndsWith(" — ne peut pas aller dans l'autre sauvegarde", s.GetAttribute("title")));

        // Un clic donne la raison, sans changer de sens ; il ne se glisse pas.
        await refused[0].ClickAsync(new());
        cut.WaitForText("Ce Pokémon n'existe pas dans cette génération (espèce n°");
        Assert.Equal((blue, y), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.Equal("false", refused[0].GetAttribute("draggable"));
    }

    [Fact]
    public async Task TwoSaves_OnlyOneWay_StartsFromTheOneThatCanSend()
    {
        // Épée → Écarlate existe, Écarlate → Épée non : Écarlate à gauche, les Pokémon partent quand même d'Épée.
        var scarletSave = SwitchSaves.Scarlet();
        scarletSave.SetBoxSlotAtIndex(SwitchSaves.Legal(scarletSave, 25), 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(scarletSave))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword("Nabil", 778)))).Ok);
        int sword = Db.StoredSaveId("sacha", "epee.sav"), scarlet = Db.StoredSaveId("sacha", "ecarlate.sav");
        Navigation.NavigateTo($"transfert?gauche={scarlet}");
        var cut = Render<Bank>();
        cut.WaitForText("Sauvegarde ouverte : Écarlate");
        Assert.Contains("epee.sav (8G → 9G)", await OptionText(cut, 1, $"{sword}")); // proposée : ses Pokémon peuvent venir

        await Choose(cut, 1, $"{sword}");
        cut.WaitForText("Autre sauvegarde : Écarlate");
        Assert.Equal((sword, scarlet), (Session.StoredSaveId, Session.Target?.StoredSaveId));
        Assert.True(ArrivesIn(cut, 0));
        Assert.False(SwapButton(cut).HasAttribute("disabled")); // « Inverser » ne change que les colonnes

        Assert.Contains("locked", Slots(cut, 0)[0].ClassList); // aucun ne peut aller dans Épée
        await Slots(cut, 0)[0].ClickAsync(new());
        cut.WaitForText("Les Pokémon de « Écarlate — ");
        Assert.Contains("ne peuvent pas aller dans « Épée — ", cut.Find(".alert-danger").TextContent);
        Assert.Equal((sword, scarlet), (Session.StoredSaveId, Session.Target?.StoredSaveId));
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
