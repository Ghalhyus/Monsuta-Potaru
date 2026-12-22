namespace MonsutaPotaru.Data;

/// <summary>
/// Souvenir de la 3e génération d'un Pokémon parti en 2e génération (Rubis, Saphir, Émeraude, Rouge Feu, Vert Feuille →
/// Or, Argent, Cristal ; choix de l'utilisateur, 2026-12-18) : le Pokémon de la 3G tel qu'il est parti (PID, nature,
/// talent, IV, EV, Ball, rubans, lieu, langue, ID secret, jeu d'origine…), qu'il redevient en quittant la 2G (ou la 1G :
/// même empreinte), avec ce qu'il y a gagné. Une ligne par compte et par empreinte de la 1G / 2G
/// (<see cref="Services.PokemonFingerprint"/>). Voir <see cref="Services.Gen3Memories"/>.
/// </summary>
public class Gen3Memory : IOwnedMemory
{
    /// <summary>
    /// Compte à qui est le Pokémon : un autre joueur peut fabriquer un Pokémon de la même empreinte, qui n'a pas à lire ni à remplacer
    /// ce souvenir. Un échange ou la GTS le transmet (<see cref="Services.MemoryOwners"/>).
    /// </summary>
    public string OwnerId { get; set; } = "";

    /// <summary>Empreinte du Pokémon arrivé en 2G.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Le Pokémon de la 3G (80 octets, non chiffrés).</summary>
    public byte[] Data { get; set; } = [];

    /// <summary>Le nom qu'il a reçu en arrivant en 2G : un autre au retour veut dire qu'il a été renommé en 2G.</summary>
    public string Nickname { get; set; } = "";

    public DateTime RecordedAt { get; set; }
}
