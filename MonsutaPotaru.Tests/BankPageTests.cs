using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page « Transfert » : choix d'une sauvegarde stockée (liste où l'on écrit), dépôts et retraits (clics, sélections,
/// glisser-déposer), validation écrite sur le serveur.
/// </summary>
public sealed class BankPageTests : PageTestContext
{
    /// <summary>Stocke la sauvegarde de test (Noir 2 : Pikachu et Évoli), puis l'ouvre dans la page en la choisissant.</summary>
    private async Task<IRenderedComponent<Bank>> RenderWithSave(byte[]? save = null)
    {
        var stored = await StoredSaves.AddAsync("sacha", "noir2.sav", save ?? SaveSessionTests.CreateBw2Save());
        Assert.True(stored.Ok, stored.Message);
        var cut = Render<Bank>();
        await Choose(cut, "noir2");
        cut.WaitForText("Sauvegarde ouverte");
        return cut;
    }

    /// <summary>Écrit <paramref name="text"/> dans la liste des sauvegardes, puis choisit la première qui correspond.</summary>
    private static async Task Choose(IRenderedComponent<Bank> cut, string text)
    {
        await cut.Find("#transfert-gauche").FocusInAsync(new());
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = text });
        await cut.Find(".save-combobox-list [role=option]").MouseDownAsync(new());
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> Options(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".save-combobox-list [role=option]");

    /// <summary>Fichier choisi dans le champ d'envoi d'une page (« Mes sauvegardes »).</summary>
    internal static Task Upload<T>(IRenderedComponent<T> cut, IBrowserFile file) where T : class, Microsoft.AspNetCore.Components.IComponent
    {
        var input = cut.FindComponent<InputFile>();
        return cut.InvokeAsync(() => input.Instance.OnChange.InvokeAsync(new InputFileChangeEventArgs([file])));
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> SaveSlots(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".row > section:first-child .box-grid .slot");

    private static IReadOnlyList<AngleSharp.Dom.IElement> BankSlots(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".bank-zone .box-grid .slot");

    /// <summary>Pokémon déposés ou retirés en attente (colonne de droite), dans l'ordre : déposés, puis retirés.</summary>
    private static IReadOnlyList<AngleSharp.Dom.IElement> PendingSlots(IRenderedComponent<Bank> cut) =>
        cut.FindAll(".pending-item .slot");

    /// <summary>Texte des boutons de la fiche ouverte par un double clic.</summary>
    /// <summary>Boutons d'action de la fiche (pas ses onglets).</summary>
    private static List<string> CardButtons(IRenderedComponent<Bank> cut) =>
        cut.Find(".collection-dialog").QuerySelectorAll("button:not([role=tab])").Select(b => b.TextContent.Trim()).ToList();

    private const string NothingPending = "Les Pokémon que tu déposes, retires, déplaces ou transfères apparaissent ici";

    [Fact]
    public async Task WithoutStoredSave_PointsToMySaves_AndNoFileCanBeChosen()
    {
        var cut = Render<Bank>();
        cut.WaitForText("Tu n'as aucune sauvegarde stockée");
        Assert.Equal("Mes sauvegardes", cut.Find("a[href='sauvegardes']").TextContent);
        Assert.Empty(cut.FindAll("input[type=file]"));
        Assert.Empty(cut.FindAll("#transfert-gauche"));
    }

    [Fact]
    public async Task SaveList_FiltersAsYouType_AndChoosesWithTheKeyboard()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        var ludo = await StoreBw2("sacha", "Ludo");
        var pierre = await StoreBw2("sacha", "Pierre");
        Assert.True((await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World())).Ok);
        var cut = Render<Bank>();
        cut.WaitForText("Choisis une de tes sauvegardes stockées");
        Assert.Empty(cut.FindAll("input[type=file]"));
        var field = cut.Find("#transfert-gauche");

        // Toutes à l'ouverture, puis seulement celles qui contiennent chaque mot (sans majuscules ni accents)
        await field.FocusInAsync(new());
        Assert.Equal(3, Options(cut).Count);
        Assert.Equal("true", cut.Find("#transfert-gauche").GetAttribute("aria-expanded"));
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = "PIÉRRE" });
        Assert.Contains("Pierre", Assert.Single(Options(cut)).TextContent);
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = "all mons" });
        Assert.Contains("Kantalia.zip", Assert.Single(Options(cut)).TextContent);
        await cut.Find("#transfert-gauche").InputAsync(new() { Value = "zzz" });
        Assert.Contains("Rien ne correspond à « zzz ».", cut.Find(".save-combobox-list").TextContent);
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        Assert.Empty(cut.FindAll(".save-combobox-list"));

        // Au clavier : la flèche ouvre la liste, puis descend jusqu'à la deuxième, Entrée la choisit
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
        Assert.Contains("active", Options(cut)[0].ClassName);
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowDown" });
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp" });
        Assert.Contains("active", Options(cut)[1].ClassName);
        await cut.Find("#transfert-gauche").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });
        cut.WaitForText("Sauvegarde ouverte : ");
        Assert.Matches(@"Sauvegarde ouverte : .+ — Pierre\.", cut.Find(".alert").TextContent);
        Assert.EndsWith($"gauche={pierre}", Services.GetRequiredService<NavigationManager>().Uri);
        Assert.EndsWith(" — Pierre · Pierre.sav", cut.Find("#transfert-gauche").GetAttribute("value"));

        // Rouverte, la liste met en avant la sauvegarde choisie ; un clic ailleurs la referme
        await cut.Find("#transfert-gauche").FocusInAsync(new());
        Assert.Contains("Pierre", Assert.Single(Options(cut), o => o.GetAttribute("aria-selected") == "true").TextContent);
        await cut.Find(".save-combobox").FocusOutAsync(new());
        Assert.Empty(cut.FindAll(".save-combobox-list"));

        // Une nouvelle adresse ouvre sa sauvegarde ; celle d'un autre compte (identifiant trafiqué) est refusée
        var other = await StoreBw2("ondine", "Ondine");
        var nav = Services.GetRequiredService<NavigationManager>();
        nav.NavigateTo($"transfert?sauvegarde={ludo}");
        cut.WaitForAssertion(() => Assert.Matches(@"Sauvegarde ouverte : .+ — Ludo\.", cut.Find(".alert").TextContent));
        nav.NavigateTo($"transfert?sauvegarde={other}");
        cut.WaitForText(BankService.MissingSaveMessage);
        Assert.EndsWith(" — Ludo · Ludo.sav", cut.Find("#transfert-gauche").GetAttribute("value"));
    }

    [Fact]
    public async Task Deposit_ThenCommit_ThenWithdraw()
    {
        var cut = await RenderWithSave();
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;

        // La fiche d'un Pokémon s'ouvre au double clic, seule (aucun bouton d'action), et se referme
        Assert.Contains(NothingPending, cut.Text());
        await SaveSlots(cut)[0].DoubleClickAsync(new());
        Assert.Contains("Pikachu", cut.Find(".collection-dialog .pokemon-card").TextContent);
        Assert.Equal(["Fermer"], CardButtons(cut));
        await cut.Find(".collection-backdrop").ClickAsync(new());
        Assert.Empty(cut.FindAll(".collection-dialog"));
        await SaveSlots(cut)[0].DoubleClickAsync(new());
        await cut.Click("Fermer");
        Assert.Empty(cut.FindAll(".collection-dialog"));

        // Un Pokémon déposé : dans la colonne de droite, sa fiche au double clic, « × » l'annule
        Assert.True(cut.Button("Déposer (0)").HasAttribute("disabled"));
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");
        Assert.Contains("⬆ Déposés (1)", cut.Text());
        var deposited = Assert.Single(PendingSlots(cut));
        Assert.Matches(@"^Pikachu N\.20 \(vient de .+, case 1\)$", deposited.GetAttribute("title"));
        await deposited.DoubleClickAsync(new());
        Assert.Contains("Pikachu", cut.Find(".collection-dialog").TextContent);
        await cut.Click("Fermer");
        await cut.Find(".pending-undo").ClickAsync(new());
        Assert.Empty(PendingSlots(cut));
        Assert.Contains(NothingPending, cut.Text());
        Assert.Equal(2, SaveSlots(cut).Count(s => s.GetAttribute("title") is { Length: > 0 })); // revenu dans sa boîte

        // Deux Pokémon (Ctrl+clic ajoute et retire, Maj+clic pour une plage), déposés puis validés ; pas d'autre sauvegarde tant que c'est en attente
        await SaveSlots(cut)[0].ClickAsync(new());
        await SaveSlots(cut)[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        cut.WaitForText("Déposer (2)");
        await SaveSlots(cut)[1].ClickAsync(new MouseEventArgs { CtrlKey = true });
        cut.WaitForText("Déposer (1)");
        await SaveSlots(cut)[0].ClickAsync(new());
        await SaveSlots(cut)[1].ClickAsync(new MouseEventArgs { ShiftKey = true });
        await cut.Click("Déposer (2)");
        cut.WaitForText("2 dépôts ajoutés");
        Assert.Equal(2, PendingSlots(cut).Count);
        Assert.Equal("2", cut.Find(".col-xl-3 .block-count").TextContent);
        Assert.DoesNotContain("en attente)", cut.Find(".capacity").TextContent); // la collection garde sa taille
        Assert.True(cut.Find("#transfert-gauche").HasAttribute("disabled"));
        Assert.Contains("Valide ou annule les modifications en attente pour changer de sauvegarde.", cut.Text());
        var warning = cut.Find(".bank-commit-warning").TextContent; // mise en garde toujours affichée, pas dans un « ? »
        Assert.Empty(cut.FindAll(".bank-commit-warning details"));
        Assert.Contains("La validation modifie ta sauvegarde sur le serveur.", warning);
        Assert.Contains("Télécharge-la ensuite et remplace celle de ton jeu avant de rejouer.", warning);
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur. Télécharge-la et remplace celle de ton jeu avant de rejouer.");
        Assert.Equal(2, (await Services.GetRequiredService<BankService>().ListAsync("sacha")).Count);
        var stored = Assert.Single(await StoredSaves.ListAsync("sacha"));
        Assert.Equal((0, true), (stored.PokemonCount, stored.MustDownloadBeforeUpdate));
        Assert.False(cut.Find("#transfert-gauche").HasAttribute("disabled"));

        // « Télécharger » : la sauvegarde modifiée, et la mise à jour n'est plus bloquée
        await cut.Click("Télécharger");
        var download = Assert.Single(JSInterop.Invocations, i => i.Identifier == "downloadFileFromStream");
        Assert.Equal("noir2.sav", download.Arguments[0]);
        Assert.False(Assert.Single(await StoredSaves.ListAsync("sacha")).MustDownloadBeforeUpdate);
        Assert.Equal(saveId, Session().StoredSaveId);

        // Un Pokémon du stockage interne : sa fiche seule, sans « Télécharger » ni date de dépôt
        await BankSlots(cut)[0].DoubleClickAsync(new());
        Assert.Equal(["Fermer"], CardButtons(cut));
        Assert.DoesNotContain("Déposé le", cut.Find(".collection-dialog").TextContent);
        await cut.Click("Fermer");

        // Son retrait, annulé par « × », puis deux retraits et tout annuler
        await BankSlots(cut)[0].ClickAsync(new());
        await cut.Click("Retirer (1)");
        cut.WaitForText("Retrait ajouté");
        Assert.Contains("⬇ Retirés (1)", cut.Text());
        Assert.Matches(@" N\.\d+ \(→ .+, case 1\)$", Assert.Single(PendingSlots(cut)).GetAttribute("title"));
        await cut.Find(".pending-undo").ClickAsync(new());
        Assert.Empty(PendingSlots(cut));
        await BankSlots(cut)[0].ClickAsync(new());
        await BankSlots(cut)[1].ClickAsync(new MouseEventArgs { ShiftKey = true });
        await cut.Click("Retirer (2)");
        cut.WaitForText("2 retraits ajoutés");
        Assert.True(cut.Button("Retirer (0)").HasAttribute("disabled")); // déjà retirés
        await cut.Click("Tout annuler");
        cut.WaitForText("Modifications annulées.");
        Assert.Empty(PendingSlots(cut));

        // Sélection d'une page entière, multiple au toucher, recherche
        await cut.Buttons("Tout sélectionner")[1].ClickAsync(new());
        cut.WaitForText("Retirer (2)");
        await cut.Find("#multiSelect").ChangeAsync(new() { Value = true });
        await BankSlots(cut)[0].ClickAsync(new());
        cut.WaitForText("Retirer (1)");
        await BankSlots(cut)[1].ClickAsync(new());
        cut.WaitForText("Retirer (0)");
        await cut.Find(".bank-zone input[aria-label='Rechercher un Pokémon']").InputAsync(new() { Value = "zzz" });
        cut.WaitForText("Aucun Pokémon ne correspond.");
        await cut.Find(".bank-zone input[aria-label='Rechercher un Pokémon']").InputAsync(new() { Value = "" });
        cut.WaitForAssertion(() => Assert.Equal(2, BankSlots(cut).Count));
    }

    [Fact]
    public async Task OpenSave_IsReadAgain_WhenComingBack()
    {
        var cut = await RenderWithSave();
        var saveId = (await StoredSaves.ListAsync("sacha")).Single().Id;
        Assert.Equal(2, SaveSlots(cut).Count(s => s.GetAttribute("title") is { Length: > 0 }));

        // La sauvegarde change ailleurs (GTS, échange, mise à jour) : revenir sur la page la relit
        var newer = new PKHeX.Core.SAV5B2W2 { OT = "Ludo", PlayedHours = 1 };
        newer.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(25, 20), 0, 0);
        Assert.True((await StoredSaves.UpdateAsync("sacha", saveId, "noir2.sav", newer.Write().ToArray())).Ok);
        Services.GetRequiredService<NavigationManager>().NavigateTo("transfert");
        var back = Render<Bank>();
        back.WaitForAssertion(() => Assert.Single(SaveSlots(back), s => s.GetAttribute("title") is { Length: > 0 }));
        Assert.EndsWith($"gauche={saveId}", Services.GetRequiredService<NavigationManager>().Uri);

        // Supprimée entre-temps : refermée, avec la raison
        await StoredSaves.DeleteAsync("sacha", saveId);
        var gone = Render<Bank>();
        gone.WaitForText(BankService.MissingSaveMessage);
        Assert.False(Session().IsLoaded);
        gone.WaitForText("Tu n'as aucune sauvegarde stockée");
    }

    private SaveSession Session() => Services.GetRequiredService<SaveSession>();

    [Fact]
    public async Task IncompatibleBankPokemon_AreGreyed_AndCannotBeChosen()
    {
        // Pikachu va dans Noir 2 ; Marisson (n° 650, 6e génération) n'y existe pas.
        AddToBank("sacha", 25, 650);
        Assert.True((await StoredSaves.AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save())).Ok);
        var cut = Render<Bank>();
        cut.WaitForText("Choisis une de tes sauvegardes stockées");
        Assert.Empty(cut.FindAll(".bank-zone .slot.locked")); // sans sauvegarde, rien n'est grisé

        await Choose(cut, "noir2");
        cut.WaitForText("Sauvegarde ouverte");
        var locked = Assert.Single(cut.FindAll(".bank-zone .slot.locked"));
        Assert.Contains("Marisson", locked.GetAttribute("title"));
        Assert.Contains("ne peut pas aller dans cette sauvegarde", locked.GetAttribute("title"));
        Assert.Equal("false", locked.GetAttribute("draggable"));

        // Un clic donne la raison sans le sélectionner, même avec Ctrl
        await locked.ClickAsync(new());
        cut.WaitForText("n'existe pas dans cette génération");
        Assert.Empty(cut.FindAll(".bank-zone .slot.selected"));
        await cut.Find(".bank-zone .slot.locked").ClickAsync(new MouseEventArgs { CtrlKey = true });
        Assert.Empty(cut.FindAll(".bank-zone .slot.selected"));
        // Sa fiche s'ouvre quand même au double clic
        await cut.Find(".bank-zone .slot.locked").DoubleClickAsync(new());
        Assert.Contains("Marisson", cut.Find(".collection-dialog").TextContent);
        await cut.Click("Fermer");

        // « Tout sélectionner » le saute : seul Pikachu est choisi, puis retiré
        await cut.Buttons("Tout sélectionner")[1].ClickAsync(new());
        Assert.Contains("Pikachu", Assert.Single(cut.FindAll(".bank-zone .slot.selected")).GetAttribute("title"));
        await cut.Click("Retirer (1)");
        cut.WaitForText("Retrait ajouté");
    }

    [Fact]
    public async Task AnEgg_InTheSaveAndInTheBank_ShowsOnlyAnEgg()
    {
        // Un œuf chromatique de Minidraco dans la sauvegarde, un autre au stockage interne
        var sav = new PKHeX.Core.SAV5B2W2 { OT = "Ludo" };
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(25, 20), 0, 0);
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreateEgg(147, "Ludo"), 0, 1);
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Add(BankService.CreateEntry(Services.GetRequiredService<PokemonInfo>(),
                SaveSessionTests.CreateEgg(147, "sacha", 1), "sacha", DateTime.UtcNow));
            db.SaveChanges();
        }
        var cut = await RenderWithSave(sav.Write().ToArray());

        foreach (var find in new Func<AngleSharp.Dom.IElement>[] { () => SaveSlots(cut)[1], () => BankSlots(cut)[0] })
        {
            var slot = find(); // relue à chaque tour : la fiche refermée a redessiné la page
            Assert.Equal((PokemonSprites.EggUrl, "Œuf"), (slot.QuerySelector("img")!.GetAttribute("src"), slot.GetAttribute("title")));
            Assert.Null(slot.QuerySelector(".lvl"));
            Assert.Null(slot.QuerySelector(".shiny"));
            await slot.DoubleClickAsync(new());
            Assert.DoesNotContain("Minidraco", cut.Find(".collection-dialog").TextContent);
            Assert.DoesNotContain("Nature", cut.Find(".collection-dialog").TextContent);
            await cut.Click("Fermer");
        }

        // Déposé : « Œuf » dans la colonne de droite aussi
        await SaveSlots(cut)[1].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");
        Assert.Matches(@"^Œuf \(vient de .+, case 2\)$", Assert.Single(PendingSlots(cut)).GetAttribute("title"));
        Assert.DoesNotContain("Minidraco", cut.Markup);
    }

    [Fact]
    public async Task Commit_SecondClickWhileCommitting_IsIgnored()
    {
        // La première validation reste bloquée à son enregistrement, tant que le test ne la libère pas.
        var gate = new GateBeforeSave();
        Services.AddSingleton(Db.FactoryWith(gate));
        var cut = await RenderWithSave();
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");

        gate.Armed = true;
        var first = cut.Buttons("Valider")[0].ClickAsync(new());
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(10));

        // Second clic envoyé au serveur malgré le bouton grisé : il ne relance rien (sinon il attendrait, ou validerait deux fois).
        await cut.Buttons("Valider")[0].ClickAsync(new()).WaitAsync(TimeSpan.FromSeconds(5));
        gate.Release.SetResult();
        await first;
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");
        Assert.Empty(cut.FindAll(".alert-danger"));
        Assert.Single(await Services.GetRequiredService<BankService>().ListAsync("sacha"));
    }

    /// <summary>Bloque le premier enregistrement qui suit <see cref="Armed"/> jusqu'à <see cref="Release"/>.</summary>
    private sealed class GateBeforeSave : SaveChangesInterceptor
    {
        public volatile bool Armed;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (Armed)
            {
                Armed = false;
                Reached.SetResult();
                await Release.Task;
            }
            return result;
        }
    }

    /// <summary>
    /// Une action envoyée au serveur pendant la validation, malgré le bouton grisé (ou depuis une page rouverte entre-temps, qui
    /// partage la même session), arrivée juste après l'écriture en base : sans effet. Sinon, le Pokémon retiré ou remis dans la
    /// sauvegarde y reste en mémoire, et la validation suivante l'écrit alors qu'il est encore au stockage interne.
    /// </summary>
    [Theory]
    [InlineData("Retirer (1)", false)]
    [InlineData("Retirer (1)", true)]
    [InlineData("Tout annuler", false)]
    [InlineData("Tout annuler", true)]
    [InlineData("×", false)]
    [InlineData("×", true)]
    public async Task ActionDuringCommit_NeverDuplicates(string button, bool fromReopenedPage)
    {
        var gate = new GateAfterCommit();
        Services.AddSingleton(Db.FactoryWith(gate));
        using (var db = Db.NewContext())
        {
            db.BankPokemon.Add(BankService.CreateEntry(Services.GetRequiredService<PokemonInfo>(),
                SaveSessionTests.CreatePk5(147, 20, "sacha"), "sacha", DateTime.UtcNow));
            await db.SaveChangesAsync();
        }
        var sav = new PKHeX.Core.SAV5B2W2 { OT = "Ludo" };
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(25, 20, "Ludo", 1), 0, 0);
        sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(133, 15, "Ludo", 2), 0, 1);
        var cut = await RenderWithSave(sav.Write().ToArray());
        var before = AllFingerprints();
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");
        await BankSlots(cut)[0].ClickAsync(new());

        gate.Armed = true;
        var commit = cut.Buttons("Valider")[0].ClickAsync(new());
        await gate.Reached.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var page = cut;
        if (fromReopenedPage)
        {
            page = Render<Bank>();
            page.WaitForText("Tout annuler");
            await BankSlots(page)[0].ClickAsync(new());
        }
        await page.Buttons(button)[0].ClickAsync(new()).WaitAsync(TimeSpan.FromSeconds(5));
        gate.Release.SetResult();
        await commit;
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");
        Assert.Empty(PendingSlots(cut));

        // Une autre modification, validée : la sauvegarde est réécrite telle qu'elle est en mémoire.
        await SaveSlots(cut)[1].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");
        Assert.Equal(before, AllFingerprints());
    }

    /// <summary>Tous les Pokémon de sacha, triés : ceux que contient vraiment sa sauvegarde stockée, et le stockage interne.</summary>
    private List<string> AllFingerprints()
    {
        using var db = Db.NewContext();
        var stored = Assert.Single(db.StoredSaves.ToList());
        var sav = SaveSession.ReadGameSave(stored.Data, stored.FileName)!;
        return [.. StoredSaveService.ReadAllPokemon(sav).Select(p => PokemonFingerprint.Of(p.Pokemon))
            .Concat(db.BankPokemon.Where(p => p.StoredSaveId == null).Select(p => p.Fingerprint!))
            .Order(StringComparer.Ordinal)];
    }

    /// <summary>Bloque la validation juste après l'écriture en base qui suit <see cref="Armed"/>, jusqu'à <see cref="Release"/>.</summary>
    private sealed class GateAfterCommit : DbTransactionInterceptor
    {
        public volatile bool Armed;
        public TaskCompletionSource Reached { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async Task TransactionCommittedAsync(System.Data.Common.DbTransaction transaction,
            TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            if (!Armed)
                return;
            Armed = false;
            Reached.SetResult();
            await Release.Task;
        }
    }

    [Fact]
    public async Task DragAndDrop_DepositsAndWithdraws()
    {
        var cut = await RenderWithSave();

        // Boîtes : flèches et liste
        await cut.Find("[aria-label='Boîte suivante']").ClickAsync(new());
        await cut.Find("[aria-label='Boîte précédente']").ClickAsync(new());
        await cut.Find(".box-nav select").ChangeAsync(new() { Value = "0" });

        // Toute la boîte glissée vers le stockage interne
        await cut.Buttons("Tout sélectionner")[0].ClickAsync(new());
        await SaveSlots(cut)[0].DragStartAsync(new());
        Assert.Contains("Lâche ici", cut.Text());
        await cut.Find(".bank-zone").DropAsync(new());
        cut.WaitForText("2 dépôts ajoutés");
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");

        // Un Pokémon de la banque glissé sur une case vide (la flèche change de boîte pendant le glissement)
        await BankSlots(cut)[0].DragStartAsync(new());
        await cut.Find("[aria-label='Boîte suivante']").DragEnterAsync(new());
        await cut.Find("[aria-label='Boîte précédente']").DragEnterAsync(new());
        await SaveSlots(cut)[5].DropAsync(new());
        cut.WaitForText("Retrait ajouté");
        // Un autre lâché sur la boîte : à partir de la première case libre
        await BankSlots(cut)[1].DragStartAsync(new());
        await BankSlots(cut)[1].DragEndAsync(new());
        await BankSlots(cut)[1].DragStartAsync(new());
        await cut.Find("section:first-child .box-grid").DropAsync(new());
        cut.WaitForText("Retrait ajouté");
        // Remettre en banque un Pokémon tout juste retiré annule le retrait
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 retrait annulé");
    }

    [Fact]
    public async Task FullCollection_StillAllowsDeposits_AndSlotsCanBeBought()
    {
        var stored = await StoreBw2("sacha", "Ludo", money: 900_000);
        UpdateUser("sacha", u => u.CollectionLimit = 2);
        var cut = Render<Bank>();
        cut.WaitForText("collection pleine");
        await Choose(cut, "ludo");
        cut.WaitForText("Sauvegarde ouverte");

        // Déposer ne fait que déplacer un Pokémon dans la collection : permis même pleine
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Click("Déposer (1)");
        cut.WaitForText("1 dépôt ajouté");
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");

        await cut.Click("Agrandir");
        cut.WaitForText("1/2");
        Assert.Contains("Indique un nombre de lots", cut.Text());
        await cut.Find("#purchase-lots").InputAsync(new() { Value = "200000" });
        Assert.Contains("Trop de lots", cut.Text());
        // Trop cher pour la sauvegarde (900 000 ₽) : grisée, avec ce qui manque
        await cut.Find("#purchase-lots").InputAsync(new() { Value = "1000" });
        await cut.Click("Suivant");
        cut.WaitForText("2/2");
        Assert.True(cut.Find(".payment-saves button").HasAttribute("disabled"));
        Assert.Contains("il manque", cut.Find(".payment-saves").TextContent);
        Assert.True(cut.FindAll(".dialog-panel button").Single(b => b.TextContent.StartsWith("Payer", StringComparison.Ordinal)).HasAttribute("disabled"));
        await cut.Click("Retour");
        await cut.Click("Annuler");

        // Un lot : la sauvegarde choisie paie
        await cut.Click("Agrandir");
        await cut.Find("#purchase-lots").InputAsync(new() { Value = "1" });
        await cut.Click("Suivant");
        await cut.Find(".payment-saves button").ClickAsync(new());
        await cut.InvokeAsync(() => cut.FindAll(".dialog-panel button").Single(b => b.TextContent.StartsWith("Payer", StringComparison.Ordinal)).ClickAsync(new()));
        cut.WaitForAssertion(() => Assert.DoesNotContain("collection pleine", cut.Text()));
        var left = (await Services.GetRequiredService<InventoryService>().MoneyAsync("sacha")).Saves.Single(s => s.SaveId == stored).Money;
        Assert.Equal(900_000 - CollectionCapacity.LotPrice, left);
        await cut.Click("Agrandir");
        await cut.Find(".dialog-backdrop").ClickAsync(new());

        // Payé par la sauvegarde ouverte, modifiée sur le serveur : relue, le retrait suivant se valide
        await BankSlots(cut)[0].ClickAsync(new());
        await cut.Click("Retirer (1)");
        cut.WaitForText("Retrait ajouté");
        await cut.Click("Valider");
        cut.WaitForText("Sauvegarde mise à jour sur le serveur");
        Assert.Empty(await Services.GetRequiredService<BankService>().ListAsync("sacha"));
    }

    [Fact]
    public async Task MinecraftWorld_TeamAndPc_DepositThenWithdraw()
    {
        Db.OpenAllTheMons(); // fermé par défaut (« Gestion des droits ») : le monde serait refusé
        AddToBank("sacha", 25); // Pikachu d'un jeu : grisé dans un monde Minecraft
        Assert.True((await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World(CobblemonTests.Mon("eevee", 1)))).Ok);
        var cut = Render<Bank>();
        await Choose(cut, "kantalia");
        cut.WaitForText("Sauvegarde ouverte : All the Mons — Kantalia.");
        Assert.Contains("Monde Minecraft", cut.Text());
        Assert.Equal(6, cut.Find(".box-grid").QuerySelectorAll(".slot").Length); // l'équipe
        Assert.Contains("Équipe", cut.Find(".box-nav select").TextContent);
        var locked = Assert.Single(cut.FindAll(".bank-zone .slot.locked"));
        await locked.ClickAsync(new());
        cut.WaitForText(SaveSession.GameToMinecraftRefusal);

        // Fiche d'un Pokémon de l'équipe : pas de légalité (PKHeX n'en juge pas), le pseudo pour dresseur
        await SaveSlots(cut)[0].DoubleClickAsync(new());
        Assert.Contains("Feunnec · N.10 · Cobblemon", cut.Text());
        Assert.DoesNotContain("Légal", cut.Text());
        Assert.Contains("sacha", cut.Find(".collection-dialog .pokemon-card").TextContent);
        await cut.Click("Fermer");

        // Maj+clic de l'équipe (6 cases) à la première boîte (30 cases)
        await SaveSlots(cut)[0].ClickAsync(new());
        await cut.Find(".box-nav select").ChangeAsync(new() { Value = "1" });
        Assert.Equal(30, cut.Find(".box-grid").QuerySelectorAll(".slot").Length);
        await SaveSlots(cut)[0].ClickAsync(new MouseEventArgs { ShiftKey = true });
        await cut.Click("Déposer (2)");
        cut.WaitForText("2 dépôts ajoutés");
        var titles = PendingSlots(cut).Select(s => s.GetAttribute("title")).ToList();
        Assert.Equal("Feunnec N.10 (vient de Équipe, case 1)", titles[0]);
        Assert.EndsWith("(vient de Boîte 1, case 1)", titles[1]);
        // Fiche d'un déposé de Minecraft : son dresseur est toujours le pseudo
        await PendingSlots(cut)[0].DoubleClickAsync(new());
        Assert.Contains("sacha", cut.Find(".collection-dialog .pokemon-card").TextContent);
        await cut.Click("Fermer");
        var warning = cut.Find(".bank-commit-warning").TextContent; // mise en garde toujours affichée, pas dans un « ? »
        Assert.Contains("La validation modifie ton monde sur le serveur.", warning);
        Assert.Contains("Télécharge-le ensuite et, Minecraft fermé, décompresse le zip dans le dossier de ton monde avant de rejouer.", warning);
        await cut.Click("Valider");
        cut.WaitForText("Monde mis à jour sur le serveur. Télécharge-le puis, Minecraft fermé, décompresse le zip");
        Assert.Equal(3, (await Services.GetRequiredService<BankService>().ListAsync("sacha")).Count);
        await cut.Click("Télécharger");
        var download = Assert.Single(JSInterop.Invocations, i => i.Identifier == "downloadFileFromStream");
        Assert.Equal("Kantalia.zip", download.Arguments[0]);

        // Retour du Feunnec : dans le PC, sans fichier à télécharger
        var feunnec = BankSlots(cut).First(s => s.GetAttribute("title")!.Contains("Feunnec"));
        await feunnec.ClickAsync(new());
        await cut.Click("Retirer (1)");
        cut.WaitForText("Retrait ajouté aux modifications en attente (Boîte 1, case 1).");
        Assert.Equal("Feunnec N.10 (→ Boîte 1, case 1)", Assert.Single(PendingSlots(cut)).GetAttribute("title"));

        // Glissé de la banque dans l'équipe
        await cut.Find(".box-nav select").ChangeAsync(new() { Value = "0" });
        var evoli = BankSlots(cut).First(s => s.GetAttribute("title")!.Contains("Évoli"));
        await evoli.TriggerEventAsync("ondragstart", new DragEventArgs());
        await SaveSlots(cut)[2].TriggerEventAsync("ondrop", new DragEventArgs());
        cut.WaitForText("Équipe, case 3");
    }

    /// <summary>Fichier choisi dans le navigateur, lu depuis la mémoire (ou qui échoue à la lecture).</summary>
    internal sealed class FakeBrowserFile(string name, byte[] data, bool fail = false) : IBrowserFile
    {
        public string Name => name;
        public DateTimeOffset LastModified => DateTimeOffset.Now;
        public long Size => data.Length;
        public string ContentType => "application/octet-stream";

        public Stream OpenReadStream(long maxAllowedSize = 512000, CancellationToken cancellationToken = default) =>
            fail ? throw new IOException("lecture interrompue") : new MemoryStream(data);
    }
}
