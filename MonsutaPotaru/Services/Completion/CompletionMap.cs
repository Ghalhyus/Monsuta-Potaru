using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Forme d'un lieu sur la carte : une ville (carré), une route (bandes droites), un donjon, un bâtiment d'une route
/// (pastille ronde, au milieu de sa route), une route en courbe (cartes d'Alola : elle suit le chemin du jeu), une zone
/// ouverte (surface : les Terres Sauvages, l'Isolarmure, Couronneige ; coupée à la côte) ou une zone de mer (surface
/// dessinée sous la terre : les mers de l'Isolarmure).
/// </summary>
public enum CompletionMapShape { Town, Route, Spot, Road, Area, Water }

/// <summary>
/// Un lieu de la carte, en cases : une ville par sa case (coin haut gauche) et la taille de son carré, une route par ses
/// bandes (x, y, largeur, hauteur : une route n'empiète jamais sur une autre), une pastille par son centre ; son nom court
/// et où l'écrire (le nom d'une ville est collé à son carré, celui d'une pastille au-dessus d'elle).
/// </summary>
/// <param name="Zone">Nom du lieu dans les tables (<see cref="CompletionStep.Zone"/>).</param>
/// <param name="Anchor">Alignement du nom (<c>start</c>, <c>middle</c>, <c>end</c> : <c>text-anchor</c> du SVG).</param>
public sealed record CompletionMapZone(string Zone, CompletionMapShape Shape, double[] Points, string Label, double LabelX,
    double LabelY, string Anchor = "middle")
{
    /// <summary>
    /// Tracé SVG d'une route : ses bandes (un rectangle chacune : « M 4.19 9 h 0.62 v 2 h -0.62 Z »), la courbe lisse
    /// qui passe par chacun de ses points (une route en courbe), ou le contour d'une surface (« M 1 2 L 3 2 L 3 4 Z »).
    /// </summary>
    public string Path => Shape switch
    {
        CompletionMapShape.Road => Curve(Points),
        CompletionMapShape.Area or CompletionMapShape.Water => Polygon(Points),
        _ => string.Join(" ", Points.Chunk(4).Select(r =>
            $"M {Number(r[0])} {Number(r[1])} h {Number(r[2])} v {Number(r[3])} h {Number(-r[2])} Z")),
    };

    /// <summary>Une surface : est-elle une zone ouverte ou une zone de mer (un contour, pas une forme dessinée à part) ?</summary>
    public bool IsSurface => Shape is CompletionMapShape.Area or CompletionMapShape.Water;

    /// <summary>Contour fermé passant par les points (x, y à la suite) : « M 1 2 L 3 2 L 3 4 Z ».</summary>
    internal static string Polygon(double[] points) =>
        "M " + string.Join(" L ", points.Chunk(2).Select(p => $"{Number(p[0])} {Number(p[1])}")) + " Z";

    /// <summary>Largeur d'une route en courbe, en cases (celle des bandes droites) ; son bord sombre en plus.</summary>
    public const double RoadWidth = 0.62;

    /// <summary>
    /// Courbe de Catmull-Rom (uniforme) passant par les points (x, y à la suite), en courbes de Bézier cubiques :
    /// « M 7.5 12.5 C 7.183 12.283 … ». Chaque morceau va d'un point au suivant, tangent à la droite qui joint ses voisins.
    /// </summary>
    internal static string Curve(double[] points)
    {
        var p = points.Chunk(2).Select(c => (X: c[0], Y: c[1])).ToArray();
        var path = new StringBuilder($"M {Number(p[0].X)} {Number(p[0].Y)}");
        for (var i = 0; i < p.Length - 1; i++)
        {
            var (before, from, to, after) = (p[Math.Max(i - 1, 0)], p[i], p[i + 1], p[Math.Min(i + 2, p.Length - 1)]);
            path.Append(CultureInfo.InvariantCulture, $" C {Number(from.X + (to.X - before.X) / 6)} {Number(from.Y + (to.Y - before.Y) / 6)}")
                .Append(CultureInfo.InvariantCulture, $" {Number(to.X - (after.X - from.X) / 6)} {Number(to.Y - (after.Y - from.Y) / 6)}")
                .Append(CultureInfo.InvariantCulture, $" {Number(to.X)} {Number(to.Y)}");
        }
        return path.ToString();
    }

    /// <summary>Rayon d'une pastille, en cases (son bord sombre en plus).</summary>
    public const double SpotRadius = 0.28;

    /// <summary>Nombre écrit pour le SVG (point décimal, quelle que soit la culture, sans les queues de l'arrondi binaire).</summary>
    public static string Number(double value) => Math.Round(value, 3).ToString(CultureInfo.InvariantCulture);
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

/// <summary>
/// Carte d'une région : la partie montrée (case du coin haut gauche, largeur et hauteur en cases : le contour peut déborder),
/// son contour (terre et îles), ses lieux, et les lieux des tables qui sont dans une ville (donjons, bâtiments : pas sur la
/// carte, une catégorie dans la page de leur ville), dans l'ordre de leurs catégories.
/// </summary>
public sealed record CompletionMap(string Name, int Left, int Top, int Width, int Height, IReadOnlyList<string> Land,
    IReadOnlyList<CompletionMapZone> Zones, IReadOnlyList<(string Zone, string Parent)> Inside)
{
    /// <summary>Lieu de la carte d'un lieu des tables : le sien, ou celui qui le contient (Sylphe SARL → Safrania).</summary>
    public string Parent(string zone) => Inside.FirstOrDefault(i => i.Zone == zone).Parent ?? zone;

    /// <summary>
    /// Lieux des tables qui sont des activités, pas des endroits (« Zygarde », « Scanner des Îles » en 7e génération) : leur
    /// vrai lieu est au début de la précision (« Route 1, jour »). Sur la carte, l'étape va à ce lieu (choix de l'utilisateur).
    /// </summary>
    public IReadOnlyList<string> Activities { get; init; } = [];

    /// <summary>
    /// Une carte sans géographie (l'Ultra-Dimension d'Ultra-Soleil / Ultra-Lune) : fond violet nuit au lieu de la mer, et
    /// le nom de chaque pastille toujours écrit (ailleurs, au survol seulement).
    /// </summary>
    public bool Space { get; init; }

    /// <summary>
    /// Une carte plus haute que l'écran (Galar, 2,5 fois plus haute que large ; choix de l'utilisateur) : large de toute sa
    /// colonne, on la fait défiler (ailleurs, la carte tient entière dans la hauteur de la fenêtre) ; c'est alors le détail
    /// du lieu, à sa droite, qui reste en vue.
    /// </summary>
    public bool Scroll { get; init; }

    /// <summary>
    /// Une carte de grandes régions (Hisui : cinq surfaces de plusieurs cases chacune) : le nom de chaque surface écrit en
    /// grand (app.css, <c>svg.regions</c> ; demande de l'utilisateur : « trop petit » à la taille des zones de Galar).
    /// </summary>
    public bool Regions { get; init; }

    /// <summary>
    /// Des noms plus grands, de <see cref="LargerScale"/> fois (Écarlate / Violet : villes, zones, mers et pastilles ;
    /// demande de l'utilisateur : « trop petits », puis « encore un peu » après 1,3) : app.css, <c>svg.larger</c> ;
    /// les noms des villes et des pastilles se placent d'après cette taille (<c>scale</c> de Town et Spot).
    /// </summary>
    public bool LargerNames { get; init; }

    /// <summary>Taille des noms d'une carte <see cref="LargerNames"/>, par rapport aux autres.</summary>
    public const double LargerScale = 1.5;

    /// <summary>
    /// L'étape à son lieu de la carte : une étape d'une activité dont la précision commence par un lieu de la carte, ou un
    /// lieu qu'il contient, passe à ce lieu, la suite de la précision restant sa précision (« Zygarde », « Route 1, jour » →
    /// « Route 1 », « jour ») ; les autres restent telles quelles.
    /// </summary>
    public CompletionStep Located(CompletionStep step)
    {
        if (!Activities.Contains(step.Zone) || step.Detail is null)
            return step;
        var comma = step.Detail.IndexOf(", ", StringComparison.Ordinal);
        var place = comma < 0 ? step.Detail : step.Detail[..comma];
        if (!Zones.Any(z => z.Zone == place) && !Inside.Any(i => i.Zone == place))
            return step;
        return step with { Zone = place, Detail = comma < 0 ? null : step.Detail[(comma + 2)..] };
    }

    /// <summary>
    /// Titre du bouton et de la carte : « Carte de Kanto », « Carte des Îles Sevii », « Carte d'Unys », « Carte de
    /// l'Ultra-Dimension », « Carte de l'Isolarmure », « Carte du Terra-Dôme ».
    /// </summary>
    public string Title => Name switch
    {
        "Terra-Dôme" => $"Carte du {Name}",
        _ when Name.StartsWith("Îles ", StringComparison.Ordinal) => $"Carte des {Name}",
        _ when Name.StartsWith("Ultra-", StringComparison.Ordinal) || Name == "Isolarmure" => $"Carte de l'{Name}",
        _ when "AEIOUYÉÎ".Contains(Name[0], StringComparison.Ordinal) => $"Carte d'{Name}",
        _ => $"Carte de {Name}",
    };
}

/// <summary>
/// Cartes des complétions (Kanto de Rouge, Bleu et Jaune ; Johto et Kanto d'Or, Argent et Cristal ; Hoenn de Rubis,
/// Saphir et Émeraude ; Kanto et les Îles Sevii de Rouge Feu et Vert Feuille ; Sinnoh de Diamant, Perle et Platine ;
/// Johto et Kanto de HeartGold et SoulSilver ; Unys de Noire et Blanche, de Noire 2 et Blanche 2 ; Kalos de X et Y ; Hoenn de
/// Rubis Oméga et Saphir Alpha ; Mele-Mele, Akala, Ula-Ula et Poni de Soleil et Lune ; Kanto de Let's Go Pikachu / Évoli ;
/// Sinnoh de Diamant Étincelant et Perle Scintillante ; Hisui de Légendes Arceus ; Paldea, Septentria et le Terra-Dôme
/// d'Écarlate et Violet) : chaque lieu des tables colorié selon
/// son avancement ; un clic montre la page de la complétion réduite à ce lieu (sans le Pokédex, qui n'a pas de lieu).
/// </summary>
public static partial class CompletionMaps
{
    private const string BourgPalette = "Bourg Palette", Jadielle = "Jadielle", Argenta = "Argenta", Azuria = "Azuria";
    private const string Lavanville = "Lavanville", Carmin = "Carmin sur Mer", Celadopole = "Céladopole", Parmanie = "Parmanie";
    private const string CramoisIle = "Cramois'Île", Safrania = "Safrania", Indigo = "Plateau Indigo";
    private const string RouteVictoire = "Route Victoire";
    // Lieux de Kanto repris par plusieurs cartes (Rouge, Bleu et Jaune, Let's Go, Or, Argent et Cristal).
    private const string KantoName = "Kanto", MontSelenite = "Mont Sélénite", Grotte = "Grotte", Centrale = "Centrale";
    private const string IlesEcume = "Îles Écume", RepaireRocket = "Repaire Rocket", ParcSafari = "Parc Safari";

    /// <summary>Bords d'une bande de route dans sa case : la bande fait 0,62 case de large, au milieu.</summary>
    private const double Band = 0.19, E = 1 - Band;

    /// <summary>
    /// Écart entre une route et la bande de sa voisine, là où elle s'arrête : la largeur du bord sombre de deux routes
    /// (<c>stroke-width</c> 0,16 de <c>.completion-map-edge</c>, moitié dehors chacune) ; les bords se touchent sans se couvrir.
    /// </summary>
    private const double Gap = 0.16;

    /// <summary>Alignements d'un nom (<c>text-anchor</c> du SVG) : sur le bord gauche ou sur le bord droit.</summary>
    private const string Start = "start", End = "end";

    /// <summary>Écart entre le carré d'une ville et son nom.</summary>
    private const double LabelGap = 0.12;

    /// <summary>Demi-hauteur du nom d'une ville (police de 0,4 case : <c>.completion-map-label.town</c>).</summary>
    private const double LabelHalf = 0.2;

    /// <summary>Côté du carré d'une ville où écrire son nom (<c>AboveRight</c> : au-dessus, à partir du coin haut droit).</summary>
    private enum Side { Above, Below, Left, Right, AboveRight, BelowLeft }

    /// <summary>
    /// Une ville : sa case (une demi-case pour coller au modèle), la taille de son carré (les grandes villes débordent un peu
    /// de leur case), le côté de son nom,
    /// collé au carré (au milieu du côté ; au-dessus ou en dessous, <paramref name="anchor"/> <c>start</c> l'aligne sur le
    /// bord gauche du carré, <c>end</c> sur le bord droit).
    /// </summary>
    private static CompletionMapZone Town(string zone, double x, double y, double size, Side side, string anchor = "middle",
        double scale = 1)
    {
        var (left, top) = (x + (1 - size) / 2, y + (1 - size) / 2);
        var horizontal = anchor switch { Start => left, End => left + size, _ => x + 0.5 };
        var half = LabelHalf * scale; // un nom plus grand (CompletionMap.LargerNames) : plus loin du carré
        var (labelX, labelY, labelAnchor) = side switch
        {
            Side.Above => (horizontal, top - LabelGap - half, anchor),
            Side.Below => (horizontal, top + size + LabelGap + half, anchor),
            Side.Left => (left - LabelGap, y + 0.5, End),
            Side.AboveRight => (left + size, top - LabelGap - half, Start),
            Side.BelowLeft => (left, top + size + LabelGap + half, End),
            _ => (left + size + LabelGap, y + 0.5, Start),
        };
        return new(zone, CompletionMapShape.Town, [x, y, size], zone, labelX, labelY, labelAnchor);
    }

    /// <summary>
    /// Un donjon ou un bâtiment d'une route : le centre de sa pastille, au milieu de sa route ; le côté de son nom (montré
    /// au survol), là où il ne couvre ni une ville ni le numéro de la route (au-dessus ou en dessous, <paramref name="anchor"/>
    /// <c>start</c> l'aligne sur le bord gauche de la pastille).
    /// </summary>
    private static CompletionMapZone Spot(string zone, double x, double y, Side side, string anchor = "middle", double scale = 1)
    {
        const double R = CompletionMapZone.SpotRadius, SpotGap = 0.1;
        var half = 0.16 * scale; // police de 0,32 case, ou plus grande (CompletionMap.LargerNames)
        var horizontal = anchor == Start ? x - R : x;
        var (labelX, labelY, labelAnchor) = side switch
        {
            Side.Above => (horizontal, y - R - SpotGap - half, anchor),
            Side.Below => (horizontal, y + R + SpotGap + half, anchor),
            Side.Left => (x - R - SpotGap, y, End),
            _ => (x + R + SpotGap, y, Start),
        };
        return new(zone, CompletionMapShape.Spot, [x, y], zone, labelX, labelY, labelAnchor);
    }

    /// <summary>
    /// Une route : son numéro, écrit au centre de sa plus longue bande, puis ses bandes (<see cref="H"/>, <see cref="V"/>),
    /// chacune dans les cases de la route, jusqu'au bord de la bande de la route voisine.
    /// </summary>
    private static CompletionMapZone Route(int number, params double[][] bands)
    {
        var longest = bands.MaxBy(b => Math.Max(b[2], b[3]))!;
        return new($"Route {number}", CompletionMapShape.Route, [.. bands.SelectMany(b => b)],
            number.ToString(CultureInfo.InvariantCulture), longest[0] + longest[2] / 2, longest[1] + longest[3] / 2);
    }

    /// <summary>
    /// Bande horizontale de la ligne <paramref name="row"/> (une demi-ligne pour coller au modèle), de <paramref name="x1"/> à
    /// <paramref name="x2"/>.
    /// </summary>
    private static double[] H(double x1, double x2, double row) => [x1, row + Band, x2 - x1, 1 - 2 * Band];

    /// <summary>Bande verticale de la colonne <paramref name="column"/>, de <paramref name="y1"/> à <paramref name="y2"/>.</summary>
    private static double[] V(double column, double y1, double y2) => [column + Band, y1, 1 - 2 * Band, y2 - y1];

    /// <summary>
    /// Kanto : la forme de la carte de Kanto de HeartGold / SoulSilver (modèle de l'utilisateur, 24 × 18 cases de 8 pixels ;
    /// côte retracée par <c>outils/completion_gen1_carte.py</c> ; montrée sans deux cases à gauche, en haut et à droite, où
    /// il n'y a aucun lieu : 20 × 16), lieux placés comme sur ce modèle : villes et routes en bandes qui n'empiètent jamais
    /// les unes sur les autres. Les donjons et bâtiments d'une route sont des pastilles posées sur elle ; ceux d'une ville ne
    /// sont pas sur la carte (choix de l'utilisateur) : chacun est une catégorie de la page de sa ville. La Route 7 n'a
    /// aucun objectif.
    /// </summary>
    public static readonly CompletionMap Kanto = new(KantoName, 2, 2, 20, 16,
        [
            // Généré par outils/completion_gen1_carte.py : le continent, Cramois'Île et les Îles Écume.
            "M 0.125 0 L 0 0 L 0 12.625 L 0.375 12.125 L 1.375 12 L 1.875 11.625 L 2.5 11.625 L 2.875 11.375 L 4.375 " +
            "11.5 L 4.75 11.75 L 4.75 12 L 4.125 12.125 L 4 12.375 L 4 12.875 L 4.25 13 L 4.125 14 L 4.375 14.5 L " +
            "5.125 14.625 L 5.75 14.25 L 6.125 14.25 L 6.625 13.75 L 6.625 13.375 L 7 13 L 7 12.5 L 6.625 12.375 L " +
            "6.75 11.875 L 6.5 11.75 L 6.5 11.125 L 7.375 9.875 L 8.375 9.375 L 10 9.375 L 10.125 9.625 L 11.25 10 L " +
            "11.5 10.25 L 11.375 10.5 L 11.5 10.875 L 12.25 11 L 12.125 10.625 L 13 10.375 L 13 10 L 12.75 10 L " +
            "12.375 9.375 L 13 9.25 L 13 9.375 L 14 9.375 L 14.125 9.625 L 15 9.875 L 15.25 10.25 L 15.25 10.75 L 15 " +
            "10.875 L 14.625 11.625 L 14.75 12.5 L 14 13 L 13.375 13.125 L 13 13.75 L 12.625 14.75 L 12.25 15 L 12.25 " +
            "15.375 L 12.625 15.625 L 13.75 15.875 L 13.75 16 L 14.125 16 L 14.25 15.75 L 14.875 15.625 L 14.875 15.5 " +
            "L 15.5 15.5 L 16 15.125 L 17.875 15.25 L 18 15 L 19.125 14.75 L 19.375 14.375 L 19.375 13.5 L 19.25 13.5 " +
            "L 19.25 12.875 L 19.125 12.875 L 19.375 11.375 L 19.75 11.125 L 19.75 10.875 L 20.125 10.625 L 20.375 " +
            "10.125 L 21 10 L 21 9.5 L 20.5 9.25 L 20.5 8.875 L 20.25 8.625 L 20.25 7.625 L 20.375 7.625 L 20.375 " +
            "7.25 L 20.625 7.125 L 20.5 5.875 L 20.875 5.5 L 21 4.875 L 20.25 4.125 L 18.125 3.75 L 18.25 3.125 L " +
            "17.875 2.75 L 16.5 2.5 L 16.125 2.25 L 16.375 1.25 L 16.75 0.875 L 16.875 0 Z M 5 15.75 L 4.75 15.875 L " +
            "4.875 17 L 5.625 17.375 L 6 17.375 L 6.25 17.125 L 6.125 16.125 L 5.625 15.75 Z M 8.625 16.125 L 8.375 " +
            "16.25 L 8.5 16.75 L 9.125 16.625 L 9.125 16.875 L 9.75 16.875 L 10 16.75 L 9.875 16.125 L 9.125 16.125 L " +
            "9.125 16.25 Z",
        ],
        [
            // Les routes d'abord (dessinées sous les villes et les pastilles), dans l'ordre de leur numéro. Une case de
            // croisement est à une seule route ; l'autre s'arrête au bord de sa bande, moins l'écart des bords (Gap).
            Route(1, V(5, 11, 13)),
            Route(2, V(5, 7, 10)),
            Route(3, H(6, 9 + E, 6), V(9, 5 + Band, 6 + E), H(9 + Band, 10 + E, 5)),
            Route(4, H(10 + E + Gap, 15, 5)),
            Route(5, V(15, 6, 8)) with { LabelY = 7.45 }, // le Souterrain au-dessus
            Route(6, V(15, 9, 11)),
            Route(7, H(13, 15, 8)),
            Route(8, H(16, 19, 8)),
            Route(9, H(16, 19 + E, 5)),
            Route(10, V(19, 5 + E + Gap, 8)) with { LabelY = 6.45 }, // la Grotte en dessous
            Route(11, H(16, 19 + Band - Gap, 11)),
            Route(12, V(19, 9, 13 + E)),
            Route(13, H(16 + Band, 19 + Band - Gap, 13)),
            Route(14, V(16, 13 + E + Gap, 14 + E)),
            Route(15, H(14, 16 + Band - Gap, 14)),
            Route(16, H(8 + Band, 12, 8)),
            Route(17, V(8, 8 + E + Gap, 14 + E)),
            Route(18, H(8 + E + Gap, 13, 14)),
            Route(19, V(13, 15, 16 + E), H(9 + E + Gap, 13 + Band, 16)),
            Route(20, H(6, 9 + E, 16)),
            Route(21, V(5, 14, 16)),
            Route(22, H(3 + Band, 5, 10)),
            Route(23, V(3, 6, 10 + Band - Gap)),
            Route(24, V(15, 3 + Band, 5)),
            Route(25, H(15 + E + Gap, 18, 3)),
            // Les villes : leur case, la taille de leur carré (les grandes villes un peu plus grandes), le côté de leur nom.
            // Le nom à côté du carré, sans toucher une route, une pastille ni le nom d'une autre ville ; en coin quand les
            // routes prennent les quatre côtés.
            Town(Indigo, 3, 5, 1, Side.Above, Start),
            Town(Argenta, 5, 6, 1, Side.Above),
            Town(Azuria, 15, 5, 1.3, Side.AboveRight), // la Route 24 au-dessus
            Town(Celadopole, 12, 8, 1.3, Side.Below),
            Town(Safrania, 15, 8, 1.3, Side.AboveRight),
            Town(Lavanville, 19, 8, 1, Side.BelowLeft),
            Town(Jadielle, 5, 10, 1, Side.Right),
            Town(Carmin, 15, 11, 1.3, Side.Left),
            Town(BourgPalette, 5, 13, 1, Side.Left),
            Town(Parmanie, 13, 14, 1.3, Side.Above),
            Town(CramoisIle, 5, 16, 1, Side.Left),
            // Les donjons et bâtiments des routes, dessinés en dernier (leur nom, au survol, passe sur le reste) : une
            // pastille au milieu de leur route, là où ils sont dans le jeu, sans couvrir son numéro ni toucher une autre
            // route ou une ville ; la Centrale à côté de la Route 10 (choix de l'utilisateur), la Grotte étant déjà dessus.
            Spot(RouteVictoire, 3.5, 6.6, Side.Below),
            Spot("Forêt de Jade", 5.5, 7.7, Side.Right),
            Spot(MontSelenite, 10.4, 5.5, Side.Above),
            Spot("Souterrain", 15.5, 6.6, Side.Left),
            Spot(Grotte, 19.5, 7.35, Side.Left),
            Spot(Centrale, 20.3, 7, Side.Above, Start),
            Spot(IlesEcume, 9.3, 16.5, Side.Above),
        ],
        [
            // Les donjons et bâtiments des villes : leurs catégories, dans cet ordre, après celles de la ville.
            ("Caverne Azurée", Azuria),
            ("S.S. Anne", Carmin),
            ("Tour Pokémon", Lavanville),
            (RepaireRocket, Celadopole),
            (ParcSafari, Parmanie),
            ("Sylphe SARL", Safrania),
            ("Manoir Pokémon", CramoisIle),
        ]);

    /// <summary>
    /// Lieux de Kanto nommés autrement dans les tables de Let's Go Pikachu / Évoli (sans les pastilles, refaites pour la
    /// longueur de leur nom) : un chenal garde son numéro sur la carte.
    /// </summary>
    private static readonly Dictionary<string, string> LetsGoNames = new()
    {
        ["S.S. Anne"] = "L'Océane", ["Route 19"] = "Chenal 19", ["Route 20"] = "Chenal 20", ["Route 21"] = "Chenal 21",
    };

    /// <summary>
    /// Kanto de Let's Go Pikachu / Évoli (remake de la 1re génération) : la carte de Rouge, Bleu et Jaune (<see cref="Kanto"/>,
    /// choix de l'utilisateur), ses lieux sous leur nom de Let's Go (Grotte Sombre, un peu plus haut sur la Route 10 pour que
    /// son nom ne couvre pas celui de Safrania ; Centrale abandonnée, son nom écrit vers la gauche ; L'Océane, Chenal 19 à 21). La Grotte Taupiqueur en plus (demande de l'utilisateur : deux Experts y sont), une pastille sur la Route 11 à
    /// l'est de Carmin sur Mer, où est son entrée ; sans le Souterrain (aucun lieu des tables : ses Experts, « Route 5,
    /// Souterrain », vont sur la Route 5) ni le Parc Safari (le Parc GO l'a remplacé). La Route 1 n'a aucun objectif (grise).
    /// Les titres d'Expert et les étapes d'après la Ligue au lieu de leur précision (choix de l'utilisateur) ; les deux
    /// Pokémon de Pokémon GO (« Kanto ») à Parmanie, où est le Parc GO.
    /// </summary>
    public static readonly CompletionMap LetsGoKanto = Kanto with
    {
        Zones =
        [
            .. Kanto.Zones.Where(z => z.Zone != "Souterrain").Select(z => z.Zone switch
            {
                "Route 5" => z with { LabelY = 7 }, // plus de Souterrain au-dessus de son numéro
                // Son nom, plus long, couvrait celui de Safrania : la grotte plus haut sur la Route 10, le numéro en dessous
                Grotte => Spot("Grotte Sombre", 19.5, 6.6, Side.Left),
                "Route 10" => z with { LabelY = 7.45 },
                // Son nom, plus long, sortait de la carte à droite : écrit vers la gauche, au-dessus
                Centrale => Spot("Centrale abandonnée", z.Points[0], z.Points[1], Side.Above, End),
                _ => z with { Zone = LetsGoNames.GetValueOrDefault(z.Zone, z.Zone) },
            }),
            Spot("Grotte Taupiqueur", 16.6, 11.5, Side.Below, Start), // son nom vers la droite, hors de Carmin sur Mer
        ],
        Inside =
        [
            .. Kanto.Inside.Where(i => i.Zone != ParcSafari).Select(i => (LetsGoNames.GetValueOrDefault(i.Zone, i.Zone), i.Parent)),
            (KantoName, Parmanie),
        ],
        Activities = ["Experts Pokémon", "Après la Ligue"],
    };

    private const string BourgGeon = "Bourg Geon", Griotte = "Ville Griotte", Mauville = "Mauville", Ecorcia = "Écorcia";
    private const string Doublonville = "Doublonville", Rosalia = "Rosalia", Oliville = "Oliville", Irisia = "Irisia";
    private const string Acajou = "Acajou", LacColere = "Lac Colère", Ebenelle = "Ébènelle";

    /// <summary>
    /// Terre de Johto d'Or, Argent et Cristal : la forme de la carte de Johto de HeartGold / SoulSilver (modèle de
    /// l'utilisateur, 174 × 141 pixels, cases de 8 pixels), prolongée à droite de Bourg Geon, le long des Routes 27 et 26,
    /// par la première image de Johto et Kanto (le modèle s'arrête là ; Route 27 raccourcie de 3 cases) ; retracée par
    /// <c>outils/completion_gen2_carte.py</c>. Le Lac Colère est celui de la carte du Pokématos de HeartGold / SoulSilver
    /// (<see cref="HgssLand"/>), décalé d'une case à gauche et de 0,9 vers le haut pour venir au bout de la Route 43
    /// (demande de l'utilisateur ; avant, une ellipse lisse).
    /// </summary>
    private static readonly string[] JohtoLand =
        [
            // Généré par outils/completion_gen2_carte.py : le continent, les îles, puis le Lac Colère (celui de HeartGold).
            "M 0.1875 0.3125 L 0.0625 0.3125 L 0.0625 8.1875 L 1.3125 8.0625 L 1.3125 7.9375 L 3.1875 7.9375 L 3.5625 " +
            "8.1875 L 4.0625 8.1875 L 4.0625 8.3125 L 4.9375 8.5625 L 5.9375 9.9375 L 6.1875 9.9375 L 6.1875 9.4375 L " +
            "6.4375 9.1875 L 6.9375 9.1875 L 6.9375 10.4375 L 7.5625 10.5625 L 8.0625 10.9375 L 7.9375 11.0625 L 7.9375 " +
            "13.0625 L 9.0625 13.1875 L 9.1875 13.4375 L 8.9375 14.1875 L 8.5625 14.4375 L 8.5625 14.8125 L 8.6875 " +
            "14.8125 L 8.8125 15.4375 L 9.3125 15.8125 L 9.5625 16.3125 L 10.0625 16.4375 L 10.6875 17.0625 L 11.5625 " +
            "17.3125 L 11.6875 17.5625 L 12.5625 17.4375 L 12.8125 17.0625 L 13.4375 16.9375 L 13.5625 16.6875 L 13.8125 " +
            "16.6875 L 13.9375 16.4375 L 14.4375 16.1875 L 14.5625 15.5625 L 14.9375 15.1875 L 14.8125 14.6875 L 14.4375 " +
            "14.4375 L 14.1875 13.9375 L 14.1875 13.4375 L 14.4375 13.0625 L 14.9375 13.1875 L 15.0625 14.1875 L 17.1875 " +
            "14.1875 L 17.3125 14.3125 L 17.1875 15.0625 L 18.1875 15.4375 L 18.8125 16.0625 L 19.4375 15.9375 L 19.9375 " +
            "15.1875 L 21.1875 14.8125 L 21.6875 14.6875 L 22.0625 13.9375 L 23.4375 13.9375 L 23.5625 14.4375 L 23.9375 " +
            "14.6875 L 24.6875 14.6875 L 24.6875 14.5625 L 25.1875 14.5625 L 25.6875 14.3125 L 25.8125 13.4375 L 25.0625 " +
            "12.6875 L 25.0625 10.6875 L 26.8125 11.1875 L 26.9375 11.8125 L 27.0625 11.8125 L 27.0625 0.3125 Z M 0.1875 " +
            "9.0625 L 0.0625 9.0625 L 0.0625 15.3125 L 0.9375 15.0625 L 0.9375 14.9375 L 1.4375 14.9375 L 2.0625 15.3125 " +
            "L 2.6875 15.3125 L 3.1875 15.0625 L 3.3125 14.6875 L 4.1875 14.0625 L 4.9375 13.9375 L 5.1875 13.5625 L " +
            "5.1875 13.1875 L 5.0625 13.1875 L 5.1875 13.0625 L 5.1875 11.0625 L 5.0625 10.9375 L 3.8125 11.0625 L 3.5625 " +
            "10.8125 L 3.5625 10.5625 L 3.8125 10.4375 L 3.8125 9.8125 L 3.4375 9.3125 Z M 6.5625 12.1875 L 6.1875 " +
            "12.4375 L 6.1875 12.8125 L 6.5625 12.9375 L 6.9375 12.8125 L 6.9375 12.3125 Z M 15.5 1.35 L 16.375 1.35 L 17 " +
            "1.6 L 17.625 2.6 L 17.625 3.225 L 17.125 4.225 L 16.75 4.225 L 16.25 4.725 L 15.875 4.725 L 15.875 4.35 L 15.5 " +
            "4.225 L 15.125 4.35 L 15.125 4.85 L 14.875 4.85 L 13.875 4.475 L 13.5 3.975 L 13.5 3.225 L 13.875 2.725 L " +
            "13.875 1.975 L 14.875 1.975 Z",
        ];

    /// <summary>
    /// Johto (Or, Argent, Cristal) : la carte de Johto de HeartGold / SoulSilver (second modèle de l'utilisateur, le
    /// 2026-12-05 : la partie Johto de la carte de Johto et Kanto, une image compressée, donnait un tracé trop hasardeux),
    /// d'Irisia à Bourg Geon, sans la Zone Safari, les Routes 47 et 48 ni le Parc des Combats, qui n'existent pas en
    /// 2e génération ; les Routes 27 et 26 et les Chutes Tohjo prolongent la carte à droite (choix de l'utilisateur). Routes
    /// sur la grille du modèle ; chaque ville au croisement de l'axe de ses routes (comme en Kanto : les routes arrivent au
    /// milieu de son carré, demande de l'utilisateur), près de la sienne sur le modèle (des blocs de 2 cases). Les donjons
    /// et bâtiments des villes sont dans leur ville (<c>Inside</c>), ceux des routes en pastilles ; le Lac Colère, un lieu
    /// et pas une ville, est une pastille au bout de la Route 43, au milieu du lac (choix de l'utilisateur).
    /// </summary>
    public static readonly CompletionMap Johto = new("Johto", 3, 1, 23, 16, JohtoLand,
        [
            Route(26, V(24, 9.5, 13 + E)),
            Route(27, H(21, 24 + Band - Gap, 13)), // raccourcie : la carte était trop allongée
            Route(29, H(16.5, 20.5, 13)),
            Route(30, V(16, 8 + E + Gap, 13 + Band - Gap)),
            Route(31, H(14, 16 + E, 8)),
            Route(32, V(13, 9, 15 + Band - Gap)), // jusqu'au bord de la Route 33, qui tourne vers Écorcia
            Route(33, H(12.5, 13 + E, 15)),
            Route(34, V(10, 12.5, 15 + E), H(10 + Band, 12, 15)), // jusqu'à Écorcia, par le Bois aux Chênes (comme sur le modèle)
            Route(35, V(10, 8 + E + Gap, 12)),
            Route(36, H(10 + Band, 13.5, 8)),
            Route(37, V(11, 7, 8 + Band - Gap)),
            Route(38, H(7 + Band, 11, 6)),
            Route(39, V(7, 6 + E + Gap, 9.5)),
            Route(40, V(6, 9.5 + Band, 10.5), H(6 + Band, 7, 9.5)),
            Route(41, V(6, 10.5 + Gap, 12 + E), H(4.5, 6 + Band, 11.5)),
            Route(42, H(11.5, 15, 6)) with { LabelX = 14.4 }, // le Mont Creuset au milieu
            Route(43, V(15, 2.7, 6)), // dépasse un peu du Lac Colère (en 3,1), comme la Route 28 du Mont Argenté
            Route(44, H(16, 19.5, 6)),
            Route(45, V(19.5, 6.5, 11 + E), H(18 + Band, 19.5 + E, 11)),
            Route(46, V(18, 11 + E + Gap, 13 + Band - Gap)),
            Town(Rosalia, 11, 6, 1.3, Side.Above),
            Town(Acajou, 15, 6, 1, Side.Below),
            Town(Ebenelle, 19.5, 6, 1.3, Side.Above),
            Town(Oliville, 7, 9.5, 1.3, Side.Right), // au bord de l'eau (demande de l'utilisateur), les Routes 39 et 40 dessus et à gauche
            Town(Mauville, 13, 8, 1.3, Side.Above),
            Town(Doublonville, 10, 11.5, 1.3, Side.Left),
            Town(Irisia, 4, 11.5, 1, Side.Above),
            Town(Griotte, 16, 13, 1, Side.Below),
            Town(BourgGeon, 20, 13, 1, Side.Below),
            Town(Ecorcia, 11.5, 15, 1, Side.Below),
            Spot(LacColere, 15.5, 3.1, Side.Above),
            Spot("Antre Noir", 16.3, 8.5, Side.Below),
            Spot("Ruines d'Alpha", 13.5, 10.9, Side.Right),
            Spot("Caves Jumelles", 13.5, 14.45, Side.Left),
            Spot("Parc Naturel", 10.5, 9.6, Side.Right),
            Spot("Bois aux Chênes", 11, 15.5, Side.Left),
            Spot("Tourb'Îles", 6.5, 12.45, Side.Right),
            Spot("Mont Creuset", 13.5, 6.5, Side.Above),
            Spot("Route de Glace", 18.8, 6.5, Side.Below, End),
            Spot("Chutes Tohjo", 23.4, 13.5, Side.Above),
        ],
        [
            ("Tour Chétiflor", Mauville),
            ("Puits Ramoloss", Ecorcia),
            ("Tour Cendrée", Rosalia),
            ("Tour Ferraille", Rosalia),
            ("Phare d'Oliville", Oliville),
            ("L'Aquaria", Oliville),
            (RepaireRocket, Acajou),
            ("Antre du Dragon", Ebenelle),
        ]);

    /// <summary>
    /// Kanto d'Or, Argent et Cristal : la forme de la carte de Kanto de Rouge Feu / Vert Feuille (second modèle de
    /// l'utilisateur, le 2026-12-05 : la partie Kanto de la carte de Johto et Kanto de HeartGold / SoulSilver, une image
    /// compressée, donnait un tracé trop hasardeux), 24 × 18 cases de 8 pixels comme la carte de Rouge, Bleu et Jaune ;
    /// côte retracée par <c>outils/completion_gen1_carte.py</c>. Mêmes routes et villes que celle-ci (la même grille), avec
    /// la Route 28 et le Mont Argenté à gauche de la Route 22 (la carte montre donc ses deux cases de gauche) ; pastilles
    /// des lieux de la 2e génération : la Cave Taupiqueur à la place de la Forêt de Jade, plus de Caverne Azurée. Aucun
    /// donjon ni bâtiment n'est dans une ville ; Lavanville et les Routes 7, 16, 22, 23 et 24 n'ont aucun objectif.
    /// </summary>
    public static readonly CompletionMap Gen2Kanto = new(KantoName, 0, 2, 22, 16,
        [
            // Généré par outils/completion_gen1_carte.py d'après la carte de Rouge Feu / Vert Feuille : le continent,
            // Cramois'Île et les deux Îles Écume.
            "M 0.125 0 L 0 0 L 0 12.625 L 0.375 12.125 L 1.375 12 L 1.875 11.625 L 2.5 11.625 L 2.875 11.375 L 4.375 11.5 " +
            "L 4.75 11.75 L 4.75 12 L 4.125 12.125 L 4 12.375 L 4 12.875 L 4.25 13 L 4.125 14 L 4.375 14.5 L 5.125 14.625 " +
            "L 5.75 14.25 L 6.125 14.25 L 6.625 13.75 L 6.625 13.375 L 7 13 L 7 12.5 L 6.625 12.375 L 6.75 11.875 L 6.5 " +
            "11.75 L 6.5 11.125 L 7.375 9.875 L 8.375 9.375 L 10 9.375 L 10.125 9.625 L 11.25 10 L 11.5 10.25 L 11.375 " +
            "10.5 L 11.5 10.875 L 12.25 11 L 12.125 10.625 L 13 10.375 L 13 10 L 12.75 10 L 12.375 9.375 L 13 9.25 L 13 " +
            "9.375 L 14 9.375 L 14.125 9.625 L 15 9.875 L 15.25 10.25 L 15.25 10.75 L 15 10.875 L 14.625 11.625 L 14.75 " +
            "12.5 L 14 13 L 13.375 13.125 L 13 13.75 L 12.625 14.75 L 12.25 15 L 12.25 15.375 L 12.625 15.625 L 13.75 " +
            "15.875 L 13.75 16 L 14.125 16 L 14.25 15.75 L 14.875 15.625 L 14.875 15.5 L 15.5 15.5 L 16 15.125 L 17.875 " +
            "15.25 L 18 15 L 19.125 14.75 L 19.375 14.375 L 19.375 13.5 L 19.25 13.5 L 19.25 12.875 L 19.125 12.875 L " +
            "19.375 11.375 L 19.75 11.125 L 19.75 10.875 L 20.125 10.625 L 20.375 10.125 L 21 10 L 21 9.5 L 20.5 9.25 L " +
            "20.5 8.875 L 20.25 8.625 L 20.25 7.625 L 20.375 7.625 L 20.375 7.25 L 20.625 7.125 L 20.5 5.875 L 20.875 5.5 " +
            "L 21 4.875 L 20.25 4.125 L 18.125 3.75 L 18.25 3.125 L 17.875 2.75 L 16.5 2.5 L 16.125 2.25 L 16.375 1.25 L " +
            "16.75 0.875 L 16.875 0 Z M 5 15.75 L 4.75 15.875 L 4.875 17 L 5.625 17.375 L 6 17.375 L 6.25 17.125 L 6.125 " +
            "16.125 L 5.625 15.75 Z M 8.625 16.125 L 8.375 16.25 L 8.375 16.625 L 8.875 16.75 L 9.125 16.625 L 9.125 " +
            "16.25 Z M 9.5 16.25 L 9.25 16.375 L 9.25 16.75 L 9.75 16.875 L 10 16.75 L 10 16.375 Z",
        ],
        [
            Route(1, V(5, 11, 13)),
            Route(2, V(5, 7, 10)),
            Route(3, H(6, 9 + E, 6), V(9, 5 + Band, 6 + E), H(9 + Band, 10 + E, 5)),
            Route(4, H(10 + E + Gap, 15, 5)),
            Route(5, V(15, 6, 8)) with { LabelY = 7.45 }, // le Souterrain au-dessus
            Route(6, V(15, 9, 11)),
            Route(7, H(13, 15, 8)),
            Route(8, H(16, 19, 8)),
            Route(9, H(16, 19 + E, 5)),
            Route(10, V(19, 5 + E + Gap, 8)) with { LabelY = 6.45 }, // la Grotte en dessous
            Route(11, H(16, 19 + Band - Gap, 11)),
            Route(12, V(19, 9, 13 + E)),
            Route(13, H(16 + Band, 19 + Band - Gap, 13)),
            Route(14, V(16, 13 + E + Gap, 14 + E)),
            Route(15, H(14, 16 + Band - Gap, 14)),
            Route(16, H(8 + Band, 12, 8)),
            Route(17, V(8, 8 + E + Gap, 14 + E)),
            Route(18, H(8 + E + Gap, 13, 14)),
            Route(19, V(13, 15, 16 + E), H(9 + E + Gap, 13 + Band, 16)),
            Route(20, H(6, 9 + E, 16)),
            Route(21, V(5, 14, 16)),
            Route(22, H(3 + Band, 5, 10)),
            Route(23, V(3, 6, 10 + Band - Gap)),
            Route(24, V(15, 3 + Band, 5)),
            Route(25, H(15 + E + Gap, 18, 3)),
            Route(28, H(0.6, 3 + Band - Gap, 10)),
            Town(Indigo, 3, 5, 1, Side.Above, Start),
            Town(Argenta, 5, 6, 1, Side.Above),
            Town(Azuria, 15, 5, 1.3, Side.AboveRight),
            Town(Celadopole, 12, 8, 1.3, Side.Below),
            Town(Safrania, 15, 8, 1.3, Side.AboveRight),
            Town(Lavanville, 19, 8, 1, Side.BelowLeft),
            Town(Jadielle, 5, 10, 1, Side.Right),
            Town(Carmin, 15, 11, 1.3, Side.Left),
            Town(BourgPalette, 5, 13, 1, Side.Left),
            Town(Parmanie, 13, 14, 1.3, Side.Above),
            Town(CramoisIle, 5, 16, 1, Side.Left),
            Spot("Mont Argenté", 1, 10.5, Side.Above, Start),
            Spot(RouteVictoire, 3.5, 6.6, Side.Below),
            Spot("Cave Taupiqueur", 5.5, 7.7, Side.Right),
            Spot(MontSelenite, 10.4, 5.5, Side.Above),
            Spot("Souterrain", 15.5, 6.6, Side.Left),
            Spot(Grotte, 19.5, 7.35, Side.Left),
            Spot(Centrale, 20.3, 7, Side.Above, Start),
            Spot(IlesEcume, 9.3, 16.5, Side.Above),
        ],
        []);

    private const string BourgEnVol = "Bourg-en-Vol", Rosyeres = "Rosyères", Clementi = "Clémenti-Ville", Merouville = "Mérouville";
    private const string Myokara = "Village Myokara", Poivressel = "Poivressel", Lavandia = "Lavandia", Vergazon = "Vergazon";
    private const string Vermilava = "Vermilava", Autequia = "Autéquia", Cimetronelle = "Cimetronelle", Nenucrique = "Nénucrique";
    private const string Algatia = "Algatia", Atalanopolis = "Atalanopolis", Pacifiville = "Pacifiville", Eternara = "Éternara";
    private const string SentierSinuroc = "Sentier Sinuroc", ZoneDeCombat = "Zone de Combat";

    /// <summary>Un chenal (une route de mer de Hoenn) : une route nommée « Chenal 105 », son numéro écrit dessus.</summary>
    private static CompletionMapZone Sea(int number, params double[][] bands) => Route(number, bands) with { Zone = $"Chenal {number}" };

    /// <summary>
    /// Contour de Hoenn, le même pour Rubis, Saphir, Émeraude, Rubis Oméga et Saphir Alpha : la carte du PokéNav de Rubis
    /// Oméga (380 × 270 pixels, cases de 11 pixels à partir du pixel (1, 5)), lue dans la ROM de l'utilisateur par
    /// <c>outils/completion_xy_carte.py</c>, côte lissée comme celles d'Unys et de Kalos (demande de l'utilisateur, le
    /// 2026-12-08 : « bien mieux » que la carte de Rubis / Saphir, qui servait avant à la 3e génération).
    /// </summary>
    private static readonly string[] HoennLand =
    [
        // Généré par outils/completion_xy_carte.py : Hoenn, puis les îles.
        "M 8.966 2.364 L 8.812 2.386 L 8.665 2.432 L 8.523 2.5 L 8.386 2.591 L 8.222 2.67 L 8.028 2.739 L " +
        "7.807 2.795 L 7.557 2.841 L 7.33 2.915 L 7.125 3.017 L 6.943 3.148 L 6.784 3.307 L 6.597 3.438 L " +
        "6.381 3.54 L 6.136 3.614 L 5.864 3.659 L 5.648 3.71 L 5.489 3.767 L 5.386 3.83 L 5.341 3.898 L 5.284 " +
        "3.955 L 5.216 4 L 5.136 4.034 L 5.045 4.057 L 4.949 4.114 L 4.847 4.205 L 4.739 4.33 L 4.625 4.489 L " +
        "4.494 4.608 L 4.347 4.688 L 4.182 4.727 L 4 4.727 L 3.83 4.75 L 3.67 4.795 L 3.523 4.864 L 3.386 " +
        "4.955 L 3.278 5.102 L 3.199 5.307 L 3.148 5.568 L 3.125 5.886 L 3.142 6.176 L 3.199 6.438 L 3.295 " +
        "6.67 L 3.432 6.875 L 3.534 7.062 L 3.602 7.233 L 3.636 7.386 L 3.636 7.523 L 3.619 7.648 L 3.585 " +
        "7.761 L 3.534 7.864 L 3.466 7.955 L 3.403 8.085 L 3.347 8.256 L 3.295 8.466 L 3.25 8.716 L 3.199 " +
        "8.915 L 3.142 9.062 L 3.08 9.159 L 3.011 9.205 L 2.955 9.261 L 2.909 9.33 L 2.875 9.409 L 2.852 9.5 " +
        "L 2.795 9.591 L 2.705 9.682 L 2.58 9.773 L 2.42 9.864 L 2.29 9.949 L 2.188 10.028 L 2.114 10.102 L " +
        "2.068 10.17 L 2.034 10.239 L 2.011 10.307 L 2 10.375 L 2 10.443 L 2.011 10.506 L 2.034 10.562 L " +
        "2.068 10.614 L 2.114 10.659 L 2.148 10.71 L 2.17 10.767 L 2.182 10.83 L 2.182 10.898 L 2.17 10.96 L " +
        "2.148 11.017 L 2.114 11.068 L 2.068 11.114 L 2.04 11.21 L 2.028 11.358 L 2.034 11.557 L 2.057 11.807 " +
        "L 2.148 12.068 L 2.307 12.341 L 2.534 12.625 L 2.83 12.92 L 3.131 13.165 L 3.438 13.358 L 3.75 13.5 " +
        "L 4.068 13.591 L 4.347 13.705 L 4.585 13.841 L 4.784 14 L 4.943 14.182 L 5.062 14.381 L 5.142 14.597 " +
        "L 5.182 14.83 L 5.182 15.08 L 5.21 15.295 L 5.267 15.477 L 5.352 15.625 L 5.466 15.739 L 5.591 " +
        "15.835 L 5.727 15.915 L 5.875 15.977 L 6.034 16.023 L 6.165 16.085 L 6.267 16.165 L 6.341 16.261 L " +
        "6.386 16.375 L 6.472 16.506 L 6.597 16.653 L 6.761 16.818 L 6.966 17 L 7.165 17.136 L 7.358 17.227 L " +
        "7.545 17.273 L 7.727 17.273 L 7.881 17.261 L 8.006 17.239 L 8.102 17.205 L 8.17 17.159 L 8.244 " +
        "17.125 L 8.324 17.102 L 8.409 17.091 L 8.5 17.091 L 8.597 17.057 L 8.699 16.989 L 8.807 16.886 L " +
        "8.92 16.75 L 9.023 16.597 L 9.114 16.426 L 9.193 16.239 L 9.261 16.034 L 9.324 15.875 L 9.381 15.761 " +
        "L 9.432 15.693 L 9.477 15.67 L 9.54 15.659 L 9.619 15.659 L 9.716 15.67 L 9.83 15.693 L 9.989 15.767 " +
        "L 10.193 15.892 L 10.443 16.068 L 10.739 16.295 L 10.994 16.466 L 11.21 16.58 L 11.386 16.636 L " +
        "11.523 16.636 L 11.642 16.619 L 11.744 16.585 L 11.83 16.534 L 11.898 16.466 L 11.96 16.358 L 12.017 " +
        "16.21 L 12.068 16.023 L 12.114 15.795 L 12.216 15.557 L 12.375 15.307 L 12.591 15.045 L 12.864 " +
        "14.773 L 13.097 14.574 L 13.29 14.449 L 13.443 14.398 L 13.557 14.42 L 13.648 14.466 L 13.716 14.534 " +
        "L 13.761 14.625 L 13.784 14.739 L 13.818 14.841 L 13.864 14.932 L 13.92 15.011 L 13.989 15.08 L " +
        "14.085 15.125 L 14.21 15.148 L 14.364 15.148 L 14.545 15.125 L 14.71 15.08 L 14.858 15.011 L 14.989 " +
        "14.92 L 15.102 14.807 L 15.199 14.722 L 15.278 14.665 L 15.341 14.636 L 15.386 14.636 L 15.466 " +
        "14.619 L 15.58 14.585 L 15.727 14.534 L 15.909 14.466 L 16.057 14.398 L 16.17 14.33 L 16.25 14.261 L " +
        "16.295 14.193 L 16.324 14.119 L 16.335 14.04 L 16.33 13.955 L 16.307 13.864 L 16.25 13.773 L 16.159 " +
        "13.682 L 16.034 13.591 L 15.875 13.5 L 15.756 13.409 L 15.676 13.318 L 15.636 13.227 L 15.636 13.136 " +
        "L 15.648 13.062 L 15.67 13.006 L 15.705 12.966 L 15.75 12.943 L 15.847 12.92 L 15.994 12.898 L " +
        "16.193 12.875 L 16.443 12.852 L 16.659 12.869 L 16.841 12.926 L 16.989 13.023 L 17.102 13.159 L " +
        "17.216 13.267 L 17.33 13.347 L 17.443 13.398 L 17.557 13.42 L 17.693 13.398 L 17.852 13.33 L 18.034 " +
        "13.216 L 18.239 13.057 L 18.438 12.92 L 18.631 12.807 L 18.818 12.716 L 19 12.648 L 19.176 12.551 L " +
        "19.347 12.426 L 19.511 12.273 L 19.67 12.091 L 19.841 12 L 20.023 12 L 20.216 12.091 L 20.42 12.273 " +
        "L 20.602 12.409 L 20.761 12.5 L 20.898 12.545 L 21.011 12.545 L 21.131 12.517 L 21.256 12.46 L " +
        "21.386 12.375 L 21.523 12.261 L 21.659 12.165 L 21.795 12.085 L 21.932 12.023 L 22.068 11.977 L " +
        "22.182 11.909 L 22.273 11.818 L 22.341 11.705 L 22.386 11.568 L 22.438 11.46 L 22.494 11.381 L " +
        "22.557 11.33 L 22.625 11.307 L 22.688 11.273 L 22.744 11.227 L 22.795 11.17 L 22.841 11.102 L 22.864 " +
        "10.977 L 22.864 10.795 L 22.841 10.557 L 22.795 10.261 L 22.744 10.023 L 22.688 9.841 L 22.625 9.716 " +
        "L 22.557 9.648 L 22.5 9.574 L 22.455 9.494 L 22.42 9.409 L 22.398 9.318 L 22.409 9.222 L 22.455 " +
        "9.119 L 22.534 9.011 L 22.648 8.898 L 22.784 8.807 L 22.943 8.739 L 23.125 8.693 L 23.33 8.67 L 23.5 " +
        "8.631 L 23.636 8.574 L 23.739 8.5 L 23.807 8.409 L 23.858 8.301 L 23.892 8.176 L 23.909 8.034 L " +
        "23.909 7.875 L 23.875 7.722 L 23.807 7.574 L 23.705 7.432 L 23.568 7.295 L 23.426 7.182 L 23.278 " +
        "7.091 L 23.125 7.023 L 22.966 6.977 L 22.773 6.869 L 22.545 6.699 L 22.284 6.466 L 21.989 6.17 L " +
        "21.716 5.949 L 21.466 5.801 L 21.239 5.727 L 21.034 5.727 L 20.852 5.682 L 20.693 5.591 L 20.557 " +
        "5.455 L 20.443 5.273 L 20.33 5.136 L 20.216 5.045 L 20.102 5 L 19.989 5 L 19.881 4.983 L 19.778 " +
        "4.949 L 19.682 4.898 L 19.591 4.83 L 19.477 4.778 L 19.341 4.744 L 19.182 4.727 L 19 4.727 L 18.847 " +
        "4.71 L 18.722 4.676 L 18.625 4.625 L 18.557 4.557 L 18.472 4.5 L 18.369 4.455 L 18.25 4.42 L 18.114 " +
        "4.398 L 17.983 4.358 L 17.858 4.301 L 17.739 4.227 L 17.625 4.136 L 17.494 4.068 L 17.347 4.023 L " +
        "17.182 4 L 17 4 L 16.841 3.983 L 16.705 3.949 L 16.591 3.898 L 16.5 3.83 L 16.381 3.778 L 16.233 " +
        "3.744 L 16.057 3.727 L 15.852 3.727 L 15.688 3.716 L 15.562 3.693 L 15.477 3.659 L 15.432 3.614 L " +
        "15.352 3.58 L 15.239 3.557 L 15.091 3.545 L 14.909 3.545 L 14.739 3.585 L 14.58 3.665 L 14.432 3.784 " +
        "L 14.295 3.943 L 14.136 4.062 L 13.955 4.142 L 13.75 4.182 L 13.523 4.182 L 13.312 4.159 L 13.119 " +
        "4.114 L 12.943 4.045 L 12.784 3.955 L 12.591 3.898 L 12.364 3.875 L 12.102 3.886 L 11.807 3.932 L " +
        "11.557 3.943 L 11.352 3.92 L 11.193 3.864 L 11.08 3.773 L 10.989 3.688 L 10.92 3.608 L 10.875 3.534 " +
        "L 10.852 3.466 L 10.801 3.403 L 10.722 3.347 L 10.614 3.295 L 10.477 3.25 L 10.358 3.188 L 10.256 " +
        "3.108 L 10.17 3.011 L 10.102 2.898 L 10.028 2.807 L 9.949 2.739 L 9.864 2.693 L 9.773 2.67 L 9.688 " +
        "2.636 L 9.608 2.591 L 9.534 2.534 L 9.466 2.466 L 9.375 2.415 L 9.261 2.381 L 9.125 2.364 Z",
        "M 28.307 8.364 L 27.977 8.381 L 27.705 8.415 L 27.489 8.466 L 27.33 8.534 L 27.199 8.608 L 27.097 " +
        "8.688 L 27.023 8.773 L 26.977 8.864 L 26.994 8.983 L 27.074 9.131 L 27.216 9.307 L 27.42 9.511 L " +
        "27.648 9.665 L 27.898 9.767 L 28.17 9.818 L 28.466 9.818 L 28.722 9.807 L 28.938 9.784 L 29.114 9.75 " +
        "L 29.25 9.705 L 29.369 9.653 L 29.472 9.597 L 29.557 9.534 L 29.625 9.466 L 29.665 9.364 L 29.676 " +
        "9.227 L 29.659 9.057 L 29.614 8.852 L 29.562 8.688 L 29.506 8.562 L 29.443 8.477 L 29.375 8.432 L " +
        "29.227 8.398 L 29 8.375 L 28.693 8.364 Z",
        "M 18.659 9.114 L 18.835 9.017 L 19.142 8.96 L 19.58 8.943 L 20.148 8.966 L 20.58 9.006 L 20.875 " +
        "9.062 L 21.034 9.136 L 21.057 9.227 L 21.045 9.33 L 21 9.443 L 20.92 9.568 L 20.807 9.705 L 20.693 " +
        "9.824 L 20.58 9.926 L 20.466 10.011 L 20.352 10.08 L 20.216 10.131 L 20.057 10.165 L 19.875 10.182 L " +
        "19.67 10.182 L 19.489 10.17 L 19.33 10.148 L 19.193 10.114 L 19.08 10.068 L 18.972 10 L 18.869 9.909 " +
        "L 18.773 9.795 L 18.682 9.659 L 18.625 9.523 L 18.602 9.386 L 18.614 9.25 Z",
        "M 25.136 10.727 L 24.989 10.795 L 24.784 10.932 L 24.523 11.136 L 24.205 11.409 L 23.96 11.659 L " +
        "23.79 11.886 L 23.693 12.091 L 23.67 12.273 L 23.705 12.46 L 23.795 12.653 L 23.943 12.852 L 24.148 " +
        "13.057 L 24.347 13.216 L 24.54 13.33 L 24.727 13.398 L 24.909 13.42 L 25.085 13.42 L 25.256 13.398 L " +
        "25.42 13.352 L 25.58 13.284 L 25.699 13.222 L 25.778 13.165 L 25.818 13.114 L 25.818 13.068 L 25.858 " +
        "13 L 25.938 12.909 L 26.057 12.795 L 26.216 12.659 L 26.341 12.523 L 26.432 12.386 L 26.489 12.25 L " +
        "26.511 12.114 L 26.455 11.938 L 26.318 11.722 L 26.102 11.466 L 25.807 11.17 L 25.562 10.949 L " +
        "25.369 10.801 L 25.227 10.727 Z",
        "M 30.17 11.636 L 30.062 11.653 L 29.96 11.688 L 29.864 11.739 L 29.773 11.807 L 29.705 11.903 L " +
        "29.659 12.028 L 29.636 12.182 L 29.636 12.364 L 29.659 12.54 L 29.705 12.71 L 29.773 12.875 L 29.864 " +
        "13.034 L 29.92 13.222 L 29.943 13.438 L 29.932 13.682 L 29.886 13.955 L 29.869 14.182 L 29.881 " +
        "14.364 L 29.92 14.5 L 29.989 14.591 L 30.045 14.722 L 30.091 14.892 L 30.125 15.102 L 30.148 15.352 " +
        "L 30.256 15.557 L 30.449 15.716 L 30.727 15.83 L 31.091 15.898 L 31.403 16.006 L 31.665 16.153 L " +
        "31.875 16.341 L 32.034 16.568 L 32.193 16.744 L 32.352 16.869 L 32.511 16.943 L 32.67 16.966 L " +
        "32.807 16.983 L 32.92 16.994 L 33.011 17 L 33.08 17 L 33.148 16.983 L 33.216 16.949 L 33.284 16.898 " +
        "L 33.352 16.83 L 33.403 16.75 L 33.438 16.659 L 33.455 16.557 L 33.455 16.443 L 33.438 16.335 L " +
        "33.403 16.233 L 33.352 16.136 L 33.284 16.045 L 33.227 15.926 L 33.182 15.778 L 33.148 15.602 L " +
        "33.125 15.398 L 33.091 15.233 L 33.045 15.108 L 32.989 15.023 L 32.92 14.977 L 32.847 14.943 L " +
        "32.767 14.92 L 32.682 14.909 L 32.591 14.909 L 32.511 14.898 L 32.443 14.875 L 32.386 14.841 L " +
        "32.341 14.795 L 32.307 14.739 L 32.284 14.67 L 32.273 14.591 L 32.273 14.5 L 32.244 14.398 L 32.188 " +
        "14.284 L 32.102 14.159 L 31.989 14.023 L 31.903 13.869 L 31.847 13.699 L 31.818 13.511 L 31.818 " +
        "13.307 L 31.807 13.136 L 31.784 13 L 31.75 12.898 L 31.705 12.83 L 31.648 12.767 L 31.58 12.71 L " +
        "31.5 12.659 L 31.409 12.614 L 31.335 12.557 L 31.278 12.489 L 31.239 12.409 L 31.216 12.318 L 31.153 " +
        "12.216 L 31.051 12.102 L 30.909 11.977 L 30.727 11.841 L 30.562 11.739 L 30.415 11.67 L 30.284 " +
        "11.636 Z",
        "M 21.034 13.841 L 20.864 13.744 L 20.727 13.688 L 20.625 13.67 L 20.557 13.693 L 20.5 13.75 L 20.455 " +
        "13.841 L 20.42 13.966 L 20.398 14.125 L 20.403 14.267 L 20.438 14.392 L 20.5 14.5 L 20.591 14.591 L " +
        "20.688 14.659 L 20.79 14.705 L 20.898 14.727 L 21.011 14.727 L 21.119 14.71 L 21.222 14.676 L 21.318 " +
        "14.625 L 21.409 14.557 L 21.477 14.489 L 21.523 14.42 L 21.545 14.352 L 21.545 14.284 L 21.494 " +
        "14.199 L 21.392 14.097 L 21.239 13.977 Z",
        "M 24.261 14.068 L 24.142 14.057 L 24.017 14.08 L 23.886 14.136 L 23.75 14.227 L 23.648 14.324 L " +
        "23.58 14.426 L 23.545 14.534 L 23.545 14.648 L 23.58 14.75 L 23.648 14.841 L 23.75 14.92 L 23.886 " +
        "14.989 L 24.006 15.034 L 24.108 15.057 L 24.193 15.057 L 24.261 15.034 L 24.33 14.994 L 24.398 " +
        "14.938 L 24.466 14.864 L 24.534 14.773 L 24.58 14.676 L 24.602 14.574 L 24.602 14.466 L 24.58 14.352 " +
        "L 24.534 14.256 L 24.466 14.176 L 24.375 14.114 Z",
        "M 21.023 15.943 L 20.875 15.955 L 20.716 16 L 20.545 16.08 L 20.364 16.193 L 20.227 16.301 L 20.136 " +
        "16.403 L 20.091 16.5 L 20.091 16.591 L 20.216 16.795 L 20.466 17.114 L 20.841 17.545 L 21.341 18.091 " +
        "L 21.756 18.5 L 22.085 18.773 L 22.33 18.909 L 22.489 18.909 L 22.636 18.881 L 22.773 18.824 L " +
        "22.898 18.739 L 23.011 18.625 L 23.119 18.54 L 23.222 18.483 L 23.318 18.455 L 23.409 18.455 L " +
        "23.483 18.466 L 23.54 18.489 L 23.58 18.523 L 23.602 18.568 L 23.636 18.619 L 23.682 18.676 L 23.739 " +
        "18.739 L 23.807 18.807 L 23.881 18.858 L 23.96 18.892 L 24.045 18.909 L 24.136 18.909 L 24.222 " +
        "18.892 L 24.301 18.858 L 24.375 18.807 L 24.443 18.739 L 24.494 18.67 L 24.528 18.602 L 24.545 " +
        "18.534 L 24.545 18.466 L 24.523 18.392 L 24.477 18.312 L 24.409 18.227 L 24.318 18.136 L 24.205 " +
        "18.062 L 24.068 18.006 L 23.909 17.966 L 23.727 17.943 L 23.557 17.886 L 23.398 17.795 L 23.25 17.67 " +
        "L 23.114 17.511 L 22.989 17.386 L 22.875 17.295 L 22.773 17.239 L 22.682 17.216 L 22.597 17.182 L " +
        "22.517 17.136 L 22.443 17.08 L 22.375 17.011 L 22.29 16.955 L 22.188 16.909 L 22.068 16.875 L 21.932 " +
        "16.852 L 21.824 16.807 L 21.744 16.739 L 21.693 16.648 L 21.67 16.534 L 21.636 16.426 L 21.591 " +
        "16.324 L 21.534 16.227 L 21.466 16.136 L 21.381 16.062 L 21.278 16.006 L 21.159 15.966 Z",
        "M 26.102 16.727 L 26.034 16.733 L 25.966 16.744 L 25.898 16.761 L 25.83 16.784 L 25.75 16.841 L " +
        "25.659 16.932 L 25.557 17.057 L 25.443 17.216 L 25.358 17.369 L 25.301 17.517 L 25.273 17.659 L " +
        "25.273 17.795 L 25.284 17.92 L 25.307 18.034 L 25.341 18.136 L 25.386 18.227 L 25.438 18.307 L " +
        "25.494 18.375 L 25.557 18.432 L 25.625 18.477 L 25.688 18.506 L 25.744 18.517 L 25.795 18.511 L " +
        "25.841 18.489 L 25.886 18.472 L 25.932 18.46 L 25.977 18.455 L 26.023 18.455 L 26.097 18.415 L " +
        "26.199 18.335 L 26.33 18.216 L 26.489 18.057 L 26.597 17.886 L 26.653 17.705 L 26.659 17.511 L " +
        "26.614 17.307 L 26.562 17.136 L 26.506 17 L 26.443 16.898 L 26.375 16.83 L 26.307 16.778 L 26.239 " +
        "16.744 L 26.17 16.727 Z",
        "M 5.045 18.489 L 4.932 18.5 L 4.795 18.545 L 4.636 18.625 L 4.455 18.739 L 4.273 18.83 L 4.091 " +
        "18.898 L 3.909 18.943 L 3.727 18.966 L 3.568 19.017 L 3.432 19.097 L 3.318 19.205 L 3.227 19.341 L " +
        "3.165 19.466 L 3.131 19.58 L 3.125 19.682 L 3.148 19.773 L 3.216 19.869 L 3.33 19.972 L 3.489 20.08 " +
        "L 3.693 20.193 L 3.875 20.278 L 4.034 20.335 L 4.17 20.364 L 4.284 20.364 L 4.381 20.375 L 4.46 " +
        "20.398 L 4.523 20.432 L 4.568 20.477 L 4.688 20.506 L 4.881 20.517 L 5.148 20.511 L 5.489 20.489 L " +
        "5.761 20.483 L 5.966 20.494 L 6.102 20.523 L 6.17 20.568 L 6.244 20.625 L 6.324 20.693 L 6.409 " +
        "20.773 L 6.5 20.864 L 6.614 20.926 L 6.75 20.96 L 6.909 20.966 L 7.091 20.943 L 7.244 20.915 L 7.369 " +
        "20.881 L 7.466 20.841 L 7.534 20.795 L 7.597 20.739 L 7.653 20.67 L 7.705 20.591 L 7.75 20.5 L 7.778 " +
        "20.409 L 7.79 20.318 L 7.784 20.227 L 7.761 20.136 L 7.716 20.057 L 7.648 19.989 L 7.557 19.932 L " +
        "7.443 19.886 L 7.335 19.824 L 7.233 19.744 L 7.136 19.648 L 7.045 19.534 L 6.966 19.449 L 6.898 " +
        "19.392 L 6.841 19.364 L 6.795 19.364 L 6.739 19.341 L 6.67 19.295 L 6.591 19.227 L 6.5 19.136 L " +
        "6.386 19.062 L 6.25 19.006 L 6.091 18.966 L 5.909 18.943 L 5.75 18.903 L 5.614 18.847 L 5.5 18.773 L " +
        "5.409 18.682 L 5.318 18.608 L 5.227 18.551 L 5.136 18.511 Z",
        "M 15.864 18.943 L 15.767 18.949 L 15.665 18.983 L 15.557 19.045 L 15.443 19.136 L 15.358 19.216 L " +
        "15.301 19.284 L 15.273 19.341 L 15.273 19.386 L 15.29 19.443 L 15.324 19.511 L 15.375 19.591 L " +
        "15.443 19.682 L 15.511 19.756 L 15.58 19.812 L 15.648 19.852 L 15.716 19.875 L 15.784 19.892 L " +
        "15.852 19.903 L 15.92 19.909 L 15.989 19.909 L 16.051 19.898 L 16.108 19.875 L 16.159 19.841 L " +
        "16.205 19.795 L 16.239 19.733 L 16.261 19.653 L 16.273 19.557 L 16.273 19.443 L 16.261 19.341 L " +
        "16.239 19.25 L 16.205 19.17 L 16.159 19.102 L 16.102 19.045 L 16.034 19 L 15.955 18.966 Z",
        "M 12.057 20.034 L 11.784 20.023 L 11.58 20.023 L 11.443 20.034 L 11.375 20.057 L 11.307 20.102 L " +
        "11.239 20.17 L 11.17 20.261 L 11.102 20.375 L 11.057 20.489 L 11.034 20.602 L 11.034 20.716 L 11.057 " +
        "20.83 L 11.119 20.966 L 11.222 21.125 L 11.364 21.307 L 11.545 21.511 L 11.705 21.676 L 11.841 " +
        "21.801 L 11.955 21.886 L 12.045 21.932 L 12.148 21.955 L 12.261 21.955 L 12.386 21.932 L 12.523 " +
        "21.886 L 12.67 21.801 L 12.83 21.676 L 13 21.511 L 13.182 21.307 L 13.312 21.119 L 13.392 20.949 L " +
        "13.42 20.795 L 13.398 20.659 L 13.352 20.534 L 13.284 20.42 L 13.193 20.318 L 13.08 20.227 L 12.909 " +
        "20.153 L 12.682 20.097 L 12.398 20.057 Z",
    ];

    /// <summary>
    /// Routes et chenaux de Hoenn, communs aux cinq jeux, à leur place de la carte du PokéNav (calque de la ROM, en cases :
    /// la grille de la carte de Rubis / Saphir, celle de <c>sRegionMap_MapSectionLayout</c> de pokeemerald, avec un peu plus
    /// de place au sud), en bandes qui n'empiètent jamais les unes sur les autres. Le haut de la Route 115 tourne jusqu'à la
    /// Route 114, au Site Météore ; le Chenal 122 passe dans le lac du Mont Mémoria (aucun objectif).
    /// </summary>
    private static readonly CompletionMapZone[] HoennRoutes =
    [
        Route(101, V(7, 15, 16)),
        Route(102, H(5, 7, 14)),
        Route(103, V(7, 13 + Band, 14), H(7 + Band, 11 + Band - Gap, 13)),
        Route(104, V(3, 10.15, 14 + E), H(3 + Band, 4, 14)) with { LabelY = 13 }, // le Bois Clémenti au-dessus
        Sea(105, V(3, 14 + E + Gap, 18 + Band - Gap)) with { LabelY = 17.4 }, // la Grotte Island (de l'Îlot) au-dessus
        Sea(106, H(3 + Band, 4.5 + E, 18), V(4.5, 18 + Band, 19)) with { LabelX = 4.85 }, // la Grotte Granite à gauche
        Sea(107, H(5.5, 8.5, 19)),
        Sea(108, H(8.5 + Gap, 11 + Band - Gap, 19)) with { LabelX = 9.2 }, // l'Épave (Lavandia Sea) à droite
        Sea(109, V(11, 16.15, 19 + E)),
        Route(110, V(11, 11.15, 14.85)),
        Route(111, V(11, 4 + Band, 9.85)),
        Route(112, H(9, 11 + Band - Gap, 8), V(10, 6, 8 + Band)) with { LabelX = 10.5, LabelY = 8.5 }, // jusqu'au Mont Chimnée
        Route(113, H(7, 11 + Band - Gap, 4)),
        Route(114, H(4 + Band, 6, 4), V(4, 4 + Band, 6 + E)) with { LabelY = 6.1 }, // le Site Météore au-dessus
        Route(115, V(3, 6 + Band, 8.85), H(3 + Band, 4 + Band - Gap, 6)), // tourne vers la Route 114
        Route(116, H(4.15, 7.9, 9)), // le Tunnel Mérazon au bout
        Route(117, H(8, 10.85, 10)),
        Route(118, H(12.15, 15, 10)),
        Route(119, H(14 + Band, 15, 4), V(14, 4 + Band, 10 + Band - Gap)),
        Route(120, H(16, 16 + E, 4), V(16, 4 + Band, 7 + E)) with { LabelY = 5.9 }, // entre ses deux pastilles
        Route(121, H(16 + E + Gap, 22.35, 7)) with { LabelX = 20.8 }, // le Parc Safari à gauche
        Sea(122, V(19, 7 + E + Gap, 10 + Band - Gap)) with { LabelY = 8.4 }, // le Mont Mémoria en dessous
        Route(123, H(15 + Gap, 19 + E, 10)),
        Sea(124, H(23.65, 24.6 + E, 7), V(24.6, 7 + Band, 8.6 + E), H(24.6 + Band, 27.65, 8.6)),
        Sea(125, V(27.8, 6.2, 8.45)), // la Grotte Tréfonds au bout
        Sea(126, V(24.6, 8.6 + E + Gap, 11.45), H(25.75, 27.8 + Band - Gap, 11.6)),
        Sea(127, V(27.8, 9.75, 14 + Band - Gap)),
        Sea(128, H(27.8 + Band, 30.35, 14)) with { LabelX = 29.8 }, // la Caverne Fondmer à gauche
        Sea(129, H(28 + Gap, 29 + E, 15), V(29, 14 + E + Gap, 15 + Band)) with { LabelX = 29.45 }, // la Grotte Marine d'Émeraude à gauche
        Sea(130, H(25 + Gap, 28, 15)),
        Sea(131, H(22, 25, 15)) with { LabelX = 24.4 }, // le Pilier Céleste à gauche
        Sea(132, H(18 + Gap, 21, 15)),
        Sea(133, H(15 + Gap, 18, 15)),
        Sea(134, H(12.15, 15, 15)),
    ];

    /// <summary>
    /// Villes de Hoenn communes aux cinq jeux, Myokara sous le nom de ses tables (<paramref name="myokara"/> : « Village
    /// Myokara » en 3e génération). Les grandes villes (Mérouville, Lavandia, Poivressel, Nénucrique, Algatia, Atalanopolis,
    /// Éternara) sont un carré de 1,3 posé là où leurs routes passent par son milieu.
    /// </summary>
    private static CompletionMapZone[] HoennTowns(string myokara) =>
    [
        Town(BourgEnVol, 7, 16, 1, Side.Below),
        Town(Rosyeres, 7, 14, 1, Side.Right),
        Town(Clementi, 4, 14, 1, Side.Above, Start),
        Town(Merouville, 3, 9, 1.3, Side.Left),
        Town(Autequia, 6, 4, 1, Side.Above),
        Town(Vergazon, 7, 10, 1, Side.Below),
        Town(Vermilava, 8, 8, 1, Side.Left),
        Town(Lavandia, 11, 10, 1.3, Side.AboveRight),
        Town(Poivressel, 11, 15, 1.3, Side.Left),
        Town(myokara, 4.5, 19, 1, Side.Below),
        Town(Cimetronelle, 15, 4, 1, Side.Above),
        Town(Nenucrique, 22.5, 7, 1.3, Side.Above),
        Town(Algatia, 27.8, 8.6, 1.3, Side.Right),
        Town(Atalanopolis, 24.6, 11.6, 1.3, Side.Below),
        Town(Pacifiville, 21, 15, 1, Side.Above),
        Town(Eternara, 30.5, 14, 1.3, Side.Right),
    ];

    /// <summary>Donjons et bâtiments des routes de Hoenn communs aux cinq jeux (pastilles) ; l'Île du Sud sur son île.</summary>
    private static readonly CompletionMapZone[] HoennSpots =
    [
        Spot("Bois Clémenti", 3.5, 11.6, Side.Right),
        Spot("Grotte Granite", 3.85, 18.5, Side.Left),
        Spot("Tunnel Mérazon", 7.5, 9.5, Side.Left), // au bout de la Route 116, au-dessus de Vergazon
        Spot("Site Météore", 4.5, 5, Side.Left),
        Spot("Mont Chimnée", 10.5, 6.4, Side.Left),
        Spot("Chemin Ardent", 10.5, 7.45, Side.Left),
        Spot(SentierSinuroc, 9.5, 8.5, Side.Below, Start),
        Spot("New Lavandia", 11.5, 12, Side.Right),
        Spot("Ruines Désert", 11.5, 6, Side.Right),
        Spot("Tombeau Antique", 16.5, 5.2, Side.Right),
        Spot("Grotte Zénith", 16.5, 6.6, Side.Right),
        Spot(ParcSafari, 18, 7.5, Side.Above),
        Spot("Mont Mémoria", 19.5, 9.3, Side.Right),
        Spot("Grotte Tréfonds", 28.3, 6.6, Side.Above),
        Spot("Caverne Fondmer", 28.9, 14.5, Side.Above),
        Spot("Pilier Céleste", 23.5, 15.5, Side.Below),
        Spot("Île du Sud", 15.77, 19.42, Side.Above), // sur son île
    ];

    /// <summary>
    /// Lieux de Hoenn de Rubis, Saphir et Émeraude : les lieux communs aux cinq jeux, la Grotte Island (Chenal 105) et
    /// l'Épave (Chenal 108) ; la Route Victoire, une pastille sans route au nord de l'île d'Éternara (choix de
    /// l'utilisateur : pas de Ligue Pokémon dans les tables de la 3e génération).
    /// </summary>
    private static readonly CompletionMapZone[] Gen3HoennZones =
    [
        .. HoennRoutes,
        .. HoennTowns(Myokara),
        .. HoennSpots,
        Spot("Grotte Island", 3.5, 16.5, Side.Right),
        Spot("Épave", 10.2, 19.5, Side.Below),
        Spot(RouteVictoire, 31, 12.3, Side.Above), // au nord d'Éternara, sans route
    ];

    /// <summary>
    /// Hoenn de Rubis et Saphir : la carte du PokéNav de Rubis Oméga (demande de l'utilisateur, le 2026-12-08), montrée de la
    /// case 0 à 34 et de 1 à 23 (sans la marge vide du jeu). Dans un lieu : les fonds marins dans leur chenal, le Ferry à
    /// Poivressel, la Planque (Aqua ou Magma selon le jeu, la même carte) à Nénucrique, la Grotte Origine à Atalanopolis.
    /// Le Chenal 122 n'a aucun objectif.
    /// </summary>
    public static readonly CompletionMap Hoenn = new("Hoenn", 0, 1, 34, 22, HoennLand, Gen3HoennZones,
        [
            ("Fond marin (Chenal 124)", "Chenal 124"),
            ("Fond marin (Chenal 126)", "Chenal 126"),
            ("Fond marin (Chenal 127)", "Chenal 127"),
            ("Fond marin (Chenal 128)", "Chenal 128"),
            ("Ferry", Poivressel),
            ("Planque", Nenucrique),
            ("Planque Magma", Nenucrique),
            ("Grotte Origine", Atalanopolis),
        ]);

    /// <summary>
    /// Hoenn d'Émeraude : le même dessin que <see cref="Hoenn"/>, avec les lieux d'Émeraude en plus (choix de l'utilisateur :
    /// une carte, deux versions) : la Tour Mirage (Route 111), la Grotte Terra (Route 118) et la Grotte Marine (Chenal 129),
    /// qui changent de route dans le jeu (place fixe choisie par l'utilisateur) ; la Zone de Combat sur l'île au sud-est
    /// d'Atalanopolis (la Grotte Atelier dedans) ; les îles des distributions alignées dans la mer, sous l'île d'Éternara. La
    /// Planque Magma est au Sentier Sinuroc, la Planque Aqua à Nénucrique.
    /// </summary>
    public static readonly CompletionMap EmeraldHoenn = Hoenn with
    {
        Zones =
        [
            .. Gen3HoennZones,
            Spot("Tour Mirage", 11.5, 4.9, Side.Right),
            Spot("Grotte Terra", 14.3, 10.5, Side.Below),
            Spot("Grotte Marine", 28.55, 15.5, Side.Below),
            Spot(ZoneDeCombat, 26, 17.6, Side.Below),
            Spot("Roc Nombri", 30.5, 18.6, Side.Above),
            Spot("Île Lointaine", 31.5, 18.6, Side.Above),
            Spot("Île Aurore", 32.5, 18.6, Side.Above),
        ],
        Inside =
        [
            ("Fond marin (Chenal 124)", "Chenal 124"),
            ("Fond marin (Chenal 126)", "Chenal 126"),
            ("Fond marin (Chenal 127)", "Chenal 127"),
            ("Fond marin (Chenal 128)", "Chenal 128"),
            ("Ferry", Poivressel),
            ("Planque Aqua", Nenucrique),
            ("Planque Magma", SentierSinuroc),
            ("Grotte Atelier", ZoneDeCombat),
        ],
    };

    private const string Ligue = "Ligue Pokémon", Ile1 = "Île 1", Ile2 = "Île 2", Ile3 = "Île 3", Ile4 = "Île 4";
    private const string Ile5 = "Île 5", Ile6 = "Île 6", Ile7 = "Île 7";

    /// <summary>
    /// Un chemin sans numéro (les « routes » des Îles Sevii : Route Tison, Cap Falaise, Canyon Sesor…) : des bandes comme une
    /// route, sans rien écrit dessus (un nom n'y tient pas : choix de l'utilisateur) ; son nom au survol.
    /// </summary>
    private static CompletionMapZone Trail(string zone, params double[][] bands) => Route(0, bands) with { Zone = zone, Label = "" };

    /// <summary>
    /// Kanto de Rouge Feu et Vert Feuille : la carte de Kanto d'Or, Argent et Cristal, déjà tracée d'après la carte de ce jeu
    /// (<see cref="Gen2Kanto"/>, même côte et même grille), montrée comme celle de Rouge, Bleu et Jaune (cases 2 à 22 et 2 à
    /// 18 : pas de Route 28), avec ses routes et ses villes. Noms de Rouge Feu et Vert Feuille : les Chenaux 19, 20 et 21, la
    /// Ligue Pokémon à la place du Plateau Indigo, L'Océane (le S.S. Anne) à Carmin sur Mer ; pas de Souterrain (aucune
    /// étape). Dans les villes, comme en 1re génération ; pastilles sur leur route ; la Centrale à côté de la Route 10.
    /// </summary>
    public static readonly CompletionMap FireRedKanto = new(KantoName, 2, 2, 20, 16, Gen2Kanto.Land,
        [
            Route(1, V(5, 11, 13)),
            Route(2, V(5, 7, 10)),
            Route(3, H(6, 9 + E, 6), V(9, 5 + Band, 6 + E), H(9 + Band, 10 + E, 5)),
            Route(4, H(10 + E + Gap, 15, 5)),
            Route(5, V(15, 6, 8)),
            Route(6, V(15, 9, 11)),
            Route(7, H(13, 15, 8)),
            Route(8, H(16, 19, 8)),
            Route(9, H(16, 19 + E, 5)),
            Route(10, V(19, 5 + E + Gap, 8)) with { LabelY = 6.45 }, // la Grotte en dessous
            Route(11, H(16, 19 + Band - Gap, 11)),
            Route(12, V(19, 9, 13 + E)),
            Route(13, H(16 + Band, 19 + Band - Gap, 13)),
            Route(14, V(16, 13 + E + Gap, 14 + E)),
            Route(15, H(14, 16 + Band - Gap, 14)),
            Route(16, H(8 + Band, 12, 8)),
            Route(17, V(8, 8 + E + Gap, 14 + E)),
            Route(18, H(8 + E + Gap, 13, 14)),
            Sea(19, V(13, 15, 16 + E), H(9 + E + Gap, 13 + Band, 16)),
            Sea(20, H(6, 9 + E, 16)),
            Sea(21, V(5, 14, 16)),
            Route(22, H(3 + Band, 5, 10)),
            Route(23, V(3, 6, 10 + Band - Gap)),
            Route(24, V(15, 3 + Band, 5)),
            Route(25, H(15 + E + Gap, 18, 3)),
            Town(Ligue, 3, 5, 1, Side.Above, Start),
            Town(Argenta, 5, 6, 1, Side.Above),
            Town(Azuria, 15, 5, 1.3, Side.AboveRight),
            Town(Celadopole, 12, 8, 1.3, Side.Below),
            Town(Safrania, 15, 8, 1.3, Side.AboveRight),
            Town(Lavanville, 19, 8, 1, Side.BelowLeft),
            Town(Jadielle, 5, 10, 1, Side.Right),
            Town(Carmin, 15, 11, 1.3, Side.Left),
            Town(BourgPalette, 5, 13, 1, Side.Left),
            Town(Parmanie, 13, 14, 1.3, Side.Above),
            Town(CramoisIle, 5, 16, 1, Side.Left),
            Spot(RouteVictoire, 3.5, 6.6, Side.Below),
            Spot("Forêt de Jade", 5.5, 7.7, Side.Right),
            Spot(MontSelenite, 10.4, 5.5, Side.Above),
            Spot(Grotte, 19.5, 7.35, Side.Left),
            Spot(Centrale, 20.3, 7, Side.Above, Start),
            Spot(IlesEcume, 9.3, 16.5, Side.Above),
        ],
        [
            ("Caverne Azurée", Azuria),
            ("L'Océane", Carmin),
            ("Tour Pokémon", Lavanville),
            (RepaireRocket, Celadopole),
            (ParcSafari, Parmanie),
            ("Sylphe SARL", Safrania),
            ("Manoir Pokémon", CramoisIle),
        ]);

    /// <summary>
    /// Contour des Îles Sevii : les îles des trois cartes des îles de Rouge Feu / Vert Feuille, redessinées au pixel près
    /// d'après pret/pokefirered et réunies en une (choix de l'utilisateur) par <c>outils/completion_rfvf_carte.py</c>.
    /// </summary>
    private static readonly string[] SeviiLand =
    [
        // Généré par outils/completion_rfvf_carte.py : les îles, groupe par groupe.
        "M 3.5 1 L 3.125 1.25 L 3.125 1.75 L 3.625 1.875 L 4 1.625 L 4 1.25 Z M 17 1.75 L 16.75 1.875 L 16.875 2.875 " +
        "L 17.375 3.25 L 17.875 3.125 L 18.25 2.75 L 18.125 2.125 L 17.625 1.75 Z M 21.25 2.625 L 20.75 3.125 L 20.75 " +
        "3.625 L 21.125 4 L 21.625 4 L 22 3.75 L 22.125 3 L 21.625 2.625 Z M 4 3.125 L 3.625 3.625 L 3.25 3.75 L 3.25 " +
        "4.25 L 2.75 4.875 L 2.875 6 L 2.125 5.75 L 1.75 6.125 L 1.875 6.875 L 2.375 7.125 L 3 7.125 L 3 6.125 L 3.75 " +
        "6.5 L 3.875 5 L 4.25 4.625 L 4.25 3.25 Z M 5.875 3.625 L 5.5 3.875 L 5.125 5.625 L 6 6.375 L 6.625 6.375 L 7 " +
        "6.125 L 7.625 5.875 L 7.875 5.25 L 7.875 4.5 L 7.625 4.375 L 7.25 3.625 Z M 13.125 6.25 L 12.5 6.625 L 12.5 " +
        "7.375 L 12.75 7.5 L 12.875 8 L 13.5 8.375 L 13.375 9.125 L 14 9.375 L 14.375 10 L 14.75 10 L 14.875 9.75 L " +
        "15 9.125 L 15.625 8.75 L 15.625 8 L 15.25 7.625 L 15 7.625 L 15 7 L 14.5 7 L 13.875 6.375 Z M 7.25 6.625 L " +
        "6.75 7.125 L 6.75 7.625 L 7.125 8 L 7.625 8 L 8 7.75 L 8.125 7 L 7.625 6.625 Z M 9.875 6.625 L 9.5 6.875 L " +
        "9.5 7.375 L 9.75 7.5 L 9.875 8 L 10.375 8 L 10.75 7.875 L 10.75 7.375 L 10.25 6.625 Z M 20.125 8 L 20 9 L " +
        "21.125 8.875 L 21.125 9.25 L 21.625 9.5 L 22 9 L 22 8.25 L 21.75 8 Z M 2.375 8.125 L 2 8.5 L 1.75 9.625 L " +
        "1.875 9.875 L 2.5 10 L 3 9.75 L 3.125 9 L 2.875 8.375 Z M 22.625 9.125 L 22.375 9.25 L 22.375 9.625 L 22.625 " +
        "10.625 L 22.875 10.625 L 23 9.25 Z M 22.375 10.75 L 21.875 11 L 21.875 11.875 L 22.5 11.875 L 23 12 L 23 " +
        "11.25 L 22.625 11.125 L 22.625 10.875 Z M 3.25 11 L 2.75 12.5 L 2.75 12.875 L 3.25 12.75 L 3.5 12.375 L 3.75 " +
        "12.375 L 3.75 11.25 Z M 12.375 11 L 12 11.25 L 12 11.75 L 12.625 12 L 13 11.75 L 13 11.25 L 12.75 11 Z M " +
        "11.625 12.125 L 11.375 12.25 L 11.25 13.125 L 11.5 13.25 L 11.75 14 L 12 14 L 12 14.25 L 12.25 14.375 L " +
        "12.25 15.125 L 12.5 15.25 L 12.75 16 L 13.5 16.375 L 13.625 17.375 L 14 17.25 L 14 16.625 L 14 16 L 13.75 " +
        "15.875 L 13.75 15.5 L 14 15 L 14.5 14.875 L 14.5 14.625 L 13.375 14.625 L 13.25 14 L 13.5 13.875 L 13.5 " +
        "13.625 L 13.125 13.625 L 12.875 13.375 L 13 12.875 L 12.375 12.625 L 11.875 12.75 Z M 5.5 13.625 L 5.25 " +
        "14.125 L 5.25 14.75 L 5.75 14.875 L 5.875 15.375 L 6.75 15.25 L 7 15.25 L 7 14.875 L 6.75 14.75 L 6.625 14 L " +
        "6 14.125 Z M 20.375 14.375 L 20 14.625 L 19.75 15.125 L 19.625 16 L 20.5 16.125 L 21.125 16.125 L 21.25 " +
        "15.375 L 20.75 14.5 Z M 4.375 15.125 L 4.125 15.25 L 4.125 15.625 L 4.375 15.875 L 4.625 15.75 L 4.625 15.25 " +
        "Z M 5.125 16 L 5 16.25 L 4.75 16.25 L 4.625 16.875 L 5.25 16.875 L 5.5 17.375 L 5.25 17.75 L 4.5 18 L 4.625 " +
        "18.5 L 4.875 18.625 L 4.875 18.875 L 4.625 19 L 4.625 19.625 L 5.625 20 L 6.5 20 L 6.375 19.25 L 6.875 " +
        "19.375 L 6.875 19.125 L 6.625 19 L 6.875 17.625 L 6.375 17.375 L 6.25 16.625 L 5.875 16.25 L 6 16 Z M 16.5 " +
        "17.125 L 16.125 17.375 L 16.125 17.625 L 16.5 17.75 L 16.875 17.5 L 16.875 17.25 Z M 11.75 17.5 L 11.125 " +
        "17.75 L 11.125 18 L 11.375 18.125 L 12 17.875 L 12 17.625 Z",
    ];

    /// <summary>
    /// Îles Sevii de Rouge Feu et Vert Feuille : les îles des trois cartes du jeu (1-2-3, 4-5, 6-7) réunies en une, dans
    /// l'ordre des numéros (disposition validée par l'utilisateur), chaque groupe avec sa forme exacte, déplacé d'un nombre
    /// entier de cases ; une case de mer tout autour (25 × 21 cases). Les lieux sur les cases du jeu (src/data/region_map
    /// de pokefirered), déplacés avec leur groupe. Les chemins sans numéro (Route Tison, Cap Falaise…) en bandes sans texte
    /// (<see cref="Trail"/>) ; leurs bouts dans le vide sont le bout d'une île (cap, plage, ruines). La Grotte de Glace,
    /// sur la case de l'Île 4, est dans sa ville ; le Roc Nombri et l'Île Aurore, des îles seules, en pastilles dans la mer.
    /// </summary>
    public static readonly CompletionMap Sevii = new("Îles Sevii", 0, 0, 25, 21, SeviiLand,
        [
            Trail("Route Tison", V(3, 1, 6 + E), H(2.5, 3 + Band, 6)), // à droite de l'Île 1, jusqu'au Mont Braise
            Trail("Plage Trésor", V(2, 7, 9)),
            Trail("Cap Falaise", V(6, 3, 5)),
            Trail("Pont du Lien", H(10, 14, 7)),
            Trail("Chemin Île 3", V(14, 8, 8 + E), H(14 + Band, 16, 8)),
            Trail("Camp de Vacances", V(20, 6 + Band, 7 + Band - Gap), H(20 + Band, 23, 6)),
            Trail("Labyrinthe d'O", H(18, 20 + E, 7), V(20, 7 + Band, 8)),
            Trail("Pré de l'Île 5", H(20.5, 21 + E, 8), V(21, 8 + Band, 9 + E)),
            Trail("Mémorial", H(21 + E + Gap, 22 + Band, 9), V(22, 9 + Band, 11 + E)),
            Trail("Île du Lointain", V(3, 11, 14 + Band - Gap)),
            Trail("Chemin Vert", H(3 + Band, 6 + Band - Gap, 14)),
            Trail("Agualcanal", V(6, 14 + Band, 18 + E), H(5.5, 6 + Band, 16)),
            Trail("Vallée Ruine", H(4 + Band, 6 + Band - Gap, 18), V(4, 18 + Band, 19 + E)),
            Trail("Tour Dresseurs (extérieur)", V(12, 11, 13)),
            Trail("Entrée Canyon", V(12, 14, 14 + E), H(12 + Band, 13 + Band - Gap, 14)),
            Trail("Canyon Sesor", V(13, 14 + Band, 17 + Band - Gap)),
            Trail("Ruines Tanoby", H(10, 17, 17)),
            Town(Ile1, 2, 6, 1, Side.Left),
            Town(Ile2, 6, 5, 1, Side.Right),
            Town(Ile3, 14, 7, 1, Side.Right),
            Town(Ile4, 17, 2, 1, Side.Right),
            Town(Ile5, 20, 8, 1, Side.Left),
            Town(Ile6, 5, 16, 1, Side.Left),
            Town(Ile7, 12, 13, 1, Side.Left),
            Spot("Mont Braise", 3.5, 1.4, Side.Right),
            Spot("Source Braise", 3.5, 3.5, Side.Right),
            Spot("Bois Baies", 10.4, 7.5, Side.Above),
            Spot("Grotte Perdue", 22.6, 6.5, Side.Above),
            Spot("Entrepôt", 21.5, 9.3, Side.Right),
            Spot("Forbuissons", 5.5, 14.5, Side.Above),
            Spot("Roc Nombri", 21.5, 3.5, Side.Right),
            Spot("Île Aurore", 20.5, 15.5, Side.Right),
        ],
        [
            ("Grotte de Glace", Ile4),
        ]);

    private const string Bonaugure = "Bonaugure", Littorella = "Littorella", FeliCite = "Féli-Cité", Joliberges = "Joliberges";
    private const string Charbourg = "Charbourg", Floraville = "Floraville", Vestigion = "Vestigion", Celestia = "Célestia";
    private const string Bonville = "Bonville", Unionpolis = "Unionpolis", Voilaroc = "Voilaroc", Verchamps = "Verchamps";
    private const string Frimapic = "Frimapic", AireDeCombat = "Aire de Combat", LacVerite = "Lac Vérité";
    private const string LacCourage = "Lac Courage", LacSavoir = "Lac Savoir", ForetVestigion = "Forêt Vestigion";
    private const string MontCouronne = "Mont Couronné", IleDeFer = "Île de Fer";

    /// <summary>
    /// Contour de Sinnoh : la terre de la carte zoomée du jeu (l'écran du bas de la Carte de Platine, 512 × 512 pixels, 16
    /// pixels par case), redessinée au pixel près d'après pret/pokeplatinum, îles cachées comprises (Île Pleine Lune, Île
    /// Nouvellune, Paradis Fleuri), par <c>outils/completion_gen4_carte.py</c>. Les lacs sont des trous (<c>evenodd</c>).
    /// </summary>
    private static readonly string[] SinnohLand =
    [
        // Généré par outils/completion_gen4_carte.py : le continent, la Zone de Combat, les îles, puis les lacs.
        "M 6 -0.5 L 5.75 5.1875 L 5.4375 5.875 L 6.1875 9 L 5.9375 13.125 L 5.4375 13.5625 L 5.4375 14.9375 L 5 " +
        "15.6875 L 5 16.4375 L 3.25 17.9375 L 3.25 18.5625 L 3.75 19.4375 L 3.75 19.9375 L 3.4375 20.4375 L 3.75 " +
        "21.8125 L 3.3125 22.25 L 2.8125 22.5 L 1.8125 22.5 L 0.5 21.1875 L 0.5 20.875 L 0.0625 20.5 L 0.0625 20.1875 " +
        "L -1 19.1875 L -1 28.0625 L 0.25 26.8125 L 0.5625 26.8125 L 1.0625 27.3125 L 1.0625 28.125 L 1.5625 28.5625 " +
        "L 1.5625 29 L 2.25 29.3125 L 2.25 29.5625 L 1.875 29.875 L 2.5 30 L 3.375 28.9375 L 3.9375 28.9375 L 5.125 " +
        "27.75 L 9.375 29.875 L 11.0625 31.5 L 14.875 31.5 L 16.6875 29.5625 L 19.375 26.8125 L 19.6875 26.8125 L " +
        "23.5 24.875 L 25.5625 24.875 L 26.3125 25.5 L 27.5625 24.1875 L 27.875 24.1875 L 28.625 23.4375 L 28.625 " +
        "23.125 L 26.8125 22.875 L 25.8125 23.0625 L 25 20.8125 L 24.3125 20.125 L 24.3125 19 L 25.0625 16.4375 L " +
        "24.5625 16.3125 L 22.875 17.8125 L 21.875 17.8125 L 21 16.9375 L 21 16.25 L 20.1875 17 L 19.9375 17 L " +
        "19.8125 16.5 L 20.3125 16.25 L 20 15.875 L 19.1875 15.625 L 19.4375 16.3125 L 19.0625 16.0625 L 18.625 " +
        "16.125 L 18.25 15.5625 L 18.6875 15.3125 L 16.875 14.75 L 13.4375 9.8125 L 10 -0.5 Z M 19.5 -0.5 L 19.875 " +
        "1.125 L 19.75 4.3125 L 19.25 5.1875 L 19.3125 5.8125 L 19.125 6.3125 L 19.375 7.875 L 18.5625 11 L 19.1875 " +
        "13.5625 L 20.0625 14.4375 L 20.5 14.4375 L 20.6875 14.0625 L 20.6875 11.875 L 21.3125 11.3125 L 21.3125 " +
        "10.625 L 22.25 9.6875 L 22.6875 9.6875 L 23.8125 10.8125 L 24.3125 11.75 L 24 13.6875 L 24.25 14.9375 L " +
        "24.6875 15.625 L 24.875 15.625 L 25 15.25 L 25.3125 15.25 L 25.5625 14.9375 L 26.1875 14.6875 L 26.5625 " +
        "14.3125 L 26.5625 14 L 26.25 13.75 L 25.625 12.5 L 24.9375 8.0625 L 24.9375 6.5 L 24.625 6.25 L 24.625 5.75 " +
        "L 23.9375 5.125 L 22.625 2.375 L 22.4375 -0.5 Z M 28.625 5.5625 L 27.9375 5.875 L 27.5625 6.5625 L 27.5625 " +
        "7.375 L 28.125 7.3125 L 29.25 6.1875 L 29.25 5.5625 Z M 9.25 6.3125 L 9.9375 6.3125 L 10.25 6.625 L 10.25 " +
        "7.375 L 9.875 7.6875 L 8.875 7.6875 L 8.875 7 Z M 1.1875 7.5625 L 0.75 7.9375 L 0.75 8.6875 L 1 8.9375 L " +
        "1.375 8.9375 L 1.6875 9.3125 L 2 9.3125 L 2.4375 9 L 2.4375 8.6875 L 1.75 7.5625 Z M 3.8125 7.5625 L 3.1875 " +
        "8.4375 L 3.0625 9 L 3.375 9.3125 L 3.9375 9.1875 L 4.8125 8.6875 L 4.8125 7.9375 L 4.4375 7.5625 Z M 4.6875 " +
        "11.5 L 4.4375 11.6875 L 4.625 11.875 L 4.875 11.6875 L 4.875 11.5 Z M 5.4375 11.6875 L 5.3125 11.9375 L 5.5 " +
        "11.9375 L 5.625 11.6875 Z M 31 13.5625 L 29.8125 14.75 L 29.4375 14.75 L 28.0625 16.1875 L 27.625 16.1875 L " +
        "27.3125 16.5625 L 26.625 16.5625 L 25.9375 17.25 L 25.9375 18.3125 L 26.125 18.4375 L 26.25 18.625 L 26.9375 " +
        "18.625 L 27.5625 17.9375 L 28 17.9375 L 28.3125 17.5625 L 28.6875 17.5625 L 30.3125 15.875 L 31 15.5625 Z M " +
        "3.1875 14.875 L 2.9375 15.0625 L 2.6875 16.375 L 3.5625 16.0625 L 4.375 15.375 L 4.375 15.1875 L 4.1875 15 Z " +
        "M 20.5625 17.3125 L 20.875 17.3125 L 20.875 18 L 20.5 18.3125 L 20.1875 18.125 L 20.1875 17.6875 Z M 24.375 " +
        "20.875 L 24.5625 20.9375 L 24.5625 21.75 L 24.25 22.125 L 24.0625 21.9375 L 24.0625 21.1875 Z M 21.1875 " +
        "22.6875 L 21.875 22.6875 L 22.375 23.1875 L 22.375 23.5 L 22 23.8125 L 21.875 24.3125 L 21.1875 24.4375 L " +
        "20.8125 24.0625 L 20.8125 23.0625 Z M 1.5625 25.375 L 2.25 25.375 L 2.875 26 L 2.875 26.8125 L 2.4375 27.125 " +
        "L 1.875 27.125 L 1.125 26.75 L 1.125 25.8125 Z",
    ];

    /// <summary>
    /// Lieux de Sinnoh communs à Diamant, Perle et Platine, chacun sur sa case du jeu (<c>town_map_data.json</c> de
    /// pokeplatinum : une case de la carte = une case de la carte du jeu) : villes, routes et chenaux en bandes qui
    /// n'empiètent jamais les uns sur les autres, pastilles des donjons des routes ; les villes de deux cases du jeu
    /// (Féli-Cité, Charbourg, Vestigion, Unionpolis, Voilaroc, Verchamps, Rivamar, Aire de Combat) sont un carré de 1,3
    /// posé là où leurs routes passent par son milieu. Le Mont Couronné est un chemin sans numéro sur ses cases du jeu
    /// (demande de l'utilisateur : la Route 216 n'était reliée à rien), de la Route 216 aux Routes 207 et 208, la Route 211
    /// le traversant ; les îles sont des pastilles dans la mer.
    /// </summary>
    private static readonly CompletionMapZone[] SinnohZones =
    [
        Route(201, H(2.1, 5, 26), V(3, 26 + Band, 27)), // du Lac Vérité à Littorella, Bonaugure en dessous
        Route(202, V(5, 24, 26)),
        Route(203, H(6, 9, 23)) with { LabelX = 6.85 }, // l'Entrée Charbourg à droite
        Route(204, V(5, 20.5, 23)) with { LabelY = 21 }, // le Chemin Rocheux en dessous
        // De Floraville aux Éoliennes, la Forge Fuego au bout de son embranchement, puis par la Forêt Vestigion à Vestigion
        Route(205, H(6, 7.9, 19.5), V(6, 16 + Band, 19.5 + Band), H(5.1, 6 + Band, 18), H(6 + Band, 9, 16)),
        Route(206, V(9, 17, 22 + Band - Gap)),
        Route(207, V(9, 22 + Band, 23), H(9 + Band, 11 + Band - Gap, 22)),
        Route(208, H(11 + E + Gap, 14, 22)),
        Route(209, H(15, 17 + E, 22), V(17, 21, 22 + E)),
        Route(210, H(15, 17 + E, 16), V(17, 16 + Band, 20)),
        Route(211, H(10, 12 + Band - Gap, 16), H(12 + E + Gap, 14, 16)), // à travers le Mont Couronné
        Route(212, V(14, 23, 26 + E), H(14 + Band, 18, 26)) with { LabelX = 16.1, LabelY = 26.5 }, // le Manoir Pokémon au-dessus
        Route(213, H(19, 22 + E, 26), V(22, 23.9 + Gap, 26 + E)) with { LabelX = 20.2 }, // le Grand Lac à droite
        Route(214, V(22, 19, 23.9)),
        Route(215, H(17 + E + Gap, 22, 18)),
        Route(216, H(9 + E + Gap, 12 + Band - Gap, 12)),
        Route(217, V(9, 7 + Band, 12 + E), H(9 + Band, 11, 7)),
        Route(218, H(2, 5, 23)),
        Route(219, V(5, 27, 28 + E)),
        Sea(220, H(5 + E + Gap, 7, 28)),
        Route(221, H(7 + Gap, 9.3, 28)), // jusqu'au Parc des Amis
        Route(222, H(22 + E + Gap, 26, 24)),
        Sea(223, V(26, 18, 24)),
        Route(224, H(27, 28 + E, 17), V(28, 14.6, 17 + Band)), // vers le Paradis Fleuri
        Route(225, V(19, 10 + Band, 13), H(19 + Band, 20, 10)),
        Sea(226, H(21, 24 + E, 10)),
        Route(227, V(23, 7.1, 10 + Band - Gap)),
        Route(228, V(24, 10 + E + Gap, 13 + Band - Gap)) with { LabelY = 12.55 }, // les Ruines Pic Roche au-dessus (Platine)
        Route(229, H(24 + Gap, 25 + E, 13), V(25, 13 + Band, 14)),
        Sea(230, H(20, 24, 13)),
        // Le Mont Couronné, du bout de la Route 216 jusqu'aux Routes 207 et 208 : la colonne 12, puis la 11 (cases du jeu)
        Trail(MontCouronne, V(12, 12 + Band, 19 + E), H(11 + Band, 12 + E, 19), V(11, 19 + Band, 22 + E)),
        Town(Bonaugure, 3, 27, 1, Side.Below),
        Town(Littorella, 5, 26, 1, Side.Right),
        Town(FeliCite, 5, 23, 1.3, Side.BelowLeft), // des routes des quatre côtés
        Town(Joliberges, 1, 23, 1, Side.Below),
        Town(Charbourg, 9, 23, 1.3, Side.Below),
        Town(Floraville, 5, 19.5, 1, Side.Left),
        Town(Vestigion, 9, 16, 1.3, Side.Above),
        Town(Celestia, 14, 16, 1, Side.Above),
        Town(Bonville, 17, 20, 1, Side.Right),
        Town(Unionpolis, 14, 22, 1.3, Side.Above),
        Town(Voilaroc, 22, 18, 1.3, Side.Right),
        Town(Verchamps, 18, 26, 1.3, Side.Below),
        Town("Rivamar", 26, 24, 1.3, Side.Below),
        Town(Ligue, 26, 17, 1, Side.Left),
        Town(Frimapic, 11, 7, 1, Side.Right),
        Town(AireDeCombat, 19, 13, 1.3, Side.Left),
        Town("Aire de Survie", 20, 10, 1, Side.Above),
        Town("Aire de Détente", 25, 14, 1, Side.Below),
        Spot(LacVerite, 2.5, 26.5, Side.Left),
        Spot("Entrée Charbourg", 8, 23.5, Side.Above) with { LabelY = 22.55 }, // au-dessus des carrés de Féli-Cité et de Charbourg
        Spot("Chemin Rocheux", 5.5, 22.1, Side.Right),
        Spot("Forge Fuego", 5.5, 18.5, Side.Left),
        Spot(ForetVestigion, 6.5, 17.2, Side.Left),
        Spot("Les Éoliennes", 7.5, 20, Side.Right),
        Spot("Grotte Revêche", 9.5, 18.5, Side.Right),
        Spot("Café", 17.5, 17.35, Side.Left),
        Spot("Manoir Pokémon", 14.5, 24.5, Side.Right),
        Spot("Grand Lac", 21.4, 26.5, Side.Below),
        Spot(LacCourage, 22.5, 23.5, Side.Left),
        Spot(LacSavoir, 10.3, 7.5, Side.Above, End), // son nom à gauche de Frimapic
        Spot(RouteVictoire, 26.5, 18.8, Side.Right),
        Spot("Mont Abrupt", 23.5, 7.5, Side.Above),
        Spot(IleDeFer, 3.5, 15.5, Side.Above), // dans la mer
        Spot("Île Pleine Lune", 1.5, 8.5, Side.Above),
    ];

    /// <summary>
    /// Sinnoh de Diamant et Perle : la carte du jeu de Platine (même dessin pour les trois jeux, choix de l'utilisateur :
    /// une carte, deux versions), montrée de la case 0 à 30 et de 5 à 30 (recadrée sur les lieux). Les lieux communs aux
    /// trois jeux (<see cref="SinnohZones"/>), la Grotte Ruinemaniac et la Grotte Retour (Route 214) ; dans un lieu : la
    /// Rive de chaque lac dans son lac, le Vieux Château dans la Forêt Vestigion, les Colonnes Lances dans le Mont Couronné,
    /// les bâtiments des villes dans leur ville.
    /// </summary>
    public static readonly CompletionMap Sinnoh = new("Sinnoh", 0, 5, 30, 25, SinnohLand,
        [
            .. SinnohZones,
            Spot("Grotte Ruinemaniac", 22.5, 20, Side.Right),
            Spot("Grotte Retour", 22.5, 22.6, Side.Right),
        ],
        [
            .. SinnohInside(),
            ("Féli-Télé", FeliCite),
            ("Centre Commercial de Voilaroc", Voilaroc),
        ]);

    /// <summary>
    /// Sinnoh de Platine : le même dessin que <see cref="Sinnoh"/>, avec les lieux de Platine seulement : le Tunnel
    /// Ruinemaniac (Route 214), les ruines de Regigigas (Ruines Iceberg sur la Route 217, Ruines Pic Roche sur la Route 228,
    /// Ruines de Fer dans l'Île de Fer), l'Île Nouvellune et le Paradis Fleuri (des îles, sans route) ; dans un lieu : le
    /// Monde Distorsion dans le Mont Couronné, le Bâtiment Galaxie de Vestigion et les oiseaux légendaires errants
    /// (« Sinnoh », lâchés par le Prof. Chen à Vestigion : choix de l'utilisateur) dans Vestigion.
    /// </summary>
    public static readonly CompletionMap PlatinumSinnoh = Sinnoh with
    {
        Zones =
        [
            .. SinnohZones,
            Spot("Tunnel Ruinemaniac", 22.5, 20, Side.Right),
            Spot("Ruines Iceberg", 9.5, 9, Side.Left),
            Spot("Ruines Pic Roche", 24.5, 11.5, Side.Right),
            Spot("Île Nouvellune", 4, 8.5, Side.Below),
            Spot("Paradis Fleuri", 28.5, 6.5, Side.Left),
        ],
        Inside =
        [
            .. SinnohInside(),
            ("Monde Distorsion", MontCouronne),
            ("Ruines de Fer", IleDeFer),
            ("Bâtiment Galaxie de Vestigion", Vestigion),
            ("Sinnoh", Vestigion),
        ],
    };

    /// <summary>
    /// Noms de Diamant Étincelant et Perle Scintillante des lieux de Sinnoh de Diamant et Perle qui en ont changé (les autres
    /// gardent le leur).
    /// </summary>
    private static readonly Dictionary<string, string> BdspNames = new()
    {
        ["Entrée Charbourg"] = "Entrée de Charbourg",
        [ForetVestigion] = "Forêt de Vestigion",
        ["Les Éoliennes"] = "Parc Éolien",
        ["Grotte Revêche"] = "Grotte des Égarés",
        ["Rive Lac Vérité"] = "Rive du Lac Vérité",
        ["Rive Lac Courage"] = "Rive du Lac Courage",
        ["Rive Lac Savoir"] = "Rive du Lac Savoir",
        ["Mine Charbourg"] = "Mine de Charbourg",
        ["Pré Floraville"] = "Pré de Floraville",
        ["Ruines Bonville"] = "Ruines de Bonville",
        ["QG Galaxie"] = "QG Team Galaxie",
        ["Temple Frimapic"] = "Temple de Frimapic",
    };

    /// <summary>
    /// Sinnoh de Diamant Étincelant et Perle Scintillante : la carte de Diamant et Perle reprise (choix de l'utilisateur :
    /// le remake garde la carte de son jeu d'origine), mêmes côte, villes et routes, sous les noms du remake
    /// (<see cref="BdspNames"/>). Sans les lieux qui n'ont aucun objectif dans ses tables (Café, Grand Lac ; dans une ville :
    /// Féli-Télé, École de Dresseurs, Fleuriste, Boutique de Vélo, Centre Commercial ; le Restaurant du Lac Courage) ; la
    /// Route 201 en reste, grise, pour mener au Lac Vérité. En plus : le Parc Rosa Rugosa au bout de la Route 221, allongée
    /// (il remplace le Parc des Amis), la Tour Perdue sur la Route 209 (un lieu à part dans les tables) ; dans leur ville :
    /// les arènes, le Musée Minier de Charbourg, la Tour de Combat (Aire de Combat). Concours et Zarbi à leur lieu
    /// (Unionpolis, Ruines de Bonville). Les Grands Souterrains et leurs statues sont hors carte (choix de l'utilisateur) :
    /// ils ne comptent que dans « Toute la partie ».
    /// </summary>
    public static readonly CompletionMap BdspSinnoh = Sinnoh with
    {
        Zones =
        [
            .. SinnohZones.Where(z => z.Zone is not ("Café" or "Grand Lac")).Select(z => z.Zone switch
            {
                "Route 213" => z with { LabelX = z.Points[0] + z.Points[2] / 2 }, // plus de Grand Lac : au milieu de sa bande
                "Route 221" => Route(221, H(7 + Gap, 10, 28)), // jusqu'au Parc Rosa Rugosa
                _ => Renamed(z),
            }),
            Spot("Grotte du Ruinophile", 22.5, 20, Side.Right),
            Spot("Grotte du Retour", 22.5, 22.6, Side.Right),
            Spot("Tour Perdue", 17.5, 21.6, Side.Right),
            Spot("Parc Rosa Rugosa", 9.6, 28.5, Side.Below),
        ],
        Inside =
        [
            .. SinnohInside().Where(i => i.Zone is not ("École de Dresseurs" or "Fleuriste" or "Boutique de Vélo" or "Restaurant"))
                .Select(i => (BdspNames.GetValueOrDefault(i.Zone, i.Zone), BdspNames.GetValueOrDefault(i.Parent, i.Parent))),
            ("Arène de Charbourg", Charbourg),
            ("Musée Minier de Charbourg", Charbourg),
            ("Arène de Vestigion", Vestigion),
            ("Arène de Voilaroc", Voilaroc),
            ("Arène de Verchamps", Verchamps),
            ("Arène d'Unionpolis", Unionpolis),
            ("Arène de Joliberges", Joliberges),
            ("Arène de Frimapic", Frimapic),
            ("Arène de Rivamar", "Rivamar"),
            ("Tour de Combat", AireDeCombat),
        ],
        Activities = ["Concours", "Zarbi"],
    };

    /// <summary>Un lieu de Sinnoh sous son nom de Diamant Étincelant et Perle Scintillante.</summary>
    private static CompletionMapZone Renamed(CompletionMapZone zone) =>
        BdspNames.TryGetValue(zone.Zone, out var name) ? zone with { Zone = name, Label = name } : zone;

    /// <summary>
    /// Lieux des tables de Diamant, Perle et Platine qui sont dans un autre : les rives des lacs dans leur lac, le Vieux
    /// Château dans la Forêt Vestigion, les Colonnes Lances dans le Mont Couronné, le Restaurant au Lac Courage, les
    /// bâtiments et jardins des villes dans leur ville (le Grand Marais à Verchamps, le Parc des Combats à l'Aire de Combat).
    /// </summary>
    private static (string Zone, string Parent)[] SinnohInside() =>
    [
        ("Rive Lac Vérité", LacVerite),
        ("École de Dresseurs", FeliCite),
        ("Mine Charbourg", Charbourg),
        ("Fleuriste", Floraville),
        ("Pré Floraville", Floraville),
        ("Vieux Château", ForetVestigion),
        ("Boutique de Vélo", Vestigion),
        ("Colonnes Lances", MontCouronne),
        ("Ruines Bonville", Bonville),
        ("Square Paisible", Unionpolis),
        ("QG Galaxie", Voilaroc),
        ("Grand Marais", Verchamps),
        ("Rive Lac Courage", LacCourage),
        ("Restaurant", LacCourage),
        ("Rive Lac Savoir", LacSavoir),
        ("Temple Frimapic", Frimapic),
        ("Parc des Combats", AireDeCombat),
    ];

    /// <summary>
    /// Contour de Johto de HeartGold et SoulSilver : la terre de la carte du Pokématos (Johto et Kanto ensemble, 47 × 20
    /// cases de 8 pixels), redessinée au pixel près d'après pret/pokeheartgold par <c>outils/completion_hgss_carte.py</c> ;
    /// la carte de Johto en montre sa partie (Kanto reprend celle d'Or, Argent et Cristal). Le Lac Colère est un trou
    /// (<c>evenodd</c>), recopié aussi dans <see cref="JohtoLand"/>.
    /// </summary>
    private static readonly string[] HgssLand =
    [
        // Généré par outils/completion_hgss_carte.py : Johto et Kanto, les îles, puis le Lac Colère.
        "M -0.875 -1 L -1 9.25 L 0.375 9.25 L 2.25 8.875 L 4.125 8.875 L 5.875 9.5 L 6.875 10.875 L 7.125 10.875 L " +
        "7.125 10.375 L 7.375 10.125 L 7.875 10.125 L 7.875 11.375 L 8.5 11.5 L 9 11.875 L 8.875 14 L 10 14.125 L " +
        "10.125 14.375 L 9.875 15.125 L 9.5 15.375 L 9.75 16.375 L 10.25 16.75 L 10.5 17.25 L 11 17.375 L 11.625 18 L " +
        "12.5 18.25 L 12.625 18.5 L 13.5 18.375 L 13.75 18 L 14.125 18 L 14.5 17.625 L 14.75 17.625 L 15.25 17.125 L " +
        "15.375 16.625 L 15.75 16.375 L 15.875 15.875 L 15.125 14.875 L 15.125 14.375 L 15.375 14 L 15.875 14.125 L " +
        "16 15.125 L 18.125 15.125 L 18.25 16.125 L 19.125 16.375 L 19.75 17 L 20.125 17 L 20.75 16.5 L 20.875 16.125 " +
        "L 22.625 15.625 L 23 14.875 L 27.375 14.875 L 27.5 15.375 L 27.875 15.625 L 29.5 15.375 L 29.75 15 L 29.75 " +
        "14.375 L 29.5 14 L 29.125 13.875 L 29.125 13.625 L 28.875 13.625 L 28.875 11.625 L 30.75 12.125 L 31.125 " +
        "13.75 L 31.75 14.375 L 32.125 14.375 L 32.125 14.125 L 33 14.125 L 33.125 13.75 L 33.375 13.75 L 33.75 13.25 " +
        "L 33.75 11.5 L 34 10.375 L 34.5 10.5 L 34.625 11.375 L 35.125 11.625 L 35.125 12.625 L 35.125 15.75 L 36.25 " +
        "15.875 L 36.25 16.25 L 36.875 16.625 L 37.125 16.625 L 37.125 16.125 L 37.875 16.125 L 37.875 16.625 L " +
        "38.625 16.875 L 39.375 16.875 L 39.875 16.625 L 42.875 16.75 L 43.375 16.5 L 43.625 16.125 L 43.625 14.625 L " +
        "45 14.625 L 45.625 14.25 L 45.75 13.5 L 45.5 13.25 L 45.5 12.875 L 45.75 12.625 L 45.75 12 L 44.875 11.75 L " +
        "44.875 10.875 L 45.5 10.75 L 46.25 9.75 L 45.875 7.875 L 45.875 6.5 L 46.125 6.25 L 46.125 5.75 L 45.375 " +
        "4.875 L 44.875 4.75 L 44.875 4.5 L 45.375 4.375 L 45.75 3.875 L 45.625 3 L 44.75 2.375 L 43.875 2.25 L 43.5 " +
        "1.75 L 43.375 -1 Z M 16.5 2.25 L 17.375 2.25 L 18 2.5 L 18.625 3.5 L 18.625 4.125 L 18.125 5.125 L 17.75 " +
        "5.125 L 17.25 5.625 L 16.875 5.625 L 16.875 5.25 L 16.5 5.125 L 16.125 5.25 L 16.125 5.75 L 15.875 5.75 L " +
        "14.875 5.375 L 14.5 4.875 L 14.5 4.125 L 14.875 3.625 L 14.875 2.875 L 15.875 2.875 Z M 0.75 10 L 0.25 " +
        "10.375 L -1 10.375 L -1 16.625 L 0.125 16.625 L 0.375 16.375 L 0.875 16.375 L 1.875 15.875 L 2.375 15.875 L " +
        "3 16.25 L 3.625 16.25 L 4.125 16 L 4.625 15.25 L 6 14.75 L 6.125 12 L 4.75 12 L 4.5 11.75 L 4.5 11.5 L 4.75 " +
        "11.375 L 4.75 10.75 L 4.375 10.25 Z M 36.5 11.5 L 37.25 11.625 L 37.375 12 L 37.75 12.25 L 38.375 12.125 L " +
        "38.875 11.625 L 39.875 11.875 L 39.875 13 L 41.125 13.125 L 41.125 13.375 L 40.375 13.625 L 39.875 13.5 L " +
        "39.75 13.25 L 39.375 13.25 L 38.875 12.75 L 38.125 13 L 37.875 12.625 L 37.25 12.5 L 36.75 12.875 L 36.875 " +
        "13.5 L 36.5 13.625 L 36.125 14 L 36.125 14.25 L 35.875 14.25 L 35.875 11.75 L 36.25 11.75 Z M 7.5 13.125 L " +
        "7.125 13.375 L 7.125 13.75 L 7.5 13.875 L 7.875 13.75 L 7.875 13.25 Z M 31.875 16.625 L 31.25 17 L 31 18 L " +
        "31.625 18.5 L 32.5 18.75 L 33.375 18.375 L 33.375 17.875 L 33.125 17.875 L 33.125 17 L 32.125 16.875 L " +
        "32.125 16.625 Z M 35.375 17.125 L 35.125 17.25 L 35.125 17.75 L 35.625 17.875 L 35.875 17.75 L 35.875 17.25 " +
        "Z",
    ];

    /// <summary>
    /// Johto de HeartGold et SoulSilver : la carte du Pokématos (modèle redessiné d'après pokeheartgold, les lieux sur leur
    /// case du jeu : <c>sLocationSpecs</c> de <c>pokegear_map.c</c>), montrée de la case 1 à 27 et de 1 à 19 : d'Irisia et
    /// des Routes 47 et 48 (à l'ouest, jusqu'au Portail Safari) à la Route 26, la Route 27 raccourcie de 2 cases (la Route
    /// 26 en colonne 26, pas 28 ; demande de l'utilisateur). Les villes de plusieurs cases du jeu en carré
    /// de 1,3 là où leurs routes passent par son milieu ; la Zone de Combat au bout du Chenal 40 ; les Ruines Sinjoh et
    /// l'Aquaria (dans la mer) à leur place du Pokématos, sans route. Dans les villes : leurs tours, le Phare, la Tour
    /// Radio et le Doublon-Tunnel, le Repaire Rocket, l'Antre du Dragon, et Entei et Raikou errants (« Johto ») à Rosalia,
    /// d'où ils s'enfuient (choix de l'utilisateur).
    /// </summary>
    public static readonly CompletionMap HgssJohto = new("Johto", 1, 1, 26, 18, HgssLand,
        [
            Route(26, V(26, 11, 14 + E)), // vers Kanto, par le haut ; deux cases plus à gauche que dans le jeu
            Route(27, H(22, 26 + Band - Gap, 14)), // raccourcie de 2 cases (demande de l'utilisateur)
            Route(29, H(18, 21, 14)),
            Route(30, V(17, 9.5 + E + Gap, 14)),
            Route(31, H(15.15, 17.9, 9.5)),
            Route(32, V(14, 10.65, 16 + Band - Gap)),
            Route(33, H(13, 14 + E, 16)),
            Route(34, V(11, 13.65, 16.7)), // jusqu'au Bois aux Chênes, à côté d'Écorcia
            Route(35, V(11, 9.5 + E + Gap, 12.35)) with { LabelY = 11.85 }, // le Parc Naturel au-dessus
            Route(36, H(11 + Band, 13.85, 9.5)),
            Route(37, V(12, 8.15, 9.5 + Band - Gap)),
            Route(38, H(8 + Band, 11.85, 7)),
            Route(39, V(8, 7 + E + Gap, 9.35)),
            Sea(40, V(7, 8.55, 12.5 + Band - Gap), H(7 + Band, 7.85, 9.5)), // la Zone de Combat au bout
            Sea(41, H(6, 7 + E, 12.5), V(7, 12.5 + Band, 13.81)),
            Route(42, H(13.15, 16, 7)) with { LabelX = 15.3 }, // le Mont Creuset à gauche
            Route(43, V(16, 3.6, 7)),
            Route(44, H(17, 19.85, 7)) with { LabelX = 17.6 }, // la Route de Glace à droite
            Route(45, V(20, 8.15, 12 + E), H(19 + Band, 20 + E, 12)),
            Route(46, V(19, 12 + E + Gap, 14 + Band - Gap)),
            Route(47, H(2 + Band, 5, 12.5), V(2, 12.5 + Band, 14.7)),
            Route(48, V(2, 10.6, 12.5 + Band - Gap)) with { LabelY = 12 }, // le Portail Safari au-dessus
            Town(BourgGeon, 21, 14, 1, Side.Below),
            Town(Griotte, 17, 14, 1, Side.Below),
            Town(Mauville, 14, 9.5, 1.3, Side.AboveRight),
            Town(Ecorcia, 12, 16, 1, Side.Below),
            Town(Doublonville, 11, 12.5, 1.3, Side.Left),
            Town(Rosalia, 12, 7, 1.3, Side.Above),
            Town(Oliville, 8, 9.5, 1.3, Side.Right),
            Town(Irisia, 5, 12.5, 1, Side.Below),
            Town(Acajou, 16, 7, 1, Side.Below),
            Town(Ebenelle, 20, 7, 1.3, Side.Above),
            Spot(LacColere, 16.5, 4, Side.Above),
            Spot("Antre Noir", 17.5, 10, Side.Right),
            Spot("Ruines d'Alpha", 14.5, 11.6, Side.Right),
            Spot("Caves Jumelles", 14.5, 15.2, Side.Left),
            Spot("Bois aux Chênes", 11.5, 16.3, Side.Left),
            Spot("Parc Naturel", 11.5, 10.85, Side.Below),
            Spot("Dôme Pokéathlon", 13.25, 10, Side.Below, End), // son nom à gauche de Mauville
            Spot("Zone de Combat", 7.5, 8.95, Side.Left),
            Spot("Tourb'Îles", 7.5, 13.45, Side.Right),
            Spot("Mont Creuset", 14.5, 7.5, Side.Below),
            Spot("Route de Glace", 18.5, 7.5, Side.Below),
            Spot("Chutes Tohjo", 22.6, 14.5, Side.Above, Start),
            Spot("Portail Falaise", 4.4, 13, Side.Above, End), // son nom à gauche d'Irisia
            Spot("Grotte Falaise", 2.5, 13.5, Side.Below),
            Spot("Tour Enfouie", 2.5, 14.3, Side.Right),
            Spot("Portail Safari", 2.5, 11, Side.Above),
            Spot("Ruines Sinjoh", 20.5, 3.5, Side.Above), // sans route, à sa place du Pokématos
            Spot("Aquaria", 25.5, 17.3, Side.Above), // dans la mer, à sa place du Pokématos
        ],
        [
            ("Tour Chétiflor", Mauville),
            ("Puits Ramoloss", Ecorcia),
            ("Tour Radio", Doublonville),
            ("Doublon-Tunnel", Doublonville),
            ("Tour Cendrée", Rosalia),
            ("Tour Carillon", Rosalia),
            ("Sentier Carillon", Rosalia),
            ("Johto", Rosalia),
            ("Phare", Oliville),
            (RepaireRocket, Acajou),
            ("Antre du Dragon", Ebenelle),
            ("Atrium de Combat", "Zone de Combat"),
        ]);

    /// <summary>
    /// Kanto de HeartGold et SoulSilver : la forme de la carte de Kanto d'Or, Argent et Cristal (demande de l'utilisateur :
    /// celle du Pokématos n'était « pas très belle »), même côte (<see cref="Gen2Kanto"/>, d'après la carte de Rouge Feu /
    /// Vert Feuille), routes et villes sur sa grille, mais les lieux de HeartGold et SoulSilver seulement : les Chenaux 19 à
    /// 21, la Cave Taupiqueur et la Forêt de Jade sur la Route 2, ni Souterrain ni Route 23 (la Route 22 monte au Plateau
    /// Indigo, la Route Victoire sur ce coude). Dans un lieu : la Caverne Azurée à Azuria, la Grotte Argentée dans le Mont
    /// Argenté, Latios ou Latias errant (« Kanto ») à Bourg Palette, chez le Prof. Chen (choix de l'utilisateur). Lavanville
    /// et les Routes 16, 22 et 24 n'ont aucun objectif.
    /// </summary>
    public static readonly CompletionMap HgssKanto = Gen2Kanto with
    {
        Zones =
        [
            Route(1, V(5, 11, 13)),
            Route(2, V(5, 7, 10)) with { LabelY = 9.35 }, // la Cave Taupiqueur et la Forêt de Jade au-dessus
            Route(3, H(6, 9 + E, 6), V(9, 5 + Band, 6 + E), H(9 + Band, 10 + E, 5)),
            Route(4, H(10 + E + Gap, 15, 5)),
            Route(5, V(15, 6, 8)),
            Route(6, V(15, 9, 11)),
            Route(7, H(13, 15, 8)),
            Route(8, H(16, 19, 8)),
            Route(9, H(16, 19 + E, 5)),
            Route(10, V(19, 5 + E + Gap, 8)) with { LabelY = 6.45 }, // la Grotte en dessous
            Route(11, H(16, 19 + Band - Gap, 11)),
            Route(12, V(19, 9, 13 + E)),
            Route(13, H(16 + Band, 19 + Band - Gap, 13)),
            Route(14, V(16, 13 + E + Gap, 14 + E)),
            Route(15, H(14, 16 + Band - Gap, 14)),
            Route(16, H(8 + Band, 12, 8)),
            Route(17, V(8, 8 + E + Gap, 14 + E)),
            Route(18, H(8 + E + Gap, 13, 14)),
            Sea(19, V(13, 15, 16 + E), H(9 + E + Gap, 13 + Band, 16)),
            Sea(20, H(6, 9 + E, 16)),
            Sea(21, V(5, 14, 16)),
            Route(22, H(3 + Band, 5, 10), V(3, 6, 10 + Band)), // jusqu'au Plateau Indigo : pas de Route 23 en HeartGold / SoulSilver
            Route(24, V(15, 3 + Band, 5)),
            Route(25, H(15 + E + Gap, 18, 3)),
            Route(28, H(0.6, 3 + Band - Gap, 10)),
            Town(Indigo, 3, 5, 1, Side.Above, Start),
            Town(Argenta, 5, 6, 1, Side.Above),
            Town(Azuria, 15, 5, 1.3, Side.AboveRight),
            Town(Celadopole, 12, 8, 1.3, Side.Below),
            Town(Safrania, 15, 8, 1.3, Side.AboveRight),
            Town(Lavanville, 19, 8, 1, Side.BelowLeft),
            Town(Jadielle, 5, 10, 1, Side.Right),
            Town(Carmin, 15, 11, 1.3, Side.Left),
            Town(BourgPalette, 5, 13, 1, Side.Left),
            Town(Parmanie, 13, 14, 1.3, Side.Above),
            Town(CramoisIle, 5, 16, 1, Side.Left),
            Spot("Mont Argenté", 1, 10.5, Side.Above, Start),
            Spot(RouteVictoire, 3.5, 6.6, Side.Below),
            Spot("Cave Taupiqueur", 5.5, 7.5, Side.Right),
            Spot("Forêt de Jade", 5.5, 8.3, Side.Right),
            Spot(MontSelenite, 10.4, 5.5, Side.Above),
            Spot(Grotte, 19.5, 7.35, Side.Left),
            Spot(Centrale, 20.3, 7, Side.Above, Start),
            Spot(IlesEcume, 9.3, 16.5, Side.Above),
        ],
        Inside =
        [
            ("Caverne Azurée", Azuria),
            ("Grotte Argentée", "Mont Argenté"),
            (KantoName, BourgPalette),
        ],
    };

    private const string Renouet = "Renouet", Ogoesse = "Ogoesse", Maillard = "Maillard", Volucite = "Volucité";
    private const string Meanville = "Méanville", PortYoneuve = "Port Yoneuve", Parsemille = "Parsemille";
    private const string Flocombe = "Flocombe", Janusia = "Janusia", Entrelasque = "Entrelasque", Vaguelone = "Vaguelone";
    private const string DesertDelassant = "Désert Délassant", GrotteParsemille = "Grotte Parsemille";
    private const string BaieVaguelone = "Baie Vaguelone", VilleNoire = "Ville Noire", ForetBlanche = "Forêt Blanche";
    private const string PontSagiciel = "Pont Sagiciel", MontFore = "Mont Foré", GrotteCyclopeenne = "Grotte Cyclopéenne";
    private const string OndesSurMer = "Ondes-sur-Mer", Amaillide = "Amaillide", RouteBardane = "Route Bardane";

    /// <summary>
    /// Contour d'Unys de Noir et Blanc : le fond peint de la carte du jeu (256 × 168 pixels, cases de 8 pixels), lu dans la
    /// ROM de Noire de l'utilisateur par <c>outils/completion_bw_carte.py</c> (pas de désassemblage pour Noir / Blanc) ;
    /// rivières élargies et côte lissée (demandes de l'utilisateur).
    /// </summary>
    private static readonly string[] UnovaLand =
    [
        // Généré par outils/completion_bw_carte.py : Unys, puis les îlots.
        "M -0.875 -1 L -1 22 L 1.625 22 L 1.625 21.062 L 1.766 20.805 L 1.906 20.703 L 2.094 20.672 L 2.258 " +
        "20.648 L 2.398 20.633 L 2.516 20.625 L 2.609 20.625 L 2.68 20.711 L 2.727 20.883 L 2.75 21.227 L " +
        "2.75 22 L 3.875 22 L 3.805 20.734 L 3.805 20.141 L 3.852 19.797 L 3.938 19.562 L 4.062 19.438 L " +
        "4.203 19.328 L 4.359 19.234 L 4.531 19.156 L 4.719 19.094 L 4.898 19.008 L 5.07 18.898 L 5.234 " +
        "18.766 L 5.391 18.609 L 5.516 18.445 L 5.609 18.273 L 5.672 18.094 L 5.703 17.906 L 5.75 17.766 L " +
        "5.812 17.672 L 5.891 17.625 L 5.984 17.625 L 6.055 17.641 L 6.102 17.672 L 6.125 17.719 L 6.125 " +
        "17.781 L 6.141 17.836 L 6.172 17.883 L 6.219 17.922 L 6.281 17.953 L 6.359 17.977 L 6.453 17.992 L " +
        "6.562 18 L 6.688 18 L 6.797 17.984 L 6.891 17.953 L 6.969 17.906 L 7.031 17.844 L 7.148 17.797 L " +
        "7.32 17.766 L 7.547 17.75 L 7.828 17.75 L 8.078 17.734 L 8.297 17.703 L 8.484 17.656 L 8.641 17.594 " +
        "L 8.789 17.453 L 8.93 17.234 L 9.062 16.938 L 9.188 16.562 L 9.312 16.266 L 9.438 16.047 L 9.562 " +
        "15.906 L 9.688 15.844 L 9.805 15.766 L 9.914 15.672 L 10.016 15.562 L 10.109 15.438 L 10.227 15.328 " +
        "L 10.367 15.234 L 10.531 15.156 L 10.719 15.094 L 10.883 15.016 L 11.023 14.922 L 11.141 14.812 L " +
        "11.234 14.688 L 11.305 14.539 L 11.352 14.367 L 11.375 14.172 L 11.375 13.953 L 11.359 13.773 L " +
        "11.328 13.633 L 11.281 13.531 L 11.219 13.469 L 11.156 13.328 L 11.094 13.109 L 11.031 12.812 L " +
        "10.969 12.438 L 10.961 12.141 L 11.008 11.922 L 11.109 11.781 L 11.266 11.719 L 11.406 11.641 L " +
        "11.531 11.547 L 11.641 11.438 L 11.734 11.312 L 11.805 11.188 L 11.852 11.062 L 11.875 10.938 L " +
        "11.875 10.812 L 11.852 10.688 L 11.805 10.562 L 11.734 10.438 L 11.641 10.312 L 11.57 10.195 L " +
        "11.523 10.086 L 11.5 9.984 L 11.5 9.891 L 11.547 9.758 L 11.641 9.586 L 11.781 9.375 L 11.969 9.125 " +
        "L 12.094 8.875 L 12.156 8.625 L 12.156 8.375 L 12.094 8.125 L 12.094 7.898 L 12.156 7.695 L 12.281 " +
        "7.516 L 12.469 7.359 L 12.609 7.227 L 12.703 7.117 L 12.75 7.031 L 12.75 6.969 L 12.773 6.898 L " +
        "12.82 6.82 L 12.891 6.734 L 12.984 6.641 L 13.055 6.531 L 13.102 6.406 L 13.125 6.266 L 13.125 6.109 " +
        "L 13.094 5.945 L 13.031 5.773 L 12.938 5.594 L 12.812 5.406 L 12.719 5.227 L 12.656 5.055 L 12.625 " +
        "4.891 L 12.625 4.734 L 12.594 4.562 L 12.531 4.375 L 12.438 4.172 L 12.312 3.953 L 12.234 3.688 L " +
        "12.203 3.375 L 12.219 3.016 L 12.281 2.609 L 12.281 2.242 L 12.219 1.914 L 12.094 1.625 L 11.906 " +
        "1.375 L 11.766 1.062 L 11.672 0.688 L 11.625 0.125 L 11.625 -1 Z",
        "M 12.25 -1 L 12.18 -0.156 L 12.195 0.305 L 12.273 0.664 L 12.406 1.016 L 12.594 1.359 L 12.727 1.734 " +
        "L 12.805 2.141 L 12.828 2.578 L 12.797 3.047 L 12.805 3.43 L 12.852 3.727 L 12.938 3.938 L 13.062 " +
        "4.062 L 13.156 4.188 L 13.219 4.312 L 13.25 4.438 L 13.25 4.562 L 13.305 4.742 L 13.414 4.977 L " +
        "13.578 5.266 L 13.797 5.609 L 13.961 5.898 L 14.07 6.133 L 14.125 6.312 L 14.125 6.438 L 14.109 " +
        "6.539 L 14.078 6.617 L 14.031 6.672 L 13.969 6.703 L 13.922 6.797 L 13.891 6.953 L 13.875 7.172 L " +
        "13.875 7.453 L 13.859 7.664 L 13.828 7.805 L 13.781 7.875 L 13.719 7.875 L 13.625 7.938 L 13.5 8.062 " +
        "L 13.344 8.25 L 13.156 8.5 L 13.023 8.781 L 12.945 9.094 L 12.922 9.438 L 12.953 9.812 L 12.961 " +
        "10.109 L 12.945 10.328 L 12.906 10.469 L 12.844 10.531 L 12.805 10.641 L 12.789 10.797 L 12.797 11 L " +
        "12.828 11.25 L 12.891 11.477 L 12.984 11.68 L 13.109 11.859 L 13.266 12.016 L 13.383 12.148 L 13.461 " +
        "12.258 L 13.5 12.344 L 13.5 12.406 L 13.531 12.469 L 13.594 12.531 L 13.688 12.594 L 13.812 12.656 L " +
        "13.906 12.734 L 13.969 12.828 L 14 12.938 L 14 13.062 L 13.977 13.18 L 13.93 13.289 L 13.859 13.391 " +
        "L 13.766 13.484 L 13.695 13.742 L 13.648 14.164 L 13.625 14.75 L 13.625 15.5 L 13.641 16.078 L " +
        "13.672 16.484 L 13.719 16.719 L 13.781 16.781 L 13.828 16.883 L 13.859 17.023 L 13.875 17.203 L " +
        "13.875 17.422 L 13.891 17.602 L 13.922 17.742 L 13.969 17.844 L 14.031 17.906 L 14.078 18.016 L " +
        "14.109 18.172 L 14.125 18.375 L 14.125 18.625 L 14.148 18.828 L 14.195 18.984 L 14.266 19.094 L " +
        "14.359 19.156 L 14.453 19.164 L 14.547 19.117 L 14.641 19.016 L 14.734 18.859 L 14.828 18.742 L " +
        "14.922 18.664 L 15.016 18.625 L 15.109 18.625 L 15.18 18.711 L 15.227 18.883 L 15.25 19.141 L 15.25 " +
        "19.484 L 15.266 19.758 L 15.297 19.961 L 15.344 20.094 L 15.406 20.156 L 15.477 20.188 L 15.555 " +
        "20.188 L 15.641 20.156 L 15.734 20.094 L 15.805 19.984 L 15.852 19.828 L 15.875 19.625 L 15.875 " +
        "19.375 L 15.898 19.188 L 15.945 19.062 L 16.016 19 L 16.109 19 L 16.188 19.07 L 16.25 19.211 L " +
        "16.297 19.422 L 16.328 19.703 L 16.375 19.938 L 16.438 20.125 L 16.516 20.266 L 16.609 20.359 L " +
        "16.711 20.422 L 16.82 20.453 L 16.938 20.453 L 17.062 20.422 L 17.164 20.344 L 17.242 20.219 L " +
        "17.297 20.047 L 17.328 19.828 L 17.367 19.648 L 17.414 19.508 L 17.469 19.406 L 17.531 19.344 L " +
        "17.594 19.305 L 17.656 19.289 L 17.719 19.297 L 17.781 19.328 L 17.859 19.383 L 17.953 19.461 L " +
        "18.062 19.562 L 18.188 19.688 L 18.297 19.766 L 18.391 19.797 L 18.469 19.781 L 18.531 19.719 L " +
        "18.578 19.617 L 18.609 19.477 L 18.625 19.297 L 18.625 19.078 L 18.656 18.883 L 18.719 18.711 L " +
        "18.812 18.562 L 18.938 18.438 L 19.109 18.344 L 19.328 18.281 L 19.594 18.25 L 19.906 18.25 L 20.141 " +
        "18.234 L 20.297 18.203 L 20.375 18.156 L 20.375 18.094 L 20.352 18.031 L 20.305 17.969 L 20.234 " +
        "17.906 L 20.141 17.844 L 20.07 17.766 L 20.023 17.672 L 20 17.562 L 20 17.438 L 20.016 17.336 L " +
        "20.047 17.258 L 20.094 17.203 L 20.156 17.172 L 20.219 17.102 L 20.281 16.992 L 20.344 16.844 L " +
        "20.406 16.656 L 20.469 16.508 L 20.531 16.398 L 20.594 16.328 L 20.656 16.297 L 20.734 16.211 L " +
        "20.828 16.07 L 20.938 15.875 L 21.062 15.625 L 21.148 15.297 L 21.195 14.891 L 21.203 14.406 L " +
        "21.172 13.844 L 21.102 13.398 L 20.992 13.07 L 20.844 12.859 L 20.656 12.766 L 20.516 12.664 L " +
        "20.422 12.555 L 20.375 12.438 L 20.375 12.312 L 20.398 12.203 L 20.445 12.109 L 20.516 12.031 L " +
        "20.609 11.969 L 20.68 11.883 L 20.727 11.773 L 20.75 11.641 L 20.75 11.484 L 20.734 11.297 L 20.703 " +
        "11.078 L 20.656 10.828 L 20.594 10.547 L 20.516 10.305 L 20.422 10.102 L 20.312 9.938 L 20.188 9.812 " +
        "L 20.102 9.594 L 20.055 9.281 L 20.047 8.875 L 20.078 8.375 L 20.086 7.984 L 20.07 7.703 L 20.031 " +
        "7.531 L 19.969 7.469 L 19.922 7.398 L 19.891 7.32 L 19.875 7.234 L 19.875 7.141 L 19.891 7.055 L " +
        "19.922 6.977 L 19.969 6.906 L 20.031 6.844 L 20.078 6.766 L 20.109 6.672 L 20.125 6.562 L 20.125 " +
        "6.438 L 20.062 6.297 L 19.938 6.141 L 19.75 5.969 L 19.5 5.781 L 19.258 5.625 L 19.023 5.5 L 18.797 " +
        "5.406 L 18.578 5.344 L 18.391 5.25 L 18.234 5.125 L 18.109 4.969 L 18.016 4.781 L 17.93 4.633 L " +
        "17.852 4.523 L 17.781 4.453 L 17.719 4.422 L 17.672 4.062 L 17.641 3.375 L 17.625 2.023 L 17.625 -1 " +
        "Z",
        "M 18.375 -1 L 18.375 -0.086 L 18.352 0.359 L 18.305 0.641 L 18.234 0.859 L 18.141 1.016 L 18.078 " +
        "1.305 L 18.047 1.727 L 18.047 2.281 L 18.078 2.969 L 18.141 3.531 L 18.234 3.969 L 18.359 4.281 L " +
        "18.516 4.469 L 18.695 4.633 L 18.898 4.773 L 19.125 4.891 L 19.375 4.984 L 19.594 5.086 L 19.781 " +
        "5.195 L 19.938 5.312 L 20.062 5.438 L 20.219 5.547 L 20.406 5.641 L 20.625 5.719 L 20.875 5.781 L " +
        "21.055 5.898 L 21.164 6.07 L 21.203 6.297 L 21.172 6.578 L 21.172 6.828 L 21.203 7.047 L 21.266 " +
        "7.234 L 21.359 7.391 L 21.43 7.57 L 21.477 7.773 L 21.5 8 L 21.5 8.25 L 21.477 8.477 L 21.43 8.68 L " +
        "21.359 8.859 L 21.266 9.016 L 21.195 9.211 L 21.148 9.445 L 21.125 9.719 L 21.125 10.031 L 21.141 " +
        "10.305 L 21.172 10.539 L 21.219 10.734 L 21.281 10.891 L 21.398 11.07 L 21.57 11.273 L 21.797 11.5 L " +
        "22.078 11.75 L 22.305 11.984 L 22.477 12.203 L 22.594 12.406 L 22.656 12.594 L 22.727 12.758 L " +
        "22.805 12.898 L 22.891 13.016 L 22.984 13.109 L 23.086 13.188 L 23.195 13.25 L 23.312 13.297 L " +
        "23.438 13.328 L 23.555 13.383 L 23.664 13.461 L 23.766 13.562 L 23.859 13.688 L 23.922 13.812 L " +
        "23.953 13.938 L 23.953 14.062 L 23.922 14.188 L 23.859 14.32 L 23.766 14.461 L 23.641 14.609 L " +
        "23.484 14.766 L 23.367 14.945 L 23.289 15.148 L 23.25 15.375 L 23.25 15.625 L 23.273 15.844 L 23.32 " +
        "16.031 L 23.391 16.188 L 23.484 16.312 L 23.562 16.461 L 23.625 16.633 L 23.672 16.828 L 23.703 " +
        "17.047 L 23.773 17.25 L 23.883 17.438 L 24.031 17.609 L 24.219 17.766 L 24.453 17.891 L 24.734 " +
        "17.984 L 25.062 18.047 L 25.438 18.078 L 25.766 18.211 L 26.047 18.445 L 26.281 18.781 L 26.469 " +
        "19.219 L 26.641 19.562 L 26.797 19.812 L 26.938 19.969 L 27.062 20.031 L 27.172 20.102 L 27.266 " +
        "20.18 L 27.344 20.266 L 27.406 20.359 L 27.492 20.438 L 27.602 20.5 L 27.734 20.547 L 27.891 20.578 " +
        "L 28.008 20.688 L 28.086 20.875 L 28.125 21.227 L 28.125 22 L 29.125 22 L 29.125 21.062 L 29.195 " +
        "20.828 L 29.266 20.75 L 29.359 20.75 L 29.445 20.734 L 29.523 20.703 L 29.594 20.656 L 29.656 20.594 " +
        "L 29.703 20.516 L 29.734 20.422 L 29.75 20.312 L 29.75 20.188 L 29.766 20.094 L 29.797 20.031 L " +
        "29.844 20 L 29.906 20 L 29.977 19.969 L 30.055 19.906 L 30.141 19.812 L 30.234 19.688 L 30.297 " +
        "19.516 L 30.328 19.297 L 30.328 19.031 L 30.297 18.719 L 30.281 18.445 L 30.281 18.211 L 30.297 " +
        "18.016 L 30.328 17.859 L 30.367 17.734 L 30.414 17.641 L 30.469 17.578 L 30.531 17.547 L 30.602 " +
        "17.516 L 30.68 17.484 L 30.766 17.453 L 30.859 17.422 L 30.945 17.375 L 31.023 17.312 L 31.094 " +
        "17.234 L 31.156 17.141 L 31.203 16.992 L 31.234 16.789 L 31.25 16.531 L 31.25 16.219 L 31.227 15.945 " +
        "L 31.18 15.711 L 31.109 15.516 L 31.016 15.359 L 30.945 15.203 L 30.898 15.047 L 30.875 14.891 L " +
        "30.875 14.734 L 30.859 14.602 L 30.828 14.492 L 30.781 14.406 L 30.719 14.344 L 30.625 14.297 L 30.5 " +
        "14.266 L 30.344 14.25 L 30.156 14.25 L 30 14.227 L 29.875 14.18 L 29.781 14.109 L 29.719 14.016 L " +
        "29.625 13.953 L 29.5 13.922 L 29.344 13.922 L 29.156 13.953 L 29.016 13.961 L 28.922 13.945 L 28.875 " +
        "13.906 L 28.875 13.844 L 28.836 13.766 L 28.758 13.672 L 28.641 13.562 L 28.484 13.438 L 28.336 " +
        "13.273 L 28.195 13.07 L 28.062 12.828 L 27.938 12.547 L 27.828 12.328 L 27.734 12.172 L 27.656 " +
        "12.078 L 27.594 12.047 L 27.547 11.992 L 27.516 11.914 L 27.5 11.812 L 27.5 11.688 L 27.523 11.578 L " +
        "27.57 11.484 L 27.641 11.406 L 27.734 11.344 L 27.859 11.133 L 28.016 10.773 L 28.203 10.266 L " +
        "28.422 9.609 L 28.625 9.078 L 28.812 8.672 L 28.984 8.391 L 29.141 8.234 L 29.266 8.078 L 29.359 " +
        "7.922 L 29.422 7.766 L 29.453 7.609 L 29.523 7.492 L 29.633 7.414 L 29.781 7.375 L 29.969 7.375 L " +
        "30.125 7.336 L 30.25 7.258 L 30.344 7.141 L 30.406 6.984 L 30.492 6.836 L 30.602 6.695 L 30.734 " +
        "6.562 L 30.891 6.438 L 31.016 6.281 L 31.109 6.094 L 31.172 5.875 L 31.203 5.625 L 31.336 5.43 L " +
        "31.57 5.289 L 32.016 5.195 L 33 5.125 L 33 -1 Z",
        "M 9.219 18.219 L 9.156 18.18 L 9.094 18.164 L 9.031 18.172 L 8.969 18.203 L 8.922 18.266 L 8.891 " +
        "18.359 L 8.875 18.484 L 8.875 18.641 L 8.891 18.766 L 8.922 18.859 L 8.969 18.922 L 9.031 18.953 L " +
        "9.094 18.969 L 9.156 18.969 L 9.219 18.953 L 9.281 18.922 L 9.328 18.867 L 9.359 18.789 L 9.375 " +
        "18.688 L 9.375 18.562 L 9.359 18.453 L 9.328 18.359 L 9.281 18.281 Z",
    ];

    /// <summary>
    /// Routes d'Unys communes à Noir / Blanc et à Noir 2 / Blanc 2, à leur place de la carte du jeu (table des lieux de la
    /// ROM, en cases). Les routes en bandes droites (les diagonales du jeu deviennent des coudes) ; les ponts et la Forêt
    /// d'Empoigne sont des chemins sans numéro (choix de l'utilisateur), gris quand ils n'ont aucun objectif ; la Route 6
    /// part de la gauche de Port Yoneuve (demande de l'utilisateur) ; la Route 18 (une île) s'arrête au bout du Chenal 17.
    /// </summary>
    private static readonly CompletionMapZone[] UnovaRoutes =
    [
        Route(1, V(28.5, 17.75, 19.25)),
        Route(2, V(28.5, 15.25, 16.75)),
        Route(3, H(26, 28.5, 14.25)),
        Route(4, V(16, 12.15, 15.6)),
        Route(5, H(12.6, 15.85, 11)),
        Route(6, H(4.5 + Band, 8.85, 11), V(4.5, 9, 11 + E)), // de la gauche de Port Yoneuve, puis vers Parsemille
        Route(7, V(4.5, 5 + Band, 8), H(4.5 + Band, 9, 5)),
        Route(8, H(10, 11.6, 5)) with { LabelX = 10.4 }, // la Tourbière Flocombe à droite
        Route(9, H(12.96, 15.85, 5)) with { LabelX = 13.3 }, // le Centre Commercial (et l'Antre d'Entraînement) à droite
        Route(11, H(17.15, 19.2, 5)),
        Route(12, H(20.76, 23, 5)),
        Route(14, V(27.5, 9, 11 + E), H(24, 27.5 + Band, 11)) with { LabelX = 26.7 }, // l'Autel Abondance à gauche
        Route(15, H(21.06, 23, 11)),
        Route(16, H(17.15, 19.3, 11), V(17.75, 9.69, 11 + Band)), // le Bois des Illusions au bout de sa branche
        Sea(17, H(26.16, 28.5, 19.25)) with { LabelX = 26.9 }, // le Labo P2 à droite
        Route(18, H(24.5, 26, 19.25)),
        Trail(PontSagiciel, H(17.15, 25 + Band - Gap, 15.75)),
        Trail("Forêt d'Empoigne", V(25, 15.25, 15.75 + E)),
        Trail("Pont Yoneuve", H(10.15, 12.44, 11)),
        Trail("Pont Ferroviaire", H(11.76, 12.8, 5)),
        Trail("Pont du Hameau", H(19.36, 20.6, 5)),
        Trail("Pont de l'Inconnu", H(19.46, 20.9, 11)),
    ];

    /// <summary>
    /// Villes d'Unys communes aux quatre jeux (Vaguelone à part : son nom change de côté en Noir 2 / Blanc 2, le Mont
    /// Renenvers arrivant à sa gauche). Le centre d'une ville est sa place du jeu, arrondie pour que les routes passent par
    /// son milieu ; Rotombourg, où l'on ne va qu'en train, n'a pas de route.
    /// </summary>
    private static readonly CompletionMapZone[] UnovaTowns =
    [
        Town(Renouet, 28.5, 19.25, 1, Side.Right),
        Town("Arabelle", 28.5, 16.75, 1, Side.Right),
        Town(Ogoesse, 28.5, 14.25, 1, Side.Right),
        Town(Maillard, 25, 14.25, 1, Side.Above),
        Town(Volucite, 16, 15.75, 1.3, Side.Below),
        Town(Meanville, 16, 11, 1.3, Side.Above),
        Town(PortYoneuve, 9, 11, 1.3, Side.Below),
        Town(Parsemille, 4.5, 8, 1, Side.Left),
        Town(Flocombe, 9, 5, 1, Side.Above),
        Town(Janusia, 16, 5, 1.3, Side.Below),
        Town(Ligue, 21, 1.5, 1, Side.Above),
        Town(Entrelasque, 23, 5, 1, Side.Below),
        Town("Rotombourg", 0.5, 3.25, 1, Side.Below, Start),
    ];

    /// <summary>
    /// Donjons et bâtiments des routes d'Unys communs aux quatre jeux (pastilles, dessinées après les villes) ; la Baie
    /// Vaguelone, sans route, dans la mer.
    /// </summary>
    private static readonly CompletionMapZone[] UnovaSpots =
    [
        Spot("Veine Souterraine", 26.55, 14.75, Side.Below) with { LabelY = 15.62 }, // sous les carrés de Maillard et d'Ogoesse
        Spot(DesertDelassant, 16.5, 14.8, Side.Left),
        Spot("Grotte Électrolithe", 5, 10.1, Side.Right),
        Spot(GrotteParsemille, 7.9, 11.5, Side.Below, End),
        Spot("Tour des Cieux", 6, 5.5, Side.Above),
        Spot("Tourbière Flocombe", 11.1, 5.5, Side.Below, Start),
        Spot("Centre Commercial", 15, 5.5, Side.Below, End),
        Spot("Autel Abondance", 25.3, 11.5, Side.Below, Start),
        Spot("Bois des Illusions", 18.25, 10.05, Side.Above),
        Spot("Labo P2", 27.9, 19.75, Side.Below, End),
        Spot(BaieVaguelone, 30.6, 9.6, Side.Below, End),
    ];

    /// <summary>
    /// Lieux d'Unys de Noir et Blanc, avec la ville de la version (<paramref name="blackOrWhite"/> : Ville Noire ou Forêt
    /// Blanche, au même carré) : la Route 10 de Janusia à la Ligue, la Route 13 et sa branche vers la Grotte Cyclopéenne ;
    /// le Mont Foré sur la Route 7, contre Flocombe ; l'Antre d'Entraînement sur la Route 9 ; l'Île Liberté dans la mer.
    /// </summary>
    private static CompletionMapZone[] BlackWhiteZones(string blackOrWhite) =>
    [
        .. UnovaRoutes,
        Route(10, V(16, 1.5 + Band, 4.85), H(16 + Band, 21, 1.5)),
        Route(13, H(24, 27.5 + E, 5), V(27.5, 5 + Band, 8), V(25, 3.39, 5 + Band)), // la Grotte Cyclopéenne au bout de sa branche
        .. UnovaTowns,
        Town(Vaguelone, 27.5, 8, 1, Side.Left),
        Town(blackOrWhite, 23, 11, 1, Side.Below),
        .. UnovaSpots,
        Spot(MontFore, 8.3, 5.5, Side.Below, End),
        Spot("Antre d'Entraînement", 14.1, 5.5, Side.Above, End),
        Spot(RouteVictoire, 20.3, 2, Side.Below, End),
        Spot(GrotteCyclopeenne, 25.5, 3.75, Side.Above),
        Spot("Île Liberté", 9.25, 18.1, Side.Below), // dans la mer
    ];

    /// <summary>
    /// Lieux d'Unys de Noir 2 et Blanc 2, avec la ville de la version (<paramref name="blackOrWhite"/>) : plus de Route 10,
    /// la Ligue par les Routes 22 et 23 depuis Papeloa (Grotte Cyclopéenne sur la 22, Route Victoire sur la 23) ; au
    /// sud-ouest, Pavonnay, Amaillide et Ondes-sur-Mer (Routes 19 et 20, reliées au reste par le bateau, pas dessiné) ;
    /// Arpentières, au bout du Mont Renenvers (un chemin depuis Vaguelone, le Manoir de l'Étrange à son pied) ; l'Aquatube,
    /// un chemin de Vaguelone à Papeloa, et le Chenal 21 jusqu'à la Grotte Littorale ; la Route Bardane, un chemin de Port
    /// Yoneuve à Flocombe, le Mont Foré dessus. Sans route : le Chemin Enfoui (du PWT aux Égouts de Volucité), la Frégate
    /// Plasma à sa place du jeu, la Réserve Naturelle (on n'y va qu'en volant ; choix de l'utilisateur : un îlot).
    /// </summary>
    private static CompletionMapZone[] Black2White2Zones(string blackOrWhite) =>
    [
        .. UnovaRoutes,
        Route(13, H(24, 27.5 + E, 5), V(27.5, 5 + Band, 8)),
        Route(19, V(1.5, 15.5 + Band, 18.75), H(1.5 + Band, 4, 15.5)),
        Route(20, H(5, 7.85, 15.5)),
        Sea(21, V(29, 5, 7)) with { LabelY = 5.6 }, // la Grotte Littorale au bout
        Route(22, H(24 + Band, 29, 4)) with { LabelX = 27.6 }, // la Grotte Cyclopéenne à gauche
        Route(23, H(22, 24 + E, 1.5), V(24, 1.5 + Band, 4 + Band - Gap)) with { LabelX = 24 }, // la Route Victoire à gauche
        Trail(RouteBardane, V(9, 6, 10.85)),
        Trail("Mont Renenvers", H(24, 27.5, 8)),
        Trail("Aquatube", H(28.5, 30.5 + E, 8), V(30.5, 4 + Band, 8 + E), H(30, 30.5 + Band, 4)),
        .. UnovaTowns,
        Town(Vaguelone, 27.5, 8, 1, Side.BelowLeft), // le Mont Renenvers à gauche, l'Aquatube à droite
        Town("Pavonnay", 1.5, 18.75, 1, Side.Right),
        Town(Amaillide, 4, 15.5, 1, Side.Above),
        Town(OndesSurMer, 8, 15.5, 1.3, Side.Below),
        Town("Arpentières", 23, 8, 1, Side.Left),
        Town("Papeloa", 29, 4, 1, Side.Above),
        Town(blackOrWhite, 23, 11, 1, Side.Below),
        .. UnovaSpots,
        Spot(MontFore, 9.5, 6.9, Side.Right),
        Spot(RouteVictoire, 22.75, 2, Side.Below, Start),
        Spot(GrotteCyclopeenne, 26, 4.5, Side.Above),
        Spot("Grotte Littorale", 29.5, 6.6, Side.Left),
        Spot("Manoir de l'Étrange", 25.4, 8.5, Side.Above) with { LabelY = 7.55 }, // au-dessus des carrés d'Arpentières et de Vaguelone
        Spot("Chemin Enfoui", 13.1, 14.75, Side.Below),
        Spot("Frégate Plasma", 27.75, 18.875, Side.Above, End),
        Spot("Réserve Naturelle", 12.5, 19.8, Side.Above), // dans la mer
    ];

    /// <summary>
    /// Lieux des tables d'Unys rangés dans un autre, communs aux quatre jeux : les bâtiments et donjons des villes dans leur
    /// ville (les Vestiges du Rêve à Ogoesse, le Music-Hall et le Métro de Combat à Méanville, la Tour Dragospire à
    /// Flocombe, le Palais de N à la Ligue), le Château Enfoui dans le Désert Délassant, l'Espace Guide dans la Grotte
    /// Parsemille, les Ruines des Abysses dans la Baie Vaguelone.
    /// </summary>
    private static (string Zone, string Parent)[] UnovaInside() =>
    [
        ("Vestiges du Rêve", Ogoesse),
        ("Music-Hall", Meanville),
        ("Métro de Combat", Meanville),
        ("Tour Dragospire", Flocombe),
        ("Palais de N", Ligue),
        ("Château Enfoui", DesertDelassant),
        ("Espace Guide", GrotteParsemille),
        ("Ruines des Abysses", BaieVaguelone),
    ];

    /// <summary>
    /// Unys de Noire : la carte du jeu (même dessin pour Noir et Blanc, choix de l'utilisateur : une carte, deux versions),
    /// montrée en entier (32 × 21 cases), avec Ville Noire. Dans un lieu, en plus des lieux communs
    /// (<see cref="UnovaInside"/>) : le Hangar Frigorifique à Port Yoneuve, le Château de N à la Ligue, Boréas et Fulguris
    /// errants (« Unys ») sur la Route 7, où on les lâche.
    /// </summary>
    public static readonly CompletionMap Unova = new("Unys", 0, 0, 32, 21, UnovaLand, BlackWhiteZones(VilleNoire),
        [.. UnovaInside(), ("Hangar Frigorifique", PortYoneuve), ("Château de N", Ligue), ("Unys", "Route 7")]);

    /// <summary>Unys de Blanche : le même dessin que <see cref="Unova"/>, la Forêt Blanche à la place de Ville Noire.</summary>
    public static readonly CompletionMap WhiteUnova = Unova with { Zones = BlackWhiteZones(ForetBlanche) };

    /// <summary>
    /// Contour d'Unys de Noir 2 et Blanc 2 : le fond peint de la carte du jeu, lu dans la ROM de Blanche 2 de l'utilisateur
    /// par <c>outils/completion_bw_carte.py</c> (celui de Noir / Blanc, changé au sud-ouest et à l'est), même traitement que
    /// <see cref="UnovaLand"/>.
    /// </summary>
    private static readonly string[] Unova2Land =
    [
        // Généré par outils/completion_bw_carte.py : Unys, puis les îlots.
        "M -0.875 -1 L -1 22 L 1.875 22 L 1.875 21.062 L 1.969 20.805 L 2.062 20.703 L 2.188 20.672 L 2.305 " +
        "20.648 L 2.414 20.633 L 2.516 20.625 L 2.609 20.625 L 2.68 20.711 L 2.727 20.883 L 2.75 21.227 L " +
        "2.75 22 L 3.875 22 L 3.805 20.734 L 3.805 20.141 L 3.852 19.797 L 3.938 19.562 L 4.062 19.438 L " +
        "4.203 19.328 L 4.359 19.234 L 4.531 19.156 L 4.719 19.094 L 4.898 19.008 L 5.07 18.898 L 5.234 " +
        "18.766 L 5.391 18.609 L 5.516 18.445 L 5.609 18.273 L 5.672 18.094 L 5.703 17.906 L 5.75 17.766 L " +
        "5.812 17.672 L 5.891 17.625 L 5.984 17.625 L 6.055 17.641 L 6.102 17.672 L 6.125 17.719 L 6.125 " +
        "17.781 L 6.141 17.836 L 6.172 17.883 L 6.219 17.922 L 6.281 17.953 L 6.359 17.977 L 6.453 17.992 L " +
        "6.562 18 L 6.688 18 L 6.797 17.984 L 6.891 17.953 L 6.969 17.906 L 7.031 17.844 L 7.148 17.797 L " +
        "7.32 17.766 L 7.547 17.75 L 7.828 17.75 L 8.078 17.734 L 8.297 17.703 L 8.484 17.656 L 8.641 17.594 " +
        "L 8.789 17.453 L 8.93 17.234 L 9.062 16.938 L 9.188 16.562 L 9.312 16.266 L 9.438 16.047 L 9.562 " +
        "15.906 L 9.688 15.844 L 9.805 15.766 L 9.914 15.672 L 10.016 15.562 L 10.109 15.438 L 10.227 15.328 " +
        "L 10.367 15.234 L 10.531 15.156 L 10.719 15.094 L 10.883 15.016 L 11.023 14.922 L 11.141 14.812 L " +
        "11.234 14.688 L 11.305 14.539 L 11.352 14.367 L 11.375 14.172 L 11.375 13.953 L 11.359 13.773 L " +
        "11.328 13.633 L 11.281 13.531 L 11.219 13.469 L 11.156 13.328 L 11.094 13.109 L 11.031 12.812 L " +
        "10.969 12.438 L 10.961 12.141 L 11.008 11.922 L 11.109 11.781 L 11.266 11.719 L 11.406 11.641 L " +
        "11.531 11.547 L 11.641 11.438 L 11.734 11.312 L 11.805 11.188 L 11.852 11.062 L 11.875 10.938 L " +
        "11.875 10.812 L 11.852 10.688 L 11.805 10.562 L 11.734 10.438 L 11.641 10.312 L 11.57 10.195 L " +
        "11.523 10.086 L 11.5 9.984 L 11.5 9.891 L 11.547 9.758 L 11.641 9.586 L 11.781 9.375 L 11.969 9.125 " +
        "L 12.094 8.875 L 12.156 8.625 L 12.156 8.375 L 12.094 8.125 L 12.094 7.898 L 12.156 7.695 L 12.281 " +
        "7.516 L 12.469 7.359 L 12.609 7.227 L 12.703 7.117 L 12.75 7.031 L 12.75 6.969 L 12.773 6.898 L " +
        "12.82 6.82 L 12.891 6.734 L 12.984 6.641 L 13.055 6.531 L 13.102 6.406 L 13.125 6.266 L 13.125 6.109 " +
        "L 13.094 5.945 L 13.031 5.773 L 12.938 5.594 L 12.812 5.406 L 12.719 5.227 L 12.656 5.055 L 12.625 " +
        "4.891 L 12.625 4.734 L 12.594 4.562 L 12.531 4.375 L 12.438 4.172 L 12.312 3.953 L 12.234 3.688 L " +
        "12.203 3.375 L 12.219 3.016 L 12.281 2.609 L 12.281 2.242 L 12.219 1.914 L 12.094 1.625 L 11.906 " +
        "1.375 L 11.766 1.062 L 11.672 0.688 L 11.625 0.125 L 11.625 -1 Z",
        "M 12.25 -1 L 12.18 -0.156 L 12.195 0.305 L 12.273 0.664 L 12.406 1.016 L 12.594 1.359 L 12.727 1.734 " +
        "L 12.805 2.141 L 12.828 2.578 L 12.797 3.047 L 12.805 3.43 L 12.852 3.727 L 12.938 3.938 L 13.062 " +
        "4.062 L 13.156 4.188 L 13.219 4.312 L 13.25 4.438 L 13.25 4.562 L 13.305 4.742 L 13.414 4.977 L " +
        "13.578 5.266 L 13.797 5.609 L 13.961 5.898 L 14.07 6.133 L 14.125 6.312 L 14.125 6.438 L 14.109 " +
        "6.539 L 14.078 6.617 L 14.031 6.672 L 13.969 6.703 L 13.922 6.797 L 13.891 6.953 L 13.875 7.172 L " +
        "13.875 7.453 L 13.859 7.664 L 13.828 7.805 L 13.781 7.875 L 13.719 7.875 L 13.625 7.938 L 13.5 8.062 " +
        "L 13.344 8.25 L 13.156 8.5 L 13.023 8.781 L 12.945 9.094 L 12.922 9.438 L 12.953 9.812 L 12.961 " +
        "10.109 L 12.945 10.328 L 12.906 10.469 L 12.844 10.531 L 12.805 10.641 L 12.789 10.797 L 12.797 11 L " +
        "12.828 11.25 L 12.891 11.477 L 12.984 11.68 L 13.109 11.859 L 13.266 12.016 L 13.383 12.148 L 13.461 " +
        "12.258 L 13.5 12.344 L 13.5 12.406 L 13.531 12.469 L 13.594 12.531 L 13.688 12.594 L 13.812 12.656 L " +
        "13.906 12.734 L 13.969 12.828 L 14 12.938 L 14 13.062 L 13.977 13.18 L 13.93 13.289 L 13.859 13.391 " +
        "L 13.766 13.484 L 13.695 13.742 L 13.648 14.164 L 13.625 14.75 L 13.625 15.5 L 13.641 16.078 L " +
        "13.672 16.484 L 13.719 16.719 L 13.781 16.781 L 13.828 16.883 L 13.859 17.023 L 13.875 17.203 L " +
        "13.875 17.422 L 13.891 17.602 L 13.922 17.742 L 13.969 17.844 L 14.031 17.906 L 14.078 18.016 L " +
        "14.109 18.172 L 14.125 18.375 L 14.125 18.625 L 14.148 18.828 L 14.195 18.984 L 14.266 19.094 L " +
        "14.359 19.156 L 14.453 19.164 L 14.547 19.117 L 14.641 19.016 L 14.734 18.859 L 14.828 18.742 L " +
        "14.922 18.664 L 15.016 18.625 L 15.109 18.625 L 15.18 18.711 L 15.227 18.883 L 15.25 19.141 L 15.25 " +
        "19.484 L 15.266 19.758 L 15.297 19.961 L 15.344 20.094 L 15.406 20.156 L 15.477 20.188 L 15.555 " +
        "20.188 L 15.641 20.156 L 15.734 20.094 L 15.805 19.984 L 15.852 19.828 L 15.875 19.625 L 15.875 " +
        "19.375 L 15.898 19.188 L 15.945 19.062 L 16.016 19 L 16.109 19 L 16.188 19.07 L 16.25 19.211 L " +
        "16.297 19.422 L 16.328 19.703 L 16.375 19.938 L 16.438 20.125 L 16.516 20.266 L 16.609 20.359 L " +
        "16.711 20.422 L 16.82 20.453 L 16.938 20.453 L 17.062 20.422 L 17.164 20.344 L 17.242 20.219 L " +
        "17.297 20.047 L 17.328 19.828 L 17.367 19.648 L 17.414 19.508 L 17.469 19.406 L 17.531 19.344 L " +
        "17.594 19.305 L 17.656 19.289 L 17.719 19.297 L 17.781 19.328 L 17.859 19.383 L 17.953 19.461 L " +
        "18.062 19.562 L 18.188 19.688 L 18.297 19.766 L 18.391 19.797 L 18.469 19.781 L 18.531 19.719 L " +
        "18.578 19.617 L 18.609 19.477 L 18.625 19.297 L 18.625 19.078 L 18.656 18.883 L 18.719 18.711 L " +
        "18.812 18.562 L 18.938 18.438 L 19.109 18.344 L 19.328 18.281 L 19.594 18.25 L 19.906 18.25 L 20.141 " +
        "18.234 L 20.297 18.203 L 20.375 18.156 L 20.375 18.094 L 20.352 18.031 L 20.305 17.969 L 20.234 " +
        "17.906 L 20.141 17.844 L 20.07 17.766 L 20.023 17.672 L 20 17.562 L 20 17.438 L 20.016 17.336 L " +
        "20.047 17.258 L 20.094 17.203 L 20.156 17.172 L 20.219 17.102 L 20.281 16.992 L 20.344 16.844 L " +
        "20.406 16.656 L 20.469 16.508 L 20.531 16.398 L 20.594 16.328 L 20.656 16.297 L 20.734 16.211 L " +
        "20.828 16.07 L 20.938 15.875 L 21.062 15.625 L 21.148 15.297 L 21.195 14.891 L 21.203 14.406 L " +
        "21.172 13.844 L 21.102 13.398 L 20.992 13.07 L 20.844 12.859 L 20.656 12.766 L 20.516 12.664 L " +
        "20.422 12.555 L 20.375 12.438 L 20.375 12.312 L 20.398 12.203 L 20.445 12.109 L 20.516 12.031 L " +
        "20.609 11.969 L 20.68 11.883 L 20.727 11.773 L 20.75 11.641 L 20.75 11.484 L 20.734 11.297 L 20.703 " +
        "11.078 L 20.656 10.828 L 20.594 10.547 L 20.516 10.305 L 20.422 10.102 L 20.312 9.938 L 20.188 9.812 " +
        "L 20.102 9.594 L 20.055 9.281 L 20.047 8.875 L 20.078 8.375 L 20.086 7.984 L 20.07 7.703 L 20.031 " +
        "7.531 L 19.969 7.469 L 19.922 7.398 L 19.891 7.32 L 19.875 7.234 L 19.875 7.141 L 19.891 7.055 L " +
        "19.922 6.977 L 19.969 6.906 L 20.031 6.844 L 20.078 6.766 L 20.109 6.672 L 20.125 6.562 L 20.125 " +
        "6.438 L 20.062 6.297 L 19.938 6.141 L 19.75 5.969 L 19.5 5.781 L 19.258 5.625 L 19.023 5.5 L 18.797 " +
        "5.406 L 18.578 5.344 L 18.391 5.25 L 18.234 5.125 L 18.109 4.969 L 18.016 4.781 L 17.93 4.633 L " +
        "17.852 4.523 L 17.781 4.453 L 17.719 4.422 L 17.672 4.062 L 17.641 3.375 L 17.625 2.023 L 17.625 -1 " +
        "Z",
        "M 18.375 -1 L 18.375 -0.086 L 18.352 0.359 L 18.305 0.641 L 18.234 0.859 L 18.141 1.016 L 18.078 " +
        "1.305 L 18.047 1.727 L 18.047 2.281 L 18.078 2.969 L 18.141 3.531 L 18.234 3.969 L 18.359 4.281 L " +
        "18.516 4.469 L 18.695 4.633 L 18.898 4.773 L 19.125 4.891 L 19.375 4.984 L 19.594 5.086 L 19.781 " +
        "5.195 L 19.938 5.312 L 20.062 5.438 L 20.219 5.547 L 20.406 5.641 L 20.625 5.719 L 20.875 5.781 L " +
        "21.055 5.898 L 21.164 6.07 L 21.203 6.297 L 21.172 6.578 L 21.172 6.828 L 21.203 7.047 L 21.266 " +
        "7.234 L 21.359 7.391 L 21.43 7.57 L 21.477 7.773 L 21.5 8 L 21.5 8.25 L 21.477 8.477 L 21.43 8.68 L " +
        "21.359 8.859 L 21.266 9.016 L 21.195 9.211 L 21.148 9.445 L 21.125 9.719 L 21.125 10.031 L 21.141 " +
        "10.305 L 21.172 10.539 L 21.219 10.734 L 21.281 10.891 L 21.398 11.07 L 21.57 11.273 L 21.797 11.5 L " +
        "22.078 11.75 L 22.305 11.984 L 22.477 12.203 L 22.594 12.406 L 22.656 12.594 L 22.727 12.758 L " +
        "22.805 12.898 L 22.891 13.016 L 22.984 13.109 L 23.086 13.188 L 23.195 13.25 L 23.312 13.297 L " +
        "23.438 13.328 L 23.555 13.383 L 23.664 13.461 L 23.766 13.562 L 23.859 13.688 L 23.922 13.812 L " +
        "23.953 13.938 L 23.953 14.062 L 23.922 14.188 L 23.859 14.32 L 23.766 14.461 L 23.641 14.609 L " +
        "23.484 14.766 L 23.367 14.945 L 23.289 15.148 L 23.25 15.375 L 23.25 15.625 L 23.273 15.844 L 23.32 " +
        "16.031 L 23.391 16.188 L 23.484 16.312 L 23.562 16.461 L 23.625 16.633 L 23.672 16.828 L 23.703 " +
        "17.047 L 23.781 17.258 L 23.906 17.461 L 24.078 17.656 L 24.297 17.844 L 24.547 17.977 L 24.828 " +
        "18.055 L 25.141 18.078 L 25.484 18.047 L 25.844 18.055 L 26.219 18.102 L 26.609 18.188 L 27.016 " +
        "18.312 L 27.359 18.445 L 27.641 18.586 L 27.859 18.734 L 28.016 18.891 L 28.133 19.102 L 28.211 " +
        "19.367 L 28.25 19.688 L 28.25 20.062 L 28.266 20.352 L 28.297 20.555 L 28.344 20.672 L 28.406 20.703 " +
        "L 28.453 20.805 L 28.5 21.062 L 28.5 22 L 29.125 22 L 29.125 21.062 L 29.195 20.828 L 29.266 20.75 L " +
        "29.359 20.75 L 29.445 20.734 L 29.523 20.703 L 29.594 20.656 L 29.656 20.594 L 29.703 20.516 L " +
        "29.734 20.422 L 29.75 20.312 L 29.75 20.188 L 29.766 20.094 L 29.797 20.031 L 29.844 20 L 29.906 20 " +
        "L 29.977 19.969 L 30.055 19.906 L 30.141 19.812 L 30.234 19.688 L 30.297 19.516 L 30.328 19.297 L " +
        "30.328 19.031 L 30.297 18.719 L 30.289 18.445 L 30.305 18.211 L 30.344 18.016 L 30.406 17.859 L " +
        "30.484 17.727 L 30.578 17.617 L 30.688 17.531 L 30.812 17.469 L 30.922 17.398 L 31.016 17.32 L " +
        "31.094 17.234 L 31.156 17.141 L 31.203 16.992 L 31.234 16.789 L 31.25 16.531 L 31.25 16.219 L 31.227 " +
        "15.945 L 31.18 15.711 L 31.109 15.516 L 31.016 15.359 L 30.945 15.203 L 30.898 15.047 L 30.875 " +
        "14.891 L 30.875 14.734 L 30.859 14.602 L 30.828 14.492 L 30.781 14.406 L 30.719 14.344 L 30.625 " +
        "14.297 L 30.5 14.266 L 30.344 14.25 L 30.156 14.25 L 30 14.227 L 29.875 14.18 L 29.781 14.109 L " +
        "29.719 14.016 L 29.625 13.953 L 29.5 13.922 L 29.344 13.922 L 29.156 13.953 L 29.016 13.961 L 28.922 " +
        "13.945 L 28.875 13.906 L 28.875 13.844 L 28.836 13.766 L 28.758 13.672 L 28.641 13.562 L 28.484 " +
        "13.438 L 28.336 13.273 L 28.195 13.07 L 28.062 12.828 L 27.938 12.547 L 27.828 12.328 L 27.734 " +
        "12.172 L 27.656 12.078 L 27.594 12.047 L 27.547 11.992 L 27.516 11.914 L 27.5 11.812 L 27.5 11.688 L " +
        "27.523 11.578 L 27.57 11.484 L 27.641 11.406 L 27.734 11.344 L 27.828 11.211 L 27.922 11.008 L " +
        "28.016 10.734 L 28.109 10.391 L 28.195 10.117 L 28.273 9.914 L 28.344 9.781 L 28.406 9.719 L 28.484 " +
        "9.453 L 28.578 8.984 L 28.688 8.312 L 28.812 7.438 L 28.922 6.75 L 29.016 6.25 L 29.094 5.938 L " +
        "29.156 5.812 L 29.227 5.703 L 29.305 5.609 L 29.391 5.531 L 29.484 5.469 L 29.562 5.391 L 29.625 " +
        "5.297 L 29.672 5.188 L 29.703 5.062 L 29.773 4.93 L 29.883 4.789 L 30.031 4.641 L 30.219 4.484 L " +
        "30.383 4.305 L 30.523 4.102 L 30.641 3.875 L 30.734 3.625 L 30.852 3.398 L 30.992 3.195 L 31.156 " +
        "3.016 L 31.344 2.859 L 31.492 2.711 L 31.602 2.57 L 31.672 2.438 L 31.703 2.312 L 31.805 2.219 L " +
        "32.062 2.125 L 33 2.125 L 33 -1 Z",
        "M 9.219 18.219 L 9.156 18.18 L 9.094 18.164 L 9.031 18.172 L 8.969 18.203 L 8.922 18.266 L 8.891 " +
        "18.359 L 8.875 18.484 L 8.875 18.641 L 8.891 18.766 L 8.922 18.859 L 8.969 18.922 L 9.031 18.953 L " +
        "9.094 18.969 L 9.156 18.969 L 9.219 18.953 L 9.281 18.922 L 9.328 18.867 L 9.359 18.789 L 9.375 " +
        "18.688 L 9.375 18.562 L 9.359 18.453 L 9.328 18.359 L 9.281 18.281 Z",
    ];

    /// <summary>
    /// Unys de Noire 2 : la carte du jeu de Noir 2 / Blanc 2 (<see cref="Unova2Land"/>), même nom que celle de Noir et
    /// Blanc (« Unys »), avec Ville Noire. Dans un lieu, en plus des lieux communs (<see cref="UnovaInside"/>) : le port et la
    /// Z.I. à Ondes-sur-Mer, le Ranch à Amaillide, le Quai Prime et les Égouts à Volucité, le PWT à Port Yoneuve, les Ruines
    /// Enfouies dans la Route Bardane, le Bureau d'Étude des Saisons dans la Route 6, la Porte de Pont dans le Pont Sagiciel.
    /// Les médailles (lieu « Médailles ») ne sont sur aucune carte (choix de l'utilisateur) : comme le Pokédex, elles ne
    /// comptent que dans « Toute la partie ».
    /// </summary>
    public static readonly CompletionMap Unova2 = new("Unys", 0, 0, 32, 21, Unova2Land, Black2White2Zones(VilleNoire),
        [
            .. UnovaInside(),
            ("Ondes-sur-Mer (port)", OndesSurMer),
            ("Z.I. d'Ondes-sur-Mer", OndesSurMer),
            ("Ranch d'Amaillide", Amaillide),
            ("Volucité (Quai Prime)", Volucite),
            ("Égouts de Volucité", Volucite),
            ("PWT", PortYoneuve),
            ("Ruines Enfouies", RouteBardane),
            ("Route 6 (Bureau d'Étude des Saisons)", "Route 6"),
            ("Porte de Pont", PontSagiciel),
        ]);

    /// <summary>Unys de Blanche 2 : le même dessin que <see cref="Unova2"/>, la Forêt Blanche à la place de Ville Noire.</summary>
    public static readonly CompletionMap WhiteUnova2 = Unova2 with { Zones = Black2White2Zones(ForetBlanche) };

    private const string Neuvartault = "Neuvartault", Illumis = "Illumis", FortVanitas = "Fort-Vanitas";
    private const string Relifac = "Relifac-le-Haut", RocheSurGliffe = "Roche-sur-Gliffe", Yantreizh = "Yantreizh";
    private const string PortTemperes = "Port Tempères", Romant = "Romant-sous-Bois", Flusselles = "Flusselles";
    private const string Auffrac = "Auffrac-les-Congères", Batisques = "Batisques", VillagePokemon = "Village Pokémon";

    /// <summary>
    /// Contour de Kalos de X et Y : le fond de la carte du jeu (320 × 210 pixels, cases de 10 pixels), lu dans la ROM de X
    /// de l'utilisateur par <c>outils/completion_xy_carte.py</c> (pas de désassemblage pour X / Y) ; côte lissée comme celle
    /// d'Unys, sans rivières (la carte du jeu n'a que des ruisseaux d'un pixel).
    /// </summary>
    private static readonly string[] KalosLand =
    [
        // Généré par outils/completion_xy_carte.py : Kalos, puis l'île du sud-est.
        "M 15.7 -0.8 L 15.644 -0.125 L 15.6 0.212 L 15.55 0.438 L 15.488 0.625 L 15.412 0.775 L 15.344 0.894 " +
        "L 15.281 0.981 L 15.225 1.038 L 15.175 1.062 L 15.131 1.106 L 15.094 1.169 L 15.062 1.25 L 15.037 " +
        "1.35 L 14.969 1.462 L 14.856 1.587 L 14.7 1.725 L 14.5 1.875 L 14.35 2.013 L 14.25 2.138 L 14.2 2.25 " +
        "L 14.2 2.35 L 14.238 2.462 L 14.312 2.587 L 14.425 2.725 L 14.575 2.875 L 14.681 3.025 L 14.744 " +
        "3.175 L 14.762 3.325 L 14.738 3.475 L 14.656 3.619 L 14.519 3.756 L 14.325 3.888 L 14.075 4.013 L " +
        "13.863 4.106 L 13.688 4.169 L 13.55 4.2 L 13.45 4.2 L 13.363 4.213 L 13.287 4.237 L 13.225 4.275 L " +
        "13.175 4.325 L 13.1 4.362 L 13 4.388 L 12.875 4.4 L 12.725 4.4 L 12.55 4.431 L 12.35 4.494 L 12.125 " +
        "4.588 L 11.875 4.713 L 11.669 4.831 L 11.506 4.944 L 11.387 5.05 L 11.312 5.15 L 11.244 5.281 L " +
        "11.181 5.444 L 11.125 5.638 L 11.075 5.862 L 11.05 6.044 L 11.05 6.181 L 11.075 6.275 L 11.125 6.325 " +
        "L 11.2 6.369 L 11.3 6.406 L 11.425 6.438 L 11.575 6.463 L 11.731 6.519 L 11.894 6.606 L 12.062 6.725 " +
        "L 12.238 6.875 L 12.363 7.062 L 12.438 7.287 L 12.463 7.55 L 12.438 7.85 L 12.394 8.075 L 12.331 " +
        "8.225 L 12.25 8.3 L 12.15 8.3 L 12.031 8.256 L 11.894 8.169 L 11.738 8.037 L 11.562 7.862 L 11.394 " +
        "7.731 L 11.231 7.644 L 11.075 7.6 L 10.925 7.6 L 10.794 7.581 L 10.681 7.544 L 10.588 7.487 L 10.512 " +
        "7.412 L 10.412 7.344 L 10.287 7.281 L 10.137 7.225 L 9.963 7.175 L 9.825 7.119 L 9.725 7.056 L 9.662 " +
        "6.987 L 9.637 6.912 L 9.6 6.844 L 9.55 6.781 L 9.488 6.725 L 9.412 6.675 L 9.331 6.65 L 9.244 6.65 L " +
        "9.15 6.675 L 9.05 6.725 L 8.938 6.763 L 8.812 6.787 L 8.675 6.8 L 8.525 6.8 L 8.4 6.794 L 8.3 6.781 " +
        "L 8.225 6.763 L 8.175 6.737 L 8.125 6.681 L 8.075 6.594 L 8.025 6.475 L 7.975 6.325 L 7.881 6.213 L " +
        "7.744 6.138 L 7.562 6.1 L 7.338 6.1 L 7.138 6.062 L 6.963 5.987 L 6.812 5.875 L 6.688 5.725 L 6.569 " +
        "5.6 L 6.456 5.5 L 6.35 5.425 L 6.25 5.375 L 6.131 5.338 L 5.994 5.312 L 5.838 5.3 L 5.662 5.3 L " +
        "5.506 5.312 L 5.369 5.338 L 5.25 5.375 L 5.15 5.425 L 5.062 5.531 L 4.987 5.694 L 4.925 5.912 L " +
        "4.875 6.188 L 4.862 6.4 L 4.888 6.55 L 4.95 6.638 L 5.05 6.662 L 5.15 6.669 L 5.25 6.656 L 5.35 " +
        "6.625 L 5.45 6.575 L 5.581 6.544 L 5.744 6.531 L 5.938 6.537 L 6.162 6.562 L 6.35 6.594 L 6.5 6.631 " +
        "L 6.612 6.675 L 6.688 6.725 L 6.744 6.781 L 6.781 6.844 L 6.8 6.912 L 6.8 6.987 L 6.769 7.056 L " +
        "6.706 7.119 L 6.612 7.175 L 6.487 7.225 L 6.394 7.312 L 6.331 7.438 L 6.3 7.6 L 6.3 7.8 L 6.287 " +
        "7.963 L 6.263 8.088 L 6.225 8.175 L 6.175 8.225 L 6.106 8.269 L 6.019 8.306 L 5.912 8.338 L 5.787 " +
        "8.363 L 5.669 8.4 L 5.556 8.45 L 5.45 8.512 L 5.35 8.588 L 5.244 8.644 L 5.131 8.681 L 5.013 8.7 L " +
        "4.888 8.7 L 4.713 8.613 L 4.487 8.438 L 4.213 8.175 L 3.888 7.825 L 3.625 7.556 L 3.425 7.369 L " +
        "3.288 7.263 L 3.212 7.237 L 3.138 7.231 L 3.062 7.244 L 2.987 7.275 L 2.913 7.325 L 2.85 7.381 L 2.8 " +
        "7.444 L 2.763 7.513 L 2.737 7.588 L 2.681 7.65 L 2.594 7.7 L 2.475 7.737 L 2.325 7.763 L 2.15 7.812 " +
        "L 1.95 7.888 L 1.725 7.987 L 1.475 8.113 L 1.262 8.231 L 1.087 8.344 L 0.95 8.45 L 0.85 8.55 L 0.775 " +
        "8.65 L 0.725 8.75 L 0.7 8.85 L 0.7 8.95 L 0.713 9.037 L 0.738 9.113 L 0.775 9.175 L 0.825 9.225 L " +
        "0.856 9.3 L 0.869 9.4 L 0.863 9.525 L 0.838 9.675 L 0.838 9.825 L 0.863 9.975 L 0.912 10.125 L 0.988 " +
        "10.275 L 1.069 10.412 L 1.156 10.537 L 1.25 10.65 L 1.35 10.75 L 1.469 10.838 L 1.606 10.912 L 1.762 " +
        "10.975 L 1.938 11.025 L 2.119 11.012 L 2.306 10.938 L 2.5 10.8 L 2.7 10.6 L 2.844 10.419 L 2.931 " +
        "10.256 L 2.962 10.113 L 2.938 9.988 L 2.888 9.863 L 2.812 9.738 L 2.712 9.613 L 2.587 9.488 L 2.5 " +
        "9.369 L 2.45 9.256 L 2.438 9.15 L 2.462 9.05 L 2.519 8.944 L 2.606 8.831 L 2.725 8.713 L 2.875 8.588 " +
        "L 3.038 8.5 L 3.212 8.45 L 3.4 8.438 L 3.6 8.463 L 3.781 8.519 L 3.944 8.606 L 4.088 8.725 L 4.213 " +
        "8.875 L 4.3 9.05 L 4.35 9.25 L 4.362 9.475 L 4.338 9.725 L 4.35 9.963 L 4.4 10.188 L 4.487 10.4 L " +
        "4.612 10.6 L 4.713 10.781 L 4.787 10.944 L 4.838 11.088 L 4.862 11.213 L 4.938 11.356 L 5.062 11.519 " +
        "L 5.237 11.7 L 5.463 11.9 L 5.65 12.1 L 5.8 12.3 L 5.912 12.5 L 5.987 12.7 L 6.094 12.881 L 6.231 " +
        "13.044 L 6.4 13.188 L 6.6 13.312 L 6.781 13.469 L 6.944 13.656 L 7.088 13.875 L 7.213 14.125 L 7.306 " +
        "14.331 L 7.369 14.494 L 7.4 14.613 L 7.4 14.688 L 7.419 14.756 L 7.456 14.819 L 7.513 14.875 L 7.588 " +
        "14.925 L 7.669 14.963 L 7.756 14.988 L 7.85 15 L 7.95 15 L 8.037 15.012 L 8.113 15.037 L 8.175 " +
        "15.075 L 8.225 15.125 L 8.3 15.162 L 8.4 15.188 L 8.525 15.2 L 8.675 15.2 L 8.806 15.219 L 8.919 " +
        "15.256 L 9.012 15.312 L 9.088 15.387 L 9.131 15.469 L 9.144 15.556 L 9.125 15.65 L 9.075 15.75 L " +
        "9.006 15.831 L 8.919 15.894 L 8.812 15.938 L 8.688 15.963 L 8.588 16.05 L 8.512 16.2 L 8.463 16.413 " +
        "L 8.438 16.688 L 8.369 16.981 L 8.256 17.294 L 8.1 17.625 L 7.9 17.975 L 7.756 18.288 L 7.669 18.562 " +
        "L 7.638 18.8 L 7.662 19 L 7.731 19.15 L 7.844 19.25 L 8 19.3 L 8.2 19.3 L 8.387 19.294 L 8.562 " +
        "19.281 L 8.725 19.262 L 8.875 19.238 L 9.012 19.238 L 9.137 19.262 L 9.25 19.312 L 9.35 19.387 L " +
        "9.425 19.462 L 9.475 19.538 L 9.5 19.613 L 9.5 19.688 L 9.463 19.762 L 9.387 19.837 L 9.275 19.913 L " +
        "9.125 19.988 L 9.006 20.056 L 8.919 20.119 L 8.863 20.175 L 8.838 20.225 L 8.819 20.288 L 8.806 " +
        "20.363 L 8.8 20.45 L 8.8 20.55 L 8.787 20.637 L 8.762 20.712 L 8.725 20.775 L 8.675 20.825 L 8.637 " +
        "20.919 L 8.6 21.125 L 8.6 21.8 L 32.8 21.8 L 32.8 -0.8 L 18.2 -0.8 L 18.2 -0.013 L 18.188 0.338 L " +
        "18.163 0.512 L 18.125 0.6 L 18.075 0.6 L 18.012 0.569 L 17.938 0.506 L 17.85 0.412 L 17.75 0.287 L " +
        "17.675 0.138 L 17.6 -0.125 L 17.6 -0.8 Z",
        "M 3.688 10.713 L 3.575 10.669 L 3.475 10.656 L 3.388 10.675 L 3.312 10.725 L 3.256 10.781 L 3.219 " +
        "10.844 L 3.2 10.912 L 3.2 10.988 L 3.181 11.069 L 3.144 11.156 L 3.087 11.25 L 3.013 11.35 L 2.956 " +
        "11.45 L 2.919 11.55 L 2.9 11.65 L 2.9 11.75 L 2.944 11.856 L 3.031 11.969 L 3.163 12.088 L 3.337 " +
        "12.213 L 3.494 12.306 L 3.631 12.369 L 3.75 12.4 L 3.85 12.4 L 3.938 12.35 L 4.013 12.25 L 4.075 " +
        "12.1 L 4.125 11.9 L 4.15 11.706 L 4.15 11.519 L 4.125 11.338 L 4.075 11.162 L 4.006 11.012 L 3.919 " +
        "10.887 L 3.812 10.787 Z",
    ];

    /// <summary>
    /// Lieux de Kalos, à leur place de la carte du jeu (calque de la ROM, en cases). Les routes en bandes droites (les
    /// diagonales du jeu deviennent des coudes) ; Illumis, au croisement de cinq routes, est un grand carré de 2 cases
    /// (choix de l'utilisateur) : les Routes 5 et 13 arrivent sur la moitié basse et la moitié haute de son côté gauche. La
    /// Route Victoire est un chemin sans numéro, de la jonction des Routes 21 et 22 à la Ligue (choix de l'utilisateur). La
    /// Route 7 va jusqu'à Relifac-le-Haut, la Route 8 en descend vers Roche-sur-Gliffe. Sans route : Batisques (on y va en
    /// TMV), l'Usine de Poké Balls et la Baie Azur (dans la mer).
    /// </summary>
    private static readonly CompletionMapZone[] KalosZones =
    [
        Route(1, V(20.7, 16.1, 17.5)),
        Route(2, V(20.7, 13.36, 15.1)) with { LabelY = 14.75 }, // la Forêt de Neuvartault au-dessus
        Route(3, V(20.7, 12.2, 13.2)),
        Route(4, H(16 + Band, 20.7, 11.2), V(16, 9.1, 11.2 + E)),
        Route(5, H(13.6, 14.4 + E, 11.6), V(14.4, 8.1 + Band, 11.6 + E), H(14.4 + Band, 15.5, 8.1)),
        Route(6, H(9, 12.6 + E, 8.9), V(12.6, 8.9 + Band, 11.6)), // le Palais Chaydeuvre au bout
        Route(7, H(6.25, 12.6, 11.6)),
        Route(8, V(5.1, 12.75, 15.4 + E), H(5.1 + Band, 6.7, 15.4)),
        Route(9, H(7.7, 11.9, 15.4)), // la Grotte Étincelante au bout
        Route(10, H(2.4 + Band, 4.95, 11.6), V(2.4, 10.5, 11.6 + E)),
        Route(11, V(2.4, 7.1 + Band, 9.5), H(2.4 + Band, 4.3, 7.1)),
        Route(12, H(5.3, 10.5 + Band, 7.1), V(10.5, 6.8, 7.1 + E)),
        Route(13, H(11.5, 13.5 + E, 5.8), V(13.5, 5.8 + Band, 7.1 + E), H(13.5 + Band, 15.5, 7.1)) with { LabelX = 13.35 }, // la Centrale à gauche
        Route(14, V(16, 3, 7.1)),
        Route(15, H(17, 21.5 + E, 2), V(21.5, 2 + Band, 5.8)),
        Route(16, H(17.5, 21.5 + E, 7.6), V(21.5, 6.8, 7.6 + Band)) with { LabelX = 20.6 }, // l'Hôtel Désolation à gauche
        Route(17, H(22.5, 27.6 + E, 5.8), V(27.6, 5.8 + Band, 7.5)),
        Route(18, H(28.6, 31, 7.5), V(29.3, 7.5 + Band, 9.1)),
        Route(19, V(29.3, 10.1, 11.2 + E), H(27.6, 29.3 + Band, 11.2)),
        Route(20, V(26.6, 12.2, 16.1)), // le Village Pokémon au bout
        Route(21, H(23 + E + Gap, 26.6, 11.2)),
        Route(22, H(21.7, 23 + Band - Gap, 11.2), V(21.9, 11.2 + Band, 13.25)) with { LabelX = 22.37, LabelY = 11.7 }, // la Chambre Néant au bout de sa branche
        Trail(RouteVictoire, V(23, 9.7, 11.2 + E)),
        Town("Bourg Croquis", 20.7, 17.5, 1, Side.Right),
        Town("Quarellis", 20.7, 15.1, 1, Side.Right),
        Town(Neuvartault, 20.7, 11.2, 1, Side.Above),
        Town(Illumis, 16, 7.6, 2, Side.AboveRight),
        Town(FortVanitas, 12.6, 11.6, 1, Side.Below),
        Town(Relifac, 5.1, 11.6, 1.3, Side.Above),
        Town(RocheSurGliffe, 6.7, 15.4, 1, Side.Below),
        Town("Cromlac'h", 2.4, 9.5, 1, Side.Right),
        Town(Yantreizh, 4.3, 7.1, 1, Side.Above),
        Town(PortTemperes, 10.5, 5.8, 1, Side.Above),
        Town(Romant, 16, 2, 1, Side.Left),
        Town("La Frescale", 21.5, 5.8, 1, Side.Left),
        Town(Flusselles, 27.6, 7.5, 1, Side.Left),
        Town("Mozheim", 29.3, 9.1, 1, Side.Right),
        Town(Auffrac, 26.6, 11.2, 1, Side.Above),
        Town(Ligue, 23, 8.7, 1, Side.Left), // la Route 16 au-dessus, la Route Victoire en dessous
        Town(Batisques, 23.5, 18.9, 1, Side.Right),
        Spot("Forêt de Neuvartault", 21.2, 14, Side.Left),
        Spot("Palais Chaydeuvre", 9.4, 9.4, Side.Below),
        Spot("Cave Connecterre", 7, 12.1, Side.Below, Start), // à droite du carré de Relifac-le-Haut
        Spot("Grotte Étincelante", 11.5, 15.9, Side.Below),
        Spot("Grotte Miroitante", 3.45, 7.6, Side.Below, End), // à gauche du carré de Yantreizh
        Spot("Centrale de Kalos", 12.4, 6.3, Side.Below, Start), // à droite du carré de Port Tempères
        Spot("Hôtel Désolation", 19.4, 8.1, Side.Below),
        Spot("Caverne Gelée", 23.4, 6.3, Side.Below, Start), // à droite du carré de La Frescale
        Spot("Grotte Coda", 30.6, 8, Side.Below),
        Spot(VillagePokemon, 27.1, 15.7, Side.Left),
        Spot("Chambre Néant", 22.4, 12.85, Side.Right),
        Spot("Usine de Poké Balls", 16.5, 1.1, Side.Right), // sans route
        Spot("Baie Azur", 8, 3.8, Side.Below), // dans la mer
    ];

    /// <summary>
    /// Kalos de X et Y : la carte du jeu (même dessin pour les deux versions, mêmes lieux), montrée en entier (32 × 21
    /// cases). Dans un lieu : les arènes, les bâtiments et donjons des villes dans leur ville (le labo, la gare du TMV, les
    /// Labos Lysandre et le Repaire Team Flare à Illumis ; la Tour Maîtrise à Yantreizh…), la Grotte Inconnue au Village
    /// Pokémon, le Château de Combat sur la Route 7, la Maison de Combat à Batisques. Sur aucune carte (choix de
    /// l'utilisateur ; seulement dans toute la partie) : « Kalos » (errants, distributions), les Hôtels de Kalos et le Super
    /// Training.
    /// </summary>
    public static readonly CompletionMap Kalos = new("Kalos", 0, 0, 32, 21, KalosLand, KalosZones,
        [
            ("Arène de Neuvartault", Neuvartault),
            ("Illumis (labo)", Illumis),
            ("Labo Platane", Illumis),
            ("Gare du TMV (Illumis)", Illumis),
            ("Labos Lysandre", Illumis),
            ("Repaire Team Flare", Illumis),
            ("Fort de Vanitas", FortVanitas),
            ("Arène de Relifac-le-Haut", Relifac),
            ("Porte de R. s/Gliffe", RocheSurGliffe),
            ("Arène de Yantreizh", Yantreizh),
            ("Tour Maîtrise", Yantreizh),
            ("Arène de Port Tempères", PortTemperes),
            ("Porte de P. Tempères", PortTemperes),
            ("Arène de Romant-sous-Bois", Romant),
            ("Arène de Flusselles", Flusselles),
            ("Flusselles (cadran solaire)", Flusselles),
            ("Arène d'Auffrac-les-Congères", Auffrac),
            ("Maison de Combat", Batisques),
            ("Château de Combat", "Route 7"),
            ("Grotte Inconnue", VillagePokemon),
        ]);

    private const string MyokaraRosa = "Myokara", AtollDeCombat = "Atoll de Combat";

    /// <summary>
    /// Lieux de Hoenn de Rubis Oméga et Saphir Alpha : les routes, villes et pastilles communes aux cinq jeux
    /// (<see cref="HoennRoutes"/>, <see cref="HoennTowns"/>, <see cref="HoennSpots"/>) ; en plus : la Ligue Pokémon au nord de l'île d'Éternara, la Route Victoire, un chemin sans numéro entre les deux ; le
    /// Chenal 122 dans le lac du Mont Mémoria ; Lavandia Sea sur le Chenal 108 (à la place de l'Épave), le Centre Météo sur
    /// la Route 119 ; l'Atoll de Combat sur l'île au sud-est d'Atalanopolis ; les dix lieux des mirages (on y va en volant
    /// sur Latios ou Latias) en une rangée de pastilles dans la mer, en bas à droite (choix de l'utilisateur). Rosyères et
    /// le Chenal 122 n'ont aucun objectif.
    /// </summary>
    private static readonly CompletionMapZone[] OrasHoennZones =
    [
        .. HoennRoutes,
        Trail(RouteVictoire, V(30.5, 12.7, 13.85)),
        .. HoennTowns(MyokaraRosa),
        Town(Ligue, 30.5, 11.7, 1, Side.Above),
        .. HoennSpots,
        Spot("Grotte de l'Îlot", 3.5, 16.5, Side.Right),
        Spot("Lavandia Sea", 10.2, 19.5, Side.Below),
        Spot("Centre Météo", 14.5, 6, Side.Right),
        Spot(AtollDeCombat, 26, 17.6, Side.Below), // sur son île
        Spot("Île Mirage", 24.5, 21.6, Side.Above),
        Spot("Forêt Mirage", 25.5, 21.6, Side.Above),
        Spot("Grotte Mirage", 26.5, 21.6, Side.Above),
        Spot("Mont Mirage", 27.5, 21.6, Side.Above),
        Spot("Forêt Impénétrable", 28.5, 21.6, Side.Above),
        Spot("Grotte Oubliée", 29.5, 21.6, Side.Above),
        Spot("Île de l'Arc", 30.5, 21.6, Side.Above),
        Spot("Grotte Évanescente", 31.5, 21.6, Side.Above, End),
        Spot("Gouffre Informe", 32.5, 21.6, Side.Above, End),
        Spot("Plaine sans Nom", 33.5, 21.6, Side.Above, End),
    ];

    /// <summary>
    /// Lieux de Hoenn rangés dans un autre, communs à Rubis Oméga et Saphir Alpha, puis la planque du Sentier Sinuroc
    /// (<paramref name="hideout"/> : la Planque Magma en Rubis Oméga, la Planque Aqua en Saphir Alpha).
    /// </summary>
    private static (string Zone, string Parent)[] OrasHoennInside(string hideout) =>
    [
        ("Bourg-en-Vol (labo)", BourgEnVol),
        ("Arène de Clémenti-Ville", Clementi),
        ("Arène de Mérouville", Merouville),
        ("Arène de Myokara", MyokaraRosa),
        ("Faille", MyokaraRosa),
        ("Arène de Lavandia", Lavandia),
        ("Arène de Vermilava", Vermilava),
        ("Le Marina", Poivressel),
        ("Arène de Cimetronelle", Cimetronelle),
        ("Planque Aqua/Magma", Nenucrique),
        ("Arène d'Algatia", Algatia),
        ("Arène d'Atalanopolis", Atalanopolis),
        ("Grotte Origine", Atalanopolis),
        ("Maison des Pièges", "Route 110"),
        ("Désert", "Route 111"),
        ("Sanctuaire (Chenal 134)", "Chenal 134"),
        ("Maison de Combat", AtollDeCombat),
        (hideout, SentierSinuroc),
    ];

    /// <summary>
    /// Hoenn de Rubis Oméga : la carte du PokéNav de ces jeux (choix de l'utilisateur ; même dessin et même nom que celle de
    /// Rubis, Saphir et Émeraude, « Hoenn »), montrée de la case 0 à 34 et de 1 à 23 (sans la marge vide du jeu). Sur aucune carte (choix
    /// de l'utilisateur ; seulement dans toute la partie) : « Hoenn » (l'Épisode Delta, les distributions), l'Espace, le
    /// Grand Envol, le Super Training et les Salles Concours Live.
    /// </summary>
    public static readonly CompletionMap OmegaRubyHoenn = new("Hoenn", 0, 1, 34, 22, HoennLand, OrasHoennZones,
        OrasHoennInside("Planque Magma"));

    /// <summary>Hoenn de Saphir Alpha : le même dessin et les mêmes lieux, la Planque Aqua au Sentier Sinuroc.</summary>
    public static readonly CompletionMap AlphaSapphireHoenn = OmegaRubyHoenn with { Inside = OrasHoennInside("Planque Aqua") };

    /// <summary>
    /// Cartes du jeu, dans l'ordre des boutons : Kanto pour Rouge, Bleu et Jaune ; Johto puis Kanto pour Or, Argent et
    /// Cristal ; Hoenn pour Rubis, Saphir et Émeraude (deux versions) ; Kanto puis les Îles Sevii pour Rouge Feu et Vert
    /// Feuille ; Sinnoh pour Diamant, Perle et Platine (deux versions) ; Johto puis Kanto pour HeartGold et SoulSilver ;
    /// Unys pour Noire et Blanche, et pour Noire 2 et Blanche 2 (deux versions chacun) ; Kalos pour X et Y ; Hoenn pour Rubis
    /// Oméga et Saphir Alpha (deux versions) ; les quatre îles d'Alola pour Soleil et Lune (Ula-Ula et Poni en deux versions),
    /// et pour Ultra-Soleil et Ultra-Lune avec l'Ultra-Dimension ; Kanto pour Let's Go Pikachu et Évoli ; Galar, l'Isolarmure
    /// et Couronneige pour Épée et Bouclier (mêmes lieux dans les deux versions) ; Sinnoh pour Diamant Étincelant et Perle
    /// Scintillante (celle de Diamant et Perle) ; Hisui pour Légendes Arceus ; Paldea, Septentria et le Terra-Dôme pour
    /// Écarlate et Violet (Paldea en deux versions : l'Académie) ; aucune pour les autres.
    /// </summary>
    public static IReadOnlyList<CompletionMap> For(LivingDexGame game) => game switch
    {
        LivingDexGame.Red or LivingDexGame.Blue or LivingDexGame.Yellow => [Kanto],
        LivingDexGame.Gold or LivingDexGame.Silver or LivingDexGame.Crystal => [Johto, Gen2Kanto],
        LivingDexGame.Ruby or LivingDexGame.Sapphire => [Hoenn],
        LivingDexGame.Emerald => [EmeraldHoenn],
        LivingDexGame.FireRed or LivingDexGame.LeafGreen => [FireRedKanto, Sevii],
        LivingDexGame.Diamond or LivingDexGame.Pearl => [Sinnoh],
        LivingDexGame.Platinum => [PlatinumSinnoh],
        LivingDexGame.HeartGold or LivingDexGame.SoulSilver => [HgssJohto, HgssKanto],
        LivingDexGame.Black => [Unova],
        LivingDexGame.White => [WhiteUnova],
        LivingDexGame.Black2 => [Unova2],
        LivingDexGame.White2 => [WhiteUnova2],
        LivingDexGame.X or LivingDexGame.Y => [Kalos],
        LivingDexGame.LetsGoPikachu or LivingDexGame.LetsGoEevee => [LetsGoKanto],
        LivingDexGame.OmegaRuby => [OmegaRubyHoenn],
        LivingDexGame.AlphaSapphire => [AlphaSapphireHoenn],
        LivingDexGame.Sun => [MeleMele, Akala, UlaUla, Poni],
        LivingDexGame.Moon => [MeleMele, Akala, MoonUlaUla, MoonPoni],
        LivingDexGame.UltraSun => [UltraMeleMele, UltraAkala, UltraUlaUla, UltraPoni, UltraSpace],
        LivingDexGame.UltraMoon => [UltraMeleMele, UltraAkala, UltraMoonUlaUla, UltraPoni, UltraSpace],
        LivingDexGame.Sword or LivingDexGame.Shield => [Galar, IsleOfArmor, CrownTundra],
        LivingDexGame.BrilliantDiamond or LivingDexGame.ShiningPearl => [BdspSinnoh],
        LivingDexGame.LegendsArceus => [Hisui],
        LivingDexGame.Scarlet => [Paldea, Septentria, TerraDome],
        LivingDexGame.Violet => [VioletPaldea, Septentria, TerraDome],
        _ => [],
    };

    /// <summary>
    /// Carte ouverte d'après l'adresse : « ?carte=johto » (le nom de la carte), « ?carte=1 » (la première : les anciennes
    /// adresses de Kanto) ; sans carte connue, celle du lieu choisi (« ?lieu=argenta ») ; null sinon (carte fermée).
    /// </summary>
    public static CompletionMap? Open(IReadOnlyList<CompletionMap> maps, string? map, string? zone)
    {
        var named = map == "1" && maps.Count > 0
            ? maps[0]
            : maps.FirstOrDefault(m => string.Equals(Slug(m.Name), map, StringComparison.OrdinalIgnoreCase));
        return named ?? maps.FirstOrDefault(m => FromSlug(m, zone) is not null);
    }

    /// <summary>
    /// Avancement de chaque lieu de la carte : ses étapes et celles des lieux qu'il contient, toutes sections confondues sauf
    /// le Pokédex ; les étapes d'une activité à leur lieu (<see cref="CompletionMap.Located"/>).
    /// </summary>
    public static List<CompletionMapArea> Areas(CompletionMap map, IEnumerable<CompletionStep> steps)
    {
        var byZone = steps.Where(s => s.Section != CompletionSection.Pokedex).Select(map.Located).ToLookup(s => map.Parent(s.Zone));
        return [.. map.Zones.Select(z => new CompletionMapArea(z, byZone[z.Zone].Count(s => s.Done), byZone[z.Zone].Count()))];
    }

    /// <summary>
    /// Étapes d'un lieu de la carte, sans le Pokédex, rangées par catégorie : d'abord celles du lieu, par sous-lieu
    /// (« Arène », « 2e étage » : le sous-lieu de la précision devient la catégorie, avec une majuscule ; le nom du lieu sans
    /// sous-lieu ; la nature de l'étape, « caché », « cadeau »..., reste sa précision), puis une catégorie par donjon ou
    /// bâtiment de la ville (Sylphe SARL dans Safrania), dont la précision reste entière (« 2e étage, caché »). Dans l'ordre de la
    /// visite : le lieu lui-même, ses autres sous-lieux dans l'ordre des tables, les étages en montant et les sous-sols en
    /// descendant, puis les donjons et bâtiments dans l'ordre de la carte, chacun dans l'ordre de ses étages. Les étapes d'une
    /// activité sont à leur lieu (<see cref="CompletionMap.Located"/> : la cellule de Zygarde de la Route 1 sur la Route 1).
    /// </summary>
    public static List<CompletionStep> ZoneSteps(CompletionMap map, IEnumerable<CompletionStep> steps, string zone)
    {
        var inside = map.Inside.Where(i => i.Parent == zone).Select(i => i.Zone).ToList();
        var chosen = steps.Select(map.Located).Where(s => s.Section != CompletionSection.Pokedex && (s.Zone == zone || inside.Contains(s.Zone)))
            .Select(s => (Step: s, Split: SplitDetail(s.Detail), Category: inside.IndexOf(s.Zone) + 1))
            .Select(s => (s.Step, s.Split, s.Category, Building: Building(s.Split.Place))).ToList();
        // Premier rang de chaque bâtiment dans sa section (la page montre une section à la fois) : l'ordre des tables
        var first = chosen.Select((s, i) => (Key: (s.Step.Section, s.Building.Name), Index: i))
            .GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.First().Index);
        return [.. chosen.OrderBy(s => s.Category).ThenBy(s => VisitRank(s.Split.Place))
            .ThenBy(s => first[(s.Step.Section, s.Building.Name)]).ThenBy(s => s.Building.Level) // tri stable : sinon l'ordre des tables
            .Select(s => s.Category > 0 ? s.Step : InSubPlace(s.Step, s.Split, zone))];
    }

    /// <summary>Étape du lieu lui-même : son sous-lieu devient sa catégorie (le nom du lieu sans sous-lieu), sa nature sa précision.</summary>
    private static CompletionStep InSubPlace(CompletionStep step, (string? Place, string? Kind) split, string zone) =>
        step with { Zone = split.Place is null ? zone : Capitalize(split.Place), Detail = split.Kind };

    /// <summary>
    /// Bâtiment et niveau d'un sous-lieu : « Tour Radio, 2e étage » → (Tour Radio, rang du 2e étage), pour ranger les étages
    /// d'un bâtiment d'une ville en montant (Doublonville) ; un autre sous-lieu est son propre bâtiment, au niveau 0.
    /// </summary>
    internal static (string Name, int Level) Building(string? place)
    {
        var comma = place is null ? -1 : place.LastIndexOf(", ", StringComparison.Ordinal);
        var level = comma < 0 ? 0 : VisitRank(place![(comma + 2)..]);
        return level >= 2 ? (place![..comma], level) : (place ?? "", 0);
    }

    /// <summary>
    /// Natures d'une étape écrites dans sa précision, qui ne sont pas des sous-lieux (1re et 2e générations : la Fratrie des
    /// sept jours, des dresseurs qui changent avec le jour, reste avec le lieu ; 3e génération : les Maîtres des capacités,
    /// les billets des distributions, les épreuves de la Maison des Pièges, le Magicarpe acheté et le Vieil Ambre de Rouge
    /// Feu et Vert Feuille ; 4e génération : les errants, ce qui vient après la Ligue, les œufs donnés par Armand et
    /// Cynthia, la Clé de Voûte, la Gracidée, l'Orbe Platiné, Regigigas, les distributions de Platine ; HeartGold et
    /// SoulSilver : les personnages qui donnent ou échangent, le Pokémon prêté, les orbes, Arceus ; X et Y : les
    /// Méga-Gemmes (« 20h-21h » : l'heure où elles brillent), les champions qui donnent une CT, les heures du cadran
    /// solaire de Flusselles, les prix de la boutique et de la Maison de Combat ; Rubis Oméga et Saphir Alpha : les
    /// Méga-Gemmes données, les mirages, les Pokémon invisibles, les starters des autres régions ; Soleil et Lune : les
    /// cristaux Z et qui les donne, les lieux au choix d'un objet, l'œuf de la Garderie, et pour les cellules de Zygarde et
    /// les Pokémon du Scanner des Îles, le moment de la journée et le jour de la semaine ; Épée et Bouclier : la boutique,
    /// les fossiles, l'autre tour, la sauvegarde de Let's Go, les CT d'une seule version).
    /// </summary>
    private static readonly HashSet<string> Kinds = ["caché", "cachés", "cadeau", "échange", "au choix", "premier combat",
        "second combat", "œuf", "distribution", "le vendredi", "chromatique", "errant dans Johto", "GS Ball",
        "Fratrie des sept jours", "fossile", "errant dans Hoenn", "Maître des capacités", "femme du Maître des Baies",
        "Ticket Éon", "Ticket Mystique", "Ticket Aurora", "Vieille Carte", "acheté", "Vieil Ambre", "errant dans Kanto",
        .. Enumerable.Range(1, 7).Select(n => $"épreuve {n}"),
        "errant dans Sinnoh", "errant, après la Ligue", "après la Ligue", "œuf, Armand", "œuf, Cynthia", "Clé de Voûte",
        "Gracidée", "Orbe Platiné", "avec Regigigas", "Carte Membre", "Lettre",
        "errant", "prêt", "Léo", "Doyen", "Karatéka", "Prof. Chen", "Pierre Rochard", "Orbe Bleu / Orbe Rouge", "Orbe Jade",
        "avec Arceus", "échange, Jasmine", "échange, Major Bob", "échange, Pierre", "échange, Pierre Rochard",
        "œuf, Centre Pokémon", "œuf, assistant du Prof. Orme",
        "Pass Liberté", "Bonbon Rage", "déguisé en objet", "achat", "parure", "Goyah, chromatique", "Sage Carmine", "le lundi",
        "le jeudi", "fossile, Aloé",
        "Méga-Gemme", "20h-21h, Méga-Gemme", "rival, Méga-Gemme", "avec Lucario, Méga-Gemme", "distribution, Méga-Gemme",
        "Prof. Platane ou Joyau d'Illumis, Méga-Gemme", "Tarsal de Dianthéa, Méga-Gemme", "Champion", "Championne",
        "4h-11h", "11h-18h", "18h-20h", "20h-4h", "starter de Kanto", "errant, selon le starter", "Cornélia",
        "échange (Montagnard)", "échange (Soubrette)",
        .. new[] { 10, 30, 50, 70, 80, 90 }.Select(n => $"{n} 000 P"), .. new[] { 16, 24, 32, 48 }.Select(n => $"{n} PCo"),
        "Beladonis, Méga-Gemme", "Delta, Méga-Gemme", "après Delta, Méga-Gemme", "Pierre Insolite, Méga-Gemme",
        "Pierre Rochard (Poussifeu), Méga-Gemme", "Pierre Rochard ou 1 500 P, Méga-Gemme",
        "Pierre Rochard, 2e victoire, Méga-Gemme", "marée basse, Méga-Gemme", "distribution (avec Diancie), Méga-Gemme",
        "Champions", "Flûte Éon", "après New Lavandia", "au-dessus de Myokara", "mirage", "nuages noirs", "premier concours",
        "starter de Johto", "starter de Sinnoh", "starter d'Unys", "invisible", "invisible (escalier)",
        "invisible (hautes herbes)", "invisible (pont)",
        "cristal Z", "distribution, cristal Z", "Poussée Mackogneur, cristal Z", "Apocyne, cristal Z", "Oléa, cristal Z",
        "Molène, cristal Z", "après Tokorico, cristal Z", "Électacle appris à Pikachu, cristal Z",
        "Bradley Prix, experts Évoli, cristal Z", "montrer un Raichu d'Alola, cristal Z",
        "starter, ou Tili après la Ligue, cristal Z", "ou Parc de Malié", "ou Colline Memento", "ou Tunnel Taupiqueur",
        "Œuf, Garderie", "jour", "nuit", "lundi", "mardi", "mercredi", "jeudi", "vendredi", "samedi", "dimanche",
        "boutique", "fossiles", "ou Tour de l'Eau", "sauvegarde de Let's Go, Pikachu", "sauvegarde de Let's Go, Évoli",
        "Épée, ou Ludester (Bouclier)", "Épée, ou Corrifey (Bouclier)", "Bouclier, ou Ludester (Épée)",
        "Bouclier, ou Corrifey (Épée)"];

    /// <summary>
    /// Sous-lieu et nature d'une précision : « sous-sol 2, caché » → (sous-sol 2, caché) ; « cadeau » → (rien, cadeau) ;
    /// « Arène » → (Arène, rien) ; la nature la plus longue : « Arène, 20h-21h, Méga-Gemme » → (Arène, 20h-21h, Méga-Gemme).
    /// </summary>
    internal static (string? Place, string? Kind) SplitDetail(string? detail)
    {
        if (detail is null || Kinds.Contains(detail))
            return (null, detail);
        var comma = detail.IndexOf(", ", StringComparison.Ordinal);
        while (comma >= 0 && !Kinds.Contains(detail[(comma + 2)..]))
            comma = detail.IndexOf(", ", comma + 2, StringComparison.Ordinal);
        return comma >= 0 ? (detail[..comma], detail[(comma + 2)..]) : (detail, null);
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
        slug is null ? null : map.Zones.FirstOrDefault(z => string.Equals(Slug(z.Zone), slug, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Nom d'un lieu dans l'adresse : minuscules sans accents, mots séparés par des tirets (« S.S. Anne » → « s-s-anne ») ;
    /// les lettres en exposant ramenées à la ligne (« Zone Sud nº 1 » → « zone-sud-no-1 »).
    /// </summary>
    public static string Slug(string zone)
    {
        var slug = new StringBuilder();
        foreach (var c in zone.Normalize(NormalizationForm.FormKD))
        {
            if (char.IsLetterOrDigit(c))
                slug.Append(char.ToLowerInvariant(c));
            else if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark && slug.Length > 0 && slug[^1] != '-')
                slug.Append('-');
        }
        return slug.ToString().TrimEnd('-');
    }
}
