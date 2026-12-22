using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Services;

/// <summary>Ce que le site dit de lui-même : son éditeur, son adresse, s'il est en bêta, et l'adresse à qui écrire.</summary>
public sealed class SiteInfo(IConfiguration configuration, MailSettings mail, IWebHostEnvironment environment)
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
    /// Adresse du site, avec sa barre finale (« https://monsuta-potaru.fr/ ») : le premier nom de <c>Bank:Domain</c>
    /// (<c>DOMAIN</c> du fichier <c>.env</c>, le même que celui de Caddy). Null sans nom de domaine.
    /// </summary>
    public string? PublicAddress
    {
        get
        {
            var name = (configuration["Bank:Domain"] ?? "").Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
            if (name is null || name.StartsWith(':')) // « :80 » : tous les noms, donc aucun en particulier
                return null;
            return (name.Contains("://", StringComparison.Ordinal) ? name : $"https://{name}").TrimEnd('/') + "/";
        }
    }

    /// <summary>
    /// Début des liens envoyés par mail : <see cref="PublicAddress"/>, jamais l'adresse de la requête
    /// (<paramref name="requestAddress"/>). Elle vient de l'en-tête Host, qu'un pirate choisit : « Mot de passe oublié »
    /// enverrait au joueur un lien vers son site, avec le jeton du compte. Null sans nom de domaine (le mail ne part pas),
    /// sauf en développement, où l'adresse de la requête sert.
    /// </summary>
    public string? MailLinkBase(string requestAddress) => PublicAddress ?? (environment.IsDevelopment() ? requestAddress : null);

    /// <summary>
    /// Adresse de contact affichée à tous : le compte qui envoie les mails du site (<c>GMAIL_ADDRESS</c>), jamais écrite
    /// dans le code (dépôt public). Null sans ce réglage.
    /// </summary>
    public string? Contact => mail.Address is { Length: > 0 } address ? address : null;
}
