using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Transfert », transfert entre générations : choix d'une sauvegarde cible à la place du stockage interne (Écarlate
/// depuis la 8e génération, la 8e et Écarlate depuis la 7e, la 7e depuis Y, la 6e à Écarlate depuis Noire et Noire 2, Noire et Rubis Oméga depuis Perle, Ultra-Soleil et Let's Go depuis HeartGold, Diamant Étincelant depuis Perle, Perle, Noire, Rubis Oméga, Ultra-Soleil, Let's Go, Épée et Écarlate depuis Vert Feuille), Pokémon glissés ou « Transférer (N) »,
/// Pokémon grisés, confirmation (avertissement d'une arrivée illégale vers Let's Go), validation qui réécrit les deux
/// sauvegardes. Sauvegardes fabriquées ou vraies : <see cref="SwitchSaves"/>.
/// </summary>
public sealed partial class TransferPageTests : PageTestContext
{
    /// <summary>Suite d'espaces (retours à la ligne du balisage compris), ramenée à une seule dans le texte de la fenêtre.</summary>
    [System.Text.RegularExpressions.GeneratedRegex(@"\s+")]
    private static partial System.Text.RegularExpressions.Regex Spaces();

    private const int SuperRepel = 76;
    private const ushort Chimchar = 390, Ponyta = 77;

    /// <summary>
    /// Stocke Diamant Étincelant (Ouisticram tenant une Super Repousse, Ponyta absent d'Écarlate, Ouisticram) et Écarlate,
    /// puis ouvre Diamant Étincelant dans la page.
    /// </summary>
    private async Task<(IRenderedComponent<Bank> Cut, int SourceId, int TargetId)> RenderPair()
    {
        var bd = SwitchSaves.BrilliantDiamond();
        var first = SwitchSaves.Legal(bd, Chimchar);
        first.HeldItem = SuperRepel;
        first.RefreshChecksum();
        bd.SetBoxSlotAtIndex(first, 0, 0);
        bd.SetBoxSlotAtIndex(SwitchSaves.Legal(bd, Ponyta), 0, 1);
        bd.SetBoxSlotAtIndex(SwitchSaves.Legal(bd, Chimchar), 0, 2);
        Assert.True((await StoredSaves.AddAsync("sacha", "de.sav", SwitchSaves.File(bd))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "diamant");
        cut.WaitForText("Sauvegarde ouverte");
        return (cut, Db.StoredSaveId("sacha", "de.sav"), Db.StoredSaveId("sacha", "ecarlate.sav"));
    }

    private static async Task Choose(IRenderedComponent<Bank> cut, string text)
    {
        await cut.Find("#transfert-gauche").FocusInAsync(new());
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = text });
        await cut.Find(".save-combobox-list [role=option]").MouseDownAsync(new());
    }

    private static Task ChooseTarget(IRenderedComponent<Bank> cut, int? id) =>
        ChoosePlace(cut, id?.ToString() ?? "stockage");

    /// <summary>Choisit cette ligne dans la liste de la colonne de droite.</summary>
    private static async Task ChoosePlace(IRenderedComponent<Bank> cut, string place)
    {
        await cut.Find("#transfert-droite").FocusInAsync(new());
        await cut.Find($".save-combobox-list [data-place='{place}']").MouseDownAsync(new());
    }

    /// <summary>Lignes de la liste de droite : « Stockage interne », « Écarlate — Ghal · ecarlate.sav (8G → 9G) ».</summary>
    private static async Task<List<string>> TargetOptions(IRenderedComponent<Bank> cut)
    {
        await cut.Find("#transfert-droite").FocusInAsync(new());
        var options = cut.FindAll(".save-combobox-list [role=option]")
            .Select(o => (Name: o.Children[0].TextContent, Detail: o.Children[1].TextContent, IsGroup: o.GetAttribute("data-place")!.StartsWith('s')))
            .Select(o => o.IsGroup ? o.Name : $"{o.Name} · {o.Detail}").ToList();
        await cut.Find("[data-side='1'] .save-combobox").FocusOutAsync(new());
        return options;
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> SaveSlots(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".row > section:first-child .box-grid .slot");

    private static IReadOnlyList<AngleSharp.Dom.IElement> TargetSlots(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".transfer-target-grid .slot");

    [Fact]
    public async Task TargetChoice_OnlyScarletFromAnEighthGenerationSave()
    {
        var (cut, _, targetId) = await RenderPair();

        var options = await TargetOptions(cut);
        Assert.Equal(["Stockage interne", "Écarlate — Ghal · ecarlate.sav (8G → 9G)"], options);
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Écarlate — Ghal.");

        // Ouverte depuis Écarlate : Diamant Étincelant, où ses Pokémon redescendent depuis le 2026-12-21.
        await ChooseTarget(cut, null);
        await Choose(cut, "ecarlate");
        cut.WaitForText("Sauvegarde ouverte : Écarlate");
        Assert.Equal(["Stockage interne", "Diamant Étincelant — Ghal · de.sav (9G → 8G)"], await TargetOptions(cut));
        Assert.Contains("Stockage interne", cut.Find(".bank-zone").TextContent);
    }

    [Fact]
    public async Task TargetChoice_FromUltraSun_EighthGenerationGamesAndScarlet()
    {
        var us = SwitchSaves.UltraSun();
        us.SetBoxSlotAtIndex(SwitchSaves.Legal(us, 722), 0, 0); // Brindibou : absent de Diamant Étincelant
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", us.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "de.sav", SwitchSaves.File(SwitchSaves.BrilliantDiamond()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "pla.sav", SwitchSaves.File(SwitchSaves.Arceus()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "ultra");
        cut.WaitForText("Sauvegarde ouverte : Ultra-Soleil");

        var options = (await TargetOptions(cut)).ToHashSet();
        Assert.Equal(["Stockage interne", "Épée — Ghal · epee.sav (7G → 8G)", "Diamant Étincelant — Ghal · de.sav (7G → 8G)",
            "Légendes: Arceus — Ghal · pla.sav (7G → 8G)", "Écarlate — Ghal · ecarlate.sav (7G → 9G)"], options);

        await ChooseTarget(cut, Db.StoredSaveId("sacha", "de.sav"));
        cut.WaitForText("Autre sauvegarde : Diamant Étincelant — Ghal.");
        Assert.Contains("locked", SaveSlots(cut)[0].ClassList);
        await SaveSlots(cut)[0].ClickAsync(new());
        cut.WaitForText($"Brindibou : {SaveSession.SpeciesAbsentRefusal}");
    }

    [Fact]
    public async Task FromY_SeventhGenerationTargets_LetsGoWarnsOfIllegalArrival()
    {
        // Y (6G) : Soleil / Lune / Ultra et Let's Go (choix de l'utilisateur, aucun vrai jeu ne le fait), la 8e génération et Écarlate.
        var y = SwitchSaves.Y();
        y.SetBoxSlotAtIndex(SwitchSaves.Legal(y, 653), 0, 0); // Feunnec : absent de Let's Go
        var pikachu = SwitchSaves.Legal(y, 25);
        pikachu.HeldItem = 234; // Restes : Let's Go n'a pas d'objet tenu
        pikachu.RefreshChecksum();
        y.SetBoxSlotAtIndex(pikachu, 0, 1);
        Assert.True((await StoredSaves.AddAsync("sacha", "y.sav", y.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.UltraSun().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ro.sav", SwitchSaves.OmegaRuby().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "y.sav");
        cut.WaitForText("Sauvegarde ouverte : Y");

        var options = await TargetOptions(cut);
        // Rubis Oméga (même génération) aussi. Dresseur de la vraie Ultra-Soleil : Cayt.
        Assert.Equal(["Stockage interne", "Ultra-Soleil — Cayt · us.sav (6G → 7G)", "Let's Go, Pikachu — Ghal · lgpe.sav (6G → 7G)",
            "Épée — Ghal · epee.sav (6G → 8G)", "Écarlate — Ghal · ecarlate.sav (6G → 9G)"], options.Take(5));
        Assert.Matches(@"^Rubis Oméga — .+ · ro\.sav \(6G → 6G\)$", Assert.Single(options.Skip(5)));

        await ChooseTarget(cut, Db.StoredSaveId("sacha", "lgpe.sav"));
        cut.WaitForText("Autre sauvegarde : Let's Go, Pikachu — Ghal.");
        Assert.Contains("locked", SaveSlots(cut)[0].ClassList);
        await SaveSlots(cut)[1].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog); // Let's Go redescend en 6G depuis le 2026-12-20
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu ne reçoit que des Pokémon de Pokémon GO. PKHeX jugera ce Pokémon illégal à l'arrivée.", dialog);
        Assert.Contains("Objet rendu à ton sac : Restes", dialog);
    }

    [Fact]
    public async Task FromY_IntoUltraSun_NoIllegalWarning()
    {
        var y = SwitchSaves.Y();
        y.SetBoxSlotAtIndex(SwitchSaves.Legal(y, 25), 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "y.sav", y.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.UltraSun().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await OpenPair(cut, "y.sav", "us.sav");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");

        Assert.Contains("Arrive tel quel.", cut.Find(".transfer-confirm").TextContent);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task ChoosingTarget_ShowsItsBoxes_GreysWhatCannotGo()
    {
        var (cut, _, targetId) = await RenderPair();

        await ChooseTarget(cut, targetId);

        cut.WaitForText("Autre sauvegarde : Écarlate — Ghal.");
        Assert.Contains("Écarlate — Ghal", cut.Find(".bank-zone .block-title").TextContent);
        Assert.Equal(30, TargetSlots(cut).Count);
        Assert.EndsWith($"droite={targetId}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.Contains("⇄ Transférer (0)", cut.Text());

        // Ponyta n'existe pas dans Écarlate : grisé, un clic donne la raison.
        Assert.Contains("locked", SaveSlots(cut)[1].ClassList);
        Assert.DoesNotContain("locked", SaveSlots(cut)[0].ClassList);
        await SaveSlots(cut)[1].ClickAsync(new());
        cut.WaitForText($"Ponyta : {SaveSession.SpeciesAbsentRefusal}");

        // « Tout sélectionner » le saute.
        await cut.Click("Tout sélectionner");
        cut.WaitForText("⇄ Transférer (2)");

        // Retour au stockage interne.
        await ChooseTarget(cut, null);
        cut.WaitForAssertion(() => Assert.Empty(TargetSlots(cut)));
        Assert.DoesNotContain("locked", SaveSlots(cut)[1].ClassList);
    }

    [Fact]
    public async Task Transfer_ThenConfirm_RewritesBothSaves()
    {
        var (cut, sourceId, targetId) = await RenderPair();
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde");

        // Glissé de la case 1 vers la case 3 de la cible.
        await SaveSlots(cut)[0].DragStartAsync(new());
        await TargetSlots(cut)[2].DropAsync(new());
        cut.WaitForText("Transfert ajouté aux modifications en attente (Box 1, case 3)."); // « Box 1 » : nom de la sauvegarde vide de PKHeX
        Assert.Contains("⇄ Transférés (1)", cut.Text());
        var pending = Assert.Single(cut.FindAll(".pending-item .slot"));
        Assert.Equal("Ouisticram N.", pending.GetAttribute("title")![..13]);
        Assert.Contains("(8G → 9G, Box 1, case 3)", pending.GetAttribute("title"));
        Assert.Contains("pending", TargetSlots(cut)[2].ClassList);
        Assert.True(cut.Find("#transfert-droite").HasAttribute("disabled"));
        Assert.Contains("La validation modifie tes deux sauvegardes sur le serveur.", cut.Find(".bank-commit-warning").TextContent);

        // « Valider » demande d'abord confirmation ; « Annuler » ne change rien.
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Écarlate ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 9G redescend en 8G depuis le 2026-12-21
        Assert.Contains("Objet rendu à ton sac : Super Repousse", dialog);
        await cut.ClickOn(".transfer-confirm .btn-secondary"); // « Annuler »
        Assert.Empty(cut.FindAll(".transfer-confirm"));
        Assert.Single(cut.FindAll(".pending-item .slot"));

        await cut.Click("Valider");
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer » (le bouton de la barre de la boîte porte aussi ce mot)
        cut.WaitForText("Sauvegardes mises à jour sur le serveur. Télécharge-les et remplace celles de tes jeux avant de rejouer.");
        Assert.Empty(cut.FindAll(".pending-item .slot"));

        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var scarlet));
        var arrived = scarlet!.GetBoxSlotAtIndex(0, 2);
        Assert.Equal(Chimchar, arrived.Species);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(sourceId), out var bd));
        Assert.Equal(0, bd!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.Equal(1, SaveBag.ReadItems(bd, BagPlace.Bag)[SuperRepel]);

        // Un bouton par sauvegarde modifiée.
        await cut.Click("Télécharger « Écarlate — Ghal »");
        var download = Assert.Single(JSInterop.Invocations, i => i.Identifier == "downloadFileFromStream");
        Assert.Equal("ecarlate.sav", download.Arguments[0]);
        Assert.Single(cut.Buttons("Télécharger « Diamant Étincelant — Ghal »"));
    }

    [Fact]
    public async Task TransferButton_ThenUndo_PutsPokemonBack()
    {
        var (cut, _, targetId) = await RenderPair();
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde");

        await SaveSlots(cut)[2].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente (Box 1, case 1).");
        Assert.Equal("", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.StartsWith("Ouisticram", TargetSlots(cut)[0].GetAttribute("title"));

        await cut.Find(".pending-undo").ClickAsync(new());
        Assert.Empty(cut.FindAll(".pending-item .slot"));
        Assert.StartsWith("Ouisticram", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.Equal("", TargetSlots(cut)[0].GetAttribute("title"));
        Assert.False(cut.Find("#transfert-droite").HasAttribute("disabled"));
    }

    [Fact]
    public async Task TargetInAddress_ReopenedWithTheSave()
    {
        var (cut, sourceId, targetId) = await RenderPair();
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde");

        // Même circuit, page rouverte (lien, retour) : la cible revient avec la sauvegarde, et reste dans l'adresse.
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(navigation.GetUriWithQueryParameters("transfert",
            new Dictionary<string, object?> { ["sauvegarde"] = sourceId, ["cible"] = targetId }));
        var again = Render<Bank>();
        again.WaitForAssertion(() => Assert.Equal(30, TargetSlots(again).Count));
        Assert.Equal("Écarlate — Ghal · ecarlate.sav", again.Find("#transfert-droite").GetAttribute("value"));
        Assert.EndsWith($"cible={targetId}", navigation.Uri);
    }

    [Fact]
    public async Task FromBlack_NewerGenerationTargets_ItemKept_RewritesBothSaves()
    {
        // Noire (5G) : de la 6e génération à Écarlate, comme par Poké Transporter ; objet tenu gardé (choix de l'utilisateur).
        const ushort patrat = 504;
        const int leftovers = 234;
        var black = SwitchSaves.Black();
        var pk = SwitchSaves.Legal(black, patrat);
        pk.HeldItem = leftovers;
        pk.RefreshChecksum();
        black.SetBoxSlotAtIndex(pk, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", black.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "n2.sav", SwitchSaves.Black2().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "y.sav", SwitchSaves.Y().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ro.sav", SwitchSaves.OmegaRuby().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.UltraSun().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "noir.sav");
        cut.WaitForText("Sauvegarde ouverte : Noire");

        // Noire 2 (même génération), puis les jeux de la 6e génération à Écarlate.
        var options = await TargetOptions(cut);
        Assert.Equal(7, options.Count);
        Assert.Equal("Stockage interne", options[0]);
        Assert.Matches(@"^Noire 2 — .+ · n2\.sav \(5G → 5G\)$", options[1]);
        Assert.Matches(@"^Y — .+ · y\.sav \(5G → 6G\)$", options[2]);
        Assert.Matches(@"^Rubis Oméga — .+ · ro\.sav \(5G → 6G\)$", options[3]);
        Assert.Equal("Ultra-Soleil — Cayt · us.sav (5G → 7G)", options[4]);
        Assert.Equal("Épée — Ghal · epee.sav (5G → 8G)", options[5]);
        Assert.Equal("Écarlate — Ghal · ecarlate.sav (5G → 9G)", options[6]);

        var targetId = Db.StoredSaveId("sacha", "y.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Y");
        Assert.DoesNotContain("locked", SaveSlots(cut)[0].ClassList);
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Y ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 6G redescend en 5G depuis le 2026-12-20
        Assert.Contains("Ratentif", dialog);
        Assert.Contains("Arrive tel quel.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var y));
        var arrived = Assert.Single(y!.BoxData, p => p.Species == patrat && p.HeldItem == leftovers);
        Assert.IsType<PK6>(arrived);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "noir.sav")), out var reread));
        Assert.Equal(0, reread!.GetBoxSlotAtIndex(0, 0).Species);
        Assert.Single(cut.Buttons("Télécharger « Y — " + y.OT + " »"));
    }

    [Fact]
    public async Task FromPearl_IntoBlack_ItemKept_RewritesBothSaves()
    {
        // Perle (4G) → Noire (5G), comme par Poké Transfer, objet tenu gardé (choix de l'utilisateur). Un vrai Pokémon de
        // Perle tenant un objet passe en case 1 de la boîte 1 (échangé avec celui qui y était).
        var pearl = SwitchSaves.Old("perle.sav");
        var index = Enumerable.Range(0, pearl.SlotCount)
            .First(i => pearl.GetBoxSlotAtIndex(i) is { Species: not 0, IsEgg: false, HeldItem: not 0 });
        var (moving, first) = (pearl.GetBoxSlotAtIndex(index), pearl.GetBoxSlotAtIndex(0));
        pearl.SetBoxSlotAtIndex(moving, 0);
        pearl.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", pearl.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", SwitchSaves.Black().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "perle.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.Equal("Stockage interne", options[0]);
        Assert.Matches(@"^Noire — .+ · noir\.sav \(4G → 5G\)$", options[1]);
        var targetId = Db.StoredSaveId("sacha", "noir.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Noire");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("4G → 5G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Noire ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // 5G → 4G existe (2026-12-19)
        Assert.Contains("Arrive tel quel.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var black));
        var arrived = Assert.Single(black!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PK5>(arrived);
        Assert.Equal(moving.HeldItem, arrived.HeldItem);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "perle.sav")), out var reread));
        Assert.Equal(0, reread!.GetBoxSlotAtIndex(0, 0).Species);
    }

    [Fact]
    public async Task FromPearl_IntoOmegaRuby_HiddenMovesKept_RewritesBothSaves()
    {
        // Perle (4G) → Rubis Oméga (6G) : CS gardées (choix de l'utilisateur ; la conversion de PKHeX les retire). Le
        // Keunotor de Perle qui connaît Coupe passe en case 1 de la boîte 1.
        const ushort cut1 = 15;
        var pearl = SwitchSaves.Old("perle.sav");
        var index = Enumerable.Range(0, pearl.SlotCount)
            .First(i => pearl.GetBoxSlotAtIndex(i) is { Species: not 0, IsEgg: false } p && p.HasMove(cut1));
        var (moving, first) = (pearl.GetBoxSlotAtIndex(index), pearl.GetBoxSlotAtIndex(0));
        pearl.SetBoxSlotAtIndex(moving, 0);
        pearl.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", pearl.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", SwitchSaves.Black().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ro.sav", SwitchSaves.OmegaRuby().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "perle.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(3, options.Count);
        Assert.Matches(@"^Noire — .+ · noir\.sav \(4G → 5G\)$", options[1]);
        Assert.Matches(@"^Rubis Oméga — .+ · ro\.sav \(4G → 6G\)$", options[2]);
        var targetId = Db.StoredSaveId("sacha", "ro.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Rubis Oméga");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("4G → 6G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Rubis Oméga ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 6G redescend en 4G depuis le 2026-12-20
        Assert.Contains("Arrive tel quel.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var omegaRuby));
        var arrived = Assert.Single(omegaRuby!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PK6>(arrived);
        Assert.Equal(moving.Moves.ToArray(), arrived.Moves.ToArray());
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public async Task FromHeartGold_SeventhGenerationTargets_LetsGoWarnsOfIllegalArrival_ItemBackToBag()
    {
        // HeartGold (4G) → Ultra-Soleil comme par Pokémon Bank, ou Let's Go (choix de l'utilisateur, aucun vrai jeu ne le
        // fait). Un vrai Pokémon de HeartGold d'une espèce de Let's Go, tenant un objet, passe en case 1 de la boîte 1.
        var hg = SwitchSaves.Old("heartgold.sav");
        var index = Enumerable.Range(0, hg.SlotCount)
            .First(i => hg.GetBoxSlotAtIndex(i) is { Species: not 0, HeldItem: not 0 } p && PersonalTable.GG.IsPresentInGame(p.Species, p.Form));
        var (moving, first) = (hg.GetBoxSlotAtIndex(index), hg.GetBoxSlotAtIndex(0));
        hg.SetBoxSlotAtIndex(moving, 0);
        hg.SetBoxSlotAtIndex(first, index);
        var info = new PokemonInfo();
        Assert.True((await StoredSaves.AddAsync("sacha", "hg.sav", hg.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.UltraSun().Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "hg.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(3, options.Count);
        Assert.Contains("Ultra-Soleil — Cayt · us.sav (4G → 7G)", options);
        Assert.Contains("Let's Go, Pikachu — Ghal · lgpe.sav (4G → 7G)", options);
        await ChooseTarget(cut, Db.StoredSaveId("sacha", "lgpe.sav"));
        cut.WaitForText("Autre sauvegarde : Let's Go, Pikachu — Ghal.");
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog); // Let's Go redescend en 4G depuis le 2026-12-20
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu ne reçoit que des Pokémon de Pokémon GO.", dialog);
        Assert.Contains($"Objet rendu à ton sac : {info.ItemName(moving.HeldItem)}", dialog);
    }

    [Fact]
    public async Task FromPearl_EighthGenerationAndScarletTargets_IntoBrilliantDiamond_HomeTracker_RewritesBothSaves()
    {
        // Perle (4G) : la 8e génération et Écarlate proposées ; vers Diamant Étincelant (8G), puis par HOME : traceur HOME. Le premier Pokémon de Perle présent dans
        // Diamant Étincelant passe en case 1 de la boîte 1.
        var pearl = SwitchSaves.Old("perle.sav");
        var index = Enumerable.Range(0, pearl.SlotCount)
            .First(i => pearl.GetBoxSlotAtIndex(i) is { Species: not 0, IsEgg: false } p && PersonalTable.BDSP.IsPresentInGame(p.Species, p.Form));
        var (moving, first) = (pearl.GetBoxSlotAtIndex(index), pearl.GetBoxSlotAtIndex(0));
        pearl.SetBoxSlotAtIndex(moving, 0);
        pearl.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", pearl.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "de.sav", SwitchSaves.File(SwitchSaves.BrilliantDiamond()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet(ot: "Rapture", tid: 4242)))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "perle.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(4, options.Count);
        Assert.Contains("Écarlate — Rapture · ecarlate.sav (4G → 9G)", options);
        Assert.Contains("Épée — Ghal · epee.sav (4G → 8G)", options);
        Assert.Contains("Diamant Étincelant — Ghal · de.sav (4G → 8G)", options);
        var targetId = Db.StoredSaveId("sacha", "de.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Diamant Étincelant");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("4G → 8G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Diamant Étincelant ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 8G redescend en 4G depuis le 2026-12-21
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var bd));
        var arrived = Assert.Single(bd!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PB8>(arrived);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Theory]
    [InlineData("epee.sav", "Épée", "3G → 8G", typeof(PK8))]
    [InlineData("ecarlate.sav", "Écarlate", "3G → 9G", typeof(PK9))]
    public async Task FromLeafGreen_IntoHomeGame_BerryKept_HomeTracker_RewritesBothSaves(string file, string game, string route, Type format)
    {
        // Vert Feuille (3G) → Épée (8G) ou Écarlate (9G), comme par le Parc des Amis, Poké Transfer, Poké Transporter,
        // Pokémon Bank puis HOME : traceur HOME, Baie Oran gardée (numéro de la 4G et après). Le vrai Rondoudou de Vert
        // Feuille, qui la tient, passe en case 1 de la boîte 1.
        const ushort jigglypuff = 39, oranBerry = 155;
        var leafGreen = SwitchSaves.Old("vert-feuille.sav");
        var index = Enumerable.Range(0, leafGreen.SlotCount)
            .First(i => leafGreen.GetBoxSlotAtIndex(i) is { Species: jigglypuff, HeldItem: not 0 });
        var (moving, first) = (leafGreen.GetBoxSlotAtIndex(index), leafGreen.GetBoxSlotAtIndex(0));
        leafGreen.SetBoxSlotAtIndex(moving, 0);
        leafGreen.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "vert-feuille.sav", leafGreen.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "epee.sav", SwitchSaves.File(SwitchSaves.Sword()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ecarlate.sav", SwitchSaves.File(SwitchSaves.Scarlet(ot: "Rapture", tid: 4242)))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "vert-feuille.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(["Stockage interne", "Épée — Ghal · epee.sav (3G → 8G)", "Écarlate — Rapture · ecarlate.sav (3G → 9G)"], options);
        var targetId = Db.StoredSaveId("sacha", file);
        await ChooseTarget(cut, targetId);
        cut.WaitForText($"Autre sauvegarde : {game}");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains(route, cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains($"Transférer 1 Pokémon vers {game} ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 8G et la 9G redescendent en 3G (2026-12-21)
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var written));
        var arrived = Assert.Single(written!.BoxData, p => p.PID == moving.PID && p.Species == jigglypuff);
        Assert.IsType(format, arrived);
        Assert.Equal(oranBerry, arrived.HeldItem);
        Assert.NotEqual(0ul, ((IHomeTrack)arrived).Tracker);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Theory]
    [InlineData("rouge-feu.sav", "Rouge Feu", 3, "les jeux Game Boy n'échangent pas avec ceux de la Game Boy Advance", 254)]
    [InlineData("heartgold.sav", "Or HeartGold", 4, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo DS", 2001)]
    [InlineData("noire-2.sav", "Noire 2", 5, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo DS", 30002)]
    [InlineData("y.sav", "Y", 6, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo 3DS", 30001)]
    [InlineData("ultra-soleil.sav", "Ultra-Soleil", 7, "seule la Console virtuelle de la 3DS y mène, par Poké Transporter, avec d'autres règles", 30001)]
    [InlineData("epee.sav", "Épée", 8, "seule la Console virtuelle de la 3DS y mène, par Poké Transporter, Pokémon Bank et HOME, avec d'autres règles", 30001)]
    public async Task FromSilver_IntoNewerGame_WarnsOfIllegalArrival_AnnouncesNature(string file, string game, int generation, string reason, int location)
    {
        // Argent (2G) → Rouge Feu (3G), HeartGold (4G), Noire 2 (5G), Y (6G), Ultra-Soleil (7G) ou Épée (8G) : choix de l'utilisateur, aucun vrai jeu ne le fait (conversion du
        // site). Le premier Pokémon des boîtes de la vraie sauvegarde d'Argent passe.
        var silver = SwitchSaves.Old("argent.sav");
        var index = Enumerable.Range(0, silver.SlotCount).First(i => silver.GetBoxSlotAtIndex(i).Species != 0);
        var moving = silver.GetBoxSlotAtIndex(index);
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav", SwitchSaves.File(silver))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "argent.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.StartsWith($"{game} — ", options[1]);
        Assert.EndsWith($" · {file} (2G → {generation}G)", options[1]);
        var targetId = Db.StoredSaveId("sacha", file);
        await ChooseTarget(cut, targetId);
        cut.WaitForText($"Autre sauvegarde : {game}");

        await SaveSlots(cut)[index].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains($"2G → {generation}G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        // Le retour existe depuis la 3G (2026-12-18), la 4G et la 5G (2026-12-19), la 6G et la 7G (2026-12-20), la 8G (2026-12-21), pas encore depuis la 9G.
        Assert.Equal(generation > 8, dialog.Contains("il ne pourra plus revenir dans un jeu de 2G", StringComparison.Ordinal));
        Assert.Contains($"Transfert impossible dans le vrai jeu : {reason}.", dialog);
        var nature = new PokemonInfo().NatureName((byte)(moving.EXP % 25));
        Assert.Contains($"Nature {nature}, talent ", dialog);
        Assert.Contains("entraînement remis à zéro.", dialog);
        Assert.DoesNotContain("Arrive tel quel.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var target));
        var arrived = Assert.Single(target!.BoxData, p => p.Species == moving.Species && p.EXP == moving.EXP && p.MetLocation == location);
        Assert.Equal(generation, arrived.Format);
        Assert.Equal(moving.Nickname, arrived.Nickname);
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "argent.sav")), out var reread));
        // Les boîtes de la 2G sont des listes : les suivants remontent d'une case.
        Assert.DoesNotContain(reread!.BoxData, p => p.Species == moving.Species && p.EXP == moving.EXP);
        Assert.Equal(silver.BoxData.Count(p => p.Species != 0) - 1, reread.BoxData.Count(p => p.Species != 0));
    }

    [Fact]
    public async Task FromRed_IntoSilver_AsByTheTimeCapsule_WithoutCreatingAnItem()
    {
        // Rouge (1G) → Argent (2G) : le vrai Time Capsule (choix de l'utilisateur, 2026-12-11). Pas d'avertissement
        // d'arrivée illégale ; aucun objet créé (choix de l'utilisateur, 2026-12-19 : le vrai jeu donnerait un Ruban à Pois à
        // ce Rondoudou, d'après son taux de capture) ; pas de « sans retour » : 2G → 1G existe (2026-12-18).
        const ushort jigglypuff = 39;
        var red = SwitchSaves.Old("rouge.sav");
        var index = Enumerable.Range(0, red.SlotCount).First(i => red.GetBoxSlotAtIndex(i).Species == jigglypuff);
        var moving = red.GetBoxSlotAtIndex(index);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge.sav", SwitchSaves.File(red))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav", SwitchSaves.File(SwitchSaves.Old("argent.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "rouge.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.EndsWith(" · argent.sav (1G → 2G)", options[1]);
        var targetId = Db.StoredSaveId("sacha", "argent.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Argent"); // reconnue (nom du fichier) : PKHeX ne lit que « Or / Argent »

        await SaveSlots(cut)[index].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.DoesNotContain("Transfert impossible dans le vrai jeu", dialog);
        Assert.DoesNotContain("Tiendra", dialog);
        Assert.Contains("Arrive tel quel.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var target));
        var arrived = Assert.Single(target!.BoxData, p => p.Species == moving.Species && p.EXP == moving.EXP && p.HeldItem == 0);
        Assert.Equal(moving.Nickname, arrived.Nickname);
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "rouge.sav")), out var reread));
        Assert.Equal(red.BoxData.Count(p => p.Species != 0) - 1, reread!.BoxData.Count(p => p.Species != 0));
    }

    [Fact]
    public async Task FromFireRed_IntoRed_ThenIntoSilver_AnnouncesKeptMemory_ThenWhatItGetsBack()
    {
        // Rouge Feu (3G) → Rouge (1G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-18) : Surchauffe oubliée,
        // Restes rendus au sac, le Pokémon de la 3G gardé par le site ; puis Rouge → Argent : escale en 2G, il y retrouve
        // son bonheur et son Pokérus de la 3G.
        const ushort snorlax = 143, tid = 4321;
        var fromGba = new PK3
        {
            Species = snorlax, Language = (int)LanguageID.French, PID = 0x12345678, TID16 = tid, SID16 = 1234, OriginalTrainerName = "SACHA",
            Version = GameVersion.FR, Move1 = 33, Move2 = 315, HeldItem = ItemConverter.GetItemOld3(234), OriginalTrainerFriendship = 180,
            PokerusStrain = 1, PokerusDays = 2,
        };
        fromGba.CurrentLevel = 30;
        fromGba.Nickname = "RONFLEX";
        fromGba.HealPP();
        fromGba.RefreshChecksum();
        var fireRed = SwitchSaves.Old("rouge-feu.sav");
        fireRed.SetBoxSlotAtIndex(fromGba, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge-feu.sav", SwitchSaves.File(fireRed))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge.sav", SwitchSaves.File(SwitchSaves.Old("rouge.sav")))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav", SwitchSaves.File(SwitchSaves.Old("argent.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "rouge-feu.sav");
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.Contains(await TargetOptions(cut), o => o.EndsWith(" · rouge.sav (3G → 1G)", StringComparison.Ordinal));
        await ChooseTarget(cut, Db.StoredSaveId("sacha", "rouge.sav"));
        cut.WaitForText("Autre sauvegarde : Rouge");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Game Boy Advance n'échangent pas avec ceux de la Game Boy.", dialog);
        Assert.Contains("Attaques oubliées : Surchauffe", dialog);
        Assert.Contains("Objet rendu à ton sac : Restes", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 3G : nature", dialog);
        Assert.DoesNotContain("Sera un", dialog); // la 1G n'a pas de sexe
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        await OpenPair(cut, "rouge.sav", "argent.sav");
        // Sa boîte dans Rouge : la première case libre de la cible l'a reçu.
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "rouge.sav")), out var red));
        var index = Enumerable.Range(0, red!.SlotCount).First(i => red.GetBoxSlotAtIndex(i) is { Species: snorlax, TID16: tid });
        await cut.FindAll(".box-nav select")[0].ChangeAsync(new() { Value = (index / red.BoxSlotCount).ToString() });
        await SaveSlots(cut)[index % red.BoxSlotCount].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("Retrouve ce qu'il avait en 3G : bonheur (180), Pokérus.", dialog);
    }

    [Fact]
    public async Task FromFireRed_IntoSilver_WarnsIllegal_AnnouncesMovesItemKeptMemoryAndGender()
    {
        // Rouge Feu (3G) → Argent (2G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-18) : une Héricendre
        // chromatique femelle (la 2G n'en a pas : elle sera un mâle), Surchauffe oubliée, Bandeau Choix rendu au sac, ce
        // que la 2G n'a pas gardé par le site ; pas de « sans retour ».
        const ushort cyndaquil = 155, tid = 4321, sid = 1234, low = 0x10;
        var female = new PK3
        {
            Species = cyndaquil, Language = (int)LanguageID.French, PID = (uint)((tid ^ sid ^ low) << 16 | low), TID16 = tid, SID16 = sid,
            OriginalTrainerName = "SACHA", Version = GameVersion.FR, Move1 = 33, Move2 = 315, HeldItem = ItemConverter.GetItemOld3(220),
        };
        female.CurrentLevel = 20;
        female.Nickname = "HERICENDRE";
        female.HealPP();
        female.RefreshChecksum();
        var fireRed = SwitchSaves.Old("rouge-feu.sav");
        fireRed.SetBoxSlotAtIndex(female, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge-feu.sav", SwitchSaves.File(fireRed))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav", SwitchSaves.File(SwitchSaves.Old("argent.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "rouge-feu.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Contains(options, o => o.EndsWith(" · argent.sav (3G → 2G)", StringComparison.Ordinal));
        var targetId = Db.StoredSaveId("sacha", "argent.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Argent");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Game Boy Advance n'échangent pas avec ceux de la Game Boy.", dialog);
        Assert.Contains("Attaques oubliées : Surchauffe", dialog);
        Assert.Contains("Objet rendu à ton sac : Bandeau Choix", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 3G : nature", dialog);
        Assert.Contains("IV, EV, Ball, rubans et lieu de capture.", dialog);
        Assert.Contains("Sera un mâle en 2G : ses DV ne peuvent pas garder à la fois son chromatique et son sexe.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var silver));
        var arrived = Assert.IsType<PK2>(Assert.Single(silver!.BoxData, p => p.Species == cyndaquil && p.TID16 == tid));
        Assert.True(arrived.IsShiny);
        await using (var db = Db.NewContext())
            Assert.Equal(female.PID, new PK3(db.Gen3Memories.Single().Data).PID);

        // Retour : Argent ouvert, Rouge Feu en cible ; elle redevient l'Héricendre de la 3G, sans avertissement d'illégalité.
        await OpenPair(cut, "argent.sav", "rouge-feu.sav");
        await SaveSlots(cut).First(s => (s.GetAttribute("title") ?? "").StartsWith("Héricendre", StringComparison.Ordinal)).ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.Contains("Redevient le Pokémon qu'il était en 3G : nature ", dialog);
        Assert.DoesNotContain("Transfert impossible dans le vrai jeu", dialog);
    }

    [Fact]
    public async Task FromSilver_IntoRed_ByTheTimeCapsule_AnnouncesItemMovesAndKeptMemory()
    {
        // Argent (2G) → Rouge (1G), le Time Capsule (choix de l'utilisateur, 2026-12-18) : Restes rendus au sac,
        // Malédiction oubliée, bonheur, Pokérus et données de capture gardés par le site ; ni « sans retour », ni arrivée
        // illégale.
        const ushort snorlax = 143;
        var snorlaxOfCrystal = new PK2
        {
            Species = snorlax, OriginalTrainerName = "SACHA", TID16 = 4321, Move1 = 33, Move2 = 174,
            HeldItem = ItemConverter.GetItemOld2(234), CurrentFriendship = 200, PokerusStrain = 1, PokerusDays = 3, MetLocation = 5, MetLevel = 20,
        };
        snorlaxOfCrystal.CurrentLevel = 30;
        snorlaxOfCrystal.HealPP();
        var silver = SwitchSaves.Old("argent.sav");
        silver.SetBoxSlotAtIndex(snorlaxOfCrystal, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "argent.sav", SwitchSaves.File(silver))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge.sav", SwitchSaves.File(SwitchSaves.Old("rouge.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "argent.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Contains(options, o => o.EndsWith(" · rouge.sav (2G → 1G)", StringComparison.Ordinal));
        var targetId = Db.StoredSaveId("sacha", "rouge.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Rouge");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.DoesNotContain("Transfert impossible dans le vrai jeu", dialog);
        Assert.Contains("Attaques oubliées : Malédiction", dialog);
        Assert.Contains("Objet rendu à ton sac : Restes", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 2G : bonheur (200), Pokérus, données de capture.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var red));
        var arrived = Assert.IsType<PK1>(Assert.Single(red!.BoxData, p => p.Species == snorlax && p.TID16 == 4321));
        Assert.Equal([33], arrived.Moves.Where(m => m != 0));
        await using var db = Db.NewContext();
        Assert.Equal(200, db.Gen2Memories.Single().Friendship);
    }

    [Theory]
    [InlineData("rouge-feu.sav", "Rouge Feu", 3, "les jeux Game Boy n'échangent pas avec ceux de la Game Boy Advance", 254)]
    [InlineData("heartgold.sav", "Or HeartGold", 4, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo DS", 2001)]
    [InlineData("noire-2.sav", "Noire 2", 5, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo DS", 30002)]
    [InlineData("y.sav", "Y", 6, "les jeux Game Boy n'échangent pas avec ceux de la Nintendo 3DS", 30001)]
    [InlineData("ultra-soleil.sav", "Ultra-Soleil", 7, "seule la Console virtuelle de la 3DS y mène, par Poké Transporter, avec d'autres règles", 30001)]
    [InlineData("epee.sav", "Épée", 8, "seule la Console virtuelle de la 3DS y mène, par Poké Transporter, Pokémon Bank et HOME, avec d'autres règles", 30001)]
    public async Task FromRed_IntoNewerGame_WarnsOfIllegalArrival_AnnouncesNature_NoItem(string file, string game, int generation, string reason, int location)
    {
        // Rouge (1G) → Rouge Feu (3G), HeartGold (4G), Noire 2 (5G), Y (6G), Ultra-Soleil (7G) ou Épée (8G) : choix de l'utilisateur, aucun vrai jeu ne le fait (Time Capsule
        // puis conversion du site, 2026-12-11) ; aucun objet, même pour un Rondoudou (Ruban à Pois par le Time Capsule).
        const ushort jigglypuff = 39;
        var red = SwitchSaves.Old("rouge.sav");
        var index = Enumerable.Range(0, red.SlotCount).First(i => red.GetBoxSlotAtIndex(i).Species == jigglypuff);
        var moving = red.GetBoxSlotAtIndex(index);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge.sav", SwitchSaves.File(red))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(SwitchSaves.Old(file)))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "rouge.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.EndsWith($" · {file} (1G → {generation}G)", options[1]);
        var targetId = Db.StoredSaveId("sacha", file);
        await ChooseTarget(cut, targetId);
        cut.WaitForText($"Autre sauvegarde : {game}");

        await SaveSlots(cut)[index].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = string.Join(' ', cut.Find(".transfer-confirm").TextContent.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        // Le retour existe depuis la 3G (2026-12-18), la 4G et la 5G (2026-12-19), la 6G et la 7G (2026-12-20), la 8G (2026-12-21), pas encore depuis la 9G.
        Assert.Equal(generation > 8, dialog.Contains("il ne pourra plus revenir dans un jeu de 1G", StringComparison.Ordinal));
        Assert.Contains($"Transfert impossible dans le vrai jeu : {reason}.", dialog);
        var nature = new PokemonInfo().NatureName((byte)(moving.EXP % 25));
        Assert.Contains($"Nature {nature}, talent ", dialog);
        Assert.DoesNotContain("Tiendra", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var target));
        var arrived = Assert.Single(target!.BoxData, p => p.Species == jigglypuff && p.EXP == moving.EXP && p.MetLocation == location);
        Assert.Equal((generation, 0), (arrived.Format, arrived.HeldItem));
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "rouge.sav")), out var reread));
        Assert.Equal(red.BoxData.Count(p => p.Species != 0) - 1, reread!.BoxData.Count(p => p.Species != 0));
    }

    [Fact]
    public async Task FromLeafGreen_IntoPearl_ItemKept_RewritesBothSaves()
    {
        // Vert Feuille (3G) → Perle (4G), comme par le Parc des Amis, objet tenu gardé sous son numéro de la 4G. Le vrai
        // Rondoudou de Vert Feuille tenant une Baie Oran passe en case 1 de la boîte 1 (échangé avec celui qui y était).
        var leafGreen = SwitchSaves.Old("vert-feuille.sav");
        var index = Enumerable.Range(0, leafGreen.SlotCount)
            .First(i => leafGreen.GetBoxSlotAtIndex(i) is { Species: not 0, IsEgg: false, HeldItem: not 0 });
        var (moving, first) = (leafGreen.GetBoxSlotAtIndex(index), leafGreen.GetBoxSlotAtIndex(0));
        leafGreen.SetBoxSlotAtIndex(moving, 0);
        leafGreen.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "vert-feuille.sav", leafGreen.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", SwitchSaves.Old("perle.sav").Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "vert-feuille.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.Equal("Stockage interne", options[0]);
        Assert.Matches(@"^Perle — .+ · perle\.sav \(3G → 4G\)$", options[1]);
        var targetId = Db.StoredSaveId("sacha", "perle.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Perle"); // reconnue d'après ses Pokémon : PKHeX ne lit que « Diamant / Perle »

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("3G → 4G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Perle ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // 4G → 3G existe (2026-12-19)
        Assert.Contains("Arrive tel quel.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var pearl));
        var arrived = Assert.Single(pearl!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PK4>(arrived);
        Assert.Equal(SaveBag.HeldItem(moving), arrived.HeldItem);
        Assert.Equal(Locations.Transfer3, arrived.MetLocation);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "vert-feuille.sav")), out var reread));
        Assert.Equal(0, reread!.GetBoxSlotAtIndex(0, 0).Species);
    }

    [Fact]
    public async Task FromPearl_IntoFireRed_AnnouncesWhatChangesAndWhatIsKept_ThenBack()
    {
        // Perle (4G) → Rouge Feu (3G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19), puis retour.
        const ushort pidgey = 16;
        var moving = new PK4
        {
            Species = pidgey, Language = (int)LanguageID.French, PID = 0x12345679, TID16 = 4321, SID16 = 1234, OriginalTrainerName = "SACHA",
            Version = GameVersion.P, Ball = (byte)Ball.Dusk, MetLocation = 16, Move1 = 33, Move2 = 355, HeldItem = 270, RibbonChampionSinnoh = true,
        };
        moving.CurrentLevel = 30;
        moving.Nickname = SpeciesName.GetSpeciesNameGeneration(pidgey, moving.Language, 4);
        moving.Ability = 77;
        moving.HealPP();
        moving.RefreshChecksum();
        var pearl = SwitchSaves.Old("perle.sav");
        pearl.SetBoxSlotAtIndex(moving, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", SwitchSaves.File(pearl))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge-feu.sav", SwitchSaves.File(SwitchSaves.Old("rouge-feu.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "perle.sav");
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.Contains(await TargetOptions(cut), o => o.EndsWith(" · rouge-feu.sav (4G → 3G)", StringComparison.Ordinal));
        var targetId = Db.StoredSaveId("sacha", "rouge-feu.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Rouge Feu");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo DS reçoivent les Pokémon de la Game Boy Advance, mais n'y en renvoient pas.", dialog);
        Assert.Contains("Attaques oubliées : Atterrissage", dialog);
        Assert.Contains("Objet rendu à ton sac : Orbe Vie", dialog);
        Assert.Contains("Aura le talent Regard Vif en 3G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 3G.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 4G : lieu et date de capture, rubans de la 4G, talent Pieds Confus, Ball.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var fireRed));
        var index = Enumerable.Range(0, fireRed!.SlotCount).First(i => fireRed.GetBoxSlotAtIndex(i).PID == moving.PID);

        // Retour : il redevient le Roucool de Perle, sans avertissement d'illégalité.
        await OpenPair(cut, "rouge-feu.sav", "perle.sav");
        await cut.FindAll(".box-nav select")[0].ChangeAsync(new() { Value = (index / fireRed.BoxSlotCount).ToString() });
        await SaveSlots(cut)[index % fireRed.BoxSlotCount].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Redevient le Pokémon qu'il était en 4G : nature ", dialog);
        Assert.Contains(", talent Pieds Confus.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task FromBlack2_IntoPearl_AnnouncesWhatChangesAndWhatIsKept_ThenBack()
    {
        // Noire 2 (5G) → Perle (4G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-19), puis retour : Roucool
        // (talent caché, Rêve Ball, Évoluroc), Spinda (garde ses taches) et Motisma Lavage.
        var black2 = SwitchSaves.Black2();
        var pidgey = Gen5Pokemon(16, 0x12345679, abilitySlot: 2);
        pidgey.Move2 = 520;
        pidgey.HeldItem = 538;
        pidgey.Ball = (byte)Ball.Dream;
        var rotom = Gen5Pokemon(479, 0x32345679);
        rotom.Form = 2;
        black2.SetBoxSlotAtIndex(pidgey, 0, 0);
        black2.SetBoxSlotAtIndex(Gen5Pokemon(327, 0x22345679), 0, 1);
        black2.SetBoxSlotAtIndex(rotom, 0, 2);
        Assert.True((await StoredSaves.AddAsync("sacha", "noire-2.sav", SwitchSaves.File(black2))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", SwitchSaves.File(SwitchSaves.Old("perle.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "noire-2.sav");
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.Contains(await TargetOptions(cut), o => o.EndsWith(" · perle.sav (5G → 4G)", StringComparison.Ordinal));
        var targetId = Db.StoredSaveId("sacha", "perle.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Perle");

        foreach (var slot in new[] { 0, 1, 2 })
            await SaveSlots(cut)[slot].ClickAsync(new() { CtrlKey = true });
        await cut.Click("⇄ Transférer (3)");
        cut.WaitForText("en attente");
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux de la 5e génération reçoivent les Pokémon de la 4e, mais n'y en renvoient pas.", dialog);
        Assert.Contains("Attaques oubliées : Aire d’Herbe", dialog);
        Assert.Contains("Objet rendu à ton sac : Évoluroc", dialog);
        Assert.Contains("Aura le talent Regard Vif en 4G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 4G.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 5G : lieu et date de capture, PID, talent Cœur de Coq, Ball.", dialog);
        Assert.Contains("Garde ses taches, mais aura la nature ", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 5G : lieu et date de capture, nature Modeste.", dialog);
        Assert.Contains("Prendra sa forme normale : Perle n'a pas l'autre.", dialog);
        Assert.Contains("lieu et date de capture, PID, forme.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var pearl));
        var index = Enumerable.Range(0, pearl!.SlotCount).First(i => pearl.GetBoxSlotAtIndex(i) is { Species: 16, ID32: var id } && id == pidgey.ID32);
        Assert.Equal(Nature.Modest, pearl.GetBoxSlotAtIndex(index).Nature);

        // Retour : il redevient le Roucool de Noire 2, sans avertissement d'illégalité.
        await OpenPair(cut, "perle.sav", "noire-2.sav");
        await cut.FindAll(".box-nav select")[0].ChangeAsync(new() { Value = (index / pearl.BoxSlotCount).ToString() });
        await SaveSlots(cut)[index % pearl.BoxSlotCount].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Redevient le Pokémon qu'il était en 5G : nature Modeste, talent Cœur de Coq.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task FromOmegaRuby_IntoBlack_AnnouncesWhatChangesAndWhatIsKept_ThenIntoYAndBack()
    {
        // Rubis Oméga (6G) → Noire (5G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : Pikachu Cosplay au nom
        // et au dresseur trop longs, Funécire (talent caché absent de la 5G), Spinda et Keldeo Décidé ; puis Y et Rubis Oméga.
        var omegaRuby = SwitchSaves.OmegaRuby();
        var pikachu = Gen6ToGen5TransferTests.Pokemon(25, gender: 1);
        pikachu.Form = 3;
        pikachu.HeldItem = 640;
        var litwick = Gen6ToGen5TransferTests.Pokemon(607, 0x22345679);
        var spinda = Gen6ToGen5TransferTests.Pokemon(327, 0x32345679, 0);
        var keldeo = Gen6ToGen5TransferTests.Pokemon(647, 0x42345679, 0);
        keldeo.Form = 1;
        foreach (var (pk, slot) in new[] { pikachu, litwick, spinda, keldeo }.Select((p, i) => (p, i)))
            omegaRuby.SetBoxSlotAtIndex(pk, 0, slot);
        foreach (var (file, save) in new[] { ("rubis-omega.sav", omegaRuby), ("noir.sav", SwitchSaves.Black()), ("y.sav", SwitchSaves.Y()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "rubis-omega.sav", "noir.sav", " · noir.sav (6G → 5G)", 0, 1, 2, 3);

        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : le Poké Transporter mène de la 5e génération à la 6e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Attaques oubliées : Camaraderie", dialog);
        Assert.Contains("Objet rendu à ton sac : Veste de Combat", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 5G : un surnom y a 10 lettres au plus.", dialog);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 5G : un nom y a 7 lettres au plus.", dialog);
        Assert.Contains("Sera un Pikachu normal, jusqu'à son retour dans Rubis Oméga / Saphir Alpha.", dialog);
        Assert.Contains("surnom entier, nom entier du dresseur, costume, rubans et souvenirs de la 6G.", dialog);
        Assert.Contains("Aura le talent Marque Ombre en 5G.", dialog);
        Assert.Contains("Une de ses taches se décalera un peu en 5G, pour garder son sexe.", dialog);
        Assert.Contains("Prendra sa forme normale : Noire n'a pas l'autre.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        // Vers Y : il redevient celui de la 6G, sans son costume ; puis Rubis Oméga : il le remet.
        dialog = await Send(cut, "noir.sav", "y.sav", null, SlotOf("noir.sav", 25));
        Assert.Contains("Redevient le Pokémon qu'il était en 6G : nature Modeste, talent Paratonnerre.", dialog);
        Assert.Contains("Reste un Pikachu normal ; le site garde son costume jusqu'à son retour dans Rubis Oméga / Saphir Alpha.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        dialog = await Send(cut, "y.sav", "rubis-omega.sav", null, SlotOf("y.sav", 25));
        Assert.Contains("Remet son costume de Pikachu Cosplay.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        // Directement vers Y : il le quitte de nouveau.
        dialog = await Send(cut, "rubis-omega.sav", "y.sav", null, SlotOf("rubis-omega.sav", 25));
        Assert.Contains("Sera un Pikachu normal, que PKHeX jugera illégal ; le site garde son costume jusqu'à son retour dans Rubis Oméga / Saphir Alpha.", dialog);
    }

    [Fact]
    public async Task FromUltraSun_IntoY_AnnouncesWhatChangesAndWhatIsKept_ThenBack()
    {
        // Ultra-Soleil (7G) → Y (6G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-20) : Ectoplasma entraîné, au
        // cristal Z, et un Miaouss d'Alola grisé ; puis le retour.
        var ultraSun = SwitchSaves.UltraSun();
        var gengar = Gen7ToGen6TransferTests.Pokemon(94);
        gengar.HeldItem = 776;
        ultraSun.SetBoxSlotAtIndex(gengar, 0, 0);
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(52, 0x22345679, form: 1), 0, 1);
        foreach (var (file, save) in new[] { ("ultra-soleil.sav", ultraSun), ("y.sav", SwitchSaves.Y()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ultra-soleil.sav", "y.sav", " · y.sav (7G → 6G)", 0);

        Assert.Contains("Miaouss N.30 — ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[1].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Pokémon Bank mène de la 6e génération à la 7e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Attaques oubliées : Estocorne", dialog);
        Assert.Contains("PP Plus rendus à ton sac : 1", dialog);
        Assert.Contains("Part sans son cristal Z (Normazélite) : ce n'est qu'une copie, l'original reste dans ton sac.", dialog);
        Assert.DoesNotContain("Objet rendu", dialog);
        Assert.Contains("Aura le talent Lévitation en 6G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 6G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 6G pour ses stats d'entraînement ultime (Attaque, Vitesse).", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 7G : lieu et date de capture, talent Corps Maudit, Ball, vrais IV et entraînement ultime, rubans de la 7G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "ultra-soleil.sav", null, SlotOf("y.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 7G : nature Modeste, talent Corps Maudit.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal")); // le vrai sens de Pokémon Bank
    }

    [Fact]
    public async Task FromUltraSunAndLetsGo_IntoBlack2_AnnounceBothSteps_ThenIntoY_AnnouncesTheRest()
    {
        var ultraSun = SwitchSaves.UltraSun();
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(94), 0, 0);
        var letsGo = SwitchSaves.LetsGo("Lili", 777);
        letsGo.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.LetsGoPokemon(), 0, 0);
        foreach (var (file, save) in new[] { ("ultra-soleil.sav", ultraSun), ("lets-go.sav", letsGo), ("noire-2.sav", SwitchSaves.Black2()), ("y.sav", SwitchSaves.Y()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ultra-soleil.sav", "noire-2.sav", " · noire-2.sav (7G → 5G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 5G", dialog);
        Assert.Contains("Aura le talent Lévitation en 5G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 5G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 5G pour ses stats d'entraînement ultime (Attaque, Vitesse).", dialog);
        Assert.Contains("rendus s'il revient en 7G : lieu et date de capture, ", dialog);
        Assert.Contains("surnom entier, nom entier du dresseur, talent Corps Maudit, Ball, vrais IV et entraînement ultime, rubans et souvenirs que la 5G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "noire-2.sav", "y.sav", null, SlotOf("noire-2.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 6G la nature Modeste, talent Lévitation ; le site garde le reste jusqu'à son retour en 7G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "lets-go.sav", "noire-2.sav", " · noire-2.sav (7G → 5G)", 0);
        Assert.Contains("n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Nintendo DS.", dialog);
        Assert.Contains("Arrivera avec 0 EV : la 5G ne connaît pas ses bonbons.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        dialog = await Send(cut, "noire-2.sav", "y.sav", null, SlotOf("noire-2.sav", 16));
        Assert.Contains("le site garde le reste jusqu'à son retour dans Let's Go.", dialog);
    }

    [Fact]
    public async Task FromUltraSun_IntoPearl_AnnouncesTheThreeSteps_ThenIntoBlack2_AnnouncesTheRest()
    {
        var ultraSun = SwitchSaves.UltraSun();
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(94), 0, 0);
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(327, 0x22345679), 0, 1);
        foreach (var (file, save) in new[] { ("ultra-soleil.sav", ultraSun), ("perle.sav", SwitchSaves.Old("perle.sav")), ("noire-2.sav", SwitchSaves.Black2()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ultra-soleil.sav", "perle.sav", " · perle.sav (7G → 4G)", 0, 1);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 4G", dialog);
        Assert.Contains("Aura le talent Lévitation en 4G.", dialog);
        Assert.Contains("Garde ses taches, mais aura la nature ", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 4G pour ses stats d'entraînement ultime (Attaque, Vitesse).", dialog);
        Assert.Contains("vrais IV et entraînement ultime, rubans et souvenirs que la 4G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "perle.sav", "noire-2.sav", null, SlotOf("perle.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 5G la nature Modeste, talent Lévitation ; le site garde le reste jusqu'à son retour en 7G.", dialog);
    }

    [Fact]
    public async Task FromUltraSunAndLetsGo_IntoFireRed_AnnounceTheFourSteps_ThenIntoPearl_AnnouncesTheRest()
    {
        // Ultra-Soleil et Let's Go (7G) → Rouge Feu (3G), qu'aucun vrai jeu ne fait : Ectoplasma entraîné et Deoxys Défense ; puis
        // Perle (4G), où Ectoplasma n'a jamais été.
        var ultraSun = SwitchSaves.UltraSun();
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(94), 0, 0);
        ultraSun.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.Pokemon(386, 0x22345679, form: 2), 0, 1);
        var letsGo = SwitchSaves.LetsGo("Lili", 777);
        letsGo.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.LetsGoPokemon(), 0, 0);
        foreach (var (file, save) in new[] { ("ultra-soleil.sav", ultraSun), ("lets-go.sav", letsGo), ("rouge-feu.sav", SwitchSaves.Old("rouge-feu.sav")), ("perle.sav", SwitchSaves.Old("perle.sav")) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ultra-soleil.sav", "rouge-feu.sav", " · rouge-feu.sav (7G → 3G)", 0, 1);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS ne renvoient pas de Pokémon vers la Game Boy Advance.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 3G", dialog);
        Assert.Contains("Aura le talent Lévitation en 3G.", dialog);
        Assert.Contains("Prendra la forme que Rouge Feu donne à Deoxys.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 3G pour ses stats d'entraînement ultime (Attaque, Vitesse).", dialog);
        Assert.Contains("rendus s'il revient en 7G : lieu et date de capture, ", dialog);
        Assert.Contains("vrais IV et entraînement ultime, rubans et souvenirs que la 3G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "rouge-feu.sav", "perle.sav", null, SlotOf("rouge-feu.sav", 94));
        Assert.Contains("Aura en 4G la nature Modeste, talent Lévitation ; le site garde le reste jusqu'à son retour en 7G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "lets-go.sav", "rouge-feu.sav", " · rouge-feu.sav (7G → 3G)", 0);
        Assert.Contains("n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Game Boy Advance.", dialog);
        Assert.Contains("Arrivera avec 0 EV : la 3G ne connaît pas ses bonbons.", dialog);
    }

    [Fact]
    public async Task FromLetsGo_IntoY_AnnouncesItsCandies_ThenWhatItGetsBack()
    {
        var letsGo = SwitchSaves.LetsGo("Lili", 777);
        letsGo.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.LetsGoPokemon(), 0, 0);
        foreach (var (file, save) in new[] { ("lets-go.sav", letsGo), ("y.sav", SwitchSaves.Y()), ("ultra-soleil.sav", SwitchSaves.UltraSun()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "lets-go.sav", "y.sav", " · y.sav (7G → 6G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Let's Go, Pikachu n'envoie ses Pokémon que vers Pokémon HOME, pas vers la Nintendo 3DS.", dialog);
        Assert.Contains("Arrivera avec 0 EV : la 6G ne connaît pas ses bonbons.", dialog);
        Assert.Contains("stats d'entraînement ultime (Défense).", dialog);
        Assert.Contains("rendus s'il revient dans Let's Go : lieu et date de capture, vrais IV et entraînement ultime, bonbons.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "ultra-soleil.sav", null, SlotOf("y.sav", 16));
        Assert.Contains("Retrouve ses vrais IV et son entraînement ultime ; le site garde ses bonbons jusqu'à son retour dans Let's Go.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "ultra-soleil.sav", "lets-go.sav", null, SlotOf("ultra-soleil.sav", 16));
        Assert.Contains("Redevient le Pokémon qu'il était dans Let's Go : nature Modeste, talent ", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task FromSword_IntoUltraSun_AnnouncesWhatChangesAndWhatIsKept_ThenBack()
    {
        // Épée (8G) → Ultra-Soleil (7G), qu'aucun vrai jeu ne fait (choix de l'utilisateur, 2026-12-21) : un Smogo à la menthe et au
        // talent de la 8G, un Ponyta de Galar grisé ; puis le retour.
        var sword = SwitchSaves.Sword("Nabil", 778);
        var koffing = Gen8ToGen7TransferTests.Pokemon(109);
        (koffing.Ability, koffing.AbilityNumber, koffing.HeldItem) = (256, 2, 1120); // Gaz Inhibiteur, Grosses Bottes
        sword.SetBoxSlotAtIndex(koffing, 0, 0);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(77, 0x22345679, form: 1), 0, 1);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("ultra-soleil.sav", SwitchSaves.UltraSun()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "epee.sav", "ultra-soleil.sav", " · ultra-soleil.sav (8G → 7G)", 0);

        Assert.Contains("Ponyta N.30 — ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[1].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Pokémon HOME mène de la 7e génération à la 8e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Attaques oubliées : ", dialog);
        Assert.Contains("Objet rendu à ton sac : Grosses Bottes", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 7G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 7G.", dialog);
        Assert.DoesNotContain("Sera dans une", dialog); // la Rêve Ball existe en 7G
        Assert.Contains("Gardés par le site, rendus s'il revient en 8G : lieu et date de capture, nature Modeste et sa menthe, talent Gaz Inhibiteur, facteur Gigamax, niveau Dynamax, rubans et marques de la 8G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "ultra-soleil.sav", "epee.sav", null, SlotOf("ultra-soleil.sav", 109));
        Assert.Contains("Redevient le Pokémon qu'il était en 8G : nature Modeste, talent Gaz Inhibiteur.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal")); // le vrai sens de Pokémon HOME
    }

    [Fact]
    public async Task FromScarlet_IntoSword_LikeHome_AnnouncesWhatTheSiteKeeps_ThenBack()
    {
        // Écarlate (9G) → Épée (8G), que HOME fait en vrai (choix de l'utilisateur, 2026-12-21) : un Gallame au talent de la 9G dans une
        // Ball de Hisui, un Dialga Originel, un Axoloto de Paldea grisé ; puis le retour.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        var gallade = Gen9ToGen8TransferTests.Pokemon(475);
        (gallade.Ability, gallade.AbilityNumber, gallade.Ball, gallade.HeldItem) = (292, 2, (byte)Ball.LAUltra, 328); // Incisif, CT001
        scarlet.SetBoxSlotAtIndex(gallade, 0, 0);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(483, 0x22345679, 1), 0, 1);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(194, 0x32345679, 1), 0, 2);
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("epee.sav", SwitchSaves.Sword("Nabil", 778)) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "epee.sav", " · epee.sav (9G → 8G)", 0, 1);

        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal")); // Pokémon HOME le fait
        Assert.Contains("Attaques oubliées : Téra Explosion", dialog);
        Assert.Contains("Objet rendu à ton sac : CT01", dialog);
        Assert.Contains("Aura le talent Impassible en 8G.", dialog);
        Assert.Contains("Sera dans une Poké Ball : Épée n'a pas la sienne.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 9G : type Téracristal Spectre, talent Incisif, Ball, lieu de capture.", dialog);
        Assert.Contains("Prendra sa forme normale : Épée n'a pas l'autre.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "epee.sav", "ecarlate.sav", null, SlotOf("epee.sav", 475));
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Incisif.", dialog);
    }

    [Fact]
    public async Task FromScarlet_IntoUltraSun_AnnouncesWhatChanges_ThenIntoSword_AnnouncesTheRest()
    {
        // Écarlate (9G) → Ultra-Soleil (7G), qu'aucun vrai jeu ne fait ; puis Épée (8G), où il n'a jamais été.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(475), 0, 0);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(194, 0x32345679, 1), 0, 1); // Axoloto de Paldea
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(483, 0x22345679, 1), 0, 2); // Dialga Originel
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("ultra-soleil.sav", SwitchSaves.UltraSun()), ("epee.sav", SwitchSaves.Sword("Nabil", 778)) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "ultra-soleil.sav", " · ultra-soleil.sav (9G → 7G)", 0, 2);

        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[1].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Pokémon HOME mène de la 7e génération à la 9e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Attaques oubliées : Téra Explosion", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 7G ne connaît pas.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 9G : lieu et date de capture, type Téracristal Spectre, nature Modeste et sa menthe, rubans et marques de la 9G.", dialog);
        Assert.Contains("Prendra sa forme normale : Ultra-Soleil n'a pas l'autre.", dialog);
        Assert.DoesNotContain(", forme", dialog); // son cristal, rendu au sac, la lui redonnera
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "ultra-soleil.sav", "epee.sav", null, SlotOf("ultra-soleil.sav", 475));
        Assert.Contains("Aura en 8G la nature Modeste, talent ", dialog);
        Assert.Contains("le site garde le reste jusqu'à son retour en 9G.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task FromScarlet_IntoY_AnnouncesBothSteps_ThenIntoUltraSun_AnnouncesTheRest()
    {
        // Écarlate (9G) → Y (6G), par les règles de la 7G puis de la 6G ; puis Ultra-Soleil, où il n'a jamais été, et Écarlate.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(94), 0, 0); // Ectoplasma
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(26, 0x32345679, 1), 0, 1); // Raichu d'Alola
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("y.sav", SwitchSaves.Y()), ("ultra-soleil.sav", SwitchSaves.UltraSun()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "y.sav", " · y.sav (9G → 6G)", 0);
        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[1].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Pokémon Bank et Pokémon HOME mènent de la 6e génération à la 9e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 6G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 6G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 6G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 9G : lieu et date de capture, type Téracristal Spectre, nature Modeste et sa menthe, talent Corps Maudit, vrais IV et entraînement ultime, rubans et marques que la 6G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "ultra-soleil.sav", null, SlotOf("y.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 9G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "ultra-soleil.sav", "ecarlate.sav", null, SlotOf("ultra-soleil.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Fact]
    public async Task FromScarlet_IntoBlack_AnnouncesEveryStep_ThenIntoY_AnnouncesTheRest()
    {
        // Écarlate (9G) → Noire (5G), par les règles de la 7G, de la 6G puis de la 5G ; puis Y (6G), où il n'a jamais été, et Écarlate.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(94), 0, 0); // Ectoplasma
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(647, 0x22345679, 1), 0, 1); // Keldeo Décidé, ajouté par Noire 2
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(656, 0x32345679), 0, 2); // Grenousse
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("noir.sav", SwitchSaves.Black()), ("y.sav", SwitchSaves.Y()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "noir.sav", " · noir.sav (9G → 5G)", 0, 1);
        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 5G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 5G.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 5G : un surnom y a 10 lettres au plus.", dialog);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 5G : un nom y a 7 lettres au plus.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 5G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("rendus s'il revient en 9G : lieu et date de capture, type Téracristal Spectre, nature Modeste et sa menthe, talent Corps Maudit, ", dialog);
        Assert.Contains("surnom entier, nom entier du dresseur, vrais IV et entraînement ultime, rubans et marques que la 5G ne connaît pas.", dialog);
        Assert.Contains("Prendra sa forme normale : Noire n'a pas l'autre.", dialog);
        Assert.Contains(", forme,", dialog); // Keldeo : le site la lui rend, aucun objet ne la donne
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "noir.sav", "y.sav", null, SlotOf("noir.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 6G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 9G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "ecarlate.sav", null, SlotOf("y.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Fact]
    public async Task FromScarlet_IntoPearl_AnnouncesEveryStep_ThenIntoBlack2_AnnouncesTheRest()
    {
        // Écarlate (9G) → Perle (4G), par toutes les étapes ; puis Noire 2 (5G), où il n'a jamais été, et Écarlate.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(94), 0, 0); // Ectoplasma
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(479, 0x22345679, 2), 0, 1); // Motisma Lavage
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(495, 0x32345679), 0, 2); // Vipélierre
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("perle.sav", SwitchSaves.Old("perle.sav")), ("noire-2.sav", SwitchSaves.Black2()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "perle.sav", " · perle.sav (9G → 4G)", 0, 1);
        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 4G ne connaît pas.", dialog);
        Assert.Contains("Sera dans une Poké Ball : Perle n'a pas la sienne.", dialog); // la Rêve Ball
        Assert.Contains("S'appellera « Abcdefghij » en 4G", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 4G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("Prendra sa forme normale : Perle n'a pas l'autre.", dialog);
        Assert.Contains("rendus s'il revient en 9G : lieu et date de capture, type Téracristal Spectre, ", dialog);
        Assert.Contains("rubans et marques que la 4G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "perle.sav", "noire-2.sav", null, SlotOf("perle.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 5G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 9G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "noire-2.sav", "ecarlate.sav", null, SlotOf("noire-2.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Fact]
    public async Task FromScarlet_IntoFireRed_AnnouncesEveryStep_ThenIntoPearl_AnnouncesTheRest()
    {
        // Écarlate (9G) → Rouge Feu (3G), par toutes les étapes ; puis Perle (4G), où il n'a jamais été, et Écarlate.
        var scarlet = SwitchSaves.Scarlet("Menzi", 781);
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(94), 0, 0); // Ectoplasma
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(386, 0x22345679, 2), 0, 1); // Deoxys Défense
        scarlet.SetBoxSlotAtIndex(Gen9ToGen8TransferTests.Pokemon(387, 0x32345679), 0, 2); // Tortipouss
        foreach (var (file, save) in new[] { ("ecarlate.sav", scarlet), ("rouge-feu.sav", SwitchSaves.Old("rouge-feu.sav")), ("perle.sav", SwitchSaves.Old("perle.sav")) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "ecarlate.sav", "rouge-feu.sav", " · rouge-feu.sav (9G → 3G)", 0, 1);
        Assert.Contains("ne peut pas aller dans l'autre sauvegarde", SaveSlots(cut)[2].GetAttribute("title"));
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Game Boy Advance.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 3G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 3G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 3G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("Prendra la forme que Rouge Feu donne à Deoxys.", dialog);
        Assert.Contains("rendus s'il revient en 9G : lieu et date de capture, type Téracristal Spectre, ", dialog);
        Assert.Contains("rubans et marques que la 3G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "rouge-feu.sav", "perle.sav", null, SlotOf("rouge-feu.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 4G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 9G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "perle.sav", "ecarlate.sav", null, SlotOf("perle.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 9G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Theory]
    [InlineData("epee.sav", "Retrouve ce qu'il avait en 8G : facteur Gigamax, niveau Dynamax.", "rendus s'il revient dans Épée")]
    [InlineData("legendes.sav", "Gardés par le site, rendus s'il revient dans Épée / Bouclier : facteur Gigamax, niveau Dynamax.", "Retrouve ce qu'il avait en 8G")]
    public async Task FromSword_ThroughScarlet_AnnouncesGigantamaxFoundAgain_OrWaitingInSword(string target, string said, string notSaid)
    {
        var sword = SwitchSaves.Sword("Nabil", 778);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(), 0, 0);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("ecarlate.sav", SwitchSaves.Scarlet("Menzi", 781)), ("legendes.sav", SwitchSaves.Arceus("Rei", 779)) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();
        await Send(cut, "epee.sav", "ecarlate.sav", null, 0);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        var dialog = await Send(cut, "ecarlate.sav", target, null, SlotOf("ecarlate.sav", 25));

        Assert.Contains(said, dialog);
        Assert.DoesNotContain(notSaid, dialog);
    }

    [Fact]
    public async Task FromLegendsArceus_IntoSword_AnnouncesTheNormalFormOfAnOriginDragon()
    {
        var legends = SwitchSaves.Arceus("Rei", 779);
        legends.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Legends(483, 0x22345679, 1), 0, 0); // Dialga
        foreach (var (file, save) in new[] { ("legendes.sav", legends), ("epee.sav", SwitchSaves.Sword("Nabil", 778)) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var dialog = await Send(Render<Bank>(), "legendes.sav", "epee.sav", null, 0);
        Assert.Contains("Prendra sa forme normale : Épée n'a pas l'autre.", dialog);
        Assert.Contains("Sera dans une Poké Ball : Épée n'a pas la sienne.", dialog); // sa Super Ball de Hisui
        Assert.Contains("Gardés par le site, rendus s'il revient dans Légendes Arceus : statut de Baron, niveaux d'effort", dialog);
    }

    [Fact]
    public async Task FromSword_IntoY_AnnouncesBothSteps_ThenIntoUltraSun_AnnouncesTheRest()
    {
        // Épée (8G) → Y (6G), par les règles de la 7G puis de la 6G ; puis Ultra-Soleil, où il n'a jamais été, et Épée.
        var sword = SwitchSaves.Sword("Nabil", 778);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(94), 0, 0);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("y.sav", SwitchSaves.Y()), ("ultra-soleil.sav", SwitchSaves.UltraSun()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "epee.sav", "y.sav", " · y.sav (8G → 6G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Pokémon Bank et Pokémon HOME mènent de la 6e génération à la 8e, mais pas dans l'autre sens.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 6G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 6G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 6G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 8G : lieu et date de capture, nature Modeste et sa menthe, talent Corps Maudit, vrais IV et entraînement ultime, facteur Gigamax, niveau Dynamax, rubans et marques que la 6G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "ultra-soleil.sav", null, SlotOf("y.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 7G la nature Timide, talent Corps Maudit ; le site garde le reste jusqu'à son retour en 8G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "ultra-soleil.sav", "epee.sav", null, SlotOf("ultra-soleil.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 8G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Fact]
    public async Task FromSword_IntoBlack2_AnnouncesEveryStep_ThenIntoY_AnnouncesTheRest()
    {
        // Épée (8G) → Noire 2 (5G), par les règles de la 7G, de la 6G puis de la 5G ; puis Y (6G), où il n'a jamais été, et Épée.
        var sword = SwitchSaves.Sword("Nabil", 778);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(94), 0, 0);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("noire-2.sav", SwitchSaves.Black2()), ("y.sav", SwitchSaves.Y()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "epee.sav", "noire-2.sav", " · noire-2.sav (8G → 5G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 5G ne connaît pas.", dialog);
        Assert.DoesNotContain("Garde ses taches", dialog); // réservé à Spinda
        Assert.Contains("Aura le talent Lévitation en 5G.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 5G : un surnom y a 10 lettres au plus.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 5G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("rendus s'il revient en 8G : lieu et date de capture, ", dialog);
        Assert.Contains("nature Modeste et sa menthe, talent Corps Maudit, surnom entier, nom entier du dresseur, vrais IV et entraînement ultime, facteur Gigamax, niveau Dynamax, rubans et marques que la 5G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "noire-2.sav", "y.sav", null, SlotOf("noire-2.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 6G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 8G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "y.sav", "epee.sav", null, SlotOf("y.sav", 94));
        Assert.Contains("Redevient le Pokémon qu'il était en 8G : nature Modeste, talent Corps Maudit.", dialog);
    }

    [Fact]
    public async Task FromSwordAndDiamond_IntoPearl_AnnounceEveryStep_ThenIntoBlack2_AnnouncesTheRest()
    {
        // 8G → Perle (4G) : Ectoplasma d'Épée, et deux Spinda de Diamant Étincelant (avec et sans menthe), qui changent de nature pour
        // garder leurs taches ; puis Noire 2 (5G), où Ectoplasma n'a jamais été.
        var sword = SwitchSaves.Sword("Nabil", 778);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(94), 0, 0);
        var diamond = SwitchSaves.BrilliantDiamond("Lucas", 780);
        var plain = Gen8ToGen7TransferTests.Diamond(327, 0x22345679);
        plain.StatAlignment = plain.Nature;
        diamond.SetBoxSlotAtIndex(plain, 0, 0);
        diamond.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Diamond(327, 0x32345679), 0, 1);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("diamant.sav", diamond), ("perle.sav", SwitchSaves.Old("perle.sav")), ("noire-2.sav", SwitchSaves.Black2()) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "epee.sav", "perle.sav", " · perle.sav (8G → 4G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 4G ne connaît pas.", dialog);
        Assert.Contains("Sera dans une Poké Ball : Perle n'a pas la sienne.", dialog); // la Rêve Ball
        Assert.Contains("S'appellera « Abcdefghij » en 4G", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 4G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("rubans et marques que la 4G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "perle.sav", "noire-2.sav", null, SlotOf("perle.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 5G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 8G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "diamant.sav", "perle.sav", " · perle.sav (8G → 4G)", 0, 1);
        Assert.Equal(2, dialog.Split("Garde ses taches, mais aura la nature ").Length - 1);
        Assert.DoesNotContain("de sa menthe, que", dialog); // la nature vient des taches, pas de la menthe
        Assert.Contains("nature Modeste, ", dialog); // gardée par le site, sans menthe
        Assert.Contains("nature Modeste et sa menthe, ", dialog);
    }

    [Fact]
    public async Task FromSwordAndDiamond_IntoFireRed_AnnounceEveryStep_ThenIntoPearl_AnnouncesTheRest()
    {
        // 8G → Rouge Feu (3G) : Ectoplasma d'Épée, Deoxys Défense et un Zarbi de Diamant Étincelant ; puis Perle (4G), où Ectoplasma n'a
        // jamais été.
        var sword = SwitchSaves.Sword("Nabil", 778);
        sword.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Pokemon(94), 0, 0);
        var diamond = SwitchSaves.BrilliantDiamond("Lucas", 780);
        diamond.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Diamond(386, 0x22345679, form: 2), 0, 0);
        diamond.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Diamond(201, 0x32345679, form: 5), 0, 1);
        foreach (var (file, save) in new[] { ("epee.sav", sword), ("diamant.sav", diamond), ("rouge-feu.sav", SwitchSaves.Old("rouge-feu.sav")), ("perle.sav", SwitchSaves.Old("perle.sav")) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "diamant.sav", "rouge-feu.sav", " · rouge-feu.sav (8G → 3G)", 0, 1);
        Assert.Contains("Prendra la forme que Rouge Feu donne à Deoxys.", dialog);
        Assert.DoesNotContain("Prendra sa forme normale", dialog); // Zarbi garde sa lettre
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "epee.sav", "rouge-feu.sav", " · rouge-feu.sav (8G → 3G)", 0);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo Switch ne renvoient pas de Pokémon vers la Game Boy Advance.", dialog);
        Assert.Contains("Aura pour de bon la nature Timide de sa menthe, que la 3G ne connaît pas.", dialog);
        Assert.Contains("Aura le talent Lévitation en 3G.", dialog);
        Assert.Contains("Aura de vrais IV à 31 en 3G pour ses stats d'entraînement ultime (Attaque).", dialog);
        Assert.Contains("facteur Gigamax, niveau Dynamax, rubans et marques que la 3G ne connaît pas.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "rouge-feu.sav", "perle.sav", null, SlotOf("rouge-feu.sav", 94)); // où il n'a jamais été
        Assert.Contains("Aura en 4G la nature Timide, talent Lévitation ; le site garde le reste jusqu'à son retour en 8G.", dialog);
    }

    [Fact]
    public async Task FromLegendsArceus_IntoLetsGo_AnnouncesBallAndEvs_AndLetsGoPokemonFindsItsCandies()
    {
        var legends = SwitchSaves.Arceus("Rei", 779);
        legends.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Legends(ball: Ball.LAJet), 0, 0);
        legends.SetBoxSlotAtIndex(Gen8ToGen7TransferTests.Legends(483, 0x22345679, 1), 0, 1); // Dialga Originel
        var letsGo = SwitchSaves.LetsGo("Lili", 777);
        letsGo.SetBoxSlotAtIndex(Gen7ToGen6TransferTests.LetsGoPokemon(133), 0, 0);
        foreach (var (file, save) in new[] { ("legendes.sav", legends), ("lets-go.sav", letsGo), ("ultra-soleil.sav", SwitchSaves.UltraSun()), ("epee.sav", SwitchSaves.Sword("Nabil", 778)) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "legendes.sav", "lets-go.sav", " · lets-go.sav (8G → 7G)", 0);
        Assert.Contains("ne reçoit que des Pokémon de Pokémon GO.", dialog);
        Assert.Contains("Sera dans une Poké Ball : Let's Go, Pikachu n'a pas la sienne.", dialog);
        Assert.Contains("Arrivera avec 0 EV : Let's Go, Pikachu n'en a pas.", dialog);
        Assert.Contains("nature Modeste et sa menthe, Ball, EV, statut de Baron, niveaux d'effort.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "legendes.sav", "ultra-soleil.sav", null, 1);
        Assert.Contains("Prendra sa forme normale : Ultra-Soleil n'a pas l'autre.", dialog);
        Assert.DoesNotContain("Sera dans une", dialog); // la Super Ball de Hisui devient une Super Ball
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        // L'Évoli de Let's Go monte dans Épée, puis revient : ses bonbons l'attendaient.
        dialog = await Send(cut, "lets-go.sav", "epee.sav", null, SlotOf("lets-go.sav", 133));
        Assert.DoesNotContain("Sans retour", dialog); // la 8G redescend dans Let's Go depuis le 2026-12-21
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        dialog = await Send(cut, "epee.sav", "lets-go.sav", null, SlotOf("epee.sav", 133));
        Assert.Contains("Redevient le Pokémon qu'il était dans Let's Go : nature Modeste, talent ", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));
    }

    [Fact]
    public async Task FromY_IntoPearl_AnnouncesBothSteps_ThenIntoBlack2_AnnouncesTheRest()
    {
        // Y (6G) → Perle (4G), par les règles de la 5G puis de la 4G ; puis Noire 2 (5G), où il n'a jamais été, et Y.
        var y = SwitchSaves.Y();
        var rotom = Gen6ToGen5TransferTests.Pokemon(479, 0x22345679, 0);
        rotom.Form = 2;
        y.SetBoxSlotAtIndex(Gen6ToGen5TransferTests.Pokemon(), 0, 0);
        y.SetBoxSlotAtIndex(Gen6ToGen5TransferTests.Pokemon(327, 0x32345679, 0), 0, 1);
        y.SetBoxSlotAtIndex(rotom, 0, 2);
        foreach (var (file, save) in new[] { ("y.sav", y), ("noire-2.sav", SwitchSaves.Black2()), ("perle.sav", SwitchSaves.Old("perle.sav")) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "y.sav", "perle.sav", " · perle.sav (6G → 4G)", 0, 1, 2);

        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS ne renvoient pas de Pokémon vers la Nintendo DS.", dialog);
        Assert.Contains("S'appellera « Abcdefghij » en 4G : un surnom y a 10 lettres au plus.", dialog);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 4G : un nom y a 7 lettres au plus.", dialog);
        Assert.Contains("Aura le talent Regard Vif en 4G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 4G.", dialog);
        Assert.Contains("Garde ses taches, mais aura la nature ", dialog);
        Assert.Contains("Une de ses taches se décalera un peu en 4G, pour garder son sexe.", dialog);
        Assert.Contains("Prendra sa forme normale : Perle n'a pas l'autre.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 6G : lieu et date de capture, PID, surnom entier, nom entier du dresseur, talent Cœur de Coq, Ball, rubans et souvenirs de la 6G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "perle.sav", "noire-2.sav", null, SlotOf("perle.sav", 16));
        Assert.Contains("Aura en 5G la nature Modeste, talent Cœur de Coq ; le site garde le reste jusqu'à son retour en 6G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary");
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        dialog = await Send(cut, "noire-2.sav", "y.sav", null, SlotOf("noire-2.sav", 16));
        Assert.Contains("Redevient le Pokémon qu'il était en 6G : nature Modeste, talent Cœur de Coq.", dialog);
    }

    [Fact]
    public async Task FromY_IntoFireRed_AnnouncesTheThreeSteps_ThenIntoPearl_NamesItsHome()
    {
        // Y (6G) → Rouge Feu (3G), par les règles de la 5G, de la 4G puis de la 3G ; puis Perle (4G), où il n'a jamais été.
        var y = SwitchSaves.Y();
        var pidgey = Gen6ToGen5TransferTests.Pokemon();
        pidgey.HeldItem = 270; // Orbe Vie, absent de la 3G
        y.SetBoxSlotAtIndex(pidgey, 0, 0);
        y.SetBoxSlotAtIndex(Gen6ToGen5TransferTests.Pokemon(386, 0x22345679, 0), 0, 1);
        foreach (var (file, save) in new[] { ("y.sav", y), ("rouge-feu.sav", SwitchSaves.Old("rouge-feu.sav")), ("perle.sav", SwitchSaves.Old("perle.sav")) })
            Assert.True((await StoredSaves.AddAsync("sacha", file, SwitchSaves.File(save))).Ok);
        var cut = Render<Bank>();

        var dialog = await Send(cut, "y.sav", "rouge-feu.sav", " · rouge-feu.sav (6G → 3G)", 0, 1);

        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo 3DS ne renvoient pas de Pokémon vers la Game Boy Advance.", dialog);
        Assert.Contains("Objet rendu à ton sac : Orbe Vie", dialog);
        Assert.Contains("Son dresseur s'appellera « Ghalhyu » en 3G : un nom y a 7 lettres au plus.", dialog);
        Assert.Contains("Aura le talent Regard Vif en 3G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 3G.", dialog);
        Assert.Contains("Prendra la forme que Rouge Feu donne à Deoxys.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 6G : lieu et date de capture, PID, surnom entier, nom entier du dresseur, talent Cœur de Coq, Ball, rubans et souvenirs de la 6G.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");

        dialog = await Send(cut, "rouge-feu.sav", "perle.sav", null, SlotOf("rouge-feu.sav", 16));
        Assert.Contains("Aura en 4G la nature Modeste, talent Regard Vif ; le site garde le reste jusqu'à son retour en 6G.", dialog);
    }

    /// <summary>La case du Pokémon de cette espèce, du dresseur 4321, dans cette sauvegarde stockée.</summary>
    private int SlotOf(string file, ushort species)
    {
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", file)), out var save));
        return Enumerable.Range(0, save!.SlotCount).Single(i => save.GetBoxSlotAtIndex(i) is { TID16: 4321 } p && p.Species == species);
    }

    /// <summary>Transfère ces cases (une boîte à la fois) d'une sauvegarde à l'autre, jusqu'à la confirmation, dont il rend le texte.</summary>
    /// <summary>
    /// Ces deux sauvegardes, de gauche à droite. Le sens ne suit pas les colonnes : venu de <paramref name="to"/>, le Pokémon en
    /// part encore, et le premier clic à gauche change le sens (choix de l'utilisateur, 2026-12-20).
    /// </summary>
    private async Task OpenPair(IRenderedComponent<Bank> cut, string from, string to)
    {
        var session = Services.GetRequiredService<SaveSession>();
        int fromId = Db.StoredSaveId("sacha", from), toId = Db.StoredSaveId("sacha", to);
        await Choose(cut, from);
        cut.WaitForAssertion(() => Assert.Equal(fromId, session.Places.Left.SaveId));
        await ChooseTarget(cut, toId);
        cut.WaitForAssertion(() => Assert.Equal((toId, true), (session.Places.Right.SaveId, session.Target is not null)));
    }

    private async Task<string> Send(IRenderedComponent<Bank> cut, string from, string to, string? option, params int[] indexes)
    {
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", from)), out var save));
        var places = Services.GetRequiredService<SaveSession>();
        int fromId = Db.StoredSaveId("sacha", from), toId = Db.StoredSaveId("sacha", to);
        await Choose(cut, from);
        cut.WaitForAssertion(() => Assert.Equal(fromId, places.Places.Left.SaveId));
        if (option is not null)
            Assert.Contains(await TargetOptions(cut), o => o.EndsWith(option, StringComparison.Ordinal));
        await ChooseTarget(cut, toId);
        cut.WaitForAssertion(() => Assert.Equal((toId, true), (places.Places.Right.SaveId, places.Target is not null)));
        // Venu de « to » juste avant, il en part encore : le premier clic à gauche change le sens (« Les Pokémon vont maintenant… »).
        await cut.FindAll(".box-nav select")[0].ChangeAsync(new() { Value = (indexes[0] / save!.BoxSlotCount).ToString() });
        foreach (var index in indexes)
            await SaveSlots(cut)[index % save.BoxSlotCount].ClickAsync(new() { CtrlKey = true });
        await cut.Click($"⇄ Transférer ({indexes.Length})");
        cut.WaitForText("en attente");
        await cut.Click("Valider");
        return Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
    }

    [Fact]
    public async Task FromBlack2_IntoFireRed_AnnouncesBothSteps_ThenIntoPearl_AnnouncesTheRest()
    {
        // Noire 2 (5G) → Rouge Feu (3G), par les règles de la 4G puis de la 3G ; puis Perle (4G), où il n'a jamais été.
        var black2 = SwitchSaves.Black2();
        var pidgey = Gen5Pokemon(16, 0x12345679, abilitySlot: 2);
        pidgey.RibbonChampionSinnoh = true;
        pidgey.Ball = (byte)Ball.Dream;
        black2.SetBoxSlotAtIndex(pidgey, 0, 0);
        black2.SetBoxSlotAtIndex(Gen5Pokemon(327, 0x22345679), 0, 1);
        black2.SetBoxSlotAtIndex(Gen5Pokemon(386, 0x32345679), 0, 2);
        Assert.True((await StoredSaves.AddAsync("sacha", "noire-2.sav", SwitchSaves.File(black2))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "rouge-feu.sav", SwitchSaves.File(SwitchSaves.Old("rouge-feu.sav")))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", SwitchSaves.File(SwitchSaves.Old("perle.sav")))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "noire-2.sav");
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.Contains(await TargetOptions(cut), o => o.EndsWith(" · rouge-feu.sav (5G → 3G)", StringComparison.Ordinal));
        var targetId = Db.StoredSaveId("sacha", "rouge-feu.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Rouge Feu");
        foreach (var slot in new[] { 0, 1, 2 })
            await SaveSlots(cut)[slot].ClickAsync(new() { CtrlKey = true });
        await cut.Click("⇄ Transférer (3)");
        cut.WaitForText("en attente");
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : les jeux Nintendo DS ne renvoient pas de Pokémon vers la Game Boy Advance.", dialog);
        Assert.Contains("Aura le talent Regard Vif en 3G.", dialog);
        Assert.Contains("Sera dans une Poké Ball en 3G.", dialog);
        Assert.Contains("Gardés par le site, rendus s'il revient en 5G : lieu et date de capture, rubans de la 4G, PID, talent Cœur de Coq, Ball.", dialog);
        Assert.Matches("Garde ses taches, mais aura la nature .+ en 3G", dialog);
        Assert.Contains("Prendra la forme que Rouge Feu donne à Deoxys.", dialog);
        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var fireRed));
        var index = Enumerable.Range(0, fireRed!.SlotCount).First(i => fireRed.GetBoxSlotAtIndex(i) is { Species: 16, ID32: var id } && id == pidgey.ID32);

        await OpenPair(cut, "rouge-feu.sav", "perle.sav");
        await cut.FindAll(".box-nav select")[0].ChangeAsync(new() { Value = (index / fireRed.BoxSlotCount).ToString() });
        await SaveSlots(cut)[index % fireRed.BoxSlotCount].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        await cut.Click("Valider");
        dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Aura en 4G la nature Modeste, talent Regard Vif ; le site garde le reste jusqu'à son retour en 5G.", dialog);
    }

    /// <summary>Un Pokémon de Noire 2, niveau 30, de nature Modeste, que son PID ne donne pas.</summary>
    private static PK5 Gen5Pokemon(ushort species, uint pid, int abilitySlot = 0)
    {
        var pk = new PK5
        {
            Species = species, Language = (int)LanguageID.French, PID = pid, TID16 = 4321, SID16 = 1234, OriginalTrainerName = "SACHA",
            Version = GameVersion.B2, Ball = (byte)Ball.Poke, MetLocation = 130, Nature = Nature.Modest, Move1 = 33,
        };
        pk.CurrentLevel = 30;
        pk.Gender = EntityGender.GetFromPIDAndRatio(pid, pk.PersonalInfo.Gender);
        pk.Nickname = SpeciesName.GetSpeciesNameGeneration(species, pk.Language, 5);
        pk.RefreshAbility(abilitySlot);
        pk.HealPP();
        pk.RefreshChecksum();
        return pk;
    }

    [Fact]
    public async Task FromLeafGreen_IntoBlack_ItemKept_RewritesBothSaves()
    {
        // Vert Feuille (3G) → Noire (5G), comme par le Parc des Amis puis Poké Transfer : Perle (3G → 4G) et Noire
        // (3G → 5G) proposées ; le Rondoudou tenant une Baie Oran arrive en 5G avec elle.
        var leafGreen = SwitchSaves.Old("vert-feuille.sav");
        var index = Enumerable.Range(0, leafGreen.SlotCount)
            .First(i => leafGreen.GetBoxSlotAtIndex(i) is { Species: not 0, IsEgg: false, HeldItem: not 0 });
        var (moving, first) = (leafGreen.GetBoxSlotAtIndex(index), leafGreen.GetBoxSlotAtIndex(0));
        leafGreen.SetBoxSlotAtIndex(moving, 0);
        leafGreen.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "vert-feuille.sav", leafGreen.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "perle.sav", SwitchSaves.Old("perle.sav").Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", SwitchSaves.Black().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "vert-feuille.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(3, options.Count);
        Assert.Matches(@"^Perle — .+ · perle\.sav \(3G → 4G\)$", options[1]);
        Assert.Matches(@"^Noire — .+ · noir\.sav \(3G → 5G\)$", options[2]);
        var targetId = Db.StoredSaveId("sacha", "noir.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Noire");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("3G → 5G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Noire ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // 5G → 3G existe (2026-12-19)
        Assert.Contains("Arrive tel quel.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var black));
        var arrived = Assert.Single(black!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PK5>(arrived);
        Assert.Equal(SaveBag.HeldItem(moving), arrived.HeldItem);
        Assert.Equal(Locations.Transfer4, arrived.MetLocation);
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public async Task FromLeafGreen_IntoOmegaRuby_HiddenMovesKept_RewritesBothSaves()
    {
        // Vert Feuille (3G) → Rubis Oméga (6G), comme par le Parc des Amis, Poké Transfer puis Poké Transporter : CS gardées
        // (choix de l'utilisateur ; la conversion de PKHeX les retire). Le Sablaireau de l'équipe, qui connaît Coupe, est
        // posé en case 1 de la boîte 1.
        const ushort cut1 = 15, sandslash = 28;
        var leafGreen = SwitchSaves.Old("vert-feuille.sav");
        var moving = leafGreen.PartyData.First(p => p.Species == sandslash && p.HasMove(cut1));
        leafGreen.SetBoxSlotAtIndex(moving, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "vert-feuille.sav", leafGreen.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "ro.sav", SwitchSaves.OmegaRuby().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "vert-feuille.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(2, options.Count);
        Assert.Matches(@"^Rubis Oméga — .+ · ro\.sav \(3G → 6G\)$", options[1]);
        var targetId = Db.StoredSaveId("sacha", "ro.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Rubis Oméga");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("3G → 6G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Rubis Oméga ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog); // la 6G redescend en 3G depuis le 2026-12-20
        Assert.Contains("Arrive tel quel.", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var omegaRuby));
        var arrived = Assert.Single(omegaRuby!.BoxData, p => p.PID == moving.PID && p.Species == moving.Species);
        Assert.IsType<PK6>(arrived);
        Assert.Equal(moving.Moves.ToArray(), arrived.Moves.ToArray());
        Assert.Empty(SwitchSaves.Illegalities(arrived));
    }

    [Fact]
    public async Task FromLeafGreen_IntoLetsGo_WarnsOfIllegalArrival_BerryBackToBag()
    {
        // Vert Feuille (3G) → 7G : Ultra-Soleil (comme par Pokémon Bank) et Let's Go (choix de l'utilisateur, aucun vrai
        // jeu ne le fait). Le vrai Rondoudou de Vert Feuille, qui tient une Baie Oran, passe en case 1 de la boîte 1.
        const ushort jigglypuff = 39;
        var leafGreen = SwitchSaves.Old("vert-feuille.sav");
        var index = Enumerable.Range(0, leafGreen.SlotCount)
            .First(i => leafGreen.GetBoxSlotAtIndex(i) is { Species: jigglypuff, HeldItem: not 0 });
        var (moving, first) = (leafGreen.GetBoxSlotAtIndex(index), leafGreen.GetBoxSlotAtIndex(0));
        leafGreen.SetBoxSlotAtIndex(moving, 0);
        leafGreen.SetBoxSlotAtIndex(first, index);
        Assert.True((await StoredSaves.AddAsync("sacha", "vert-feuille.sav", leafGreen.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", SwitchSaves.File(SwitchSaves.UltraSun()))).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "vert-feuille.sav");
        cut.WaitForText("Sauvegarde ouverte : ");

        var options = await TargetOptions(cut);
        Assert.Equal(3, options.Count);
        Assert.Contains(options, o => o.EndsWith("· us.sav (3G → 7G)"));
        Assert.Contains("Let's Go, Pikachu — Ghal · lgpe.sav (3G → 7G)", options);
        await ChooseTarget(cut, Db.StoredSaveId("sacha", "lgpe.sav"));
        cut.WaitForText("Autre sauvegarde : Let's Go, Pikachu — Ghal.");
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog); // Let's Go → 3G existe (2026-12-20)
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu ne reçoit que des Pokémon de Pokémon GO.", dialog);
        Assert.Contains("Objet rendu à ton sac : Baie Oran", dialog);

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(Db.StoredSaveId("sacha", "lgpe.sav")), out var letsGo));
        var arrived = Assert.Single(letsGo!.BoxData, p => p.PID == moving.PID && p.Species == jigglypuff);
        Assert.IsType<PB7>(arrived);
        Assert.Equal(0, arrived.HeldItem);
    }

    [Fact]
    public async Task FromBlack2_IntoLetsGo_WarnsOfIllegalArrival_ItemBackToBag()
    {
        // Noire 2 (5G) → Let's Go : choix de l'utilisateur, aucun vrai jeu ne le fait. Un vrai Pokémon de Let's Go tenant
        // un objet passe en case 1 de la boîte 1 (échangé avec celui qui y était).
        var black2 = SwitchSaves.Black2();
        var index = Enumerable.Range(0, black2.SlotCount)
            .First(i => black2.GetBoxSlotAtIndex(i) is { Species: not 0, HeldItem: not 0 } p && PersonalTable.GG.IsPresentInGame(p.Species, p.Form));
        var (moving, first) = (black2.GetBoxSlotAtIndex(index), black2.GetBoxSlotAtIndex(0));
        black2.SetBoxSlotAtIndex(moving, 0);
        black2.SetBoxSlotAtIndex(first, index);
        var info = new PokemonInfo();
        Assert.True((await StoredSaves.AddAsync("sacha", "n2.sav", black2.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "n2.sav");
        cut.WaitForText("Sauvegarde ouverte : Noire 2");

        var options = await TargetOptions(cut);
        Assert.Equal(["Stockage interne", "Let's Go, Pikachu — Ghal · lgpe.sav (5G → 7G)"], options);
        await ChooseTarget(cut, Db.StoredSaveId("sacha", "lgpe.sav"));
        cut.WaitForText("Autre sauvegarde : Let's Go, Pikachu — Ghal.");
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.DoesNotContain("Sans retour", dialog); // Let's Go redescend en 5G depuis le 2026-12-20
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu ne reçoit que des Pokémon de Pokémon GO.", dialog);
        Assert.Contains($"Objet rendu à ton sac : {info.ItemName(moving.HeldItem)}", dialog);
    }

    [Fact]
    public async Task FromBlack_IntoBlack2_SameGeneration_EveryMoveKept_NoReturnWarning()
    {
        // Même génération, même format : Hydrocanon, que Ratentif n'apprend pas, existe dans Noire 2 : gardée ; retour possible.
        const ushort patrat = 504, tackle = 33, hydroPump = 56;
        var black = SwitchSaves.Black();
        var pk = SwitchSaves.Legal(black, patrat);
        pk.SetMoves([tackle, hydroPump]);
        pk.HealPP();
        pk.RefreshChecksum();
        black.SetBoxSlotAtIndex(pk, 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir.sav", black.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "n2.sav", SwitchSaves.Black2().Write().ToArray())).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "noir.sav");
        cut.WaitForText("Sauvegarde ouverte : Noire");
        var targetId = Db.StoredSaveId("sacha", "n2.sav");
        await ChooseTarget(cut, targetId);
        cut.WaitForText("Autre sauvegarde : Noire 2");

        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");
        Assert.Contains("5G → 5G", cut.Find(".pending-item").InnerHtml);
        await cut.Click("Valider");

        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Transférer 1 Pokémon vers Noire 2 ?", dialog);
        Assert.DoesNotContain("Sans retour", dialog);
        Assert.DoesNotContain("Attaques oubliées", dialog);
        Assert.Contains("Arrive tel quel.", dialog);
        Assert.Empty(cut.FindAll(".transfer-illegal"));

        await cut.ClickOn(".transfer-confirm .btn-primary"); // « Transférer »
        cut.WaitForText("Sauvegardes mises à jour sur le serveur.");
        Assert.True(SaveUtil.TryGetSaveFile(Db.StoredData(targetId), out var black2));
        var arrived = Assert.Single(black2!.BoxData, p => p.Species == patrat && p.PID == pk.PID);
        Assert.Equal((tackle, hydroPump), (arrived.Move1, arrived.Move2));
    }

    [Fact]
    public async Task FromUltraSun_IntoLetsGo_SameGeneration_NoReturnToUltraSun_WarnsOfIllegalArrival()
    {
        var us = SwitchSaves.UltraSun();
        us.SetBoxSlotAtIndex(SwitchSaves.Legal(us, 25), 0, 0);
        Assert.True((await StoredSaves.AddAsync("sacha", "us.sav", us.Write().ToArray())).Ok);
        Assert.True((await StoredSaves.AddAsync("sacha", "lgpe.sav", SwitchSaves.File(SwitchSaves.LetsGo()))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "us.sav");
        cut.WaitForText("Sauvegarde ouverte : Ultra-Soleil");

        var options = await TargetOptions(cut);
        Assert.Equal(["Stockage interne", "Let's Go, Pikachu — Ghal · lgpe.sav (7G → 7G)"], options);
        await ChooseTarget(cut, Db.StoredSaveId("sacha", "lgpe.sav"));
        cut.WaitForText("Autre sauvegarde : Let's Go, Pikachu — Ghal.");
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("⇄ Transférer (1)");
        cut.WaitForText("Transfert ajouté aux modifications en attente");

        await cut.Click("Valider");
        var dialog = Spaces().Replace(cut.Find(".transfer-confirm").TextContent, " ");
        Assert.Contains("Pas de retour direct : pour revenir dans Ultra-Soleil, il devra passer par un jeu de 6G.", dialog);
        Assert.Contains("Transfert impossible dans le vrai jeu : Let's Go, Pikachu ne reçoit que des Pokémon de Pokémon GO.", dialog);
    }
}
