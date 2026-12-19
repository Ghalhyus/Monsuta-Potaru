namespace MonsutaPotaru.Data;

/// <summary>
/// Souvenir d'un Pokémon tel qu'il était dans un format qu'il a quitté, pour le lui rendre quand il y revient (choix de
/// l'utilisateur, 2026-12-19) : le Pokémon de la 4G descendu en 3G, et celui de la 3G monté en 4G ou plus loin. Une seule
/// table pour la 4G et les générations suivantes ; la 1G et la 2G ont les leurs (<see cref="Gen2Memory"/>,
/// <see cref="Gen3Memory"/>). Une ligne par empreinte (<see cref="Services.PokemonFingerprint"/>) et par génération
/// retenue, pour tout le serveur. Voir <see cref="Services.TransferMemories"/>.
/// </summary>
public class TransferMemory
{
    /// <summary>Empreinte du Pokémon là où il est arrivé.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Génération du Pokémon retenu : 3 (monté de la 3G) ou 4 (descendu de la 4G).</summary>
    public int Generation { get; set; }

    /// <summary>Le Pokémon retenu, au format de cette génération (octets des boîtes, non chiffrés).</summary>
    public byte[] Data { get; set; } = [];

    /// <summary>Le nom qu'il a reçu en arrivant : un autre au retour veut dire qu'il a été renommé entre-temps.</summary>
    public string Nickname { get; set; } = "";

    public DateTime RecordedAt { get; set; }
}
