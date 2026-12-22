using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru;
using MonsutaPotaru.Api;
using MonsutaPotaru.Components;
using MonsutaPotaru.Components.Account;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using MonsutaPotaru.Services.Mail;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

builder.Services.AddCascadingAuthenticationState();
builder.Services.AddScoped<IdentityUserAccessor>();
builder.Services.AddScoped<IdentityRedirectManager>();
builder.Services.AddScoped<AuthenticationStateProvider, IdentityRevalidatingAuthenticationStateProvider>();

builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = IdentityConstants.ApplicationScheme;
        options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
    })
    .AddIdentityCookies();
// Cookie d'un compte supprimé, ou d'avant un changement de mot de passe : refusé tout de suite (AccountRestrictions).
builder.Services.ConfigureApplicationCookie(options => options.Events.OnValidatePrincipal = AccountRestrictions.ValidatePrincipalAsync);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

// Chemin SQLite relatif => relatif au dossier de l'application (et non au dossier courant).
var sqlite = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
if (!Path.IsPathRooted(sqlite.DataSource))
    sqlite.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqlite.DataSource);
Directory.CreateDirectory(Path.GetDirectoryName(sqlite.DataSource)!);
connectionString = sqlite.ToString();
// La fabrique enregistre aussi ApplicationDbContext en "scoped" (utilisé par Identity).
builder.Services.AddDbContextFactory<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Pseudo, connexion par l'adresse mail, messages en français : AccountService. Sans double authentification. Jetons des
// liens envoyés par mail (confirmation de l'adresse, mot de passe oublié) : AccountTokens.
builder.Services.AddIdentityCore<ApplicationUser>(AccountService.ConfigureIdentity)
    .AddRoles<IdentityRole>() // Standard, Administrateur (SiteRoles) : rôles dans le cookie de connexion
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddSignInManager()
    .AddErrorDescriber<FrenchIdentityErrorDescriber>()
    .AddAccountTokens();

// Mails du compte (Services/Mail) : mis en file par AccountMailService, envoyés en tâche de fond par Gmail
// (GMAIL_ADDRESS et GMAIL_APP_PASSWORD du .env), ou écrits dans le journal sans compte d'envoi (développement).
builder.Services.AddSingleton<MailSettings>();
builder.Services.AddSingleton<SiteInfo>(); // site en bêta ou non, adresse de contact
builder.Services.AddSingleton<MailQueue>();
if (new MailSettings(builder.Configuration).IsConfigured)
    builder.Services.AddSingleton<IMailSender, SmtpMailSender>();
else
    builder.Services.AddSingleton<IMailSender, LogMailSender>();
builder.Services.AddHostedService<MailDispatcher>();
builder.Services.AddScoped<AccountMailService>();
builder.Services.AddSingleton<AccountSettings>(); // réglages des comptes (connexion ratée, premier administrateur, copies)
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<PreferencesService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddSingleton<AccountRestrictions>(); // comptes suspendus, pseudos imposés, supprimés : en mémoire
builder.Services.AddScoped<ModerationService>(); // administration : suspendre, imposer un pseudo, supprimer, journal
builder.Services.AddScoped<PersonalDataService>(); // « Données personnelles » : export du compte en zip
builder.Services.AddHostedService<ModerationCleanup>(); // journal : oubli des comptes supprimés depuis un an
builder.Services.AddScoped<InviteService>(); // codes d'invitation à usage unique (inscription, administration)
builder.Services.AddSingleton<MenuRightsService>(); // droits des menus (« Gestion des droits »), gardés en mémoire
builder.Services.AddSingleton<DebugMode>(); // comptes en mode debug, en mémoire (jusqu'à la déconnexion)
builder.Services.AddScoped<DebugService>();
builder.Services.AddSingleton<AccountLimiter>(); // envois limités par adresse IP ou par compte (formulaires, sauvegardes, consoles 3DS)

// Clés qui chiffrent les cookies (connexion, formulaires) : gardées avec les données (volume Docker),
// sinon chaque mise à jour du conteneur en crée de nouvelles et déconnecte tout le monde.
var keysPath = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Bank:KeysPath"] ?? "Data/keys");
builder.Services.AddDataProtection()
    // Ancien nom du site, gardé exprès : les cookies de connexion sont protégés sous ce nom, le changer déconnecterait
    // tout le monde.
    .SetApplicationName("PokeBank")
    .PersistKeysToFileSystem(new DirectoryInfo(keysPath));

builder.Services.AddSingleton<NameFilter>(); // noms insultants : liste du site et règles de l'administration, en mémoire
builder.Services.AddScoped<NameModerationService>(); // administration → « Noms interdits »
builder.Services.AddSingleton<PokemonInfo>();
builder.Services.AddScoped<BankService>();
builder.Services.AddScoped<StorageGroupService>(); // « Mes groupes » : groupes du stockage interne
builder.Services.AddScoped<StoredSaveService>();
builder.Services.AddScoped<SaveConflicts>(); // administration → « Sauvegardes »
builder.Services.AddHostedService<BackupCleanup>(); // copies de sécurité des sauvegardes supprimées : effacées après 30 jours
builder.Services.AddScoped<RefusedUploadService>(); // administration → « Envois refusés »
builder.Services.AddSingleton<SaveSummaryCache>(); // résumés des sauvegardes stockées : un fichier lu une fois par version, un seul à la fois
builder.Services.AddScoped<InventoryService>();
builder.Services.AddScoped<ParkService>();
// Cris des Pokémon (images/cris, hors Git) : parc et combats
builder.Services.AddSingleton(sp => PokemonCries.FromWebRoot(sp.GetRequiredService<IWebHostEnvironment>().WebRootPath));
builder.Services.AddSingleton<ParkTileTokens>(); // jeton du jour des planches du parc (pack Cute Fantasy, à ne pas redistribuer)
builder.Services.AddScoped<LivingDexService>();
builder.Services.AddScoped<CompletionService>();
builder.Services.AddSingleton<WorldStepsCache>(); // complétion All the Mons : un monde lu une fois par version, un seul à la fois
builder.Services.AddScoped<RibbonService>(); // « Défis » → « Rubans »
builder.Services.AddScoped<StatisticsService>(); // page « Statistiques »
builder.Services.AddScoped<WalletState>();
builder.Services.AddScoped<SaveSession>();
builder.Services.AddScoped<PokemonOriginService>(); // vrai jeu d'origine des Pokémon de 1re et 2e génération (fiche)
builder.Services.AddScoped<SyncService>();
builder.Services.AddScoped<PlayerService>();
builder.Services.AddScoped<FriendService>();
builder.Services.AddSingleton<PlayerBlocks>(); // joueurs bloqués, en mémoire : échanges et parties en direct
builder.Services.AddScoped<BlockService>();
builder.Services.AddScoped<TradeService>();
builder.Services.AddSingleton<TradeHub>(); // échanges en cours, partagés entre les deux joueurs
builder.Services.AddScoped<GtsService>(); // Multijoueurs → GTS
builder.Services.AddSingleton<GtsEvents>(); // boîte de réception de la GTS changée (pastille du menu)
builder.Services.AddHostedService<GtsExpiry>(); // offres de la GTS arrivées à leur terme, toutes les heures
// Combats : simulateur de Pokémon Showdown (dossier showdown, Node.js), un processus par combat en cours.
builder.Services.AddSingleton(sp => ShowdownOptions.From(builder.Configuration, builder.Environment));
builder.Services.AddScoped<BattleService>();
builder.Services.AddSingleton(sp => new BattleHub(sp.GetRequiredService<ShowdownOptions>(),
    sp.GetRequiredService<ILogger<BattleHub>>())); // combats en cours, partagés entre les deux joueurs
builder.Services.AddHostedService<BattleRecorder>(); // résultats des combats terminés (statistiques)
builder.Services.AddScoped<ChessService>(); // résultats des parties d'échecs (statistiques)
builder.Services.AddScoped<ChessDraftService>(); // administration → « Brouillons d'échecs » (équipes essayées dans l'équilibrage)
builder.Services.AddScoped<MiniGameService>(); // onglet Mini-jeux des statistiques (tous les mini-jeux, puis chacun)
builder.Services.AddSingleton<ChessHub>(); // parties d'échecs en cours (Mini-jeux), partagées entre les deux joueurs
builder.Services.AddHostedService<ChessRecorder>(); // résultats des parties d'échecs terminées (statistiques)
builder.Services.AddScoped<HideSeekService>(); // cache-cache : Pokémon des collections à tirer, résultats (statistiques)
builder.Services.AddSingleton<HideSeekHub>(); // parties de cache-cache en cours (Mini-jeux), partagées entre les joueurs
builder.Services.AddHostedService<HideSeekRecorder>(); // résultats des parties de cache-cache terminées (statistiques)
builder.Services.AddSingleton<LiveActivity>(); // modération : échanges, combats et parties en cours d'un compte
builder.Services.AddSyncRateLimits(); // essais de codes de liaison 3DS
// Administration → Supervision : chiffres, relevé quotidien, présence des joueurs, journal des erreurs.
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<PresenceTracker>(); // onglets ouverts (comptes, visiteurs) et leur page
builder.Services.AddScoped<CircuitHandler, PresenceCircuitHandler>(); // dernière visite des comptes
builder.Services.AddScoped<SupervisionService>();
builder.Services.AddHostedService<SupervisionRecorder>(); // relevé des chiffres, une fois par jour
builder.Services.AddSingleton<SiteErrorQueue>();
builder.Services.AddSingleton<ILoggerProvider, SiteErrorLoggerProvider>(); // erreurs du journal gardées en base
builder.Services.AddHostedService<SiteErrorRecorder>();

var app = builder.Build();

// Crée / met à jour la base SQLite au démarrage.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await db.Database.MigrateAsync();
    await AdminService.InitializeAsync(db, app.Configuration, app.Logger); // premier code d'invitation (serveur neuf), premier administrateur
    await MenuRightsService.ResetClosedThemesAsync(db); // thèmes fermés aux joueurs : leur choix est effacé
    await scope.ServiceProvider.GetRequiredService<AccountRestrictions>().LoadAsync(db); // suspensions, pseudos imposés, règlement à accepter
    await scope.ServiceProvider.GetRequiredService<PlayerBlocks>().LoadAsync(db); // joueurs bloqués
    await BankService.FillSortNamesAsync(db); // nom de tri des Pokémon enregistrés avant son ajout
    await BankService.FillSpriteDetailsAsync(db); // sexe et objet tenu (image) des Pokémon enregistrés avant leur ajout
    await BankService.FillFilterDetailsAsync(db); // types, nature, IV... (filtres de « Ma collection ») des Pokémon plus anciens
    await BankService.FillOriginVersionsAsync(db); // jeu de capture (living dex) des Pokémon plus anciens
    await PokemonFingerprint.FillAsync(db); // empreinte (doublons) des Pokémon plus anciens
    await StoredSaveService.FillGameNamesAsync(db, scope.ServiceProvider.GetRequiredService<PokemonInfo>()); // jeux de groupe, Vert Feuille notées Rouge Feu
    await StoredSaveService.FillMoneyAsync(db); // argent et PCo des sauvegardes enregistrées avant ces colonnes
    await scope.ServiceProvider.GetRequiredService<NameModerationService>().ApplyAsync(); // noms insultants : Pokémon cachés, pseudos imposés
    await PokemonOrigins.FillAsync(db); // jeu d'origine des Pokémon des sauvegardes de 1re et 2e génération stockées avant cette mémoire
    await MemoryOwners.FillAsync(db); // souvenirs des transferts gardés pour tout le serveur : à chaque compte les siens
    await Gen3Memories.FillNaturesAsync(db); // Pokémon de la Game Boy venus de la 3G, enregistrés avant : leur nature, et plus de talent
}
PokemonSprites.Load(app.Environment.WebRootPath); // images des Pokémon et de leurs formes
ParkHabitats.Load(app.Environment.WebRootPath); // types de cases des cartes du parc
TradeSounds.Load(app.Environment.WebRootPath); // musiques de l'animation d'échange (images/sons, hors Git)

// En-têtes de sécurité (nosniff, Referrer-Policy, CSP stricte : aucun script écrit dans la page) : SecurityHeaders.cs. En
// bêta, les moteurs de recherche sont priés de ne pas référencer le site.
app.UseSecurityHeaders(app.Environment.IsDevelopment(), app.Services.GetRequiredService<SiteInfo>().IsBeta);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();

// Images (Pokémon, objets, sprites Donjon Mystère) : ni dans le dépôt ni dans la publication. En local, déposées par
// outils\recuperer-images.cmd ; en production, dossier du serveur (~/monsuta-potaru-images) monté à la place de wwwroot/images.
// Servies depuis le disque : MapStaticAssets ne connaît que les fichiers présents à la compilation.
var images = Path.Combine(app.Environment.WebRootPath, "images");
// Descriptions des images (AnimData.xml des sprites Donjon Mystère, listes .json) : revérifiées à chaque fois (304 si rien
// n'a changé). Sans consigne, le navigateur gardait un moment l'ancien AnimData.xml : animations ajoutées (Attack, Hurt)
// jamais jouées pour les Pokémon déjà vus.
app.Use(async (context, next) =>
{
    var path = context.Request.Path;
    if (path.StartsWithSegments("/images"))
    {
        // En développement, MapStaticAssets ajoute une route qui sert tout fichier de wwwroot, choisie avant ce middleware :
        // UseStaticFiles laissait alors passer les images, servies par cette route avec un avertissement de trois lignes par
        // fichier (« not found in the built time manifest »), des centaines au chargement du parc. Sous le débogueur de Visual
        // Studio, chaque ligne du journal part aussi dans la fenêtre Sortie, ce qui arrête l'appli un instant : parc très lent
        // à charger. Sans route, les images sont servies par UseStaticFiles, comme en production.
        context.SetEndpoint(null);
        if (path.Value!.EndsWith(".xml", StringComparison.OrdinalIgnoreCase)
                || path.Value.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
            context.Response.OnStarting(() =>
            {
                context.Response.Headers.CacheControl = "no-cache";
                return Task.CompletedTask;
            });
    }
    await next();
});
Directory.CreateDirectory(images); // absentes (nouveau poste) : le site affiche les images de remplacement
// Planches du parc (pack Cute Fantasy, licence : ni redistribution ni revente) : seulement avec le jeton du jour que le
// serveur met dans la page d'un parc (ParkTileTokens) ; sinon 404, comme un fichier absent.
var parkTiles = app.Services.GetRequiredService<ParkTileTokens>();
app.Use(async (context, next) =>
{
    if (!parkTiles.Allows(context.Request))
    {
        context.Response.StatusCode = StatusCodes.Status404NotFound;
        return;
    }
    await next();
});
// Cris des Pokémon (images/cris) : .ogg servi comme du son (« video/ogg » par défaut, que Safari peut refuser pour <audio>).
var imageTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
imageTypes.Mappings[".ogg"] = "audio/ogg";
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(images),
    RequestPath = "/images",
    ContentTypeProvider = imageTypes,
});


app.UseRateLimiter();
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    // Sans la CSP « frame-ancestors » que Blazor ajoute de lui-même : la nôtre la contient (SecurityHeaders.cs).
    .AddInteractiveServerRenderMode(options => options.ContentSecurityFrameAncestorsPolicy = null);

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();

// API du homebrew 3DS PokeBank Sync (envoi des sauvegardes depuis la console, jeton au lieu du cookie de connexion).
app.MapSyncEndpoints();

await app.RunAsync();
