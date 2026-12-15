using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Administration : premier administrateur, rôles (garde-fous), liste des comptes (codes d'invitation : InviteServiceTests).</summary>
public sealed class AdminServiceTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly AdminService _admin;

    public AdminServiceTests()
    {
        _admin = _db.Admin();
        using var db = _db.NewContext();
        // Comptes comme Identity les enregistre (nom normalisé) ; « ancien » n'a pas encore choisi son pseudo.
        foreach (var (id, name) in new[] { ("sacha", "Sacha"), ("ondine", "Ondine"), ("pierre", "Pierre"), ("ancien", "ancien@kanto.fr") })
        {
            db.Users.Add(new ApplicationUser { Id = id, UserName = name, NormalizedUserName = name.ToUpperInvariant(), SecurityStamp = "TAMPON" });
            db.UserRoles.Add(new() { UserId = id, RoleId = SiteRoles.StandardId });
        }
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private static IConfiguration Config(string? admin = null) => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Bank:AdminPseudo"] = admin }).Build();

    private async Task Initialize(IConfiguration config)
    {
        await using var db = _db.NewContext();
        await AdminService.InitializeAsync(db, config, NullLogger.Instance);
    }

    private async Task<string[]> RolesOf(string userId)
    {
        await using var db = _db.NewContext();
        return await db.UserRoles.Where(r => r.UserId == userId).Select(r => r.RoleId).ToArrayAsync();
    }

    [Fact]
    public async Task Initialize_NamesTheConfiguredAdmin_OnlyWhenThereIsNone()
    {
        await Initialize(Config(admin: "SACHA"));
        Assert.Equal([SiteRoles.AdminId], await RolesOf("sacha")); // majuscules indifférentes

        await Initialize(Config(admin: "Ondine")); // redémarrage avec un autre réglage
        Assert.Equal([SiteRoles.StandardId], await RolesOf("ondine")); // il y a déjà un administrateur
    }

    [Fact]
    public async Task Initialize_WithoutConfiguration_NamesNoAdmin()
    {
        await Initialize(Config());
        await using var db = _db.NewContext();
        Assert.False(await db.UserRoles.AnyAsync(r => r.RoleId == SiteRoles.AdminId));

        await Initialize(Config(admin: "Inconnu")); // aucun compte de ce pseudo : rien
        Assert.False(await db.UserRoles.AnyAsync(r => r.RoleId == SiteRoles.AdminId));
    }

    [Fact]
    public async Task OnlyAnAdmin_ListsTheAccounts()
    {
        await Initialize(Config(admin: "Sacha"));
        Assert.Empty(await _admin.ListAccountsAsync("ondine"));
        Assert.Equal(4, (await _admin.ListAccountsAsync("sacha")).Count);
    }

    [Fact]
    public async Task ListAccounts_ShowsPseudoAndRole_WithoutEmail()
    {
        await Initialize(Config(admin: "Sacha"));
        var accounts = await _admin.ListAccountsAsync("sacha");
        Assert.Equal([("Ondine", false), ("Pierre", false), ("Sacha", true), (null, false)],
            accounts.Select(a => (a.Pseudo, a.IsAdmin)).ToArray()); // par pseudo, ceux sans pseudo à la fin
    }

    [Fact]
    public async Task SetAdmin_GivesAndRemovesTheRole_WithItsSafeguards()
    {
        await Initialize(Config(admin: "Sacha"));

        Assert.Equal(AdminService.NotAdminMessage, (await _admin.SetAdminAsync("ondine", "ondine", true)).Message);
        Assert.False((await _admin.SetAdminAsync("sacha", "sacha", false)).Ok); // pas soi-même
        Assert.False((await _admin.SetAdminAsync("sacha", "personne", true)).Ok);

        Assert.True((await _admin.SetAdminAsync("sacha", "ondine", true)).Ok);
        Assert.Equal([SiteRoles.AdminId], await RolesOf("ondine")); // rôles exclusifs
        Assert.False((await _admin.SetAdminAsync("sacha", "ondine", true)).Ok); // déjà
        await using (var db = _db.NewContext())
            Assert.NotEqual("TAMPON", await db.Users.Where(u => u.Id == "ondine").Select(u => u.SecurityStamp).SingleAsync()); // reconnexion

        // Ondine retire le rôle à Sacha ; Sacha, qui ne l'a plus, ne peut plus rien.
        Assert.True((await _admin.SetAdminAsync("ondine", "sacha", false)).Ok);
        Assert.Equal([SiteRoles.StandardId], await RolesOf("sacha"));
        Assert.Equal(AdminService.NotAdminMessage, (await _admin.SetAdminAsync("sacha", "ondine", false)).Message);
        Assert.False((await _admin.SetAdminAsync("ondine", "pierre", false)).Ok); // Pierre n'est pas administrateur
        Assert.True(await _admin.IsAdminAsync("ondine"));
    }
}
