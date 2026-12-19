namespace MonsutaPotaru.Data;

/// <summary>Action d'un administrateur notée au journal (« Administration », onglet « Journal »).</summary>
public enum AdminActionKind
{
    Suspended = 0,
    SuspensionLifted = 1,
    PseudoChangeRequired = 2,
    Deleted = 3,
    AdminGranted = 4,
    AdminRemoved = 5,
    /// <summary>Lien « Nouveau mot de passe » créé par un administrateur pour le joueur (ModerationService.PasswordLinkAsync).</summary>
    PasswordLinkCreated = 6,
    /// <summary>Envoi refusé par le contrôle des hackroms accepté (RefusedUploadService.AcceptAsync) ; le nom du fichier en détail.</summary>
    UploadAccepted = 7,
    /// <summary>Envoi refusé par le contrôle des hackroms rejeté (RefusedUploadService.RejectAsync).</summary>
    UploadRejected = 8,
    /// <summary>Dispense du contrôle retirée à une sauvegarde acceptée (RefusedUploadService.RestoreScreeningAsync).</summary>
    ScreeningRestored = 9,
    /// <summary>Mot interdit dans les noms (NameModerationService) ; le mot en détail, aucun compte visé.</summary>
    NameForbidden = 10,
    /// <summary>Nom permis malgré la liste des noms interdits.</summary>
    NameAllowed = 11,
    /// <summary>Règle de la liste des noms interdits retirée.</summary>
    NameRuleRemoved = 12,
}

/// <summary>
/// Ligne du journal des actions d'administration (<see cref="Services.ModerationService"/>) : qui, quand, sur quel compte,
/// quoi et pourquoi. Les pseudos sont recopiés : la ligne reste lisible après un changement de pseudo ou la suppression
/// d'un compte. Un compte supprimé garde son pseudo et le motif <see cref="Services.ModerationService.KeepDeletedDays"/>
/// jours (<see cref="ForgetAt"/>), puis ils sont effacés.
/// </summary>
public class AdminAction
{
    public int Id { get; set; }

    /// <summary>Moment de l'action (UTC).</summary>
    public DateTime At { get; set; }

    /// <summary>Administrateur qui a agi ; null si son compte a été supprimé depuis (son pseudo reste dans <see cref="ActorPseudo"/>).</summary>
    public string? ActorId { get; set; }
    public ApplicationUser? Actor { get; set; }

    public string ActorPseudo { get; set; } = "";

    /// <summary>Compte visé ; null une fois supprimé.</summary>
    public string? TargetId { get; set; }
    public ApplicationUser? Target { get; set; }

    /// <summary>Pseudo du compte visé au moment de l'action ; null : compte sans pseudo, ou supprimé depuis plus d'un an.</summary>
    public string? TargetPseudo { get; set; }

    public AdminActionKind Kind { get; set; }

    /// <summary>Précision prête à afficher (« jusqu'au 20/12/2026 inclus », « définitivement ») ; null s'il n'y en a pas.</summary>
    public string? Detail { get; set; }

    /// <summary>Motif donné par l'administrateur ; null s'il n'y en a pas, ou effacé.</summary>
    public string? Reason { get; set; }

    /// <summary>Le compte visé a été supprimé : son pseudo et le motif seront effacés à cette date (UTC).</summary>
    public DateTime? ForgetAt { get; set; }
}
