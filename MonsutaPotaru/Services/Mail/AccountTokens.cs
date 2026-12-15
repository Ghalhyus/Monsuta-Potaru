using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services.Mail;

/// <summary>
/// Jetons des liens envoyés par mail (<see cref="AccountMailService"/>), chiffrés par la protection des données (mêmes
/// clés que les cookies) et liés au tampon de sécurité du compte : un mot de passe ou une adresse changés rendent les
/// liens en attente inutilisables, et un lien de mot de passe ne sert qu'une fois.
/// </summary>
public static class AccountTokens
{
    /// <summary>Durée d'un lien de confirmation d'adresse (inscription, changement d'adresse).</summary>
    public static readonly TimeSpan ConfirmationLifespan = TimeSpan.FromHours(24);

    /// <summary>Durée d'un lien « Mot de passe oublié ».</summary>
    public static readonly TimeSpan PasswordResetLifespan = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Fournisseurs de jetons du site (Program.cs et tests) : celui d'Identity pour les confirmations
    /// (<see cref="ConfirmationLifespan"/>), un à part pour les mots de passe (<see cref="PasswordResetLifespan"/>).
    /// </summary>
    public static IdentityBuilder AddAccountTokens(this IdentityBuilder builder)
    {
        builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = ConfirmationLifespan);
        builder.Services.Configure<IdentityOptions>(o => o.Tokens.PasswordResetTokenProvider = PasswordResetTokenProvider.ProviderName);
        return builder
            .AddTokenProvider<DataProtectorTokenProvider<ApplicationUser>>(TokenOptions.DefaultProvider)
            .AddTokenProvider<PasswordResetTokenProvider>(PasswordResetTokenProvider.ProviderName);
    }
}

/// <summary>Réglages du fournisseur des liens de mot de passe : <see cref="AccountTokens.PasswordResetLifespan"/>.</summary>
public sealed class PasswordResetTokenProviderOptions : DataProtectionTokenProviderOptions
{
    public PasswordResetTokenProviderOptions()
    {
        Name = PasswordResetTokenProvider.ProviderName;
        TokenLifespan = AccountTokens.PasswordResetLifespan;
    }
}

/// <summary>Fournisseur des liens « Mot de passe oublié », plus courts que ceux des confirmations.</summary>
public sealed class PasswordResetTokenProvider(IDataProtectionProvider dataProtectionProvider,
    IOptions<PasswordResetTokenProviderOptions> options, ILogger<DataProtectorTokenProvider<ApplicationUser>> logger)
    : DataProtectorTokenProvider<ApplicationUser>(dataProtectionProvider, options, logger)
{
    public const string ProviderName = "PasswordReset";
}
