using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Fabrique qui prévient quand un de ses contextes a enregistré, pour les services qui écrivent en arrière-plan
/// (<c>BattleRecorder</c>, <c>SiteErrorRecorder</c>). La base de test n'a qu'une connexion SQLite (<see cref="TestDatabase"/>),
/// que deux fils ne doivent pas utiliser en même temps : interroger la base pendant qu'un tel service y écrit, sur un autre fil,
/// échouait de temps en temps (« SQLite Error 5 », dans <c>CreateFunction</c> ou « database is locked »). Attendre
/// <see cref="Saved"/>, arrêter le service (son arrêt attend la fin de son travail), puis seulement lire la base.
/// </summary>
internal sealed class SignalingFactory(IDbContextFactory<ApplicationDbContext> inner) : IDbContextFactory<ApplicationDbContext>
{
    public TaskCompletionSource Saved { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public ApplicationDbContext CreateDbContext()
    {
        var context = inner.CreateDbContext();
        context.SavedChanges += (_, _) => Saved.TrySetResult();
        return context;
    }
}
