using Bunit;
using Microsoft.AspNetCore.Components.Forms;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// « Mes sauvegardes », bouton « Mettre à jour une sauvegarde » : la partie du fichier choisit la sauvegarde à remplacer ;
/// ajout proposé si elle n'est pas stockée, questions et refus en haut de la page.
/// </summary>
public sealed class SavesPageTests : PageTestContext
{
    /// <summary>Une partie de Noire 2 du dresseur <paramref name="ot"/>, avec un Pokémon de chaque espèce dans la boîte 1.</summary>
    private static byte[] Save(string ot, int hours, params ushort[] species)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = 12345, SID16 = (ushort)(ot.Length * 1000), PlayedHours = hours };
        for (var i = 0; i < species.Length; i++)
            sav.SetBoxSlotAtIndex(SaveSessionTests.CreatePk5(species[i], 10, ot, 500 + i + ot.Length * 10), 0, i);
        return sav.Write().ToArray();
    }

    private async Task Store(string owner, string ot, int hours, params ushort[] species) =>
        Assert.True((await StoredSaves.AddAsync(owner, $"{ot}.sav", Save(ot, hours, species))).Ok);

    /// <summary>La page, avec ses sauvegardes affichées.</summary>
    private IRenderedComponent<Saves> Page()
    {
        var cut = Render<Saves>();
        cut.WaitForText("Mettre à jour une sauvegarde");
        return cut;
    }

    /// <summary>Choisit un fichier avec « Mettre à jour une sauvegarde » (en haut, pas sur une ligne).</summary>
    private static Task Update(IRenderedComponent<Saves> cut, string name, byte[] data, bool fail = false)
    {
        Assert.Equal("Mettre à jour une sauvegarde", cut.Find(".page-header-actions .save-update-any").TextContent.Trim());
        return cut.InvokeAsync(() => cut.FindComponents<InputFile>()[1].Instance.OnChange.InvokeAsync(
            new(new[] { new BankPageTests.FakeBrowserFile(name, data, fail) })));
    }

    /// <summary>Temps de jeu (heures) et nombre de Pokémon de chaque sauvegarde du compte, par dresseur.</summary>
    private async Task<Dictionary<string, (int Hours, int Count)>> Stored(string owner = "sacha") =>
        (await StoredSaves.ListAsync(owner)).ToDictionary(s => s.TrainerName, s => (s.PlayTimeSeconds / 3600, s.PokemonCount));

    /// <summary>Le serveur a modifié la seule sauvegarde du compte (objets), à 10 h de jeu ; pas téléchargée depuis.</summary>
    private void ModifyOnServer()
    {
        using var db = Db.NewContext();
        var key = db.StoredSaves.Single(s => s.OwnerId == "sacha").IdentityKey;
        db.SaveModifications.Add(new SaveModification
        {
            IdentityKey = key, PlayTimeSeconds = 10 * 3600, ItemsChanged = true, DataHash = "autre", ModifiedAt = DateTime.UtcNow,
        });
        db.SaveChanges();
    }

    [Fact]
    public void NothingStored_NoUpdateButton()
    {
        var cut = Render<Saves>();
        cut.WaitForText("Aucune sauvegarde stockée");
        Assert.Empty(cut.FindAll(".save-update-any"));
    }

    [Fact]
    public async Task Update_FindsTheSaveOfTheGame_AndTouchesNoOther()
    {
        await Store("sacha", "Ludo", 10, 25);
        await Store("sacha", "Marie", 10, 1);
        var cut = Page();

        await Update(cut, "nouveau nom.sav", Save("Marie", 12, 1, 4, 7));

        cut.WaitForText("Sauvegarde mise à jour : 3 Pokémon.");
        // Laquelle (le joueur ne l'a pas choisie), avec le nom du nouveau fichier
        Assert.EndsWith(" — Marie · nouveau nom.sav", cut.Find(".alert-success strong").TextContent);
        Assert.Equal(new() { ["Ludo"] = (10, 1), ["Marie"] = (12, 3) }, await Stored());
        Assert.Empty(cut.FindAll(".save-question"));
    }

    [Fact]
    public async Task Update_GameNotStored_AsksBeforeAddingIt()
    {
        await Store("sacha", "Ludo", 10, 25);
        var cut = Page();

        await Update(cut, "marie.sav", Save("Marie", 12, 1));
        cut.WaitForText("Cette partie n'est pas encore stockée : veux-tu ajouter « marie.sav » à tes sauvegardes ?");
        Assert.Contains("Marie", cut.Find(".save-question strong").TextContent);
        Assert.Single(await Stored()); // rien d'ajouté sans confirmation

        await cut.Click("Annuler");
        Assert.Empty(cut.FindAll(".save-question"));
        Assert.Single(await Stored());

        await Update(cut, "marie.sav", Save("Marie", 12, 1));
        await cut.Click("Ajouter");
        cut.WaitForText("Sauvegarde « marie.sav » stockée : 1 Pokémon ajoutés à ta collection.");
        Assert.Empty(cut.FindAll(".save-question"));
        Assert.Equal(new() { ["Ludo"] = (10, 1), ["Marie"] = (12, 1) }, await Stored());
    }

    [Fact]
    public async Task Update_LessPlayTime_AsksAtTheTop()
    {
        await Store("sacha", "Ludo", 10, 25);
        var cut = Page();

        await Update(cut, "vieux.sav", Save("Ludo", 4, 25, 1));
        cut.WaitForText("moins de temps de jeu que la version stockée (10 h 00 → 4 h 00)");
        Assert.Empty(cut.FindAll(".list-group-item .alert-warning")); // en haut seulement, pas aussi sur la ligne
        Assert.Contains("Ludo.sav", cut.Find(".save-question strong").TextContent);
        Assert.Equal((10, 1), (await Stored())["Ludo"]);

        await cut.Click("Annuler");
        Assert.Empty(cut.FindAll(".save-question"));
        Assert.Equal((10, 1), (await Stored())["Ludo"]);

        await Update(cut, "vieux.sav", Save("Ludo", 4, 25, 1));
        await cut.Click("Remplacer quand même");
        cut.WaitForText("Sauvegarde mise à jour : 2 Pokémon.");
        Assert.Equal((4, 2), (await Stored())["Ludo"]);
    }

    [Fact]
    public async Task Update_ModifiedOnServer_DownloadFirst_FromTheMessage()
    {
        await Store("sacha", "Ludo", 10, 25);
        ModifyOnServer();
        var cut = Page();

        await Update(cut, "Ludo.sav", Save("Ludo", 12, 25, 1));
        cut.WaitForText("télécharge-la et remplace celle de ton jeu avant de la mettre à jour");
        Assert.Equal((10, 1), (await Stored())["Ludo"]);

        await cut.Find(".alert-danger .btn-outline-secondary").ClickAsync(new()); // « Télécharger », dans le message
        cut.WaitForText("La mise à jour est de nouveau possible.");
        Assert.Single(JSInterop.Invocations, i => i.Identifier == "downloadFileFromStream");
        Assert.Empty(cut.FindAll(".alert-success .btn-outline-secondary")); // plus rien à télécharger

        await Update(cut, "Ludo.sav", Save("Ludo", 12, 25, 1));
        cut.WaitForText("Sauvegarde mise à jour : 2 Pokémon.");
        Assert.Equal((12, 2), (await Stored())["Ludo"]);
    }

    [Fact]
    public async Task Update_RefusesOtherAccountsUnknownFilesAndBrokenUploads()
    {
        await Store("sacha", "Ludo", 10, 25);
        await Store("ondine", "Marie", 10, 1);
        var cut = Page();

        await Update(cut, "marie.sav", Save("Marie", 12, 1, 4));
        cut.WaitForText(StoredSaveService.OtherAccountMessage);
        Assert.DoesNotContain("ondine", cut.Text());
        Assert.Empty(cut.FindAll(".save-question"));
        Assert.Equal((10, 1), (await Stored("ondine"))["Marie"]);

        await Update(cut, "texte.sav", [1, 2, 3]);
        cut.WaitForText("Fichier non reconnu comme une sauvegarde Pokémon.");
        await Update(cut, "Ludo.sav", [], fail: true);
        cut.WaitForText("Opération impossible");
        Assert.Equal(new() { ["Ludo"] = (10, 1) }, await Stored());
    }

    [Fact]
    public async Task Update_WorldZip_OnlyWhenAllTheMonsIsOpen()
    {
        Db.OpenAllTheMons();
        Assert.True((await StoredSaves.AddAsync("sacha", "Kantalia.zip", CobblemonTests.World())).Ok);
        var cut = Page();

        await Update(cut, "Kantalia.zip", CobblemonTests.WorldVariant(playTimeSeconds: 9000, pc: [CobblemonTests.Mon("eevee", 1)]));
        cut.WaitForText("Monde mis à jour : 2 Pokémon.");

        // Une autre graine : un autre monde, pas encore stocké
        await Update(cut, "autre.zip", CobblemonTests.WorldVariant(seed: 42));
        cut.WaitForText("Cette partie n'est pas encore stockée");
        Assert.StartsWith("All the Mons — ", cut.Find(".save-question strong").TextContent);
    }

    [Fact]
    public async Task FindMatch_WorldZip_RefusedWhenAllTheMonsIsClosed()
    {
        var match = await StoredSaves.FindMatchAsync("sacha", "Kantalia.zip", CobblemonTests.World());
        Assert.Equal((null, StoreStatus.Invalid), (match.SaveId, match.Refusal?.Status));
    }
}
