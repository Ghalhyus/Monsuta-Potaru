namespace MonsutaPotaru.Data;

public enum RefusedUploadStatus
{
    /// <summary>En attente de l'administration : le fichier est gardé à part.</summary>
    Pending = 0,

    /// <summary>Accepté par l'administration : la sauvegarde est entrée dans le compte, le fichier gardé à part est supprimé.</summary>
    Accepted = 1,

    /// <summary>Rejeté par l'administration : le fichier est supprimé.</summary>
    Rejected = 2,
}

/// <summary>
/// Envoi de sauvegarde refusé par le contrôle des hackroms et des Pokémon modifiés (<see cref="Services.SaveScreening"/>),
/// gardé de côté pour l'administration (onglet « Envois refusés ») : le fichier est dans le dossier des copies de sécurité
/// du joueur (<see cref="Services.RefusedUploadService.FolderOf"/>), la ligne garde le reste. Un seul envoi en attente par
/// joueur et par partie : un nouvel envoi refusé de la même partie remplace le précédent. La ligne reste une fois l'envoi
/// accepté ou rejeté (historique), le fichier non.
/// </summary>
public class RefusedUpload
{
    public int Id { get; set; }

    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }

    /// <summary>Sauvegarde stockée que l'envoi mettait à jour ; null pour un nouvel envoi.</summary>
    public int? StoredSaveId { get; set; }

    /// <summary>Partie envoyée (<see cref="StoredSave.IdentityKey"/>).</summary>
    public string IdentityKey { get; set; } = "";

    public string GameName { get; set; } = "";
    public string TrainerName { get; set; } = "";
    public string TrainerId { get; set; } = "";

    /// <summary>Nom du fichier envoyé, tel que le joueur l'a nommé.</summary>
    public string FileName { get; set; } = "";

    /// <summary>Nom du fichier gardé à part, dans <see cref="Services.RefusedUploadService.FolderOf"/>.</summary>
    public string DiskName { get; set; } = "";

    /// <summary>Le joueur avait accepté de remplacer la version stockée par un fichier avec moins de temps de jeu.</summary>
    public bool AcceptOlder { get; set; }

    /// <summary>Les indices, en JSON (<see cref="Services.ScreeningIssue"/>).</summary>
    public string Issues { get; set; } = "[]";

    /// <summary>Pokémon capturés par le joueur et contrôlés, pour le message des rencontres impossibles.</summary>
    public int Caught { get; set; }

    public DateTime CreatedAt { get; set; }

    public RefusedUploadStatus Status { get; set; }

    public DateTime? DecidedAt { get; set; }

    /// <summary>Pseudo de l'administrateur qui a accepté ou rejeté l'envoi.</summary>
    public string? DeciderPseudo { get; set; }
}

/// <summary>
/// Pokémon que le site a écrit dans une sauvegarde stockée (Transfert, retrait, échange, GTS), retenu par son empreinte
/// (<see cref="Services.PokemonFingerprint"/>) pour tout le serveur : le contrôle des envois (<see cref="Services.SaveScreening"/>)
/// ne le juge pas, même après un passage en jeu dans une autre partie, ou une sauvegarde supprimée puis renvoyée. Le site
/// fabrique des Pokémon que PKHeX juge illégaux (2G → 3G, Time Capsule…).
/// </summary>
public class SitePokemon
{
    public string Fingerprint { get; set; } = "";

    public DateTime RecordedAt { get; set; }
}
