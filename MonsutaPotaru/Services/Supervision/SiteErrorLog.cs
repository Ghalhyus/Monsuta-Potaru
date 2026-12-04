using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Erreurs du journal en attente d'écriture en base : le journal ne peut pas écrire lui-même (il serait appelé par EF
/// pendant l'écriture). File bornée : en cas d'avalanche, les plus anciennes en attente sont perdues.
/// </summary>
public sealed class SiteErrorQueue
{
    public const int Capacity = SiteErrorRecorder.Kept;

    private readonly Channel<SiteError> channel = Channel.CreateBounded<SiteError>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    public void Add(SiteError error) => channel.Writer.TryWrite(error);

    public ChannelReader<SiteError> Reader => channel.Reader;
}

/// <summary>
/// Fournisseur du journal qui garde les erreurs (niveaux Erreur et Critique) pour la supervision (onglet « Erreurs ») :
/// message, exception, catégorie et page. La page vient, dans l'ordre : de l'action en cours dans un circuit
/// (<see cref="CurrentPage"/>), du circuit nommé par l'erreur (« CircuitId », erreur non gérée d'une page), de la requête
/// HTTP (« RequestPath »). Ni compte, ni adresse IP, ni chaîne de requête.
/// </summary>
public sealed class SiteErrorLoggerProvider(SiteErrorQueue queue, PresenceTracker presence, TimeProvider time) : ILoggerProvider, ISupportExternalScope
{
    public const int MessageLength = 2000;
    public const int ExceptionLength = 8000;

    /// <summary>Page de l'action en cours dans un circuit (posée par <see cref="PresenceCircuitHandler"/>).</summary>
    public static readonly AsyncLocal<Func<string?>?> CurrentPage = new();

    /// <summary>Vrai pendant l'écriture des erreurs en base : une erreur de cette écriture ne revient pas dans la file.</summary>
    private static readonly AsyncLocal<bool> suppressed = new();

    private IExternalScopeProvider? scopes;

    public ILogger CreateLogger(string categoryName) => new SiteErrorLogger(this, categoryName);

    public void SetScopeProvider(IExternalScopeProvider scopeProvider) => scopes = scopeProvider;

    public void Dispose()
    {
        // Rien à libérer : la file appartient au conteneur de services
    }

    /// <summary>Ce qui est journalisé jusqu'à la fin du <c>using</c> n'est pas gardé (écriture des erreurs elles-mêmes).</summary>
    public static IDisposable Suppress()
    {
        suppressed.Value = true;
        return new Restore();
    }

    private sealed class Restore : IDisposable
    {
        public void Dispose() => suppressed.Value = false;
    }

    private void Add<TState>(string category, LogLevel level, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (suppressed.Value)
            return;
        queue.Add(new SiteError
        {
            At = time.GetUtcNow().UtcDateTime,
            Critical = level == LogLevel.Critical,
            Category = Cut(category, 256)!,
            Page = Cut(PageOf(state), 256),
            Message = Cut(formatter(state, exception), MessageLength)!,
            Exception = Cut(exception?.ToString(), ExceptionLength),
        });
    }

    private string? PageOf<TState>(TState state)
    {
        if (CurrentPage.Value?.Invoke() is { } page)
            return page;
        if (Value(state, "CircuitId") is { } circuit && presence.PageOf(circuit) is { } circuitPage)
            return circuitPage;
        string? path = null;
        scopes?.ForEachScope((scope, _) => path ??= Value(scope, "RequestPath"), (object?)null);
        // Les messages d'un circuit passent par « /_blazor » : pas une page
        return path is null || path.StartsWith("/_blazor", StringComparison.Ordinal) ? null : path;
    }

    /// <summary>Valeur d'un champ d'un message structuré (« CircuitId », « RequestPath »), en texte.</summary>
    private static string? Value(object? state, string key) =>
        state is IEnumerable<KeyValuePair<string, object?>> fields
            ? fields.FirstOrDefault(f => f.Key == key).Value?.ToString()
            : null;

    private static string? Cut(string? text, int length) =>
        text is null || text.Length <= length ? text : text[..(length - 1)] + "…";

    private sealed class SiteErrorLogger(SiteErrorLoggerProvider provider, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => provider.scopes?.Push(state);

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error && logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel))
                provider.Add(category, logLevel, state, exception, formatter);
        }
    }
}

/// <summary>
/// Écrit en base les erreurs de <see cref="SiteErrorQueue"/>, par paquets, et ne garde que les <see cref="Kept"/> plus
/// récentes (Administration → Supervision, onglet « Erreurs »).
/// </summary>
public sealed class SiteErrorRecorder(SiteErrorQueue queue, IDbContextFactory<ApplicationDbContext> dbFactory, ILogger<SiteErrorRecorder> logger)
    : BackgroundService
{
    public const int Kept = 200;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (await queue.Reader.WaitToReadAsync(stoppingToken))
        {
            var batch = new List<SiteError>();
            while (batch.Count < Kept && queue.Reader.TryRead(out var error))
                batch.Add(error);
            using (SiteErrorLoggerProvider.Suppress())
            {
                try
                {
                    await SaveAsync(dbFactory, batch, stoppingToken);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Pas gardée (Suppress) : sinon une base en panne remplirait la file de ses propres erreurs
                    logger.LogError(e, "Supervision : échec de l'écriture de {Count} erreurs.", batch.Count);
                }
            }
        }
    }

    /// <summary>Ajoute ces erreurs et retire les plus anciennes au-delà de <see cref="Kept"/>.</summary>
    public static async Task SaveAsync(IDbContextFactory<ApplicationDbContext> dbFactory, IReadOnlyCollection<SiteError> errors,
        CancellationToken cancellationToken = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.SiteErrors.AddRange(errors);
        await db.SaveChangesAsync(cancellationToken);
        var oldest = await db.SiteErrors.OrderByDescending(e => e.Id).Skip(Kept).Select(e => (int?)e.Id).FirstOrDefaultAsync(cancellationToken);
        if (oldest is int id)
            await db.SiteErrors.Where(e => e.Id <= id).ExecuteDeleteAsync(cancellationToken);
    }
}
