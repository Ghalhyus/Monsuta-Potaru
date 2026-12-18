using MonsutaPotaru.Services;

namespace MonsutaPotaru.Components.Shared;

/// <summary>
/// Réglages de la vue des Pokémon à choisir d'un échange ou de la GTS (<see cref="PokemonPickerGrid{TItem}"/> et sa barre
/// <c>PokemonPickerBar</c>) : ceux de « Ma collection » (sans le mode compact : « Condenser » prend sa place), gardés par
/// la page le temps de la visite (rien dans l'adresse). La recherche et les pastilles valent pour les deux affichages ;
/// l'origine, le tri et les colonnes pour l'affichage condensé seulement.
/// </summary>
public sealed class PickerView
{
    /// <summary>Origine « Stockage interne » (son groupe par défaut), comme la liste de « Ma collection ».</summary>
    public const string BankOrigin = "banque";

    /// <param name="defaultSort">Tri par défaut du compte (« Préférences »), celui de départ.</param>
    public PickerView(CollectionSort defaultSort = default) => Sort = defaultSort;

    public string Search { get; set; } = "";
    public PokemonCriteria Criteria { get; set; } = PokemonCriteria.None;

    /// <summary>Origine choisie (GTS) : vide pour « Tout », <see cref="BankOrigin"/>, un groupe ou une sauvegarde.</summary>
    public string Origin { get; set; } = "";

    public CollectionSort Sort { get; set; }

    /// <summary>Colonnes choisies au curseur ; null : elles suivent la largeur de la fenêtre (<see cref="ScreenColumns"/>).</summary>
    public int? Columns { get; set; }

    /// <summary>Colonnes de la largeur de la fenêtre (<see cref="GridColumns.ForScreen"/>).</summary>
    public int ScreenColumns { get; set; } = GridColumns.Default;

    public int ShownColumns => GridColumns.Clamp(Columns ?? ScreenColumns);

    /// <summary>Ce Pokémon, de cette origine, passe-t-il le choix « Origine » ?</summary>
    public bool FromOrigin(string origin) => Origin.Length == 0 || origin == Origin;
}
