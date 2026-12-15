using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Qui est sur le site en ce moment (Administration → Supervision, « Fréquentation ») : un circuit Blazor par onglet de
/// navigateur ouvert sur une page interactive, avec le compte (null : visiteur sans compte) et la page affichée (pour le
/// journal des erreurs, <see cref="SiteErrorLoggerProvider"/>). En mémoire : vide au redémarrage. Sans dépendance vers le
/// journal ni la base : le fournisseur du journal s'en sert, il ne doit pas dépendre du journal lui-même.
/// </summary>
public sealed class PresenceTracker(TimeProvider time)
{
    /// <summary>Écart minimal entre deux écritures de la dernière visite d'un compte.</summary>
    public static readonly TimeSpan WriteInterval = TimeSpan.FromHours(1);

    private sealed record Visit(string? UserId, Func<string?> Page);

    private readonly ConcurrentDictionary<string, Visit> circuits = new();
    private readonly ConcurrentDictionary<string, DateTime> written = new();

    /// <summary>Un onglet vient de s'ouvrir ou de se fermer (la page de supervision se met à jour).</summary>
    public event Action? Changed;

    /// <summary>Un circuit s'ouvre : son compte (null : visiteur) et de quoi lire sa page au moment voulu.</summary>
    public void Open(string circuitId, string? userId, Func<string?> page)
    {
        circuits[circuitId] = new(userId, page);
        Changed?.Invoke();
    }

    public void Close(string circuitId)
    {
        if (circuits.TryRemove(circuitId, out _))
            Changed?.Invoke();
    }

    /// <summary>Comptes qui ont au moins un onglet ouvert.</summary>
    public IReadOnlySet<string> ConnectedUsers() =>
        circuits.Values.Where(v => v.UserId is not null).Select(v => v.UserId!).ToHashSet();

    /// <summary>Onglets ouverts sans compte (visiteurs).</summary>
    public int Visitors() => circuits.Values.Count(v => v.UserId is null);

    /// <summary>Page affichée par ce circuit (« /collection »), null s'il n'est pas suivi.</summary>
    public string? PageOf(string circuitId) => circuits.TryGetValue(circuitId, out var visit) ? visit.Page() : null;

    /// <summary>
    /// Faut-il écrire la dernière visite de ce compte ? Oui au plus une fois par <see cref="WriteInterval"/> (retenu ici, pour
    /// ne pas interroger la base à chaque onglet ouvert).
    /// </summary>
    public bool ShouldWrite(string userId, out DateTime now)
    {
        now = time.GetUtcNow().UtcDateTime;
        if (written.TryGetValue(userId, out var last) && now - last < WriteInterval)
            return false;
        written[userId] = now;
        return true;
    }
}

/// <summary>
/// Suit chaque circuit Blazor (un par onglet) pour <see cref="PresenceTracker"/> : compte et page à l'ouverture, dernière
/// visite du compte (<see cref="ApplicationUser.LastSeenAt"/>) à l'ouverture et à chaque reconnexion, page en cours pendant
/// le traitement de chaque action (journal des erreurs, <see cref="SiteErrorLoggerProvider.CurrentPage"/>).
/// </summary>
public sealed class PresenceCircuitHandler(PresenceTracker tracker, AuthenticationStateProvider auth, NavigationManager navigation,
    IDbContextFactory<ApplicationDbContext> dbFactory) : CircuitHandler
{
    /// <summary>Début de la chaîne de requête ou de l'ancre d'une adresse.</summary>
    private static readonly char[] QueryOrFragment = ['?', '#'];

    private string? userId;

    public override Task OnCircuitOpenedAsync(Circuit circuit, CancellationToken cancellationToken) => OpenAsync(circuit.Id);

    /// <summary>Connexion établie (ouverture, ou retour après une coupure) : la visite compte.</summary>
    public override Task OnConnectionUpAsync(Circuit circuit, CancellationToken cancellationToken) => TouchAsync(cancellationToken);

    /// <summary>Le circuit s'ouvre : son compte (celui de la connexion) et sa page.</summary>
    internal async Task OpenAsync(string circuitId)
    {
        var state = await auth.GetAuthenticationStateAsync();
        userId = state.User.FindFirstValue(ClaimTypes.NameIdentifier);
        tracker.Open(circuitId, userId, CurrentPage);
    }

    /// <summary>Écrit la dernière visite du compte, au plus une fois par heure (rien pour un visiteur).</summary>
    internal async Task TouchAsync(CancellationToken cancellationToken = default)
    {
        if (userId is null || !tracker.ShouldWrite(userId, out var now))
            return;
        var since = now - PresenceTracker.WriteInterval;
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        await db.Users.Where(u => u.Id == userId && (u.LastSeenAt == null || u.LastSeenAt < since))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LastSeenAt, now), cancellationToken);
    }

    public override Task OnCircuitClosedAsync(Circuit circuit, CancellationToken cancellationToken)
    {
        tracker.Close(circuit.Id);
        return Task.CompletedTask;
    }

    /// <summary>Chaque action du joueur (clic, navigation) : une erreur écrite pendant son traitement connaît la page.</summary>
    public override Func<CircuitInboundActivityContext, Task> CreateInboundActivityHandler(Func<CircuitInboundActivityContext, Task> next) =>
        async context =>
        {
            // Dans une méthode async : la valeur ne vaut que pour ce traitement, pas pour celui qui l'a lancé
            SiteErrorLoggerProvider.CurrentPage.Value = CurrentPage;
            await next(context);
        };

    /// <summary>Page affichée, depuis la racine du site et sans la chaîne de requête (« /joueurs/sacha/collection »).</summary>
    internal string? CurrentPage()
    {
        var relative = navigation.ToBaseRelativePath(navigation.Uri);
        return "/" + relative.Split(QueryOrFragment)[0];
    }
}
