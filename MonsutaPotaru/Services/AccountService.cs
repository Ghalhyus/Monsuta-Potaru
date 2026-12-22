using System.Diagnostics;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Résultat d'une opération sur un compte, message prêt à afficher.</summary>
public sealed record AccountResult(bool Ok, string Message, ApplicationUser? User = null);

/// <summary>Vérification d'un mot de passe (<see cref="AccountService.CheckPasswordAsync"/>).</summary>
public enum PasswordCheck { Ok, Wrong, LockedOut }

/// <summary>
/// Comptes : inscription (pseudo, adresse mail, mot de passe, code d'invitation), connexion par l'adresse mail, choix du
/// pseudo pour les comptes créés avant lui, changement du mot de passe (mails et leurs liens : confirmation, mot de passe
/// oublié, changement d'adresse : <see cref="Mail.AccountMailService"/>). Le pseudo est le nom d'utilisateur d'Identity : c'est lui
/// qu'affichent le menu et la 3DS. Il est définitif. Un compte d'avant le pseudo a son adresse pour nom d'utilisateur
/// (« @ », interdit dans un pseudo) : le site lui demande d'en choisir un (<see cref="HasPseudo"/>).
/// </summary>
public sealed class AccountService(UserManager<ApplicationUser> userManager, IDbContextFactory<ApplicationDbContext> dbFactory,
    AccountSettings settings, ILogger<AccountService> logger, InviteService invites,
    AccountRestrictions restrictions, NameFilter names)
{
    public const int PseudoMinLength = 3;
    public const int PseudoMaxLength = 20;

    /// <summary>Longueur minimale d'un mot de passe (inscription, changement ; les mots de passe plus anciens restent valables).</summary>
    public const int PasswordMinLength = 12;

    /// <summary>Mauvais mots de passe d'affilée qui bloquent la connexion à un compte.</summary>
    public const int MaxFailedLogins = 5;

    /// <summary>Durée du blocage, levé tout seul.</summary>
    public static readonly TimeSpan LoginLockout = TimeSpan.FromMinutes(5);

    /// <summary>Message de tout échec de connexion : il ne dit pas si l'adresse a un compte, ni si ce compte est bloqué.</summary>
    public static readonly string LoginFailedMessage =
        $"Adresse mail ou mot de passe incorrect. Après {MaxFailedLogins} échecs, la connexion à ce compte est bloquée {LoginLockout.TotalMinutes:0} minutes.";

    /// <summary>
    /// Refus de supprimer le compte du dernier administrateur : le site resterait sans administrateur, et le premier compte
    /// qui prendrait le pseudo de <c>Bank:AdminPseudo</c> le deviendrait (<see cref="AdminService.PromoteFirstAdminAsync"/>).
    /// </summary>
    public const string LastAdminMessage =
        "Tu es le seul administrateur du site : donne d'abord ce rôle à un autre compte (« Administration »), puis supprime le tien.";

    /// <summary>Empreinte d'un mot de passe quelconque, vérifiée pour une adresse inconnue (voir <see cref="FindForLoginAsync"/>).</summary>
    private static string? unknownAccountHash;

    /// <summary><see cref="unknownAccountHash"/>, calculée au premier besoin.</summary>
    private static string UnknownAccountHash(IPasswordHasher<ApplicationUser> hasher, ApplicationUser unknown) =>
        unknownAccountHash ??= hasher.HashPassword(unknown, Guid.NewGuid().ToString());

    /// <summary>Réglages d'Identity du site (aussi ceux des tests).</summary>
    public static void ConfigureIdentity(IdentityOptions options)
    {
        // Adresse confirmée par un lien reçu par mail (Mail.AccountMailService), mais pas exigée pour se connecter : seul
        // « Mot de passe oublié » en a besoin.
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true; // on se connecte avec l'adresse
        options.User.AllowedUserNameCharacters = ""; // tous : le pseudo est vérifié par CheckPseudo (accents, espaces)
        options.Password.RequiredLength = PasswordMinLength; // plus majuscule, minuscule, chiffre et caractère spécial (défaut)
        options.Lockout.AllowedForNewUsers = true; // contre les essais de mots de passe (FindForLoginAsync)
        options.Lockout.MaxFailedAccessAttempts = MaxFailedLogins;
        options.Lockout.DefaultLockoutTimeSpan = LoginLockout;
    }

    /// <summary>Le compte a-t-il choisi son pseudo ? Sinon, son nom d'utilisateur est encore son adresse mail.</summary>
    public static bool HasPseudo(string? userName) => !string.IsNullOrEmpty(userName) && !userName.Contains('@');

    /// <summary>Pseudo tel qu'il sera gardé : sans espaces au début ni à la fin, une seule espace entre deux mots.</summary>
    public static string NormalizePseudo(string? pseudo) =>
        string.Join(' ', (pseudo ?? "").Normalize(NormalizationForm.FormC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Ce qui ne va pas dans un pseudo (déjà normalisé), ou null s'il convient. L'unicité est vérifiée par Identity.</summary>
    public static string? CheckPseudo(string pseudo)
    {
        if (pseudo.Length < PseudoMinLength || pseudo.Length > PseudoMaxLength)
            return $"Le pseudo doit faire de {PseudoMinLength} à {PseudoMaxLength} caractères.";
        if (pseudo.EnumerateRunes().Where(r => !Rune.IsLetterOrDigit(r) && r.Value is not (' ' or '-' or '.' or '_')).Cast<Rune?>().FirstOrDefault() is { } rune)
            return $"Le pseudo ne peut pas contenir « {rune} » : lettres, chiffres, espaces, tirets, points et tirets bas seulement.";
        if (!pseudo.EnumerateRunes().Any(Rune.IsLetterOrDigit))
            return "Le pseudo doit contenir au moins une lettre ou un chiffre.";
        if (pseudo.EnumerateRunes().Where(Rune.IsLetter).Select(AlphabetOf).Distinct().Skip(1).Any())
            return "Le pseudo doit prendre ses lettres dans un seul alphabet (latin, cyrillique, grec, japonais…) : un « а » cyrillique imiterait le pseudo d'un autre.";
        return null;
    }

    private const string LookalikeMessage = "Ce pseudo ressemble trop à celui d'un autre joueur : choisis-en un autre.";

    /// <summary>
    /// Un autre joueur a-t-il un pseudo qui se lit presque pareil (<see cref="LookalikeNames"/> : « Red1 » et « Redl ») ? Le
    /// même pseudo, aux majuscules près, est refusé par Identity avec son propre message.
    /// </summary>
    private async Task<bool> LooksLikeAnotherAsync(string pseudo)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var normalized = userManager.NormalizeName(pseudo);
        var others = await db.Users.AsNoTracking().Where(u => u.UserName != null && u.NormalizedUserName != normalized)
            .Select(u => u.UserName!).ToListAsync();
        return others.Exists(other => HasPseudo(other) && LookalikeNames.AreAlike(other, pseudo));
    }

    /// <summary>Refus d'un pseudo insultant (<see cref="NameFilter"/>), ou null.</summary>
    private string? CheckInsult(string pseudo) => names.IsBlocked(pseudo) ? NameFilter.RefusedMessage : null;

    /// <summary>
    /// Alphabet d'une lettre, pour <see cref="CheckPseudo"/> : un pseudo qui en mélange plusieurs peut imiter celui d'un autre
    /// (« Sаcha » avec un « а » cyrillique). Kanji, kana et hangûl comptent comme un seul (ils se mêlent en japonais).
    /// Autres écritures : par bloc de 128 caractères.
    /// </summary>
    private static string AlphabetOf(Rune letter)
    {
        var value = letter.Value;
        foreach (var (alphabet, ranges) in Alphabets)
            if (ranges.Any(r => value >= r.From && value < r.To))
                return alphabet;
        return $"bloc {value >> 7}";
    }

    /// <summary>Plages de caractères (début compris, fin exclue) de chaque alphabet de <see cref="AlphabetOf"/>.</summary>
    private static readonly (string Alphabet, (int From, int To)[] Ranges)[] Alphabets =
    [
        ("latin", [(0, 0x0250), (0x1E00, 0x1F00), (0x2C60, 0x2C80), (0xA720, 0xA800), (0xFF21, 0xFF5B)]),
        ("grec", [(0x0370, 0x0400), (0x1F00, 0x2000)]),
        ("cyrillique", [(0x0400, 0x0530), (0x1C80, 0x1C90), (0x2DE0, 0x2E00), (0xA640, 0xA6A0)]),
        ("cjk", [(0x1100, 0x1200), (0x3040, 0x3190), (0x31F0, 0x3200), (0x3400, 0xA000), (0xAC00, 0xD7B0), (0xFF66, 0xFFDD),
            (0x20000, 0x110000)]),
    ];

    /// <summary>
    /// Crée un compte (rôle Standard) avec un code d'invitation à usage unique (<see cref="InviteService"/>) : le code est
    /// réservé, puis relié au compte ; rendu si la création échoue (pseudo pris, mot de passe refusé…). La page a déjà
    /// vérifié que le règlement est accepté (<see cref="RulesConsent"/>) : sa version est notée dans le compte.
    /// </summary>
    public async Task<AccountResult> RegisterAsync(string pseudo, string email, string password, string inviteCode)
    {
        pseudo = NormalizePseudo(pseudo);
        if ((CheckPseudo(pseudo) ?? CheckInsult(pseudo)) is { } error)
            return new(false, error);
        if (await invites.ReserveAsync(inviteCode) is not { } invite)
            return new(false, InviteService.InvalidCodeMessage);
        if (await LooksLikeAnotherAsync(pseudo)) // après le code : sans lui, personne ne cherche quels pseudos existent
        {
            await invites.ReleaseAsync(invite);
            return new(false, LookalikeMessage);
        }

        var user = new ApplicationUser
        {
            UserName = pseudo,
            Email = email.Trim(),
            RulesVersion = SiteRules.Version,
            RulesAcceptedAt = DateTime.UtcNow,
        };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            await invites.ReleaseAsync(invite);
            return new(false, Describe(result));
        }
        await invites.AssignAsync(invite, user.Id);
        result = await userManager.AddToRoleAsync(user, SiteRoles.Standard);
        if (!result.Succeeded) // le compte existe : il recevra son rôle d'un administrateur
            logger.LogError("Compte {User} créé sans rôle : {Errors}", user.Id, Describe(result));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} créé.", user.Id);
        await PromoteIfFirstAdminAsync(user, pseudo);
        return new(true, $"Bienvenue, {pseudo} !", user);
    }

    /// <summary>
    /// Le compte de cette adresse, si le mot de passe est le bon et que le compte n'est pas bloqué ; null sinon, sans dire
    /// pourquoi (<see cref="LoginFailedMessage"/>). Chaque mauvais mot de passe compte un échec : au
    /// <see cref="MaxFailedLogins"/>e d'affilée, le compte est bloqué <see cref="LoginLockout"/>, même pour le bon mot de
    /// passe. Un bon mot de passe remet le compteur à zéro. Le mot de passe est toujours vérifié (adresse inconnue
    /// comprise) : la durée de la réponse ne dit pas non plus si l'adresse a un compte.
    /// </summary>
    public async Task<ApplicationUser?> FindForLoginAsync(string email, string password)
    {
        var started = Stopwatch.GetTimestamp();
        var user = await userManager.FindByEmailAsync(email.Trim());
        if (user is null)
        {
            var unknown = new ApplicationUser();
            userManager.PasswordHasher.VerifyHashedPassword(unknown, UnknownAccountHash(userManager.PasswordHasher, unknown), password);
        }
        else if (await CheckPasswordAsync(user, password) == PasswordCheck.Ok)
            return user;

        // Un mauvais mot de passe écrit le compteur d'échecs, une adresse inconnue rien : la même attente pour les deux.
        var remaining = settings.FailedLoginMinimum - Stopwatch.GetElapsedTime(started);
        if (remaining > TimeSpan.Zero)
            await Task.Delay(remaining);
        return null;
    }

    /// <summary>
    /// Vérifie le mot de passe d'un compte en comptant les échecs, comme la connexion (<see cref="FindForLoginAsync"/>) :
    /// les mauvais mots de passe des pages du compte (adresse, mot de passe, suppression) s'ajoutent à ceux de la connexion.
    /// Un compte bloqué est refusé même avec le bon mot de passe. Message à afficher : <see cref="PasswordCheckMessage"/>.
    /// </summary>
    /// <remarks>
    /// Les échecs et le blocage s'écrivent en une requête SQL chacun, et le blocage est relu dans la base : des connexions
    /// envoyées en même temps lisent toutes le compte avant les échecs des autres (Identity, qui réécrit l'utilisateur lu, n'en
    /// compterait qu'un, et laisserait passer le bon mot de passe d'une requête lue avant le blocage).
    /// </remarks>
    public async Task<PasswordCheck> CheckPasswordAsync(ApplicationUser user, string password)
    {
        var correct = await userManager.CheckPasswordAsync(user, password);
        await using var db = await dbFactory.CreateDbContextAsync();
        var account = db.Users.Where(u => u.Id == user.Id);
        var now = DateTimeOffset.UtcNow;
        if (await IsLockedOutAsync(account, now))
        {
            logger.LogWarning("Compte {User} bloqué : mot de passe refusé.", user.Id);
            return PasswordCheck.LockedOut;
        }
        if (!correct)
        {
            await account.ExecuteUpdateAsync(u => u.SetProperty(x => x.AccessFailedCount, x => x.AccessFailedCount + 1));
            var locked = await account.Where(u => u.LockoutEnabled && u.AccessFailedCount >= MaxFailedLogins)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.LockoutEnd, now + LoginLockout).SetProperty(x => x.AccessFailedCount, 0));
            user.AccessFailedCount++; // l'utilisateur chargé suit la base : la page peut encore l'enregistrer
            if (locked == 0)
                return PasswordCheck.Wrong;
            (user.LockoutEnd, user.AccessFailedCount) = (now + LoginLockout, 0);
            logger.LogWarning("Compte {User} : {Count} mauvais mots de passe, compte bloqué {Minutes} minutes.",
                user.Id, MaxFailedLogins, LoginLockout.TotalMinutes);
            return PasswordCheck.LockedOut;
        }
        await account.Where(u => u.AccessFailedCount > 0).ExecuteUpdateAsync(u => u.SetProperty(x => x.AccessFailedCount, 0));
        user.AccessFailedCount = 0;
        return PasswordCheck.Ok;
    }

    /// <summary>Blocage du compte lu dans la base (pas dans l'utilisateur chargé par la requête, peut-être d'avant le blocage).</summary>
    private static async Task<bool> IsLockedOutAsync(IQueryable<ApplicationUser> account, DateTimeOffset now) =>
        (await account.Select(u => new { u.LockoutEnabled, u.LockoutEnd }).SingleAsync()) is { LockoutEnabled: true, LockoutEnd: { } end }
        && end > now;

    /// <summary>
    /// Message d'un mot de passe refusé sur les pages du compte. Le compte est celui de la personne connectée : on peut lui
    /// dire qu'il est bloqué (la page de connexion, elle, ne le dit jamais).
    /// </summary>
    public static string PasswordCheckMessage(PasswordCheck check) => check == PasswordCheck.LockedOut
        ? $"Trop de mauvais mots de passe : réessaie dans {LoginLockout.TotalMinutes:0} minutes."
        : "Mot de passe incorrect.";

    /// <summary>
    /// Note que ce compte accepte la version en vigueur du règlement (<see cref="SiteRules"/>) : le reste du site s'ouvre
    /// aussitôt. Rien à faire si c'est déjà fait : la date de l'accord ne change pas.
    /// </summary>
    public async Task AcceptRulesAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.Users.Where(u => u.Id == userId && u.RulesVersion != SiteRules.Version)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.RulesVersion, SiteRules.Version).SetProperty(u => u.RulesAcceptedAt, DateTime.UtcNow));
        restrictions.RulesAccepted(userId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : règlement accepté (version {Version}).", userId, SiteRules.Version);
    }

    /// <summary>
    /// Pseudo d'un compte créé avant le pseudo, ou à qui un administrateur en a imposé un autre
    /// (<see cref="ModerationService.RequirePseudoChangeAsync"/>). Définitif : refusé si le compte en a déjà un.
    /// </summary>
    public async Task<AccountResult> ChoosePseudoAsync(ApplicationUser user, string pseudo)
    {
        if (HasPseudo(user.UserName))
            return new(false, "Ton pseudo est déjà choisi : il ne change plus.");
        pseudo = NormalizePseudo(pseudo);
        if ((CheckPseudo(pseudo) ?? CheckInsult(pseudo)) is { } error)
            return new(false, error);
        if (restrictions.MustChangePseudo(user.Id))
        {
            await using var db = await dbFactory.CreateDbContextAsync();
            var imposed = await ModerationService.ImposedPseudoAsync(db, user.Id);
            if (LookalikeNames.AreAlike(imposed?.FormerPseudo, pseudo))
                return new(false, $"Choisis un pseudo différent de celui que {(imposed!.BySite ? "le site" : "l'administrateur")} t'a demandé de changer.");
        }
        // Vérifié avant : un refus d'Identity laisserait le nouveau nom sur l'objet du compte.
        if (await userManager.FindByNameAsync(pseudo) is not null)
            return new(false, userManager.ErrorDescriber.DuplicateUserName(pseudo).Description);
        if (await LooksLikeAnotherAsync(pseudo))
            return new(false, LookalikeMessage);

        var result = await userManager.SetUserNameAsync(user, pseudo);
        if (!result.Succeeded)
            return new(false, Describe(result));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : pseudo choisi.", user.Id);
        restrictions.PseudoChosen(user.Id); // pseudo imposé par un administrateur : c'est fait
        restrictions.SecurityStampChanged(user.Id, user.SecurityStamp); // un autre appareil montrerait encore l'ancien pseudo
        await PromoteIfFirstAdminAsync(user, pseudo);
        return new(true, $"Bienvenue, {pseudo} !", user);
    }

    /// <summary>
    /// Change le mot de passe, après vérification de l'actuel (échecs comptés comme à la connexion). Les consoles 3DS
    /// reliées sont déliées (<see cref="UnlinkConsolesAsync"/>). La page renouvelle ensuite la connexion.
    /// </summary>
    public async Task<AccountResult> ChangePasswordAsync(ApplicationUser user, string oldPassword, string newPassword)
    {
        if (await CheckPasswordAsync(user, oldPassword) is not PasswordCheck.Ok and var refused)
            return new(false, PasswordCheckMessage(refused));
        var result = await userManager.ChangePasswordAsync(user, oldPassword, newPassword);
        if (!result.Succeeded)
            return new(false, Describe(result));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : mot de passe changé.", user.Id);
        restrictions.SecurityStampChanged(user.Id, user.SecurityStamp);
        return new(true, "Ton mot de passe a été changé." + await UnlinkConsolesAsync(user.Id), user);
    }

    /// <summary>
    /// Délie les consoles 3DS du compte (et efface son code de liaison en attente) : le nouveau mot de passe ou la nouvelle
    /// adresse doivent couper l'accès de qui aurait relié une console avec l'ancien (le jeton d'une console ne dépend pas du
    /// mot de passe). Aussi pour un mot de passe ou une adresse changés par un lien reçu par mail
    /// (<see cref="Mail.AccountMailService"/>). Fin du message pour le joueur, vide s'il n'avait aucune console.
    /// </summary>
    public async Task<string> UnlinkConsolesAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        await db.SyncPairingCodes.Where(c => c.OwnerId == userId).ExecuteDeleteAsync();
        var removed = await db.SyncDevices.Where(d => d.OwnerId == userId).ExecuteDeleteAsync();
        if (removed == 0)
            return "";
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : {Count} console(s) 3DS déliée(s) (mot de passe ou adresse changés).", userId, removed);
        return removed == 1
            ? " Ta console 3DS a été déliée : relie-la à nouveau (« Synchronisation 3DS »)."
            : $" Tes {removed} consoles 3DS ont été déliées : relie-les à nouveau (« Synchronisation 3DS »).";
    }

    /// <summary>
    /// Supprime le compte, après vérification du mot de passe (<paramref name="password"/> null : compte sans mot de passe).
    /// Refusé pour le dernier administrateur (<see cref="LastAdminMessage"/>). Ses copies de sécurité
    /// (<c>Data/backups/&lt;id&gt;/</c>) sont effacées avec lui : la base les supprime en cascade, pas le disque. Le journal
    /// d'administration garde son pseudo et les motifs <see cref="ModerationService.KeepDeletedDays"/> jours.
    /// <paramref name="byAdmin"/> : suppression par un administrateur (<see cref="ModerationService.DeleteAsync"/>).
    /// </summary>
    public async Task<AccountResult> DeleteAccountAsync(ApplicationUser user, string? password, bool byAdmin = false)
    {
        if (password is not null && await CheckPasswordAsync(user, password) is not PasswordCheck.Ok and var refused)
            return new(false, PasswordCheckMessage(refused));
        await using (var db = await dbFactory.CreateDbContextAsync())
        {
            if (await AdminService.IsAdminAsync(db, user.Id)
                && !await db.UserRoles.AnyAsync(r => r.RoleId == SiteRoles.AdminId && r.UserId != user.Id))
                return new(false, LastAdminMessage);
            await ModerationService.ForgetLaterAsync(db, user.Id, DateTime.UtcNow);
        }
        var result = await userManager.DeleteAsync(user);
        if (!result.Succeeded)
            throw new InvalidOperationException($"Suppression du compte impossible : {Describe(result)}");
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {UserId} supprimé par {Who}.", user.Id, byAdmin ? "un administrateur" : "son propriétaire");
        await using (var db = await dbFactory.CreateDbContextAsync())
            await MemoryOwners.ForgetAsync(db, user.Id); // sans lien vers le compte (ApplicationDbContext)
        restrictions.Delete(user.Id);
        DeleteBackups(user.Id);
        return new(true, "Ton compte a été supprimé.");
    }

    /// <summary>
    /// Efface les copies de sécurité d'un compte supprimé. Le compte n'existe déjà plus : un échec du disque (fichier
    /// verrouillé, droits) ne doit pas faire croire au joueur que la suppression a raté ; il va au journal des erreurs
    /// de l'administration, qui efface le dossier à la main.
    /// </summary>
    private void DeleteBackups(string userId)
    {
        try
        {
            settings.DeleteBackups(userId);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.LogError(e, "Compte {UserId} supprimé, mais ses copies de sécurité n'ont pas pu être effacées : effacer à la main son dossier dans Data/backups.", userId);
        }
    }

    /// <summary>Ce compte peut choisir son thème : administrateur, ou thèmes ouverts aux joueurs (<see cref="SiteFeatures.Themes"/>).</summary>
    public async Task<bool> CanChooseThemeAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await MenuRightsService.AllowsFeatureAsync(db, userId, SiteFeatures.Themes);
    }

    /// <summary>
    /// Thème du compte (clé de <see cref="SiteThemes"/>), le thème par défaut (Ardoise) sans compte, sans choix, ou si les
    /// thèmes lui sont fermés.
    /// </summary>
    public async Task<string> ThemeAsync(string? userId)
    {
        if (string.IsNullOrEmpty(userId))
            return SiteThemes.Default;
        await using var db = await dbFactory.CreateDbContextAsync();
        var chosen = await db.Users.Where(u => u.Id == userId).Select(u => u.Theme).FirstOrDefaultAsync();
        return chosen is not null && await MenuRightsService.AllowsFeatureAsync(db, userId, SiteFeatures.Themes)
            ? SiteThemes.Normalize(chosen)
            : SiteThemes.Default;
    }

    /// <summary>Change le thème du compte (le thème par défaut n'est pas enregistré : il suivra un changement de défaut).</summary>
    public async Task<AccountResult> SetThemeAsync(string userId, string key)
    {
        if (SiteThemes.All.FirstOrDefault(t => t.Key == key) is not { } theme)
            return new(false, "Ce thème n'existe pas.");
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await MenuRightsService.AllowsFeatureAsync(db, userId, SiteFeatures.Themes))
            return new(false, "Le choix du thème n'est pas ouvert.");
        var stored = theme.Key == SiteThemes.Default ? null : theme.Key;
        if (await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u.SetProperty(x => x.Theme, stored)) == 0)
            return new(false, "Ce compte n'existe plus.");
        return new(true, $"Thème « {theme.Name} » appliqué.");
    }

    /// <summary>Premier administrateur du site, s'il porte le pseudo de <c>Bank:AdminPseudo</c> (voir <see cref="AdminService"/>).</summary>
    private async Task PromoteIfFirstAdminAsync(ApplicationUser user, string pseudo)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var promoted = await AdminService.PromoteFirstAdminAsync(db, settings.AdminPseudo, user.Id, pseudo);
        if (promoted && logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} ({Pseudo}) : administrateur (Bank:AdminPseudo).", user.Id, pseudo);
    }

    public static string Describe(IdentityResult result) => string.Join(" ", result.Errors.Select(e => e.Description));

    /// <summary>Message d'erreur pour <c>StatusMessage</c> (rouge s'il commence par « Erreur ») : « Erreur : mot de passe incorrect. »</summary>
    public static string AsError(string message) =>
        "Erreur : " + (message.Length == 0 ? message : char.ToLowerInvariant(message[0]) + message[1..]);
}

/// <summary>Messages d'erreur d'Identity en français (ceux que le site peut afficher).</summary>
public sealed class FrenchIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError Error(string code, string description) => new() { Code = code, Description = description };

    public override IdentityError DefaultError() => Error(nameof(DefaultError), "Une erreur inattendue s'est produite : réessaie.");
    public override IdentityError ConcurrencyFailure() =>
        Error(nameof(ConcurrencyFailure), "Ton compte vient d'être modifié ailleurs : recharge la page et recommence.");
    public override IdentityError PasswordMismatch() => Error(nameof(PasswordMismatch), "Mot de passe incorrect.");
    public override IdentityError InvalidToken() => Error(nameof(InvalidToken), "Lien invalide ou expiré.");
    public override IdentityError InvalidUserName(string? userName) => Error(nameof(InvalidUserName), $"Le pseudo « {userName} » n'est pas valide.");
    public override IdentityError InvalidEmail(string? email) => Error(nameof(InvalidEmail), $"L'adresse mail « {email} » n'est pas valide.");
    public override IdentityError DuplicateUserName(string userName) => Error(nameof(DuplicateUserName), $"Le pseudo « {userName} » est déjà pris.");
    public override IdentityError DuplicateEmail(string email) => Error(nameof(DuplicateEmail), $"L'adresse mail « {email} » a déjà un compte.");
    public override IdentityError UserAlreadyHasPassword() => Error(nameof(UserAlreadyHasPassword), "Ce compte a déjà un mot de passe.");
    public override IdentityError PasswordTooShort(int length) =>
        Error(nameof(PasswordTooShort), $"Le mot de passe doit faire au moins {length} caractères.");
    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Error(nameof(PasswordRequiresUniqueChars), $"Le mot de passe doit contenir au moins {uniqueChars} caractères différents.");
    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Error(nameof(PasswordRequiresNonAlphanumeric), "Le mot de passe doit contenir au moins un caractère spécial (ni lettre ni chiffre).");
    public override IdentityError PasswordRequiresDigit() => Error(nameof(PasswordRequiresDigit), "Le mot de passe doit contenir au moins un chiffre.");
    public override IdentityError PasswordRequiresLower() => Error(nameof(PasswordRequiresLower), "Le mot de passe doit contenir au moins une minuscule.");
    public override IdentityError PasswordRequiresUpper() => Error(nameof(PasswordRequiresUpper), "Le mot de passe doit contenir au moins une majuscule.");
}
