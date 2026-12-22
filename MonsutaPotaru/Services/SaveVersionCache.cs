namespace MonsutaPotaru.Services;

/// <summary>
/// Ce qu'on tire du fichier d'une sauvegarde stockée, en mémoire : lire le fichier (jusqu'à 8 Mo) et l'analyser coûte cher, et
/// une page s'affiche autant de fois qu'on veut. Un fichier n'est lu qu'une fois par version
/// (<see cref="Data.StoredSave.Version"/>, que chaque écriture change), et un seul à la fois. Rien n'est gardé en base : une
/// mise à jour du site qui lit les fichiers autrement repart de zéro.
/// </summary>
/// <typeparam name="TKey">La sauvegarde, ou la sauvegarde et la question posée (une offre de la GTS…).</typeparam>
/// <param name="capacity">Valeurs gardées ; au-delà, celle montrée il y a le plus longtemps est oubliée.</param>
/// <param name="sharedTurn">Le tour de lecture, s'il est partagé avec un autre cache.</param>
public sealed class SaveVersionCache<TKey, T>(int capacity, SemaphoreSlim? sharedTurn = null) where TKey : notnull where T : class
{
    private sealed record Entry(int Version, T Value)
    {
        public long LastUse { get; set; }
    }

    private readonly Dictionary<TKey, Entry> kept = []; // une nouvelle version remplace l'ancienne
    private readonly Lock gate = new();
    private readonly SemaphoreSlim turn = sharedTurn ?? new SemaphoreSlim(1, 1);
    private long uses;

    /// <summary>Nombre de valeurs gardées (tests).</summary>
    internal int Count
    {
        get
        {
            lock (gate)
                return kept.Count;
        }
    }

    /// <summary>
    /// La valeur de cette sauvegarde à cette version, tirée du fichier par <paramref name="read"/> si elle n'est pas déjà gardée
    /// (avec la version lue, peut-être plus récente) ; null si <paramref name="read"/> ne trouve plus la sauvegarde.
    /// </summary>
    public Task<T?> GetAsync(TKey key, int version, Func<Task<(int Version, T Value)?>> read) => GetAsync(key, version, _ => true, _ => read());

    /// <summary>
    /// De même, quand la valeur gardée peut ne pas suffire (<paramref name="covers"/> : elle répond à toute la question) ;
    /// <paramref name="read"/> la reçoit alors, pour ne calculer que ce qui manque (null : rien de gardé à cette version).
    /// </summary>
    public async Task<T?> GetAsync(TKey key, int version, Func<T, bool> covers, Func<T?, Task<(int Version, T Value)?>> read)
    {
        if (Find(key, version) is { } known && covers(known))
            return known;
        await turn.WaitAsync();
        try
        {
            var latest = Find(key, version); // peut-être lu pendant l'attente
            if (latest is not null && covers(latest))
                return latest;
            if (await read(latest) is not { } file)
                return null;
            Keep(key, new Entry(file.Version, file.Value));
            return file.Value;
        }
        finally
        {
            turn.Release();
        }
    }

    private T? Find(TKey key, int version)
    {
        lock (gate)
        {
            if (!kept.TryGetValue(key, out var entry) || entry.Version != version)
                return null;
            entry.LastUse = ++uses;
            return entry.Value;
        }
    }

    private void Keep(TKey key, Entry entry)
    {
        lock (gate)
        {
            entry.LastUse = ++uses;
            kept[key] = entry;
            if (kept.Count > capacity)
                kept.Remove(kept.MinBy(k => k.Value.LastUse).Key);
        }
    }
}
