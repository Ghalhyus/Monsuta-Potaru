namespace MonsutaPotaru.Data;

/// <summary>
/// Souvenir d'un Pokémon tel qu'il était dans un format qu'il a quitté, pour le lui rendre quand il y revient (choix de
/// l'utilisateur, 2026-12-19) : le Pokémon de la 4G à la 9G descendu, et celui de la 1G à la 8G monté plus loin. Une seule
/// table pour eux ; la 1G et la 2G ont aussi les leurs, pour un Pokémon qui y descend (<see cref="Gen2Memory"/>,
/// <see cref="Gen3Memory"/>). Une ligne par compte, par empreinte (<see cref="Services.PokemonFingerprint"/>) et par
/// génération retenue. Voir <see cref="Services.TransferMemories"/>.
/// </summary>
public class TransferMemory : IOwnedMemory
{
    /// <summary>
    /// Compte à qui est le Pokémon : un autre joueur peut fabriquer un Pokémon de la même empreinte, qui n'a pas à lire ni à remplacer
    /// ce souvenir. Un échange ou la GTS le transmet (<see cref="Services.MemoryOwners"/>).
    /// </summary>
    public string OwnerId { get; set; } = "";

    /// <summary>Empreinte du Pokémon là où il est arrivé.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Génération du Pokémon retenu : 2 (monté de la 1G ou de la 2G : <see cref="Services.TransferMemories.GameBoy"/>), 3 (monté de la 3G), 4 (descendu de la 4G, ou monté de la 4G en 5G et après), 5 et 6 (de même pour la 5G et la 6G), 7 (descendu de Soleil à Ultra-Lune) ou 70 (Let's Go : <see cref="Services.TransferMemories.LetsGo"/>), aussi quand il monte en 8G, 8 (descendu d'Épée / Bouclier), 81 (de Légendes Arceus) ou 82 (de Diamant Étincelant / Perle Scintillante), aussi quand il monte en 9G, 9 (descendu d'Écarlate / Violet).</summary>
    public int Generation { get; set; }

    /// <summary>Le Pokémon retenu, au format de cette génération (octets des boîtes, non chiffrés).</summary>
    public byte[] Data { get; set; } = [];

    /// <summary>Le nom qu'il a reçu en arrivant : un autre au retour veut dire qu'il a été renommé entre-temps.</summary>
    public string Nickname { get; set; } = "";

    public DateTime RecordedAt { get; set; }
}
