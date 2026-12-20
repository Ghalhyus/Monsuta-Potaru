using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Groupes du stockage interne (« Mes groupes ») : création, nom, suppression (Pokémon rendus à « Stockage interne »,
/// living dex supprimé), déplacement des Pokémon, et leurs effets sur « Transfert », la GTS, la collection et les
/// living dex globaux.
/// </summary>
public sealed class StorageGroupServiceTests : IDisposable
{
    private readonly TestDatabase _db = new("sacha", "ondine");
    private readonly StorageGroupService _groups;
    private readonly LivingDexService _dex;

    public StorageGroupServiceTests()
    {
        _groups = _db.Groups();
        _dex = new LivingDexService(_db.Factory, NullLogger<LivingDexService>.Instance);
    }

    public void Dispose() => _db.Dispose();

    /// <summary>Pokémon déposé au stockage interne, dans ce groupe (PID propre à chacun) ; son numéro en base.</summary>
    private async Task<int> Deposit(string owner, ushort species, int index, int? groupId = null, bool shiny = false)
    {
        var pk = SaveSessionTests.CreatePk5(species, 10, owner, index);
        if (shiny)
            pk.SetShiny();
        pk.RefreshChecksum();
        await using var db = _db.NewContext();
        var entry = BankService.CreateEntry(new PokemonInfo(), pk, owner, DateTime.UtcNow);
        entry.StorageGroupId = groupId;
        db.BankPokemon.Add(entry);
        await db.SaveChangesAsync();
        return entry.Id;
    }

    private async Task<int> Create(string owner, string name)
    {
        var result = await _groups.CreateAsync(owner, name);
        Assert.True(result.Ok, result.Message);
        return result.Id!.Value;
    }

    private int? GroupOf(int pokemonId)
    {
        using var db = _db.NewContext();
        return db.BankPokemon.Single(p => p.Id == pokemonId).StorageGroupId;
    }

    [Fact]
    public async Task List_StartsWithTheDefaultGroup_ThenByName_WithTheirCounts()
    {
        Assert.Equal([new StorageGroupInfo(null, "Stockage interne", 0, [])], await _groups.ListAsync("sacha"), new InfoComparer());

        var shiny = await Create("sacha", "Chromatiques");
        var dex = await Create("sacha", "à classer"); // la casse et les accents ne changent pas l'ordre
        await Create("ondine", "Les miens"); // pas à Sacha
        await Deposit("sacha", 1, 0);
        await Deposit("sacha", 4, 1, shiny);
        await Deposit("sacha", 7, 2, shiny);

        var list = await _groups.ListAsync("sacha");
        Assert.Equal(["Stockage interne", "à classer", "Chromatiques"], list.Select(g => g.Name));
        Assert.Equal([1, 0, 2], list.Select(g => g.Count));
        Assert.Equal([null, dex, shiny], list.Select(g => g.Id));
        Assert.Equal(["", $"groupe-{dex}", $"groupe-{shiny}"], list.Select(g => g.Key));
        Assert.True(list[0].IsDefault);
    }

    [Theory]
    [InlineData("", "Donne un nom au groupe.")]
    [InlineData("   ", "Donne un nom au groupe.")]
    [InlineData("stockage INTERNE", "« Stockage interne » est le nom du groupe par défaut : choisis-en un autre.")]
    [InlineData("chromatiques", "Tu as déjà un groupe « chromatiques ».")]
    [InlineData("12345678901234567890123456789012345678901", "Le nom d'un groupe a 40 caractères au plus.")]
    public async Task Create_RefusesABadName(string name, string message)
    {
        await Create("sacha", "Chromatiques");
        Assert.Equal(new StorageGroupResult(false, message), await _groups.CreateAsync("sacha", name));
        Assert.Equal(2, (await _groups.ListAsync("sacha")).Count);
    }

    [Fact]
    public async Task Create_TrimsTheName_AndAnotherAccountMayUseIt()
    {
        var result = await _groups.CreateAsync("sacha", "  Légendaires ");
        Assert.Equal((true, "Groupe « Légendaires » créé."), (result.Ok, result.Message));
        Assert.True((await _groups.CreateAsync("ondine", "Légendaires")).Ok);
        Assert.Equal("Légendaires", (await _groups.ListAsync("sacha"))[1].Name);
    }

    [Fact]
    public async Task Create_StopsAtTheMaximum()
    {
        await using (var db = _db.NewContext())
        {
            db.StorageGroups.AddRange(Enumerable.Range(0, StorageGroupService.MaxGroups)
                .Select(i => new StorageGroup { OwnerId = "sacha", Name = $"Groupe {i}", CreatedAt = DateTime.UtcNow }));
            await db.SaveChangesAsync();
        }
        Assert.Equal("Tu as déjà 100 groupes : supprimes-en un pour en créer un autre.", (await _groups.CreateAsync("sacha", "Encore")).Message);
        Assert.True((await _groups.CreateAsync("ondine", "Encore")).Ok);
    }

    [Fact]
    public async Task Rename_ChangesTheName_OnlyForItsOwner()
    {
        var id = await Create("sacha", "Chromas");
        await Create("sacha", "Légendaires");

        Assert.Equal(new StorageGroupResult(true, "Groupe « Chromas » renommé en « Chromatiques ».", id), await _groups.RenameAsync("sacha", id, " Chromatiques "));
        Assert.Equal("Tu as déjà un groupe « légendaires ».", (await _groups.RenameAsync("sacha", id, "légendaires")).Message);
        Assert.Equal(StorageGroupService.MissingGroupMessage, (await _groups.RenameAsync("ondine", id, "À moi")).Message);
        Assert.True((await _groups.RenameAsync("sacha", id, "chromatiques")).Ok); // sa propre casse
        Assert.Equal(["Stockage interne", "chromatiques", "Légendaires"], (await _groups.ListAsync("sacha")).Select(g => g.Name));
    }

    [Fact]
    public async Task Delete_ReturnsItsPokemonToTheDefaultGroup_AndDeletesItsLivingDex()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var kept = await Create("sacha", "Gardés");
        var first = await Deposit("sacha", 1, 0, shiny, shiny: true);
        var second = await Deposit("sacha", 4, 1, shiny, shiny: true);
        var other = await Deposit("sacha", 7, 2, kept);
        Assert.True((await _dex.CreateGlobalAsync("sacha", shiny: true, groupId: shiny)).Ok);

        Assert.Equal(StorageGroupService.MissingGroupMessage, (await _groups.DeleteAsync("ondine", shiny)).Message);
        var result = await _groups.DeleteAsync("sacha", shiny);

        Assert.Equal((true, "Groupe « Chromatiques » supprimé. Ses 2 Pokémon sont dans « Stockage interne ». Son living dex a été supprimé."),
            (result.Ok, result.Message));
        Assert.Equal((null, null, kept), (GroupOf(first), GroupOf(second), GroupOf(other)));
        Assert.Empty(await _dex.ListAsync("sacha"));
        Assert.Equal(["Stockage interne", "Gardés"], (await _groups.ListAsync("sacha")).Select(g => g.Name));
        Assert.Equal("Groupe « Gardés » supprimé. Son Pokémon est dans « Stockage interne ».", (await _groups.DeleteAsync("sacha", kept)).Message);
    }

    [Fact]
    public async Task Move_ChangesTheGroup_AllOrNothing()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var ondines = await Create("ondine", "Les miens");
        var a = await Deposit("sacha", 1, 0);
        var b = await Deposit("sacha", 4, 1);
        var hers = await Deposit("ondine", 7, 0);

        Assert.Equal(new StorageGroupResult(true, "2 Pokémon déplacés dans « Chromatiques »."), await _groups.MoveAsync("sacha", [a, b], shiny));
        Assert.Equal((shiny, shiny), (GroupOf(a), GroupOf(b)));

        // Un Pokémon d'un autre compte, ou le groupe d'un autre compte : rien ne bouge.
        Assert.False((await _groups.MoveAsync("sacha", [a, hers], null)).Ok);
        Assert.Equal((shiny, (int?)null), (GroupOf(a), GroupOf(hers)));
        Assert.Equal(StorageGroupService.MissingTargetMessage, (await _groups.MoveAsync("sacha", [a], ondines)).Message);
        Assert.Equal(shiny, GroupOf(a));

        Assert.Equal("1 Pokémon déplacé dans « Stockage interne ».", (await _groups.MoveAsync("sacha", [a], null)).Message);
        Assert.Null(GroupOf(a));
        Assert.Equal("Choisis d'abord les Pokémon à déplacer.", (await _groups.MoveAsync("sacha", [], null)).Message);

        // Plusieurs groupes d'arrivée d'un coup ; si l'un d'eux n'existe pas, les autres déplacements n'ont pas lieu non plus.
        static PendingMove Move(int id, int? group) => new(new BankPokemon { Id = id }, group);
        Assert.Equal(StorageGroupService.MissingTargetMessage, (await _groups.MoveAsync("sacha", [Move(a, shiny), Move(b, ondines)])).Message);
        Assert.Equal((null, shiny), (GroupOf(a), GroupOf(b)));
        Assert.Equal("2 Pokémon déplacés.", (await _groups.MoveAsync("sacha", [Move(a, shiny), Move(b, null)])).Message);
        Assert.Equal((shiny, null), (GroupOf(a), GroupOf(b)));
    }

    [Fact]
    public async Task Move_NeverTouchesAPokemonOfAStoredSave()
    {
        var shiny = await Create("sacha", "Chromatiques");
        await _db.StoredSaves().AddAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save());
        await using var db = _db.NewContext();
        var inSave = await db.BankPokemon.Where(p => p.OwnerId == "sacha" && p.StoredSaveId != null).Select(p => p.Id).FirstAsync();

        Assert.Equal(StorageGroupService.MissingPokemonMessage,
            (await _groups.MoveAsync("sacha", [inSave], shiny)).Message);
        Assert.Null(GroupOf(inSave));
    }

    [Fact]
    public void Keys_TellGroupsFromSaves()
    {
        Assert.Equal(("", "groupe-12"), (StorageGroupService.KeyOf(null), StorageGroupService.KeyOf(12)));
        Assert.Equal(12, StorageGroupService.ParseKey("groupe-12"));
        Assert.Null(StorageGroupService.ParseKey("12")); // une sauvegarde
        Assert.Null(StorageGroupService.ParseKey(""));
        Assert.Null(StorageGroupService.ParseKey("groupe-"));
        Assert.Null(StorageGroupService.ParseKey(null));
    }

    // ---------- Collection ----------

    [Fact]
    public async Task CollectionFilter_KeepsOneGroup()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var inDefault = await Deposit("sacha", 1, 0);
        var inShiny = await Deposit("sacha", 4, 1, shiny);
        var bank = _db.Bank();

        Assert.Equal([inDefault], (await bank.GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Bank)).Select(p => p.Id));
        var shown = await bank.GetRangeAsync("sacha", null, 0, 10, CollectionFilter.Storage(shiny));
        Assert.Equal([(inShiny, (int?)shiny)], shown.Select(p => (p.Id, p.StorageGroupId)));
        Assert.Equal(2, await bank.CountAsync("sacha", filter: CollectionFilter.All));
        Assert.Equal([inShiny], (await bank.ListAsync("sacha", groupId: shiny)).Select(p => p.Id));
    }

    // ---------- Transfert ----------

    [Fact]
    public async Task Commit_PutsEachDepositInItsGroup()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var session = await _db.OpenStoredAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save());
        Assert.True(session.TryDeposit(0, 0, shiny, out var error), error);
        Assert.True(session.TryDeposit(0, 1, out error), error);

        await _db.Bank().CommitAsync("sacha", session);

        await using var db = _db.NewContext();
        var stored = await db.BankPokemon.Where(p => p.OwnerId == "sacha" && p.StoredSaveId == null)
            .OrderBy(p => p.Species).Select(p => new { p.Species, p.StorageGroupId }).ToListAsync();
        Assert.Equal([(25, (int?)shiny), (133, null)], stored.Select(p => ((int)p.Species, p.StorageGroupId)));
    }

    [Fact]
    public async Task Commit_RefusesAGroupDeletedMeanwhile()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var session = await _db.OpenStoredAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save());
        Assert.True(session.TryDeposit(0, 0, shiny, out var error), error);
        await _groups.DeleteAsync("sacha", shiny);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));
        Assert.Equal("Un des groupes où vont tes dépôts a été supprimé. Annule ces dépôts et recommence.", refused.Message);
        await using var db = _db.NewContext();
        Assert.False(await db.BankPokemon.AnyAsync(p => p.OwnerId == "sacha" && p.StoredSaveId == null));
    }

    [Fact]
    public async Task Commit_RefusesTheGroupOfAnotherAccount()
    {
        var hers = await Create("ondine", "Les miens");
        var session = await _db.OpenStoredAsync("sacha", "noir2.sav", SaveSessionTests.CreateBw2Save());
        Assert.True(session.TryDeposit(0, 0, hers, out var error), error);
        await Assert.ThrowsAsync<InvalidOperationException>(() => _db.Bank().CommitAsync("sacha", session));
    }

    // ---------- Living dex globaux ----------

    [Fact]
    public async Task Global_CountsOnlyItsGroup()
    {
        var dexGroup = await Create("sacha", "Living dex");
        await Deposit("sacha", 1, 0); // « Stockage interne » : ne compte pas
        var inGroup = await Deposit("sacha", 4, 1, dexGroup);
        var created = await _dex.CreateGlobalAsync("sacha", groupId: dexGroup);
        Assert.True(created.Ok, created.Message);

        var view = (await _dex.GetAsync("sacha", created.Id!.Value))!;
        Assert.Equal((1, "Living dex", "Living dex", dexGroup, "Living dex"), (view.Owned, view.SaveLabel, view.PublicSaveLabel, view.StorageGroupId, view.StorageGroupName));
        Assert.Equal((inGroup, "Living dex"), (view.Entries.Single(e => e.Species == 4).BankId, view.Entries.Single(e => e.Species == 4).Location));
        Assert.Equal(("Living dex", 1), ((await _dex.ListAsync("sacha")).Single().SaveLabel, (await _dex.ListAsync("sacha")).Single().Owned));
        Assert.Equal(1, (await _dex.ProgressAsync("sacha")).Single().Modes.Single(m => m.Mode == LivingDexMode.National).Owned);
        Assert.Equal([LivingDexGame.Global], (await _groups.ListAsync("sacha")).Single(g => g.Id == dexGroup).LivingDexes);
    }

    [Fact]
    public async Task Global_OneLivingDexPerGroup()
    {
        var shiny = await Create("sacha", "Chromatiques");
        var hers = await Create("ondine", "Les miens");
        Assert.True((await _dex.CreateGlobalAsync("sacha")).Ok); // sur « Stockage interne »

        Assert.Equal(new LivingDexResult(false, "Ce groupe sert déjà à un living dex : choisis-en un autre."),
            await _dex.CreateGlobalAsync("sacha", shiny: true));
        Assert.Equal(StorageGroupService.MissingGroupMessage, (await _dex.CreateGlobalAsync("sacha", shiny: true, groupId: hers)).Message);
        var created = await _dex.CreateGlobalAsync("sacha", shiny: true, groupId: shiny);
        Assert.True(created.Ok, created.Message);
        Assert.Equal("Chromatiques, chromatiques", (await _dex.GetAsync("sacha", created.Id!.Value))!.SaveLabel);
        Assert.True((await _dex.CreateGlobalAsync("ondine", groupId: null)).Ok); // son « Stockage interne » à elle
    }

    [Fact]
    public async Task Global_ChangesItsGroup_ToAFreeOne()
    {
        var dexGroup = await Create("sacha", "Living dex");
        var shiny = await Create("sacha", "Chromatiques");
        await Deposit("sacha", 4, 1, dexGroup);
        var global = (await _dex.CreateGlobalAsync("sacha")).Id!.Value;
        var shinyDex = (await _dex.CreateGlobalAsync("sacha", shiny: true, groupId: shiny)).Id!.Value;
        Assert.Equal(0, (await _dex.GetAsync("sacha", global))!.Owned);

        Assert.Equal(new LivingDexResult(true, "Ce living dex compte maintenant les Pokémon du groupe « Living dex ».", global),
            await _dex.ChangeGlobalGroupAsync("sacha", global, dexGroup));
        Assert.Equal((1, (int?)dexGroup), ((await _dex.GetAsync("sacha", global))!.Owned, (await _dex.GetAsync("sacha", global))!.StorageGroupId));

        Assert.Equal("Ce groupe sert déjà à un living dex : choisis-en un autre.", (await _dex.ChangeGlobalGroupAsync("sacha", global, shiny)).Message);
        Assert.Equal("Seul un living dex global compte un groupe du stockage interne.", (await _dex.ChangeGlobalGroupAsync("ondine", global, null)).Message);
        Assert.Equal(new LivingDexResult(true, "Ce living dex compte déjà ce groupe.", global), await _dex.ChangeGlobalGroupAsync("sacha", global, dexGroup));
        Assert.True((await _dex.ChangeGlobalGroupAsync("sacha", shinyDex, null)).Ok); // « Stockage interne » libéré
        Assert.Equal("Stockage interne, chromatiques", (await _dex.GetAsync("sacha", shinyDex))!.SaveLabel);
    }

    /// <summary>Compare deux groupes champ par champ (la liste des living dex comprise).</summary>
    private sealed class InfoComparer : IEqualityComparer<StorageGroupInfo>
    {
        public bool Equals(StorageGroupInfo? x, StorageGroupInfo? y) =>
            x is not null && y is not null && (x.Id, x.Name, x.Count) == (y.Id, y.Name, y.Count) && x.LivingDexes.SequenceEqual(y.LivingDexes);

        public int GetHashCode(StorageGroupInfo obj) => obj.Name.GetHashCode();
    }
}
