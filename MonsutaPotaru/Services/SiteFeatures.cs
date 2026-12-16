namespace MonsutaPotaru.Services;

/// <summary>Fonctionnalité réglée dans « Gestion des droits » : clé (dans les droits), nom et ce qu'elle couvre.</summary>
public sealed record SiteFeature(string Key, string Label, string Description);

/// <summary>
/// Fonctionnalités du site qu'on ouvre aux joueurs et aux visiteurs dans « Gestion des droits »
/// (<see cref="MenuRights.HasFeature"/>). Contrairement aux menus, une fonctionnalité est **fermée** tant qu'elle n'est
/// pas cochée ; les administrateurs l'ont toujours.
/// </summary>
public static class SiteFeatures
{
    /// <summary>
    /// All the Mons (Minecraft) : mondes dans « Mes sauvegardes », Pokémon de Minecraft, living dex et complétion
    /// All the Mons, lignes des statistiques et des crédits. Fermée : rien n'en paraît, même chez un autre joueur.
    /// </summary>
    public const string AllTheMons = "all-the-mons";

    public static readonly IReadOnlyList<SiteFeature> All =
    [
        new(AllTheMons, "All the Mons", "Mondes Minecraft, leurs Pokémon, living dex et complétion All the Mons"),
    ];

    public static bool IsKnown(string key) => All.Any(f => f.Key == key);
}
