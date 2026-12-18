using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Un chiffre du site suivi par la supervision : clé (dans le relevé quotidien, <see cref="SupervisionSnapshot"/>), nom,
/// groupe (bloc de l'onglet « Activité », ou <see cref="SupervisionMetrics.AttendanceGroup"/> pour l'onglet
/// « Fréquentation ») et son calcul, à l'instant donné (UTC).
/// </summary>
public sealed record SupervisionMetric(string Key, string Label, string Group, Func<ApplicationDbContext, DateTime, Task<int>> CountAsync);

/// <summary>Un événement daté du site, compté par semaine (onglet « Activité », « Par semaine ») : ses dates depuis un instant.</summary>
public sealed record SupervisionEvent(string Key, string Label, Func<ApplicationDbContext, DateTime, Task<List<DateTime>>> DatesSinceAsync);

/// <summary>
/// Catalogue des chiffres de la supervision (Administration → Supervision), dans l'ordre de la page : tous sont relevés
/// chaque jour (<see cref="SupervisionService.RecordSnapshotAsync"/>). Un chiffre ajouté ici commence sa courbe au
/// premier relevé qui suit ; une clé ne se renomme pas (les relevés passés la gardent).
/// </summary>
public static class SupervisionMetrics
{
    /// <summary>Groupe des chiffres de l'onglet « Fréquentation » (pas affichés dans « Activité »).</summary>
    public const string AttendanceGroup = "Fréquentation";

    private const string PokemonGroup = "Pokémon et sauvegardes", MultiplayerGroup = "Multijoueurs";

    public static readonly IReadOnlyList<SupervisionMetric> All =
    [
        new("comptes", "Comptes", "Joueurs", (db, _) => db.Users.CountAsync()),
        new("actifs-7-jours", "Actifs sur 7 jours", AttendanceGroup, (db, now) => ActiveSinceAsync(db, now.AddDays(-7))),
        new("actifs-30-jours", "Actifs sur 30 jours", AttendanceGroup, (db, now) => ActiveSinceAsync(db, now.AddDays(-30))),
        // Tous les emplacements des collections (CollectionCapacity) : stockage interne, sauvegardes stockées, GTS
        new("pokemon-total", "Pokémon au total", PokemonGroup,
            async (db, _) => await db.BankPokemon.CountAsync() + await db.GtsPokemon.CountAsync()),
        new("sauvegardes", "Sauvegardes stockées", PokemonGroup, (db, _) => db.StoredSaves.CountAsync()),
        new("envois-refuses", "Envois refusés en attente", PokemonGroup, // hackroms, Pokémon modifiés : Administration → « Envois refusés »
            (db, _) => db.RefusedUploads.CountAsync(u => u.Status == RefusedUploadStatus.Pending)),
        // BankPokemon garde aussi une copie des Pokémon des sauvegardes stockées (StoredSaveId) : pas le stockage interne
        new("pokemon", "Pokémon du stockage interne", PokemonGroup, (db, _) => db.BankPokemon.CountAsync(p => p.StoredSaveId == null)),
        new("pokemon-parc", "Pokémon au parc", PokemonGroup, (db, _) => db.ParkMembers.CountAsync()),
        new("consoles-3ds", "Consoles 3DS liées", PokemonGroup, (db, _) => db.SyncDevices.CountAsync()),
        new("living-dex", "Living dex", "Défis", (db, _) => db.LivingDexes.CountAsync()),
        new("completions", "Complétions", "Défis", (db, _) => db.Completions.CountAsync()),
        new("rubans", "Pokémon suivis (rubans)", "Défis", (db, _) => db.RibbonTrackers.CountAsync()),
        // Une amitié = deux lignes (une par sens, FriendService)
        new("amities", "Amitiés", MultiplayerGroup, async (db, _) => await db.Friendships.CountAsync() / 2),
        new("echanges", "Échanges", MultiplayerGroup, (db, _) => db.TradeRecords.CountAsync()),
        new("combats", "Combats", MultiplayerGroup, (db, _) => db.BattleRecords.CountAsync()),
        new("offres-gts", "Offres GTS en cours", MultiplayerGroup, (db, _) => db.GtsPokemon.CountAsync(g => g.Status == GtsStatus.Offered)),
        new("echecs", "Parties d'échecs", "Mini-jeux", (db, _) => db.ChessRecords.CountAsync()),
        // Une ligne par joueur de la partie : les parties sont les GameId différents
        new("cache-cache", "Parties de cache-cache", "Mini-jeux", (db, _) => db.HideSeekRecords.Select(h => h.GameId).Distinct().CountAsync()),
    ];

    /// <summary>Événements comptés par semaine, dans l'ordre de la liste de la page.</summary>
    public static readonly IReadOnlyList<SupervisionEvent> Events =
    [
        new("echanges", "Échanges", (db, since) => db.TradeRecords.Where(t => t.At >= since).Select(t => t.At).ToListAsync()),
        new("combats", "Combats", (db, since) => db.BattleRecords.Where(b => b.At >= since).Select(b => b.At).ToListAsync()),
        new("echecs", "Parties d'échecs", (db, since) => db.ChessRecords.Where(c => c.At >= since).Select(c => c.At).ToListAsync()),
        new("cache-cache", "Parties de cache-cache", (db, since) => db.HideSeekRecords.Where(h => h.At >= since)
            .GroupBy(h => h.GameId).Select(g => g.Min(h => h.At)).ToListAsync()),
        new("envois-refuses", "Envois refusés", (db, since) => db.RefusedUploads.Where(u => u.CreatedAt >= since).Select(u => u.CreatedAt).ToListAsync()),
    ];

    /// <summary>Le chiffre de cette clé (null pour une clé inconnue).</summary>
    public static SupervisionMetric? Find(string? key) => All.FirstOrDefault(m => m.Key == key);

    /// <summary>Comptes venus sur le site depuis cet instant (<see cref="ApplicationUser.LastSeenAt"/>).</summary>
    private static Task<int> ActiveSinceAsync(ApplicationDbContext db, DateTime since) =>
        db.Users.CountAsync(u => u.LastSeenAt >= since);
}
