using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Account.Shared;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Faire respecter le règlement (ModerationService, bloc « Comptes » et onglet « Journal » de l'administration) :
/// suspension, levée, pseudo imposé, suppression, et ce qu'elles changent pour le joueur et pour les autres.
/// Sacha est administrateur ; Ondine et Pierre sont des joueurs.
/// </summary>
public sealed class ModerationTests : PageTestContext
{
    private const string Reason = "Triche à la GTS.";

    public ModerationTests()
    {
        MakeAdmin("sacha");
        SignIn("sacha", SiteRoles.Admin);
    }

    private ModerationService Moderation => Services.GetRequiredService<ModerationService>();
    private AccountRestrictions Restrictions => Services.GetRequiredService<AccountRestrictions>();

    private DateOnly InAWeek => Moderation.Today.AddDays(7);

    private ApplicationUser User(string id)
    {
        using var db = Db.NewContext();
        return db.Users.AsNoTracking().Single(u => u.Id == id);
    }

    private List<AdminAction> Journal()
    {
        using var db = Db.NewContext();
        return db.AdminActions.AsNoTracking().OrderBy(a => a.Id).ToList();
    }

    [Fact]
    public async Task Suspend_IsRefused_WithoutReason_InThePast_OnOneself_OrByAPlayer()
    {
        Assert.Equal(new AdminResult(false, ModerationService.ReasonMissingMessage), await Moderation.SuspendAsync("sacha", "ondine", InAWeek, "  "));
        Assert.Equal(new AdminResult(false, ModerationService.ReasonTooLongMessage),
            await Moderation.SuspendAsync("sacha", "ondine", InAWeek, new string('a', ModerationService.ReasonMaxLength + 1)));
        Assert.Equal(new AdminResult(false, "Choisis un jour à partir d'aujourd'hui."),
            await Moderation.SuspendAsync("sacha", "ondine", Moderation.Today.AddDays(-1), Reason));
        Assert.Equal(new AdminResult(false, ModerationService.SelfMessage), await Moderation.SuspendAsync("sacha", "sacha", InAWeek, Reason));
        Assert.Equal(new AdminResult(false, AdminService.NotAdminMessage), await Moderation.SuspendAsync("pierre", "ondine", InAWeek, Reason));
        Assert.Equal(new AdminResult(false, ModerationService.GoneMessage), await Moderation.SuspendAsync("sacha", "personne", InAWeek, Reason));
        Assert.Null(User("ondine").SuspendedUntil);
        Assert.Empty(Journal());
    }

    [Fact]
    public async Task Suspend_HidesThePlayer_EndsItsTradesAndGames_AndReturnsItsGtsOffers()
    {
        await MakeFriends("pierre", "ondine");
        var trades = Services.GetRequiredService<TradeHub>();
        var (trade, _) = trades.Request(new TradeParty("pierre", "pierre", 1, "Noire 2"), new TradeParty("ondine", "ondine", 2, "Blanche 2"));
        var chess = Services.GetRequiredService<ChessHub>();
        var (game, _) = chess.Request(new ChessParty("ondine", "ondine"), new ChessParty("pierre", "pierre"), ChessTiming.DefaultMoveSeconds);
        int offer;
        await using (var db = Db.NewContext())
        {
            var row = new GtsPokemon { OwnerId = "ondine", Status = GtsStatus.Offered, Nickname = "Kadabra", SpeciesName = "Kadabra",
                CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(7) };
            db.GtsPokemon.Add(row);
            await db.SaveChangesAsync();
            offer = row.Id;
        }
        var stamp = User("ondine").SecurityStamp;

        var result = await Moderation.SuspendAsync("sacha", "ondine", InAWeek, $"  {Reason}  ");

        Assert.Equal(new AdminResult(true, $"ondine est suspendu jusqu'au {InAWeek:dd/MM/yyyy} inclus."), result);
        var ondine = User("ondine");
        Assert.Equal(Reason, ondine.SuspensionReason);
        Assert.NotEqual(stamp, ondine.SecurityStamp); // ses autres sessions sont coupées
        Assert.Equal(InAWeek, ModerationService.LastDay(Restrictions.SuspensionOf("ondine")!));
        // Introuvable pour les autres, marqué chez ses amis, plus d'échange ni de partie.
        var players = Services.GetRequiredService<PlayerService>();
        Assert.Empty(await players.SearchAsync(null, "ondine"));
        Assert.Null(await players.FindAsync("pierre", "ondine"));
        Assert.True((await Services.GetRequiredService<FriendService>().ListAsync("pierre")).Friends.Single().Suspended);
        Assert.Equal(TradeStage.Cancelled, trade!.Stage);
        Assert.Equal(ChessStage.Cancelled, game!.Stage);
        await using (var db = Db.NewContext())
        {
            var row = await db.GtsPokemon.SingleAsync(g => g.Id == offer);
            Assert.Equal(GtsStatus.Cancelled, row.Status);
            Assert.Equal("Ton compte a été suspendu : ton offre est retirée, Kadabra te revient.", row.Note);
        }
        var noted = Assert.Single(Journal());
        Assert.Equal(("sacha", "ondine", AdminActionKind.Suspended, $"jusqu'au {InAWeek:dd/MM/yyyy} inclus", Reason),
            (noted.ActorPseudo, noted.TargetPseudo, noted.Kind, noted.Detail, noted.Reason));

        // Levée : tout revient.
        Assert.Equal(new AdminResult(true, "La suspension de ondine est levée."), await Moderation.LiftAsync("sacha", "ondine"));
        Assert.Null(Restrictions.SuspensionOf("ondine"));
        Assert.Equal(["ondine"], await players.SearchAsync(null, "ondine"));
        Assert.False((await Services.GetRequiredService<FriendService>().ListAsync("pierre")).Friends.Single().Suspended);
        Assert.Equal(new AdminResult(false, "ondine n'est pas suspendu."), await Moderation.LiftAsync("sacha", "ondine"));
        Assert.Equal(AdminActionKind.SuspensionLifted, Journal()[^1].Kind);
    }

    [Fact]
    public async Task Suspension_EndsByItself_AtMidnightAfterTheLastDay_AndADefinitiveOneNever()
    {
        await Moderation.SuspendAsync("sacha", "ondine", Moderation.Today, Reason);
        var suspension = Restrictions.SuspensionOf("ondine")!;
        Assert.Equal(Moderation.Today, ModerationService.LastDay(suspension));
        Assert.Equal(TimeSpan.Zero, ModerationService.ParisTime(suspension.Until).TimeOfDay); // minuit, heure de Paris
        Assert.False(suspension.IsDefinitive);

        await Moderation.SuspendAsync("sacha", "pierre", null, Reason);
        var ban = Restrictions.SuspensionOf("pierre")!;
        Assert.True(ban.IsDefinitive);
        Assert.Equal("définitivement", ModerationService.Describe(ban));
        Assert.Equal(DateTime.MaxValue, User("pierre").SuspendedUntil);

        // Relues de la base au démarrage (singleton neuf) ; une suspension finie n'est pas reprise.
        UpdateUser("ondine", u => u.SuspendedUntil = DateTime.UtcNow.AddMinutes(-1));
        var restarted = new AccountRestrictions(TimeProvider.System);
        await using (var db = Db.NewContext())
            await restarted.LoadAsync(db);
        Assert.Null(restarted.SuspensionOf("ondine"));
        Assert.Equal(Reason, restarted.SuspensionOf("pierre")!.Reason);
    }

    [Fact]
    public async Task SuspendedAdmin_LosesItsRights()
    {
        MakeAdmin("ondine");
        Assert.True(await Services.GetRequiredService<AdminService>().IsAdminAsync("ondine"));
        Assert.True((await Moderation.SuspendAsync("sacha", "ondine", InAWeek, Reason)).Ok);
        Assert.False(await Services.GetRequiredService<AdminService>().IsAdminAsync("ondine"));
        Assert.Equal(new AdminResult(false, AdminService.NotAdminMessage), await Moderation.SuspendAsync("ondine", "sacha", InAWeek, Reason));
        Assert.Empty(await Moderation.JournalAsync("ondine"));
    }

    [Fact]
    public async Task ImposedPseudo_HidesTheOldOne_UntilANewOneIsChosen()
    {
        Assert.Equal(new AdminResult(false, ModerationService.ReasonMissingMessage), await Moderation.RequirePseudoChangeAsync("sacha", "ondine", ""));
        Assert.Equal(new AdminResult(true, "ondine devra choisir un autre pseudo à sa prochaine page."),
            await Moderation.RequirePseudoChangeAsync("sacha", "ondine", "Pseudo grossier."));

        Assert.False(AccountService.HasPseudo(User("ondine").UserName));
        Assert.True(Restrictions.MustChangePseudo("ondine"));
        Assert.Empty(await Services.GetRequiredService<PlayerService>().SearchAsync(null, "ondine"));
        Assert.Equal(new ImposedPseudo("ondine", "Pseudo grossier.", BySite: false), await Moderation.ImposedPseudoAsync("ondine"));
        var listed = (await Services.GetRequiredService<AdminService>().ListAccountsAsync("sacha")).Single(a => a.Id == "ondine");
        Assert.Equal((null, "ondine", "ondine"), (listed.Pseudo, listed.FormerPseudo, listed.Name));
        Assert.Equal(new AdminResult(false, "Ce compte n'a pas de pseudo : il doit déjà en choisir un."),
            await Moderation.RequirePseudoChangeAsync("sacha", "ondine", "Encore."));

        // Le joueur choisit : pas l'ancien, un autre (adresse valide : Identity la revérifie).
        UpdateUser("ondine", u => (u.Email, u.NormalizedEmail) = ("ondine@kanto.fr", "ONDINE@KANTO.FR"));
        var accounts = Services.GetRequiredService<AccountService>();
        var user = (await Services.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync("ondine"))!;
        Assert.Equal("Choisis un pseudo différent de celui que l'administrateur t'a demandé de changer.", (await accounts.ChoosePseudoAsync(user, "Ondine")).Message);
        var chosen = await accounts.ChoosePseudoAsync(user, "Azuria");
        Assert.True(chosen.Ok, chosen.Message);
        Assert.False(Restrictions.MustChangePseudo("ondine"));
        Assert.Null(await Moderation.ImposedPseudoAsync("ondine"));
        Assert.Equal("Azuria", User("ondine").UserName);
    }

    [Fact]
    public async Task Delete_AsksToRetypeThePseudo_ThenErasesTheAccount_AndTheJournalForgetsItAfterAYear()
    {
        Assert.True((await Moderation.SuspendAsync("sacha", "ondine", InAWeek, Reason)).Ok);
        Assert.Equal(new AdminResult(false, "Retape « ondine » pour confirmer la suppression."),
            await Moderation.DeleteAsync("sacha", "ondine", "pierre", "Triche."));
        Assert.Equal(new AdminResult(false, ModerationService.SelfMessage), await Moderation.DeleteAsync("sacha", "sacha", "sacha", "Triche."));

        Assert.Equal(new AdminResult(true, "Le compte ondine est supprimé."), await Moderation.DeleteAsync("sacha", "ondine", " ONDINE ", "Triche."));

        await using (var db = Db.NewContext())
            Assert.False(await db.Users.AnyAsync(u => u.Id == "ondine"));
        Assert.True(Restrictions.IsDeleted("ondine"));
        Assert.Null(Restrictions.SuspensionOf("ondine"));
        var journal = await Moderation.JournalAsync("sacha");
        Assert.Equal([AdminActionKind.Deleted, AdminActionKind.Suspended], journal.Select(e => e.Kind));
        Assert.All(journal, e => Assert.Equal(("ondine", true), (e.Target, e.TargetGone)));
        Assert.All(Journal(), a => Assert.True(a.ForgetAt > DateTime.UtcNow.AddDays(ModerationService.KeepDeletedDays - 1)));

        // Un an plus tard : pseudo et motif effacés, la ligne reste.
        await using (var db = Db.NewContext())
            await db.AdminActions.ExecuteUpdateAsync(u => u.SetProperty(a => a.ForgetAt, DateTime.UtcNow.AddMinutes(-1)));
        Assert.Equal(2, await Moderation.ForgetDeletedAsync());
        Assert.All(Journal(), a => Assert.Equal((null, null, null), (a.TargetPseudo, a.Reason, a.ForgetAt)));
        Assert.Equal("compte supprimé", AdminJournal.TargetText((await Moderation.JournalAsync("sacha"))[0]));
        Assert.Equal(0, await Moderation.ForgetDeletedAsync());
    }

    [Fact]
    public async Task DeletingOwnAccount_AlsoLetsTheJournalForgetIt()
    {
        Assert.True((await Moderation.SuspendAsync("sacha", "ondine", InAWeek, Reason)).Ok);
        var user = (await Services.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync("ondine"))!;
        Assert.True((await Services.GetRequiredService<AccountService>().DeleteAccountAsync(user, password: null)).Ok);
        var row = Assert.Single(Journal());
        Assert.Null(row.TargetId);
        Assert.NotNull(row.ForgetAt);
    }

    [Fact]
    public async Task RoleChanges_AreInTheJournal()
    {
        var admin = Services.GetRequiredService<AdminService>();
        Assert.True((await admin.SetAdminAsync("sacha", "ondine", true)).Ok);
        Assert.True((await admin.SetAdminAsync("sacha", "ondine", false)).Ok);
        Assert.Equal(["Rôle administrateur retiré", "Rôle administrateur donné"],
            (await Moderation.JournalAsync("sacha")).Select(AdminJournal.ActionText));
    }

    // ---------- Pages ----------

    /// <summary>
    /// Tampon de sécurité et adresse donnés au compte : les comptes de test n'en ont pas, et Identity exige l'un pour ses
    /// jetons, l'autre pour enregistrer un nouveau mot de passe (adresse obligatoire et unique).
    /// </summary>
    private async Task GiveStampAndEmail(string userId)
    {
        await using var db = Db.NewContext();
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.SecurityStamp, Guid.NewGuid().ToString("N"))
            .SetProperty(x => x.Email, userId + "@exemple.fr")
            .SetProperty(x => x.NormalizedEmail, userId.ToUpperInvariant() + "@EXEMPLE.FR"));
    }

    [Fact]
    public async Task PasswordLink_WorksOnce_IsInTheJournal_AndOnlyAnAdminGivesIt()
    {
        await GiveStampAndEmail("ondine");
        Assert.Equal(new PasswordLinkResult(false, AdminService.NotAdminMessage), await Moderation.PasswordLinkAsync("pierre", "ondine", "https://monsuta.test/"));
        Assert.Equal(new PasswordLinkResult(false, ModerationService.SelfMessage), await Moderation.PasswordLinkAsync("sacha", "sacha", "https://monsuta.test/"));
        Assert.Equal(new PasswordLinkResult(false, ModerationService.GoneMessage), await Moderation.PasswordLinkAsync("sacha", "personne", "https://monsuta.test/"));
        Assert.Empty(Journal());

        var created = await Moderation.PasswordLinkAsync("sacha", "ondine", "https://monsuta.test/");
        Assert.Equal("Lien créé pour ondine : il marche 15 minutes, une seule fois. Donne-le-lui toi-même, en privé : qui a ce lien prend le compte.",
            created.Message);
        Assert.StartsWith("https://monsuta.test/Account/ResetPassword?userId=ondine&code=", created.Link);
        Assert.False(Services.GetRequiredService<MailQueue>().Reader.TryRead(out _)); // rien n'est parti par mail

        // Le même lien que celui du mail : un nouveau mot de passe, une seule fois.
        var query = Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(new Uri(created.Link!).Query);
        var mails = Services.GetRequiredService<AccountMailService>();
        var reset = await mails.ResetPasswordAsync(query["userId"], query["code"], "Nouveau-mot-2");
        Assert.True(reset.Ok, reset.Message);
        Assert.Equal(AccountMailService.InvalidResetLinkMessage, (await mails.ResetPasswordAsync(query["userId"], query["code"], "Encore-autre-3")).Message);

        var line = Assert.Single(Journal());
        Assert.Equal((AdminActionKind.PasswordLinkCreated, "ondine", "ondine"), (line.Kind, line.TargetId, line.TargetPseudo));
        Assert.Equal("Lien de mot de passe créé", ModerationService.ActionText(line.Kind, line.Detail));
    }

    [Fact]
    public async Task AdminPage_PasswordLink_ShownInTheWindow_ToCopy()
    {
        await GiveStampAndEmail("ondine");
        var cut = Render<Admin>();
        cut.WaitForText("Comptes");
        Assert.Empty(cut.FindAll(".admin-account[data-compte='sacha'] .admin-mot-de-passe")); // rien sur soi-même

        await cut.ClickOn(".admin-account[data-compte='ondine'] .admin-mot-de-passe");
        cut.WaitForText("Lien de mot de passe pour ondine");
        Assert.Contains("Qui a ce lien prend le compte", cut.Markup);
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForAssertion(() => Assert.StartsWith("http://localhost/Account/ResetPassword?userId=ondine&code=",
            cut.Find("#admin-password-link").GetAttribute("value")));
        Assert.Empty(cut.FindAll("#admin-account-confirm")); // plus que « Fermer »
        var link = cut.Find("#admin-password-link").GetAttribute("value");

        await cut.ClickOn(".admin-copier-lien");
        cut.WaitForText("Lien copié.");
        Assert.Equal(link, JSInterop.Invocations.Last(i => i.Identifier == "navigator.clipboard.writeText").Arguments[0]);

        await cut.Click("Fermer");
        Assert.Empty(cut.FindAll("#admin-password-link"));
        cut.WaitForText("Lien créé pour ondine");
        Assert.Equal(AdminActionKind.PasswordLinkCreated, Assert.Single(Journal()).Kind);
    }

    [Fact]
    public async Task AdminPage_PasswordLink_CopyBlocked_SaysToCopyByHand()
    {
        await GiveStampAndEmail("ondine");
        JSInterop.SetupVoid("navigator.clipboard.writeText", _ => true).SetException(new Microsoft.JSInterop.JSException("refusé"));
        var cut = Render<Admin>();
        cut.WaitForText("Comptes");
        await cut.ClickOn(".admin-account[data-compte='ondine'] .admin-mot-de-passe");
        await cut.ClickOn("#admin-account-confirm");
        await cut.ClickOn(".admin-copier-lien");
        cut.WaitForText("Copie impossible : sélectionne le lien ci-dessus et copie-le à la main.");
    }

    [Fact]
    public async Task AdminPage_SuspendsLiftsImposesAPseudoAndDeletes_ThenShowsTheJournal()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("administration");
        var cut = Render<Admin>();
        cut.WaitForText("Comptes");
        Assert.Empty(cut.FindAll(".admin-account[data-compte='sacha'] .admin-suspendre")); // rien sur soi-même

        // Suspension : motif obligatoire, puis jusqu'à une date.
        await cut.ClickOn(".admin-account[data-compte='ondine'] .admin-suspendre");
        cut.WaitForText("Suspendre ondine");
        Assert.Contains("btn-primary", cut.Find("#admin-account-confirm").ClassList); // orange dans Ardoise
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText(ModerationService.ReasonMissingMessage);
        await cut.Find("#moderation-motif").InputAsync(new() { Value = Reason });
        await cut.Find("#suspension-jour").ChangeAsync(new() { Value = InAWeek.ToString("yyyy-MM-dd") });
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText($"ondine est suspendu jusqu'au {InAWeek:dd/MM/yyyy} inclus.");
        Assert.Equal($"Suspendu jusqu'au {InAWeek:dd/MM/yyyy} inclus", cut.Find(".admin-account[data-compte='ondine'] .admin-suspended").TextContent);

        // Bannir (définitivement), puis lever.
        await cut.Click("Modifier la suspension");
        Assert.Equal(Reason, cut.Find("#moderation-motif").GetAttribute("value"));
        await cut.Find("#suspension-definitive").ChangeAsync(new() { Value = true });
        Assert.Empty(cut.FindAll("#suspension-jour"));
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText("ondine est suspendu définitivement.");
        Assert.Equal("Banni", cut.Find(".admin-suspended").TextContent);
        await cut.Click("Lever la suspension");
        cut.WaitForText("La suspension de ondine est levée.");
        Assert.Empty(cut.FindAll(".admin-suspended"));

        // Pseudo imposé : la ligne montre l'ancien.
        await cut.ClickOn(".admin-account[data-compte='pierre'] .admin-pseudo");
        cut.WaitForText("Imposer un autre pseudo à pierre");
        await cut.Find("#moderation-motif").InputAsync(new() { Value = "Pseudo grossier." });
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText("pierre devra choisir un autre pseudo à sa prochaine page.");
        cut.WaitForText("Pseudo à changer (ancien : pierre)");

        // Suppression : fenêtre fermée par « Annuler », puis pseudo retapé.
        await cut.ClickOn(".admin-account[data-compte='ondine'] .admin-supprimer");
        await cut.Click("Annuler");
        Assert.Empty(cut.FindAll(".admin-account-dialog"));
        await cut.ClickOn(".admin-account[data-compte='ondine'] .admin-supprimer");
        cut.WaitForText("Retape « ondine » pour confirmer");
        Assert.Contains("Motif (gardé un an au journal)", cut.Find(".admin-account-dialog").TextContent); // le joueur ne le lira pas
        Assert.Contains("btn-danger", cut.Find("#admin-account-confirm").ClassList); // sans retour possible : rouge
        await cut.Find("#moderation-motif").InputAsync(new() { Value = "Triche répétée." });
        await cut.Find("#suppression-nom").InputAsync(new() { Value = "ondin" });
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText("Retape « ondine » pour confirmer la suppression.");
        await cut.Find("#suppression-nom").InputAsync(new() { Value = "ondine" });
        await cut.ClickOn("#admin-account-confirm");
        cut.WaitForText("Le compte ondine est supprimé.");
        Assert.Empty(cut.FindAll(".admin-account[data-compte='ondine']"));

        await cut.Click("Journal");
        Assert.EndsWith("administration?onglet=journal", navigation.Uri);
        cut.WaitForText("Compte supprimé");
        var rows = cut.FindAll(".admin-journal tbody tr").Select(r => r.TextContent).ToList();
        Assert.Equal(5, rows.Count);
        Assert.Contains("ondine (supprimé)", rows[0]);
        Assert.Contains("Triche répétée.", rows[0]);
        Assert.Contains("Pseudo imposé", rows[1]);
        Assert.Contains("Suspension levée", rows[2]);
        Assert.Contains("Suspension définitivement", rows[3]);
        Assert.Contains($"Suspension jusqu'au {InAWeek:dd/MM/yyyy} inclus", rows[4]);
    }

    [Fact]
    public async Task Guard_SendsASuspendedPlayer_ToItsSuspension_AndAnImposedPseudo_ToItsChoice()
    {
        SignIn("ondine");
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("collection");
        var cut = Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>Ma collection</p>"));
        cut.Find("#page");

        // Suspendu pendant que la page est ouverte : elle part tout de suite vers la suspension.
        Assert.True((await Moderation.SuspendAsync("sacha", "ondine", InAWeek, Reason)).Ok);
        cut.WaitForAssertion(() => Assert.EndsWith("/Account/Suspendu", navigation.Uri));
        Assert.Empty(cut.FindAll("#page"));

        // Ses données restent accessibles ; le reste non.
        navigation.NavigateTo("Account/Manage/PersonalData");
        cut.Render();
        cut.Find("#page");

        // Pseudo imposé : vers le choix du pseudo (une fois la suspension levée).
        Assert.True((await Moderation.LiftAsync("sacha", "ondine")).Ok);
        Assert.True((await Moderation.RequirePseudoChangeAsync("sacha", "ondine", "Pseudo grossier.")).Ok);
        cut.WaitForAssertion(() => Assert.EndsWith("/Account/Pseudo", navigation.Uri));
        cut.Render();
        cut.Find("#page"); // la page du choix s'affiche
    }

    [Fact]
    public async Task Guard_ClosesTheOpenPages_OfADeletedAccount()
    {
        SignIn("ondine");
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("collection");
        var cut = Render<PseudoGuard>(p => p.AddChildContent("<p id='page'>Ma collection</p>"));
        cut.Find("#page");

        Assert.True((await Moderation.DeleteAsync("sacha", "ondine", "ondine", Reason)).Ok);

        cut.WaitForAssertion(() => Assert.Empty(cut.FindAll("#page")));
        await WaitForReloadAsync();
    }

    /// <summary>Attend que la page soit redemandée au serveur (rien ne se réaffiche alors : WaitForAssertion ne reviendrait pas voir).</summary>
    private async Task WaitForReloadAsync()
    {
        var navigation = (Bunit.TestDoubles.BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        for (var waited = 0; waited < 10_000 && !navigation.History.Any(h => h.Options.ForceLoad); waited += 50)
            await Task.Delay(50);
        Assert.Contains(navigation.History, h => h.Options.ForceLoad);
    }

    /// <summary>Onglet ouvert par une connexion d'avant le changement de mot de passe : il se vide tout de suite, puis se recharge.</summary>
    [Fact]
    public async Task Guard_ClosesTheOpenPages_OfAnOutdatedLogin_ButNotOfTheNewOne()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("collection");
        IRenderedComponent<PseudoGuard> Tab(string stamp)
        {
            var tab = RenderAs<PseudoGuard>("ondine", p => p.AddChildContent("<p id='page'>Ma collection</p>"), new Claim("AspNet.Identity.SecurityStamp", stamp));
            tab.Find("#page");
            return tab;
        }
        var old = Tab("AVANT");

        Restrictions.SecurityStampChanged("ondine", "APRES");

        old.WaitForAssertion(() => Assert.Empty(old.FindAll("#page")));
        await WaitForReloadAsync();
        Assert.EndsWith("/collection", navigation.Uri); // la même page, que le serveur refuse ou non selon le cookie
        Tab("APRES");
    }

    [Fact]
    public async Task FriendsPage_MarksASuspendedFriend_WithoutLinkToItsPages()
    {
        await MakeFriends("sacha", "ondine");
        Assert.True((await Moderation.SuspendAsync("sacha", "ondine", InAWeek, Reason)).Ok);
        var cut = Render<Friends>();
        cut.WaitForText("suspendu");
        Assert.Empty(cut.FindAll("a[href^='joueurs/ondine']"));
        Assert.Equal("ondine", cut.Find(".friend-suspended").ParentElement!.QuerySelector(".fw-semibold")!.TextContent);
    }
}
