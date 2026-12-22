namespace MonsutaPotaru.Data;

/// <summary>
/// Souvenir de la 2e génération d'un Pokémon parti en 1re génération (Or, Argent, Cristal → Rouge, Bleu, Vert, Jaune ;
/// choix de l'utilisateur, 2026-12-18) : ce que la 1G n'a pas de place pour garder, rendu quand il quitte la 1G (vers la
/// 2G, ou vers la 3G et après, qui passent par l'étape 2G). Une ligne par compte et par empreinte
/// (<see cref="Services.PokemonFingerprint"/>, la même en 1G et en 2G) : le souvenir suit le Pokémon d'un joueur à l'autre (échanges, GTS).
/// Voir <see cref="Services.Gen2Memories"/>.
/// </summary>
public class Gen2Memory : IOwnedMemory
{
    /// <summary>
    /// Compte à qui est le Pokémon : un autre joueur peut fabriquer un Pokémon de la même empreinte, qui n'a pas à lire ni à remplacer
    /// ce souvenir. Un échange ou la GTS le transmet (<see cref="Services.MemoryOwners"/>).
    /// </summary>
    public string OwnerId { get; set; } = "";

    /// <summary>Empreinte du Pokémon de la 1re ou de la 2e génération.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Bonheur en 2G.</summary>
    public int Friendship { get; set; }

    /// <summary>Pokérus (octet de la 2G : souche et jours restants ; 0 : jamais attrapé).</summary>
    public int Pokerus { get; set; }

    /// <summary>Données de capture de Cristal (niveau, moment, lieu, sexe du dresseur ; 0 : aucune).</summary>
    public int CaughtData { get; set; }

    public DateTime RecordedAt { get; set; }
}
