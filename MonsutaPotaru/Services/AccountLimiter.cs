using System.Threading.RateLimiting;

namespace MonsutaPotaru.Services;

/// <summary>
/// Limites d'envois par adresse IP : formulaires de compte, et codes des parties d'échecs publiques. Connexion : contre les essais de mots de passe sur beaucoup
/// de comptes à la fois, que le blocage d'un compte (<see cref="AccountService.FindForLoginAsync"/>) ne voit pas.
/// Inscription : contre les essais d'adresses (une adresse déjà inscrite est refusée) et de codes d'invitation. Codes des
/// échecs (<see cref="ChessHub.JoinPublic"/>, même sans compte) : contre qui chercherait une partie au hasard. En
/// production, l'adresse IP est celle transmise par Caddy, comme pour la liaison 3DS
/// (<see cref="Api.SyncEndpoints.PairingRateLimit"/>). Singleton : les compteurs sont partagés par toutes les requêtes.
/// </summary>
public sealed class AccountLimiter : IDisposable
{
    /// <summary>Envois du formulaire de connexion permis par adresse IP et par minute.</summary>
    public const int LoginsPerMinute = 10;

    /// <summary>Envois du formulaire d'inscription permis par adresse IP et par heure.</summary>
    public const int RegistrationsPerHour = 10;

    /// <summary>Codes de parties d'échecs publiques essayés par adresse IP et par minute.</summary>
    public const int ChessCodesPerMinute = 10;

    /// <summary>
    /// Changements d'adresse mail permis par compte et par heure : une adresse prise est refusée (« a déjà un compte »),
    /// la limite empêche d'en essayer des milliers pour savoir qui est inscrit.
    /// </summary>
    public const int EmailChangesPerHour = 5;

    /// <summary>Exports des données personnelles par heure et par compte (chacun relit toutes les sauvegardes du compte).</summary>
    public const int ExportsPerHour = 5;

    public const string TooManyLoginsMessage = "Trop d'essais de connexion : attends une minute et réessaie.";
    public const string TooManyRegistrationsMessage = "Trop d'essais d'inscription : réessaie dans une heure.";
    public const string TooManyChessCodesMessage = "Trop de codes essayés : attends une minute et réessaie.";
    public const string TooManyEmailChangesMessage = "Trop de changements d'adresse mail : réessaie dans une heure.";
    public const string TooManyExportsMessage = "Tu as déjà téléchargé tes données plusieurs fois : réessaie dans une heure.";

    private readonly PartitionedRateLimiter<string> logins = PerAddress(LoginsPerMinute, TimeSpan.FromMinutes(1));
    private readonly PartitionedRateLimiter<string> registrations = PerAddress(RegistrationsPerHour, TimeSpan.FromHours(1));
    private readonly PartitionedRateLimiter<string> chessCodes = PerAddress(ChessCodesPerMinute, TimeSpan.FromMinutes(1));
    private readonly PartitionedRateLimiter<string> emailChanges = PerAddress(EmailChangesPerHour, TimeSpan.FromHours(1)); // par compte
    private readonly PartitionedRateLimiter<string> exports = PerAddress(ExportsPerHour, TimeSpan.FromHours(1)); // par compte

    private static PartitionedRateLimiter<string> PerAddress(int permits, TimeSpan window) =>
        PartitionedRateLimiter.Create<string, string>(ip => RateLimitPartition.GetFixedWindowLimiter(ip, _ =>
            new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window, QueueLimit = 0 }));

    /// <summary>Un envoi de plus du formulaire de connexion : faux au-delà de la limite (rien n'est alors vérifié).</summary>
    public bool TryLogin(string? ip) => TryAcquire(logins, ip);

    /// <summary>Un envoi de plus du formulaire d'inscription : faux au-delà de la limite (rien n'est alors vérifié).</summary>
    public bool TryRegister(string? ip) => TryAcquire(registrations, ip);

    /// <summary>Un code de partie d'échecs de plus : faux au-delà de la limite (le code n'est alors pas cherché).</summary>
    public bool TryChessCode(string? ip) => TryAcquire(chessCodes, ip);

    /// <summary>Un changement d'adresse mail de plus pour ce compte : faux au-delà de la limite.</summary>
    public bool TryEmailChange(string userId) => TryAcquire(emailChanges, userId);

    /// <summary>Un export de plus des données de ce compte : faux au-delà de la limite.</summary>
    public bool TryExport(string userId) => TryAcquire(exports, userId);

    private static bool TryAcquire(PartitionedRateLimiter<string> limiter, string? ip)
    {
        using var lease = limiter.AttemptAcquire(ip ?? "inconnue");
        return lease.IsAcquired;
    }

    public void Dispose()
    {
        logins.Dispose();
        registrations.Dispose();
        chessCodes.Dispose();
        emailChanges.Dispose();
        exports.Dispose();
    }
}
