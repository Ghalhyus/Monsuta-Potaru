namespace MonsutaPotaru.Data;

/// <summary>
/// Groupe du stockage interne, créé par le joueur (page « Mes groupes ») : un rangement de ses Pokémon, sans limite de
/// taille. Le groupe par défaut, « Stockage interne », n'a pas de ligne : un Pokémon du stockage interne sans groupe
/// (<see cref="BankPokemon.StorageGroupId"/> null) y est. Un groupe sert au plus à un living dex global
/// (<see cref="LivingDex.StorageGroupId"/>). Supprimé, ses Pokémon reviennent dans « Stockage interne » et son living dex
/// est supprimé.
/// </summary>
public class StorageGroup
{
    public int Id { get; set; }

    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }

    public string Name { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
