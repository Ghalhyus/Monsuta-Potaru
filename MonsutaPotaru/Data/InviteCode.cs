namespace MonsutaPotaru.Data;

/// <summary>
/// Code d'invitation à usage unique, créé par un administrateur (« Administration », onglet « Général ») pour qu'il le
/// donne à quelqu'un : il permet une seule inscription, pendant <see cref="Services.InviteService.ValidDays"/> jours. Le
/// compte créé avec lui y est relié ; la ligne est effacée avec ce compte.
/// </summary>
public class InviteCode
{
    public int Id { get; set; }

    /// <summary>Code sans tirets ni espaces, en majuscules (<see cref="Services.SyncService.NormalizeCode"/>) ; unique.</summary>
    public string Code { get; set; } = "";

    public DateTime CreatedAt { get; set; }

    /// <summary>Fin de validité (UTC) ; null : jamais (le premier code, pour le premier administrateur).</summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>Révoqué par un administrateur avant d'avoir servi : il ne permet plus de s'inscrire.</summary>
    public DateTime? RevokedAt { get; set; }

    /// <summary>Inscription faite (ou en cours : <see cref="UsedById"/> encore null) ; un seul usage.</summary>
    public DateTime? UsedAt { get; set; }

    /// <summary>Compte créé avec ce code (supprimé avec lui).</summary>
    public string? UsedById { get; set; }
    public ApplicationUser? UsedBy { get; set; }
}
