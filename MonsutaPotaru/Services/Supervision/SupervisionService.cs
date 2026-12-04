using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Un chiffre et sa valeur actuelle (tuile de la supervision).</summary>
public sealed record SupervisionValue(SupervisionMetric Metric, int Value);

/// <summary>Un point d'une courbe : jour (début de semaine pour un compte par semaine) et valeur.</summary>
public sealed record SupervisionPoint(DateOnly Day, int Value);

/// <summary>Onglet « Activité » : les chiffres du moment, les sauvegardes par jeu et la date du premier relevé (null : aucun).</summary>
public sealed record SupervisionActivity(IReadOnlyList<SupervisionValue> Values, IReadOnlyList<(string Game, int Count)> SavesByGame,
    DateOnly? FirstSnapshot);

/// <summary>Un compte dans l'onglet « Fréquentation » : pseudo (null : pas encore choisi), dernière visite (null : jamais vu), en ligne.</summary>
public sealed record SupervisionVisit(string? Pseudo, DateTime? LastSeenAt, bool Online);

/// <summary>Onglet « Fréquentation » : comptes et visiteurs en ce moment, actifs sur 7 et 30 jours, dernière visite de chaque compte.</summary>
public sealed record SupervisionAttendance(int Online, int Visitors, int Active7, int Active30, IReadOnlyList<SupervisionVisit> Visits);

/// <summary>
/// Administration → Supervision : chiffres du site, relevé quotidien (courbes), comptes par semaine, fréquentation et
/// erreurs. Chaque lecture revérifie en base que le compte est administrateur (null sinon, comme
/// <see cref="AdminService"/> : le cookie peut garder un rôle retiré).
/// </summary>
public sealed class SupervisionService(IDbContextFactory<ApplicationDbContext> dbFactory, PresenceTracker presence, TimeProvider time)
{
    /// <summary>Semaines montrées par « Par semaine ».</summary>
    public const int Weeks = 12;

    private static readonly StringComparer French = StringComparer.Create(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"), ignoreCase: true);

    private DateTime Now => time.GetUtcNow().UtcDateTime;

    /// <summary>
    /// Prend le relevé du jour (UTC) s'il n'est pas encore pris : tous les chiffres de <see cref="SupervisionMetrics.All"/>.
    /// Faux s'il l'était déjà.
    /// </summary>
    public async Task<bool> RecordSnapshotAsync()
    {
        var now = Now;
        var day = DateOnly.FromDateTime(now);
        await using var db = await dbFactory.CreateDbContextAsync();
        if (await db.SupervisionSnapshots.AnyAsync(s => s.Day == day))
            return false;
        var values = new Dictionary<string, int>();
        foreach (var metric in SupervisionMetrics.All)
            values[metric.Key] = await metric.CountAsync(db, now);
        db.SupervisionSnapshots.Add(new SupervisionSnapshot { Day = day, TakenAt = now, Values = JsonSerializer.Serialize(values) });
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Onglet « Activité » (null : pas administrateur).</summary>
    public async Task<SupervisionActivity?> ActivityAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var now = Now;
        var values = new List<SupervisionValue>();
        foreach (var metric in SupervisionMetrics.All)
            values.Add(new(metric, await metric.CountAsync(db, now)));
        var games = await db.StoredSaves.GroupBy(s => s.GameName).Select(g => new { g.Key, Count = g.Count() }).ToListAsync();
        var first = await db.SupervisionSnapshots.OrderBy(s => s.Day).Select(s => (DateOnly?)s.Day).FirstOrDefaultAsync();
        return new(values,
            games.OrderByDescending(g => g.Count).ThenBy(g => g.Key, French).Select(g => (g.Key, g.Count)).ToList(),
            first);
    }

    /// <summary>
    /// Courbe d'un chiffre : sa valeur à chaque relevé, du plus ancien au plus récent (null : pas administrateur ou
    /// chiffre inconnu). Les relevés d'avant l'arrivée du chiffre sont sautés.
    /// </summary>
    public async Task<IReadOnlyList<SupervisionPoint>?> HistoryAsync(string callerId, string metricKey)
    {
        if (SupervisionMetrics.Find(metricKey) is null)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var snapshots = await db.SupervisionSnapshots.OrderBy(s => s.Day).ToListAsync();
        return snapshots
            .Select(s => (s.Day, Values: JsonSerializer.Deserialize<Dictionary<string, int>>(s.Values) ?? []))
            .Where(s => s.Values.ContainsKey(metricKey))
            .Select(s => new SupervisionPoint(s.Day, s.Values[metricKey]))
            .ToList();
    }

    /// <summary>
    /// Un événement compté par semaine (du lundi au dimanche, UTC), les <see cref="Weeks"/> dernières, cette semaine
    /// comprise (null : pas administrateur ou événement inconnu). Chaque point porte le lundi de sa semaine.
    /// </summary>
    public async Task<IReadOnlyList<SupervisionPoint>?> WeeklyAsync(string callerId, string eventKey)
    {
        if (SupervisionMetrics.Events.FirstOrDefault(e => e.Key == eventKey) is not { } supervisionEvent)
            return null;
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var today = DateOnly.FromDateTime(Now);
        var first = MondayOf(today).AddDays(-7 * (Weeks - 1));
        var dates = await supervisionEvent.DatesSinceAsync(db, first.ToDateTime(TimeOnly.MinValue));
        var perWeek = dates.GroupBy(d => MondayOf(DateOnly.FromDateTime(d))).ToDictionary(g => g.Key, g => g.Count());
        return Enumerable.Range(0, Weeks)
            .Select(i => first.AddDays(7 * i))
            .Select(monday => new SupervisionPoint(monday, perWeek.GetValueOrDefault(monday)))
            .ToList();
    }

    /// <summary>Lundi de la semaine de ce jour.</summary>
    public static DateOnly MondayOf(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));

    /// <summary>
    /// Onglet « Fréquentation » (null : pas administrateur). Comptes du plus récemment venu au plus ancien, les jamais vus
    /// à la fin (par pseudo).
    /// </summary>
    public async Task<SupervisionAttendance?> AttendanceAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        var now = Now;
        var online = presence.ConnectedUsers();
        var users = await db.Users.Select(u => new { u.Id, u.UserName, u.LastSeenAt }).ToListAsync();
        var visits = users
            .Select(u => new SupervisionVisit(AccountService.HasPseudo(u.UserName) ? u.UserName : null, u.LastSeenAt, online.Contains(u.Id)))
            .OrderByDescending(v => v.Online)
            .ThenByDescending(v => v.LastSeenAt)
            .ThenBy(v => v.Pseudo is null)
            .ThenBy(v => v.Pseudo, French)
            .ToList();
        return new(online.Count, presence.Visitors(),
            users.Count(u => u.LastSeenAt >= now.AddDays(-7)), users.Count(u => u.LastSeenAt >= now.AddDays(-30)), visits);
    }

    /// <summary>Onglet « Erreurs » : les erreurs gardées, de la plus récente à la plus ancienne (null : pas administrateur).</summary>
    public async Task<IReadOnlyList<SiteError>?> ErrorsAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return null;
        return await db.SiteErrors.OrderByDescending(e => e.Id).ToListAsync();
    }

    /// <summary>Efface toutes les erreurs gardées (faux : pas administrateur).</summary>
    public async Task<bool> ClearErrorsAsync(string callerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return false;
        await db.SiteErrors.ExecuteDeleteAsync();
        return true;
    }
}

/// <summary>
/// Prend le relevé quotidien de la supervision (<see cref="SupervisionService.RecordSnapshotAsync"/>) : au démarrage puis
/// toutes les heures, s'il manque celui du jour. Le premier de la journée arrive donc peu après minuit (UTC), ou au
/// démarrage du site.
/// </summary>
public sealed class SupervisionRecorder(IServiceScopeFactory scopes, ILogger<SupervisionRecorder> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SupervisionService>().RecordSnapshotAsync();
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Supervision : échec du relevé quotidien.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
