using System.ComponentModel.DataAnnotations;

namespace MonsutaPotaru.Data;

/// <summary>
/// Relevé quotidien des chiffres du site (Administration → Supervision), pris une fois par jour par
/// <c>SupervisionRecorder</c> : les courbes de l'onglet « Activité » viennent de ces lignes. Les chiffres sont gardés en
/// JSON (clé du chiffre → valeur, voir <c>SupervisionMetrics</c>) : un chiffre ajouté plus tard n'a pas besoin de
/// migration, sa courbe commence au jour de son premier relevé.
/// </summary>
public class SupervisionSnapshot
{
    /// <summary>Jour du relevé (UTC), un seul par jour.</summary>
    public DateOnly Day { get; set; }

    public DateTime TakenAt { get; set; }

    /// <summary>Les chiffres, en JSON : <c>{"comptes":12,"sauvegardes":30,…}</c>.</summary>
    [MaxLength(4096)]
    public string Values { get; set; } = "{}";
}

/// <summary>
/// Erreur du site (journal de niveau Erreur ou Critique), gardée pour l'onglet « Erreurs » de la supervision : les 200
/// plus récentes seulement (<c>SiteErrorRecorder</c>). Ni compte, ni adresse IP, ni contenu de formulaire : la page et
/// le message.
/// </summary>
public class SiteError
{
    public int Id { get; set; }
    public DateTime At { get; set; }

    /// <summary>« Critique » ou « Erreur ».</summary>
    public bool Critical { get; set; }

    /// <summary>Catégorie du journal (classe qui a écrit l'erreur).</summary>
    [MaxLength(256)]
    public string Category { get; set; } = "";

    /// <summary>Page où l'erreur s'est produite (« collection », « administration/droits »), sans la chaîne de requête ; null si inconnue.</summary>
    [MaxLength(256)]
    public string? Page { get; set; }

    [MaxLength(2000)]
    public string Message { get; set; } = "";

    /// <summary>L'exception (type, message, pile d'appels), coupée à 8 000 caractères ; null s'il n'y en a pas.</summary>
    [MaxLength(8000)]
    public string? Exception { get; set; }
}
