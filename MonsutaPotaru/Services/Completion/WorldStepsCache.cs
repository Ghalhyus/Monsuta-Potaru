namespace MonsutaPotaru.Services;

/// <summary>Étapes lues dans une sauvegarde ou un monde, et l'avertissement à afficher (ou null).</summary>
public sealed record WorldSteps(IReadOnlyList<CompletionStep> Steps, string? Notice = null);

/// <summary>Fichier d'un monde stocké, et sa version (<see cref="Data.StoredSave.Version"/>).</summary>
public sealed record StoredWorldFile(int Version, byte[] Data);

/// <summary>
/// Étapes de la complétion des mondes Minecraft déjà lus, en mémoire : décompresser et relire un monde (équipe, PC, quêtes,
/// succès, Pokédex) coûte des dizaines de Mo, et une page s'affiche autant de fois qu'on veut, chez son joueur comme chez les
/// autres. Un monde n'est lu qu'une fois par version (chaque écriture du monde en change), et un seul à la fois sur tout le
/// site. Singleton.
/// </summary>
public sealed class WorldStepsCache
{
    /// <summary>Mondes gardés (environ 1 Mo chacun) ; au-delà, celui affiché il y a le plus longtemps est oublié.</summary>
    public const int MaxWorlds = 32;

    private sealed record Entry(int Version, WorldSteps Steps)
    {
        public long LastUse { get; set; }
    }

    private readonly Dictionary<int, Entry> kept = []; // par sauvegarde : une nouvelle version remplace l'ancienne
    private readonly Lock gate = new();
    private readonly SemaphoreSlim turn = new(1, 1);
    private long uses;

    /// <summary>Nombre de mondes gardés (tests).</summary>
    internal int Count
    {
        get
        {
            lock (gate)
                return kept.Count;
        }
    }

    /// <summary>
    /// Étapes de ce monde à cette version, lues par <paramref name="load"/> si elles ne sont pas déjà gardées (le fichier et
    /// sa version, peut-être plus récente ; null s'il n'est plus stocké : aucune étape).
    /// </summary>
    public async Task<WorldSteps> GetAsync(int saveId, int version, Func<Task<StoredWorldFile?>> load)
    {
        if (Find(saveId, version) is { } known)
            return known;
        await turn.WaitAsync();
        try
        {
            if (Find(saveId, version) is { } justRead) // lu pendant l'attente
                return justRead;
            if (await load() is not { } file)
                return new([]);
            var steps = CompletionService.StepsOfWorld(file.Data);
            Keep(saveId, new Entry(file.Version, steps));
            return steps;
        }
        finally
        {
            turn.Release();
        }
    }

    private WorldSteps? Find(int saveId, int version)
    {
        lock (gate)
        {
            if (!kept.TryGetValue(saveId, out var entry) || entry.Version != version)
                return null;
            entry.LastUse = ++uses;
            return entry.Steps;
        }
    }

    private void Keep(int saveId, Entry entry)
    {
        lock (gate)
        {
            entry.LastUse = ++uses;
            kept[saveId] = entry;
            if (kept.Count > MaxWorlds)
                kept.Remove(kept.MinBy(k => k.Value.LastUse).Key);
        }
    }
}
