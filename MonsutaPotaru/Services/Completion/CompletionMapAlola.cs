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

    private const string MontHokulani = "Mont Hokulani", DesertHaina = "Désert Haina";

    /// <summary>
    /// Lieux d'Ula-Ula : Malié, la Route 10 vers le Mont Hokulani, les Routes 11, 12 (Mont Ardent) et 13 jusqu'au Village
    /// Toko ; du village, la Route 14 (Bradley Prix), la Route 15 (au nord-ouest, le lagon), la Route 16, le Jardin d'Ula-Ula (un chemin) et
    /// la Route 17 jusqu'à Kokohio ; le Mont Lanakila (un chemin) jusqu'à la Ligue. Le lac de la version (<paramref name="lake"/>)
    /// à l'est du jardin.
    /// </summary>
    private static CompletionMapZone[] UlaUlaZones(string lake) =>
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
        Spot(lake, 5.6, 11.9, Side.Right),
    ];

    /// <summary>Lieux d'Ula-Ula rangés dans un autre (les deux versions).</summary>
    private static readonly (string Zone, string Parent)[] UlaUlaInside =
    [
        ("Parc de Malié", "Malié"), ("Observatoire", MontHokulani), ("Ruines de l'Essor", DesertHaina), ("Manoir Chelou", "Kokohio"),
    ];

    /// <summary>Ula-Ula de Soleil : le Lac du Halo Solaire.</summary>
    public static readonly CompletionMap UlaUla = new("Ula-Ula", 0, 1, 24, 27, UlaUlaLand, UlaUlaZones("Lac du Halo Solaire"),
        UlaUlaInside) { Activities = AlolaActivities };

    /// <summary>
    /// Ula-Ula de Lune : le Lac du Halo Lunaire ; la CT du lac est rangée sous « Lac du Halo Solaire » dans la table de Lune
    /// (le nom du lieu de FlagsEditorEX) : dans le Lac du Halo Lunaire.
    /// </summary>
    public static readonly CompletionMap MoonUlaUla = UlaUla with
    {
        Zones = UlaUlaZones("Lac du Halo Lunaire"),
        Inside = [.. UlaUlaInside, ("Lac du Halo Solaire", "Lac du Halo Lunaire")],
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
}
