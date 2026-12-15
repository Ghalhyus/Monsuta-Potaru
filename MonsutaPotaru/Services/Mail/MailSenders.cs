using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace MonsutaPotaru.Services.Mail;

/// <summary>Envoi d'un mail (<see cref="MailDispatcher"/>) : par Gmail (<see cref="SmtpMailSender"/>) ou dans le journal.</summary>
public interface IMailSender
{
    Task SendAsync(SiteMail mail, CancellationToken cancellationToken);
}

/// <summary>
/// Envoi par SMTP (MailKit) avec le compte de <see cref="MailSettings"/> : Gmail et son mot de passe d'application.
/// Port 465 : chiffré dès la connexion ; tout autre (587) : STARTTLS. Une connexion par mail (quelques mails par jour).
/// </summary>
public sealed class SmtpMailSender(MailSettings settings, ILogger<SmtpMailSender> logger) : IMailSender
{
    public async Task SendAsync(SiteMail mail, CancellationToken cancellationToken)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(MailSettings.SenderName, settings.Address));
        message.To.Add(new MailboxAddress("", mail.To));
        message.Subject = mail.Subject;
        message.Body = new BodyBuilder { TextBody = mail.Text, HtmlBody = mail.Html }.ToMessageBody();

        using var client = new SmtpClient();
        var security = settings.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        await client.ConnectAsync(settings.Host, settings.Port, security, cancellationToken);
        await client.AuthenticateAsync(settings.Address, settings.Password, cancellationToken);
        await client.SendAsync(new SendRequest(message), cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Mail « {Kind} » envoyé.", mail.Kind);
    }
}

/// <summary>
/// Sans compte d'envoi (<see cref="MailSettings.IsConfigured"/> faux) : rien ne part. En développement, le mail entier
/// (lien compris) est écrit dans le journal, pour tester sans Gmail ; ailleurs, seulement sa sorte (un lien de mot de
/// passe n'a rien à faire dans les journaux d'un serveur).
/// </summary>
public sealed class LogMailSender(IWebHostEnvironment env, ILogger<LogMailSender> logger) : IMailSender
{
    public Task SendAsync(SiteMail mail, CancellationToken cancellationToken)
    {
        if (env.IsDevelopment())
            logger.LogInformation("Mail non envoyé (pas de compte d'envoi), à {To} : {Subject}\n{Text}", mail.To, mail.Subject, mail.Text);
        else
            logger.LogWarning("Mail « {Kind} » non envoyé : pas de compte d'envoi (GMAIL_ADDRESS et GMAIL_APP_PASSWORD du fichier .env).", mail.Kind);
        return Task.CompletedTask;
    }
}
