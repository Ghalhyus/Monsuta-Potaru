using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Services;

/// <summary>Ligne du journal des actions d'administration, prête à afficher (onglet « Journal »).</summary>
/// <param name="Target">Pseudo du compte visé ; null : compte sans pseudo ou supprimé depuis plus d'un an.</param>
/// <param name="TargetGone">Le compte visé a été supprimé depuis.</param>
public sealed record AdminJournalEntry(DateTime At, string Actor, string? Target, bool TargetGone, AdminActionKind Kind, string? Detail, string? Reason);

/// <summary>Compte visé par une ligne du journal : son identifiant (aucun une fois supprimé) et son pseudo à ce moment.</summary>
public sealed record AdminTarget(string? Id, string? Pseudo);

/// <summary>Pseudo imposé à un compte, lu au journal.</summary>
/// <param name="FormerPseudo">Pseudo retiré.</param>
/// <param name="BySite">Imposé par le filtre des noms interdits (<see cref="ModerationService.SiteActor"/>), pas par un administrateur.</param>
public sealed record ImposedPseudo(string? FormerPseudo, string? Reason, bool BySite);

/// <summary>Lien « Nouveau mot de passe » créé par un administrateur (<see cref="ModerationService.PasswordLinkAsync"/>).</summary>
public sealed record PasswordLinkResult(bool Ok, string Message, string? Link = null);

/// <summary>
/// Faire respecter le règlement (« Administration », bloc « Comptes ») : suspendre un compte jusqu'à une date ou
/// définitivement (bannir), lever la suspension, imposer un nouveau pseudo, supprimer un compte, donner au joueur un lien
/// de nouveau mot de passe ; et le journal de ces
/// actions et des changements de rôle (onglet « Journal »). Jamais sur soi-même ; sur tout autre compte, administrateurs
/// compris : celui qui agit reste administrateur actif, le site en garde donc toujours un. Chaque action revérifie en base
/// que l'appelant est administrateur et pas suspendu.
/// </summary>
/// <remarks>
/// Une suspension, un pseudo imposé ou une suppression coupent tout de suite ce que fait le compte : les onglets ouverts
/// rechargent leur page (<see cref="AccountRestrictions.Changed"/>, lu par <c>PseudoGuard</c>), ses échanges, combats et
/// parties en cours sont annulés, son tampon de sécurité est renouvelé (déconnexion de ses autres sessions).
/// </remarks>
public sealed class ModerationService(IDbContextFactory<ApplicationDbContext> dbFactory, AccountRestrictions restrictions,
    AccountService accounts, UserManager<ApplicationUser> userManager, LiveActivity live, TimeProvider time,
    ILogger<ModerationService> logger)
{
    /// <summary>Longueur maximale d'un motif.</summary>
    public const int ReasonMaxLength = 500;

    /// <summary>Jours pendant lesquels le journal garde le pseudo et le motif d'un compte supprimé.</summary>
    public const int KeepDeletedDays = 365;

    /// <summary>Lignes du journal affichées (les plus récentes).</summary>
    public const int JournalSize = 200;

    /// <summary>
    /// Début du nom d'utilisateur d'un compte à qui un pseudo est imposé (suivi de son identifiant) : comme pour un compte
    /// d'avant le pseudo, « @ » le rend sans pseudo (<see cref="AccountService.HasPseudo"/>), donc caché partout, et le
    /// site lui fait choisir un pseudo.
    /// </summary>
    public const string PseudoToChangePrefix = "@";

    /// <summary>Auteur, au journal, d'une action faite par le site (pseudo insultant repéré par la liste).</summary>
    public const string SiteActor = "Le site";

    public const string SelfMessage = "Tu ne peux pas faire ça sur ton propre compte.";
    public const string GoneMessage = "Ce compte n'existe plus.";
    public const string ReasonMissingMessage = "Indique le motif : le joueur le lira.";
    public static readonly string ReasonTooLongMessage = $"Le motif fait {ReasonMaxLength} caractères au plus.";

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>Jour d'aujourd'hui à Paris (une suspension se donne jusqu'à un jour inclus).</summary>
    public DateOnly Today => DateOnly.FromDateTime(ParisTime(Now));

    /// <summary>
    /// Suspend le compte jusqu'au jour <paramref name="lastDay"/> inclus (heure de Paris), ou définitivement s'il est null.
    /// Remplace une suspension en cours. Ses offres de la GTS sont retirées (Pokémon rendus dans sa boîte de réception).
    /// </summary>
    public async Task<AdminResult> SuspendAsync(string callerId, string targetId, DateOnly? lastDay, string? reason)
    {
        reason = (reason ?? "").Trim();
        if (CheckReason(reason) is { } refused)
            return new(false, refused);
        if (lastDay is { } day && day < Today)
            return new(false, "Choisis un jour à partir d'aujourd'hui.");
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await CheckCallerAsync(db, callerId, targetId) is { } problem)
            return new(false, problem);
        var target = await TargetAsync(db, targetId);
        if (target is null)
            return new(false, GoneMessage);

        var until = lastDay is { } last ? ParisMidnightUtc(last.AddDays(1)) : DateTime.MaxValue;
        var suspension = new Suspension(until, reason);
        var now = Now;
        await using (var tx = await db.Database.BeginTransactionAsync())
        {
            await db.Users.Where(u => u.Id == targetId).ExecuteUpdateAsync(u => u
                .SetProperty(x => x.SuspendedUntil, until)
                .SetProperty(x => x.SuspensionReason, reason));
            await RenewSecurityStampAsync(db, targetId);
            await db.SyncPairingCodes.Where(c => c.OwnerId == targetId).ExecuteDeleteAsync();
            await db.GtsPokemon.Where(g => g.OwnerId == targetId && g.Status == GtsStatus.Offered)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(g => g.Status, GtsStatus.Cancelled)
                    .SetProperty(g => g.ArrivedAt, now)
                    .SetProperty(g => g.StoredSaveId, (int?)null)
                    .SetProperty(g => g.Note, g => "Ton compte a été suspendu : ton offre est retirée, " + g.Nickname + " te revient."));
            await NoteAsync(db, callerId, new(targetId, target.Name), AdminActionKind.Suspended, Describe(suspension), reason);
            await tx.CommitAsync();
        }
        restrictions.Suspend(targetId, suspension);
        live.EndSessions(targetId);
        live.NotifyGts(targetId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : compte {Target} suspendu ({Detail}).", callerId, targetId, Describe(suspension));
        return new(true, $"{target.Display} est suspendu {Describe(suspension)}.");
    }

    /// <summary>Lève la suspension en cours du compte.</summary>
    public async Task<AdminResult> LiftAsync(string callerId, string targetId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await CheckCallerAsync(db, callerId, targetId) is { } problem)
            return new(false, problem);
        var target = await TargetAsync(db, targetId);
        if (target is null)
            return new(false, GoneMessage);
        var now = Now;
        var lifted = await db.Users.Where(u => u.Id == targetId && u.SuspendedUntil != null && u.SuspendedUntil > now)
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.SuspendedUntil, (DateTime?)null).SetProperty(x => x.SuspensionReason, (string?)null));
        if (lifted == 0)
            return new(false, $"{target.Display} n'est pas suspendu.");
        await NoteAsync(db, callerId, new(targetId, target.Name), AdminActionKind.SuspensionLifted, null, null);
        restrictions.Lift(targetId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : suspension du compte {Target} levée.", callerId, targetId);
        return new(true, $"La suspension de {target.Display} est levée.");
    }

    /// <summary>
    /// Impose au compte de choisir un autre pseudo : l'ancien disparaît tout de suite (le compte n'a plus de pseudo, caché
    /// partout, et l'ancien redevient libre) ; à sa prochaine page, le joueur doit en choisir un nouveau.
    /// </summary>
    public async Task<AdminResult> RequirePseudoChangeAsync(string callerId, string targetId, string? reason)
    {
        reason = (reason ?? "").Trim();
        if (CheckReason(reason) is { } refused)
            return new(false, refused);
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await CheckCallerAsync(db, callerId, targetId) is { } problem)
            return new(false, problem);
        var target = await TargetAsync(db, targetId);
        if (target is null)
            return new(false, GoneMessage);
        if (target.Pseudo is null)
            return new(false, "Ce compte n'a pas de pseudo : il doit déjà en choisir un.");

        await ImposePseudoAsync(db, callerId, new(targetId, target.Pseudo), reason);
        restrictions.RequirePseudoChange(targetId);
        live.EndSessions(targetId);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : nouveau pseudo imposé au compte {Target}.", callerId, targetId);
        return new(true, $"{target.Pseudo} devra choisir un autre pseudo à sa prochaine page.");
    }

    /// <summary>
    /// Retire le pseudo du compte en base et le note au journal ; l'appelant prévient ensuite <see cref="AccountRestrictions"/>
    /// et <see cref="LiveActivity"/>. <paramref name="actorId"/> null : le site lui-même (<see cref="NameModerationService"/>).
    /// </summary>
    internal static async Task ImposePseudoAsync(ApplicationDbContext db, string? actorId, AdminTarget target, string reason)
    {
        var marker = PseudoToChangePrefix + target.Id;
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Users.Where(u => u.Id == target.Id).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.UserName, marker)
            .SetProperty(x => x.NormalizedUserName, marker.ToUpperInvariant()));
        await RenewSecurityStampAsync(db, target.Id!);
        await NoteAsync(db, actorId, target, AdminActionKind.PseudoChangeRequired, null, reason);
        await tx.CommitAsync();
    }

    /// <summary>
    /// Pseudo imposé au compte (le dernier) : motif et auteur, affichés sur la page où il en choisit un autre ; null si
    /// aucun pseudo ne lui est imposé.
    /// </summary>
    public async Task<ImposedPseudo?> ImposedPseudoAsync(string userId)
    {
        if (!restrictions.MustChangePseudo(userId))
            return null;
        await using var db = await dbFactory.CreateDbContextAsync();
        return await ImposedPseudoAsync(db, userId);
    }

    /// <summary>
    /// Supprime le compte, comme s'il le faisait lui-même (<see cref="AccountService.DeleteAccountAsync"/> : base et copies
    /// de sécurité), après avoir retapé son nom (<paramref name="typedName"/>, <see cref="ConfirmationName"/>) et donné un
    /// motif (gardé au journal <see cref="KeepDeletedDays"/> jours).
    /// </summary>
    public async Task<AdminResult> DeleteAsync(string callerId, string targetId, string? typedName, string? reason)
    {
        reason = (reason ?? "").Trim();
        if (CheckReason(reason) is { } refused)
            return new(false, refused);
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await CheckCallerAsync(db, callerId, targetId) is { } problem)
            return new(false, problem);
        var target = await TargetAsync(db, targetId);
        if (target is null || await userManager.FindByIdAsync(targetId) is not { } user)
            return new(false, GoneMessage);
        var expected = ConfirmationName(target.Name);
        if (!string.Equals(AccountService.NormalizePseudo(typedName), expected, StringComparison.OrdinalIgnoreCase))
            return new(false, $"Retape « {expected} » pour confirmer la suppression.");

        live.EndSessions(targetId);
        var result = await accounts.DeleteAccountAsync(user, password: null, byAdmin: true);
        if (!result.Ok)
            return new(false, result.Message);
        restrictions.Delete(targetId);
        // Le compte n'existe plus : la ligne n'a pas de lien vers lui, et son pseudo sera oublié comme les autres.
        await NoteAsync(db, callerId, new(null, target.Name), AdminActionKind.Deleted, null, reason, Now.AddDays(KeepDeletedDays));
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : compte {Target} supprimé.", callerId, targetId);
        return new(true, $"Le compte {target.Display} est supprimé.");
    }

    /// <summary>
    /// Lien « Nouveau mot de passe » pour un joueur qui a oublié le sien sans pouvoir le recevoir par mail (adresse pas
    /// confirmée, ou fausse) : le même que celui du mail (<see cref="AccountMailService.ResetPasswordAsync"/> :
    /// <see cref="AccountTokens.PasswordResetLifespan"/>, une seule fois, blocage levé, 3DS déliées). L'administrateur le
    /// donne lui-même au joueur, après s'être assuré que c'est bien lui. Noté au journal ; le lien n'est écrit nulle part.
    /// </summary>
    public async Task<PasswordLinkResult> PasswordLinkAsync(string callerId, string targetId, string baseUri)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await CheckCallerAsync(db, callerId, targetId) is { } problem)
            return new(false, problem);
        var target = await TargetAsync(db, targetId);
        if (target is null || await userManager.FindByIdAsync(targetId) is not { } user)
            return new(false, GoneMessage);

        var link = AccountMailService.ResetPasswordLink(baseUri, user.Id, await userManager.GeneratePasswordResetTokenAsync(user));
        await NoteAsync(db, callerId, new(targetId, target.Name), AdminActionKind.PasswordLinkCreated, null, null);
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : lien de mot de passe créé pour le compte {Target}.", callerId, targetId);
        return new(true, $"Lien créé pour {target.Display} : il marche {AccountTokens.PasswordResetLifespan.TotalMinutes:0} minutes, " +
            "une seule fois. Donne-le-lui toi-même, en privé : qui a ce lien prend le compte.", link);
    }

    /// <summary>
    /// Ce qu'il faut retaper pour supprimer un compte : son pseudo, son ancien pseudo s'il doit en choisir un autre, ou
    /// « SUPPRIMER » pour un compte qui n'en a jamais eu.
    /// </summary>
    public static string ConfirmationName(string? name) => name ?? "SUPPRIMER";

    /// <summary>Les dernières lignes du journal (les plus récentes d'abord), pour un administrateur (liste vide sinon).</summary>
    public async Task<List<AdminJournalEntry>> JournalAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return [];
        var rows = await db.AdminActions.AsNoTracking().OrderByDescending(a => a.At).ThenByDescending(a => a.Id).Take(JournalSize)
            .Select(a => new { a.At, a.ActorPseudo, a.TargetPseudo, Gone = a.TargetId == null, a.Kind, a.Detail, a.Reason })
            .ToListAsync();
        return [.. rows.Select(r => new AdminJournalEntry(r.At, r.ActorPseudo, r.TargetPseudo, r.Gone, r.Kind, r.Detail, r.Reason))];
    }

    /// <summary>
    /// Efface le pseudo et le motif des lignes dont le compte a été supprimé il y a plus de <see cref="KeepDeletedDays"/>
    /// jours (<see cref="ModerationCleanup"/>, une fois par jour). Nombre de lignes effacées.
    /// </summary>
    public async Task<int> ForgetDeletedAsync()
    {
        var now = Now;
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.AdminActions.Where(a => a.ForgetAt != null && a.ForgetAt <= now).ExecuteUpdateAsync(u => u
            .SetProperty(a => a.TargetPseudo, (string?)null)
            .SetProperty(a => a.Reason, (string?)null)
            .SetProperty(a => a.ForgetAt, (DateTime?)null));
    }

    /// <summary>
    /// Ajoute une ligne au journal. Le pseudo de l'administrateur est relu ; celui de <paramref name="target"/> est celui du
    /// compte visé au moment de l'action. <paramref name="actorId"/> null : le site lui-même (<see cref="SiteActor"/>).
    /// </summary>
    internal static async Task NoteAsync(ApplicationDbContext db, string? actorId, AdminTarget target, AdminActionKind kind,
        string? detail, string? reason, DateTime? forgetAt = null)
    {
        var actor = actorId is null ? SiteActor : await db.Users.Where(u => u.Id == actorId).Select(u => u.UserName).FirstOrDefaultAsync();
        db.AdminActions.Add(new AdminAction
        {
            At = DateTime.UtcNow,
            ActorId = actorId,
            ActorPseudo = AccountService.HasPseudo(actor) ? actor! : "?",
            TargetId = target.Id,
            TargetPseudo = target.Pseudo,
            Kind = kind,
            Detail = detail,
            Reason = string.IsNullOrEmpty(reason) ? null : reason,
            ForgetAt = forgetAt,
        });
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Le compte va être supprimé (par lui-même ou par un administrateur) : le journal garde son pseudo et les motifs
    /// <see cref="KeepDeletedDays"/> jours, puis les efface (<see cref="ForgetDeletedAsync"/>).
    /// </summary>
    internal static Task<int> ForgetLaterAsync(ApplicationDbContext db, string userId, DateTime now) =>
        db.AdminActions.Where(a => a.TargetId == userId)
            .ExecuteUpdateAsync(u => u.SetProperty(a => a.ForgetAt, now.AddDays(KeepDeletedDays)));

    /// <summary>Libellé d'une action du journal : « Suspension jusqu'au 20/12/2026 inclus », « Pseudo imposé »…</summary>
    public static string ActionText(AdminActionKind kind, string? detail) => kind switch
    {
        AdminActionKind.Suspended => $"Suspension {detail}",
        AdminActionKind.SuspensionLifted => "Suspension levée",
        AdminActionKind.PseudoChangeRequired => "Pseudo imposé",
        AdminActionKind.Deleted => "Compte supprimé",
        AdminActionKind.AdminGranted => "Rôle administrateur donné",
        AdminActionKind.PasswordLinkCreated => "Lien de mot de passe créé",
        AdminActionKind.UploadAccepted => $"Envoi refusé accepté : {detail}",
        AdminActionKind.UploadRejected => $"Envoi refusé rejeté : {detail}",
        AdminActionKind.ScreeningRestored => $"Contrôle des envois rétabli : {detail}",
        AdminActionKind.NameForbidden => $"Mot interdit : {detail}",
        AdminActionKind.NameAllowed => $"Nom permis : {detail}",
        AdminActionKind.NameRuleRemoved => $"Règle de nom retirée : {detail}",
        _ => "Rôle administrateur retiré",
    };

    /// <summary>« jusqu'au 20/12/2026 inclus » ou « définitivement ».</summary>
    public static string Describe(Suspension suspension) => suspension.IsDefinitive
        ? "définitivement"
        : $"jusqu'au {LastDay(suspension):dd/MM/yyyy} inclus";

    /// <summary>Dernier jour de la suspension (heure de Paris).</summary>
    public static DateOnly LastDay(Suspension suspension) => DateOnly.FromDateTime(ParisTime(suspension.Until).AddTicks(-1));

    /// <summary>Heure de Paris d'un instant UTC ; sans base des fuseaux horaires (serveur incomplet) : heure d'hiver.</summary>
    public static DateTime ParisTime(DateTime utc)
    {
        utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return Paris is { } zone ? TimeZoneInfo.ConvertTimeFromUtc(utc, zone) : utc.AddHours(1);
    }

    /// <summary>Minuit (heure de Paris) du jour, en UTC.</summary>
    private static DateTime ParisMidnightUtc(DateOnly day)
    {
        var midnight = day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return Paris is { } zone ? TimeZoneInfo.ConvertTimeToUtc(midnight, zone) : DateTime.SpecifyKind(midnight.AddHours(-1), DateTimeKind.Utc);
    }

    private static readonly TimeZoneInfo? Paris = FindParis();

    private static TimeZoneInfo? FindParis()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Paris");
        }
        catch (TimeZoneNotFoundException)
        {
            return null;
        }
    }

    private static string? CheckReason(string reason) => reason.Length switch
    {
        0 => ReasonMissingMessage,
        > ReasonMaxLength => ReasonTooLongMessage,
        _ => null,
    };

    /// <summary>Refus si l'appelant n'est pas administrateur actif, ou vise son propre compte ; null sinon.</summary>
    private static async Task<string?> CheckCallerAsync(ApplicationDbContext db, string callerId, string targetId)
    {
        if (!await AdminService.IsAdminAsync(db, callerId))
            return AdminService.NotAdminMessage;
        return callerId == targetId ? SelfMessage : null;
    }

    /// <summary>Nom d'un compte visé : son pseudo, ou l'ancien si un autre lui est imposé (null : aucun).</summary>
    private sealed record AccountName(string? Pseudo, string? Name)
    {
        public string Display => Name ?? "Ce compte";
    }

    private static async Task<AccountName?> TargetAsync(ApplicationDbContext db, string targetId)
    {
        var userName = await db.Users.Where(u => u.Id == targetId).Select(u => u.UserName).FirstOrDefaultAsync();
        if (userName is null)
            return null;
        if (AccountService.HasPseudo(userName))
            return new(userName, userName);
        return new(null, (await ImposedPseudoAsync(db, targetId))?.FormerPseudo);
    }

    /// <summary>Dernier pseudo imposé au compte, lu au journal, ou null.</summary>
    internal static Task<ImposedPseudo?> ImposedPseudoAsync(ApplicationDbContext db, string userId) =>
        db.AdminActions.Where(a => a.TargetId == userId && a.Kind == AdminActionKind.PseudoChangeRequired)
            .OrderByDescending(a => a.At).ThenByDescending(a => a.Id)
            .Select(a => new ImposedPseudo(a.TargetPseudo, a.Reason, a.ActorId == null && a.ActorPseudo == SiteActor))
            .FirstOrDefaultAsync();

    private static async Task RenewSecurityStampAsync(ApplicationDbContext db, string userId)
    {
        var securityStamp = Guid.NewGuid().ToString("N").ToUpperInvariant(); // calculés ici : EF ne traduit pas NewGuid
        var concurrencyStamp = Guid.NewGuid().ToString();
        await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(u => u
            .SetProperty(x => x.SecurityStamp, securityStamp)
            .SetProperty(x => x.ConcurrencyStamp, concurrencyStamp));
    }
}

/// <summary>
/// Une fois par jour (et au démarrage) : le journal d'administration oublie le pseudo et les motifs des comptes supprimés
/// depuis plus d'un an (<see cref="ModerationService.ForgetDeletedAsync"/>).
/// </summary>
public sealed class ModerationCleanup(IServiceScopeFactory scopes, ILogger<ModerationCleanup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var forgotten = await scope.ServiceProvider.GetRequiredService<ModerationService>().ForgetDeletedAsync();
                if (forgotten > 0 && logger.IsEnabled(LogLevel.Information))
                    logger.LogInformation("Journal d'administration : {Count} ligne(s) de comptes supprimés oubliée(s).", forgotten);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Journal d'administration : échec de l'oubli des comptes supprimés.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
