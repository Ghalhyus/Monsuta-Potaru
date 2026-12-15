using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Account.Shared;

namespace MonsutaPotaru.Tests;

/// <summary>Rappel « Ton adresse mail n'est pas encore confirmée » en haut des pages (<see cref="EmailReminder"/>).</summary>
public sealed class EmailReminderTests : PageTestContext
{
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();

    [Fact]
    public void UnconfirmedAddress_IsRecalled_ExceptOnProfileAndTheConfirmationPage()
    {
        var cut = Render<EmailReminder>(p => p.Add(c => c.UserId, "sacha")); // comptes de test : adresse jamais confirmée
        Assert.Equal("Account/Manage", cut.Find(".email-reminder a").GetAttribute("href"));

        // Le composant reste d'une page à l'autre : il suit la navigation.
        Navigation.NavigateTo("Account/Manage");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".email-reminder")));
        Navigation.NavigateTo("Account/ConfirmEmail?userId=sacha&code=abc");
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".email-reminder")));
        Navigation.NavigateTo("collection");
        cut.WaitForAssertion(() => Assert.Single(cut.FindAll(".email-reminder")));
    }

    [Fact]
    public async Task ConfirmedAddress_OrUnknownAccount_NoReminder()
    {
        await using (var db = Db.NewContext())
            await db.Users.Where(u => u.Id == "sacha").ExecuteUpdateAsync(u => u.SetProperty(x => x.EmailConfirmed, true));

        Assert.Empty(Render<EmailReminder>(p => p.Add(c => c.UserId, "sacha")).FindAll(".email-reminder"));
        Assert.Empty(Render<EmailReminder>(p => p.Add(c => c.UserId, "compte-supprime")).FindAll(".email-reminder"));
    }
}
