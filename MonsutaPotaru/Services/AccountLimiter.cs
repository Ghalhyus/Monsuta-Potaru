using System.Threading.RateLimiting;

namespace MonsutaPotaru.Services;

/// <summary>
/// Limites d'envois par adresse IP (ou par compte) : formulaires de compte, mails du compte, codes des parties d'échecs
/// publiques, sauvegardes envoyées et appels des consoles 3DS. Connexion : contre les essais de mots de passe sur beaucoup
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
    /// Changements d'adresse mail permis par compte et par heure : chacun peut envoyer un mail à une adresse quelconque.
    /// </summary>
    public const int EmailChangesPerHour = 5;

    /// <summary>Exports des données personnelles par heure et par compte (chacun relit toutes les sauvegardes du compte).</summary>
    public const int ExportsPerHour = 5;

    /// <summary>
    /// Exports en cours par compte : chacun garde son archive sur le disque du serveur jusqu'à la fin du téléchargement,
    /// même très lent.
    /// </summary>
    public const int ExportsAtOnce = 1;

    /// <summary>
    /// Mails envoyés à l'adresse d'un compte par heure (confirmation, mot de passe oublié) : personne ne peut inonder la
    /// boîte d'un joueur, ni faire refuser les envois du site par Gmail.
    /// </summary>
    public const int AccountMailsPerHour = 3;

    /// <summary>Demandes « Mot de passe oublié » par adresse IP et par heure (contre qui essaierait beaucoup d'adresses).</summary>
    public const int ForgotPasswordsPerHour = 10;

    /// <summary>
    /// Sauvegardes et mondes envoyés (ajout, mise à jour) par compte et par heure, depuis le site et les consoles réunis :
    /// chacun est lu, analysé (jusqu'à un millier de Pokémon) et peut laisser une copie de sécurité. Assez pour les
    /// <see cref="StoredSaveService.MaxSavesPerAccount"/> sauvegardes d'un compte le premier jour.
    /// </summary>
    public const int SaveUploadsPerHour = 120;

    /// <summary>Envois d'un même compte qui attendent leur tour (un seul est traité à la fois) ; les suivants sont refusés.</summary>
    public const int WaitingSaveUploads = 4;

    /// <summary>Appels de l'API par minute, toutes les consoles du compte réunies : une console en use quelques-uns.</summary>
    public const int ConsoleCallsPerMinute = 60;

    /// <summary>Appels d'un même compte traités en même temps, et ceux qui attendent leur tour.</summary>
    public const int ConsoleCallsAtOnce = 2, WaitingConsoleCalls = 10;

    /// <summary>Appels avec un jeton absent ou inconnu, par adresse IP et par minute.</summary>
    public const int UnknownConsolesPerMinute = 20;

    public const string TooManyLoginsMessage = "Trop d'essais de connexion : attends une minute et réessaie.";
    public const string TooManyRegistrationsMessage = "Trop d'essais d'inscription : réessaie dans une heure.";
    public const string TooManyChessCodesMessage = "Trop de codes essayés : attends une minute et réessaie.";
    public const string TooManyEmailChangesMessage = "Trop de changements d'adresse mail : réessaie dans une heure.";
    public const string TooManyExportsMessage = "Tu as déjà téléchargé tes données plusieurs fois : réessaie dans une heure.";
    public const string ExportInProgressMessage = "Un téléchargement de tes données est déjà en cours : attends qu'il finisse et réessaie.";
    public const string TooManyAccountMailsMessage = "Plusieurs mails sont déjà partis à ton adresse : réessaie dans une heure.";
    public const string TooManyForgotPasswordsMessage = "Trop de demandes de mot de passe : réessaie dans une heure.";
    public const string TooManySaveUploadsMessage = "Trop de sauvegardes envoyées : réessaie dans une heure.";
    public const string SaveUploadsInProgressMessage = "Plusieurs envois sont déjà en cours : attends qu'ils finissent et réessaie.";

    private readonly PartitionedRateLimiter<string> logins = PerAddress(LoginsPerMinute, TimeSpan.FromMinutes(1));
    private readonly PartitionedRateLimiter<string> registrations = PerAddress(RegistrationsPerHour, TimeSpan.FromHours(1));
    private readonly PartitionedRateLimiter<string> chessCodes = PerAddress(ChessCodesPerMinute, TimeSpan.FromMinutes(1));
    private readonly PartitionedRateLimiter<string> emailChanges = PerAddress(EmailChangesPerHour, TimeSpan.FromHours(1)); // par compte
    private readonly PartitionedRateLimiter<string> exports = PerAddress(ExportsPerHour, TimeSpan.FromHours(1)); // par compte
    private readonly PartitionedRateLimiter<string> exportTurns = Turns(ExportsAtOnce, 0); // par compte
    private readonly PartitionedRateLimiter<string> accountMails = PerAddress(AccountMailsPerHour, TimeSpan.FromHours(1)); // par compte
    private readonly PartitionedRateLimiter<string> forgotPasswords = PerAddress(ForgotPasswordsPerHour, TimeSpan.FromHours(1));

    private readonly PartitionedRateLimiter<string> saveUploads = PerAddress(SaveUploadsPerHour, TimeSpan.FromHours(1)); // par compte
    private readonly PartitionedRateLimiter<string> saveTurns = Turns(1, WaitingSaveUploads); // par compte
    private readonly PartitionedRateLimiter<string> consoleCalls = PerAddress(ConsoleCallsPerMinute, TimeSpan.FromMinutes(1)); // par compte
    private readonly PartitionedRateLimiter<string> consoleTurns = Turns(ConsoleCallsAtOnce, WaitingConsoleCalls); // par compte
    private readonly PartitionedRateLimiter<string> unknownConsoles = PerAddress(UnknownConsolesPerMinute, TimeSpan.FromMinutes(1));

    /// <summary>Au plus <paramref name="atOnce"/> à la fois par compte, les suivants attendent (<paramref name="waiting"/> au plus).</summary>
    private static PartitionedRateLimiter<string> Turns(int atOnce, int waiting) =>
        PartitionedRateLimiter.Create<string, string>(userId => RateLimitPartition.GetConcurrencyLimiter(userId, _ =>
            new ConcurrencyLimiterOptions { PermitLimit = atOnce, QueueLimit = waiting, QueueProcessingOrder = QueueProcessingOrder.OldestFirst }));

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

    /// <summary>
    /// Place pour un export en cours (<see cref="ExportsAtOnce"/>), à libérer (<c>Dispose</c>) une fois l'archive envoyée ;
    /// refusée (<c>IsAcquired</c> faux) si un autre est en cours.
    /// </summary>
    public RateLimitLease ExportTurn(string userId) => exportTurns.AttemptAcquire(userId);

    /// <summary>Un mail de plus à l'adresse de ce compte : faux au-delà de la limite (le mail ne part pas).</summary>
    public bool TryAccountMail(string userId) => TryAcquire(accountMails, userId);

    /// <summary>Une demande « Mot de passe oublié » de plus : faux au-delà de la limite (rien n'est alors cherché).</summary>
    public bool TryForgotPassword(string? ip) => TryAcquire(forgotPasswords, ip);

    /// <summary>Un envoi de sauvegarde de plus pour ce compte : faux au-delà de la limite (le fichier n'est alors pas lu).</summary>
    public bool TrySaveUpload(string userId) => TryAcquire(saveUploads, userId);

    /// <summary>
    /// Attend le tour de cet envoi (un seul à la fois par compte) ; à libérer (<c>Dispose</c>) une fois traité. Refusé
    /// (<c>IsAcquired</c> faux) si trop d'envois attendent déjà.
    /// </summary>
    public ValueTask<RateLimitLease> SaveUploadTurnAsync(string userId) => saveTurns.AcquireAsync(userId);

    /// <summary>Un appel de plus des consoles de ce compte : faux au-delà de la limite.</summary>
    public bool TryConsoleCall(string userId) => TryAcquire(consoleCalls, userId);

    /// <summary>Attend le tour de cet appel, comme <see cref="SaveUploadTurnAsync"/>.</summary>
    public ValueTask<RateLimitLease> ConsoleTurnAsync(string userId, CancellationToken cancel) => consoleTurns.AcquireAsync(userId, 1, cancel);

    /// <summary>Un appel de plus avec un jeton absent ou inconnu : faux au-delà de la limite.</summary>
    public bool TryUnknownConsole(string? ip) => TryAcquire(unknownConsoles, ip);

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
        exportTurns.Dispose();
        accountMails.Dispose();
        forgotPasswords.Dispose();
        saveUploads.Dispose();
        saveTurns.Dispose();
        consoleCalls.Dispose();
        consoleTurns.Dispose();
        unknownConsoles.Dispose();
    }
}
