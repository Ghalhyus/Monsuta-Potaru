namespace MonsutaPotaru.Services.Mail;

/// <summary>
/// Réglages de l'envoi des mails (section <c>Mail</c> : <c>Mail:Address</c>, <c>Mail:Password</c>, et si besoin
/// <c>Mail:Host</c>, <c>Mail:Port</c>). En production, le compte Gmail du site et son mot de passe d'application
/// (<c>GMAIL_ADDRESS</c> et <c>GMAIL_APP_PASSWORD</c> du fichier <c>.env</c>, passés par <c>docker-compose.yml</c>).
/// Sans adresse ni mot de passe, rien ne part : les mails sont écrits dans le journal (<see cref="LogMailSender"/>).
/// </summary>
public sealed class MailSettings(IConfiguration configuration)
{
    /// <summary>Port de Gmail avec STARTTLS (le 465, chiffré dès la connexion, marche aussi).</summary>
    public const int DefaultPort = 587;

    /// <summary>Nom affiché comme expéditeur.</summary>
    public const string SenderName = "Monsuta Potaru";

    /// <summary>Adresse du compte qui envoie (aussi l'expéditeur), ou vide.</summary>
    public string Address => configuration["Mail:Address"]?.Trim() ?? "";

    /// <summary>
    /// Mot de passe d'application du compte. Google l'affiche en quatre groupes de quatre lettres : les espaces copiés avec
    /// sont retirés.
    /// </summary>
    public string Password => (configuration["Mail:Password"] ?? "").Replace(" ", "", StringComparison.Ordinal);

    public string Host => configuration["Mail:Host"] is { Length: > 0 } host ? host : "smtp.gmail.com";

    public int Port => configuration.GetValue("Mail:Port", DefaultPort);

    /// <summary>Adresse et mot de passe donnés : les mails partent vraiment.</summary>
    public bool IsConfigured => Address.Length > 0 && Password.Length > 0;
}
