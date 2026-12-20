using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Places au parc des Pokémon d'une sauvegarde stockée, le temps de la remplacer (mise à jour, échange, GTS, « Transfert ») :
/// ses Pokémon sont effacés puis recréés (<see cref="StoredSaveService"/>), et leur place (<see cref="ParkMember"/>, liée à
/// leur ligne) partirait avec eux. Relevées avant (<see cref="OfSaveAsync"/>), rendues après (<see cref="Return"/>) à ceux
/// qui sont toujours là, reconnus par leur empreinte (<see cref="PokemonFingerprint"/>).
/// </summary>
internal sealed class ParkStays
{
    private sealed record Stay(string Fingerprint, ushort Species, ParkLandscape Landscape, ParkMember Place);

    private readonly List<Stay> stays;

    private ParkStays(List<Stay> stays) => this.stays = stays;

    /// <summary>Les places des Pokémon de cette sauvegarde, à relever avant de les effacer.</summary>
    public static async Task<ParkStays> OfSaveAsync(ApplicationDbContext db, int saveId)
    {
        var rows = await db.ParkMembers.AsNoTracking()
            .Where(m => m.BankPokemon!.StoredSaveId == saveId && m.BankPokemon.Fingerprint != null && m.BankPokemon.Fingerprint != "")
            .OrderBy(m => m.AddedAt).ThenBy(m => m.BankPokemonId)
            .Select(m => new { Place = m, m.BankPokemon!.Fingerprint, m.BankPokemon.Species, m.Park!.Landscape })
            .ToListAsync();
        return new([.. rows.Select(r => new Stay(r.Fingerprint!, r.Species, r.Landscape, r.Place))]);
    }

    /// <summary>
    /// Rend leur place (parc, arrivée, malus « attaqué ») à ceux de <paramref name="entries"/> (la nouvelle version de la
    /// sauvegarde, pas encore enregistrée) qui étaient au parc. Deux Pokémon de même empreinte : celui de la même espèce
    /// d'abord, et chacun une seule fois. Le parc garde ses règles : un Pokémon qu'il n'accepterait plus (évolution sans
    /// sprites, ou qui ne nage pas, pour l'océan) le quitte. L'appelant enregistre.
    /// </summary>
    public void Return(ApplicationDbContext db, IReadOnlyCollection<BankPokemon> entries)
    {
        if (stays.Count == 0)
            return;
        var present = entries.Where(e => !e.IsEgg && !string.IsNullOrEmpty(e.Fingerprint)).GroupBy(e => e.Fingerprint!)
            .ToDictionary(g => g.Key, g => g.ToList());
        foreach (var stay in stays)
        {
            if (!present.TryGetValue(stay.Fingerprint, out var same) || same.Count == 0)
                continue;
            var entry = same.Find(e => e.Species == stay.Species) ?? same[0];
            same.Remove(entry);
            if (!PokemonSprites.HasDonjonSprites(entry.Species) || ParkLandscapes.Refusal(stay.Landscape, entry.Type1, entry.Type2) is not null)
                continue;
            db.ParkMembers.Add(new ParkMember
            {
                BankPokemon = entry, OwnerId = stay.Place.OwnerId, ParkId = stay.Place.ParkId, AddedAt = stay.Place.AddedAt,
                MalusUntil = stay.Place.MalusUntil, MalusLevels = stay.Place.MalusLevels,
            });
        }
    }
}
