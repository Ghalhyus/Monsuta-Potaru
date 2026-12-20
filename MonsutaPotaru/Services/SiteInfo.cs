using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Services;

/// <summary>Ce que le site dit de lui-même : son éditeur, s'il est en bêta, et l'adresse à qui écrire.</summary>
public sealed class SiteInfo(IConfiguration configuration, MailSettings mail)
{
    /// <summary>Éditeur du site, nommé par son pseudo dans les pages légales (son choix : pas de nom civil).</summary>
    public const string Publisher = "Ghalhyus";

    /// <summary>
    /// Site en bêta (<c>Bank:Beta</c>, <c>BETA</c> du fichier <c>.env</c> ; oui tant que rien n'est écrit) : l'accueil le
    /// dit et les moteurs de recherche sont priés de ne pas référencer le site. Ne change pas l'inscription, toujours
    /// avec un code d'invitation.
    /// </summary>
    public bool IsBeta => configuration.GetValue("Bank:Beta", true);

    /// <summary>
    /// Adresse de contact affichée à tous : le compte qui envoie les mails du site (<c>GMAIL_ADDRESS</c>), jamais écrite
    /// dans le code (dépôt public). Null sans ce réglage.
    /// </summary>
    public string? Contact => mail.Address is { Length: > 0 } address ? address : null;
}
