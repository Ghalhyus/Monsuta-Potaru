using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Blocages entre joueurs, gardés en mémoire (singleton, relus de la base au démarrage) pour les échanges et les parties en
/// direct (<see cref="TradeHub"/>, <see cref="ChessHub"/>, <see cref="HideSeekHub"/>), qui ne lisent pas la base.
/// </summary>
public sealed class PlayerBlocks
{
    private readonly ConcurrentDictionary<(string Blocker, string Blocked), byte> pairs = new();

    /// <summary>Un blocage de plus ou de moins : les listes publiques des pages ouvertes se relisent.</summary>
    public event Action? Changed;

    /// <summary>L'un des deux a bloqué l'autre : ils ne se voient plus et ne peuvent plus se rejoindre.</summary>
    public bool Between(string a, string b) => pairs.ContainsKey((a, b)) || pairs.ContainsKey((b, a));

    internal void Add(string blockerId, string blockedId)
    {
        pairs[(blockerId, blockedId)] = 0;
        Changed?.Invoke();
    }

    internal void Remove(string blockerId, string blockedId)
    {
        pairs.TryRemove((blockerId, blockedId), out _);
        Changed?.Invoke();
    }

    /// <summary>Au démarrage : les blocages enregistrés.</summary>
    public async Task LoadAsync(ApplicationDbContext db)
    {
        foreach (var b in await db.PlayerBlocks.AsNoTracking().Select(b => new { b.BlockerId, b.BlockedId }).ToListAsync())
            pairs[(b.BlockerId, b.BlockedId)] = 0;
    }
}
