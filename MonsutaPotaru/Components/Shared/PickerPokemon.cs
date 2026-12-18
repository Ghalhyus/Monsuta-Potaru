using MonsutaPotaru.Services;

namespace MonsutaPotaru.Components.Shared;

/// <summary>
/// Ce que la grille des Pokémon à choisir (<see cref="PokemonPickerGrid{TItem}"/>) montre d'un Pokémon : son image (celle
/// de l'œuf pour un œuf), son nom, son niveau (0 : pas de niveau affiché, pour un œuf), sa ligne de détail (« N.12 ·
/// Boîte 1, case 3 »), sa place (bulle des grandes cases), pourquoi il ne peut pas être choisi (null s'il le peut), et
/// le pictogramme de sa petite case (💾 : Pokémon d'une sauvegarde stockée, à la GTS, comme dans « Ma collection »).
/// </summary>
public sealed record PickerPokemon(string SpriteUrl, string Name, bool IsShiny, int Level, string Detail, string Place, string? Problem,
    string? Marker = null)
{
    /// <summary>Bulle d'une petite case (affichage condensé) : le nom et le détail, qu'elle ne montre pas, puis la raison du refus.</summary>
    public string Tooltip => $"{Name} · {Detail}" + (Problem is null ? "" : $" — {Problem}");

    /// <summary>Un Pokémon d'un échange entre amis, public ou interne : « Œuf » au lieu du niveau, sa place dans la sauvegarde.</summary>
    public static PickerPokemon Of(TradeCandidate c) =>
        new(c.SpriteUrl, c.Name, c.IsShiny, c.Level, $"{(c.IsEgg ? "Œuf" : $"N.{c.Level}")} · {c.Location}", c.Location, c.Problem);
}
