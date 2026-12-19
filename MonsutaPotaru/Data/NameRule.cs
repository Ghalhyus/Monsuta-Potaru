namespace MonsutaPotaru.Data;

/// <summary>Ce que fait une règle de l'onglet « Noms interdits » (<see cref="NameRule"/>).</summary>
public enum NameRuleKind : byte
{
    /// <summary>Mot interdit quand il est seul dans un nom (« pute », pas « reputer »).</summary>
    Word = 0,
    /// <summary>Mot interdit même au milieu d'un autre.</summary>
    Anywhere = 1,
    /// <summary>Nom entier permis, bloqué à tort par la liste.</summary>
    Allowed = 2,
}

/// <summary>
/// Règle ajoutée par un administrateur à la liste du site (<see cref="Services.NameFilter"/>) : un mot interdit de plus, ou
/// un nom permis. Aucun lien avec un compte : qui l'a ajoutée est au journal (<see cref="AdminAction"/>).
/// </summary>
public class NameRule
{
    public const int TextMaxLength = 40;

    public int Id { get; set; }
    public NameRuleKind Kind { get; set; }

    /// <summary>Le mot ou le nom, tel que l'administrateur l'a écrit.</summary>
    public string Text { get; set; } = "";

    /// <summary>Le même sans accents ni majuscules (<see cref="BankPokemon.SortKey"/>), unique : un mot n'a qu'une règle.</summary>
    public string Key { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}
