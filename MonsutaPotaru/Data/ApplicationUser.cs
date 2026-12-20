using Microsoft.AspNetCore.Identity;

namespace MonsutaPotaru.Data;

// Add profile data for application users by adding properties to the ApplicationUser class
public class ApplicationUser : IdentityUser
{
    /// <summary>
    /// Nombre maximal de Pokémon dans la collection (banque + sauvegardes stockées), agrandi en achetant des
    /// emplacements avec les Pokédollars d'une sauvegarde stockée (voir <see cref="Services.CollectionCapacity"/>).
    /// </summary>
    public int CollectionLimit { get; set; } = Services.CollectionCapacity.DefaultLimit;

    /// <summary>Thème choisi dans « Mon compte » → « Thèmes » (clé de <see cref="Services.SiteThemes"/>) ; null : le thème par défaut.</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(32)]
    public string? Theme { get; set; }

    /// <summary>
    /// Tris par défaut choisis dans « Mon compte » → « Préférences » (inventaire, collection, living dex) et disposition des
    /// écrans d'un combat, en JSON (voir <see cref="Services.SortPreferences"/>) ; null : les réglages d'origine du site.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(1024)]
    public string? SortPreferences { get; set; }

    /// <summary>
    /// Qui peut voir les pages cochées (<see cref="PublicPages"/>), « Mon compte » → « Visibilité » : tout le monde, les amis
    /// seulement (trouvable dans la recherche pour recevoir des demandes), ou personne (introuvable, ami par code
    /// seulement). Voir <see cref="Services.PlayerService"/>.
    /// </summary>
    public ProfileAudience Audience { get; set; }

    /// <summary>Pages que les autres joueurs peuvent consulter, en lecture seule, selon <see cref="Audience"/>.</summary>
    public PublicPages PublicPages { get; set; } = PublicPages.All;

    /// <summary>
    /// Code ami (« ABCD-EFGH », <see cref="Services.FriendService"/>) : tapé par un autre joueur, il m'envoie une demande
    /// d'ami, même si mon profil est introuvable. Tiré au premier besoin, régénérable ; null tant qu'il n'a pas servi.
    /// </summary>
    [System.ComponentModel.DataAnnotations.MaxLength(16)]
    public string? FriendCode { get; set; }

    /// <summary>
    /// Dernière visite (UTC) : ouverture ou reprise d'une page interactive du site (<see cref="Services.PresenceTracker"/>),
    /// écrite au plus une fois par heure. Null : pas revenu depuis l'arrivée de la colonne (Administration → Supervision,
    /// « Jamais vu »).
    /// </summary>
    public DateTime? LastSeenAt { get; set; }

    /// <summary>
    /// Suspendu par un administrateur jusqu'à cet instant (UTC, exclu) ; <see cref="DateTime.MaxValue"/> : définitivement
    /// (banni) ; null ou passé : pas suspendu. Voir <see cref="Services.ModerationService"/>.
    /// </summary>
    public DateTime? SuspendedUntil { get; set; }

    /// <summary>Motif de la suspension, affiché au joueur (<see cref="Services.ModerationService.ReasonMaxLength"/> caractères au plus).</summary>
    [System.ComponentModel.DataAnnotations.MaxLength(500)]
    public string? SuspensionReason { get; set; }

    /// <summary>
    /// Version du règlement acceptée (<see cref="Services.SiteRules.Version"/>) ; null : jamais demandé (compte d'avant le
    /// règlement). Différente de la version en vigueur : le site attend l'accord du joueur (<c>PseudoGuard</c>).
    /// </summary>
    public int? RulesVersion { get; set; }

    /// <summary>Quand cette version a été acceptée (UTC).</summary>
    public DateTime? RulesAcceptedAt { get; set; }
}

/// <summary>Pages d'un joueur que les autres peuvent consulter (profil public), en lecture seule.</summary>
[Flags]
public enum PublicPages
{
    None = 0,
    Collection = 1,
    Park = 2,
    Inventory = 4,
    LivingDex = 8,
    /// <summary>Page « Statistiques » (argent, living dex, rubans, complétions, échanges, combats) ; cochée pour tous à son arrivée.</summary>
    Statistics = 16,
    /// <summary>Pages « Complétion (100 %) » (la liste et chaque complétion) ; cochée pour tous à son arrivée.</summary>
    Completion = 32,
    All = Collection | Park | Inventory | LivingDex | Statistics | Completion,
}

/// <summary>Qui peut voir les pages d'un joueur (« Mon compte » → « Visibilité »).</summary>
public enum ProfileAudience
{
    /// <summary>Tout le monde : trouvable, pages cochées visibles de tous.</summary>
    Everyone = 0,
    /// <summary>Amis seulement : trouvable (demandes d'ami possibles), pages cochées visibles de ses amis.</summary>
    Friends = 1,
    /// <summary>Personne : introuvable, aucune page visible, même des amis ; ami par code seulement.</summary>
    Nobody = 2,
}
