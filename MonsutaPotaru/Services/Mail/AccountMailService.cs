using System.Net;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services.Mail;

/// <summary>
/// Mails du compte et leurs liens : confirmation de l'adresse (inscription, « Profil »), mot de passe oublié, changement
/// d'adresse (la nouvelle ne remplace l'ancienne qu'au clic sur le lien). Les mails partent par <see cref="MailQueue"/> :
/// la page répond sans attendre Gmail. Jetons : <see cref="AccountTokens"/>. Le lien de mot de passe ne part qu'à une
/// adresse confirmée, et la page dit toujours la même chose (<see cref="ForgotPasswordMessage"/>) : elle ne révèle
/// jamais si une adresse a un compte. Les liens mènent à l'adresse des réglages (<see cref="SiteInfo.MailLinkBase"/>), pas à
/// celle de la requête (les paramètres <c>baseUri</c>, qui ne servent qu'en développement).
/// </summary>
public sealed class AccountMailService(UserManager<ApplicationUser> userManager, AccountService accounts, MailQueue queue,
    AccountLimiter limiter, IDbContextFactory<ApplicationDbContext> dbFactory, AccountRestrictions restrictions, SiteInfo site,
    ILogger<AccountMailService> logger)
{
    public const string ConfirmEmailPage = "Account/ConfirmEmail";
    public const string ResetPasswordPage = "Account/ResetPassword";

    private static readonly string ResetMinutes = $"{AccountTokens.PasswordResetLifespan.TotalMinutes:0} minutes";
    private static readonly string ConfirmationHours = $"{AccountTokens.ConfirmationLifespan.TotalHours:0} heures";

    /// <summary>Réponse de « Mot de passe oublié », que l'adresse ait un compte ou non.</summary>
    public static readonly string ForgotPasswordMessage =
        $"Si un compte a confirmé cette adresse, un lien vient d'y partir : il marche {ResetMinutes}, une seule fois. " +
        "Pense à regarder dans les spams. Adresse jamais confirmée ? Demande à l'administrateur du site.";

    /// <summary>Lien de mot de passe faux, déjà utilisé ou trop vieux.</summary>
    public static readonly string InvalidResetLinkMessage =
        $"Ce lien ne marche plus : il ne sert qu'une fois, pendant {ResetMinutes}. Redemandes-en un (« Mot de passe oublié ? » sur la page de connexion, ou à l'administrateur).";

    /// <summary>Lien de confirmation faux, déjà utilisé, trop vieux, ou d'avant un changement de mot de passe.</summary>
    public static readonly string InvalidConfirmationLinkMessage =
        $"Ce lien ne marche plus : il a déjà servi, il a plus de {ConfirmationHours}, ou ton mot de passe a changé depuis. " +
        "Redemandes-en un depuis « Mon compte » › « Profil ».";

    /// <summary>Site sans nom de domaine (<c>DOMAIN</c>) : aucun lien sûr à envoyer.</summary>
    public const string NoAddressMessage = "Les mails sont coupés : le site n'a pas encore d'adresse. Préviens l'administrateur.";

    // ---- Confirmation de l'adresse ----

    /// <summary>
    /// Envoie le lien de confirmation à l'adresse du compte (inscription, bouton de « Profil »). Au plus
    /// <see cref="AccountLimiter.AccountMailsPerHour"/> mails par heure et par compte.
    /// </summary>
    public async Task<AccountResult> SendConfirmationAsync(ApplicationUser user, string baseUri)
    {
        if (user.EmailConfirmed)
            return new(false, "Ton adresse mail est déjà confirmée.");
        if (LinkBase(baseUri) is not { } address)
            return new(false, NoAddressMessage);
        if (!limiter.TryAccountMail(user.Id))
            return new(false, AccountLimiter.TooManyAccountMailsMessage);

        var code = Encode(await userManager.GenerateEmailConfirmationTokenAsync(user));
        var link = $"{address}{ConfirmEmailPage}?userId={Uri.EscapeDataString(user.Id)}&code={code}";
        queue.Enqueue(Mail(user.Email!, "confirmation de l'adresse", "Confirme ton adresse mail", user,
            "Pour confirmer ton adresse mail sur Monsuta Potaru, ouvre ce lien :",
            link, $"Il marche {ConfirmationHours}. Une fois l'adresse confirmée, « Mot de passe oublié » pourra t'aider.",
            "Tu n'as pas de compte sur Monsuta Potaru ? Ignore ce mail."));
        return new(true, $"Un lien de confirmation vient de partir à {user.Email} : il marche {ConfirmationHours}. Pense à regarder dans les spams.", user);
    }

    /// <summary>Lien de confirmation ouvert : l'adresse du compte est confirmée.</summary>
    public async Task<AccountResult> ConfirmEmailAsync(string? userId, string? code)
    {
        if (await FindAsync(userId) is not { } user || Decode(code) is not { } token)
            return new(false, InvalidConfirmationLinkMessage);
        var result = await userManager.ConfirmEmailAsync(user, token);
        if (!result.Succeeded)
            return new(false, InvalidConfirmationLinkMessage);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : adresse mail confirmée.", user.Id);
        return new(true, "Ton adresse mail est confirmée : « Mot de passe oublié » pourra t'aider si besoin.", user);
    }

    // ---- Mot de passe oublié ----

    /// <summary>
    /// Envoie un lien de mot de passe si l'adresse est celle d'un compte qui l'a confirmée (et sans dépasser
    /// <see cref="AccountLimiter.AccountMailsPerHour"/> mails par heure à ce compte). Rien sinon. Réponse toujours la même :
    /// <see cref="ForgotPasswordMessage"/>. La limite par adresse IP est vérifiée par la page avant.
    /// </summary>
    public async Task<string> ForgotPasswordAsync(string email, string baseUri)
    {
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is { EmailConfirmed: true } && LinkBase(baseUri) is { } address && limiter.TryAccountMail(user.Id))
        {
            var link = ResetPasswordLink(address, user.Id, await userManager.GeneratePasswordResetTokenAsync(user));
            queue.Enqueue(Mail(user.Email!, "mot de passe oublié", "Mot de passe oublié", user,
                "Pour choisir un nouveau mot de passe sur Monsuta Potaru, ouvre ce lien :",
                link, $"Il marche {ResetMinutes}, une seule fois.",
                "Tu n'as rien demandé ? Ignore ce mail : ton mot de passe ne change pas."));
            if (logger.IsEnabled(LogLevel.Information))
                logger.LogInformation("Compte {User} : lien de mot de passe envoyé.", user.Id);
        }
        return ForgotPasswordMessage;
    }

    /// <summary>
    /// Nouveau mot de passe choisi avec le lien reçu. Le lien ne sert qu'une fois (le tampon de sécurité change : les
    /// autres connexions du compte s'arrêtent aussi) ; le blocage après des mauvais mots de passe est levé, et les
    /// consoles 3DS sont déliées, comme pour un changement de mot de passe.
    /// </summary>
    public async Task<AccountResult> ResetPasswordAsync(string? userId, string? code, string newPassword)
    {
        if (await FindAsync(userId) is not { } user || Decode(code) is not { } token)
            return new(false, InvalidResetLinkMessage);
        var result = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!result.Succeeded)
        {
            var invalidLink = result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken));
            return new(false, invalidLink ? InvalidResetLinkMessage : AccountService.Describe(result));
        }

        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            await db.Users.Where(u => u.Id == user.Id)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.AccessFailedCount, 0).SetProperty(x => x.LockoutEnd, (DateTimeOffset?)null));
        }
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : mot de passe changé par le lien reçu par mail.", user.Id);
        restrictions.SecurityStampChanged(user.Id, user.SecurityStamp);
        return new(true, "Ton mot de passe a été changé : connecte-toi avec lui." + await accounts.UnlinkConsolesAsync(user.Id), user);
    }

    // ---- Changement d'adresse ----

    /// <summary>
    /// Demande de changement d'adresse, après vérification du mot de passe : un lien part vers la nouvelle adresse, qui ne
    /// remplace l'ancienne qu'à son ouverture (<see cref="ConfirmEmailChangeAsync"/>). Au plus
    /// <see cref="AccountLimiter.EmailChangesPerHour"/> demandes par heure. Adresse d'un autre compte : rien ne part, et la
    /// réponse est la même (elle ne dit pas qui a un compte).
    /// </summary>
    public async Task<AccountResult> RequestEmailChangeAsync(ApplicationUser user, string newEmail, string password, string baseUri)
    {
        if (await accounts.CheckPasswordAsync(user, password) is not PasswordCheck.Ok and var refused)
            return new(false, AccountService.PasswordCheckMessage(refused));
        if (!limiter.TryEmailChange(user.Id))
            return new(false, AccountLimiter.TooManyEmailChangesMessage);
        newEmail = newEmail.Trim();
        if (IsOwnEmail(user, newEmail))
            return new(false, OwnEmailMessage);
        if (LinkBase(baseUri) is not { } address)
            return new(false, NoAddressMessage);
        var asked = new AccountResult(true, $"Si aucun compte n'a cette adresse, un lien vient de partir à {newEmail} : ouvre-le dans les " +
            $"{ConfirmationHours} pour changer d'adresse. D'ici là, tu te connectes toujours avec {user.Email}.", user);
        if (await userManager.FindByEmailAsync(newEmail) is not null)
            return asked;

        var code = Encode(await userManager.GenerateChangeEmailTokenAsync(user, newEmail));
        var link = $"{address}{ConfirmEmailPage}?userId={Uri.EscapeDataString(user.Id)}&email={Uri.EscapeDataString(newEmail)}&code={code}";
        queue.Enqueue(Mail(newEmail, "changement d'adresse", "Confirme ta nouvelle adresse mail", user,
            "Pour que cette adresse devienne celle de ton compte Monsuta Potaru, ouvre ce lien :",
            link, $"Il marche {ConfirmationHours}. D'ici là, ton ancienne adresse reste celle du compte.",
            "Tu n'as rien demandé ? Ignore ce mail : rien ne change."));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : changement d'adresse demandé.", user.Id);
        return asked;
    }

    /// <summary>
    /// Lien de changement d'adresse ouvert : la nouvelle adresse remplace l'ancienne, confirmée. Les consoles 3DS sont
    /// déliées, et le tampon de sécurité change (les autres connexions du compte s'arrêtent).
    /// </summary>
    public async Task<AccountResult> ConfirmEmailChangeAsync(string? userId, string? newEmail, string? code)
    {
        if (await FindAsync(userId) is not { } user || Decode(code) is not { } token || string.IsNullOrWhiteSpace(newEmail))
            return new(false, InvalidConfirmationLinkMessage);
        newEmail = newEmail.Trim();
        if (IsOwnEmail(user, newEmail))
            return new(false, OwnEmailMessage);
        // Vérifié avant : un refus d'Identity laisserait la nouvelle adresse sur l'objet du compte. L'adresse a pu être prise
        // par un autre compte depuis la demande (celui qui ouvre le lien reçoit ses mails : on peut le lui dire).
        if (await userManager.FindByEmailAsync(newEmail) is not null)
            return new(false, userManager.ErrorDescriber.DuplicateEmail(newEmail).Description);
        var result = await userManager.ChangeEmailAsync(user, newEmail, token);
        if (!result.Succeeded)
            return new(false, InvalidConfirmationLinkMessage);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : adresse mail changée.", user.Id);
        restrictions.SecurityStampChanged(user.Id, user.SecurityStamp);
        return new(true, "Ton adresse mail a été changée : utilise-la pour te connecter." + await accounts.UnlinkConsolesAsync(user.Id), user);
    }

    private const string OwnEmailMessage = "C'est déjà ton adresse mail.";

    private static bool IsOwnEmail(ApplicationUser user, string newEmail) =>
        string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Lien de la page « Nouveau mot de passe » avec son jeton : celui du mail « Mot de passe oublié », et celui qu'un
    /// administrateur donne au joueur (<see cref="ModerationService.PasswordLinkAsync"/>).
    /// </summary>
    public static string ResetPasswordLink(string baseUri, string userId, string token) =>
        $"{baseUri}{ResetPasswordPage}?userId={Uri.EscapeDataString(userId)}&code={Encode(token)}";

    // ---- Outils ----

    /// <summary>Début du lien (<see cref="SiteInfo.MailLinkBase"/>) ; sans adresse, l'administrateur le lit dans le journal des erreurs.</summary>
    private string? LinkBase(string requestAddress)
    {
        var address = site.MailLinkBase(requestAddress);
        if (address is null)
            logger.LogError("Mail non envoyé : le site n'a pas de nom de domaine (DOMAIN du fichier .env) à mettre dans ses liens.");
        return address;
    }

    private async Task<ApplicationUser?> FindAsync(string? userId) =>
        string.IsNullOrEmpty(userId) ? null : await userManager.FindByIdAsync(userId);

    /// <summary>Jeton d'Identity écrit dans un lien (Base64 sans « + », « / » ni « = »).</summary>
    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    /// <summary>Jeton lu dans un lien, ou null s'il est illisible.</summary>
    private static string? Decode(string? code)
    {
        if (string.IsNullOrEmpty(code))
            return null;
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        }
        catch (FormatException)
        {
            return null; // lien abîmé (copié en partie) : refusé comme un lien faux
        }
    }

    /// <summary>
    /// Mail en texte et en HTML : salutation (le pseudo, si le compte en a un), une phrase, le lien, sa durée, et que faire
    /// si on n'a rien demandé. Le pseudo est échappé dans le HTML.
    /// </summary>
    internal static SiteMail Mail(string to, string kind, string subject, ApplicationUser user, string intro, string link,
        string validity, string notYou)
    {
        var hello = AccountService.HasPseudo(user.UserName) ? $"Bonjour {user.UserName}," : "Bonjour,";
        var text = $"{hello}\n\n{intro}\n{link}\n\n{validity}\n\n{notYou}\n\nMonsuta Potaru\n";
        var html = $"""
            <p>{WebUtility.HtmlEncode(hello)}</p>
            <p>{WebUtility.HtmlEncode(intro)}</p>
            <p><a href="{WebUtility.HtmlEncode(link)}">{WebUtility.HtmlEncode(subject)}</a></p>
            <p>{WebUtility.HtmlEncode(validity)}</p>
            <p>{WebUtility.HtmlEncode(notYou)}</p>
            <p>Monsuta Potaru</p>
            """;
        return new(to, $"Monsuta Potaru : {char.ToLowerInvariant(subject[0])}{subject[1..]}", text, html, kind);
    }
}
