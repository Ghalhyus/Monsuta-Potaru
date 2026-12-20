using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;
using static MonsutaPotaru.Tests.SaveScreeningTests;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Envois refusés par le contrôle des hackroms et des Pokémon modifiés : le message dans « Mes sauvegardes », l'onglet
/// « Envois refusés » de l'administration (accepter, rejeter, rétablir le contrôle), la mise à jour d'une sauvegarde acceptée.
/// Sacha envoie ses sauvegardes, Ondine administre.
/// </summary>
public sealed class RefusedUploadPagesTests : PageTestContext
{
    public RefusedUploadPagesTests()
    {
        Db.ScreenUploads();
        MakeAdmin("ondine");
    }

    private static Task Send(IRenderedComponent<Saves> cut, string name, byte[] data, int input = 0) =>
        cut.InvokeAsync(() => cut.FindComponents<InputFile>()[input].Instance.OnChange.InvokeAsync(
            new(new[] { new BankPageTests.FakeBrowserFile(name, data) })));

    /// <summary>Envoi refusé de sacha (un Ratentif avec Frappe Psy), par « Mes sauvegardes ».</summary>
    private async Task<IRenderedComponent<Saves>> RefusedUpload()
    {
        var cut = Render<Saves>();
        cut.WaitForText("Ajouter une sauvegarde");
        var sav = Black2();
        await Send(cut, "noire2.sav", With(sav, Caught(sav), WithImpossibleMove(sav)));
        return cut;
    }

    /// <summary>L'administration d'Ondine, onglet « Envois refusés ».</summary>
    private IRenderedComponent<Admin> AdminTab()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("administration?onglet=envois-refuses");
        var cut = RenderAs<Admin>("ondine");
        cut.WaitForText("Envois refusés");
        return cut;
    }

    [Fact]
    public async Task Saves_RefusedUpload_SaysWhyAndWhichPokemon()
    {
        var cut = await RefusedUpload();

        cut.WaitForAssertion(() => Assert.Contains(
            "Ta sauvegarde a été refusée : 1 Pokémon a des capacités impossibles (Boîte 1, case 2 : Ratentif, Frappe Psy). L'administration va l'examiner",
            cut.Find(".alert-danger").TextContent));
        Assert.Empty(await StoredSaves.ListAsync("sacha"));
    }

    [Fact]
    public async Task AdminTab_Accept_ThenTheUpdatesAreNotControlled_UntilRestored()
    {
        await RefusedUpload();
        var cut = AdminTab();
        cut.WaitForText("compte sacha");
        Assert.Contains("« noire2.sav » · nouvel envoi", cut.Markup);
        Assert.Equal("1 Pokémon a des capacités impossibles", cut.Find(".refused-reason summary").TextContent);
        Assert.Contains("Boîte 1, case 2 : Ratentif, Frappe Psy", cut.Find(".refused-reason li").TextContent);

        await cut.Click("Accepter");
        await cut.Click("Annuler"); // rien n'est fait
        Assert.Empty(await StoredSaves.ListAsync("sacha"));
        await cut.Click("Accepter");
        cut.WaitForText("ses prochaines mises à jour ne seront plus contrôlées");
        await cut.Click("Accepter cet envoi");
        cut.WaitForText("Envoi « noire2.sav » accepté");
        cut.WaitForText("Aucun envoi en attente.");
        Assert.Contains("Accepté le", cut.Find("#refused-decided").TextContent);
        Assert.Contains("Ludo", cut.Find("#refused-exempt").TextContent);

        // Sacha revient sur « Mes sauvegardes » et met à jour sa sauvegarde avec un autre Pokémon modifié : dispensée, elle passe.
        var saves = Render<Saves>();
        saves.WaitForText("noire2.sav");
        var later = Black2(hours: 11);
        await Send(saves, "noire2.sav", With(later, Caught(later), WithImpossibleMove(later), WithImpossibleMove(later)), input: 2); // celui de sa ligne
        saves.WaitForText("Sauvegarde mise à jour : 3 Pokémon.");

        await cut.Click("Rétablir le contrôle");
        await cut.Click("Rétablir le contrôle"); // celui de la confirmation
        cut.WaitForText("ses prochaines mises à jour seront contrôlées");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#refused-exempt")));
    }

    [Fact]
    public async Task AdminTab_Reject_DeletesTheUpload()
    {
        await RefusedUpload();
        var cut = AdminTab();
        cut.WaitForText("compte sacha");

        await cut.Click("Rejeter");
        cut.WaitForText("Le fichier « noire2.sav » est supprimé du serveur");
        await cut.Click("Rejeter cet envoi");

        cut.WaitForText("Envoi « noire2.sav » rejeté : le fichier est supprimé.");
        cut.WaitForText("Aucun envoi en attente.");
        Assert.Contains("Rejeté le", cut.Find("#refused-decided").TextContent);
        Assert.Empty(await StoredSaves.ListAsync("sacha"));
    }

    [Fact]
    public void AdminTab_NotAnAdministrator_SeesNothing()
    {
        Services.GetRequiredService<NavigationManager>().NavigateTo("administration?onglet=envois-refuses");
        var cut = Render<Admin>();

        cut.WaitForText(AdminService.NotAdminMessage);
        Assert.DoesNotContain("Envois refusés", cut.Markup);
    }
}
