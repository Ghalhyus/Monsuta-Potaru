using System.Collections.Frozen;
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
/// Un menu principal fermé ferme ses pages, sans changer leur propre réglage. Les fonctionnalités (<see cref="SiteFeatures"/>)
/// font l'inverse : seules celles ouvertes sont gardées, une fonctionnalité est fermée tant qu'on ne l'a pas cochée.
/// </summary>
public sealed record MenuRights(IReadOnlySet<string> ClosedToPlayers, IReadOnlySet<string> HiddenFromVisitors)
{
    /// <summary>Menus tous ouverts, fonctionnalités toutes fermées (rien d'enregistré).</summary>
    public static readonly MenuRights AllOpen = new(new HashSet<string>(), new HashSet<string>());

    /// <summary>Fonctionnalités ouvertes aux joueurs (comptes Standard).</summary>
    public IReadOnlySet<string> FeaturesForPlayers { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Fonctionnalités ouvertes aux visiteurs sans compte (ce qu'ils voient chez un joueur).</summary>
    public IReadOnlySet<string> FeaturesForVisitors { get; init; } = FrozenSet<string>.Empty;

    /// <summary>Cette fonctionnalité est ouverte à ce public (toujours aux administrateurs).</summary>
    public bool HasFeature(MenuAudience audience, string feature) => audience switch
    {
        MenuAudience.Players => FeaturesForPlayers.Contains(feature),
        MenuAudience.Visitors => FeaturesForVisitors.Contains(feature),
        _ => true,
    };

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

    /// <summary>All the Mons est ouvert à ce compte (d'après son cookie, comme les menus) : sinon, rien n'en paraît.</summary>
    public async Task<bool> AllowsAllTheMonsAsync(ClaimsPrincipal? user) =>
        (await CurrentAsync()).HasFeature(MenuRights.AudienceOf(user), SiteFeatures.AllTheMons);

    /// <summary>
    /// Ce compte a cette fonctionnalité, relu en base (pour les services, qui ne croient pas le navigateur) :
    /// administrateur (pas suspendu), ou fonctionnalité ouverte aux joueurs ; <paramref name="userId"/> null : un visiteur
    /// sans compte (fonctionnalité ouverte aux visiteurs).
    /// </summary>
    internal static async Task<bool> AllowsFeatureAsync(ApplicationDbContext db, string? userId, string feature)
    {
        if (userId is not null && await AdminService.IsAdminAsync(db, userId))
            return true;
        var json = await db.SiteSettings.Where(s => s.Key == SettingKey).Select(s => s.Value).FirstOrDefaultAsync();
        var rights = Parse(json);
        return userId is null ? rights.FeaturesForVisitors.Contains(feature) : rights.FeaturesForPlayers.Contains(feature);
    }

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

        var clean = new MenuRights(Known(rights.ClosedToPlayers), Known(rights.HiddenFromVisitors))
        {
            FeaturesForPlayers = KnownFeatures(rights.FeaturesForPlayers, MenuAudience.Players),
            FeaturesForVisitors = KnownFeatures(rights.FeaturesForVisitors, MenuAudience.Visitors),
        };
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
        await ResetClosedThemesAsync(db);
        Changed?.Invoke();
        return new(true, SavedMessage);
    }

    /// <summary>
    /// Thèmes fermés aux joueurs : leur choix est effacé, pour de bon (choix de l'utilisateur) ; ceux des administrateurs
    /// restent. Au démarrage, et à chaque enregistrement des droits.
    /// </summary>
    internal static async Task ResetClosedThemesAsync(ApplicationDbContext db)
    {
        var json = await db.SiteSettings.AsNoTracking().Where(s => s.Key == SettingKey).Select(s => s.Value).FirstOrDefaultAsync();
        if (Parse(json).FeaturesForPlayers.Contains(SiteFeatures.Themes))
            return;
        await db.Users.Where(u => u.Theme != null && !db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == SiteRoles.AdminId))
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Theme, (string?)null));
    }

    private static HashSet<string> Known(IEnumerable<string> keys) => keys.Where(SiteMenus.AllKeys.Contains).ToHashSet();

    private static HashSet<string> KnownFeatures(IEnumerable<string> keys, MenuAudience audience) =>
        keys.Where(k => SiteFeatures.IsKnown(k, audience)).ToHashSet();

    /// <summary>Forme gardée en base : les menus fermés et les fonctionnalités ouvertes, triés.</summary>
    private sealed record Stored(List<string>? Joueurs, List<string>? Visiteurs,
        List<string>? FonctionsJoueurs = null, List<string>? FonctionsVisiteurs = null);

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    internal static string Serialize(MenuRights rights) =>
        JsonSerializer.Serialize(new Stored([.. rights.ClosedToPlayers.Order()], [.. rights.HiddenFromVisitors.Order()],
            [.. rights.FeaturesForPlayers.Order()], [.. rights.FeaturesForVisitors.Order()]), Json);

    /// <summary>Droits lus en base ; absents ou illisibles : menus tout ouverts, fonctionnalités toutes fermées.</summary>
    internal static MenuRights Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return MenuRights.AllOpen;
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(json, Json);
            return new(Known(stored?.Joueurs ?? []), Known(stored?.Visiteurs ?? []))
            {
                FeaturesForPlayers = KnownFeatures(stored?.FonctionsJoueurs ?? [], MenuAudience.Players),
                FeaturesForVisitors = KnownFeatures(stored?.FonctionsVisiteurs ?? [], MenuAudience.Visitors),
            };
        }
        catch (JsonException)
        {
            return MenuRights.AllOpen;
        }
    }
}
