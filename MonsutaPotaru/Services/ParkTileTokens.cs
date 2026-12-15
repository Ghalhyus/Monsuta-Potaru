using System.Globalization;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace MonsutaPotaru.Services;

/// <summary>
/// Jeton du jour des planches du parc (images/parc/tuiles/, pack Cute Fantasy de Kenmi). Sa licence interdit de les
/// redistribuer, même modifiées : elles ne sont servies qu'à une page qui affiche un parc (Parc, cache-cache, invités
/// compris), qui ajoute <c>?jeton=…</c> à leurs adresses (parc.js, option <c>tilesToken</c>). Sans jeton, ou avec un jeton
/// trop vieux ou inventé : 404 (Program.cs), donc pas de lien permanent à partager ni de fichiers que les robots gardent.
/// Le jeton porte la date (UTC) signée par Data Protection (clés du serveur, gardées entre deux démarrages) ; il est le
/// même toute la journée, pour que le navigateur garde les planches en cache, et celui de la veille reste bon (un parc
/// ouvert avant minuit qui recharge ses planches).
/// </summary>
public sealed class ParkTileTokens(IDataProtectionProvider protection, TimeProvider time, IWebHostEnvironment environment)
{
    /// <summary>Nom du paramètre de l'adresse qui porte le jeton.</summary>
    public const string Parameter = "jeton";

    private const string DayFormat = "yyyy-MM-dd";
    private readonly IDataProtector protector = protection.CreateProtector("MonsutaPotaru.ParkTiles");
    private readonly string images = Path.GetFullPath(Path.Combine(environment.WebRootPath, "images"));
    private readonly string tiles = Path.GetFullPath(Path.Combine(environment.WebRootPath, "images", "parc", "tuiles"))
        + Path.DirectorySeparatorChar;
    private readonly Lock gate = new();
    private (DateOnly Day, string Token)? current;

    /// <summary>
    /// Jeton du jour, signé une seule fois par jour : Data Protection donne un texte différent à chaque appel, et le
    /// navigateur ne garderait pas les planches d'un parc à l'autre.
    /// </summary>
    public string Current
    {
        get
        {
            var today = Today();
            lock (gate)
            {
                if (current is { } known && known.Day == today)
                    return known.Token;
                var token = protector.Protect(today.ToString(DayFormat, CultureInfo.InvariantCulture));
                current = (today, token);
                return token;
            }
        }
    }

    /// <summary>Vrai si <paramref name="token"/> est un jeton signé par ce serveur, d'aujourd'hui ou d'hier.</summary>
    public bool IsValid(string? token)
    {
        if (string.IsNullOrEmpty(token))
            return false;
        string day;
        try
        {
            day = protector.Unprotect(token);
        }
        catch (CryptographicException)
        {
            return false; // inventé, abîmé, ou signé avec une clé que le serveur n'a plus
        }
        if (!DateOnly.TryParseExact(day, DayFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var signed))
            return false;
        var today = Today();
        return signed == today || signed == today.AddDays(-1);
    }

    /// <summary>
    /// Vrai si la demande peut passer : hors des planches, ou avec un jeton bon. Une planche demandée sans jeton bon reçoit
    /// un 404 (Program.cs, avant UseStaticFiles).
    /// </summary>
    public bool Allows(HttpRequest request) => !IsTile(request.Path) || IsValid(request.Query[Parameter]);

    /// <summary>
    /// Vrai si l'adresse mène à un fichier du dossier des planches. Jugé sur le fichier que UseStaticFiles servirait, pas
    /// sur le début de l'adresse : « /images//parc/tuiles/… », « /images/parc//tuiles/… » ou, sous Windows,
    /// « /images/parc\tuiles\… » y mènent aussi. Sans tenir compte de la casse (disque de Windows).
    /// </summary>
    public bool IsTile(PathString path)
    {
        if (!path.StartsWithSegments("/images", StringComparison.OrdinalIgnoreCase, out var rest) || !rest.HasValue)
            return false;
        var file = Path.GetFullPath(Path.Combine(images, rest.Value.Replace('\\', '/').TrimStart('/')));
        return (file + Path.DirectorySeparatorChar).StartsWith(tiles, StringComparison.OrdinalIgnoreCase);
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
}
