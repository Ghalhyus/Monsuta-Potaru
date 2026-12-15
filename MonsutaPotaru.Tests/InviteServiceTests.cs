using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Codes d'invitation à usage unique : création par un administrateur, liste et états (libre, utilisé,
/// révoqué, expiré), révocation, réservation à l'inscription (une seule, même en même temps), rendu, premier code d'un
/// serveur neuf. L'inscription elle-même : AccountServiceTests.
/// </summary>
public sealed class InviteServiceTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly ManualTime _time = new();
    private readonly InviteService _invites;

    public InviteServiceTests()
    {
        _invites = new InviteService(_db.Factory, _time, NullLogger<InviteService>.Instance);
        using var db = _db.NewContext();
        db.UserRoles.Add(new() { UserId = "sacha", RoleId = SiteRoles.AdminId });
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    /// <summary>Crée un code (par Sacha, administrateur) ; le code tel qu'affiché (le plus récent, en tête de liste).</summary>
    private async Task<string> CreateAsync()
    {
        var result = await _invites.CreateAsync("sacha");
        Assert.True(result.Ok, result.Message);
        return (await _invites.ListAsync("sacha"))[0].Code;
    }

    [Fact]
    public async Task OnlyAnAdmin_CreatesListsAndRevokes()
    {
        Assert.Equal(AdminService.NotAdminMessage, (await _invites.CreateAsync("ondine")).Message);
        await CreateAsync();
        Assert.Empty(await _invites.ListAsync("ondine"));
        var id = (await _invites.ListAsync("sacha")).Single().Id;
        Assert.Equal(AdminService.NotAdminMessage, (await _invites.RevokeAsync("ondine", id)).Message);
        Assert.Equal(InviteState.Free, (await _invites.ListAsync("sacha")).Single().State);
    }

    [Fact]
    public async Task Create_GivesANewCodeValidForSevenDays_EachTime()
    {
        var result = await _invites.CreateAsync("sacha");
        var code = Assert.Single(await _invites.ListAsync("sacha"));
        Assert.Equal($"Code {code.Code} créé, valable 7 jours : donne-le à la personne que tu invites.", result.Message);
        Assert.Matches("^[A-Z2-9]{4}-[A-Z2-9]{4}$", code.Code);
        Assert.Equal(InviteState.Free, code.State);
        Assert.NotEqual(code.Code, await CreateAsync()); // un code par personne invitée
        Assert.Equal(_time.Now.UtcDateTime.AddDays(InviteService.ValidDays), code.ExpiresAt);
    }

    [Fact]
    public async Task List_ShowsEachState_NewestFirst()
    {
        var used = await CreateAsync();
        _time.Now = _time.Now.AddMinutes(1);
        var revoked = await CreateAsync();
        _time.Now = _time.Now.AddMinutes(1);
        var expired = await CreateAsync();
        _time.Now = _time.Now.AddMinutes(1);
        var free = await CreateAsync();

        var id = await _invites.ReserveAsync(used);
        await _invites.AssignAsync(id!.Value, "ondine");
        Assert.True((await _invites.RevokeAsync("sacha", (await _invites.ListAsync("sacha")).Single(c => c.Code == revoked).Id)).Ok);
        _time.Now = _time.Now.AddDays(InviteService.ValidDays).AddMinutes(-1); // « Expiré », créé 1 minute avant « Libre », vient de finir

        var codes = await _invites.ListAsync("sacha");
        Assert.Equal([free, expired, revoked, used], codes.Select(c => c.Code));
        Assert.Equal([InviteState.Free, InviteState.Expired, InviteState.Revoked, InviteState.Used], codes.Select(c => c.State));
        Assert.Equal("ondine", codes[3].UsedBy);
    }

    [Fact]
    public async Task Reserve_IgnoresCaseDashesAndSpaces_AndRefusesARevokedOrExpiredCode()
    {
        var code = await CreateAsync();
        var revoked = await CreateAsync();
        var revokedId = (await _invites.ListAsync("sacha")).Single(c => c.Code == revoked).Id;
        Assert.True((await _invites.RevokeAsync("sacha", revokedId)).Ok);
        Assert.False((await _invites.RevokeAsync("sacha", revokedId)).Ok); // déjà révoqué

        Assert.Null(await _invites.ReserveAsync(revoked));
        Assert.Null(await _invites.ReserveAsync("ZZZZ-ZZZZ"));
        Assert.Null(await _invites.ReserveAsync(""));

        _time.Now = _time.Now.AddDays(InviteService.ValidDays);
        Assert.Null(await _invites.ReserveAsync(code)); // expiré
        _time.Now = _time.Now.AddMinutes(-1);
        Assert.NotNull(await _invites.ReserveAsync($" {code.Replace("-", " ").ToLowerInvariant()} "));
    }

    [Fact]
    public async Task Reserve_GivesTheCodeToOneRegistrationOnly_UntilItIsReleased()
    {
        var code = await CreateAsync();

        // Deux inscriptions avec le même code : la réservation (mise à jour conditionnelle) ne passe qu'une fois.
        var id = await _invites.ReserveAsync(code);
        Assert.NotNull(id);
        Assert.Null(await _invites.ReserveAsync(code));
        Assert.Equal("Inscription en cours", Components.Shared.AdminInviteCodes.StateText(Assert.Single(await _invites.ListAsync("sacha"))));
        Assert.False((await _invites.RevokeAsync("sacha", id!.Value)).Ok); // en cours d'usage : plus révocable

        // Inscription refusée ensuite : le code est rendu et resservira.
        await _invites.ReleaseAsync(id.Value);
        Assert.Equal(InviteState.Free, Assert.Single(await _invites.ListAsync("sacha")).State);
        Assert.NotNull(await _invites.ReserveAsync(code));
    }

    [Fact]
    public async Task Release_NeverFreesACodeAlreadyGivenToAnAccount()
    {
        var code = await CreateAsync();
        var id = (await _invites.ReserveAsync(code))!.Value;
        await _invites.AssignAsync(id, "ondine");
        await _invites.ReleaseAsync(id);
        Assert.Null(await _invites.ReserveAsync(code));
    }

    private static IConfiguration Config(string? invite) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Bank:InviteCode"] = invite }).Build();

    [Fact]
    public async Task Initialize_OnANewServer_TurnsTheConfiguredCodeIntoTheFirstCode()
    {
        using var fresh = new TestDatabase(); // aucun compte
        var invites = new InviteService(fresh.Factory, _time, NullLogger<InviteService>.Instance);
        await using (var db = fresh.NewContext())
        {
            await InviteService.InitializeAsync(db, Config(" poke-amis "), NullLogger.Instance);
            await InviteService.InitializeAsync(db, Config("autre"), NullLogger.Instance); // redémarrage : rien de plus
            var first = Assert.Single(db.InviteCodes);
            Assert.Equal(("POKEAMIS", (DateTime?)null), (first.Code, first.ExpiresAt));
        }
        _time.Now = _time.Now.AddYears(1); // sans expiration : l'installation peut attendre
        Assert.NotNull(await invites.ReserveAsync("PokeAmis"));
    }

    [Fact]
    public async Task Initialize_NeverCreatesACode_WhenTheSiteHasAccounts_OrNoCodeIsConfigured()
    {
        await using (var db = _db.NewContext())
            await InviteService.InitializeAsync(db, Config("pokeamis"), NullLogger.Instance); // serveur mis à jour : il a des comptes
        Assert.Empty(await _invites.ListAsync("sacha"));

        using var fresh = new TestDatabase();
        await using var empty = fresh.NewContext();
        await InviteService.InitializeAsync(empty, Config(null), NullLogger.Instance);
        Assert.Empty(empty.InviteCodes);
    }

    [Fact]
    public async Task DeletingTheAccount_ErasesItsCode()
    {
        var code = await CreateAsync();
        await _invites.AssignAsync((await _invites.ReserveAsync(code))!.Value, "ondine");

        await using var db = _db.NewContext();
        db.Users.Remove(await db.Users.SingleAsync(u => u.Id == "ondine"));
        await db.SaveChangesAsync();
        Assert.Empty(await _invites.ListAsync("sacha"));
    }
}
