using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Place d'un Pokémon pour le tri « Arrivée » de « Ma collection » : date d'arrivée, place dans sa sauvegarde, identifiant.
/// Les Pokémon d'un échange viennent tous de la même sauvegarde : même date, leur place dans la liste (équipe, puis
/// boîtes), comme la collection range une sauvegarde stockée.
/// </summary>
public readonly record struct PickerArrival(DateTime At, int Position, int Id);

/// <summary>
/// Le tri de « Ma collection » appliqué en mémoire aux Pokémon à choisir d'un échange ou de la GTS : le code de la page
/// (<see cref="BankService.Sorted"/>), sur des lignes de collection faites en mémoire (<see cref="PokemonFilterTraits.ToRow"/>),
/// pour qu'ils tombent dans le même ordre.
/// </summary>
public static class PickerArrangement
{
    /// <summary>Les Pokémon dans l'ordre de ce tri de « Ma collection » (œufs à la fin).</summary>
    public static List<T> Sort<T>(IEnumerable<T> items, CollectionSort sort, Func<T, PokemonFilterTraits> traits, Func<T, PickerArrival> arrival)
    {
        var byRow = new Dictionary<BankPokemon, T>(ReferenceEqualityComparer.Instance); // lignes faites en mémoire : par référence
        foreach (var item in items)
        {
            var row = traits(item).ToRow();
            var at = arrival(item);
            (row.DepositedAt, row.Position, row.Id) = (at.At, at.Position, at.Id);
            byRow[row] = item;
        }
        return [.. BankService.Sorted(byRow.Keys.AsQueryable(), sort).AsEnumerable().Select(row => byRow[row])];
    }
}
