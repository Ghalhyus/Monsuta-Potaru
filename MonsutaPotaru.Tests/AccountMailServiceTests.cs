using System.Text.RegularExpressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Mails du compte (<see cref="AccountMailService"/>) : confirmation de l'adresse, mot de passe oublié, changement
/// d'adresse. Les mails sont lus dans la file (<see cref="MailQueue"/>), leurs liens ouverts comme le ferait le joueur.
/// </summary>
public sealed partial class AccountServiceTests
{
    private const string BaseUri = "https://monsuta.test/";

    /// <summary>Mails mis en file depuis la dernière lecture.</summary>
    private List<SiteMail> SentMails()
    {
        var mails = new List<SiteMail>();
        while (_queue.Reader.TryRead(out var mail))
            mails.Add(mail);
        return mails;
    }

    /// <summary>Le seul mail mis en file depuis la dernière lecture, envoyé à <paramref name="to"/>.</summary>
    private SiteMail SingleMail(string to)
    {
        var mail = Assert.Single(SentMails());
        Assert.Equal(to, mail.To);
        return mail;
    }

    /// <summary>Paramètres du lien du mail, qui mène à <paramref name="page"/> du site (le même lien en texte et en HTML).</summary>
    internal static Dictionary<string, string> LinkOf(SiteMail mail, string page)
    {
        var link = Regex.Match(mail.Text, @"https://\S+").Value;
        Assert.StartsWith($"{BaseUri}{page}?", link);
        Assert.Contains($"href=\"{System.Net.WebUtility.HtmlEncode(link)}\"", mail.Html);
        return QueryHelpers.ParseQuery(new Uri(link).Query).ToDictionary(p => p.Key, p => p.Value.ToString());
    }

    /// <summary>Compte inscrit, adresse confirmée par le lien reçu.</summary>
    private async Task<ApplicationUser> ConfirmedAsync(string pseudo, string email)
    {
        var user = (await _accounts.RegisterAsync(pseudo, email, Password, NewCode())).User!;
        Assert.True((await _mails.SendConfirmationAsync(user, BaseUri)).Ok);
        var link = LinkOf(SingleMail(email), AccountMailService.ConfirmEmailPage);
        Assert.True((await _mails.ConfirmEmailAsync(link["userId"], link["code"])).Ok);
        return (await _users.FindByIdAsync(user.Id))!;
    }

    // ---------- Confirmation de l'adresse ----------

    [Fact]
    public async Task Confirmation_TheLinkConfirmsTheAddress_Once()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.False(sacha.EmailConfirmed); // inscrit, pas encore confirmé (le site reste ouvert : RequireConfirmedAccount faux)
        Assert.Empty(SentMails()); // c'est la page d'inscription qui envoie le lien

        var sent = await _mails.SendConfirmationAsync(sacha, BaseUri);
        Assert.Equal("Un lien de confirmation vient de partir à sacha@kanto.fr : il marche 24 heures. Pense à regarder dans les spams.", sent.Message);
        var mail = SingleMail("sacha@kanto.fr");
        Assert.Equal("Monsuta Potaru : confirme ton adresse mail", mail.Subject);
        Assert.StartsWith("Bonjour Sacha,", mail.Text);
        var link = LinkOf(mail, AccountMailService.ConfirmEmailPage);
        Assert.Equal(sacha.Id, link["userId"]);

        // Lien abîmé, d'un autre compte ou sans code : refusés, l'adresse reste à confirmer.
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;
        foreach (var (userId, code) in new[] { (sacha.Id, link["code"][..^4]), (ondine.Id, link["code"]), (sacha.Id, "%%%"), ("inconnu", link["code"]), (sacha.Id, "") })
            Assert.Equal(AccountMailService.InvalidConfirmationLinkMessage, (await _mails.ConfirmEmailAsync(userId, code)).Message);
        Assert.False((await _users.FindByIdAsync(sacha.Id))!.EmailConfirmed);

        var confirmed = await _mails.ConfirmEmailAsync(link["userId"], link["code"]);
        Assert.True(confirmed.Ok, confirmed.Message);
        Assert.True((await _users.FindByIdAsync(sacha.Id))!.EmailConfirmed);

        // Déjà confirmée : plus de mail.
        Assert.Equal("Ton adresse mail est déjà confirmée.", (await _mails.SendConfirmationAsync((await _users.FindByIdAsync(sacha.Id))!, BaseUri)).Message);
        Assert.Empty(SentMails());
    }

    [Fact]
    public async Task Confirmation_AnOldAccountWithoutPseudo_IsGreetedWithoutItsAddress()
    {
        var old = new ApplicationUser { UserName = "pierre@argenta.fr", Email = "pierre@argenta.fr" };
        Assert.True((await _users.CreateAsync(old, Password)).Succeeded);

        Assert.True((await _mails.SendConfirmationAsync(old, BaseUri)).Ok);
        Assert.StartsWith("Bonjour,\n", SingleMail("pierre@argenta.fr").Text);
    }

    [Fact]
    public async Task AccountMails_AreLimited_PerAccount()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;

        for (int i = 0; i < AccountLimiter.AccountMailsPerHour; i++)
            Assert.True((await _mails.SendConfirmationAsync(sacha, BaseUri)).Ok);
        Assert.Equal(AccountLimiter.AccountMailsPerHour, SentMails().Count);
        Assert.Equal(AccountLimiter.TooManyAccountMailsMessage, (await _mails.SendConfirmationAsync(sacha, BaseUri)).Message);
        Assert.Empty(SentMails());
        Assert.True((await _mails.SendConfirmationAsync(ondine, BaseUri)).Ok); // un autre compte n'est pas gêné
        SingleMail("ondine@azuria.fr");
    }

    // ---------- Mot de passe oublié ----------

    [Fact]
    public async Task ForgotPassword_SendsALink_OnlyToAConfirmedAddress_AndAlwaysAnswersTheSame()
    {
        await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode()); // adresse pas confirmée
        await ConfirmedAsync("Ondine", "ondine@azuria.fr");

        // Adresse inconnue, ou pas confirmée : rien ne part, la même réponse.
        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync("pierre@argenta.fr", BaseUri));
        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync("sacha@kanto.fr", BaseUri));
        Assert.Empty(SentMails());

        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync(" Ondine@Azuria.fr ", BaseUri));
        var mail = SingleMail("ondine@azuria.fr");
        Assert.Equal("Monsuta Potaru : mot de passe oublié", mail.Subject);
        Assert.Contains("Il marche 15 minutes, une seule fois.", mail.Text);
        LinkOf(mail, AccountMailService.ResetPasswordPage);

        // Les mails de mot de passe comptent avec ceux de confirmation : la limite atteinte, plus rien ne part.
        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync("ondine@azuria.fr", BaseUri));
        Assert.Single(SentMails()); // confirmation, 2 liens : 3 mails à Ondine dans l'heure
        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync("ondine@azuria.fr", BaseUri));
        Assert.Empty(SentMails());
    }

    [Fact]
    public async Task ResetPassword_WithTheLink_ChangesThePassword_Once_AndUnlocksTheAccount()
    {
        var sacha = await ConfirmedAsync("Sacha", "sacha@kanto.fr");
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;
        await LinkConsolesAsync(sacha.Id, ondine.Id);
        for (int i = 0; i < AccountService.MaxFailedLogins; i++) // compte bloqué par de mauvais mots de passe
            Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", "Mauvais-1"));
        await _mails.ForgotPasswordAsync("sacha@kanto.fr", BaseUri);
        var link = LinkOf(SingleMail("sacha@kanto.fr"), AccountMailService.ResetPasswordPage);

        // Lien d'un autre compte, ou abîmé : refusé. Mot de passe trop faible : refusé, le lien sert encore.
        Assert.Equal(AccountMailService.InvalidResetLinkMessage, (await _mails.ResetPasswordAsync(ondine.Id, link["code"], "Nouveau-mot-2")).Message);
        Assert.Equal(AccountMailService.InvalidResetLinkMessage, (await _mails.ResetPasswordAsync(link["userId"], "%%%", "Nouveau-mot-2")).Message);
        Assert.Contains("au moins 12 caractères", (await _mails.ResetPasswordAsync(link["userId"], link["code"], "Court-1")).Message);

        var reset = await _mails.ResetPasswordAsync(link["userId"], link["code"], "Nouveau-mot-2");
        Assert.True(reset.Ok, reset.Message);
        Assert.Equal("Ton mot de passe a été changé : connecte-toi avec lui. Tes 2 consoles 3DS ont été déliées : relie-les à nouveau (« Synchronisation 3DS »).", reset.Message);
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@kanto.fr", "Nouveau-mot-2"))?.Id); // débloqué
        Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", Password));
        Assert.Equal(0, await ConsolesOfAsync(sacha.Id));
        Assert.Equal(1, await ConsolesOfAsync(ondine.Id));

        // Le lien ne sert qu'une fois.
        Assert.Equal(AccountMailService.InvalidResetLinkMessage, (await _mails.ResetPasswordAsync(link["userId"], link["code"], "Encore-autre-3")).Message);
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@kanto.fr", "Nouveau-mot-2"))?.Id);
    }

    [Fact]
    public void Links_LastFifteenMinutesForAPassword_AndADayForAnAddress()
    {
        Assert.Equal(PasswordResetTokenProvider.ProviderName, _provider.GetRequiredService<IOptions<IdentityOptions>>().Value.Tokens.PasswordResetTokenProvider);
        Assert.Equal(TimeSpan.FromMinutes(15), _provider.GetRequiredService<IOptions<PasswordResetTokenProviderOptions>>().Value.TokenLifespan);
        Assert.Equal(TimeSpan.FromHours(24), _provider.GetRequiredService<IOptions<DataProtectionTokenProviderOptions>>().Value.TokenLifespan);
    }

    [Fact]
    public async Task ResetPassword_TooOldALink_IsRefused()
    {
        var sacha = await ConfirmedAsync("Sacha", "sacha@kanto.fr");
        await _mails.ForgotPasswordAsync("sacha@kanto.fr", BaseUri);
        var link = LinkOf(SingleMail("sacha@kanto.fr"), AccountMailService.ResetPasswordPage);
        var token = System.Text.Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(link["code"]));

        // Le même jeton, lu par le même fournisseur réglé pour une durée déjà passée : refusé.
        var expired = new PasswordResetTokenProvider(_provider.GetRequiredService<IDataProtectionProvider>(),
            Options.Create(new PasswordResetTokenProviderOptions { TokenLifespan = TimeSpan.FromSeconds(-1) }),
            NullLogger<DataProtectorTokenProvider<ApplicationUser>>.Instance);
        Assert.False(await expired.ValidateAsync(UserManager<ApplicationUser>.ResetPasswordTokenPurpose, token, _users, sacha));
        Assert.True(await _provider.GetRequiredService<PasswordResetTokenProvider>()
            .ValidateAsync(UserManager<ApplicationUser>.ResetPasswordTokenPurpose, token, _users, sacha));
    }

    // ---------- Changement d'adresse ----------

    [Fact]
    public async Task ChangeEmail_NeedsThePassword_AFreeAddress_AndTheLinkSentToIt()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.True((await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).Ok);

        Assert.Equal("Mot de passe incorrect.", (await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", "Mauvais-1", BaseUri)).Message);
        Assert.Equal("C'est déjà ton adresse mail.", (await _mails.RequestEmailChangeAsync(sacha, "SACHA@kanto.fr", Password, BaseUri)).Message);
        Assert.Empty(SentMails());

        // Demandée : le lien part à la nouvelle adresse, l'ancienne reste celle du compte jusqu'à son ouverture.
        var asked = await _mails.RequestEmailChangeAsync(sacha, " sacha@johto.fr ", Password, BaseUri);
        Assert.Equal("Si aucun compte n'a cette adresse, un lien vient de partir à sacha@johto.fr : ouvre-le dans les 24 heures " +
            "pour changer d'adresse. D'ici là, tu te connectes toujours avec sacha@kanto.fr.", asked.Message);
        var link = LinkOf(SingleMail("sacha@johto.fr"), AccountMailService.ConfirmEmailPage);
        Assert.Equal("sacha@johto.fr", link["email"]);
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@kanto.fr", Password))?.Id);
        Assert.Null(await _accounts.FindForLoginAsync("sacha@johto.fr", Password));

        // Lien trafiqué (une autre adresse que celle du lien) : refusé.
        Assert.Equal(AccountMailService.InvalidConfirmationLinkMessage,
            (await _mails.ConfirmEmailChangeAsync(link["userId"], "pirate@exemple.fr", link["code"])).Message);

        var changed = await _mails.ConfirmEmailChangeAsync(link["userId"], link["email"], link["code"]);
        Assert.Equal("Ton adresse mail a été changée : utilise-la pour te connecter.", changed.Message);
        var account = (await _users.FindByIdAsync(sacha.Id))!;
        Assert.Equal("sacha@johto.fr", account.Email);
        Assert.True(account.EmailConfirmed); // le lien venait d'elle
        Assert.Equal("Sacha", account.UserName); // le pseudo ne bouge pas
        Assert.Equal(sacha.Id, (await _accounts.FindForLoginAsync("sacha@johto.fr", Password))?.Id);
        Assert.Null(await _accounts.FindForLoginAsync("sacha@kanto.fr", Password));

        // Le lien ne resert pas.
        Assert.False((await _mails.ConfirmEmailChangeAsync(link["userId"], link["email"], link["code"])).Ok);
    }

    [Fact]
    public async Task ChangeEmail_ToATakenAddress_AnswersTheSame_AndSendsNothing()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.True((await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).Ok);

        var free = await _mails.RequestEmailChangeAsync(sacha, "libre@johto.fr", Password, BaseUri);
        SingleMail("libre@johto.fr");
        var taken = await _mails.RequestEmailChangeAsync(sacha, "ondine@azuria.fr", Password, BaseUri);

        // La réponse ne dit pas qui a un compte sur le site.
        Assert.Equal(free.Ok, taken.Ok);
        Assert.Equal(free.Message.Replace("libre@johto.fr", "ondine@azuria.fr"), taken.Message);
        Assert.Empty(SentMails());
    }

    /// <summary>
    /// Adresse des liens : celle du réglage, jamais celle de la requête (l'en-tête Host, qu'un pirate choisit : le lien de
    /// mot de passe mènerait chez lui avec son jeton).
    /// </summary>
    [Fact]
    public async Task Links_LeadToTheAddressOfTheSettings_NotToTheOneOfTheRequest()
    {
        const string forged = "https://pirate.exemple/";
        await ConfirmedAsync("Ondine", "ondine@azuria.fr");
        await _mails.ForgotPasswordAsync("ondine@azuria.fr", forged);
        LinkOf(SingleMail("ondine@azuria.fr"), AccountMailService.ResetPasswordPage);

        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        await _mails.SendConfirmationAsync(sacha, forged);
        LinkOf(SingleMail("sacha@kanto.fr"), AccountMailService.ConfirmEmailPage);
        await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, forged);
        LinkOf(SingleMail("sacha@johto.fr"), AccountMailService.ConfirmEmailPage);
    }

    /// <summary>Site sans nom de domaine, hors développement : aucun lien sûr à donner, donc aucun mail.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(":80")] // valeur par défaut de Caddy : tous les noms
    public async Task WithoutADomain_NoLinkIsSent(string domain)
    {
        await ConfirmedAsync("Ondine", "ondine@azuria.fr");
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        _provider.GetRequiredService<IConfiguration>()["Bank:Domain"] = domain;

        Assert.Equal(AccountMailService.NoAddressMessage, (await _mails.SendConfirmationAsync(sacha, BaseUri)).Message);
        Assert.Equal(AccountMailService.NoAddressMessage, (await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, BaseUri)).Message);
        Assert.Equal(AccountMailService.ForgotPasswordMessage, await _mails.ForgotPasswordAsync("ondine@azuria.fr", BaseUri)); // ne dit rien du compte
        Assert.Empty(SentMails());
    }

    [Fact]
    public async Task ChangeEmail_AnAddressTakenMeanwhile_IsRefused()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        Assert.True((await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, BaseUri)).Ok);
        var link = LinkOf(SingleMail("sacha@johto.fr"), AccountMailService.ConfirmEmailPage);
        Assert.True((await _accounts.RegisterAsync("Ondine", "sacha@johto.fr", Password, NewCode())).Ok);

        Assert.Equal("L'adresse mail « sacha@johto.fr » a déjà un compte.",
            (await _mails.ConfirmEmailChangeAsync(link["userId"], link["email"], link["code"])).Message);
        Assert.Equal("sacha@kanto.fr", (await _users.FindByIdAsync(sacha.Id))!.Email);
    }

    [Fact]
    public async Task ChangeEmail_IsLimited_PerAccount()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        var ondine = (await _accounts.RegisterAsync("Ondine", "ondine@azuria.fr", Password, NewCode())).User!;

        // Chaque demande peut faire partir un mail : limité, pour qu'on ne puisse pas en envoyer des milliers.
        for (int i = 0; i < AccountLimiter.EmailChangesPerHour; i++)
            Assert.True((await _mails.RequestEmailChangeAsync(sacha, "ondine@azuria.fr", Password, BaseUri)).Ok);
        Assert.Equal(AccountLimiter.TooManyEmailChangesMessage, (await _mails.RequestEmailChangeAsync(sacha, "sacha@johto.fr", Password, BaseUri)).Message);
        Assert.Empty(SentMails());

        Assert.True((await _mails.RequestEmailChangeAsync(ondine, "ondine@johto.fr", Password, BaseUri)).Ok); // un autre compte n'est pas gêné
        SingleMail("ondine@johto.fr");
    }

    [Fact]
    public async Task APasswordChange_VoidsTheConfirmationLinksSentBefore()
    {
        var sacha = (await _accounts.RegisterAsync("Sacha", "sacha@kanto.fr", Password, NewCode())).User!;
        await _mails.SendConfirmationAsync(sacha, BaseUri);
        var link = LinkOf(SingleMail("sacha@kanto.fr"), AccountMailService.ConfirmEmailPage);

        Assert.True((await _accounts.ChangePasswordAsync(sacha, Password, "Nouveau-mot-2")).Ok);
        Assert.Equal(AccountMailService.InvalidConfirmationLinkMessage, (await _mails.ConfirmEmailAsync(link["userId"], link["code"])).Message);
    }
}

/// <summary>Envoi des mails en tâche de fond (<see cref="MailDispatcher"/>) et sans compte d'envoi (<see cref="LogMailSender"/>).</summary>
public sealed class MailDispatcherTests
{
    private static SiteMail Mail(string kind) => new("sacha@kanto.fr", "Sujet", "Texte du lien", "<p>Texte</p>", kind);

    /// <summary>Envoi qui échoue pour la sorte « panne », retient les autres.</summary>
    private sealed class FlakySender : IMailSender
    {
        public List<SiteMail> Sent { get; } = [];

        public Task SendAsync(SiteMail mail, CancellationToken cancellationToken)
        {
            if (mail.Kind == "panne")
                throw new InvalidOperationException("Gmail injoignable");
            Sent.Add(mail);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task AFailedMail_IsLoggedAsAnError_WithoutTheAddress_AndTheNextOnesGo()
    {
        var logs = new RecordingLogger<MailDispatcher>();
        var sender = new FlakySender();
        var queue = new MailQueue(NullLogger<MailQueue>.Instance);
        using var dispatcher = new MailDispatcher(queue, sender, logs);
        await dispatcher.StartAsync(CancellationToken.None);

        queue.Enqueue(Mail("panne"));
        queue.Enqueue(Mail("mot de passe oublié"));
        for (var waited = 0; sender.Sent.Count == 0 && waited < 5000; waited += 20)
            await Task.Delay(20);
        await dispatcher.StopAsync(CancellationToken.None);

        Assert.Equal("mot de passe oublié", Assert.Single(sender.Sent).Kind);
        var error = Assert.Single(logs.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal("Mail « panne » non envoyé.", error.Message); // journal des erreurs : jamais l'adresse du joueur
        Assert.IsType<InvalidOperationException>(error.Exception);
    }

    [Fact]
    public void TheQueue_DropsMails_BeyondItsCapacity_AndSaysSo()
    {
        var logs = new RecordingLogger<MailQueue>();
        var queue = new MailQueue(logs);
        for (int i = 0; i <= MailQueue.Capacity; i++)
            queue.Enqueue(Mail("confirmation"));

        Assert.Equal(MailQueue.Capacity, queue.Reader.Count);
        Assert.Equal(LogLevel.Error, Assert.Single(logs.Entries).Level);
    }

    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    public async Task WithoutAnAccount_TheMailGoesToTheLog_WithItsLinkInDevelopmentOnly(string environment, bool linkLogged)
    {
        var logs = new RecordingLogger<LogMailSender>();
        var env = new TestDatabase.FakeEnvironment { EnvironmentName = environment };

        await new LogMailSender(env, logs).SendAsync(Mail("mot de passe oublié"), CancellationToken.None);

        var entry = Assert.Single(logs.Entries);
        Assert.Equal(linkLogged, entry.Message.Contains("Texte du lien"));
        Assert.Equal(linkLogged, entry.Message.Contains("sacha@kanto.fr"));
    }

    [Fact]
    public void Settings_ReadTheGmailAccount_AndDropTheSpacesOfTheAppPassword()
    {
        static MailSettings Of(Dictionary<string, string?> values) =>
            new(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

        var none = Of([]);
        Assert.False(none.IsConfigured);
        Assert.Equal(("smtp.gmail.com", 587), (none.Host, none.Port));

        var gmail = Of(new() { ["Mail:Address"] = " site@gmail.com ", ["Mail:Password"] = "abcd efgh ijkl mnop", ["Mail:Port"] = "465" });
        Assert.True(gmail.IsConfigured);
        Assert.Equal(("site@gmail.com", "abcdefghijklmnop", 465), (gmail.Address, gmail.Password, gmail.Port));
        Assert.False(Of(new() { ["Mail:Address"] = "site@gmail.com" }).IsConfigured);
    }
}
