namespace MonsutaPotaru.Data;

/// <summary>
/// Nature d'une ligne du journal de l'inventaire. Les retraits et dépôts (1, 3, 4) n'existent plus depuis la refonte de
/// l'inventaire (2026-12-03 : on paie directement avec l'argent d'une sauvegarde) ; leurs lignes restent dans le journal.
/// </summary>
public enum WalletOperationKind
{
    /// <summary>Ancien : Pokédollars retirés d'une sauvegarde stockée et crédités sur le porte-monnaie du site.</summary>
    WithdrawFromSave = 1,
    /// <summary>Achat d'emplacements de collection, payé par une sauvegarde (avant la refonte : par le porte-monnaie).</summary>
    BuyCollectionSlots = 2,
    /// <summary>Ancien : objets retirés du sac d'une sauvegarde stockée vers l'inventaire du site.</summary>
    WithdrawItemsFromSave = 3,
    /// <summary>Ancien : objets de l'inventaire du site déposés dans le sac d'une sauvegarde stockée.</summary>
    DepositItemsToSave = 4,
    /// <summary>Agrandissement du « Parc », payé par une sauvegarde.</summary>
    ExpandPark = 5,
    /// <summary>Pokédollars ajoutés à une sauvegarde par un administrateur en mode debug (Services.DebugService).</summary>
    DebugCredit = 6,
    /// <summary>Achat d'un nouveau parc (un autre paysage), payé par une sauvegarde.</summary>
    BuyPark = 7,
    /// <summary>
    /// Objets passés directement d'une sauvegarde stockée à une autre (page « Transfert d'inventaire ») : une ligne par
    /// sauvegarde, montant nul, ce qu'elle a envoyé et reçu dans les détails.
    /// </summary>
    TransferItemsBetweenSaves = 8,
}

/// <summary>Ligne du journal des opérations de l'inventaire : argent et objets (jamais modifiée ni supprimée).</summary>
public class WalletOperation
{
    public int Id { get; set; }

    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }

    public DateTime At { get; set; }
    public WalletOperationKind Kind { get; set; }
    /// <summary>Pokédollars entrés (positif) ou sortis (négatif, un achat) de la sauvegarde.</summary>
    public long Amount { get; set; }
    /// <summary>Argent de la sauvegarde après l'opération (avant la refonte : solde du porte-monnaie du site).</summary>
    public long BalanceAfter { get; set; }

    /// <summary>Sauvegarde concernée ; vidé si elle est supprimée depuis (le libellé reste).</summary>
    public int? StoredSaveId { get; set; }
    public StoredSave? StoredSave { get; set; }
    /// <summary>
    /// « Jeu — Dresseur », puis le nom du fichier de la sauvegarde à ce moment-là après un retour à la ligne
    /// (« Rouge / Bleu — Red\nrouge.sav », voir <see cref="SaveLabelOf"/>). Les opérations d'avant la migration
    /// JournalFileNames ont reçu le nom du fichier qu'avait alors la sauvegarde, si elle existait encore.
    /// </summary>
    public string SaveLabel { get; set; } = "";
    /// <summary>Précision affichée dans le journal (ex. « +200 emplacements (1 000 → 1 200) », « 10 × Poké Ball, 2 × Hyper Ball »).</summary>
    public string Details { get; set; } = "";

    /// <summary>Séparateur du nom du fichier dans <see cref="SaveLabel"/> : aucun nom de jeu ni de dresseur n'en contient.</summary>
    public const char FileSeparator = '\n';

    public static string SaveLabelOf(StoredSave save) => $"{save.GameName} — {save.TrainerName}{FileSeparator}{save.FileName}";
}
