using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>
/// Forme d'un lieu sur la carte : une ville (carré), une route (bandes droites) ou un donjon, un bâtiment d'une route
/// (pastille ronde, au milieu de sa route).
/// </summary>
public enum CompletionMapShape { Town, Route, Spot }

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
    /// <summary>Bandes d'une route, au format SVG (un rectangle chacune : « M 4.19 9 h 0.62 v 2 h -0.62 Z »).</summary>
    public string Path => string.Join(" ", Points.Chunk(4).Select(r =>
        $"M {Number(r[0])} {Number(r[1])} h {Number(r[2])} v {Number(r[3])} h {Number(-r[2])} Z"));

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

    /// <summary>Titre du bouton et de la carte : « Carte de Kanto », « Carte des Îles Sevii ».</summary>
    public string Title => Name.StartsWith("Îles ", StringComparison.Ordinal) ? $"Carte des {Name}" : $"Carte de {Name}";
}

/// <summary>
/// Cartes des complétions (Kanto de Rouge, Bleu et Jaune ; Johto et Kanto d'Or, Argent et Cristal ; Hoenn de Rubis,
/// Saphir et Émeraude ; Kanto et les Îles Sevii de Rouge Feu et Vert Feuille ; Sinnoh de Diamant, Perle et Platine ;
/// Johto et Kanto de HeartGold et SoulSilver) : chaque lieu des
/// tables colorié selon son avancement ; un clic montre la page de la complétion réduite à ce lieu (sans le Pokédex, qui
/// n'a pas de lieu).
/// </summary>
public static partial class CompletionMaps
{
    private const string BourgPalette = "Bourg Palette", Jadielle = "Jadielle", Argenta = "Argenta", Azuria = "Azuria";
    private const string Lavanville = "Lavanville", Carmin = "Carmin sur Mer", Celadopole = "Céladopole", Parmanie = "Parmanie";
    private const string CramoisIle = "Cramois'Île", Safrania = "Safrania", Indigo = "Plateau Indigo";

    /// <summary>Bords d'une bande de route dans sa case : la bande fait 0,62 case de large, au milieu.</summary>
    private const double Band = 0.19, E = 1 - Band;

    /// <summary>
    /// Écart entre une route et la bande de sa voisine, là où elle s'arrête : la largeur du bord sombre de deux routes
    /// (<c>stroke-width</c> 0,16 de <c>.completion-map-edge</c>, moitié dehors chacune) ; les bords se touchent sans se couvrir.
    /// </summary>
    private const double Gap = 0.16;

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
    private static CompletionMapZone Town(string zone, double x, double y, double size, Side side, string anchor = "middle")
    {
        var (left, top) = (x + (1 - size) / 2, y + (1 - size) / 2);
        var horizontal = anchor switch { "start" => left, "end" => left + size, _ => x + 0.5 };
        var (labelX, labelY, labelAnchor) = side switch
        {
            Side.Above => (horizontal, top - LabelGap - LabelHalf, anchor),
            Side.Below => (horizontal, top + size + LabelGap + LabelHalf, anchor),
            Side.Left => (left - LabelGap, y + 0.5, "end"),
            Side.AboveRight => (left + size, top - LabelGap - LabelHalf, "start"),
            Side.BelowLeft => (left, top + size + LabelGap + LabelHalf, "end"),
            _ => (left + size + LabelGap, y + 0.5, "start"),
        };
        return new(zone, CompletionMapShape.Town, [x, y, size], zone, labelX, labelY, labelAnchor);
    }

    /// <summary>
    /// Un donjon ou un bâtiment d'une route : le centre de sa pastille, au milieu de sa route ; le côté de son nom (montré
    /// au survol), là où il ne couvre ni une ville ni le numéro de la route (au-dessus ou en dessous, <paramref name="anchor"/>
    /// <c>start</c> l'aligne sur le bord gauche de la pastille).
    /// </summary>
    private static CompletionMapZone Spot(string zone, double x, double y, Side side, string anchor = "middle")
    {
        const double R = CompletionMapZone.SpotRadius, Gap = 0.1, Half = 0.16; // police de 0,32 case
        var horizontal = anchor == "start" ? x - R : x;
        var (labelX, labelY, labelAnchor) = side switch
        {
            Side.Above => (horizontal, y - R - Gap - Half, anchor),
            Side.Below => (horizontal, y + R + Gap + Half, anchor),
            Side.Left => (x - R - Gap, y, "end"),
            _ => (x + R + Gap, y, "start"),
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
    public static readonly CompletionMap Kanto = new("Kanto", 2, 2, 20, 16,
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
            Town(Indigo, 3, 5, 1, Side.Above, "start"),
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
            Spot("Route Victoire", 3.5, 6.6, Side.Below),
            Spot("Forêt de Jade", 5.5, 7.7, Side.Right),
            Spot("Mont Sélénite", 10.4, 5.5, Side.Above),
            Spot("Souterrain", 15.5, 6.6, Side.Left),
            Spot("Grotte", 19.5, 7.35, Side.Left),
            Spot("Centrale", 20.3, 7, Side.Above, "start"),
            Spot("Îles Écume", 9.3, 16.5, Side.Above),
        ],
        [
            // Les donjons et bâtiments des villes : leurs catégories, dans cet ordre, après celles de la ville.
            ("Caverne Azurée", Azuria),
            ("S.S. Anne", Carmin),
            ("Tour Pokémon", Lavanville),
            ("Repaire Rocket", Celadopole),
            ("Parc Safari", Parmanie),
            ("Sylphe SARL", Safrania),
            ("Manoir Pokémon", CramoisIle),
        ]);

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
            Spot("Route de Glace", 18.8, 6.5, Side.Below, "end"),
            Spot("Chutes Tohjo", 23.4, 13.5, Side.Above),
        ],
        [
            ("Tour Chétiflor", Mauville),
            ("Puits Ramoloss", Ecorcia),
            ("Tour Cendrée", Rosalia),
            ("Tour Ferraille", Rosalia),
            ("Phare d'Oliville", Oliville),
            ("L'Aquaria", Oliville),
            ("Repaire Rocket", Acajou),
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
    public static readonly CompletionMap Gen2Kanto = new("Kanto", 0, 2, 22, 16,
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
            Town(Indigo, 3, 5, 1, Side.Above, "start"),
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
            Spot("Mont Argenté", 1, 10.5, Side.Above, "start"),
            Spot("Route Victoire", 3.5, 6.6, Side.Below),
            Spot("Cave Taupiqueur", 5.5, 7.7, Side.Right),
            Spot("Mont Sélénite", 10.4, 5.5, Side.Above),
            Spot("Souterrain", 15.5, 6.6, Side.Left),
            Spot("Grotte", 19.5, 7.35, Side.Left),
            Spot("Centrale", 20.3, 7, Side.Above, "start"),
            Spot("Îles Écume", 9.3, 16.5, Side.Above),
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
    /// Contour de Hoenn : la terre de la carte de Hoenn de Rubis / Saphir (modèle de l'utilisateur, la carte du jeu entière,
    /// 256 × 160 pixels en cases de 8 pixels : 32 × 20 cases), retracée par <c>outils/completion_gen3_carte.py</c>.
    /// </summary>
    private static readonly string[] HoennLand =
    [
        // Généré par outils/completion_gen3_carte.py d'après la carte de Rubis / Saphir : le continent et les îles.
        "M 7.125 -1 L 7 0.125 L 6.75 0.25 L 6.75 0.5 L 6.25 0.5 L 6.125 0.125 L 5.75 0.25 L 5.75 0.5 L 5.25 0.375 L 5 " +
        "0.625 L 5 1.125 L 4.75 1.25 L 4.75 1.5 L 4.125 1.25 L 4 1.625 L 3.625 1.625 L 3.25 2 L 2.125 2 L 2 2.625 L " +
        "1.25 2.875 L 1.375 3.375 L 1 3.5 L 1 3.875 L 1.25 3.875 L 1 4.125 L 1 7.125 L 0.75 7.25 L 0.75 7.5 L 0.25 " +
        "7.375 L 0.125 7.625 L -1 7.625 L -1 8 L 0.25 8 L 0.5 8.25 L 0.375 8.625 L -1 8.5 L -1 8.75 L 0.125 8.75 L " +
        "0.125 9 L -1 9 L -1 9.25 L 0.125 9.25 L 0.25 9.5 L 0.5 9.5 L 0.625 10.125 L 1 10.5 L 1 10.875 L 1.375 11.25 " +
        "L 2.125 11.375 L 2 12 L 2.375 12 L 2.375 12.375 L 2.625 12.25 L 2.75 12.5 L 3.375 12.5 L 3.5 12.75 L 4 " +
        "12.875 L 4 13.125 L 3.625 13.125 L 3.375 13.375 L 3.25 14 L 3.75 14.5 L 4.5 14.375 L 5 14 L 5 14.375 L 4.75 " +
        "14.375 L 4.75 14.625 L 4.5 14.625 L 4.375 15 L 5.25 15.75 L 6.75 15.625 L 6.75 15.375 L 7 15.25 L 7 14.375 L " +
        "6.75 14.375 L 6.5 13.875 L 6.875 13.875 L 7 13.375 L 7.5 13.375 L 7.75 13.25 L 7.75 13 L 8 13 L 8 13.375 L " +
        "7.75 13.375 L 7.75 13.625 L 7.5 13.625 L 7.25 14.125 L 7.25 14.5 L 7.625 14.75 L 8.625 14.625 L 8.75 14.375 " +
        "L 9 14.375 L 9 14 L 10 14 L 10 13.5 L 10.25 13.5 L 10.375 13.75 L 11 13.75 L 11 13 L 10.625 12.75 L 10 12.75 " +
        "L 10 11 L 10.75 10.875 L 10.75 10.5 L 10.375 10.125 L 9.75 10.125 L 10 10 L 10 9.5 L 10.25 9.75 L 10.875 " +
        "9.875 L 11 9.5 L 10.625 9.125 L 10.125 9.25 L 10.125 9 L 12 9 L 12 9.25 L 12.375 9.625 L 12.875 9.625 L " +
        "13.375 10.25 L 14 10.25 L 14 10 L 14.625 10.125 L 14.125 10.5 L 14.375 11 L 15 10.875 L 14.75 10.625 L 14.75 " +
        "10.25 L 15 10.375 L 15 10.625 L 15.5 10.625 L 15.75 10.125 L 16.875 9.875 L 17 9.375 L 17.375 9.25 L 17.875 " +
        "9.25 L 18.25 9.75 L 19.625 9.75 L 19.75 9.25 L 20.125 9.125 L 20.125 8.75 L 19.875 8.75 L 19.625 8.375 L " +
        "20.125 8 L 20.375 7.5 L 20.375 6.75 L 20.125 6.75 L 20.125 6.5 L 19.5 6.5 L 19.125 6.75 L 19.125 6.5 L 18.75 " +
        "6.375 L 18.75 6.625 L 18.375 6.75 L 18.375 7 L 18.625 7.125 L 17.75 7.875 L 17.125 7.875 L 16.625 7.375 L " +
        "16.25 7.375 L 16 6.625 L 16.5 6.25 L 16.875 6.5 L 17.375 6.5 L 18.75 6.25 L 18.75 6 L 19.75 6 L 20.125 6.125 " +
        "L 20.125 6.375 L 20.625 6.5 L 20.625 6.75 L 21.125 6.75 L 21.125 6.5 L 21.375 6.5 L 21.5 6.125 L 21 5.875 L " +
        "21 5.125 L 20.625 4.75 L 20.25 4.75 L 20.125 4.25 L 19.875 4.25 L 19.5 3.625 L 18.625 3.375 L 18.25 3.875 L " +
        "18 3.625 L 18.125 3 L 17.625 2.5 L 16.875 2.5 L 16.75 2.25 L 16.375 2.25 L 16.125 2 L 15 2 L 14.875 1.75 L " +
        "14.375 1.625 L 12.625 1.625 L 12.25 2 L 11 2 L 10.875 1.75 L 10.375 1.625 L 8.875 1.625 L 8.375 1 L 8 1 L 8 " +
        "0.75 L 7.5 0.5 L 7.5 0.25 L 7.25 0.125 Z M 17.375 6.625 L 17 6.875 L 17 7.375 L 17.25 7.625 L 17.625 7.625 L " +
        "18 7.5 L 18 6.875 Z M 25.5 6.625 L 24.75 7 L 24.75 7.375 L 25.25 7.75 L 25.125 8 L 26.375 8 L 27.125 8 L " +
        "27.125 6.875 L 26.375 6.625 Z M 22.25 8.25 L 21.5 9.125 L 21.5 10 L 21.75 10.25 L 21.75 10.625 L 23 10.625 L " +
        "23.5 10.375 L 23.5 10 L 23.875 9.75 L 23.875 9.25 L 23.25 8.5 Z M 8.25 9 L 9 9 L 9 9.5 L 8.25 9.75 L 7.875 " +
        "10.25 L 7.875 10.625 L 7.375 11 L 7 11 L 7 11.375 L 6.5 11.5 L 6.5 11.125 L 6.75 11.125 L 6.625 10.625 L " +
        "7.125 10.5 L 7.375 10 L 8 9.625 Z M 27.375 9 L 27.125 9.125 L 27.125 9.625 L 27.625 9.875 L 27.625 10.75 L " +
        "28 11 L 28 11.25 L 27.5 11 L 27.25 11.875 L 28 11.875 L 27.875 12.875 L 28.5 12.75 L 29.625 13.25 L 30 " +
        "13.625 L 29.875 14 L 30.375 14 L 30.5 13.75 L 30.625 13.875 L 31.125 13.875 L 31.125 12.625 L 30.75 12.5 L " +
        "30.875 12.875 L 30.625 12.875 L 30.375 12.625 L 30.5 12.25 L 30.125 12.25 L 30 12 L 29.75 12 L 29.75 12.25 L " +
        "30 12.375 L 30 12.625 L 29.75 12.625 L 29.5 12.375 L 29.625 11.875 L 29.125 11.25 L 29 10.125 L 28.75 10.125 " +
        "L 28.75 9.75 L 28.375 9.25 L 28.125 9.25 L 28 9 Z M 11.375 9.25 L 11.125 9.375 L 11.125 9.625 L 11.375 9.75 " +
        "L 11.25 10.125 L 11.625 10.625 L 11.125 10.875 L 11.125 11.25 L 11.5 11.5 L 11.625 12.125 L 12.75 12.25 L 13 " +
        "11.875 L 14 11.375 L 14 10.75 L 13 10.75 L 12.875 10.5 L 12.625 10.5 L 12.375 10 L 12 10 L 11.625 9.25 Z M " +
        "18.25 11.125 L 18.25 11.625 L 18.5 11.875 L 18.875 11.875 L 19.125 11.5 L 18.875 11.5 L 18.875 11.25 Z M " +
        "21.5 11.125 L 21.125 11.375 L 21.125 11.75 L 21.375 12 L 21.75 12 L 22.125 11.875 L 22.125 11.25 Z M 18.5 " +
        "13.125 L 18.125 13.375 L 18 14.125 L 18.375 14.25 L 18.25 14 L 18.5 14 L 18.625 14.25 L 18.375 14.375 L " +
        "18.375 14.625 L 18.875 14.75 L 19 15.125 L 19.5 15.25 L 19.875 15.625 L 19.75 16 L 20 16 L 20.875 15.75 L " +
        "21.125 15 L 20.875 15 L 20.625 14.625 L 19.625 14.125 L 19.125 14.125 L 18.875 13.75 L 18.875 13.25 Z M " +
        "23.625 14.125 L 23.25 14.375 L 23.25 14.625 L 23 14.625 L 23.125 15.375 L 23.625 15.5 L 23.75 15.125 L 24.25 " +
        "15.125 L 24.25 14.75 L 24 14.75 L 24 14.25 Z M 25.375 14.125 L 25.375 14.75 L 26.125 14.875 L 26.125 15.125 " +
        "L 25.375 15 L 25.75 15.875 L 26 16 L 26.375 16 L 26.5 15.75 L 27 15.625 L 27.125 14.75 L 26.75 14.5 L 26 " +
        "14.5 L 25.875 14.25 Z M 21.375 15.125 L 21.375 15.625 L 21.875 15.875 L 22.125 15.75 L 22.125 15.5 Z M 1.875 " +
        "16.125 L 1.25 16.375 L 1.125 16.75 L 1.375 17 L 1.75 17 L 2 17.5 L 2.5 17.25 L 2.625 17.625 L 3.75 17.625 L " +
        "3.5 17.375 L 3.5 17.125 L 3.75 17.125 L 3.875 17.5 L 4.625 17.75 L 5.5 17.75 L 5.5 17.5 L 5.75 17.375 L 5.5 " +
        "17 L 5 17 L 4.75 16.625 L 4.25 16.375 L 3.875 16.375 L 3.75 16.75 L 3.125 17 L 3 16.375 L 2.5 16.5 Z M 28.5 " +
        "16.125 L 28.125 16.375 L 28.125 16.625 L 28.375 17 L 28.75 17 L 29.125 16.875 L 29.125 16.25 Z M 13.375 " +
        "16.25 L 13.125 16.375 L 13.125 16.625 L 13.375 16.875 L 13.75 16.875 L 14 16.5 Z M 9.5 17.125 L 9.125 17.375 " +
        "L 9 18 L 9.375 18 L 9.375 18.25 L 9.625 18.25 L 10.125 18.75 L 10.5 18.75 L 11 18.125 L 11 17.75 L 10.625 " +
        "17.25 L 10.125 17.375 L 10.375 17.875 L 10 18 L 10 17.5 Z",
    ];

    /// <summary>
    /// Lieux de Hoenn communs à Rubis, Saphir et Émeraude, placés sur la grille de la carte de Rubis / Saphir (celle de
    /// <c>sRegionMap_MapSectionLayout</c> de pokeemerald, décalée d'une case à droite et de deux en bas) : villes, routes et
    /// chenaux en bandes qui n'empiètent jamais les uns sur les autres, pastilles des donjons des routes. Les villes de deux
    /// cases du modèle (Mérouville, Lavandia, Poivressel, Nénucrique, Algatia, Éternara) sont un carré de 1,3 posé là où
    /// leurs routes passent par son milieu. Le haut de la Route 115 tourne jusqu'à la Route 114, au Site Météore.
    /// </summary>
    private static readonly CompletionMapZone[] HoennZones =
    [
        Route(101, V(5, 12, 13)),
        Route(102, H(3, 5, 11)),
        Route(103, V(5, 10 + Band, 11), H(5 + Band, 9 + Band - Gap, 10)),
        Route(104, V(1, 8, 11 + E), H(1 + Band, 2.1, 11)) with { LabelY = 10.6 }, // le Bois Clémenti au-dessus
        Sea(105, V(1, 11 + E + Gap, 15 + Band - Gap)),
        Sea(106, H(1 + Band, 3 + E, 15), V(3, 15 + Band, 16)),
        Sea(107, H(4, 7, 16)),
        Sea(108, H(7 + Gap, 9 + Band - Gap, 16)) with { LabelX = 8.55 }, // l'Épave à gauche
        Sea(109, V(9, 13, 16 + E)),
        Route(110, V(9, 9, 12)),
        Route(111, V(9, 2 + Band, 8)),
        Route(112, H(7, 9 + Band - Gap, 5), V(8, 3, 5 + Band)) with { LabelX = 8.5, LabelY = 5.5 }, // jusqu'au Mont Chimnée
        Route(113, H(5, 9 + Band - Gap, 2)),
        Route(114, H(2 + Band, 4, 2), V(2, 2 + Band, 4 + E)),
        Route(115, V(1, 4 + Band, 7), H(1 + Band, 2 + Band - Gap, 4)), // tourne vers la Route 114, au Site Météore
        Route(116, H(2, 5 + E, 7)),
        Route(117, H(6, 9, 8)),
        Route(118, H(10, 13, 8)),
        Route(119, H(12 + Band, 13, 2), V(12, 2 + Band, 8 + Band - Gap)),
        Route(120, H(14, 14 + E, 2), V(14, 2 + Band, 5 + E)) with { LabelY = 4.47 }, // entre ses deux pastilles
        Route(121, H(14 + E + Gap, 19.5, 5)) with { LabelX = 16 }, // le Parc Safari à droite
        Sea(122, V(17, 5 + E + Gap, 8 + Band - Gap)) with { LabelY = 6.45 }, // le Mont Mémoria en dessous
        Route(123, H(13 + Gap, 17 + E, 8)),
        Sea(124, H(20.5, 24 + E, 5), V(24, 5 + Band, 7 + E), H(24 + Band, 25.5, 7)),
        Sea(125, V(25.5, 5, 7)) with { LabelY = 6.25 }, // la Grotte Tréfonds au bout
        Sea(126, V(22, 5 + E + Gap, 9), H(23, 25.5 + Band - Gap, 9)),
        Sea(127, V(25.5, 8, 11 + Band - Gap)),
        Sea(128, H(25.5 + Band, 28, 11)) with { LabelX = 27.2 }, // la Caverne Fondmer à gauche
        Sea(129, H(25 + Gap, 26.5 + E, 12), V(26.5, 11 + E + Gap, 12 + Band)),
        Sea(130, H(22 + Gap, 25, 12)),
        Sea(131, H(19, 22, 12)),
        Sea(132, H(16 + Gap, 18, 12)),
        Sea(133, H(13 + Gap, 16, 12)),
        Sea(134, H(10, 13, 12)),
        Town(Autequia, 4, 2, 1, Side.Above),
        Town(Cimetronelle, 13, 2, 1.3, Side.Above),
        Town(Vermilava, 6, 5, 1, Side.Left),
        Town(Nenucrique, 19.5, 5, 1.3, Side.Above),
        Town(Merouville, 1, 7, 1.3, Side.AboveRight),
        Town(Algatia, 25.5, 7, 1.3, Side.Right),
        Town(Vergazon, 5, 8, 1, Side.Left),
        Town(Lavandia, 9, 8, 1.3, Side.AboveRight),
        Town(Atalanopolis, 22, 9, 1.3, Side.Below),
        Town(Clementi, 2.1, 11, 1.3, Side.Above, "start"), // un dixième de case à droite : son nom ne touche pas la Route 104
        Town(Rosyeres, 5, 11, 1, Side.Right),
        Town(Eternara, 28, 11, 1.3, Side.Above),
        Town(Poivressel, 9, 12, 1.3, Side.Left),
        Town(Pacifiville, 18, 12, 1, Side.Above),
        Town(BourgEnVol, 5, 13, 1, Side.Below),
        Town(Myokara, 3, 16, 1, Side.Below),
        Spot("Bois Clémenti", 1.5, 9.4, Side.Right),
        Spot("Grotte Island", 1.5, 14.4, Side.Below),
        Spot("Grotte Granite", 3.3, 15.5, Side.Right),
        Spot("Épave", 7.55, 16.5, Side.Above),
        Spot("New Lavandia", 9.5, 9.62, Side.Right),
        Spot("Ruines Désert", 9.5, 6.6, Side.Left),
        Spot("Mont Chimnée", 8.5, 3.4, Side.Left),
        Spot("Chemin Ardent", 8.5, 4.45, Side.Left),
        Spot(SentierSinuroc, 7.5, 5.5, Side.Below, "start"),
        Spot("Site Météore", 2.5, 4.4, Side.Right),
        Spot("Tunnel Mérazon", 5.44, 7.5, Side.Right), // au bout de la Route 116, au-dessus de Vergazon
        Spot("Grotte Zénith", 14.5, 3.55, Side.Right),
        Spot("Tombeau Antique", 14.5, 5.4, Side.Left),
        Spot("Parc Safari", 17.5, 5.5, Side.Above),
        Spot("Mont Mémoria", 17.5, 7.25, Side.Right),
        Spot("Grotte Tréfonds", 26, 5.36, Side.Above),
        Spot("Caverne Fondmer", 26.2, 11.5, Side.Left),
        Spot("Pilier Céleste", 19.7, 12.5, Side.Below, "start"),
        Spot("Route Victoire", 28.5, 9.6, Side.Above), // à côté d'Éternara (choix de l'utilisateur), sans route
        Spot("Île du Sud", 13.5, 16.5, Side.Above), // dans la mer, comme sur le modèle
    ];

    /// <summary>
    /// Hoenn de Rubis et Saphir : la forme de la carte de Hoenn de Rubis / Saphir (modèle de l'utilisateur, le 2026-12-06),
    /// montrée en entier, de la case 0 à 32 et de 0 à 19. Les lieux communs aux trois jeux (<see cref="HoennZones"/>) ;
    /// dans un lieu : les fonds marins dans leur chenal, le Ferry à Poivressel, la Planque (Aqua ou Magma selon le jeu, la
    /// même carte) à Nénucrique, la Grotte Origine à Atalanopolis. Le Chenal 122 n'a aucun objectif.
    /// </summary>
    public static readonly CompletionMap Hoenn = new("Hoenn", 0, 0, 32, 19, HoennLand, HoennZones,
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
    /// Hoenn d'Émeraude : le même dessin que <see cref="Hoenn"/>, avec les lieux d'Émeraude seulement (choix de
    /// l'utilisateur : une carte, deux versions) : la Zone de Combat (sur l'île que l'utilisateur a encadrée sur le
    /// modèle ; la Grotte Atelier dedans), la Tour Mirage (Route 111), la Grotte Terra (Route 118) et la Grotte Marine
    /// (Chenal 129), qui changent de route dans le jeu, et les îles des distributions, alignées dans un coin de mer. La
    /// Planque Magma est au Sentier Sinuroc, la Planque Aqua à Nénucrique.
    /// </summary>
    public static readonly CompletionMap EmeraldHoenn = Hoenn with
    {
        Zones =
        [
            .. HoennZones,
            Spot("Tour Mirage", 9.5, 3.4, Side.Right),
            Spot("Grotte Terra", 10.75, 8.5, Side.Below, "start"),
            Spot("Grotte Marine", 25.55, 12.5, Side.Below),
            Spot(ZoneDeCombat, 23.6, 14.7, Side.Above), // l'île encadrée par l'utilisateur sur le modèle
            Spot("Roc Nombri", 28.4, 18.3, Side.Above),
            Spot("Île Lointaine", 29.4, 18.3, Side.Above),
            Spot("Île Aurore", 30.4, 18.3, Side.Above),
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
    public static readonly CompletionMap FireRedKanto = new("Kanto", 2, 2, 20, 16, Gen2Kanto.Land,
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
            Town(Ligue, 3, 5, 1, Side.Above, "start"),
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
            Spot("Route Victoire", 3.5, 6.6, Side.Below),
            Spot("Forêt de Jade", 5.5, 7.7, Side.Right),
            Spot("Mont Sélénite", 10.4, 5.5, Side.Above),
            Spot("Grotte", 19.5, 7.35, Side.Left),
            Spot("Centrale", 20.3, 7, Side.Above, "start"),
            Spot("Îles Écume", 9.3, 16.5, Side.Above),
        ],
        [
            ("Caverne Azurée", Azuria),
            ("L'Océane", Carmin),
            ("Tour Pokémon", Lavanville),
            ("Repaire Rocket", Celadopole),
            ("Parc Safari", Parmanie),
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
        Spot(LacSavoir, 10.3, 7.5, Side.Above, "end"), // son nom à gauche de Frimapic
        Spot("Route Victoire", 26.5, 18.8, Side.Right),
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
            Spot("Dôme Pokéathlon", 13.25, 10, Side.Below, "end"), // son nom à gauche de Mauville
            Spot("Zone de Combat", 7.5, 8.95, Side.Left),
            Spot("Tourb'Îles", 7.5, 13.45, Side.Right),
            Spot("Mont Creuset", 14.5, 7.5, Side.Below),
            Spot("Route de Glace", 18.5, 7.5, Side.Below),
            Spot("Chutes Tohjo", 22.6, 14.5, Side.Above, "start"),
            Spot("Portail Falaise", 4.4, 13, Side.Above, "end"), // son nom à gauche d'Irisia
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
            ("Repaire Rocket", Acajou),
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
            Town(Indigo, 3, 5, 1, Side.Above, "start"),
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
            Spot("Mont Argenté", 1, 10.5, Side.Above, "start"),
            Spot("Route Victoire", 3.5, 6.6, Side.Below),
            Spot("Cave Taupiqueur", 5.5, 7.5, Side.Right),
            Spot("Forêt de Jade", 5.5, 8.3, Side.Right),
            Spot("Mont Sélénite", 10.4, 5.5, Side.Above),
            Spot("Grotte", 19.5, 7.35, Side.Left),
            Spot("Centrale", 20.3, 7, Side.Above, "start"),
            Spot("Îles Écume", 9.3, 16.5, Side.Above),
        ],
        Inside =
        [
            ("Caverne Azurée", Azuria),
            ("Grotte Argentée", "Mont Argenté"),
            ("Kanto", BourgPalette),
        ],
    };

    /// <summary>
    /// Cartes du jeu, dans l'ordre des boutons : Kanto pour Rouge, Bleu et Jaune ; Johto puis Kanto pour Or, Argent et
    /// Cristal ; Hoenn pour Rubis, Saphir et Émeraude (deux versions) ; Kanto puis les Îles Sevii pour Rouge Feu et Vert
    /// Feuille ; Sinnoh pour Diamant, Perle et Platine (deux versions) ; Johto puis Kanto pour HeartGold et SoulSilver ;
    /// aucune pour les autres.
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
        _ => [],
    };

    /// <summary>
    /// Carte ouverte d'après l'adresse : « ?carte=johto » (le nom de la carte), « ?carte=1 » (la première : les anciennes
    /// adresses de Kanto) ; sans carte connue, celle du lieu choisi (« ?lieu=argenta ») ; null sinon (carte fermée).
    /// </summary>
    public static CompletionMap? Open(IReadOnlyList<CompletionMap> maps, string? map, string? zone) =>
        (map == "1" ? maps.FirstOrDefault() : maps.FirstOrDefault(m => Slug(m.Name) == map?.ToLowerInvariant()))
        ?? maps.FirstOrDefault(m => FromSlug(m, zone) is not null);

    /// <summary>
    /// Avancement de chaque lieu de la carte : ses étapes et celles des lieux qu'il contient, toutes sections confondues sauf
    /// le Pokédex.
    /// </summary>
    public static List<CompletionMapArea> Areas(CompletionMap map, IEnumerable<CompletionStep> steps)
    {
        var byZone = steps.Where(s => s.Section != CompletionSection.Pokedex).ToLookup(s => map.Parent(s.Zone));
        return [.. map.Zones.Select(z => new CompletionMapArea(z, byZone[z.Zone].Count(s => s.Done), byZone[z.Zone].Count()))];
    }

    /// <summary>
    /// Étapes d'un lieu de la carte, sans le Pokédex, rangées par catégorie : d'abord celles du lieu, par sous-lieu
    /// (« Arène », « 2e étage » : le sous-lieu de la précision devient la catégorie, avec une majuscule ; le nom du lieu sans
    /// sous-lieu ; la nature de l'étape, « caché », « cadeau »..., reste sa précision), puis une catégorie par donjon ou
    /// bâtiment de la ville (Sylphe SARL dans Safrania), dont la précision reste entière (« 2e étage, caché »). Dans l'ordre de la
    /// visite : le lieu lui-même, ses autres sous-lieux dans l'ordre des tables, les étages en montant et les sous-sols en
    /// descendant, puis les donjons et bâtiments dans l'ordre de la carte, chacun dans l'ordre de ses étages.
    /// </summary>
    public static List<CompletionStep> ZoneSteps(CompletionMap map, IEnumerable<CompletionStep> steps, string zone)
    {
        var inside = map.Inside.Where(i => i.Parent == zone).Select(i => i.Zone).ToList();
        var chosen = steps.Where(s => s.Section != CompletionSection.Pokedex && (s.Zone == zone || inside.Contains(s.Zone)))
            .Select(s => (Step: s, Split: SplitDetail(s.Detail), Category: inside.IndexOf(s.Zone) + 1))
            .Select(s => (s.Step, s.Split, s.Category, Building: Building(s.Split.Place))).ToList();
        // Premier rang de chaque bâtiment dans sa section (la page montre une section à la fois) : l'ordre des tables
        var first = chosen.Select((s, i) => (Key: (s.Step.Section, s.Building.Name), Index: i))
            .GroupBy(s => s.Key).ToDictionary(g => g.Key, g => g.First().Index);
        return [.. chosen.OrderBy(s => s.Category).ThenBy(s => VisitRank(s.Split.Place))
            .ThenBy(s => first[(s.Step.Section, s.Building.Name)]).ThenBy(s => s.Building.Level) // tri stable : sinon l'ordre des tables
            .Select(s => s.Category > 0 ? s.Step
                : s.Step with { Zone = s.Split.Place is null ? zone : Capitalize(s.Split.Place), Detail = s.Split.Kind })];
    }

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
    /// SoulSilver : les personnages qui donnent ou échangent, le Pokémon prêté, les orbes, Arceus).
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
        "œuf, Centre Pokémon", "œuf, assistant du Prof. Orme"];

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
