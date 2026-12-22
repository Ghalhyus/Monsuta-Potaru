using Bunit;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Page « Synchronisation 3DS » : liaison proposée tant que le compte n'a pas toutes ses consoles.</summary>
public sealed class Sync3dsPageTests : PageTestContext
{
    private async Task LinkAsync(string name)
    {
        var sync = Services.GetRequiredService<SyncService>();
        var link = await sync.LinkAsync((await sync.CreatePairingCodeAsync("sacha")).Code, name);
        Assert.True(link.Ok, link.Message);
    }

    [Fact]
    public async Task WithThreeConsoles_NoMoreLinking_UntilOneIsRemoved()
    {
        await LinkAsync("3DS du salon");
        await LinkAsync("2DS");
        var two = Render<Sync3ds>();
        two.WaitForText("Relier une 3DS");
        Assert.DoesNotContain("le maximum", two.Markup);
        await LinkAsync("New 3DS");

        var cut = Render<Sync3ds>();
        cut.WaitForText("Tu as relié 3 consoles, le maximum : retires-en une pour en relier une autre.");
        Assert.DoesNotContain(cut.FindAll("button"), b => b.TextContent.Contains("Relier une 3DS"));

        await cut.Click("Retirer");
        await cut.Click("Retirer cette 3DS");

        cut.WaitForText("3DS « 3DS du salon » retirée");
        Assert.DoesNotContain("le maximum", cut.Markup);
        await cut.Click("Relier une 3DS");
        cut.WaitForText("choisis « Relier au site »");
    }
}
