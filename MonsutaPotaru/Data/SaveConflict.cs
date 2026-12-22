namespace MonsutaPotaru.Data;

/// <summary>
/// Sauvegarde refusée à un joueur parce qu'un autre compte la stocke déjà : l'un des deux a pu fabriquer son fichier avec le nom et l'ID
/// de dresseur de l'autre. Montrée à l'administration (onglet « Sauvegardes »), qui peut libérer la partie. Une ligne par sauvegarde
/// stockée et par joueur refusé, la dernière tentative ; effacée avec la sauvegarde stockée. Voir <see cref="Services.SaveConflicts"/>.
/// </summary>
public class SaveConflict
{
    public int Id { get; set; }

    /// <summary>La sauvegarde stockée par l'autre compte.</summary>
    public int StoredSaveId { get; set; }
    public StoredSave? StoredSave { get; set; }

    /// <summary>Le joueur refusé.</summary>
    public string ClaimantId { get; set; } = "";
    public ApplicationUser? Claimant { get; set; }

    /// <summary>Nom du fichier refusé.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Temps de jeu du fichier refusé, en secondes.</summary>
    public int PlayTimeSeconds { get; set; }

    /// <summary>Dernière tentative.</summary>
    public DateTime At { get; set; }
}
