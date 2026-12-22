using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using PKHeX.Core;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Noms insultants sur le site (NameModerationService, onglet « Noms interdits ») : ce que voient les autres joueurs, ce qui
/// est exclu du multijoueurs, et ce que voit encore le propriétaire. Sacha est administrateur ; Sacha et Ondine sont amis
/// dans les tests qui en ont besoin.
/// </summary>
public sealed class NameModerationTests : PageTestContext
{
    private const ushort Pikachu = 25, Charmander = 4, Machoke = 67;

    public NameModerationTests()
    {
        MakeAdmin("sacha");
        SignIn("sacha", SiteRoles.Admin);
    }

    private NameModerationService Moderation => Services.GetRequiredService<NameModerationService>();
    private T Get<T>() where T : notnull => Services.GetRequiredService<T>();

    /// <summary>Noire 2 de ce dresseur : ces Pokémon en boîte, avec leur surnom (null : le nom de l'espèce).</summary>
    private async Task<int> Store(string owner, string ot, params (ushort Species, string? Nickname)[] box)
    {
        var sav = new SAV5B2W2 { OT = ot, TID16 = 12345, SID16 = (ushort)(ot.Length * 1000), PlayedHours = 10, Money = 5_000 };
        for (var i = 0; i < box.Length; i++)
        {
            var pk = SaveSessionTests.CreatePk5(box[i].Species, 30, ot, i);
            pk.OriginalTrainerName = ot;
            if (box[i].Nickname is { } nickname)
            {
                pk.Nickname = nickname;
                pk.IsNicknamed = true;
            }
            pk.RefreshChecksum();
            sav.SetBoxSlotAtIndex(pk, 0, i);
        }
        var result = await StoredSaves.AddAsync(owner, $"{ot}.sav", sav.Write().ToArray());
        Assert.True(result.Ok, result.Message);
        return (await StoredSaves.ListAsync(owner)).Single(s => s.TrainerName == ot).Id;
    }

    /// <summary>Ondine a un Pikachu « Connard » et un Salamèche sans surnom.</summary>
    private Task<int> StoreOndine() => Store("ondine", "Ondine", (Pikachu, "Connard"), (Charmander, null));

    private int BankId(string owner, ushort species)
    {
        using var db = Db.NewContext();
        return db.BankPokemon.Single(p => p.OwnerId == owner && p.Species == species).Id;
    }

    // ---------- Vu par les autres joueurs ----------

    [Fact]
    public async Task Collection_HidesThePokemonFromVisitors_NotFromItsOwner()
    {
        await StoreOndine();
        var bank = Get<BankService>();
        var visitor = new CollectionFilter(ForVisitor: true);
        Assert.Equal(2, await bank.CountAsync("ondine"));
        Assert.Equal(1, await bank.CountAsync("ondine", filter: visitor));
        Assert.Equal([Charmander], (await bank.GetRangeAsync("ondine", null, 0, 10, visitor)).Select(p => p.Species));
        Assert.Equal([Charmander], (await bank.GetGroupsAsync("ondine", null, visitor)).Select(g => g.Key.Species));

        var card = (await bank.GetAsync("ondine", BankId("ondine", Pikachu)))!;
        var view = BankService.Describe(Get<PokemonInfo>(), card)!;
        var own = Render<PokemonCard>(p => p.Add(x => x.Pokemon, view));
        Assert.Equal(NameFilter.HiddenNicknameMessage, own.Find(".pokemon-name-problem").TextContent);
        var page = Render<Collection>(p => p.Add(x => x.Pseudo, "ondine"));
        page.WaitForAssertion(() => Assert.Equal("1", page.Find(".page-header .badge").TextContent.Trim()));
    }

    [Fact]
    public async Task Park_And_LivingDex_LeaveThePokemonOut_ForVisitors()
    {
        var save = await StoreOndine();
        var parks = Get<ParkService>();
        var park = (await parks.ListParksAsync("ondine"))[0].Id;
        Assert.True((await parks.SetAsync("ondine", park, [BankId("ondine", Pikachu), BankId("ondine", Charmander)])).Ok);
        Assert.Equal(2, (await parks.ListAsync("ondine", park)).Count);
        Assert.Equal([Charmander], (await parks.ListAsync("ondine", park, forVisitor: true)).Select(p => p.Species));

        var dexes = Get<LivingDexService>();
        var dex = await dexes.CreateAsync("ondine", save, LivingDexGame.Black2);
        Assert.True(dex.Ok, dex.Message);
        Assert.Equal(2, (await dexes.ListAsync("ondine")).Single().Owned);
        Assert.Equal(1, (await dexes.ListAsync("ondine", forVisitor: true)).Single().Owned);
        var view = (await dexes.GetAsync("ondine", (await dexes.ListAsync("ondine")).Single().Id, forVisitor: true))!;
        Assert.Equal([Charmander], view.Entries.Where(e => e.Owned).Select(e => e.Species));
    }

    [Fact]
    public async Task GlobalLivingDex_LeavesThePokemonOut_AndHidesABlockedGroup()
    {
        using (var db = Db.NewContext())
        {
            var group = new StorageGroup { OwnerId = "ondine", Name = "Connards", CreatedAt = DateTime.UtcNow };
            db.StorageGroups.Add(group);
            var pk = SaveSessionTests.CreatePk5(Pikachu, 10, "ondine", 1);
            pk.Nickname = "Connard";
            pk.IsNicknamed = true;
            db.BankPokemon.Add(BankService.CreateEntry(Get<PokemonInfo>(), pk, "ondine", DateTime.UtcNow));
            db.SaveChanges();
        }
        AddToBank("ondine", Charmander);
        var dexes = Get<LivingDexService>();
        Assert.True((await dexes.CreateGlobalAsync("ondine")).Ok);
        Assert.Equal(2, (await dexes.ListAsync("ondine")).Single().Owned);
        var seen = Assert.Single(await dexes.ListAsync("ondine", forVisitor: true));
        Assert.Equal(1, seen.Owned);

        // Le living dex passe sur le groupe au nom insultant : les autres ne le voient plus du tout.
        Assert.True((await dexes.ChangeGlobalGroupAsync("ondine", seen.Id, Rows<StorageGroup>().Single().Id)).Ok);
        Assert.Single(await dexes.ListAsync("ondine"));
        Assert.Empty(await dexes.ListAsync("ondine", forVisitor: true));
        Assert.Null(await dexes.GetAsync("ondine", seen.Id, forVisitor: true));
        Assert.NotNull(await dexes.GetAsync("ondine", seen.Id));
    }

    [Fact]
    public async Task SaveOfAnInsultingTrainer_IsHiddenEverywhere_FromVisitors()
    {
        var save = await Store("ondine", "Connard", (Charmander, null));
        Assert.True((await StoredSaves.ListAsync("ondine")).Single().NameHidden);
        Assert.Equal(0, await Get<BankService>().CountAsync("ondine", filter: new(ForVisitor: true))); // dresseur d'origine insultant
        var dexes = Get<LivingDexService>();
        var completions = Get<CompletionService>();
        Assert.True((await dexes.CreateAsync("ondine", save, LivingDexGame.Black2)).Ok);
        Assert.True((await completions.CreateAsync("ondine", save, LivingDexGame.Black2)).Ok);
        Assert.Empty(await dexes.ListAsync("ondine", forVisitor: true));
        Assert.Empty(await completions.ListAsync("ondine", forVisitor: true));
        var completion = Assert.Single(await completions.ListAsync("ondine"));
        Assert.Null(await completions.GetAsync("ondine", completion.Id, forVisitor: true));
        Assert.NotNull(await completions.GetAsync("ondine", completion.Id));

        var inventory = Get<InventoryService>();
        Assert.Equal(5_000, (await inventory.MoneyAsync("ondine")).Money);
        Assert.Empty((await inventory.MoneyAsync("ondine", forVisitor: true)).Saves);
        Assert.Single(await inventory.ListItemSourcesAsync("ondine"));
        Assert.Empty(await inventory.ListItemSourcesAsync("ondine", forVisitor: true));

        var page = RenderAs<Saves>("ondine");
        page.WaitForText("Le nom du dresseur n'est pas permis");
    }

    // ---------- Multijoueurs ----------

    [Fact]
    public async Task Trades_LeaveItOut_BetweenPlayers_NotBetweenOnesOwnSaves()
    {
        await MakeFriends("sacha", "ondine");
        var ondine = await StoreOndine();
        var sacha = await Store("sacha", "Sacha", (Machoke, null));
        var trades = Get<TradeService>();
        Assert.Single(await trades.SavePairsAsync("sacha", "ondine"));
        var offered = Assert.Single(await trades.CandidatesAsync("ondine", ondine, "sacha", sacha));
        Assert.Equal(Charmander, offered.Species);

        // Choix trafiqué : le Pokémon insultant est refusé à l'échange, et sa fiche n'est pas donnée.
        var second = await Store("ondine", "Misty", (Machoke, null));
        var own = await trades.CandidatesAsync("ondine", ondine, "ondine", second); // échange interne : permis
        var insulting = own.Single(c => c.Species == Pikachu);
        Assert.Null(await trades.CardAsync("ondine", ondine, "sacha", sacha, insulting));
        Assert.NotNull(await trades.CardAsync("ondine", ondine, "ondine", second, insulting));
        var machoke = Assert.Single(await trades.CandidatesAsync("sacha", sacha, "ondine", ondine));
        var outcome = await trades.ExecuteAsync(new("ondine", ondine, insulting), new("sacha", sacha, machoke));
        Assert.Equal(TradeOutcome.Failed("Le nom d'un des deux Pokémon, ou de son dresseur, n'est pas permis en multijoueurs : choisis-en un autre."), outcome);
    }

    [Fact]
    public async Task SaveOfAnInsultingTrainer_IsNotOffered_InTradesNorBattles()
    {
        await MakeFriends("sacha", "ondine");
        var ondine = await Store("ondine", "Connard", (Charmander, null));
        var sacha = await Store("sacha", "Sacha", (Machoke, null));
        var trades = Get<TradeService>();
        Assert.Empty(await trades.SavePairsAsync("sacha", "ondine"));
        Assert.Empty(await trades.SavePairsAsync("ondine", "sacha"));
        Assert.Empty(await trades.PublicSavesAsync("ondine"));
        Assert.Single(await trades.PublicSavesAsync("sacha"));
        Assert.Null(await trades.PublicPairAsync("sacha", sacha, "ondine", ondine));
        Assert.Empty(await trades.CandidatesAsync("ondine", ondine, "sacha", sacha));
        Assert.Empty(await Get<BattleService>().SavePairsAsync("sacha", "ondine"));
        Assert.Empty(await Get<BattleService>().CandidatesAsync("ondine", ondine));
    }

    [Fact]
    public async Task Battles_And_HideSeek_LeaveItOut()
    {
        var save = await StoreOndine();
        var battles = Get<BattleService>();
        var candidate = Assert.Single(await battles.CandidatesAsync("ondine", save));
        Assert.Equal(Charmander, candidate.Species);
        var team = await battles.TeamAsync("ondine", save, "ondine", [candidate]); // un seul Pokémon permis : équipe d'un
        Assert.Null(team.Error);
        Assert.Single(team.Team!.Team);

        var alone = await Store("ondine", "Misty", (Pikachu, "Connard"));
        Assert.Equal(new BattleTeamResult(null, 0, BattleService.NoPokemonMessage), await battles.TeamAsync("ondine", alone, "ondine", []));

        var ondine = new HideSeekParty("ondine", "ondine");
        var pool = await Get<HideSeekService>().PoolAsync(new HideSeekSettings(), ondine, [ondine], _ => true);
        Assert.Equal([Charmander], pool.Select(p => p.Species));
    }

    [Fact]
    public async Task Gts_RefusesIt_ToDeposit_AndToGive()
    {
        await StoreOndine();
        var gts = Get<GtsService>();
        const string refused = "Son nom, ou celui de son dresseur, n'est pas permis en multijoueurs.";
        var insulting = BankId("ondine", Pikachu);
        Assert.Equal(new GtsResult(false, refused), await gts.DepositAsync("ondine", insulting, [new GtsWanted(Machoke)]));

        // Sacha demande un Pikachu : celui d'Ondine répond à la demande, mais il est grisé et refusé.
        var machoke = AddToBank("sacha", Machoke)[0];
        Assert.True((await gts.DepositAsync("sacha", machoke, [new GtsWanted(Pikachu)])).Ok);
        var offer = Assert.Single(await gts.SearchAsync("ondine", new GtsWanted(null), onlyOwned: false));
        Assert.False(offer.Owned);
        Assert.Equal(refused, Assert.Single(await gts.CandidatesAsync("ondine", offer.Id)).Problem);
        Assert.Equal(new GtsResult(false, refused), await gts.AcceptAsync("ondine", offer.Id, insulting));
    }

    // ---------- Règles de l'administration ----------

    [Fact]
    public async Task AddingAWord_HidesPokemon_ImposesAPseudo_AndEndsGtsOffers_AllowingItBringsThePokemonBack()
    {
        await Store("ondine", "Ondine", (Charmander, "Patate"));
        var machoke = AddToBank("ondine", Machoke)[0];
        using (var db = Db.NewContext())
            db.BankPokemon.Where(p => p.Id == machoke).ExecuteUpdate(u => u.SetProperty(p => p.Nickname, "Patate"));
        var gts = Get<GtsService>();
        var kadabra = await Store("pierre", "Patate", (64, null));
        Assert.True((await gts.DepositAsync("pierre", BankId("pierre", 64), [new GtsWanted(Machoke)])).Ok);
        Assert.NotEqual(0, kadabra);
        UpdateUser("ondine", u => (u.UserName, u.NormalizedUserName) = ("Patate 1", "PATATE 1"));

        var preview = await Moderation.PreviewAsync("sacha", NameRuleKind.Word, " patate ");
        Assert.Null(preview.Error);
        Assert.Equal(["Patate 1"], preview.Pseudos);
        Assert.Equal(2, preview.Pokemon);
        Assert.Empty(Rows<NameRule>()); // rien d'écrit par l'aperçu

        Assert.Equal(new AdminResult(true, "« patate » est interdit."), await Moderation.AddAsync("sacha", NameRuleKind.Word, " patate "));
        Assert.All(Rows<BankPokemon>(), p => Assert.True(p.NameHidden));
        Assert.True(Get<AccountRestrictions>().MustChangePseudo("ondine"));
        Assert.Equal("@ondine", Rows<ApplicationUser>().Single(u => u.Id == "ondine").UserName);
        Assert.Equal(new ImposedPseudo("Patate 1", NameModerationService.PseudoReason, BySite: true), await Get<ModerationService>().ImposedPseudoAsync("ondine"));
        var returned = Assert.Single(Rows<GtsPokemon>());
        Assert.Equal((GtsStatus.Cancelled, (int?)null), (returned.Status, returned.StoredSaveId));
        Assert.Equal("Son nom ou celui de son dresseur n'est pas permis en multijoueurs : ton offre est retirée, Kadabra te revient.", returned.Note);
        var journal = await Get<ModerationService>().JournalAsync("sacha");
        Assert.Equal(["Pseudo imposé", "Mot interdit : patate"], journal.Select(AdminJournal.ActionText));
        Assert.Equal([("Le site", "Patate 1"), ("sacha", "—")], journal.Select(e => (e.Actor, AdminJournal.TargetText(e))));

        // Permis ensuite : la règle est remplacée, les Pokémon reviennent ; le pseudo reste à changer.
        Assert.Equal(new AdminResult(true, "« Patate » est permis."), await Moderation.AddAsync("sacha", NameRuleKind.Allowed, "Patate"));
        Assert.Equal(NameRuleKind.Allowed, Assert.Single(Rows<NameRule>()).Kind);
        Assert.All(Rows<BankPokemon>(), p => Assert.False(p.NameHidden));
        Assert.True(Get<AccountRestrictions>().MustChangePseudo("ondine"));

        // L'ancien pseudo reste refusé, au nom du site : aucun administrateur ne l'a demandé.
        var ondine = Rows<ApplicationUser>().Single(u => u.Id == "ondine");
        Assert.Equal("Choisis un pseudo différent de celui que le site t'a demandé de changer.",
            (await Get<AccountService>().ChoosePseudoAsync(ondine, "Patate 1")).Message);
    }

    [Fact]
    public async Task Rules_AreRefused_TooShort_TooLong_Unknown_OrByAPlayer()
    {
        Assert.Equal(new AdminResult(false, AdminService.NotAdminMessage), await Moderation.AddAsync("ondine", NameRuleKind.Word, "patate"));
        Assert.Equal(new AdminResult(false, AdminService.NotAdminMessage), await Moderation.RemoveAsync("ondine", 1));
        Assert.Equal(AdminService.NotAdminMessage, (await Moderation.PreviewAsync("ondine", NameRuleKind.Word, "patate")).Error);
        Assert.Null(await Moderation.OverviewAsync("ondine"));
        Assert.Equal("Écris un mot ou un nom de 40 caractères au plus.", (await Moderation.AddAsync("sacha", NameRuleKind.Word, "  ")).Message);
        Assert.Equal("Écris un mot ou un nom de 40 caractères au plus.", (await Moderation.AddAsync("sacha", NameRuleKind.Allowed, new string('a', 41))).Message);
        Assert.Equal("Ce mot est trop court : 2 lettres au moins.", (await Moderation.AddAsync("sacha", NameRuleKind.Word, "a...")).Message);
        Assert.Equal("Ce mot est trop court pour être interdit au milieu d'un nom : 4 lettres au moins.",
            (await Moderation.PreviewAsync("sacha", NameRuleKind.Anywhere, "abc")).Error);
        Assert.Equal("Règle inconnue.", (await Moderation.AddAsync("sacha", (NameRuleKind)9, "patate")).Message);
        Assert.Equal("Cette règle n'existe plus.", (await Moderation.RemoveAsync("sacha", 12)).Message);
        Assert.Empty(Rows<NameRule>());
        Assert.Empty(Rows<AdminAction>());
    }

    [Fact]
    public async Task Startup_AppliesTheListToWhatIsAlreadyStored()
    {
        await StoreOndine();
        UpdateUser("pierre", u => (u.UserName, u.NormalizedUserName) = ("GrosConnard", "GROSCONNARD"));
        using (var db = Db.NewContext())
        {
            db.BankPokemon.ExecuteUpdate(u => u.SetProperty(p => p.NameHidden, false)); // comme juste après la migration
            db.NameRules.Add(new NameRule { Kind = NameRuleKind.Word, Text = "Salamèche2", Key = "salameche2" });
            db.SaveChanges();
        }
        await Moderation.ApplyAsync();
        Assert.Equal([Pikachu], Rows<BankPokemon>().Where(p => p.NameHidden).Select(p => p.Species));
        Assert.True(Get<AccountRestrictions>().MustChangePseudo("pierre"));
        Assert.False(Get<AccountRestrictions>().MustChangePseudo("sacha"));
        Assert.Equal("Salamèche2", Get<NameFilter>().Match("salameche2")); // règles de la base chargées
        await Moderation.ApplyAsync(); // démarrage suivant : rien de plus au journal
        Assert.Single(Rows<AdminAction>());
    }

    [Fact]
    public async Task GroupNameWithAnInvalidCharacter_BreaksNeitherTheAdminTab_NorThePlayersPages()
    {
        await StoreOndine();
        var groups = Get<StorageGroupService>();
        foreach (var name in new[] { "Équipe\uFFFE", "Connard\uFFFE" })
        {
            var created = await groups.CreateAsync("ondine", name);
            Assert.True(created.Ok, created.Message);
        }

        Services.GetRequiredService<NavigationManager>().NavigateTo("administration?onglet=noms-interdits");
        var admin = Render<Admin>();
        admin.WaitForText("Noms bloqués sur le site");
        Assert.Equal(2, admin.FindAll(".blocked-name").Count); // le Pikachu et le second groupe
        var collection = Render<Collection>(p => p.Add(x => x.Pseudo, "ondine"));
        collection.WaitForAssertion(() => Assert.Equal("1", collection.Find(".page-header .badge").TextContent.Trim()));
    }

    [Fact]
    public async Task ParkVisitor_CannotOpenTheCardOfAHiddenPokemon_ByItsNumber()
    {
        await StoreOndine();
        var parks = Get<ParkService>();
        var (hidden, shown) = (BankId("ondine", Pikachu), BankId("ondine", Charmander));
        Assert.True((await parks.SetAsync("ondine", (await parks.ListParksAsync("ondine"))[0].Id, [hidden, shown])).Ok);

        var visit = Render<Components.Pages.Park>(p => p.Add(x => x.Pseudo, "ondine"));
        visit.WaitForAssertion(() => Assert.Contains(JSInterop.Invocations, i => i.Identifier == "setPokemon")); // parc démarré
        await visit.Instance.OnPokemonClicked(hidden); // numéro envoyé par un navigateur modifié
        Assert.Empty(visit.FindComponents<PokemonCard>());
        await visit.Instance.OnPokemonClicked(shown);
        visit.WaitForAssertion(() => Assert.Single(visit.FindComponents<PokemonCard>()));

        var own = RenderAs<Components.Pages.Park>("ondine");
        await own.Instance.OnPokemonClicked(hidden); // son propriétaire, lui, le voit
        own.WaitForAssertion(() => Assert.Single(own.FindComponents<PokemonCard>()));
    }

    [Fact]
    public async Task AdminTab_ConfirmsAWord_ListsBlockedNames_AndAllowsOne()
    {
        await StoreOndine();
        Services.GetRequiredService<NavigationManager>().NavigateTo("administration?onglet=noms-interdits");
        var page = Render<Admin>();
        page.WaitForText("Noms bloqués sur le site");
        var row = Assert.Single(page.FindAll(".blocked-name"));
        Assert.Contains("Connard", row.TextContent);
        Assert.Contains("1 Pokémon · ondine", PageTestExtensions.Normalize(row.TextContent));
        await page.Click("Permettre");
        page.WaitForText("« Connard » est permis.");
        Assert.Empty(page.FindAll(".blocked-name"));
        Assert.Contains("nom permis", page.Find(".name-rule").TextContent);
        await page.Click("Retirer");
        page.WaitForText("La règle « Connard » est retirée.");
        Assert.Single(page.FindAll(".blocked-name"));

        await page.InputOn("#name-rule-text", "Salamèche"); // nom d'espèce : rien de plus ne serait caché
        await page.InputOn("#name-rule-text", "ondine");
        await page.InvokeAsync(() => page.Find("#admin-names form").SubmitAsync());
        page.WaitForText("Ces joueurs devront changer de pseudo, sans retour possible : ondine.");
        Assert.Contains("cacherait 1 Pokémon de plus", page.Text()); // le Salamèche du dresseur Ondine
        await page.Click("Annuler");
        Assert.Empty(page.FindAll(".name-rule-confirmation"));
        await page.InvokeAsync(() => page.Find("#admin-names form").SubmitAsync());
        await page.Click("Interdire");
        page.WaitForText("« ondine » est interdit.");
        Assert.True(Get<AccountRestrictions>().MustChangePseudo("ondine"));
    }
}
