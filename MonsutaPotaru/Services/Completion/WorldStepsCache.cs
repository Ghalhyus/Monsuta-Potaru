namespace MonsutaPotaru.Services;

/// <summary>Étapes lues dans une sauvegarde ou un monde, et l'avertissement à afficher (ou null).</summary>
public sealed record WorldSteps(IReadOnlyList<CompletionStep> Steps, string? Notice = null);

/// <summary>Fichier d'un monde stocké, et sa version (<see cref="Data.StoredSave.Version"/>).</summary>
public sealed record StoredWorldFile(int Version, byte[] Data);

/// <summary>
/// Étapes de la complétion des mondes Minecraft déjà lus, en mémoire : décompresser et relire un monde (équipe, PC, quêtes,
/// succès, Pokédex) coûte des dizaines de Mo, et une page s'affiche autant de fois qu'on veut, chez son joueur comme chez les
/// autres. Un monde n'est lu qu'une fois par version, et un seul à la fois sur tout le site (<see cref="SaveVersionCache{TKey, T}"/>).
/// Singleton.
/// </summary>
public sealed class WorldStepsCache
{
    /// <summary>Mondes gardés (environ 1 Mo chacun) ; au-delà, celui affiché il y a le plus longtemps est oublié.</summary>
    public const int MaxWorlds = 32;

    private readonly SaveVersionCache<int, WorldSteps> kept = new(MaxWorlds);

    /// <summary>Nombre de mondes gardés (tests).</summary>
    internal int Count => kept.Count;

    /// <summary>
    /// Étapes de ce monde à cette version, lues par <paramref name="load"/> si elles ne sont pas déjà gardées (le fichier et
    /// sa version, peut-être plus récente ; null s'il n'est plus stocké : aucune étape).
    /// </summary>
    public async Task<WorldSteps> GetAsync(int saveId, int version, Func<Task<StoredWorldFile?>> load) =>
        await kept.GetAsync(saveId, version, async () =>
            await load() is { } file ? (file.Version, CompletionService.StepsOfWorld(file.Data)) : null) ?? new([]);
}
