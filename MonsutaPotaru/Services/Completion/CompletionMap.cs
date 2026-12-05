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
}

/// <summary>
/// Cartes des complétions (Kanto de Rouge, Bleu et Jaune ; Johto et Kanto d'Or, Argent et Cristal) : chaque lieu des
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
    /// <c>outils/completion_gen2_carte.py</c>. Le Lac Colère est une ellipse lisse (des arcs), pas un tracé de pixels.
    /// </summary>
    private static readonly string[] JohtoLand =
        [
            // Généré par outils/completion_gen2_carte.py : le continent, les îles, puis le Lac Colère (une ellipse lisse).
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
            "12.4375 L 6.1875 12.8125 L 6.5625 12.9375 L 6.9375 12.8125 L 6.9375 12.3125 Z M 13.55 3.1 A 1.95 1.35 0 1 0 " +
            "17.45 3.1 A 1.95 1.35 0 1 0 13.55 3.1 Z",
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

    /// <summary>
    /// Cartes du jeu, dans l'ordre des boutons : Kanto pour Rouge, Bleu et Jaune ; Johto puis Kanto pour Or, Argent et
    /// Cristal ; aucune pour les autres.
    /// </summary>
    public static IReadOnlyList<CompletionMap> For(LivingDexGame game) => game switch
    {
        LivingDexGame.Red or LivingDexGame.Blue or LivingDexGame.Yellow => [Kanto],
        LivingDexGame.Gold or LivingDexGame.Silver or LivingDexGame.Crystal => [Johto, Gen2Kanto],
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
    /// sept jours, des dresseurs qui changent avec le jour, reste avec le lieu).
    /// </summary>
    private static readonly HashSet<string> Kinds = ["caché", "cachés", "cadeau", "échange", "au choix", "premier combat",
        "second combat", "œuf", "distribution", "le vendredi", "chromatique", "errant dans Johto", "GS Ball",
        "Fratrie des sept jours"];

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
