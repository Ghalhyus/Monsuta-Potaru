namespace MonsutaPotaru.Services;

/// <summary>Fonctionnalité réglée dans « Gestion des droits » : clé (dans les droits), nom et ce qu'elle couvre.</summary>
/// <param name="ForVisitors">A un sens sans compte : sinon, pas de case pour les visiteurs, toujours fermée pour eux.</param>
public sealed record SiteFeature(string Key, string Label, string Description, bool ForVisitors = true);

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

    /// <summary>
    /// Choix du thème (« Mon compte » → « Thèmes ») : fermé, les joueurs ont tous <see cref="SiteThemes.Default"/> et leur
    /// choix est effacé (<see cref="MenuRightsService.ResetClosedThemesAsync"/>).
    /// </summary>
    public const string Themes = "themes";

    public static readonly IReadOnlyList<SiteFeature> All =
    [
        new(AllTheMons, "All the Mons", "Mondes Minecraft, leurs Pokémon, living dex et complétion All the Mons"),
        new(Themes, "Thèmes", "Choix du thème dans « Mon compte ». Fermé : les joueurs ont tous Ardoise, et leurs choix sont effacés", ForVisitors: false),
    ];

    /// <summary>Cette fonctionnalité existe et peut être ouverte à ce public.</summary>
    public static bool IsKnown(string key, MenuAudience audience) =>
        All.Any(f => f.Key == key && (f.ForVisitors || audience != MenuAudience.Visitors));
}
