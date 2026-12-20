using System.Globalization;

namespace MonsutaPotaru.Services;

public enum TransferPlaceKind { None, Group, Save }

/// <summary>
/// Ce que montre une colonne de « Transfert » : rien, un groupe du stockage interne (<see cref="Id"/> null : « Stockage
/// interne ») ou une sauvegarde stockée. Rien n'est vérifié ici : une valeur venue de l'adresse ou d'une liste peut être
/// trafiquée, la page et les services vérifient que le groupe ou la sauvegarde est au joueur.
/// </summary>
public readonly record struct TransferPlace(TransferPlaceKind Kind, int? Id = null)
{
    /// <summary>Valeur de « Stockage interne », qui n'a pas de numéro.</summary>
    private const string DefaultGroupKey = "stockage";

    public static readonly TransferPlace None = new(TransferPlaceKind.None);
    public static readonly TransferPlace DefaultGroup = new(TransferPlaceKind.Group);

    public static TransferPlace OfGroup(int? groupId) => new(TransferPlaceKind.Group, groupId);
    public static TransferPlace OfSave(int saveId) => new(TransferPlaceKind.Save, saveId);

    public bool IsGroup => Kind == TransferPlaceKind.Group;

    /// <summary>La sauvegarde montrée, null pour un groupe ou rien.</summary>
    public int? SaveId => Kind == TransferPlaceKind.Save ? Id : null;

    /// <summary>Valeur dans l'adresse et dans la liste : « stockage », « groupe-12 », « 34 » pour une sauvegarde, « » pour rien.</summary>
    public string Key => Kind switch
    {
        TransferPlaceKind.Group => Id is null ? DefaultGroupKey : StorageGroupService.KeyOf(Id),
        TransferPlaceKind.Save => Id!.Value.ToString(CultureInfo.InvariantCulture),
        _ => "",
    };

    /// <summary>Relit une valeur (<see cref="Key"/>) ; <see cref="None"/> si elle est vide ou illisible.</summary>
    public static TransferPlace Parse(string? key)
    {
        if (key == DefaultGroupKey)
            return DefaultGroup;
        if (StorageGroupService.ParseKey(key) is { } group)
            return OfGroup(group);
        return int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var save) ? OfSave(save) : None;
    }
}

/// <summary>
/// Une ligne de la liste d'une colonne de « Transfert » : <paramref name="Label"/> (« Noire — Ghal », « Chromatiques »),
/// <paramref name="Detail"/> dessous (nom du fichier, nombre de Pokémon), <paramref name="FieldText"/> une fois choisie, et
/// dans quoi la recherche regarde.
/// </summary>
public sealed record TransferChoice(TransferPlace Place, string Label, string Detail, string FieldText);
