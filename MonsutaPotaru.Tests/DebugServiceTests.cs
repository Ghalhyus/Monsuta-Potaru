using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Mode debug : réservé aux administrateurs (revérifié à chaque action), argent ajouté à une sauvegarde en montants fixes
/// avec une ligne du journal, parc agrandi ou réduit gratuitement (réduit : les derniers arrivés repartent).
/// </summary>
public sealed class DebugServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly DebugMode _mode = new();
    private readonly DebugService _debug;

    public DebugServiceTests()
    {
        _debug = new DebugService(_db.Factory, _mode, _db.Inventory(), NullLogger<DebugService>.Instance);
        using var db = _db.NewContext();
        db.UserRoles.Add(new() { UserId = "sacha", RoleId = SiteRoles.AdminId });
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    /// <summary>La Forêt du joueur (créée à sa première visite de la page « Parc »).</summary>
    private async Task<int> Forest(string owner = "sacha") =>
        (await _db.Parks().ListParksAsync(owner)).Single().Id;

    [Fact]
    public async Task OnlyAnAdmin_CanActivate()
    {
        Assert.False((await _debug.SetActiveAsync("ondine", true)).Ok);
        Assert.False(await _debug.IsActiveAsync("ondine"));

        Assert.True((await _debug.SetActiveAsync("sacha", true)).Ok);
        Assert.True(await _debug.IsActiveAsync("sacha"));
        Assert.True((await _debug.SetActiveAsync("sacha", false)).Ok);
        Assert.False(await _debug.IsActiveAsync("sacha"));
    }

    [Fact]
    public async Task RoleRemoved_StopsDebugMode()
    {
        await _debug.SetActiveAsync("sacha", true);
        var purse = await _db.SetMoneyAsync("sacha", 0);
        await using (var db = _db.NewContext())
            await db.UserRoles.Where(r => r.UserId == "sacha").ExecuteDeleteAsync();

        Assert.False((await _debug.AddMoneyAsync("sacha", purse, 10_000)).Ok);
        Assert.False(_mode.IsActive("sacha")); // coupé, même si le rôle revient
    }

    [Fact]
    public async Task Inactive_RefusesEverything()
    {
        var purse = await _db.SetMoneyAsync("sacha", 0);
        var hers = await _db.SetMoneyAsync("ondine", 0);
        Assert.Equal(new DebugResult(false, DebugService.NotActiveMessage), await _debug.AddMoneyAsync("sacha", purse, 10_000));
        Assert.False((await _debug.ResizeParkAsync("sacha", await Forest(), grow: true)).Ok);
        _mode.Set("ondine", true); // mode resté actif pour un compte qui n'est pas administrateur
        Assert.False((await _debug.AddMoneyAsync("ondine", hers, 10_000)).Ok);

        await using var db = _db.NewContext();
        Assert.Equal(0, await db.StoredSaves.SumAsync(s => s.Money!.Value));
        Assert.False(await db.WalletOperations.AnyAsync());
        Assert.Equal(0, await db.Parks.Where(p => p.OwnerId == "sacha").Select(p => p.Expansions).FirstAsync());
    }

    [Fact]
    public async Task AddMoney_FixedAmounts_WrittenInTheJournal()
    {
        await _debug.SetActiveAsync("sacha", true);
        var purse = await _db.SetMoneyAsync("sacha", 0);
        var hers = await _db.SetMoneyAsync("ondine", 0);
        Assert.Equal(new DebugResult(true, $"Mode debug : {InventoryService.FormatMoney(10_000)} ajoutés à « Jeu de génération 5 — Bourse » : " +
            $"{InventoryService.FormatMoney(10_000)}."), await _debug.AddMoneyAsync("sacha", purse, 10_000));
        Assert.True((await _debug.AddMoneyAsync("sacha", purse, 1_000_000)).Ok);
        Assert.Equal(new DebugResult(false, "Ce montant n'est pas proposé."), await _debug.AddMoneyAsync("sacha", purse, 5_000_000)); // navigateur modifié
        Assert.Equal(new DebugResult(false, "Cette sauvegarde n'existe plus."), await _debug.AddMoneyAsync("sacha", hers, 10_000)); // pas la sienne

        await using var db = _db.NewContext();
        Assert.Equal(1_010_000, (await db.StoredSaves.SingleAsync(s => s.Id == purse)).Money);
        Assert.Equal(0, (await db.StoredSaves.SingleAsync(s => s.Id == hers)).Money);
        var operations = await db.WalletOperations.OrderBy(o => o.Id).ToListAsync();
        Assert.Equal([(WalletOperationKind.DebugCredit, 10_000L, 10_000L, "Mode debug"), (WalletOperationKind.DebugCredit, 1_000_000L, 1_010_000L, "Mode debug")],
            operations.Select(o => (o.Kind, o.Amount, o.BalanceAfter, o.Details)));
    }

    [Fact]
    public async Task ResizePark_FreeAndBounded()
    {
        await _debug.SetActiveAsync("sacha", true);
        var forest = await Forest();
        Assert.False((await _debug.ResizeParkAsync("sacha", forest, grow: false)).Ok); // déjà la plus petite taille
        for (var i = 1; i <= ParkService.MaxExpansions; i++)
            Assert.Equal(i, (await _debug.ResizeParkAsync("sacha", forest, grow: true)).Expansions);
        Assert.False((await _debug.ResizeParkAsync("sacha", forest, grow: true)).Ok); // déjà la plus grande
        Assert.Equal("Ce parc n'existe pas.", (await _debug.ResizeParkAsync("sacha", await Forest("ondine"), grow: true)).Message);

        await using var db = _db.NewContext();
        Assert.Equal(ParkService.MaxExpansions, await db.Parks.Where(p => p.Id == forest).Select(p => p.Expansions).FirstAsync());
        Assert.Equal(0, await db.Parks.Where(p => p.OwnerId == "ondine").Select(p => p.Expansions).FirstAsync());
        Assert.False(await db.WalletOperations.AnyAsync()); // gratuit, rien dans le journal
    }

    [Fact]
    public async Task ShrinkPark_LastArrivalsGoBackToTheCollection()
    {
        await _debug.SetActiveAsync("sacha", true);
        var forest = await Forest();
        await _debug.ResizeParkAsync("sacha", forest, grow: true); // 40 Pokémon
        var start = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        int[] ids;
        await using (var db = _db.NewContext())
        {
            var pokemon = Enumerable.Range(0, 25).Select(i => new BankPokemon
            {
                OwnerId = "sacha", Species = 25, SpeciesName = "Pikachu", Nickname = $"P{i}", Level = 10,
                DepositedAt = start, Data = [1],
            }).ToList();
            db.BankPokemon.AddRange(pokemon);
            await db.SaveChangesAsync();
            ids = pokemon.Select(p => p.Id).ToArray();
            // Arrivés dans l'ordre inverse de leur numéro : c'est la date d'arrivée qui compte
            db.ParkMembers.AddRange(ids.Select((id, i) => new ParkMember { BankPokemonId = id, OwnerId = "sacha", ParkId = forest, AddedAt = start.AddMinutes(-i) }));
            await db.SaveChangesAsync();
        }

        var result = await _debug.ResizeParkAsync("sacha", forest, grow: false);
        Assert.True(result.Ok);
        Assert.Contains("5 derniers arrivés", result.Message);

        await using var check = _db.NewContext();
        var kept = await check.ParkMembers.Select(m => m.BankPokemonId).ToListAsync();
        Assert.Equal(ids.Skip(5).Order(), kept.Order()); // les 5 premiers numéros sont les derniers arrivés
        Assert.Equal(25, await check.BankPokemon.CountAsync()); // toujours dans la collection
    }
}
