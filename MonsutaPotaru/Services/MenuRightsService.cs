using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;

namespace MonsutaPotaru.Services;

/// <summary>À qui s'appliquent les droits des menus : les administrateurs voient tout.</summary>
public enum MenuAudience
{
    Visitors,
    Players,
    Administrators,
}

/// <summary>
/// Droits des menus (« Gestion des droits ») : les menus fermés aux joueurs (comptes Standard) et ceux cachés aux visiteurs
/// sans compte, par clé (<see cref="SiteMenus"/>). Seuls les refus sont gardés : un menu ajouté au site est ouvert à tous.
/// Un menu principal fermé ferme ses pages, sans changer leur propre réglage.
/// </summary>
public sealed record MenuRights(IReadOnlySet<string> ClosedToPlayers, IReadOnlySet<string> HiddenFromVisitors)
{
    public static readonly MenuRights AllOpen = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>Le réglage propre de ce menu (principal ou page), sans regarder son menu principal.</summary>
    public bool IsChecked(MenuAudience audience, string key) => audience switch
    {
        MenuAudience.Players => !ClosedToPlayers.Contains(key),
        MenuAudience.Visitors => !HiddenFromVisitors.Contains(key),
        _ => true,
    };

    /// <summary>Cette page est ouverte : elle et son menu principal.</summary>
    public bool Allows(MenuAudience audience, SiteMenuSection section, SiteMenuPage page) =>
        IsChecked(audience, section.Key) && IsChecked(audience, page.Key);

    /// <summary>La page de cette clé est ouverte (avec son menu principal).</summary>
    public bool Allows(MenuAudience audience, string pageKey)
    {
        var (section, page) = SiteMenus.Find(pageKey);
        return Allows(audience, section, page);
    }

    /// <summary>Ce menu principal s'affiche : coché, et au moins une de ses pages ouverte.</summary>
    public bool Shows(MenuAudience audience, SiteMenuSection section) =>
        section.Pages.Any(p => Allows(audience, section, p));

    /// <summary>Toutes les pages du menu dont relève cette adresse sont ouvertes (<see cref="SiteMenus.PagesFor"/>).</summary>
    public bool AllowsUrl(MenuAudience audience, string? relativeUrl) =>
        SiteMenus.PagesFor(relativeUrl).All(p => Allows(audience, p.Key));

    /// <summary>Audience d'un compte connecté ou non, d'après son cookie (rôle Administrateur).</summary>
    public static MenuAudience AudienceOf(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
            return MenuAudience.Visitors;
        return user.IsInRole(SiteRoles.Admin) ? MenuAudience.Administrators : MenuAudience.Players;
    }
}

/// <summary>
/// Droits des menus, gardés en base (réglage <see cref="SettingKey"/> de <c>SiteSettings</c>, en JSON : rien écrit = tout
/// ouvert) et en mémoire (singleton), relus seulement au premier usage. <see cref="Changed"/> prévient les menus et les
/// pages ouvertes d'un changement : ils se mettent à jour tout de suite.
/// </summary>
public sealed class MenuRightsService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public const string SettingKey = "MenuRights";
    public const string SavedMessage = "Droits enregistrés.";

    private readonly SemaphoreSlim gate = new(1, 1);
    private MenuRights? current;

    /// <summary>Les droits viennent de changer (enregistrés depuis « Gestion des droits »).</summary>
    public event Action? Changed;

    /// <summary>Droits en vigueur (lus en base la première fois).</summary>
    public async Task<MenuRights> CurrentAsync()
    {
        if (current is { } known)
            return known;
        await gate.WaitAsync();
        try
        {
            if (current is null)
            {
                await using var db = await dbFactory.CreateDbContextAsync();
                var json = await db.SiteSettings.Where(s => s.Key == SettingKey).Select(s => s.Value).FirstOrDefaultAsync();
                current = Parse(json);
            }
            return current;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>Enregistre les droits, après avoir revérifié en base que l'appelant est administrateur ; clés inconnues ignorées.</summary>
    public async Task<AdminResult> SaveAsync(string callerId, MenuRights rights)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        if (!await AdminService.IsAdminAsync(db, callerId))
            return new(false, AdminService.NotAdminMessage);

        var clean = new MenuRights(Known(rights.ClosedToPlayers), Known(rights.HiddenFromVisitors));
        var setting = await db.SiteSettings.FirstOrDefaultAsync(s => s.Key == SettingKey);
        if (setting is null)
        {
            setting = new SiteSetting { Key = SettingKey };
            db.SiteSettings.Add(setting);
        }
        setting.Value = Serialize(clean);
        setting.UpdatedAt = DateTime.UtcNow;
        await gate.WaitAsync();
        try
        {
            await db.SaveChangesAsync();
            current = clean;
        }
        finally
        {
            gate.Release();
        }
        Changed?.Invoke();
        return new(true, SavedMessage);
    }

    private static HashSet<string> Known(IEnumerable<string> keys) => keys.Where(SiteMenus.AllKeys.Contains).ToHashSet();

    /// <summary>Forme gardée en base : les clés fermées, triées.</summary>
    private sealed record Stored(List<string>? Joueurs, List<string>? Visiteurs);

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static string Serialize(MenuRights rights) =>
        JsonSerializer.Serialize(new Stored([.. rights.ClosedToPlayers.Order()], [.. rights.HiddenFromVisitors.Order()]), Json);

    /// <summary>Droits lus en base ; absents ou illisibles : tout ouvert.</summary>
    internal static MenuRights Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return MenuRights.AllOpen;
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(json, Json);
            return new(Known(stored?.Joueurs ?? []), Known(stored?.Visiteurs ?? []));
        }
        catch (JsonException)
        {
            return MenuRights.AllOpen;
        }
    }
}
