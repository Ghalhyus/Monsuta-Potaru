using System.Globalization;

namespace MonsutaPotaru.Services;

/// <summary>
/// Cartes d'Alola (Soleil et Lune) : une carte par île (Mele-Mele, Akala, Ula-Ula, Poni ; choix de l'utilisateur), dessinée
/// d'après la carte du jeu lue dans la ROM de Soleil de l'utilisateur (<c>outils/completion_sl_carte.py</c> : une image par
/// île, une case = 8 pixels). Les routes sont des <b>courbes</b> qui suivent les chemins du jeu (demande de l'utilisateur :
/// les bandes droites ne suivaient pas les routes), reliées comme dans le guide des lieux de Pokébip (« À proximité ») ; un
/// lieu de passage entre deux autres (Abords d'Ekaeka, Ranch Ohana, les chemins de Poni…) est un chemin sans numéro, un lieu
/// au bout (grotte, ruines, mont) une pastille. Une courbe finit au milieu d'une ville ou d'une pastille (cachée dessous), ou
/// sur un point d'une autre route.
/// </summary>
public static partial class CompletionMaps
{
    /// <summary>Activités de la 7e génération dont l'étape va au lieu écrit dans sa précision (choix de l'utilisateur).</summary>
    private static readonly string[] AlolaActivities = ["Zygarde", "Scanner des Îles"];

    /// <summary>Une ville, par le milieu de son carré.</summary>
    private static CompletionMapZone TownAt(string zone, (double X, double Y) centre, double size, Side side) =>
        Town(zone, centre.X - 0.5, centre.Y - 0.5, size, side);

    /// <summary>Une route en courbe, son numéro à la moitié de sa longueur (décalé avec <c>with</c> s'il est sous une pastille).</summary>
    private static CompletionMapZone Road(int number, params (double X, double Y)[] points) =>
        Curved($"Route {number}", number.ToString(CultureInfo.InvariantCulture), points);

    /// <summary>Un chemin sans numéro (un lieu de passage : Abords d'Ekaeka, Prairie de Poni…), en courbe.</summary>
    private static CompletionMapZone Way(string zone, params (double X, double Y)[] points) => Curved(zone, "", points);

    private static CompletionMapZone Curved(string zone, string label, (double X, double Y)[] points)
    {
        var (x, y) = Halfway(points);
        return new(zone, CompletionMapShape.Road, [.. points.SelectMany(p => new[] { p.X, p.Y })], label, x, y);
    }

    /// <summary>Le point de la ligne brisée à la moitié de sa longueur.</summary>
    internal static (double X, double Y) Halfway((double X, double Y)[] points)
    {
        var lengths = points.Zip(points.Skip(1), (a, b) => Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2))).ToList();
        var half = lengths.Sum() / 2;
        var i = 0;
        while (i < lengths.Count - 1 && half > lengths[i])
            half -= lengths[i++];
        var t = lengths[i] == 0 ? 0 : half / lengths[i];
        return (points[i].X + (points[i + 1].X - points[i].X) * t, points[i].Y + (points[i + 1].Y - points[i].Y) * t);
    }

    /// <summary>Côte de Mele-Mele : généré par <c>outils/completion_sl_carte.py</c> (l'île, puis ses îlots).</summary>
    private static readonly string[] MeleMeleLand =
    [
        "M 11.391 2.125 L 11.266 2.156 L 11.109 2.219 L 10.922 2.312 L 10.703 2.438 L 10.523 2.555 L 10.383 2.664 " +
        "L 10.281 2.766 L 10.219 2.859 L 10.156 2.93 L 10.094 2.977 L 10.031 3 L 9.969 3 L 9.906 3.023 L 9.844 " +
        "3.07 L 9.781 3.141 L 9.719 3.234 L 9.578 3.297 L 9.359 3.328 L 9.062 3.328 L 8.688 3.297 L 8.391 3.289 L " +
        "8.172 3.305 L 8.031 3.344 L 7.969 3.406 L 7.891 3.453 L 7.797 3.484 L 7.688 3.5 L 7.562 3.5 L 7.422 " +
        "3.539 L 7.266 3.617 L 7.094 3.734 L 6.906 3.891 L 6.656 4.055 L 6.344 4.227 L 5.969 4.406 L 5.531 4.594 " +
        "L 5.172 4.781 L 4.891 4.969 L 4.688 5.156 L 4.562 5.344 L 4.43 5.492 L 4.289 5.602 L 4.141 5.672 L 3.984 " +
        "5.703 L 3.836 5.75 L 3.695 5.812 L 3.562 5.891 L 3.438 5.984 L 3.344 6.148 L 3.281 6.383 L 3.25 6.688 L " +
        "3.25 7.062 L 3.281 7.375 L 3.344 7.625 L 3.438 7.812 L 3.562 7.938 L 3.703 8.125 L 3.859 8.375 L 4.031 " +
        "8.688 L 4.219 9.062 L 4.359 9.438 L 4.453 9.812 L 4.5 10.188 L 4.5 10.562 L 4.438 10.922 L 4.312 11.266 " +
        "L 4.125 11.594 L 3.875 11.906 L 3.688 12.219 L 3.562 12.531 L 3.5 12.844 L 3.5 13.156 L 3.523 13.414 L " +
        "3.57 13.617 L 3.641 13.766 L 3.734 13.859 L 3.898 13.93 L 4.133 13.977 L 4.438 14 L 4.812 14 L 5.133 " +
        "14.047 L 5.398 14.141 L 5.609 14.281 L 5.766 14.469 L 5.953 14.609 L 6.172 14.703 L 6.422 14.75 L 6.703 " +
        "14.75 L 6.961 14.719 L 7.195 14.656 L 7.406 14.562 L 7.594 14.438 L 7.789 14.344 L 7.992 14.281 L 8.203 " +
        "14.25 L 8.422 14.25 L 8.609 14.266 L 8.766 14.297 L 8.891 14.344 L 8.984 14.406 L 9.047 14.555 L 9.078 " +
        "14.789 L 9.078 15.109 L 9.047 15.516 L 9.047 15.844 L 9.078 16.094 L 9.141 16.266 L 9.234 16.359 L 9.336 " +
        "16.422 L 9.445 16.453 L 9.562 16.453 L 9.688 16.422 L 9.789 16.383 L 9.867 16.336 L 9.922 16.281 L 9.953 " +
        "16.219 L 9.977 16.109 L 9.992 15.953 L 10 15.75 L 10 15.5 L 9.984 15.297 L 9.953 15.141 L 9.906 15.031 L " +
        "9.844 14.969 L 9.805 14.852 L 9.789 14.68 L 9.797 14.453 L 9.828 14.172 L 9.898 13.969 L 10.008 13.844 L " +
        "10.156 13.797 L 10.344 13.828 L 10.547 13.906 L 10.766 14.031 L 11 14.203 L 11.25 14.422 L 11.5 14.586 L " +
        "11.75 14.695 L 12 14.75 L 12.25 14.75 L 12.469 14.734 L 12.656 14.703 L 12.812 14.656 L 12.938 14.594 L " +
        "13.062 14.547 L 13.188 14.516 L 13.312 14.5 L 13.438 14.5 L 13.547 14.516 L 13.641 14.547 L 13.719 " +
        "14.594 L 13.781 14.656 L 13.812 14.773 L 13.812 14.945 L 13.781 15.172 L 13.719 15.453 L 13.75 15.758 L " +
        "13.875 16.086 L 14.094 16.438 L 14.406 16.812 L 14.688 17.117 L 14.938 17.352 L 15.156 17.516 L 15.344 " +
        "17.609 L 15.555 17.68 L 15.789 17.727 L 16.047 17.75 L 16.328 17.75 L 16.609 17.68 L 16.891 17.539 L " +
        "17.172 17.328 L 17.453 17.047 L 17.68 16.758 L 17.852 16.461 L 17.969 16.156 L 18.031 15.844 L 18.125 " +
        "15.602 L 18.25 15.43 L 18.406 15.328 L 18.594 15.297 L 18.781 15.234 L 18.969 15.141 L 19.156 15.016 L " +
        "19.344 14.859 L 19.523 14.664 L 19.695 14.43 L 19.859 14.156 L 20.016 13.844 L 20.133 13.562 L 20.211 " +
        "13.312 L 20.25 13.094 L 20.25 12.906 L 20.188 12.672 L 20.062 12.391 L 19.875 12.062 L 19.625 11.688 L " +
        "19.422 11.297 L 19.266 10.891 L 19.156 10.469 L 19.094 10.031 L 19.023 9.672 L 18.945 9.391 L 18.859 " +
        "9.188 L 18.766 9.062 L 18.648 8.945 L 18.508 8.836 L 18.344 8.734 L 18.156 8.641 L 17.852 8.578 L 17.43 " +
        "8.547 L 16.891 8.547 L 16.234 8.578 L 15.727 8.586 L 15.367 8.57 L 15.156 8.531 L 15.094 8.469 L 15.039 " +
        "8.328 L 14.992 8.109 L 14.953 7.812 L 14.922 7.438 L 14.867 7.133 L 14.789 6.898 L 14.688 6.734 L 14.562 " +
        "6.641 L 14.422 6.57 L 14.266 6.523 L 14.094 6.5 L 13.906 6.5 L 13.727 6.477 L 13.555 6.43 L 13.391 6.359 " +
        "L 13.234 6.266 L 13.125 6.172 L 13.062 6.078 L 13.047 5.984 L 13.078 5.891 L 13.188 5.812 L 13.375 5.75 " +
        "L 13.641 5.703 L 13.984 5.672 L 14.25 5.602 L 14.438 5.492 L 14.547 5.344 L 14.578 5.156 L 14.57 4.969 L " +
        "14.523 4.781 L 14.438 4.594 L 14.312 4.406 L 14.172 4.25 L 14.016 4.125 L 13.844 4.031 L 13.656 3.969 L " +
        "13.406 3.812 L 13.094 3.562 L 12.719 3.219 L 12.281 2.781 L 11.93 2.453 L 11.664 2.234 L 11.484 2.125 Z",
        "M 17.469 5.625 L 17.406 5.633 L 17.344 5.648 L 17.281 5.672 L 17.219 5.703 L 17.172 5.781 L 17.141 5.906 " +
        "L 17.125 6.078 L 17.125 6.297 L 17.148 6.469 L 17.195 6.594 L 17.266 6.672 L 17.359 6.703 L 17.445 6.703 " +
        "L 17.523 6.672 L 17.594 6.609 L 17.656 6.516 L 17.703 6.414 L 17.734 6.305 L 17.75 6.188 L 17.75 6.062 L " +
        "17.742 5.953 L 17.727 5.859 L 17.703 5.781 L 17.672 5.719 L 17.633 5.672 L 17.586 5.641 L 17.531 5.625 Z",
        "M 21.641 13.25 L 21.555 13.258 L 21.477 13.273 L 21.406 13.297 L 21.344 13.328 L 21.297 13.398 L 21.266 " +
        "13.508 L 21.25 13.656 L 21.25 13.844 L 21.273 14.008 L 21.32 14.148 L 21.391 14.266 L 21.484 14.359 L " +
        "21.578 14.422 L 21.672 14.453 L 21.766 14.453 L 21.859 14.422 L 21.953 14.383 L 22.047 14.336 L 22.141 " +
        "14.281 L 22.234 14.219 L 22.305 14.141 L 22.352 14.047 L 22.375 13.938 L 22.375 13.812 L 22.344 13.695 L " +
        "22.281 13.586 L 22.188 13.484 L 22.062 13.391 L 21.945 13.32 L 21.836 13.273 L 21.734 13.25 Z",
        "M 21.734 16 L 21.562 16.039 L 21.375 16.117 L 21.172 16.234 L 20.953 16.391 L 20.789 16.539 L 20.68 " +
        "16.68 L 20.625 16.812 L 20.625 16.938 L 20.672 17.031 L 20.766 17.094 L 20.906 17.125 L 21.094 17.125 L " +
        "21.297 17.094 L 21.516 17.031 L 21.75 16.938 L 22 16.812 L 22.188 16.695 L 22.312 16.586 L 22.375 16.484 " +
        "L 22.375 16.391 L 22.359 16.305 L 22.328 16.227 L 22.281 16.156 L 22.219 16.094 L 22.133 16.047 L 22.023 " +
        "16.016 L 21.891 16 Z",
    ];

    /// <summary>Côte de Akala : généré par <c>outils/completion_sl_carte.py</c> (l'île, puis ses îlots).</summary>
    private static readonly string[] AkalaLand =
    [
        "M 14.016 3.672 L 13.703 3.664 L 13.422 3.68 L 13.172 3.719 L 12.953 3.781 L 12.742 3.938 L 12.539 4.188 " +
        "L 12.344 4.531 L 12.156 4.969 L 11.969 5.305 L 11.781 5.539 L 11.594 5.672 L 11.406 5.703 L 11.188 5.773 " +
        "L 10.938 5.883 L 10.656 6.031 L 10.344 6.219 L 10.125 6.438 L 10 6.688 L 9.969 6.969 L 10.031 7.281 L " +
        "10.125 7.555 L 10.25 7.789 L 10.406 7.984 L 10.594 8.141 L 10.734 8.305 L 10.828 8.477 L 10.875 8.656 L " +
        "10.875 8.844 L 10.797 9.023 L 10.641 9.195 L 10.406 9.359 L 10.094 9.516 L 9.859 9.711 L 9.703 9.945 L " +
        "9.625 10.219 L 9.625 10.531 L 9.586 10.797 L 9.508 11.016 L 9.391 11.188 L 9.234 11.312 L 9.109 11.43 L " +
        "9.016 11.539 L 8.953 11.641 L 8.922 11.734 L 8.852 11.828 L 8.742 11.922 L 8.594 12.016 L 8.406 12.109 L " +
        "8.266 12.227 L 8.172 12.367 L 8.125 12.531 L 8.125 12.719 L 8.109 12.875 L 8.078 13 L 8.031 13.094 L " +
        "7.969 13.156 L 7.922 13.227 L 7.891 13.305 L 7.875 13.391 L 7.875 13.484 L 7.898 13.586 L 7.945 13.695 L " +
        "8.016 13.812 L 8.109 13.938 L 8.18 14.07 L 8.227 14.211 L 8.25 14.359 L 8.25 14.516 L 8.273 14.656 L " +
        "8.32 14.781 L 8.391 14.891 L 8.484 14.984 L 8.555 15.078 L 8.602 15.172 L 8.625 15.266 L 8.625 15.359 L " +
        "8.547 15.469 L 8.391 15.594 L 8.156 15.734 L 7.844 15.891 L 7.586 16.039 L 7.383 16.18 L 7.234 16.312 L " +
        "7.141 16.438 L 7.07 16.672 L 7.023 17.016 L 7 17.469 L 7 18.031 L 6.977 18.477 L 6.93 18.805 L 6.859 " +
        "19.016 L 6.766 19.109 L 6.602 19.188 L 6.367 19.25 L 6.062 19.297 L 5.688 19.328 L 5.398 19.383 L 5.195 " +
        "19.461 L 5.078 19.562 L 5.047 19.688 L 5.055 19.805 L 5.102 19.914 L 5.188 20.016 L 5.312 20.109 L 5.406 " +
        "20.203 L 5.469 20.297 L 5.5 20.391 L 5.5 20.484 L 5.43 20.586 L 5.289 20.695 L 5.078 20.812 L 4.797 " +
        "20.938 L 4.562 21.062 L 4.375 21.188 L 4.234 21.312 L 4.141 21.438 L 4.086 21.562 L 4.07 21.688 L 4.094 " +
        "21.812 L 4.156 21.938 L 4.203 22.109 L 4.234 22.328 L 4.25 22.594 L 4.25 22.906 L 4.227 23.172 L 4.18 " +
        "23.391 L 4.109 23.562 L 4.016 23.688 L 3.945 23.805 L 3.898 23.914 L 3.875 24.016 L 3.875 24.109 L 3.891 " +
        "24.195 L 3.922 24.273 L 3.969 24.344 L 4.031 24.406 L 4.125 24.445 L 4.25 24.461 L 4.406 24.453 L 4.594 " +
        "24.422 L 4.828 24.484 L 5.109 24.641 L 5.438 24.891 L 5.812 25.234 L 6.156 25.508 L 6.469 25.711 L 6.75 " +
        "25.844 L 7 25.906 L 7.234 25.984 L 7.453 26.078 L 7.656 26.188 L 7.844 26.312 L 8.062 26.406 L 8.312 " +
        "26.469 L 8.594 26.5 L 8.906 26.5 L 9.156 26.484 L 9.344 26.453 L 9.469 26.406 L 9.531 26.344 L 9.742 " +
        "26.297 L 10.102 26.266 L 10.609 26.25 L 11.266 26.25 L 11.797 26.211 L 12.203 26.133 L 12.484 26.016 L " +
        "12.641 25.859 L 12.766 25.656 L 12.859 25.406 L 12.922 25.109 L 12.953 24.766 L 13.047 24.43 L 13.203 " +
        "24.102 L 13.422 23.781 L 13.703 23.469 L 13.914 23.211 L 14.055 23.008 L 14.125 22.859 L 14.125 22.766 L " +
        "14.094 22.672 L 14.031 22.578 L 13.938 22.484 L 13.812 22.391 L 13.648 22.227 L 13.445 21.992 L 13.203 " +
        "21.688 L 12.922 21.312 L 12.711 20.992 L 12.57 20.727 L 12.5 20.516 L 12.5 20.359 L 12.516 20.211 L " +
        "12.547 20.07 L 12.594 19.938 L 12.656 19.812 L 12.758 19.68 L 12.898 19.539 L 13.078 19.391 L 13.297 " +
        "19.234 L 13.508 19.125 L 13.711 19.062 L 13.906 19.047 L 14.094 19.078 L 14.273 19.18 L 14.445 19.352 L " +
        "14.609 19.594 L 14.766 19.906 L 14.914 20.172 L 15.055 20.391 L 15.188 20.562 L 15.312 20.688 L 15.445 " +
        "20.789 L 15.586 20.867 L 15.734 20.922 L 15.891 20.953 L 16.055 21.008 L 16.227 21.086 L 16.406 21.188 L " +
        "16.594 21.312 L 16.766 21.406 L 16.922 21.469 L 17.062 21.5 L 17.188 21.5 L 17.297 21.516 L 17.391 " +
        "21.547 L 17.469 21.594 L 17.531 21.656 L 17.641 21.695 L 17.797 21.711 L 18 21.703 L 18.25 21.672 L " +
        "18.562 21.523 L 18.938 21.258 L 19.375 20.875 L 19.875 20.375 L 20.258 19.844 L 20.523 19.281 L 20.672 " +
        "18.688 L 20.703 18.062 L 20.695 17.547 L 20.648 17.141 L 20.562 16.844 L 20.438 16.656 L 20.344 16.469 L " +
        "20.281 16.281 L 20.25 16.094 L 20.25 15.906 L 20.219 15.719 L 20.156 15.531 L 20.062 15.344 L 19.938 " +
        "15.156 L 19.844 14.891 L 19.781 14.547 L 19.75 14.125 L 19.75 13.625 L 19.719 13.203 L 19.656 12.859 L " +
        "19.562 12.594 L 19.438 12.406 L 19.344 12.156 L 19.281 11.844 L 19.25 11.469 L 19.25 11.031 L 19.273 " +
        "10.656 L 19.32 10.344 L 19.391 10.094 L 19.484 9.906 L 19.578 9.742 L 19.672 9.602 L 19.766 9.484 L " +
        "19.859 9.391 L 19.945 9.32 L 20.023 9.273 L 20.094 9.25 L 20.156 9.25 L 20.203 9.383 L 20.234 9.648 L " +
        "20.25 10.047 L 20.25 10.578 L 20.266 10.992 L 20.297 11.289 L 20.344 11.469 L 20.406 11.531 L 20.539 " +
        "11.57 L 20.742 11.586 L 21.016 11.578 L 21.359 11.547 L 21.656 11.484 L 21.906 11.391 L 22.109 11.266 L " +
        "22.266 11.109 L 22.391 10.898 L 22.484 10.633 L 22.547 10.312 L 22.578 9.938 L 22.578 9.633 L 22.547 " +
        "9.398 L 22.484 9.234 L 22.391 9.141 L 22.305 9.07 L 22.227 9.023 L 22.156 9 L 22.094 9 L 22.008 8.945 L " +
        "21.898 8.836 L 21.766 8.672 L 21.609 8.453 L 21.43 8.281 L 21.227 8.156 L 21 8.078 L 20.75 8.047 L " +
        "20.555 7.992 L 20.414 7.914 L 20.328 7.812 L 20.297 7.688 L 20.234 7.57 L 20.141 7.461 L 20.016 7.359 L " +
        "19.859 7.266 L 19.719 7.117 L 19.594 6.914 L 19.484 6.656 L 19.391 6.344 L 19.266 6.055 L 19.109 5.789 L " +
        "18.922 5.547 L 18.703 5.328 L 18.508 5.094 L 18.336 4.844 L 18.188 4.578 L 18.062 4.297 L 17.859 4.078 L " +
        "17.578 3.922 L 17.219 3.828 L 16.781 3.797 L 16.438 3.789 L 16.188 3.805 L 16.031 3.844 L 15.969 3.906 L " +
        "15.875 3.953 L 15.75 3.984 L 15.594 4 L 15.406 4 L 15.25 3.984 L 15.125 3.953 L 15.031 3.906 L 14.969 " +
        "3.844 L 14.836 3.789 L 14.633 3.742 L 14.359 3.703 Z",
        "M 9.531 8.547 L 9.367 8.531 L 9.227 8.531 L 9.109 8.547 L 9.016 8.578 L 8.938 8.633 L 8.875 8.711 L " +
        "8.828 8.812 L 8.797 8.938 L 8.812 9.031 L 8.875 9.094 L 8.984 9.125 L 9.141 9.125 L 9.289 9.117 L 9.43 " +
        "9.102 L 9.562 9.078 L 9.688 9.047 L 9.789 9 L 9.867 8.938 L 9.922 8.859 L 9.953 8.766 L 9.93 8.688 L " +
        "9.852 8.625 L 9.719 8.578 Z",
        "M 20.469 20.922 L 20.398 20.914 L 20.32 20.93 L 20.234 20.969 L 20.141 21.031 L 20.086 21.109 L 20.07 " +
        "21.203 L 20.094 21.312 L 20.156 21.438 L 20.227 21.523 L 20.305 21.57 L 20.391 21.578 L 20.484 21.547 L " +
        "20.555 21.492 L 20.602 21.414 L 20.625 21.312 L 20.625 21.188 L 20.609 21.086 L 20.578 21.008 L 20.531 " +
        "20.953 Z",
    ];

    /// <summary>Côte de Ula-Ula : généré par <c>outils/completion_sl_carte.py</c> (l'île, puis ses îlots).</summary>
    private static readonly string[] UlaUlaLand =
    [
        "M 3.328 1.5 L 3.109 1.531 L 2.891 1.594 L 2.672 1.688 L 2.453 1.812 L 2.281 1.93 L 2.156 2.039 L 2.078 " +
        "2.141 L 2.047 2.234 L 1.984 2.336 L 1.891 2.445 L 1.766 2.562 L 1.609 2.688 L 1.5 2.875 L 1.438 3.125 L " +
        "1.422 3.438 L 1.453 3.812 L 1.461 4.109 L 1.445 4.328 L 1.406 4.469 L 1.344 4.531 L 1.305 4.633 L 1.289 " +
        "4.773 L 1.297 4.953 L 1.328 5.172 L 1.398 5.359 L 1.508 5.516 L 1.656 5.641 L 1.844 5.734 L 2.031 5.852 " +
        "L 2.219 5.992 L 2.406 6.156 L 2.594 6.344 L 2.75 6.484 L 2.875 6.578 L 2.969 6.625 L 3.031 6.625 L 3.102 " +
        "6.656 L 3.18 6.719 L 3.266 6.812 L 3.359 6.938 L 3.398 7.094 L 3.383 7.281 L 3.312 7.5 L 3.188 7.75 L " +
        "3.094 8.047 L 3.031 8.391 L 3 8.781 L 3 9.219 L 2.969 9.594 L 2.906 9.906 L 2.812 10.156 L 2.688 10.344 " +
        "L 2.594 10.516 L 2.531 10.672 L 2.5 10.812 L 2.5 10.938 L 2.477 11.055 L 2.43 11.164 L 2.359 11.266 L " +
        "2.266 11.359 L 2.18 11.484 L 2.102 11.641 L 2.031 11.828 L 1.969 12.047 L 1.93 12.312 L 1.914 12.625 L " +
        "1.922 12.984 L 1.953 13.391 L 1.992 13.711 L 2.039 13.945 L 2.094 14.094 L 2.156 14.156 L 2.203 14.242 L " +
        "2.234 14.352 L 2.25 14.484 L 2.25 14.641 L 2.234 14.773 L 2.203 14.883 L 2.156 14.969 L 2.094 15.031 L " +
        "2.047 15.141 L 2.016 15.297 L 2 15.5 L 2 15.75 L 2.039 15.977 L 2.117 16.18 L 2.234 16.359 L 2.391 " +
        "16.516 L 2.602 16.625 L 2.867 16.688 L 3.188 16.703 L 3.562 16.672 L 3.953 16.727 L 4.359 16.867 L 4.781 " +
        "17.094 L 5.219 17.406 L 5.547 17.719 L 5.766 18.031 L 5.875 18.344 L 5.875 18.656 L 5.891 18.914 L 5.922 " +
        "19.117 L 5.969 19.266 L 6.031 19.359 L 6.078 19.469 L 6.109 19.594 L 6.125 19.734 L 6.125 19.891 L 6.078 " +
        "20.039 L 5.984 20.18 L 5.844 20.312 L 5.656 20.438 L 5.508 20.57 L 5.398 20.711 L 5.328 20.859 L 5.297 " +
        "21.016 L 5.32 21.188 L 5.398 21.375 L 5.531 21.578 L 5.719 21.797 L 5.867 22.055 L 5.977 22.352 L 6.047 " +
        "22.688 L 6.078 23.062 L 6.188 23.359 L 6.375 23.578 L 6.641 23.719 L 6.984 23.781 L 7.305 23.93 L 7.602 " +
        "24.164 L 7.875 24.484 L 8.125 24.891 L 8.352 25.211 L 8.555 25.445 L 8.734 25.594 L 8.891 25.656 L 9.086 " +
        "25.703 L 9.32 25.734 L 9.594 25.75 L 9.906 25.75 L 10.219 25.672 L 10.531 25.516 L 10.844 25.281 L " +
        "11.156 24.969 L 11.406 24.625 L 11.594 24.25 L 11.719 23.844 L 11.781 23.406 L 11.922 23.094 L 12.141 " +
        "22.906 L 12.438 22.844 L 12.812 22.906 L 13.141 22.922 L 13.422 22.891 L 13.656 22.812 L 13.844 22.688 L " +
        "14.031 22.594 L 14.219 22.531 L 14.406 22.5 L 14.594 22.5 L 14.781 22.469 L 14.969 22.406 L 15.156 " +
        "22.312 L 15.344 22.188 L 15.594 22.078 L 15.906 21.984 L 16.281 21.906 L 16.719 21.844 L 17.125 21.758 L " +
        "17.5 21.648 L 17.844 21.516 L 18.156 21.359 L 18.492 21.25 L 18.852 21.188 L 19.234 21.172 L 19.641 " +
        "21.203 L 20 21.164 L 20.312 21.055 L 20.578 20.875 L 20.797 20.625 L 20.992 20.422 L 21.164 20.266 L " +
        "21.312 20.156 L 21.438 20.094 L 21.539 19.953 L 21.617 19.734 L 21.672 19.438 L 21.703 19.062 L 21.742 " +
        "18.766 L 21.789 18.547 L 21.844 18.406 L 21.906 18.344 L 21.953 18.211 L 21.984 18.008 L 22 17.734 L 22 " +
        "17.391 L 21.969 17.094 L 21.906 16.844 L 21.812 16.641 L 21.688 16.484 L 21.594 16.336 L 21.531 16.195 L " +
        "21.5 16.062 L 21.5 15.938 L 21.477 15.789 L 21.43 15.617 L 21.359 15.422 L 21.266 15.203 L 21.164 15.008 " +
        "L 21.055 14.836 L 20.938 14.688 L 20.812 14.562 L 20.656 14.453 L 20.469 14.359 L 20.25 14.281 L 20 " +
        "14.219 L 19.781 14.133 L 19.594 14.023 L 19.438 13.891 L 19.312 13.734 L 19.195 13.609 L 19.086 13.516 L " +
        "18.984 13.453 L 18.891 13.422 L 18.82 13.375 L 18.773 13.312 L 18.75 13.234 L 18.75 13.141 L 18.789 " +
        "13.031 L 18.867 12.906 L 18.984 12.766 L 19.141 12.609 L 19.258 12.461 L 19.336 12.32 L 19.375 12.188 L " +
        "19.375 12.062 L 19.312 11.961 L 19.188 11.883 L 19 11.828 L 18.75 11.797 L 18.531 11.75 L 18.344 11.688 " +
        "L 18.188 11.609 L 18.062 11.516 L 17.914 11.438 L 17.742 11.375 L 17.547 11.328 L 17.328 11.297 L 17.148 " +
        "11.242 L 17.008 11.164 L 16.906 11.062 L 16.844 10.938 L 16.789 10.711 L 16.742 10.383 L 16.703 9.953 L " +
        "16.672 9.422 L 16.547 9.023 L 16.328 8.758 L 16.016 8.625 L 15.609 8.625 L 15.289 8.594 L 15.055 8.531 L " +
        "14.906 8.438 L 14.844 8.312 L 14.766 8.195 L 14.672 8.086 L 14.562 7.984 L 14.438 7.891 L 14.242 7.812 L " +
        "13.977 7.75 L 13.641 7.703 L 13.234 7.672 L 12.922 7.586 L 12.703 7.445 L 12.578 7.25 L 12.547 7 L " +
        "12.547 6.781 L 12.578 6.594 L 12.641 6.438 L 12.734 6.312 L 12.805 6.172 L 12.852 6.016 L 12.875 5.844 L " +
        "12.875 5.656 L 12.859 5.5 L 12.828 5.375 L 12.781 5.281 L 12.719 5.219 L 12.391 5.164 L 11.797 5.117 L " +
        "10.938 5.078 L 9.812 5.047 L 8.953 5.008 L 8.359 4.961 L 8.031 4.906 L 7.969 4.844 L 7.852 4.797 L 7.68 " +
        "4.766 L 7.453 4.75 L 7.172 4.75 L 6.914 4.711 L 6.68 4.633 L 6.469 4.516 L 6.281 4.359 L 6.102 4.164 L " +
        "5.93 3.93 L 5.766 3.656 L 5.609 3.344 L 5.43 3.039 L 5.227 2.742 L 5 2.453 L 4.75 2.172 L 4.531 1.945 L " +
        "4.344 1.773 L 4.188 1.656 L 4.062 1.594 L 3.914 1.547 L 3.742 1.516 L 3.547 1.5 Z",
        "M 2.297 17.422 L 1.867 17.43 L 1.539 17.477 L 1.312 17.562 L 1.188 17.688 L 1.102 17.812 L 1.055 17.938 " +
        "L 1.047 18.062 L 1.078 18.188 L 1.18 18.289 L 1.352 18.367 L 1.594 18.422 L 1.906 18.453 L 2.156 18.461 " +
        "L 2.344 18.445 L 2.469 18.406 L 2.531 18.344 L 2.602 18.297 L 2.68 18.266 L 2.766 18.25 L 2.859 18.25 L " +
        "2.977 18.234 L 3.117 18.203 L 3.281 18.156 L 3.469 18.094 L 3.602 18.016 L 3.68 17.922 L 3.703 17.812 L " +
        "3.672 17.688 L 3.516 17.586 L 3.234 17.508 L 2.828 17.453 Z",
        "M 3.938 19.297 L 3.82 19.281 L 3.711 19.281 L 3.609 19.297 L 3.516 19.328 L 3.414 19.383 L 3.305 19.461 " +
        "L 3.188 19.562 L 3.062 19.688 L 2.969 19.797 L 2.906 19.891 L 2.875 19.969 L 2.875 20.031 L 2.898 20.117 " +
        "L 2.945 20.227 L 3.016 20.359 L 3.109 20.516 L 3.164 20.68 L 3.18 20.852 L 3.156 21.031 L 3.094 21.219 L " +
        "3.094 21.375 L 3.156 21.5 L 3.281 21.594 L 3.469 21.656 L 3.625 21.734 L 3.75 21.828 L 3.844 21.938 L " +
        "3.906 22.062 L 3.969 22.18 L 4.031 22.289 L 4.094 22.391 L 4.156 22.484 L 4.219 22.555 L 4.281 22.602 L " +
        "4.344 22.625 L 4.406 22.625 L 4.469 22.609 L 4.531 22.578 L 4.594 22.531 L 4.656 22.469 L 4.703 22.375 L " +
        "4.734 22.25 L 4.75 22.094 L 4.75 21.906 L 4.734 21.75 L 4.703 21.625 L 4.656 21.531 L 4.594 21.469 L " +
        "4.547 21.375 L 4.516 21.25 L 4.5 21.094 L 4.5 20.906 L 4.484 20.75 L 4.453 20.625 L 4.406 20.531 L 4.344 " +
        "20.469 L 4.297 20.359 L 4.266 20.203 L 4.25 20 L 4.25 19.75 L 4.219 19.555 L 4.156 19.414 L 4.062 19.328 " +
        "Z",
        "M 2.438 19.594 L 2.312 19.562 L 2.188 19.562 L 2.062 19.594 L 1.938 19.656 L 1.844 19.727 L 1.781 19.805 " +
        "L 1.75 19.891 L 1.75 19.984 L 1.781 20.07 L 1.844 20.148 L 1.938 20.219 L 2.062 20.281 L 2.188 20.305 L " +
        "2.312 20.289 L 2.438 20.234 L 2.562 20.141 L 2.656 20.055 L 2.719 19.977 L 2.75 19.906 L 2.75 19.844 L " +
        "2.719 19.781 L 2.656 19.719 L 2.562 19.656 Z",
    ];

    /// <summary>Côte de Poni : généré par <c>outils/completion_sl_carte.py</c> (l'île, puis ses îlots).</summary>
    private static readonly string[] PoniLand =
    [
        "M 14.234 0.875 L 14.086 0.906 L 13.945 0.969 L 13.812 1.062 L 13.688 1.188 L 13.602 1.359 L 13.555 1.578 " +
        "L 13.547 1.844 L 13.578 2.156 L 13.586 2.422 L 13.57 2.641 L 13.531 2.812 L 13.469 2.938 L 13.375 3.078 " +
        "L 13.25 3.234 L 13.094 3.406 L 12.906 3.594 L 12.742 3.797 L 12.602 4.016 L 12.484 4.25 L 12.391 4.5 L " +
        "12.289 4.711 L 12.18 4.883 L 12.062 5.016 L 11.938 5.109 L 11.836 5.227 L 11.758 5.367 L 11.703 5.531 L " +
        "11.672 5.719 L 11.602 5.883 L 11.492 6.023 L 11.344 6.141 L 11.156 6.234 L 10.977 6.352 L 10.805 6.492 L " +
        "10.641 6.656 L 10.484 6.844 L 10.352 6.984 L 10.242 7.078 L 10.156 7.125 L 10.094 7.125 L 10.047 7.141 L " +
        "10.016 7.172 L 10 7.219 L 10 7.281 L 9.984 7.336 L 9.953 7.383 L 9.906 7.422 L 9.844 7.453 L 9.797 7.531 " +
        "L 9.766 7.656 L 9.75 7.828 L 9.75 8.047 L 9.734 8.227 L 9.703 8.367 L 9.656 8.469 L 9.594 8.531 L 9.555 " +
        "8.656 L 9.539 8.844 L 9.547 9.094 L 9.578 9.406 L 9.648 9.648 L 9.758 9.82 L 9.906 9.922 L 10.094 9.953 " +
        "L 10.242 10 L 10.352 10.062 L 10.422 10.141 L 10.453 10.234 L 10.445 10.336 L 10.398 10.445 L 10.312 " +
        "10.562 L 10.188 10.688 L 10.117 10.875 L 10.102 11.125 L 10.141 11.438 L 10.234 11.812 L 10.242 12.102 L " +
        "10.164 12.305 L 10 12.422 L 9.75 12.453 L 9.555 12.5 L 9.414 12.562 L 9.328 12.641 L 9.297 12.734 L " +
        "9.344 12.82 L 9.469 12.898 L 9.672 12.969 L 9.953 13.031 L 10.18 13.195 L 10.352 13.461 L 10.469 13.828 " +
        "L 10.531 14.297 L 10.625 14.648 L 10.75 14.883 L 10.906 15 L 11.094 15 L 11.25 14.984 L 11.375 14.953 L " +
        "11.469 14.906 L 11.531 14.844 L 11.578 14.758 L 11.609 14.648 L 11.625 14.516 L 11.625 14.359 L 11.641 " +
        "14.234 L 11.672 14.141 L 11.719 14.078 L 11.781 14.047 L 11.812 13.969 L 11.812 13.844 L 11.781 13.672 L " +
        "11.719 13.453 L 11.734 13.289 L 11.828 13.18 L 12 13.125 L 12.25 13.125 L 12.477 13.109 L 12.68 13.078 L " +
        "12.859 13.031 L 13.016 12.969 L 13.125 12.898 L 13.188 12.82 L 13.203 12.734 L 13.172 12.641 L 13.055 " +
        "12.562 L 12.852 12.5 L 12.562 12.453 L 12.188 12.422 L 11.906 12.367 L 11.719 12.289 L 11.625 12.188 L " +
        "11.625 12.062 L 11.664 11.93 L 11.742 11.789 L 11.859 11.641 L 12.016 11.484 L 12.125 11.32 L 12.188 " +
        "11.148 L 12.203 10.969 L 12.172 10.781 L 12.164 10.625 L 12.18 10.5 L 12.219 10.406 L 12.281 10.344 L " +
        "12.352 10.305 L 12.43 10.289 L 12.516 10.297 L 12.609 10.328 L 12.695 10.367 L 12.773 10.414 L 12.844 " +
        "10.469 L 12.906 10.531 L 12.961 10.641 L 13.008 10.797 L 13.047 11 L 13.078 11.25 L 13.133 11.461 L " +
        "13.211 11.633 L 13.312 11.766 L 13.438 11.859 L 13.703 11.945 L 14.109 12.023 L 14.656 12.094 L 15.344 " +
        "12.156 L 15.906 12.242 L 16.344 12.352 L 16.656 12.484 L 16.844 12.641 L 17.047 12.758 L 17.266 12.836 L " +
        "17.5 12.875 L 17.75 12.875 L 17.953 12.891 L 18.109 12.922 L 18.219 12.969 L 18.281 13.031 L 18.367 " +
        "13.078 L 18.477 13.109 L 18.609 13.125 L 18.766 13.125 L 18.898 13.102 L 19.008 13.055 L 19.094 12.984 L " +
        "19.156 12.891 L 19.25 12.812 L 19.375 12.75 L 19.531 12.703 L 19.719 12.672 L 19.883 12.602 L 20.023 " +
        "12.492 L 20.141 12.344 L 20.234 12.156 L 20.367 11.969 L 20.539 11.781 L 20.75 11.594 L 21 11.406 L " +
        "21.211 11.219 L 21.383 11.031 L 21.516 10.844 L 21.609 10.656 L 21.68 10.406 L 21.727 10.094 L 21.75 " +
        "9.719 L 21.75 9.281 L 21.766 8.93 L 21.797 8.664 L 21.844 8.484 L 21.906 8.391 L 21.953 8.281 L 21.984 " +
        "8.156 L 22 8.016 L 22 7.859 L 22.039 7.68 L 22.117 7.477 L 22.234 7.25 L 22.391 7 L 22.508 6.766 L " +
        "22.586 6.547 L 22.625 6.344 L 22.625 6.156 L 22.602 5.984 L 22.555 5.828 L 22.484 5.688 L 22.391 5.562 L " +
        "22.32 5.438 L 22.273 5.312 L 22.25 5.188 L 22.25 5.062 L 22.18 4.859 L 22.039 4.578 L 21.828 4.219 L " +
        "21.547 3.781 L 21.242 3.445 L 20.914 3.211 L 20.562 3.078 L 20.188 3.047 L 19.844 2.969 L 19.531 2.844 L " +
        "19.25 2.672 L 19 2.453 L 18.719 2.312 L 18.406 2.25 L 18.062 2.266 L 17.688 2.359 L 17.383 2.406 L " +
        "17.148 2.406 L 16.984 2.359 L 16.891 2.266 L 16.805 2.148 L 16.727 2.008 L 16.656 1.844 L 16.594 1.656 L " +
        "16.461 1.508 L 16.258 1.398 L 15.984 1.328 L 15.641 1.297 L 15.352 1.25 L 15.117 1.188 L 14.938 1.109 L " +
        "14.812 1.016 L 14.68 0.945 L 14.539 0.898 L 14.391 0.875 Z",
        "M 6.188 10.375 L 6.062 10.398 L 5.938 10.445 L 5.812 10.516 L 5.688 10.609 L 5.594 10.695 L 5.531 10.773 " +
        "L 5.5 10.844 L 5.5 10.906 L 5.477 10.977 L 5.43 11.055 L 5.359 11.141 L 5.266 11.234 L 5.133 11.312 L " +
        "4.961 11.375 L 4.75 11.422 L 4.5 11.453 L 4.289 11.5 L 4.117 11.562 L 3.984 11.641 L 3.891 11.734 L " +
        "3.828 11.852 L 3.797 11.992 L 3.797 12.156 L 3.828 12.344 L 3.875 12.508 L 3.938 12.648 L 4.016 12.766 L " +
        "4.109 12.859 L 4.211 12.93 L 4.32 12.977 L 4.438 13 L 4.562 13 L 4.664 12.969 L 4.742 12.906 L 4.797 " +
        "12.812 L 4.828 12.688 L 4.891 12.555 L 4.984 12.414 L 5.109 12.266 L 5.266 12.109 L 5.453 11.992 L 5.672 " +
        "11.914 L 5.922 11.875 L 6.203 11.875 L 6.438 11.844 L 6.625 11.781 L 6.766 11.688 L 6.859 11.562 L 6.914 " +
        "11.422 L 6.93 11.266 L 6.906 11.094 L 6.844 10.906 L 6.781 10.75 L 6.719 10.625 L 6.656 10.531 L 6.594 " +
        "10.469 L 6.516 10.422 L 6.422 10.391 L 6.312 10.375 Z",
    ];

    // Mele-Mele : villes, croisements et bouts des routes (en cases)
    private static readonly (double X, double Y) Ekaeka = (7.5, 12.5), Lilii = (11, 7.25), Route1Abords = (17.2, 12.3),
        Route1Route3 = (14.3, 10.07), Route2Route3 = (9.7, 3.6), RuinesConflit = (11.3, 4.9);

    /// <summary>
    /// Mele-Mele : Lili'i et Ekaeka ; la Route 1 descend de Lili'i par l'est jusqu'aux Abords d'Ekaeka (un chemin, qui
    /// revient à Ekaeka par la grande rue en diagonale) ; la Route 2 monte d'Ekaeka par sa rue ouest ; la Route 3 relie la
    /// Route 1 à la Route 2 par le nord. Le Jardin de Mele-Mele, la Grotte Verlamer et la Baie de Kala'e (par la grotte), la
    /// Colline Dicarat (le cratère) et la Mer de Mele-Mele à part ; le Paradis Æther dans la mer, au sud (choix de
    /// l'utilisateur : où le met la vue d'ensemble du jeu). La Caldeira Toutofon dans la Colline Dicarat.
    /// </summary>
    public static readonly CompletionMap MeleMele = new("Mele-Mele", 2, 1, 23, 20, MeleMeleLand,
        [
            Road(1, Lilii, (10.6, 8.8), (11.6, 9.8), Route1Route3, (16.5, 10.1), (17.1, 11.2), Route1Abords) with { LabelX = 12.6, LabelY = 10 },
            Road(2, Ekaeka, (5.6, 11.2), (4.9, 9.2), (4.8, 7.4), (4.9, 5.5), (6.6, 5.2), (8.6, 5.0), Route2Route3) with { LabelX = 4.9, LabelY = 9.2 },
            Road(3, Route1Route3, (14.2, 8.6), (13.6, 6.8), (13.3, 4.6), (12.8, 2.9), (11, 2.7), Route2Route3) with { LabelX = 13.6, LabelY = 6.8 },
            Way("Abords d'Ekaeka", Route1Abords, (15.8, 13.4), (13.6, 13.3), (11.6, 12.3), (9.5, 11.9), Ekaeka),
            Way("Sentier de Mahalo", Lilii, (11.1, 6.0), RuinesConflit),
            TownAt("Ekaeka", Ekaeka, 1.3, Side.Below),
            TownAt("Lili'i", Lilii, 1, Side.Left),
            Spot("Colline Dicarat", 16.7, 16.9, Side.Below),
            Spot("Mer de Mele-Mele", 21.5, 15.6, Side.Below),
            Spot("Paradis Æther", 12, 19.6, Side.Above),
            Spot("Cimetière d'Ekaeka", 4.8, 7.4, Side.Right),
            Spot("Champ de Baies", 6.6, 5.2, Side.Below),
            Spot("Grotte Verdoyante", 8.6, 5.0, Side.Below),
            Spot("Jardin de Mele-Mele", 12.2, 3.9, Side.Left),
            Spot("Grotte Verlamer", 12.4, 5.7, Side.Below),
            Spot("Baie de Kala'e", 14.9, 7.4, Side.Right),
            Spot("Ruines du Conflit", RuinesConflit.X, RuinesConflit.Y, Side.Left),
        ],
        [("Caldeira Toutofon", "Colline Dicarat")]) { Activities = AlolaActivities };

    // Akala
    private static readonly (double X, double Y) Hoohale = (9.2, 18.7), Ohana = (12.1, 13.75), Konikoni = (5.5, 22.9),
        RanchRoute5 = (12.2, 10.8), OhanaRanch = (12.2, 11.6), Route5Route8 = (12.2, 7.3), Route8Route7 = (18.8, 8.1), Route6Rue = (13.5, 15.3),
        RueRoute7 = (17.8, 14.0), Route9Tunnel = (7.0, 22.65), Route9Memento = (11, 23.6), MementoCote = (11.4, 24.6),
        RuinesEveil = (13.2, 23.8);

    /// <summary>
    /// Akala : la boucle Ho'ohale, Route 4, Ohana, Ranch Ohana (un chemin), Route 5, Route 8 (en haut), Route 7 (côte est),
    /// Rue du Dôme Royal (un chemin), Route 6 jusqu'à Ho'ohale ; le Tunnel Taupiqueur (un chemin) de Ho'ohale à la Route 9,
    /// près de Konikoni ; de la Route 9, la Colline Memento et la Côte Reculée d'Akala (des chemins) jusqu'aux Ruines de
    /// l'Éveil ; la Plage Hano-Hano (un chemin, à l'est de Ho'ohale, sur la rive nord de la baie). Pastilles : la Colline
    /// Clapotis (les bassins à l'ouest d'Ohana, par la Route 5), le Parc Volcanique (Route 7), la Jungle Sombrefeuille (par
    /// la Route 8). Le Dôme Royal dans sa rue, le Club Hano-Hano dans sa plage.
    /// </summary>
    public static readonly CompletionMap Akala = new("Akala", 3, 3, 20, 24, AkalaLand,
        [
            Road(4, Hoohale, (9.8, 16.8), (11.6, 15.5), Ohana),
            Road(5, RanchRoute5, (12.1, 9.2), Route5Route8),
            Road(6, Hoohale, (11.2, 17.9), (13.2, 17.5), Route6Rue, (13.3, 13.2), (13.0, 12.1), OhanaRanch),
            Road(7, Route8Route7, (19.9, 10), (19.6, 12.1), RueRoute7),
            Road(8, Route5Route8, (12.4, 5.3), (13, 4.2), (14.6, 3.7), (17.1, 4.1), (17.7, 6.2), Route8Route7),
            Road(9, Konikoni, Route9Tunnel, (9.3, 22.9), Route9Memento),
            Way("Ranch Ohana", Ohana, OhanaRanch, RanchRoute5),
            Way("Rue du Dôme Royal", Route6Rue, (15, 14.6), (16.5, 14.6), RueRoute7),
            Way("Tunnel Taupiqueur", Hoohale, (8.3, 20.4), (7.3, 21.6), Route9Tunnel),
            Way("Colline Memento", Route9Memento, MementoCote),
            Way("Côte Reculée d'Akala", MementoCote, (12.4, 25.3), (13.1, 24.6), RuinesEveil),
            Way("Plage Hano-Hano", Hoohale, (11.4, 19.6), (14.5, 19.3), (17.2, 19.0), (19.0, 18.6), (20.0, 19.0)),
            TownAt("Ho'ohale", Hoohale, 1.3, Side.Left),
            TownAt("Ohana", Ohana, 1, Side.Left),
            TownAt("Konikoni", Konikoni, 1.3, Side.Above),
            Spot("Colline Clapotis", 9.4, 12.6, Side.Left),
            Spot("Parc Volcanique", 17.6, 9.8, Side.Below),
            Spot("Jungle Sombrefeuille", 11.0, 6.6, Side.Left),
            Spot("Ruines de l'Éveil", RuinesEveil.X, RuinesEveil.Y, Side.Right),
        ],
        [("Dôme Royal", "Rue du Dôme Royal"), ("Club Hano-Hano", "Plage Hano-Hano")]) { Activities = AlolaActivities };

    // Ula-Ula
    private static readonly (double X, double Y) Malie = (13.3, 10.1), Toko = (8.4, 21.9), Kokohio = (4.4, 4.2),
        LigueAlola = (8.6, 14.2), Hokulani = (10.6, 6.9), Ardent = (20.4, 15.8), Bradley = (10, 23.9), Route11Route12 = (17, 12.9),
        Route12Route13 = (19.4, 20.4), Route15Route16 = (3, 15.6), Route16Jardin = (3.1, 14.0), JardinRoute17 = (3.4, 11.6);

    private const string MontHokulani = "Mont Hokulani", DesertHaina = "Désert Haina", LacSolaire = "Lac du Halo Solaire",
        LacLunaire = "Lac du Halo Lunaire";

    /// <summary>
    /// Lieux d'Ula-Ula : Malié, la Route 10 vers le Mont Hokulani, les Routes 11, 12 (Mont Ardent) et 13 jusqu'au Village
    /// Toko ; du village, la Route 14 (Bradley Prix), la Route 15 (au nord-ouest, le lagon), la Route 16, le Jardin d'Ula-Ula (un chemin) et
    /// la Route 17 jusqu'à Kokohio ; le Mont Lanakila (un chemin) jusqu'à la Ligue. Le ou les lacs de la version
    /// (<paramref name="lakes"/>) à l'est du jardin.
    /// </summary>
    private static CompletionMapZone[] UlaUlaZones(params CompletionMapZone[] lakes) =>
    [
        Road(10, Malie, (11.4, 10.8), (10.2, 10.1), (10, 8.4), Hokulani),
        Road(11, Malie, (13.6, 11.6), (14.6, 12.8), Route11Route12),
        Road(12, Route11Route12, (19.6, 13.6), Ardent, (20.6, 18.2), Route12Route13) with { LabelX = 20.6, LabelY = 18.2 },
        Road(13, Route12Route13, (16.4, 21.3), (13, 21.5), (10.4, 21.8), Toko),
        Road(14, Toko, (9.2, 23.1), Bradley) with { LabelX = 9.2, LabelY = 23.1 },
        Road(15, Toko, (6.6, 21.2), (4.5, 21.0), (2.6, 19.8), (2.2, 17.4), Route15Route16) with { LabelX = 2.6, LabelY = 19.8 },
        Road(16, Route15Route16, Route16Jardin),
        Road(17, JardinRoute17, (3.8, 8.8), (4.4, 6.4), Kokohio),
        Way("Jardin d'Ula-Ula", Route16Jardin, (3.2, 12.8), JardinRoute17),
        Way("Mont Lanakila", Toko, (8.7, 19.5), (8.5, 17), LigueAlola),
        TownAt("Malié", Malie, 1.3, Side.Above),
        TownAt("Village Toko", Toko, 1, Side.BelowLeft),
        TownAt("Kokohio", Kokohio, 1, Side.Right),
        TownAt(Ligue, LigueAlola, 1, Side.Above),
        Spot(MontHokulani, Hokulani.X, Hokulani.Y, Side.Above),
        Spot("Mont Ardent", Ardent.X, Ardent.Y, Side.Left),
        Spot(DesertHaina, 12.8, 17.5, Side.Above),
        Spot("Plage d'Ula-Ula", 21.2, 20.8, Side.Below),
        Spot("Bradley Prix", Bradley.X, Bradley.Y, Side.Right),
        .. lakes,
    ];

    /// <summary>Lieux d'Ula-Ula rangés dans un autre (les deux versions).</summary>
    private static readonly (string Zone, string Parent)[] UlaUlaInside =
    [
        ("Parc de Malié", "Malié"), ("Observatoire", MontHokulani), ("Ruines de l'Essor", DesertHaina), ("Manoir Chelou", "Kokohio"),
    ];

    /// <summary>Ula-Ula de Soleil : le Lac du Halo Solaire.</summary>
    public static readonly CompletionMap UlaUla = new("Ula-Ula", 0, 1, 24, 27, UlaUlaLand, UlaUlaZones(Spot(LacSolaire, 5.6, 11.9, Side.Right)),
        UlaUlaInside) { Activities = AlolaActivities };

    /// <summary>
    /// Ula-Ula de Lune : le Lac du Halo Lunaire ; la CT du lac est rangée sous « Lac du Halo Solaire » dans la table de Lune
    /// (le nom du lieu de FlagsEditorEX) : dans le Lac du Halo Lunaire.
    /// </summary>
    public static readonly CompletionMap MoonUlaUla = UlaUla with
    {
        Zones = UlaUlaZones(Spot(LacLunaire, 5.6, 11.9, Side.Right)),
        Inside = [.. UlaUlaInside, (LacSolaire, LacLunaire)],
    };

    // Poni : le village, les croisements des chemins, les bouts
    private static readonly (double X, double Y) Flottant = (11.4, 12.6), PrairieVieille = (13.4, 9.6), VieilleRecif = (18.5, 10.6),
        ForetPlaine = (20.3, 9.3), PlaineCote = (20.1, 5.6), CoteDefi = (21.7, 4.3), CanyonStart = (16.2, 10.3), Autel = (13.8, 3.4),
        RuinesAuDela = (19.7, 12.2), Coda = (17.5, 3.9), Arbre = (14.3, 1.5);

    /// <summary>
    /// Lieux de Poni, sans route numérotée : des chemins (choix de l'utilisateur) du Village Flottant par la Prairie de Poni
    /// et la Vieille Route ; de là, le Récif de Poni jusqu'aux Ruines de l'Au-Delà, le Grand Canyon jusqu'à l'autel de la
    /// version (<paramref name="altar"/>), la Forêt et la Plaine de Poni ; de la plaine, le Jardin de Poni jusqu'à la Caverne
    /// Coda, la Côte de Poni et le Chemin du Défi jusqu'à l'Arbre de Combat. L'Île Noadkoko dans la mer (on y va en bateau).
    /// </summary>
    private static CompletionMapZone[] PoniZones(string altar) =>
    [
        Way("Prairie de Poni", Flottant, (11.1, 10.8), (11.6, 9.4), PrairieVieille),
        Way("Vieille Route", PrairieVieille, (15.3, 10.2), CanyonStart, (17.2, 10.5), VieilleRecif),
        Way("Récif de Poni", VieilleRecif, (18.7, 11.7), RuinesAuDela),
        Way("Grand Canyon de Poni", CanyonStart, (15.5, 8), (15, 6), (14.4, 4.5), Autel),
        Way("Forêt de Poni", VieilleRecif, (19.6, 10.1), ForetPlaine),
        Way("Plaine de Poni", ForetPlaine, (20.3, 7.5), PlaineCote),
        Way("Côte de Poni", PlaineCote, (21.2, 5.0), CoteDefi),
        Way("Jardin de Poni", PlaineCote, (18.8, 4.8), Coda),
        Way("Chemin du Défi", CoteDefi, (20.6, 2.9), (18.5, 2.1), (16.5, 1.6), Arbre),
        TownAt("Village Flottant", Flottant, 1.3, Side.Left),
        Spot("Île Noadkoko", 5.4, 11.5, Side.Below),
        Spot("Ruines de l'Au-Delà", RuinesAuDela.X, RuinesAuDela.Y, Side.Right),
        Spot(altar, Autel.X, Autel.Y, Side.Left),
        Spot("Caverne Coda", Coda.X, Coda.Y, Side.Left),
        Spot("Arbre de Combat", Arbre.X, Arbre.Y, Side.Left),
    ];

    /// <summary>Poni de Soleil : l'Autel du Soleil.</summary>
    public static readonly CompletionMap Poni = new("Poni", 3, 0, 21, 16, PoniLand, PoniZones("Autel du Soleil"), [])
    {
        Activities = AlolaActivities,
    };

    /// <summary>Poni de Lune : l'Autel de la Lune.</summary>
    public static readonly CompletionMap MoonPoni = Poni with { Zones = PoniZones("Autel de la Lune") };

    // ---------- Ultra-Soleil, Ultra-Lune (2026-12-11) ----------

    /// <summary>Côte de Mele-Mele d'Ultra-Soleil / Ultra-Lune : généré par <c>outils/completion_sl_carte.py</c> sur la ROM d'Ultra-Soleil.</summary>
    private static readonly string[] UltraMeleMeleLand =
    [
        "M 11.391 2.125 L 11.203 2.211 L 10.922 2.383 L 10.547 2.641 L 10.078 2.984 L 9.633 3.234 L 9.211 3.391 L " +
        "8.812 3.453 L 8.438 3.422 L 8 3.484 L 7.5 3.641 L 6.938 3.891 L 6.312 4.234 L 5.789 4.484 L 5.367 4.641 " +
        "L 5.047 4.703 L 4.828 4.672 L 4.641 4.602 L 4.484 4.492 L 4.359 4.344 L 4.266 4.156 L 4.164 3.992 L " +
        "4.055 3.852 L 3.938 3.734 L 3.812 3.641 L 3.672 3.578 L 3.516 3.547 L 3.344 3.547 L 3.156 3.578 L 2.992 " +
        "3.633 L 2.852 3.711 L 2.734 3.812 L 2.641 3.938 L 2.531 4.039 L 2.406 4.117 L 2.266 4.172 L 2.109 4.203 " +
        "L 1.969 4.25 L 1.844 4.312 L 1.734 4.391 L 1.641 4.484 L 1.578 4.602 L 1.547 4.742 L 1.547 4.906 L 1.578 " +
        "5.094 L 1.633 5.25 L 1.711 5.375 L 1.812 5.469 L 1.938 5.531 L 2.055 5.609 L 2.164 5.703 L 2.266 5.812 L " +
        "2.359 5.938 L 2.438 6.109 L 2.5 6.328 L 2.547 6.594 L 2.578 6.906 L 2.633 7.164 L 2.711 7.367 L 2.812 " +
        "7.516 L 2.938 7.609 L 3.07 7.688 L 3.211 7.75 L 3.359 7.797 L 3.516 7.828 L 3.641 7.898 L 3.734 8.008 L " +
        "3.797 8.156 L 3.828 8.344 L 3.891 8.547 L 3.984 8.766 L 4.109 9 L 4.266 9.25 L 4.383 9.531 L 4.461 9.844 " +
        "L 4.5 10.188 L 4.5 10.562 L 4.438 10.906 L 4.312 11.219 L 4.125 11.5 L 3.875 11.75 L 3.695 12.047 L " +
        "3.586 12.391 L 3.547 12.781 L 3.578 13.219 L 3.711 13.555 L 3.945 13.789 L 4.281 13.922 L 4.719 13.953 L " +
        "5.086 14.023 L 5.383 14.133 L 5.609 14.281 L 5.766 14.469 L 5.953 14.609 L 6.172 14.703 L 6.422 14.75 L " +
        "6.703 14.75 L 6.961 14.719 L 7.195 14.656 L 7.406 14.562 L 7.594 14.438 L 7.789 14.344 L 7.992 14.281 L " +
        "8.203 14.25 L 8.422 14.25 L 8.617 14.281 L 8.789 14.344 L 8.938 14.438 L 9.062 14.562 L 9.164 14.758 L " +
        "9.242 15.023 L 9.297 15.359 L 9.328 15.766 L 9.383 16.07 L 9.461 16.273 L 9.562 16.375 L 9.688 16.375 L " +
        "9.789 16.359 L 9.867 16.328 L 9.922 16.281 L 9.953 16.219 L 9.961 16.016 L 9.945 15.672 L 9.906 15.188 L " +
        "9.844 14.562 L 9.828 14.094 L 9.859 13.781 L 9.938 13.625 L 10.062 13.625 L 10.219 13.672 L 10.406 " +
        "13.766 L 10.625 13.906 L 10.875 14.094 L 11.086 14.258 L 11.258 14.398 L 11.391 14.516 L 11.484 14.609 L " +
        "11.617 14.68 L 11.789 14.727 L 12 14.75 L 12.25 14.75 L 12.469 14.727 L 12.656 14.68 L 12.812 14.609 L " +
        "12.938 14.516 L 13.062 14.445 L 13.188 14.398 L 13.312 14.375 L 13.438 14.375 L 13.547 14.391 L 13.641 " +
        "14.422 L 13.719 14.469 L 13.781 14.531 L 13.812 14.656 L 13.812 14.844 L 13.781 15.094 L 13.719 15.406 L " +
        "13.727 15.695 L 13.805 15.961 L 13.953 16.203 L 14.172 16.422 L 14.336 16.602 L 14.445 16.742 L 14.5 " +
        "16.844 L 14.5 16.906 L 14.57 17 L 14.711 17.125 L 14.922 17.281 L 15.203 17.469 L 15.484 17.609 L 15.766 " +
        "17.703 L 16.047 17.75 L 16.328 17.75 L 16.609 17.68 L 16.891 17.539 L 17.172 17.328 L 17.453 17.047 L " +
        "17.664 16.766 L 17.805 16.484 L 17.875 16.203 L 17.875 15.922 L 17.898 15.695 L 17.945 15.523 L 18.016 " +
        "15.406 L 18.109 15.344 L 18.234 15.289 L 18.391 15.242 L 18.578 15.203 L 18.797 15.172 L 19 15.07 L " +
        "19.188 14.898 L 19.359 14.656 L 19.516 14.344 L 19.664 14.078 L 19.805 13.859 L 19.938 13.688 L 20.062 " +
        "13.562 L 20.156 13.422 L 20.219 13.266 L 20.25 13.094 L 20.25 12.906 L 20.188 12.688 L 20.062 12.438 L " +
        "19.875 12.156 L 19.625 11.844 L 19.422 11.484 L 19.266 11.078 L 19.156 10.625 L 19.094 10.125 L 19.023 " +
        "9.719 L 18.945 9.406 L 18.859 9.188 L 18.766 9.062 L 18.648 8.945 L 18.508 8.836 L 18.344 8.734 L 18.156 " +
        "8.641 L 17.852 8.578 L 17.43 8.547 L 16.891 8.547 L 16.234 8.578 L 15.727 8.586 L 15.367 8.57 L 15.156 " +
        "8.531 L 15.094 8.469 L 15.047 8.359 L 15.016 8.203 L 15 8 L 15 7.75 L 14.961 7.516 L 14.883 7.297 L " +
        "14.766 7.094 L 14.609 6.906 L 14.352 6.727 L 13.992 6.555 L 13.531 6.391 L 12.969 6.234 L 12.547 6.094 L " +
        "12.266 5.969 L 12.125 5.859 L 12.125 5.766 L 12.25 5.703 L 12.5 5.672 L 12.875 5.672 L 13.375 5.703 L " +
        "13.773 5.703 L 14.07 5.672 L 14.266 5.609 L 14.359 5.516 L 14.43 5.414 L 14.477 5.305 L 14.5 5.188 L " +
        "14.5 5.062 L 14.32 4.797 L 13.961 4.391 L 13.422 3.844 L 12.703 3.156 L 12.141 2.641 L 11.734 2.297 L " +
        "11.484 2.125 Z",
        "M 16.375 3.297 L 16.164 3.281 L 15.992 3.281 L 15.859 3.297 L 15.766 3.328 L 15.672 3.398 L 15.578 3.508 " +
        "L 15.484 3.656 L 15.391 3.844 L 15.32 4.141 L 15.273 4.547 L 15.25 5.062 L 15.25 5.688 L 15.281 6.164 L " +
        "15.344 6.492 L 15.438 6.672 L 15.562 6.703 L 15.672 6.695 L 15.766 6.648 L 15.844 6.562 L 15.906 6.438 L " +
        "15.969 6.32 L 16.031 6.211 L 16.094 6.109 L 16.156 6.016 L 16.211 5.891 L 16.258 5.734 L 16.297 5.547 L " +
        "16.328 5.328 L 16.383 5.148 L 16.461 5.008 L 16.562 4.906 L 16.688 4.844 L 16.805 4.766 L 16.914 4.672 L " +
        "17.016 4.562 L 17.109 4.438 L 17.18 4.312 L 17.227 4.188 L 17.25 4.062 L 17.25 3.938 L 17.234 3.82 L " +
        "17.203 3.711 L 17.156 3.609 L 17.094 3.516 L 16.984 3.438 L 16.828 3.375 L 16.625 3.328 Z",
        "M 17.469 5.797 L 17.406 5.781 L 17.344 5.781 L 17.281 5.797 L 17.219 5.828 L 17.172 5.898 L 17.141 6.008 " +
        "L 17.125 6.156 L 17.125 6.344 L 17.141 6.492 L 17.172 6.602 L 17.219 6.672 L 17.281 6.703 L 17.344 6.719 " +
        "L 17.406 6.719 L 17.469 6.703 L 17.531 6.672 L 17.578 6.602 L 17.609 6.492 L 17.625 6.344 L 17.625 6.156 " +
        "L 17.609 6.008 L 17.578 5.898 L 17.531 5.828 Z",
        "M 21.891 13.344 L 21.789 13.32 L 21.68 13.336 L 21.562 13.391 L 21.438 13.484 L 21.367 13.586 L 21.352 " +
        "13.695 L 21.391 13.812 L 21.484 13.938 L 21.586 14.023 L 21.695 14.07 L 21.812 14.078 L 21.938 14.047 L " +
        "22.031 13.992 L 22.094 13.914 L 22.125 13.812 L 22.125 13.688 L 22.102 13.578 L 22.055 13.484 L 21.984 " +
        "13.406 Z",
        "M 21.938 15.969 L 21.773 15.969 L 21.57 16.031 L 21.328 16.156 L 21.047 16.344 L 20.828 16.516 L 20.672 " +
        "16.672 L 20.578 16.812 L 20.547 16.938 L 20.555 17.047 L 20.602 17.141 L 20.688 17.219 L 20.812 17.281 L " +
        "20.961 17.305 L 21.133 17.289 L 21.328 17.234 L 21.547 17.141 L 21.734 17.047 L 21.891 16.953 L 22.016 " +
        "16.859 L 22.109 16.766 L 22.18 16.664 L 22.227 16.555 L 22.25 16.438 L 22.25 16.312 L 22.219 16.203 L " +
        "22.156 16.109 L 22.062 16.031 Z",
    ];

    /// <summary>Côte de Akala d'Ultra-Soleil / Ultra-Lune : généré par <c>outils/completion_sl_carte.py</c> sur la ROM d'Ultra-Soleil.</summary>
    private static readonly string[] UltraAkalaLand =
    [
        "M 14.016 3.672 L 13.695 3.688 L 13.398 3.75 L 13.125 3.859 L 12.875 4.016 L 12.68 4.164 L 12.539 4.305 L " +
        "12.453 4.438 L 12.422 4.562 L 12.383 4.664 L 12.336 4.742 L 12.281 4.797 L 12.219 4.828 L 12.141 4.914 L " +
        "12.047 5.055 L 11.938 5.25 L 11.812 5.5 L 11.672 5.711 L 11.516 5.883 L 11.344 6.016 L 11.156 6.109 L " +
        "10.984 6.18 L 10.828 6.227 L 10.688 6.25 L 10.562 6.25 L 10.445 6.273 L 10.336 6.32 L 10.234 6.391 L " +
        "10.141 6.484 L 10.07 6.602 L 10.023 6.742 L 10 6.906 L 10 7.094 L 10.055 7.297 L 10.164 7.516 L 10.328 " +
        "7.75 L 10.547 8 L 10.719 8.234 L 10.844 8.453 L 10.922 8.656 L 10.953 8.844 L 10.953 9.008 L 10.922 " +
        "9.148 L 10.859 9.266 L 10.766 9.359 L 10.648 9.43 L 10.508 9.477 L 10.344 9.5 L 10.156 9.5 L 10 9.516 L " +
        "9.875 9.547 L 9.781 9.594 L 9.719 9.656 L 9.672 9.789 L 9.641 9.992 L 9.625 10.266 L 9.625 10.609 L " +
        "9.539 10.945 L 9.367 11.273 L 9.109 11.594 L 8.766 11.906 L 8.492 12.234 L 8.289 12.578 L 8.156 12.938 L " +
        "8.094 13.312 L 8.062 13.609 L 8.062 13.828 L 8.094 13.969 L 8.156 14.031 L 8.211 14.133 L 8.258 14.273 L " +
        "8.297 14.453 L 8.328 14.672 L 8.375 14.852 L 8.438 14.992 L 8.516 15.094 L 8.609 15.156 L 8.68 15.242 L " +
        "8.727 15.352 L 8.75 15.484 L 8.75 15.641 L 8.734 15.773 L 8.703 15.883 L 8.656 15.969 L 8.594 16.031 L " +
        "8.523 16.078 L 8.445 16.109 L 8.359 16.125 L 8.266 16.125 L 8.164 16.094 L 8.055 16.031 L 7.938 15.938 L " +
        "7.812 15.812 L 7.648 15.727 L 7.445 15.68 L 7.203 15.672 L 6.922 15.703 L 6.688 15.773 L 6.5 15.883 L " +
        "6.359 16.031 L 6.266 16.219 L 6.164 16.375 L 6.055 16.5 L 5.938 16.594 L 5.812 16.656 L 5.68 16.758 L " +
        "5.539 16.898 L 5.391 17.078 L 5.234 17.297 L 5.125 17.492 L 5.062 17.664 L 5.047 17.812 L 5.078 17.938 L " +
        "5.172 18.039 L 5.328 18.117 L 5.547 18.172 L 5.828 18.203 L 6.062 18.242 L 6.25 18.289 L 6.391 18.344 L " +
        "6.484 18.406 L 6.555 18.508 L 6.602 18.648 L 6.625 18.828 L 6.625 19.047 L 6.531 19.227 L 6.344 19.367 L " +
        "6.062 19.469 L 5.688 19.531 L 5.406 19.609 L 5.219 19.703 L 5.125 19.812 L 5.125 19.938 L 5.203 20.039 L " +
        "5.359 20.117 L 5.594 20.172 L 5.906 20.203 L 6.148 20.25 L 6.32 20.312 L 6.422 20.391 L 6.453 20.484 L " +
        "6.422 20.562 L 6.328 20.625 L 6.172 20.672 L 5.953 20.703 L 5.773 20.742 L 5.633 20.789 L 5.531 20.844 L " +
        "5.469 20.906 L 5.375 20.953 L 5.25 20.984 L 5.094 21 L 4.906 21 L 4.727 21.039 L 4.555 21.117 L 4.391 " +
        "21.234 L 4.234 21.391 L 4.133 21.539 L 4.086 21.68 L 4.094 21.812 L 4.156 21.938 L 4.211 22.148 L 4.258 " +
        "22.445 L 4.297 22.828 L 4.328 23.297 L 4.477 23.758 L 4.742 24.211 L 5.125 24.656 L 5.625 25.094 L 6.062 " +
        "25.438 L 6.438 25.688 L 6.75 25.844 L 7 25.906 L 7.234 25.984 L 7.453 26.078 L 7.656 26.188 L 7.844 " +
        "26.312 L 8.172 26.391 L 8.641 26.422 L 9.25 26.406 L 10 26.344 L 10.633 26.297 L 11.148 26.266 L 11.547 " +
        "26.25 L 11.828 26.25 L 12.062 26.234 L 12.25 26.203 L 12.391 26.156 L 12.484 26.094 L 12.562 25.969 L " +
        "12.625 25.781 L 12.672 25.531 L 12.703 25.219 L 12.805 24.883 L 12.977 24.523 L 13.219 24.141 L 13.531 " +
        "23.734 L 13.758 23.383 L 13.898 23.086 L 13.953 22.844 L 13.922 22.656 L 13.867 22.5 L 13.789 22.375 L " +
        "13.688 22.281 L 13.562 22.219 L 13.445 22.148 L 13.336 22.07 L 13.234 21.984 L 13.141 21.891 L 13.07 " +
        "21.805 L 13.023 21.727 L 13 21.656 L 13 21.594 L 12.961 21.516 L 12.883 21.422 L 12.766 21.312 L 12.609 " +
        "21.188 L 12.492 21.055 L 12.414 20.914 L 12.375 20.766 L 12.375 20.609 L 12.391 20.461 L 12.422 20.32 L " +
        "12.469 20.188 L 12.531 20.062 L 12.625 19.922 L 12.75 19.766 L 12.906 19.594 L 13.094 19.406 L 13.305 " +
        "19.266 L 13.539 19.172 L 13.797 19.125 L 14.078 19.125 L 14.32 19.203 L 14.523 19.359 L 14.688 19.594 L " +
        "14.812 19.906 L 14.938 20.172 L 15.062 20.391 L 15.188 20.562 L 15.312 20.688 L 15.461 20.789 L 15.633 " +
        "20.867 L 15.828 20.922 L 16.047 20.953 L 16.258 21.008 L 16.461 21.086 L 16.656 21.188 L 16.844 21.312 L " +
        "17.062 21.406 L 17.312 21.469 L 17.594 21.5 L 17.906 21.5 L 18.188 21.477 L 18.438 21.43 L 18.656 21.359 " +
        "L 18.844 21.266 L 19.016 21.164 L 19.172 21.055 L 19.312 20.938 L 19.438 20.812 L 19.539 20.688 L 19.617 " +
        "20.562 L 19.672 20.438 L 19.703 20.312 L 19.75 20.195 L 19.812 20.086 L 19.891 19.984 L 19.984 19.891 L " +
        "20.07 19.82 L 20.148 19.773 L 20.219 19.75 L 20.281 19.75 L 20.352 19.719 L 20.43 19.656 L 20.516 19.562 " +
        "L 20.609 19.438 L 20.68 19.211 L 20.727 18.883 L 20.75 18.453 L 20.75 17.922 L 20.719 17.477 L 20.656 " +
        "17.117 L 20.562 16.844 L 20.438 16.656 L 20.344 16.469 L 20.281 16.281 L 20.25 16.094 L 20.25 15.906 L " +
        "20.219 15.719 L 20.156 15.531 L 20.062 15.344 L 19.938 15.156 L 19.844 14.906 L 19.781 14.594 L 19.75 " +
        "14.219 L 19.75 13.781 L 19.711 13.391 L 19.633 13.047 L 19.516 12.75 L 19.359 12.5 L 19.25 12.188 L " +
        "19.188 11.812 L 19.172 11.375 L 19.203 10.875 L 19.281 10.438 L 19.406 10.062 L 19.578 9.75 L 19.797 9.5 " +
        "L 19.977 9.281 L 20.117 9.094 L 20.219 8.938 L 20.281 8.812 L 20.328 8.672 L 20.359 8.516 L 20.375 8.344 " +
        "L 20.375 8.156 L 20.328 7.969 L 20.234 7.781 L 20.094 7.594 L 19.906 7.406 L 19.734 7.188 L 19.578 6.938 " +
        "L 19.438 6.656 L 19.312 6.344 L 19.172 6.062 L 19.016 5.812 L 18.844 5.594 L 18.656 5.406 L 18.484 5.188 " +
        "L 18.328 4.938 L 18.188 4.656 L 18.062 4.344 L 17.859 4.102 L 17.578 3.93 L 17.219 3.828 L 16.781 3.797 " +
        "L 16.438 3.789 L 16.188 3.805 L 16.031 3.844 L 15.969 3.906 L 15.875 3.953 L 15.75 3.984 L 15.594 4 L " +
        "15.406 4 L 15.25 3.984 L 15.125 3.953 L 15.031 3.906 L 14.969 3.844 L 14.836 3.789 L 14.633 3.742 L " +
        "14.359 3.703 Z",
        "M 9.531 8.547 L 9.375 8.531 L 9.25 8.531 L 9.156 8.547 L 9.094 8.578 L 9.047 8.617 L 9.016 8.664 L 9 " +
        "8.719 L 9 8.781 L 9.047 8.836 L 9.141 8.883 L 9.281 8.922 L 9.469 8.953 L 9.625 8.969 L 9.75 8.969 L " +
        "9.844 8.953 L 9.906 8.922 L 9.953 8.883 L 9.984 8.836 L 10 8.781 L 10 8.719 L 9.953 8.664 L 9.859 8.617 " +
        "L 9.719 8.578 Z",
        "M 21.766 8.828 L 21.477 8.688 L 21.242 8.625 L 21.062 8.641 L 20.938 8.734 L 20.844 8.836 L 20.781 8.945 " +
        "L 20.75 9.062 L 20.75 9.188 L 20.727 9.312 L 20.68 9.438 L 20.609 9.562 L 20.516 9.688 L 20.445 9.828 L " +
        "20.398 9.984 L 20.375 10.156 L 20.375 10.344 L 20.383 10.523 L 20.398 10.695 L 20.422 10.859 L 20.453 " +
        "11.016 L 20.492 11.148 L 20.539 11.258 L 20.594 11.344 L 20.656 11.406 L 20.766 11.453 L 20.922 11.484 L " +
        "21.125 11.5 L 21.375 11.5 L 21.586 11.492 L 21.758 11.477 L 21.891 11.453 L 21.984 11.422 L 22.078 " +
        "11.367 L 22.172 11.289 L 22.266 11.188 L 22.359 11.062 L 22.438 10.875 L 22.5 10.625 L 22.547 10.312 L " +
        "22.578 9.938 L 22.516 9.602 L 22.359 9.305 L 22.109 9.047 Z",
    ];

    /// <summary>Côte de Ula-Ula d'Ultra-Soleil / Ultra-Lune : généré par <c>outils/completion_sl_carte.py</c> sur la ROM d'Ultra-Soleil.</summary>
    private static readonly string[] UltraUlaUlaLand =
    [
        "M 3.578 1.547 L 3.359 1.547 L 3.141 1.578 L 2.922 1.641 L 2.703 1.734 L 2.477 1.867 L 2.242 2.039 L 2 " +
        "2.25 L 1.75 2.5 L 1.562 2.844 L 1.438 3.281 L 1.375 3.812 L 1.375 4.438 L 1.422 4.922 L 1.516 5.266 L " +
        "1.656 5.469 L 1.844 5.531 L 2.016 5.625 L 2.172 5.75 L 2.312 5.906 L 2.438 6.094 L 2.578 6.25 L 2.734 " +
        "6.375 L 2.906 6.469 L 3.094 6.531 L 3.242 6.594 L 3.352 6.656 L 3.422 6.719 L 3.453 6.781 L 3.477 6.859 " +
        "L 3.492 6.953 L 3.5 7.062 L 3.5 7.188 L 3.469 7.328 L 3.406 7.484 L 3.312 7.656 L 3.188 7.844 L 3.094 " +
        "8.094 L 3.031 8.406 L 3 8.781 L 3 9.219 L 2.984 9.562 L 2.953 9.812 L 2.906 9.969 L 2.844 10.031 L 2.797 " +
        "10.117 L 2.766 10.227 L 2.75 10.359 L 2.75 10.516 L 2.727 10.688 L 2.68 10.875 L 2.609 11.078 L 2.516 " +
        "11.297 L 2.422 11.484 L 2.328 11.641 L 2.234 11.766 L 2.141 11.859 L 2.07 12.047 L 2.023 12.328 L 2 " +
        "12.703 L 2 13.172 L 2.016 13.539 L 2.047 13.805 L 2.094 13.969 L 2.156 14.031 L 2.203 14.125 L 2.234 " +
        "14.25 L 2.25 14.406 L 2.25 14.594 L 2.234 14.742 L 2.203 14.852 L 2.156 14.922 L 2.094 14.953 L 2.039 " +
        "15.016 L 1.992 15.109 L 1.953 15.234 L 1.922 15.391 L 1.93 15.57 L 1.977 15.773 L 2.062 16 L 2.188 16.25 " +
        "L 2.375 16.43 L 2.625 16.539 L 2.938 16.578 L 3.312 16.547 L 3.672 16.562 L 4.016 16.625 L 4.344 16.734 " +
        "L 4.656 16.891 L 4.922 17.047 L 5.141 17.203 L 5.312 17.359 L 5.438 17.516 L 5.547 17.633 L 5.641 17.711 " +
        "L 5.719 17.75 L 5.781 17.75 L 5.852 17.773 L 5.93 17.82 L 6.016 17.891 L 6.109 17.984 L 6.18 18.18 L " +
        "6.227 18.477 L 6.25 18.875 L 6.25 19.375 L 6.188 19.797 L 6.062 20.141 L 5.875 20.406 L 5.625 20.594 L " +
        "5.445 20.773 L 5.336 20.945 L 5.297 21.109 L 5.328 21.266 L 5.383 21.406 L 5.461 21.531 L 5.562 21.641 L " +
        "5.688 21.734 L 5.797 21.836 L 5.891 21.945 L 5.969 22.062 L 6.031 22.188 L 6.078 22.344 L 6.109 22.531 L " +
        "6.125 22.75 L 6.125 23 L 6.156 23.211 L 6.219 23.383 L 6.312 23.516 L 6.438 23.609 L 6.594 23.68 L 6.781 " +
        "23.727 L 7 23.75 L 7.25 23.75 L 7.445 23.789 L 7.586 23.867 L 7.672 23.984 L 7.703 24.141 L 7.766 24.32 " +
        "L 7.859 24.523 L 7.984 24.75 L 8.141 25 L 8.305 25.211 L 8.477 25.383 L 8.656 25.516 L 8.844 25.609 L " +
        "9.031 25.68 L 9.219 25.727 L 9.406 25.75 L 9.594 25.75 L 9.781 25.727 L 9.969 25.68 L 10.156 25.609 L " +
        "10.344 25.516 L 10.516 25.406 L 10.672 25.281 L 10.812 25.141 L 10.938 24.984 L 11.062 24.852 L 11.188 " +
        "24.742 L 11.312 24.656 L 11.438 24.594 L 11.531 24.445 L 11.594 24.211 L 11.625 23.891 L 11.625 23.484 L " +
        "11.672 23.172 L 11.766 22.953 L 11.906 22.828 L 12.094 22.797 L 12.25 22.789 L 12.375 22.805 L 12.469 " +
        "22.844 L 12.531 22.906 L 12.625 22.953 L 12.75 22.984 L 12.906 23 L 13.094 23 L 13.281 22.969 L 13.469 " +
        "22.906 L 13.656 22.812 L 13.844 22.688 L 14.031 22.594 L 14.219 22.531 L 14.406 22.5 L 14.594 22.5 L " +
        "14.781 22.469 L 14.969 22.406 L 15.156 22.312 L 15.344 22.188 L 15.523 22.094 L 15.695 22.031 L 15.859 " +
        "22 L 16.016 22 L 16.164 21.984 L 16.305 21.953 L 16.438 21.906 L 16.562 21.844 L 16.68 21.781 L 16.789 " +
        "21.719 L 16.891 21.656 L 16.984 21.594 L 17.102 21.547 L 17.242 21.516 L 17.406 21.5 L 17.594 21.5 L " +
        "17.766 21.477 L 17.922 21.43 L 18.062 21.359 L 18.188 21.266 L 18.367 21.203 L 18.602 21.172 L 18.891 " +
        "21.172 L 19.234 21.203 L 19.531 21.188 L 19.781 21.125 L 19.984 21.016 L 20.141 20.859 L 20.32 20.727 L " +
        "20.523 20.617 L 20.75 20.531 L 21 20.469 L 21.211 20.391 L 21.383 20.297 L 21.516 20.188 L 21.609 20.062 " +
        "L 21.672 19.875 L 21.703 19.625 L 21.703 19.312 L 21.672 18.938 L 21.672 18.625 L 21.703 18.375 L 21.766 " +
        "18.188 L 21.859 18.062 L 21.93 17.922 L 21.977 17.766 L 22 17.594 L 22 17.406 L 21.953 17.188 L 21.859 " +
        "16.938 L 21.719 16.656 L 21.531 16.344 L 21.383 16.055 L 21.273 15.789 L 21.203 15.547 L 21.172 15.328 L " +
        "21.055 15.117 L 20.852 14.914 L 20.562 14.719 L 20.188 14.531 L 19.844 14.328 L 19.531 14.109 L 19.25 " +
        "13.875 L 19 13.625 L 18.75 13.422 L 18.5 13.266 L 18.25 13.156 L 18 13.094 L 17.758 13.016 L 17.523 " +
        "12.922 L 17.297 12.812 L 17.078 12.688 L 16.922 12.562 L 16.828 12.438 L 16.797 12.312 L 16.828 12.188 L " +
        "16.914 12.094 L 17.055 12.031 L 17.25 12 L 17.5 12 L 17.75 12.031 L 18 12.094 L 18.25 12.188 L 18.5 " +
        "12.312 L 18.719 12.383 L 18.906 12.398 L 19.062 12.359 L 19.188 12.266 L 19.281 12.164 L 19.344 12.055 L " +
        "19.375 11.938 L 19.375 11.812 L 19.336 11.695 L 19.258 11.586 L 19.141 11.484 L 18.984 11.391 L 18.828 " +
        "11.336 L 18.672 11.32 L 18.516 11.344 L 18.359 11.406 L 18.18 11.445 L 17.977 11.461 L 17.75 11.453 L " +
        "17.5 11.422 L 17.273 11.336 L 17.07 11.195 L 16.891 11 L 16.734 10.75 L 16.609 10.453 L 16.516 10.109 L " +
        "16.453 9.719 L 16.422 9.281 L 16.32 8.945 L 16.148 8.711 L 15.906 8.578 L 15.594 8.547 L 15.305 8.477 L " +
        "15.039 8.367 L 14.797 8.219 L 14.578 8.031 L 14.312 7.883 L 14 7.773 L 13.641 7.703 L 13.234 7.672 L " +
        "12.922 7.586 L 12.703 7.445 L 12.578 7.25 L 12.547 7 L 12.547 6.781 L 12.578 6.594 L 12.641 6.438 L " +
        "12.734 6.312 L 12.805 6.172 L 12.852 6.016 L 12.875 5.844 L 12.875 5.656 L 12.859 5.5 L 12.828 5.375 L " +
        "12.781 5.281 L 12.719 5.219 L 12.578 5.164 L 12.359 5.117 L 12.062 5.078 L 11.688 5.047 L 11.391 5.039 L " +
        "11.172 5.055 L 11.031 5.094 L 10.969 5.156 L 10.875 5.203 L 10.75 5.234 L 10.594 5.25 L 10.406 5.25 L " +
        "10.25 5.234 L 10.125 5.203 L 10.031 5.156 L 9.969 5.094 L 9.75 5.047 L 9.375 5.016 L 8.844 5 L 8.156 5 L " +
        "7.562 4.922 L 7.062 4.766 L 6.656 4.531 L 6.344 4.219 L 6.094 3.984 L 5.906 3.828 L 5.781 3.75 L 5.719 " +
        "3.75 L 5.648 3.727 L 5.57 3.68 L 5.484 3.609 L 5.391 3.516 L 5.297 3.383 L 5.203 3.211 L 5.109 3 L 5.016 " +
        "2.75 L 4.898 2.516 L 4.758 2.297 L 4.594 2.094 L 4.406 1.906 L 4.211 1.758 L 4.008 1.648 L 3.797 1.578 Z",
        "M 2.203 17.5 L 1.82 17.523 L 1.523 17.57 L 1.312 17.641 L 1.188 17.734 L 1.109 17.836 L 1.078 17.945 L " +
        "1.094 18.062 L 1.156 18.188 L 1.312 18.273 L 1.562 18.32 L 1.906 18.328 L 2.344 18.297 L 2.695 18.273 L " +
        "2.961 18.258 L 3.141 18.25 L 3.234 18.25 L 3.32 18.234 L 3.398 18.203 L 3.469 18.156 L 3.531 18.094 L " +
        "3.562 18.016 L 3.562 17.922 L 3.531 17.812 L 3.469 17.688 L 3.305 17.594 L 3.039 17.531 L 2.672 17.5 Z",
        "M 3.766 19.375 L 3.672 19.391 L 3.578 19.422 L 3.484 19.469 L 3.391 19.531 L 3.312 19.625 L 3.25 19.75 L " +
        "3.203 19.906 L 3.172 20.094 L 3.188 20.281 L 3.25 20.469 L 3.359 20.656 L 3.516 20.844 L 3.648 21.062 L " +
        "3.758 21.312 L 3.844 21.594 L 3.906 21.906 L 3.969 22.156 L 4.031 22.344 L 4.094 22.469 L 4.156 22.531 L " +
        "4.227 22.57 L 4.305 22.586 L 4.391 22.578 L 4.484 22.547 L 4.562 22.469 L 4.625 22.344 L 4.672 22.172 L " +
        "4.703 21.953 L 4.711 21.773 L 4.695 21.633 L 4.656 21.531 L 4.594 21.469 L 4.531 21.32 L 4.469 21.086 L " +
        "4.406 20.766 L 4.344 20.359 L 4.281 20.031 L 4.219 19.781 L 4.156 19.609 L 4.094 19.516 L 4.023 19.445 L " +
        "3.945 19.398 L 3.859 19.375 Z",
        "M 2.344 19.547 L 2.273 19.539 L 2.195 19.555 L 2.109 19.594 L 2.016 19.656 L 1.961 19.734 L 1.945 19.828 " +
        "L 1.969 19.938 L 2.031 20.062 L 2.102 20.141 L 2.18 20.172 L 2.266 20.156 L 2.359 20.094 L 2.43 20.023 L " +
        "2.477 19.945 L 2.5 19.859 L 2.5 19.766 L 2.484 19.688 L 2.453 19.625 L 2.406 19.578 Z",
    ];

    /// <summary>Côte de Poni d'Ultra-Soleil / Ultra-Lune : généré par <c>outils/completion_sl_carte.py</c> sur la ROM d'Ultra-Soleil.</summary>
    private static readonly string[] UltraPoniLand =
    [
        "M 14.266 0.875 L 14.172 0.898 L 14.078 0.945 L 13.984 1.016 L 13.891 1.109 L 13.82 1.266 L 13.773 1.484 " +
        "L 13.75 1.766 L 13.75 2.109 L 13.68 2.445 L 13.539 2.773 L 13.328 3.094 L 13.047 3.406 L 12.812 3.703 L " +
        "12.625 3.984 L 12.484 4.25 L 12.391 4.5 L 12.289 4.711 L 12.18 4.883 L 12.062 5.016 L 11.938 5.109 L " +
        "11.836 5.227 L 11.758 5.367 L 11.703 5.531 L 11.672 5.719 L 11.539 5.945 L 11.305 6.211 L 10.969 6.516 L " +
        "10.531 6.859 L 10.203 7.156 L 9.984 7.406 L 9.875 7.609 L 9.875 7.766 L 9.852 7.922 L 9.805 8.078 L " +
        "9.734 8.234 L 9.641 8.391 L 9.578 8.586 L 9.547 8.82 L 9.547 9.094 L 9.578 9.406 L 9.664 9.656 L 9.805 " +
        "9.844 L 10 9.969 L 10.25 10.031 L 10.477 10.117 L 10.68 10.227 L 10.859 10.359 L 11.016 10.516 L 11.133 " +
        "10.648 L 11.211 10.758 L 11.25 10.844 L 11.25 10.906 L 11.234 10.961 L 11.203 11.008 L 11.156 11.047 L " +
        "11.094 11.078 L 11.023 11.102 L 10.945 11.117 L 10.859 11.125 L 10.766 11.125 L 10.68 11.102 L 10.602 " +
        "11.055 L 10.531 10.984 L 10.469 10.891 L 10.406 10.82 L 10.344 10.773 L 10.281 10.75 L 10.219 10.75 L " +
        "10.172 10.781 L 10.141 10.844 L 10.125 10.938 L 10.125 11.062 L 10.141 11.156 L 10.172 11.219 L 10.219 " +
        "11.25 L 10.281 11.25 L 10.344 11.281 L 10.406 11.344 L 10.469 11.438 L 10.531 11.562 L 10.57 11.688 L " +
        "10.586 11.812 L 10.578 11.938 L 10.547 12.062 L 10.492 12.18 L 10.414 12.289 L 10.312 12.391 L 10.188 " +
        "12.484 L 10.094 12.57 L 10.031 12.648 L 10 12.719 L 10 12.781 L 10.023 12.844 L 10.07 12.906 L 10.141 " +
        "12.969 L 10.234 13.031 L 10.32 13.195 L 10.398 13.461 L 10.469 13.828 L 10.531 14.297 L 10.633 14.641 L " +
        "10.773 14.859 L 10.953 14.953 L 11.172 14.922 L 11.336 14.836 L 11.445 14.695 L 11.5 14.5 L 11.5 14.25 L " +
        "11.516 14.008 L 11.547 13.773 L 11.594 13.547 L 11.656 13.328 L 11.688 13.109 L 11.688 12.891 L 11.656 " +
        "12.672 L 11.594 12.453 L 11.555 12.234 L 11.539 12.016 L 11.547 11.797 L 11.578 11.578 L 11.617 11.398 L " +
        "11.664 11.258 L 11.719 11.156 L 11.781 11.094 L 11.812 11 L 11.812 10.875 L 11.781 10.719 L 11.719 " +
        "10.531 L 11.734 10.391 L 11.828 10.297 L 12 10.25 L 12.25 10.25 L 12.453 10.258 L 12.609 10.273 L 12.719 " +
        "10.297 L 12.781 10.328 L 12.836 10.383 L 12.883 10.461 L 12.922 10.562 L 12.953 10.688 L 12.984 10.812 L " +
        "13.016 10.938 L 13.047 11.062 L 13.078 11.188 L 13.148 11.32 L 13.258 11.461 L 13.406 11.609 L 13.594 " +
        "11.766 L 13.883 11.898 L 14.273 12.008 L 14.766 12.094 L 15.359 12.156 L 15.859 12.234 L 16.266 12.328 L " +
        "16.578 12.438 L 16.797 12.562 L 17.031 12.656 L 17.281 12.719 L 17.547 12.75 L 17.828 12.75 L 18.055 " +
        "12.773 L 18.227 12.82 L 18.344 12.891 L 18.406 12.984 L 18.531 13.031 L 18.719 13.031 L 18.969 12.984 L " +
        "19.281 12.891 L 19.539 12.805 L 19.742 12.727 L 19.891 12.656 L 19.984 12.594 L 20.07 12.492 L 20.148 " +
        "12.352 L 20.219 12.172 L 20.281 11.953 L 20.375 11.773 L 20.5 11.633 L 20.656 11.531 L 20.844 11.469 L " +
        "21.023 11.359 L 21.195 11.203 L 21.359 11 L 21.516 10.75 L 21.633 10.453 L 21.711 10.109 L 21.75 9.719 L " +
        "21.75 9.281 L 21.766 8.93 L 21.797 8.664 L 21.844 8.484 L 21.906 8.391 L 21.953 8.281 L 21.984 8.156 L " +
        "22 8.016 L 22 7.859 L 22.039 7.68 L 22.117 7.477 L 22.234 7.25 L 22.391 7 L 22.508 6.766 L 22.586 6.547 " +
        "L 22.625 6.344 L 22.625 6.156 L 22.602 5.984 L 22.555 5.828 L 22.484 5.688 L 22.391 5.562 L 22.32 5.438 " +
        "L 22.273 5.312 L 22.25 5.188 L 22.25 5.062 L 22.234 4.945 L 22.203 4.836 L 22.156 4.734 L 22.094 4.641 L " +
        "22.023 4.562 L 21.945 4.5 L 21.859 4.453 L 21.766 4.422 L 21.68 4.336 L 21.602 4.195 L 21.531 4 L 21.469 " +
        "3.75 L 21.375 3.555 L 21.25 3.414 L 21.094 3.328 L 20.906 3.297 L 20.75 3.258 L 20.625 3.211 L 20.531 " +
        "3.156 L 20.469 3.094 L 20.375 3.047 L 20.25 3.016 L 20.094 3 L 19.906 3 L 19.703 2.945 L 19.484 2.836 L " +
        "19.25 2.672 L 19 2.453 L 18.719 2.312 L 18.406 2.25 L 18.062 2.266 L 17.688 2.359 L 17.375 2.406 L " +
        "17.125 2.406 L 16.938 2.359 L 16.812 2.266 L 16.703 2.148 L 16.609 2.008 L 16.531 1.844 L 16.469 1.656 L " +
        "16.32 1.508 L 16.086 1.398 L 15.766 1.328 L 15.359 1.297 L 15.039 1.25 L 14.805 1.188 L 14.656 1.109 L " +
        "14.594 1.016 L 14.523 0.945 L 14.445 0.898 L 14.359 0.875 Z",
        "M 6.188 10.375 L 6.062 10.398 L 5.938 10.445 L 5.812 10.516 L 5.688 10.609 L 5.594 10.695 L 5.531 10.773 " +
        "L 5.5 10.844 L 5.5 10.906 L 5.477 10.977 L 5.43 11.055 L 5.359 11.141 L 5.266 11.234 L 5.148 11.312 L " +
        "5.008 11.375 L 4.844 11.422 L 4.656 11.453 L 4.484 11.5 L 4.328 11.562 L 4.188 11.641 L 4.062 11.734 L " +
        "3.969 11.852 L 3.906 11.992 L 3.875 12.156 L 3.875 12.344 L 3.898 12.508 L 3.945 12.648 L 4.016 12.766 L " +
        "4.109 12.859 L 4.211 12.922 L 4.32 12.953 L 4.438 12.953 L 4.562 12.922 L 4.703 12.836 L 4.859 12.695 L " +
        "5.031 12.5 L 5.219 12.25 L 5.43 12.062 L 5.664 11.938 L 5.922 11.875 L 6.203 11.875 L 6.43 11.859 L " +
        "6.602 11.828 L 6.719 11.781 L 6.781 11.719 L 6.836 11.641 L 6.883 11.547 L 6.922 11.438 L 6.953 11.312 L " +
        "6.961 11.188 L 6.945 11.062 L 6.906 10.938 L 6.844 10.812 L 6.781 10.703 L 6.719 10.609 L 6.656 10.531 L " +
        "6.594 10.469 L 6.516 10.422 L 6.422 10.391 L 6.312 10.375 Z",
    ];

    /// <summary>
    /// Mele-Mele d'Ultra-Soleil / Ultra-Lune : la disposition de Soleil et Lune (les îles d'Ultra ont la même grille, la
    /// carte du jeu est seulement redessinée), sa côte d'Ultra ; en plus, la Plage Big Wave, tout à l'ouest au bout de la
    /// Route 2 (la Grotte de la Plage dedans), le Château Rocket dans le Paradis Æther. Les Abords d'Ekaeka restent, sans
    /// objectif (les tables d'Ultra rangent leurs étapes dans la Route 1 ; choix de l'utilisateur : un chemin gris).
    /// </summary>
    public static readonly CompletionMap UltraMeleMele = MeleMele with
    {
        Land = UltraMeleMeleLand,
        Zones = [.. MeleMele.Zones, Spot("Plage Big Wave", 3.1, 4.4, Side.Right)],
        Inside = [("Grotte de la Plage", "Plage Big Wave"), ("Château Rocket", "Paradis Æther")],
    };

    /// <summary>Akala d'Ultra : en plus, la Plage d'Ho'ohale (à l'ouest de la ville) et la Plaine des Pikachu (par la Route 4).</summary>
    public static readonly CompletionMap UltraAkala = Akala with
    {
        Land = UltraAkalaLand,
        Zones = [.. Akala.Zones, Spot("Plage d'Ho'ohale", 6.2, 17.0, Side.Above), Spot("Plaine des Pikachu", 10.4, 14.8, Side.Left)],
    };

    /// <summary>Ula-Ula d'Ultra-Soleil : les deux lacs, de part et d'autre de l'anneau d'eau (les deux sont dans sa table).</summary>
    public static readonly CompletionMap UltraUlaUla = UlaUla with
    {
        Land = UltraUlaUlaLand,
        Zones = UlaUlaZones(Spot(LacSolaire, 5.2, 12.4, Side.Below), Spot(LacLunaire, 6.3, 11.3, Side.Right)),
    };

    /// <summary>Ula-Ula d'Ultra-Lune : le Lac du Halo Solaire seul (le seul de sa table).</summary>
    public static readonly CompletionMap UltraMoonUlaUla = UltraUlaUla with { Zones = UlaUla.Zones };

    /// <summary>
    /// Poni d'Ultra : les deux autels au bout du Grand Canyon (les deux sont dans les tables d'Ultra), la Plage de Poni (à
    /// l'ouest de la Prairie), la Grotte de la Plaine (au nord-ouest de la Plaine de Poni).
    /// </summary>
    public static readonly CompletionMap UltraPoni = Poni with
    {
        Land = UltraPoniLand,
        Zones = [.. Poni.Zones, Spot("Autel de la Lune", 14.6, 3.0, Side.Right), Spot("Plage de Poni", 9.9, 9.3, Side.Left),
            Spot("Grotte de la Plaine", 19.0, 7.0, Side.Left)],
    };

    /// <summary>
    /// L'Ultra-Dimension d'Ultra-Soleil / Ultra-Lune (choix de l'utilisateur : une carte de plus) : pas de géographie, un
    /// fond uni violet nuit, les cinq Ultra-Brèches à gauche, l'Ultra-Mégalopole, l'Ultra-Centrale et l'Ultra-Forêt à droite,
    /// leur nom toujours écrit (sinon rien ne dit quelle pastille est laquelle).
    /// </summary>
    public static readonly CompletionMap UltraSpace = new("Ultra-Dimension", 0, 0, 11, 7, [],
        [
            Spot("Ultra-Brèche blanche", 1, 1, Side.Right),
            Spot("Ultra-Brèche bleue", 1, 2.2, Side.Right),
            Spot("Ultra-Brèche jaune", 1, 3.4, Side.Right),
            Spot("Ultra-Brèche rouge", 1, 4.6, Side.Right),
            Spot("Ultra-Brèche verte", 1, 5.8, Side.Right),
            Spot("Ultra-Mégalopole", 6.5, 1.6, Side.Right),
            Spot("Ultra-Centrale", 6.5, 3.4, Side.Right),
            Spot("Ultra-Forêt", 6.5, 5.2, Side.Right),
        ], []) { Space = true };
}
