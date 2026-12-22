namespace MonsutaPotaru.Data;

/// <summary>
/// Souvenir d'un Pokémon qui a changé de génération, gardé pour un compte et sous une empreinte (<see cref="Gen2Memory"/>,
/// <see cref="Gen3Memory"/>, <see cref="TransferMemory"/>) : ce qu'il faut pour le transmettre avec le Pokémon
/// (<see cref="Services.MemoryOwners"/>).
/// </summary>
public interface IOwnedMemory
{
    string OwnerId { get; set; }

    string Fingerprint { get; set; }
}
