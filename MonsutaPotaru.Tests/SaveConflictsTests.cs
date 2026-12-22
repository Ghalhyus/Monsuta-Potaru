using Bunit;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using Microsoft.Extensions.DependencyInjection;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Une partie refusée parce qu'un autre compte la stocke est signalée à l'administration, qui compare, libère ou classe
/// (<see cref="SaveConflicts"/>, onglet « Sauvegardes »).
/// </summary>
public sealed class SaveConflictsTests : PageTestContext
{
    /// <summary>La même partie (dresseur « Ludo »), au temps de jeu donné.</summary>
    private static byte[] Game(int hours) => new SAV5B2W2 { OT = "Ludo", TID16 = 12345, SID16 = 54321, PlayedHours = hours }.Write().ToArray();

    private SaveConflicts Conflicts => Services.GetRequiredService<SaveConflicts>();

    /// <summary>Ondine stocke la partie ; Sacha, refusé, est au même écran (« Pierre » est l'administrateur).</summary>
    private async Task<StoreResult> RefuseAsync(int hours)
    {
        MakeAdmin("pierre");
        Assert.True((await StoredSaves.AddAsync("ondine", "faux.sav", Game(1))).Ok);
        return await StoredSaves.AddAsync("sacha", "vraie.sav", Game(hours));
    }

    [Fact]
    public async Task ARefusedGame_IsReported_OncePerPlayer_WithBothPlayTimes()
    {
        Assert.Equal(StoredSaveService.OtherAccountMessage, (await RefuseAsync(20)).Message);
        Assert.Equal(StoreStatus.AlreadyStored, (await StoredSaves.FindMatchAsync("sacha", "vraie.sav", Game(30))).Refusal!.Status); // « Mettre à jour une sauvegarde »

        var conflict = Assert.Single(await Conflicts.ListAsync("pierre"));
        Assert.Equal(("sacha", "vraie.sav", 30 * 3600), (conflict.ClaimantPseudo, conflict.FileName, conflict.PlayTimeSeconds));
        Assert.Equal(("ondine", "faux.sav", "Ludo", 3600), (conflict.Save.OwnerPseudo, conflict.Save.FileName, conflict.Save.TrainerName, conflict.SavePlayTimeSeconds));
        Assert.Empty(await Conflicts.ListAsync("sacha")); // réservé aux administrateurs
        Assert.Equal(AdminService.NotAdminMessage, (await Conflicts.DismissAsync("ondine", conflict.Id)).Message);
        Assert.Single(Rows<SaveConflict>());
    }

    [Fact]
    public async Task HisOwnGameSentTwice_IsNotAConflict()
    {
        Assert.True((await StoredSaves.AddAsync("sacha", "b2.sav", Game(1))).Ok);
        Assert.Equal(StoreStatus.AlreadyStored, (await StoredSaves.AddAsync("sacha", "b2.sav", Game(2))).Status);
        Assert.Empty(Rows<SaveConflict>());
    }

    [Fact]
    public async Task TheAdministrator_ReleasesTheGame_FromTheReport()
    {
        await RefuseAsync(20);
        var cut = Render<AdminStoredSaves>(p => p.Add(c => c.UserId, "pierre"));
        var row = cut.Find(".admin-save-conflict").TextContent;
        Assert.Contains("Refusée à sacha", row);
        Assert.Contains("« vraie.sav », 20 h 00 de jeu", row);
        Assert.Contains("Stockée par ondine", row);
        Assert.Contains("« faux.sav », 1 h 00 de jeu", row);

        cut.Find(".admin-save-conflict .btn-outline-danger").Click();
        cut.Find(".admin-save-conflict .btn-danger").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".admin-save-conflict"))); // effacé avec la sauvegarde
        Assert.Contains("retirée du compte ondine", cut.Find("[role=alert]").TextContent);
        Assert.DoesNotContain("Aucune sauvegarde stockée", cut.Markup); // rien n'avait été cherché
        Assert.True((await StoredSaves.AddAsync("sacha", "vraie.sav", Game(20))).Ok);
    }

    [Fact]
    public async Task TheAdministrator_ClosesAReport_WithoutTouchingTheSave()
    {
        await RefuseAsync(20);
        var cut = Render<AdminStoredSaves>(p => p.Add(c => c.UserId, "pierre"));
        cut.FindAll(".admin-save-conflict button").Single(b => b.TextContent == "Classer").Click();
        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll(".admin-save-conflict")));
        Assert.Contains("Signalement classé", cut.Find("[role=alert]").TextContent);
        Assert.Single(await StoredSaves.ListAsync("ondine"));
    }
}
