namespace MonsutaPotaru.Data;

/// <summary>
/// Joueur bloqué par un autre (Multijoueurs → Amis → Bloqués) : une ligne dans le sens de celui qui bloque, mais ses effets
/// valent dans les deux sens (<see cref="Services.BlockService"/>). Supprimée au déblocage, et avec l'un des comptes.
/// </summary>
public class PlayerBlock
{
    public string BlockerId { get; set; } = "";
    public ApplicationUser? Blocker { get; set; }

    public string BlockedId { get; set; } = "";
    public ApplicationUser? Blocked { get; set; }

    public DateTime CreatedAt { get; set; }
}
