using System.Security.Claims;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Routing;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Components.Layout;

/// <summary>
/// Ce que les menus du site ont en commun (menu du thème Classique et du Pokédex, <c>NavMenu</c> ; cadre du thème Ardoise,
/// <c>ArdoiseLayout</c>) : adresse de la page affichée, Pokédollars de toutes les sauvegardes et demandes reçues (amis, échanges,
/// combats), tenus à jour en direct.
/// </summary>
public abstract class SiteMenuBase : ComponentBase, IDisposable
{
    [Inject] protected NavigationManager NavigationManager { get; set; } = default!;
    [Inject] protected WalletState Wallet { get; set; } = default!;
    [Inject] private FriendService Friends { get; set; } = default!;
    [Inject] private TradeHub Trades { get; set; } = default!;
    [Inject] private BattleHub Battles { get; set; } = default!;
    [Inject] private ChessHub Chess { get; set; } = default!;
    [Inject] private HideSeekHub HideSeek { get; set; } = default!;
    [Inject] private GtsService Gts { get; set; } = default!;
    [Inject] private GtsEvents GtsEvents { get; set; } = default!;
    [Inject] private MenuRightsService RightsStore { get; set; } = default!;

    [CascadingParameter] private Task<AuthenticationState>? AuthState { get; set; }

    /// <summary>Adresse de la page affichée, relative à la racine du site (« sauvegardes/3ds »).</summary>
    protected string? currentUrl;

    private string? userId;
    protected int pendingRequests; // demandes d'ami reçues, relues à chaque navigation
    protected int tradeRequests; // demandes d'échange reçues (en direct, TradeHub)
    protected int battleRequests; // demandes de combat reçues (en direct, BattleHub)
    protected int gtsInbox; // Pokémon dans la boîte de réception de la GTS (relus à chaque navigation, et en direct)
    protected int chessRequests; // invitations aux échecs reçues (en direct, ChessHub) : pastille de « Mini-jeux »
    protected int hideSeekRequests; // invitations au cache-cache reçues (en direct, HideSeekHub) : pastille de « Mini-jeux »

    /// <summary>Invitations aux mini-jeux reçues, tous jeux confondus (pastille de la rubrique fermée).</summary>
    protected int GameRequests => chessRequests + hideSeekRequests;

    /// <summary>Droits des menus en vigueur (« Gestion des droits ») et audience du compte qui regarde.</summary>
    protected MenuRights rights = MenuRights.AllOpen;
    protected MenuAudience audience = MenuAudience.Visitors;

    /// <summary>Menus principaux affichés : ouverts, avec au moins une page ouverte.</summary>
    protected IEnumerable<SiteMenuSection> VisibleSections => SiteMenus.Sections.Where(s => rights.Shows(audience, s));

    /// <summary>Pages affichées d'un menu principal.</summary>
    protected IEnumerable<SiteMenuPage> VisiblePages(SiteMenuSection section) =>
        section.Pages.Where(p => rights.Allows(audience, section, p));

    /// <summary>Demandes reçues d'une page (pastille) : amis, échanges, GTS, combats, invitations aux mini-jeux.</summary>
    protected int BadgeOf(SiteMenuPage page) => page.Key switch
    {
        "amis" => pendingRequests,
        "echanges" => tradeRequests,
        "gts" => gtsInbox,
        "combats" => battleRequests,
        "echecs" => chessRequests,
        "cache-cache" => hideSeekRequests,
        _ => 0,
    };

    /// <summary>Total des demandes reçues des pages affichées d'un menu principal : sa pastille (« Multijoueurs », « Mini-jeux »).</summary>
    protected int SectionBadge(SiteMenuSection section) => VisiblePages(section).Sum(BadgeOf);

    // Rubriques du menu : fermées, chacune ouverte d'elle-même sur l'une de ses pages (puis ouvertes et fermées d'un clic).

    /// <summary>
    /// Rubrique ouverte d'elle-même : sur l'une de ses pages (« Défis » sur « livingdex/3 »). Les pages d'un autre joueur
    /// (« joueurs/sacha/inventaire ») ouvrent « Multijoueurs », pas « Inventaire ».
    /// </summary>
    protected bool IsSectionOn(SiteMenuSection section) => IsOn([.. SiteMenus.FirstSegments(section)]);

    /// <summary>Rubrique « Administration » ouverte : sur « Général », « Gestion des droits » ou « Supervision ».</summary>
    protected bool adminOpen => IsOn("administration");

    /// <summary>
    /// La page affichée est l'une de ces pages ou une page sous elles (« livingdex/3 », « collection?tri=nom ») ; la
    /// collection d'un autre joueur (« joueurs/sacha/collection ») relève de « joueurs ».
    /// </summary>
    private bool IsOn(params string[] pages)
    {
        if (currentUrl is not { } url)
            return false;
        var first = url.Split('/', '?', '#')[0];
        return pages.Any(p => string.Equals(first, p, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Menu du pseudo ouvert : sur les paramètres du profil ou les statistiques.</summary>
    protected bool accountOpen => currentUrl is { } url && (url.StartsWith("Account/Manage", StringComparison.OrdinalIgnoreCase) || IsOn("statistiques"));

    protected override async Task OnInitializedAsync()
    {
        currentUrl = NavigationManager.ToBaseRelativePath(NavigationManager.Uri);
        NavigationManager.LocationChanged += OnLocationChanged;
        Wallet.Changed += OnWalletChanged;
        Friends.Changed += OnFriendsChanged;
        Trades.RequestsChanged += OnTradeRequestsChanged;
        Battles.RequestsChanged += OnBattleRequestsChanged;
        Chess.RequestsChanged += OnChessRequestsChanged;
        HideSeek.RequestsChanged += OnHideSeekRequestsChanged;
        GtsEvents.InboxChanged += OnGtsInboxChanged;
        RightsStore.Changed += OnRightsChanged;
        rights = await RightsStore.CurrentAsync();

        // Pokédollars de toutes ses sauvegardes pour l'utilisateur connecté (rafraîchis par la page qui paie ou crédite).
        var user = AuthState is null ? null : (await AuthState).User;
        audience = MenuRights.AudienceOf(user);
        userId = user?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId is not null)
        {
            await Wallet.RefreshAsync(userId);
            pendingRequests = await Friends.PendingCountAsync(userId);
            tradeRequests = Trades.Incoming(userId).Count;
            battleRequests = Battles.Incoming(userId).Count;
            chessRequests = Chess.Incoming(userId).Count;
            hideSeekRequests = HideSeek.Incoming(userId).Count;
            gtsInbox = await Gts.InboxCountAsync(userId);
        }
    }

    private void OnGtsInboxChanged(string user)
    {
        if (user != userId)
            return;
        InvokeAsync(async () =>
        {
            gtsInbox = await Gts.InboxCountAsync(user);
            StateHasChanged();
        });
    }

    private void OnChessRequestsChanged(string user)
    {
        if (user != userId)
            return;
        InvokeAsync(() =>
        {
            chessRequests = Chess.Incoming(user).Count;
            StateHasChanged();
        });
    }

    private void OnHideSeekRequestsChanged(string user)
    {
        if (user != userId)
            return;
        InvokeAsync(() =>
        {
            hideSeekRequests = HideSeek.Incoming(user).Count;
            StateHasChanged();
        });
    }

    private void OnBattleRequestsChanged(string user)
    {
        if (user != userId)
            return;
        InvokeAsync(() =>
        {
            battleRequests = Battles.Incoming(user).Count;
            StateHasChanged();
        });
    }

    private void OnTradeRequestsChanged(string user)
    {
        if (user != userId)
            return;
        InvokeAsync(() =>
        {
            tradeRequests = Trades.Incoming(user).Count;
            StateHasChanged();
        });
    }

    private void OnRightsChanged() => InvokeAsync(async () =>
    {
        rights = await RightsStore.CurrentAsync();
        StateHasChanged();
    });

    private void OnWalletChanged() => InvokeAsync(StateHasChanged);

    private void OnFriendsChanged() => InvokeAsync(async () =>
    {
        if (userId is not null)
            pendingRequests = await Friends.PendingCountAsync(userId);
        StateHasChanged();
    });

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e) => InvokeAsync(async () =>
    {
        currentUrl = NavigationManager.ToBaseRelativePath(e.Location);
        if (userId is not null)
        {
            pendingRequests = await Friends.PendingCountAsync(userId);
            gtsInbox = await Gts.InboxCountAsync(userId);
        }
        StateHasChanged();
    });

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>Se désabonne des événements (navigation, Pokédollars, demandes reçues).</summary>
    protected virtual void Dispose(bool disposing)
    {
        if (!disposing)
            return;
        NavigationManager.LocationChanged -= OnLocationChanged;
        Wallet.Changed -= OnWalletChanged;
        Friends.Changed -= OnFriendsChanged;
        Trades.RequestsChanged -= OnTradeRequestsChanged;
        Battles.RequestsChanged -= OnBattleRequestsChanged;
        Chess.RequestsChanged -= OnChessRequestsChanged;
        HideSeek.RequestsChanged -= OnHideSeekRequestsChanged;
        GtsEvents.InboxChanged -= OnGtsInboxChanged;
        RightsStore.Changed -= OnRightsChanged;
    }
}
