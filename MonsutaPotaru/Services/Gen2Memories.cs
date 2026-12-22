using Microsoft.EntityFrameworkCore;
using PKHeX.Core;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Souvenir de la 2e génération (<see cref="Gen2Memory"/>, choix de l'utilisateur, 2026-12-18) : un Pokémon d'Or, d'Argent
/// ou de Cristal parti en 1re génération y perd son bonheur, son Pokérus et ses données de capture de Cristal (la 1G n'a
/// aucune case pour eux). Le site les retient à son arrivée en 1G (transfert, retrait, échange, GTS), sous son empreinte, et
/// les lui rend quand il quitte la 1G (vers la 2G, ou vers la 3G et après, qui passent par l'étape 2G) : la ligne est alors
/// supprimée. Un nouvel envoi en 1G la remplace. Les attaques oubliées et l'objet rendu au sac ne sont pas retenus.
/// </summary>
public static class Gen2Memories
{
    /// <summary>Ce que la 1G perdra de ce Pokémon de la 2G.</summary>
    public static Gen2Memory Of(PK2 pk) => new()
    {
        Fingerprint = PokemonFingerprint.Of(pk),
        Friendship = pk.CurrentFriendship,
        Pokerus = pk.PokerusState,
        CaughtData = pk.CaughtData,
    };

    /// <summary>Rend à ce Pokémon revenu en 2G (pas encore rangé) ce qu'il avait avant la 1G ; rien sans souvenir.</summary>
    public static void Restore(PK2 pk, Gen2Memory? memory)
    {
        if (memory is null)
            return;
        pk.CurrentFriendship = (byte)memory.Friendship;
        pk.PokerusState = (byte)memory.Pokerus;
        pk.CaughtData = (ushort)memory.CaughtData;
    }

    /// <summary>
    /// Ce que le souvenir garde, pour la confirmation : « bonheur (120), Pokérus, données de capture » (seulement ce que le
    /// Pokémon a vraiment : pas de Pokérus s'il ne l'a jamais attrapé).
    /// </summary>
    public static string Describe(Gen2Memory memory)
    {
        List<string> parts = [$"bonheur ({memory.Friendship})"];
        if (memory.Pokerus != 0)
            parts.Add("Pokérus");
        if (memory.CaughtData != 0)
            parts.Add("données de capture");
        return string.Join(", ", parts);
    }

    /// <summary>
    /// Retient ou consomme les souvenirs des Pokémon qui viennent de changer de format, dans la transaction de l'appelant :
    /// un Pokémon de la 2G arrivé en 1G laisse son souvenir (remplace l'ancien) ; un Pokémon de la 1G arrivé ailleurs a
    /// retrouvé le sien (<see cref="Restore"/>), supprimé. <paramref name="ownerId"/> : le compte à qui sont ces Pokémon.
    /// </summary>
    public static async Task RecordAsync(ApplicationDbContext db, string ownerId, IEnumerable<(PKM Source, PKM Arrived)> moves, DateTime now)
    {
        foreach (var (source, arrived) in moves)
        {
            if (source is PK2 pk2 && arrived is PK1)
            {
                await WriteAsync(db, ownerId, pk2, arrived, now);
            }
            else if (source is PK1 && arrived is not PK1)
            {
                var fingerprint = PokemonFingerprint.Of(source);
                await db.Database.ExecuteSqlInterpolatedAsync($"DELETE FROM Gen2Memories WHERE OwnerId = {ownerId} AND Fingerprint = {fingerprint}");
            }
        }
    }

    /// <summary>Écrit le souvenir de ce Pokémon de la 2G arrivé en 1G (<paramref name="arrived"/> ; remplace l'ancien).</summary>
    internal static async Task WriteAsync(ApplicationDbContext db, string ownerId, PK2 source, PKM arrived, DateTime now)
    {
        var (m, fingerprint) = (Of(source), PokemonFingerprint.Of(arrived));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO Gen2Memories (OwnerId, Fingerprint, Friendship, Pokerus, CaughtData, RecordedAt)
            VALUES ({ownerId}, {fingerprint}, {m.Friendship}, {m.Pokerus}, {m.CaughtData}, {now})
            ON CONFLICT (OwnerId, Fingerprint) DO UPDATE SET Friendship = excluded.Friendship, Pokerus = excluded.Pokerus,
                CaughtData = excluded.CaughtData, RecordedAt = excluded.RecordedAt
            """);
    }

    /// <summary>
    /// Souvenirs des Pokémon de la 1re et de la 2e génération de ce compte (stockage interne et sauvegardes stockées), par
    /// empreinte : pour les transferts et retraits de « Transfert ».
    /// </summary>
    public static async Task<Dictionary<string, Gen2Memory>> OfOwnerAsync(ApplicationDbContext db, string ownerId)
    {
        var rows = await (
                from p in db.BankPokemon.AsNoTracking()
                where p.OwnerId == ownerId && p.Fingerprint!.StartsWith(PokemonFingerprint.GameBoyPrefix)
                join m in db.Gen2Memories.AsNoTracking() on new { p.OwnerId, Fingerprint = p.Fingerprint! } equals new { m.OwnerId, m.Fingerprint }
                select m)
            .ToListAsync();
        return rows.DistinctBy(m => m.Fingerprint).ToDictionary(m => m.Fingerprint);
    }

    /// <summary>Souvenir de ce Pokémon de la 1G de ce compte (null : aucun, ou pas un Pokémon de la 1G), pour un échange ou la GTS.</summary>
    public static async Task<Gen2Memory?> OfAsync(ApplicationDbContext db, string ownerId, PKM pk)
    {
        if (pk is not PK1)
            return null;
        var fingerprint = PokemonFingerprint.Of(pk);
        return await db.Gen2Memories.AsNoTracking().FirstOrDefaultAsync(m => m.OwnerId == ownerId && m.Fingerprint == fingerprint);
    }
}
