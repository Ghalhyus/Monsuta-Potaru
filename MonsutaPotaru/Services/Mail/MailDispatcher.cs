namespace MonsutaPotaru.Services.Mail;

/// <summary>
/// Tâche de fond : envoie un à un les mails de <see cref="MailQueue"/>. Un envoi raté (Gmail injoignable, mot de passe
/// d'application révoqué…) est écrit comme erreur, donc dans le journal des erreurs de la Supervision, sans l'adresse du
/// joueur ; le joueur, lui, a déjà eu sa réponse et redemandera un lien.
/// </summary>
public sealed class MailDispatcher(MailQueue queue, IMailSender sender, ILogger<MailDispatcher> logger) : BackgroundService
{
    /// <summary>Durée maximale d'un envoi : un serveur qui ne répond pas ne bloque pas les mails suivants.</summary>
    public static readonly TimeSpan SendTimeout = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var mail in queue.Reader.ReadAllAsync(stoppingToken))
            await SendAsync(mail, stoppingToken);
    }

    /// <summary>Envoie un mail ; un échec est journalisé, et la file continue.</summary>
    internal async Task SendAsync(SiteMail mail, CancellationToken stoppingToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        timeout.CancelAfter(SendTimeout);
        try
        {
            await sender.SendAsync(mail, timeout.Token);
        }
        catch (Exception e) when (e is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            // Toute erreur d'envoi (réseau, authentification, refus de Gmail, délai dépassé) : le mail est perdu, l'erreur
            // reste visible dans la Supervision.
            logger.LogError(e, "Mail « {Kind} » non envoyé.", mail.Kind);
        }
    }
}
