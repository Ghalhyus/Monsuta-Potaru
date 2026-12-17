namespace MonsutaPotaru.Data;

/// <summary>
/// Un Pokémon demandé en échange d'une offre de la GTS (<see cref="GtsPokemon"/>) : une à
/// <see cref="Services.GtsService.MaxWishes"/> par offre, toutes équivalentes (celui qui accepte donne un Pokémon qui répond
/// à l'une d'elles). Deux demandes d'une offre peuvent viser la même espèce avec d'autres critères, jamais être identiques.
/// </summary>
public class GtsWish
{
    public int Id { get; set; }

    public int GtsPokemonId { get; set; }
    public GtsPokemon? GtsPokemon { get; set; }

    /// <summary>Espèce demandée.</summary>
    public ushort Species { get; set; }
    /// <summary>Niveaux minimal et maximal demandés, compris ; null : pas de borne.</summary>
    public byte? MinLevel { get; set; }
    public byte? MaxLevel { get; set; }
    /// <summary>Sexe demandé : 0 mâle, 1 femelle ; null : peu importe.</summary>
    public byte? Gender { get; set; }
    /// <summary>Chromatique demandé ou refusé ; null : peu importe.</summary>
    public bool? Shiny { get; set; }
    /// <summary>Refuse les Pokémon que l'analyse de légalité de PKHeX signale.</summary>
    public bool LegalOnly { get; set; }
}
