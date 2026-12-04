using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>Forme d'un lieu sur la carte : une ville (case carrée), une route (trait) ou un donjon, un bâtiment (pastille).</summary>
public enum CompletionMapShape { Town, Route, Spot }

/// <summary>
/// Un lieu de la carte, en cases de la carte du jeu (20 × 18 pour Kanto, d'après pokered) : une ville par sa case (coin
/// haut gauche), une route par les points de son trait, une pastille par son centre ; son nom court et où l'écrire.
/// </summary>
/// <param name="Zone">Nom du lieu dans les tables (<see cref="CompletionStep.Zone"/>).</param>
/// <param name="Anchor">Alignement du nom (<c>start</c>, <c>middle</c>, <c>end</c> : <c>text-anchor</c> du SVG).</param>
public sealed record CompletionMapZone(string Zone, CompletionMapShape Shape, double[] Points, string Label, double LabelX,
    double LabelY, string Anchor = "middle")
{
    /// <summary>Points du trait d'une route, au format SVG (« M 2.5 11 L 2.5 9 »).</summary>
    public string Path => string.Join(" ", Points.Chunk(2).Select((p, i) =>
        $"{(i == 0 ? "M" : "L")} {Number(p[0])} {Number(p[1])}"));

    /// <summary>Nombre écrit pour le SVG (point décimal, quelle que soit la culture).</summary>
    public static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Couleur d'un lieu : rien à faire (gris), moins de la moitié faite (rouge), au moins la moitié (jaune), tout fait (vert).</summary>
public enum CompletionMapStatus { Empty, Low, Half, Done }

/// <summary>Un lieu de la carte et son avancement : étapes faites et en tout, toutes sections confondues (sans le Pokédex).</summary>
public sealed record CompletionMapArea(CompletionMapZone Zone, int Done, int Total)
{
    /// <summary>
    /// Vert quand tout est fait, jaune à partir de la moitié (50 % pile compris), rouge en dessous ; gris sans objectif.
    /// Une étape ratée compte comme pas faite : le lieu ne redevient jamais vert (le 100 % reste strict).
    /// </summary>
    public CompletionMapStatus Status => (Total, Done) switch
    {
        (0, _) => CompletionMapStatus.Empty,
        var (total, done) when done == total => CompletionMapStatus.Done,
        var (total, done) when done * 2 >= total => CompletionMapStatus.Half,
        _ => CompletionMapStatus.Low,
    };
}

/// <summary>Carte d'une région : sa taille en cases, son contour (terre et îles) et ses lieux.</summary>
public sealed record CompletionMap(string Name, int Width, int Height, IReadOnlyList<string> Land, IReadOnlyList<CompletionMapZone> Zones);

/// <summary>
/// Cartes des complétions (pour l'instant Kanto, de Rouge, Bleu et Jaune) : chaque lieu des tables colorié selon son
/// avancement ; un clic montre la page de la complétion réduite à ce lieu (sans le Pokédex, qui n'a pas de lieu).
/// </summary>
public static partial class CompletionMaps
{
    private const string BourgPalette = "Bourg Palette", Jadielle = "Jadielle", Argenta = "Argenta", Azuria = "Azuria";
    private const string Lavanville = "Lavanville", Carmin = "Carmin sur Mer", Celadopole = "Céladopole", Parmanie = "Parmanie";
    private const string CramoisIle = "Cramois'Île", Safrania = "Safrania", Indigo = "Plateau Indigo";

    private static CompletionMapZone Town(string zone, double x, double y, double labelX, double labelY, string anchor = "middle") =>
        new(zone, CompletionMapShape.Town, [x, y], zone, labelX, labelY, anchor);

    private static CompletionMapZone Route(int number, double labelX, double labelY, params double[] points) =>
        new($"Route {number}", CompletionMapShape.Route, points, number.ToString(CultureInfo.InvariantCulture), labelX, labelY);

    private static CompletionMapZone Spot(string zone, string label, double x, double y, double labelX, double labelY,
        string anchor = "middle") => new(zone, CompletionMapShape.Spot, [x, y], label, labelX, labelY, anchor);

    /// <summary>
    /// Kanto, dessinée d'après la carte du jeu (cases de <c>data/maps/town_map_entries.asm</c> de pokered) : villes, routes,
    /// et une pastille par donjon ou bâtiment, collée à sa ville. La Route 7 et la Cave Taupiqueur n'ont aucun objectif.
    /// </summary>
    public static readonly CompletionMap Kanto = new("Kanto", 20, 18,
        [
            // Le continent, puis Cramois'Île et les Îles Écume.
            "M 0 0 L 13.4 0 L 13.4 1.1 L 17 1.1 L 17 11.2 L 15.6 12.4 L 12.6 12.4 L 12.6 14.3 L 4 14.3 L 4 12.5 L 3.6 12.1 L 0 12.1 Z",
            "M 1.4 14.6 L 3.6 14.6 L 3.6 17.2 L 1.4 17.2 Z",
            "M 4.9 14.9 L 6.1 14.9 L 6.1 16.1 L 4.9 16.1 Z",
        ],
        [
            Town(BourgPalette, 2, 11, 1.85, 11.65, "end"),
            Route(1, 2.95, 10.15, 2.5, 11, 2.5, 9),
            Town(Jadielle, 2, 8, 3.15, 8.65, "start"),
            Route(22, 1.25, 8.25, 2, 8.5, 0.5, 8.5),
            Route(2, 2.95, 7.2, 2.5, 8, 2.5, 4),
            Spot("Forêt de Jade", "Forêt de Jade", 3.6, 6.2, 3.75, 6.85),
            Town(Argenta, 2, 3, 2.5, 2.75),
            Route(3, 4.75, 3.3, 3, 3.5, 6.5, 3.5, 6.5, 2.9),
            Spot("Mont Sélénite", "Mont Sélénite", 6.5, 2.5, 6.5, 1.9),
            Route(4, 8.4, 2.3, 6.9, 2.5, 10, 2.5),
            Town(Azuria, 10, 2, 11.15, 2.25, "start"),
            Route(24, 10.95, 1.4, 10.5, 2, 10.5, 0.85),
            Route(25, 11.6, 0.3, 10.75, 0.5, 12.6, 0.5),
            Route(5, 10.95, 4.15, 10.5, 3, 10.5, 5),
            Spot("Souterrain", "Souterrain", 9.55, 7.4, 9.1, 7.5, "end"),
            Route(6, 10.95, 7.6, 10.5, 6, 10.5, 9),
            Town(Carmin, 10, 9, 10.05, 10.62, "start"),
            Spot("S.S. Anne", "S.S. Anne", 9.45, 10.5, 9.0, 10.6, "end"),
            Route(11, 12.6, 9.3, 11, 9.5, 14.3, 9.5),
            Spot("Cave Taupiqueur", "Cave Taupiqueur", 3.6, 4.7, 4.05, 4.8, "start"),
            Route(9, 12.6, 2.3, 11, 2.5, 14.3, 2.5),
            Route(10, 14.95, 2.3, 14.5, 2.5, 14.5, 5),
            Spot("Grotte", "Grotte", 15.35, 3.4, 15.8, 3.5, "start"),
            Town(Lavanville, 14, 5, 13.85, 4.85, "end"),
            Spot("Tour Pokémon", "Tour Pokémon", 15.55, 5.5, 16.0, 5.6, "start"),
            Route(8, 12.6, 5.3, 11, 5.5, 14, 5.5),
            Route(7, 9.0, 5.3, 8, 5.5, 10, 5.5),
            Town(Celadopole, 7, 5, 7.5, 6.55),
            Spot("Repaire Rocket", "Repaire Rocket", 7.5, 4.4, 7.5, 3.85),
            Route(16, 6.1, 5.3, 7, 5.5, 5.2, 5.5),
            Route(17, 4.55, 9.4, 5, 5.7, 5, 13.3),
            Route(18, 6.6, 13.3, 5.2, 13.5, 8, 13.5),
            Route(12, 14.95, 8.0, 14.5, 6, 14.5, 11.3),
            Route(13, 13.0, 11.3, 14.5, 11.5, 11.7, 11.5),
            Route(14, 11.95, 12.6, 11.5, 11.7, 11.5, 13.3),
            Route(15, 10.2, 13.3, 11.3, 13.5, 9, 13.5),
            Town(Parmanie, 8, 13, 7.85, 14.25, "end"),
            Spot("Parc Safari", "Parc Safari", 8.5, 12.3, 8.5, 11.75),
            Town(Safrania, 10, 5, 9.85, 6.3, "end"),
            Spot("Sylphe SARL", "Sylphe SARL", 11.45, 4.45, 11.9, 4.2, "start"),
            Route(19, 8.95, 15.1, 8.5, 14, 8.5, 15.5, 6.1, 15.5),
            Route(20, 4.25, 15.3, 4.9, 15.5, 3, 15.5),
            Spot("Îles Écume", "Îles Écume", 5.5, 15.5, 5.5, 16.5),
            Town(CramoisIle, 2, 15, 1.85, 15.6, "end"),
            Spot("Manoir Pokémon", "Manoir Pokémon", 2.5, 16.6, 2.5, 17.35),
            Route(21, 2.95, 13.4, 2.5, 12, 2.5, 15),
            Spot("Centrale", "Centrale", 16.3, 4.35, 16.75, 4.45, "start"),
            Route(23, 0.95, 6.2, 0.5, 8.3, 0.5, 3),
            Spot("Route Victoire", "Route Victoire", 1.35, 4.3, 1.35, 4.95),
            Town(Indigo, 0, 2, 0.05, 1.75, "start"),
            Spot("Caverne Azurée", "Caverne Azurée", 9.45, 1.4, 9.0, 1.5, "end"),
        ]);

    /// <summary>Carte du jeu, s'il en a une (Rouge, Bleu et Jaune : Kanto) ; null sinon.</summary>
    public static CompletionMap? For(LivingDexGame game) =>
        game is LivingDexGame.Red or LivingDexGame.Blue or LivingDexGame.Yellow ? Kanto : null;

    /// <summary>Avancement de chaque lieu de la carte : ses étapes, toutes sections confondues sauf le Pokédex.</summary>
    public static List<CompletionMapArea> Areas(CompletionMap map, IEnumerable<CompletionStep> steps)
    {
        var byZone = steps.Where(s => s.Section != CompletionSection.Pokedex).ToLookup(s => s.Zone);
        return [.. map.Zones.Select(z => new CompletionMapArea(z, byZone[z.Zone].Count(s => s.Done), byZone[z.Zone].Count()))];
    }

    /// <summary>
    /// Étapes d'un lieu, sans le Pokédex, rangées par sous-lieu (« Arène », « 2e étage ») : le sous-lieu de la précision
    /// devient le lieu de l'étape (avec une majuscule), le nom du lieu pour les étapes qui n'en ont pas ; la nature de
    /// l'étape (« caché », « cadeau »...) reste sa précision. Sous-lieux dans l'ordre de la visite : le lieu lui-même, les
    /// autres dans l'ordre des étapes, puis les étages en montant et les sous-sols en descendant (le rival du 6e étage de
    /// la Sylphe SARL, premier de ses dresseurs, ne passe pas devant le 1er étage).
    /// </summary>
    public static List<CompletionStep> ZoneSteps(IEnumerable<CompletionStep> steps, string zone) =>
        [.. steps.Where(s => s.Section != CompletionSection.Pokedex && s.Zone == zone)
            .Select(s => (Step: s, Split: SplitDetail(s.Detail)))
            .OrderBy(s => VisitRank(s.Split.Place)) // tri stable : à rang égal, l'ordre des tables
            .Select(s => s.Step with { Zone = s.Split.Place is null ? zone : Capitalize(s.Split.Place), Detail = s.Split.Kind })];

    /// <summary>Natures d'une étape écrites dans sa précision (1re génération), qui ne sont pas des sous-lieux.</summary>
    private static readonly HashSet<string> Kinds = ["caché", "cachés", "cadeau", "échange", "au choix", "premier combat", "second combat"];

    /// <summary>
    /// Sous-lieu et nature d'une précision : « sous-sol 2, caché » → (sous-sol 2, caché) ; « cadeau » → (rien, cadeau) ;
    /// « Arène » → (Arène, rien).
    /// </summary>
    internal static (string? Place, string? Kind) SplitDetail(string? detail)
    {
        if (detail is null || Kinds.Contains(detail))
            return (null, detail);
        var comma = detail.LastIndexOf(", ", StringComparison.Ordinal);
        return comma >= 0 && Kinds.Contains(detail[(comma + 2)..]) ? (detail[..comma], detail[(comma + 2)..]) : (detail, null);
    }

    /// <summary>
    /// Rang d'un sous-lieu dans la visite : 0 le lieu lui-même, 1 un sous-lieu qui n'est pas un niveau, puis le
    /// rez-de-chaussée, les étages (« 2e étage ») et les sous-sols (« sous-sol 2 », « sous-sol » seul : le premier).
    /// </summary>
    internal static int VisitRank(string? detail)
    {
        if (detail is null)
            return 0;
        if (detail == "rez-de-chaussée")
            return 2;
        var floor = Floor().Match(detail);
        if (floor.Success)
            return 2 + int.Parse(floor.Groups[1].Value, CultureInfo.InvariantCulture);
        var basement = Basement().Match(detail);
        if (basement.Success)
            return 200 + (basement.Groups[1].Success ? int.Parse(basement.Groups[1].Value, CultureInfo.InvariantCulture) : 1);
        return 1;
    }

    /// <summary>« 1er étage », « 10e étage ».</summary>
    [GeneratedRegex(@"^(\d+)(?:er|e) étage$")]
    private static partial Regex Floor();

    /// <summary>« sous-sol », « sous-sol 2 ».</summary>
    [GeneratedRegex(@"^sous-sol(?: (\d+))?$")]
    private static partial Regex Basement();

    private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>Lieu de l'adresse (« ?lieu=cramois-ile ») ; null s'il n'est pas sur la carte.</summary>
    public static CompletionMapZone? FromSlug(CompletionMap map, string? slug) =>
        slug is null ? null : map.Zones.FirstOrDefault(z => Slug(z.Zone) == slug.ToLowerInvariant());

    /// <summary>Nom d'un lieu dans l'adresse : minuscules sans accents, mots séparés par des tirets (« S.S. Anne » → « s-s-anne »).</summary>
    public static string Slug(string zone)
    {
        var slug = new StringBuilder();
        foreach (var c in zone.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
                slug.Append(char.ToLowerInvariant(c));
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && slug.Length > 0 && slug[^1] != '-')
                slug.Append('-');
        }
        return slug.ToString().TrimEnd('-');
    }
}
