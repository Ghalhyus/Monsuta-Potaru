using Microsoft.AspNetCore.Identity;

namespace MonsutaPotaru.Data;

/// <summary>
/// Réglage du site modifiable depuis la page « Administration » (droits des menus…), gardé en base plutôt que dans la
/// configuration du serveur. L'ancien code d'invitation commun (clé « InviteCode ») a laissé la place aux codes à usage
/// unique (<see cref="InviteCode"/>, migration InviteCodes).
/// </summary>
public class SiteSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Rôles des comptes (Identity), exclusifs : Standard pour tous, Administrateur pour ceux qui gèrent le site (page
/// « Administration », qui peut tout ce que peut un Standard). Créés avec la base (identifiants fixes).
/// </summary>
public static class SiteRoles
{
    public const string Standard = "Standard";
    public const string Admin = "Administrateur";
    public const string StandardId = "standard";
    public const string AdminId = "administrateur";

    public static readonly IdentityRole[] All =
    [
        new() { Id = StandardId, Name = Standard, NormalizedName = "STANDARD", ConcurrencyStamp = StandardId },
        new() { Id = AdminId, Name = Admin, NormalizedName = "ADMINISTRATEUR", ConcurrencyStamp = AdminId },
    ];
}
