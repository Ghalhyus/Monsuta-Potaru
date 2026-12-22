using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Pokémon donnés à un autre joueur (<see cref="GivenPokemon"/>, échange et GTS). Le donneur a encore la vieille version de sa
/// sauvegarde : sans cette mémoire, il la renverrait après y avoir un peu joué et aurait le Pokémon une seconde fois. Une sauvegarde qui
/// contient un Pokémon donné est refusée tant qu'un autre joueur l'a (choix de l'utilisateur, 2026-12-22) ; s'il revient, ou si plus
/// personne ne l'a, elle passe. Revers accepté : deux Pokémon d'événement au même PID sont confondus.
/// </summary>
public static class PokemonGifts
{
    /// <summary>
    /// Un Pokémon passe d'un joueur à un autre, dans la transaction de l'échange et avant qu'il arrive dans la collection du
    /// receveur : ses souvenirs le suivent (<see cref="MemoryOwners"/>), et le site retient que <paramref name="from"/> l'a donné.
    /// </summary>
    public static async Task GiveAsync(ApplicationDbContext db, PKM pk, string from, string to, DateTime now)
    {
        var current = PokemonFingerprint.Of(pk);
        var prints = await TransferMemories.PrintsOfAsync(db, from, pk); // avant de donner les souvenirs, qui les disent
        await MemoryOwners.GiveAsync(db, prints, from, to, keepTheirs: await HasAsync(db, to, current));

        await db.GivenPokemon.Where(g => g.OwnerId == to && g.HolderId == from && g.CurrentFingerprint == current).ExecuteDeleteAsync(); // rendu
        await db.GivenPokemon.Where(g => g.HolderId == from && g.CurrentFingerprint == current)
            .ExecuteUpdateAsync(u => u.SetProperty(g => g.HolderId, to)); // donné plus loin
        foreach (var print in prints)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO GivenPokemon (OwnerId, Fingerprint, HolderId, CurrentFingerprint, GivenAt) VALUES ({from}, {print}, {to}, {current}, {now})
                ON CONFLICT (OwnerId, Fingerprint) DO UPDATE SET HolderId = excluded.HolderId, CurrentFingerprint = excluded.CurrentFingerprint, GivenAt = excluded.GivenAt
                """);
    }

    private static async Task<bool> HasAsync(ApplicationDbContext db, string ownerId, string fingerprint) =>
        await db.BankPokemon.AnyAsync(p => p.OwnerId == ownerId && p.Fingerprint == fingerprint)
        || await db.GtsPokemon.AnyAsync(g => g.OwnerId == ownerId && g.Fingerprint == fingerprint);

    /// <summary>Suit les Pokémon reçus dont un transfert entre générations vient de changer l'empreinte, chez <paramref name="holderId"/>.</summary>
    public static async Task FollowAsync(ApplicationDbContext db, string holderId, IEnumerable<(PKM Source, PKM Arrived)> moves)
    {
        foreach (var (before, after) in moves.Select(m => (PokemonFingerprint.Of(m.Source), PokemonFingerprint.Of(m.Arrived))).Where(m => m.Item1 != m.Item2))
            await db.GivenPokemon.Where(g => g.HolderId == holderId && g.CurrentFingerprint == before)
                .ExecuteUpdateAsync(u => u.SetProperty(g => g.CurrentFingerprint, after));
    }

    /// <summary>
    /// Celles de ces empreintes que ce compte a données et qu'un autre joueur a encore (collection ou GTS). Pas celles que
    /// <paramref name="exceptSaveId"/>, la sauvegarde qu'on met à jour, a déjà : elles n'y reviennent pas (un deuxième Pokémon d'événement).
    /// </summary>
    public static async Task<HashSet<string>> HeldByOthersAsync(ApplicationDbContext db, string ownerId, IReadOnlyCollection<string> fingerprints, int? exceptSaveId)
    {
        var given = db.GivenPokemon.AsNoTracking().Where(g => g.OwnerId == ownerId && fingerprints.Contains(g.Fingerprint)
            && (db.BankPokemon.Any(p => p.OwnerId == g.HolderId && p.Fingerprint == g.CurrentFingerprint)
                || db.GtsPokemon.Any(o => o.OwnerId == g.HolderId && o.Fingerprint == g.CurrentFingerprint)));
        if (exceptSaveId is { } saveId)
            given = given.Where(g => !db.BankPokemon.Any(p => p.StoredSaveId == saveId && p.Fingerprint == g.Fingerprint));
        return await given.Select(g => g.Fingerprint).ToHashSetAsync();
    }

    /// <summary>Refus d'une sauvegarde qui contient ces Pokémon donnés (« Kadabra N.30 ») ; les premiers sont nommés.</summary>
    public static string RefusalMessage(IReadOnlyList<string> pokemon)
    {
        var names = string.Join(", ", pokemon.Take(PokemonFingerprint.MaxNamed));
        var others = pokemon.Count - PokemonFingerprint.MaxNamed;
        var plural = others > 1 ? "s" : "";
        var more = others > 0 ? $" et {others} autre{plural}" : "";
        return pokemon.Count == 1
            ? $"Sauvegarde refusée : 1 Pokémon de cette sauvegarde est maintenant chez un autre joueur, à qui tu l'as donné : {names}. "
                + "Télécharge la version du site et continue ta partie avec elle, ou relâche ce Pokémon dans ton jeu."
            : $"Sauvegarde refusée : {pokemon.Count} Pokémon de cette sauvegarde sont maintenant chez un autre joueur, à qui tu les as donnés : {names}{more}. "
                + "Télécharge la version du site et continue ta partie avec elle, ou relâche ces Pokémon dans ton jeu.";
    }
}
