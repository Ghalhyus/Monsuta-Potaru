using System.Threading.Channels;

namespace MonsutaPotaru.Services.Mail;

/// <summary>Un mail à envoyer. <paramref name="Kind"/> : sa sorte, pour le journal (jamais l'adresse).</summary>
public sealed record SiteMail(string To, string Subject, string Text, string Html, string Kind);

/// <summary>
/// File des mails à envoyer, vidée par <see cref="MailDispatcher"/> (tâche de fond). La page répond sans attendre Gmail :
/// la durée de « Mot de passe oublié » ne dit donc pas si un mail est parti (c'est-à-dire si l'adresse a un compte).
/// Bornée : au-delà de <see cref="Capacity"/> mails en attente, les nouveaux sont perdus (avalanche de demandes).
/// </summary>
public sealed class MailQueue(ILogger<MailQueue> logger)
{
    public const int Capacity = 100;

    // Wait, pas DropWrite : avec DropWrite, TryWrite dit « écrit » même quand le mail est jeté. Avec Wait, il dit non.
    private readonly Channel<SiteMail> channel = Channel.CreateBounded<SiteMail>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });

    public ChannelReader<SiteMail> Reader => channel.Reader;

    /// <summary>Met le mail dans la file (perdu si elle est pleine, ce que dit le journal).</summary>
    public void Enqueue(SiteMail mail)
    {
        if (!channel.Writer.TryWrite(mail))
            logger.LogError("Mail « {Kind} » perdu : {Capacity} mails attendent déjà leur envoi.", mail.Kind, Capacity);
    }
}
