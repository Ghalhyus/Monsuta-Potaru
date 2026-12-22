using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Comptes : pseudo (règles, unicité, choix pour les anciens comptes), connexion par l'adresse mail, changement d'adresse,
/// rôle Standard et premier administrateur (pseudo de <c>Bank:AdminPseudo</c>). Mails du compte et leurs liens :
/// AccountMailServiceTests.cs (même classe).
/// </summary>
public sealed partial class AccountServiceTests : IDisposable
{
    private const string Password = "Pikachu-2525"; // 12 caractères : le minimum
    private const string AdminPseudo = "Pierre";

    private readonly TestDatabase _db = new();
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;
    private readonly AccountService _accounts;
    private readonly UserManager<ApplicationUser> _users;
    private readonly AccountMailService _mails;
    private readonly MailQueue _queue;

    public AccountServiceTests()
    {
        // Identity réglé comme le site (Program.cs), sur la base de test.
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bank:AdminPseudo"] = AdminPseudo,
                ["Bank:Domain"] = "monsuta.test, www.monsuta.test", // adresse des liens des mails (BaseUri)
                ["Bank:FailedLoginMinimumMs"] = "0", // durée minimale d'une connexion ratée : à part (FailedLogins_AllTakeTheMinimumTime)
                ["Bank:BackupPath"] = _db.BackupRoot, // copies de sécurité des joueurs (effacées avec le compte)
            }).Build());
        services.AddSingleton<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>(new TestDatabase.FakeEnvironment());
        services.AddSingleton<AccountLimiter>();
        services.AddScoped(_ => _db.NewContext());
        services.AddSingleton(_db.Factory);
        services.AddDataProtection(); // clés en mémoire : jetons des liens envoyés par mail
        services.AddIdentityCore<ApplicationUser>(AccountService.ConfigureIdentity)
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddErrorDescriber<FrenchIdentityErrorDescriber>()
            .AddAccountTokens();
        services.AddSingleton<MailSettings>();
        services.AddSingleton<SiteInfo>();
        services.AddSingleton<MailQueue>(); // mails lus dans la file (MailDispatcher ne tourne pas)
        services.AddScoped<AccountMailService>();
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<InviteService>();
        services.AddSingleton<AccountRestrictions>();
        services.AddSingleton<NameFilter>();
        services.AddSingleton<AccountSettings>();
        services.AddScoped<AccountService>();
        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
        _accounts = _scope.ServiceProvider.GetRequiredService<AccountService>();
        _users = _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        _mails = _scope.ServiceProvider.GetRequiredService<AccountMailService>();
        _queue = _provider.GetRequiredService<MailQueue>();
    }

    private int _codes;

    /// <summary>Nouveau code d'invitation libre en base (un par inscription : il ne sert qu'une fois).</summary>
    private string NewCode(string? code = null, DateTime? expiresAt = null)
    {
        code ??= $"CODE{++_codes:D4}";
        using var db = _db.NewContext();
        db.InviteCodes.Add(new InviteCode { Code = code, CreatedAt = DateTime.UtcNow, ExpiresAt = expiresAt });
        db.SaveChanges();
        return code;
    }

    private async Task<string[]> RolesOf(string userId)
    {
        await using var db = _db.NewContext();
        return await db.UserRoles.Where(r => r.UserId == userId).Select(r => r.RoleId).ToArrayAsync();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
        _db.Dispose();
    }

    [Theory]
    [InlineData("Sacha")]
    [InlineData("Ghal-81")]
    [InlineData("Le Grand.Ash_2")]
    [InlineData("Éloïse")]
    [InlineData("サトシ")]
    [InlineData("123")]
    public void CheckPseudo_Accepts(string pseudo) => Assert.Null(AccountService.CheckPseudo(pseudo));

    [Theory]
    [InlineData("ab", "de 3 à 20 caractères")]
    [InlineData("Dresseur de Kanto 151", "de 3 à 20 caractères")]
    [InlineData("sacha@kanto.fr", "« @ »")] // un pseudo n'a jamais d'arobase : c'est ce qui distingue les anciens comptes
    [InlineData("Sacha😀", "« 😀 »")]
    [InlineData("Sa/cha", "« / »")]
    [InlineData("-._", "au moins une lettre ou un chiffre")]
    [InlineData("S\u0430cha", "un seul alphabet")] // « а » cyrillique : sosie de « Sacha »
    [InlineData("Ash \u30B5\u30C8\u30B7", "un seul alphabet")]
    public void CheckPseudo_Refuses(string pseudo, string expected) => Assert.Contains(expected, AccountService.CheckPseudo(pseudo));

    [Fact]
    public void NormalizePseudo_TrimsAndJoinsWordsWithOneSpace() =>
        Assert.Equal("Le Grand Ash", AccountService.NormalizePseudo("  Le   Grand\tAsh "));

    [Fact]
    public async Task Register_ThenLogIn_WithTheEmail_NotThePseudo()
    {
        Assert.Equal(InviteService.InvalidCodeMessage, (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, "mauvais")).Message);
        Assert.Equal(InviteService.InvalidCodeMessage, (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, "")).Message);
        Assert.Equal(NameFilter.RefusedMessage, (await _accounts.RegisterAsync("Gros Connard", "sacha@kanto.fr", Password, "poke-amis")).Message); // insultant ; le code reste libre

        NewCode("POKEAMIS");
        var created = await _accounts.RegisterAsync("  Sacha  ", "sacha@kanto.fr", Password, " Poke-Amis "); // majuscules, tirets, espaces : peu importe
        Assert.True(created.Ok, created.Message);
        Assert.Equal(("Sacha", "sacha@kanto.fr"), (created.User!.UserName, created.User.Email));
        Assert.True(AccountService.HasPseudo(created.User.UserName));
        Assert.Equal([SiteRoles.StandardId], await RolesOf(created.User.Id));
        Assert.Equal(SiteRules.Version, created.User.RulesVersion); // règlement accepté sur la page d'inscription
        Assert.InRange(created.User.RulesAcceptedAt!.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);

        Assert.Equal(created.User.Id, (await _accounts.FindForLoginAsync(" SACHA@kanto.fr ", Password))?.Id);
        Assert.Null(await _accounts.FindForLoginAsync("Sacha", Password)); // le pseudo ne sert pas à se connecter
        Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", "Mauvais-1"));
        Assert.Null(await _accounts.FindForLoginAsync("ondine@azuria.fr", Password));
    }

    [Fact]
    public async Task Login_LocksTheAccount_AfterFiveWrongPasswordsInARow()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        int Failures() // lu dans la base : les échecs y sont comptés par une requête SQL
        {
            using var db = _db.NewContext();
            return db.Users.Where(u => u.Id == sacha.Id).Select(u => u.AccessFailedCount).Single();
        }

        // 4 échecs, puis le bon mot de passe : le compteur repart à zéro.
        for (int i = 0; i < AccountService.MaxFailedLogins - 1; i++)
            Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", "Mauvais-1"));
        Assert.Equal(AccountService.MaxFailedLogins - 1, Failures());
        Assert.NotNull(await _accounts.FindForLoginAsync("sacha@kanto.fr", Password));
        Assert.Equal(0, Failures());

        // 5 d'affilée : bloqué, même avec le bon mot de passe.
        for (int i = 0; i < AccountService.MaxFailedLogins; i++)
            Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", "Mauvais-1"));
        Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", Password));
        DateTimeOffset? lockedUntil;
        using (var db = _db.NewContext())
            lockedUntil = db.Users.Where(u => u.Id == sacha.Id).Select(u => u.LockoutEnd).Single();
        Assert.InRange(lockedUntil!.Value - DateTimeOffset.UtcNow, AccountService.LoginLockout - TimeSpan.FromMinutes(1), AccountService.LoginLockout);

        // Blocage passé : le bon mot de passe marche de nouveau.
        using (var db = _db.NewContext())
            await db.Users.Where(u => u.Id == sacha.Id).ExecuteUpdateAsync(u => u.SetProperty(x => x.LockoutEnd, DateTimeOffset.UtcNow.AddSeconds(-1)));
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@kanto.fr", Password))?.Id);
    }

    [Fact]
    public async Task Login_ParallelWrongPasswords_AllCount_AndLockTheAccount()
    {
        await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode());

        // Connexions envoyées en même temps : chaque requête a lu le compte avant que les autres comptent leur échec.
        var requests = Enumerable.Range(0, AccountService.MaxFailedLogins + 1).Select(_ => _provider.CreateScope()).ToList();
        var loaded = new List<ApplicationUser>();
        foreach (var request in requests)
            loaded.Add((await request.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync("sacha@kanto.fr"))!);

        for (int i = 0; i < AccountService.MaxFailedLogins; i++)
            Assert.NotEqual(PasswordCheck.Ok, await requests[i].ServiceProvider.GetRequiredService<AccountService>().CheckPasswordAsync(loaded[i], "Mauvais-1"));
        // La dernière, lue avant le blocage, a le bon mot de passe : refusée quand même.
        Assert.Equal(PasswordCheck.LockedOut,
            await requests[^1].ServiceProvider.GetRequiredService<AccountService>().CheckPasswordAsync(loaded[^1], Password));

        requests.ForEach(r => r.Dispose());
    }

    [Fact]
    public void AccountLimiter_CountsLoginsAndRegistrations_PerAddress_Separately()
    {
        using var limiter = new AccountLimiter();
        for (int i = 0; i < AccountLimiter.LoginsPerMinute; i++)
            Assert.True(limiter.TryLogin("203.0.113.7"));
        Assert.False(limiter.TryLogin("203.0.113.7"));
        Assert.True(limiter.TryLogin("198.51.100.2")); // une autre adresse n'est pas gênée
        Assert.True(limiter.TryLogin(null));

        for (int i = 0; i < AccountLimiter.RegistrationsPerHour; i++)
            Assert.True(limiter.TryRegister("203.0.113.7")); // compteur à part : les connexions ne l'ont pas entamé
        Assert.False(limiter.TryRegister("203.0.113.7"));
        Assert.True(limiter.TryRegister("198.51.100.2"));
    }

    [Fact]
    public async Task AccountPages_CountWrongPasswords_WithTheLogin()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;

        // 4 échecs à la connexion, le 5e sur la page « Adresse mail » : bloqué.
        for (int i = 0; i < AccountService.MaxFailedLogins - 1; i++)
            Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", "Mauvais-1"));
        Assert.Equal("Trop de mauvais mots de passe : réessaie dans 5 minutes.",
            (await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", "Mauvais-1", BaseUri)).Message);

        // Bloqué partout, même avec le bon mot de passe ; l'adresse n'a pas changé.
        Assert.Equal(PasswordCheck.LockedOut, await _accounts.CheckPasswordAsync(sacha, Password));
        Assert.False((await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, BaseUri)).Ok);
        Assert.Empty(SentMails());
        Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", Password));
        Assert.Equal("sacha@kanto.fr", (await _users.FindByIdAsync(sacha.Id))!.Email);

        await _users.SetLockoutEndDateAsync(sacha, DateTimeOffset.UtcNow.AddSeconds(-1));
        Assert.True((await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, BaseUri)).Ok);
    }

    [Fact]
    public async Task Register_Refuses_ATakenPseudoOrEmail_AndAWeakPassword_InFrench()
    {
        Assert.True((await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).Ok);

        Assert.Equal("Le pseudo « sacha » est déjà pris.", (await _accounts.RegisterAsync("sacha", "autre@kanto.fr", Password, NewCode())).Message);
        Assert.Equal("L'adresse mail « Sacha@Kanto.fr » a déjà un compte.",
            (await _accounts.RegisterAsync("Ondine", "Sacha@Kanto.fr", Password, NewCode())).Message);
        var weak = await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", "psykokwak", NewCode());
        Assert.False(weak.Ok);
        Assert.Contains("au moins un chiffre", weak.Message);
        Assert.Contains("au moins une majuscule", weak.Message);
        Assert.Contains("au moins 12 caractères", weak.Message);
        Assert.Contains("au moins 12 caractères", (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", "Psyko-kwak1", NewCode())).Message); // 11
        Assert.Contains("Le pseudo doit faire", (await _accounts.RegisterAsync("O", "ondine@azuria.fr", Password, NewCode())).Message);
    }

    [Theory]
    [InlineData("Red1", "Redl")] // le chiffre 1 et un L minuscule
    [InlineData("Red1", "RedI")] // un i majuscule
    [InlineData("S0nia", "Sonia")] // un zéro
    [InlineData("Marion", "rnarion")] // « r » et « n » côte à côte
    [InlineData("Cocao", "\u0421\u043E\u0441\u0430\u043E")] // tout en cyrillique
    public async Task ALookalikePseudo_IsRefused_AndTheCodeStaysFree(string existing, string lookalike)
    {
        Assert.True((await _accounts.RegisterAsync(existing, "premier@kanto.fr", Password, NewCode())).Ok);

        var code = NewCode();
        var refused = await _accounts.RegisterAsync(lookalike, "sosie@kanto.fr", Password, code);
        Assert.Equal((false, "Ce pseudo ressemble trop à celui d'un autre joueur : choisis-en un autre."), (refused.Ok, refused.Message));

        // Le même refus pour un compte qui choisit son pseudo après coup.
        var old = new ApplicationUser { UserName = "pierre@argenta.fr", Email = "pierre@argenta.fr" };
        Assert.True((await _users.CreateAsync(old, Password)).Succeeded);
        Assert.Equal(refused.Message, (await _accounts.ChoosePseudoAsync(old, lookalike)).Message);
        Assert.True((await _accounts.ChoosePseudoAsync(old, "Pierre")).Ok);

        Assert.True((await _accounts.RegisterAsync("Olga", "sosie@kanto.fr", Password, code)).Ok);
    }

    [Fact]
    public async Task AnOldAccount_ChoosesItsPseudo_Once()
    {
        // Compte d'avant le pseudo : l'adresse comme nom d'utilisateur.
        var old = new ApplicationUser { UserName = "pierre@argenta.fr", Email = "pierre@argenta.fr" };
        Assert.True((await _users.CreateAsync(old, Password)).Succeeded);
        Assert.True((await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).Ok);
        Assert.False(AccountService.HasPseudo(old.UserName));

        Assert.Equal("Le pseudo « SACHA » est déjà pris.", (await _accounts.ChoosePseudoAsync(old, "SACHA")).Message);
        Assert.Equal(NameFilter.RefusedMessage, (await _accounts.ChoosePseudoAsync(old, "c0nnard")).Message);
        var chosen = await _accounts.ChoosePseudoAsync(old, "Pierre");
        Assert.True(chosen.Ok, chosen.Message);
        Assert.Equal([SiteRoles.AdminId], await RolesOf(old.Id)); // le pseudo de Bank:AdminPseudo, et pas encore d'administrateur
        Assert.Equal("Pierre", (await _users.FindByIdAsync(old.Id))!.UserName);
        Assert.Equal(old.Id, (await _accounts.FindForLoginAsync("pierre@argenta.fr", Password))?.Id); // toujours par l'adresse

        Assert.False((await _accounts.ChoosePseudoAsync(old, "Pierre2")).Ok); // définitif
        Assert.Equal("Pierre", (await _users.FindByIdAsync(old.Id))!.UserName);
    }

    [Fact]
    public async Task ChangePasswordOrEmail_UnlinksThe3dsConsoles()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;
        await LinkConsolesAsync(sacha.Id, ondine.Id);

        // Mauvais mot de passe : rien ne change.
        Assert.Equal("Mot de passe incorrect.", (await _accounts.ChangePasswordAsync(sacha, "Mauvais-1", "Nouveau-mot-2")).Message);
        Assert.Equal(2, await ConsolesOfAsync(sacha.Id));

        // Mot de passe changé : les consoles reliées (peut-être par un voleur du mot de passe) perdent l'accès.
        var changed = await _accounts.ChangePasswordAsync(sacha, Password, "Nouveau-mot-2");
        Assert.True(changed.Ok, changed.Message);
        Assert.Equal("Ton mot de passe a été changé. Tes 2 consoles 3DS ont été déliées : relie-les à nouveau (« Synchronisation 3DS »).", changed.Message);
        Assert.Equal(0, await ConsolesOfAsync(sacha.Id));
        Assert.Equal(0, await PairingCodesOfAsync(sacha.Id)); // code de liaison en attente : effacé aussi
        Assert.Equal(1, await ConsolesOfAsync(ondine.Id)); // les autres comptes gardent les leurs
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@kanto.fr", "Nouveau-mot-2"))?.Id);

        // Adresse mail changée (lien ouvert) : de même ; sans console, le message n'en parle pas.
        Assert.True((await _mails.RequestEmailChangeAsync(ondine, "ondine@johto.fr", Password, BaseUri)).Ok);
        var link = LinkOf(SingleMail("ondine@johto.fr"), AccountMailService.ConfirmEmailPage);
        var email = await _mails.ConfirmEmailChangeAsync(link["userId"], link["email"], link["code"]);
        Assert.Equal("Ton adresse mail a été changée : utilise-la pour te connecter. Ta console 3DS a été déliée : relie-la à nouveau (« Synchronisation 3DS »).", email.Message);
        Assert.Equal(0, await ConsolesOfAsync(ondine.Id));
        Assert.Equal("Ton mot de passe a été changé.", (await _accounts.ChangePasswordAsync(sacha, "Nouveau-mot-2", Password)).Message);
    }

    private async Task LinkConsolesAsync(string first, string second)
    {
        await using var db = _db.NewContext();
        foreach (var (owner, name) in new[] { (first, "3DS"), (first, "New 3DS"), (second, "2DS") })
            db.SyncDevices.Add(new SyncDevice { OwnerId = owner, Name = name, TokenHash = Guid.NewGuid().ToString("N"), LinkedAt = DateTime.UtcNow });
        db.SyncPairingCodes.Add(new SyncPairingCode { OwnerId = first, Code = "ABCDEFGH", ExpiresAt = DateTime.UtcNow.AddMinutes(10) });
        await db.SaveChangesAsync();
    }

    private async Task<int> ConsolesOfAsync(string userId)
    {
        await using var db = _db.NewContext();
        return await db.SyncDevices.CountAsync(d => d.OwnerId == userId);
    }

    private async Task<int> PairingCodesOfAsync(string userId)
    {
        await using var db = _db.NewContext();
        return await db.SyncPairingCodes.CountAsync(c => c.OwnerId == userId);
    }

    [Fact]
    public async Task TheLastAdmin_CannotDeleteTheirAccount()
    {
        var pierre = (await _accounts.RegisterAsync("Pierre", "pierre@argenta.fr", Password, NewCode())).User!; // administrateur
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;

        // Supprimé, le dernier administrateur laisserait le site sans administrateur : le premier qui prendrait son pseudo
        // (Bank:AdminPseudo) le deviendrait.
        Assert.Equal(AccountService.LastAdminMessage, (await _accounts.DeleteAccountAsync(pierre, Password)).Message);
        Assert.NotNull(await _users.FindByIdAsync(pierre.Id));

        Assert.Equal("Mot de passe incorrect.", (await _accounts.DeleteAccountAsync(sacha, "Mauvais-1")).Message);
        Assert.True((await _accounts.DeleteAccountAsync(sacha, Password)).Ok); // un compte ordinaire
        Assert.Null(await _users.FindByIdAsync(sacha.Id));

        // Un autre administrateur : il peut partir.
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;
        Assert.True((await _db.Admin().SetAdminAsync(pierre.Id, ondine.Id, true)).Ok);
        using var request = _provider.CreateScope(); // nouvelle requête : le compte relu (son jeton de concurrence a changé)
        var users = request.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var accounts = request.ServiceProvider.GetRequiredService<AccountService>();
        Assert.True((await accounts.DeleteAccountAsync((await users.FindByIdAsync(pierre.Id))!, Password)).Ok);
        Assert.Null(await users.FindByIdAsync(pierre.Id));
    }

    [Fact]
    public async Task Register_UsesTheCodeOnce_AndGivesItBack_WhenTheAccountIsRefused()
    {
        var code = NewCode();

        // Mot de passe refusé par Identity : pas de compte, le code resservira.
        var refused = await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", "trop-court-sans-chiffre", code);
        Assert.False(refused.Ok);
        Assert.NotEqual(InviteService.InvalidCodeMessage, refused.Message);

        var created = await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, code);
        Assert.True(created.Ok, created.Message);
        await using (var db = _db.NewContext())
            Assert.Equal(created.User!.Id, (await db.InviteCodes.SingleAsync(c => c.Code == code)).UsedById);

        // Une seule inscription par code.
        Assert.Equal(InviteService.InvalidCodeMessage, (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, code)).Message);
    }

    [Fact]
    public async Task Register_RefusesAnExpiredCode()
    {
        var code = NewCode(expiresAt: DateTime.UtcNow.AddMinutes(-1));
        Assert.Equal(InviteService.InvalidCodeMessage, (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, code)).Message);
        Assert.Null(await _users.FindByEmailAsync("sacha@kanto.fr"));
    }

    [Fact]
    public async Task DeletingAnAccount_ErasesItsBackupCopies()
    {
        var pierreId = (await _accounts.RegisterAsync("Pierre", "pierre@argenta.fr", Password, NewCode())).User!.Id; // administrateur : Sacha peut partir
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;
        var env = new TestDatabase.FakeEnvironment();
        // Copies de sécurité écrites à chaque dépôt ou retrait (Data/backups/<id du compte>/), pour les deux joueurs.
        var sachaCopies = BankService.BackupDirectory(_db.Config, env, sacha.Id);
        await File.WriteAllBytesAsync(Path.Combine(sachaCopies, "s1_20261215-101500_rouge_stockee-avant.sav"), [1, 2, 3]);
        var ondineCopies = BankService.BackupDirectory(_db.Config, env, ondine.Id);
        await File.WriteAllBytesAsync(Path.Combine(ondineCopies, "s2_20261215-101500_cristal_stockee-avant.sav"), [4, 5, 6]);
        await using (var db = _db.NewContext())
        {
            db.Gen2Memories.AddRange(new Gen2Memory { OwnerId = sacha.Id, Fingerprint = "g12:a" }, new Gen2Memory { OwnerId = ondine.Id, Fingerprint = "g12:a" });
            await db.SaveChangesAsync();
        }

        Assert.True((await _accounts.DeleteAccountAsync(sacha, Password)).Ok);

        // Droit à l'effacement : plus rien de Sacha sur le disque ni de son code d'invitation (la note « pour qui ») ;
        // les copies et le code d'Ondine ne bougent pas.
        Assert.False(Directory.Exists(sachaCopies));
        await using (var db = _db.NewContext()) // ni des souvenirs de ses Pokémon
            Assert.Equal([ondine.Id], await db.Gen2Memories.Select(m => m.OwnerId).ToListAsync());
        await using (var db = _db.NewContext())
            Assert.Equal([ondine.Id], await db.InviteCodes.Where(c => c.UsedById != null && c.UsedById != pierreId).Select(c => c.UsedById!).ToListAsync());
        Assert.True(File.Exists(Path.Combine(ondineCopies, "s2_20261215-101500_cristal_stockee-avant.sav")));
    }

    [Fact]
    public async Task FailedLogins_AllTakeTheMinimumTime()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Bank:FailedLoginMinimumMs"] = "400" }).Build();
        var settings = new AccountSettings(configuration, _provider.GetRequiredService<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>());
        var accounts = new AccountService(_users, _db.Factory, settings,
            _provider.GetRequiredService<Microsoft.Extensions.Logging.ILogger<AccountService>>(),
            _scope.ServiceProvider.GetRequiredService<InviteService>(), _provider.GetRequiredService<AccountRestrictions>(), new NameFilter());

        // Adresse inconnue ou mauvais mot de passe d'un compte : la même durée minimale, qui ne dit pas si l'adresse a un compte.
        foreach (var (email, password) in new[] { ("ondine@azuria.fr", Password), ("sacha@kanto.fr", "Mauvais-1") })
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            Assert.Null(await accounts.FindForLoginAsync(email, password));
            Assert.True(watch.ElapsedMilliseconds >= 390, $"{email} : {watch.ElapsedMilliseconds} ms");
        }

        var success = System.Diagnostics.Stopwatch.StartNew(); // le bon mot de passe n'attend pas
        Assert.Equal(sacha.Id, (await accounts.FindForLoginAsync("sacha@kanto.fr", Password))?.Id);
        Assert.True(success.ElapsedMilliseconds < 390, $"{success.ElapsedMilliseconds} ms");
    }

    [Fact]
    public async Task TheAdminPseudo_BecomesAdmin_OnlyWhileThereIsNone()
    {
        var pierre = (await _accounts.RegisterAsync("pierre", "pierre@argenta.fr", Password, NewCode())).User!; // majuscules indifférentes
        Assert.Equal([SiteRoles.AdminId], await RolesOf(pierre.Id));
        Assert.True(await _db.Admin().IsAdminAsync(pierre.Id));

        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.Equal([SiteRoles.StandardId], await RolesOf(sacha.Id));

        // Un administrateur existe déjà : le pseudo de la configuration ne donne plus rien.
        await using var db = _db.NewContext();
        Assert.False(await AdminService.PromoteFirstAdminAsync(db, _scope.ServiceProvider.GetRequiredService<AccountSettings>().AdminPseudo, sacha.Id, AdminPseudo));
        Assert.Equal([SiteRoles.StandardId], await RolesOf(sacha.Id));
    }
    [Fact]
    public async Task Theme_IsArdoiseByDefault_AndFollowsTheAccount()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.Equal(SiteThemes.Ardoise, await _accounts.ThemeAsync(sacha.Id));
        Assert.Equal(SiteThemes.Ardoise, await _accounts.ThemeAsync(null)); // pas connecté
        OpenThemes(true);

        Assert.True((await _accounts.SetThemeAsync(sacha.Id, SiteThemes.Pokedex)).Ok);
        Assert.Equal(SiteThemes.Pokedex, await _accounts.ThemeAsync(sacha.Id));
        Assert.False((await _accounts.SetThemeAsync(sacha.Id, "inconnu")).Ok);
        Assert.Equal(SiteThemes.Pokedex, await _accounts.ThemeAsync(sacha.Id));

        // Classique n'est plus le défaut : il est enregistré, et reste choisi si le défaut change encore.
        Assert.True((await _accounts.SetThemeAsync(sacha.Id, SiteThemes.Classic)).Ok);
        Assert.Equal(SiteThemes.Classic, await _accounts.ThemeAsync(sacha.Id));
        await using var db = _db.NewContext();
        Assert.Equal(SiteThemes.Classic, await db.Users.Where(u => u.Id == sacha.Id).Select(u => u.Theme).SingleAsync());

        Assert.True((await _accounts.SetThemeAsync(sacha.Id, SiteThemes.Ardoise)).Ok);
        Assert.Null(await db.Users.Where(u => u.Id == sacha.Id).Select(u => u.Theme).SingleAsync()); // le défaut n'est pas enregistré
    }

    /// <summary>« Thèmes » de « Gestion des droits », pour les joueurs.</summary>
    private void OpenThemes(bool open)
    {
        using var db = _db.NewContext();
        db.SiteSettings.Where(s => s.Key == MenuRightsService.SettingKey).ExecuteDelete();
        var rights = MenuRights.AllOpen with { FeaturesForPlayers = open ? new HashSet<string> { SiteFeatures.Themes } : new HashSet<string>() };
        db.SiteSettings.Add(new SiteSetting { Key = MenuRightsService.SettingKey, Value = MenuRightsService.Serialize(rights), UpdatedAt = DateTime.UtcNow });
        db.SaveChanges();
    }

    [Fact]
    public async Task Theme_IsForAdministratorsOnly_WhileThemesAreClosed()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var pierre = (await _accounts.RegisterAsync(AdminPseudo, "pierre@kanto.fr", Password, NewCode())).User!; // administrateur
        Assert.False(await _accounts.CanChooseThemeAsync(sacha.Id));
        Assert.True(await _accounts.CanChooseThemeAsync(pierre.Id));
        Assert.Equal(new AccountResult(false, "Le choix du thème n'est pas ouvert."), await _accounts.SetThemeAsync(sacha.Id, SiteThemes.Pokedex));
        Assert.True((await _accounts.SetThemeAsync(pierre.Id, SiteThemes.Pokedex)).Ok);
        Assert.Equal(SiteThemes.Pokedex, await _accounts.ThemeAsync(pierre.Id));

        // Un thème choisi avant la fermeture : ignoré aussitôt, effacé au démarrage ; celui de l'administrateur reste.
        OpenThemes(true);
        Assert.True((await _accounts.SetThemeAsync(sacha.Id, SiteThemes.Classic)).Ok);
        await using var db = _db.NewContext();
        await MenuRightsService.ResetClosedThemesAsync(db); // ouverts : rien d'effacé
        Assert.Equal(SiteThemes.Classic, await _accounts.ThemeAsync(sacha.Id));
        OpenThemes(false);
        Assert.Equal(SiteThemes.Ardoise, await _accounts.ThemeAsync(sacha.Id));
        await MenuRightsService.ResetClosedThemesAsync(db);
        var themes = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.Theme);
        Assert.Null(themes[sacha.Id]);
        Assert.Equal(SiteThemes.Pokedex, themes[pierre.Id]);
    }

    [Theory]
    [InlineData("Red1", "Redl", true)]
    [InlineData("RED1", "redl", true)] // majuscules indifférentes
    [InlineData("O0O", "ooo", true)]
    [InlineData("Marion", "rnarion", true)]
    [InlineData("Ｓacha", "Sacha", true)] // pleine chasse
    [InlineData("Éloïse", "Eloise", false)] // les accents se voient
    [InlineData("Red2", "Red3", false)]
    [InlineData("サトシ", "サトル", false)]
    [InlineData("Sacha", "Ondine", false)]
    public void LookalikeNames_CompareWhatIsRead(string a, string b, bool alike)
    {
        Assert.Equal(alike, LookalikeNames.AreAlike(a, b));
        Assert.True(LookalikeNames.Count > 4000);
    }
}
