using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>Base SQLite en mémoire + dossier de copies de sécurité temporaire, pour tester les services.</summary>
public sealed class TestDatabase : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    public DbContextOptions<ApplicationDbContext> Options { get; }
    public IDbContextFactory<ApplicationDbContext> Factory { get; }
    public string BackupRoot { get; } = Path.Combine(Path.GetTempPath(), "monsuta-potaru-tests", Guid.NewGuid().ToString("N"));

    public TestDatabase(params string[] users)
    {
        _connection.Open(); // la base en mémoire vit tant que la connexion reste ouverte
        Options = new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(_connection).Options;
        Factory = new DbFactory(Options);
        Config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Bank:BackupPath"] = BackupRoot,
                [StoredSaveService.ScreenUploadsSetting] = "false",
            })
            .Build();
        using var db = NewContext();
        db.Database.EnsureCreated();
        db.Users.AddRange(users.Select(u => new ApplicationUser { Id = u, UserName = u }));
        db.SaveChanges();
    }

    public ApplicationDbContext NewContext() => new(Options);

    /// <summary>
    /// Ouvre All the Mons aux joueurs et aux visiteurs, comme « Gestion des droits » : fermé par défaut, un monde
    /// Minecraft serait refusé aux comptes de test. Pour une page, à appeler avant sa première lecture des droits
    /// (<see cref="MenuRightsService"/> les garde ensuite en mémoire).
    /// </summary>
    public void OpenAllTheMons()
    {
        using var db = NewContext();
        var open = new HashSet<string> { SiteFeatures.AllTheMons };
        var rights = MenuRights.AllOpen with { FeaturesForPlayers = open, FeaturesForVisitors = open };
        var setting = db.SiteSettings.FirstOrDefault(s => s.Key == MenuRightsService.SettingKey);
        if (setting is null)
        {
            setting = new SiteSetting { Key = MenuRightsService.SettingKey };
            db.SiteSettings.Add(setting);
        }
        setting.Value = MenuRightsService.Serialize(rights);
        setting.UpdatedAt = DateTime.UtcNow;
        db.SaveChanges();
    }

    /// <summary>
    /// Réglages des services : copies de sécurité dans un dossier temporaire, et contrôle des hackroms et des Pokémon modifiés
    /// (<see cref="SaveScreening"/>) coupé : la plupart des tests fabriquent des Pokémon que PKHeX juge illégaux (Charge sur
    /// un Pikachu, rencontre au lieu 0…). Les tests du contrôle le rallument (<see cref="ScreenUploads"/>). Une seule instance :
    /// un service déjà créé voit le changement.
    /// </summary>
    public IConfiguration Config { get; }

    /// <summary>Rallume le contrôle des envois (<see cref="SaveScreening"/>), coupé par défaut dans les tests.</summary>
    public void ScreenUploads() => Config[StoredSaveService.ScreenUploadsSetting] = "true";

    /// <summary>La même base ; note le texte des lectures (SELECT) envoyées, pour vérifier ce qu'un service lit ou ne lit pas.</summary>
    public IDbContextFactory<ApplicationDbContext> Recording(List<string> reads) => FactoryWith(new ReadRecorder(reads));

    /// <summary>Note le texte des lectures (SELECT) envoyées (voir <see cref="Recording"/>).</summary>
    public sealed class ReadRecorder(List<string> reads) : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<System.Data.Common.DbDataReader>> ReaderExecutingAsync(System.Data.Common.DbCommand command,
            CommandEventData eventData, InterceptionResult<System.Data.Common.DbDataReader> result, CancellationToken cancellationToken = default)
        {
            reads.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }

    /// <summary>Limites d'envois des services de cette base (les compteurs partent de zéro à chaque test).</summary>
    public AccountLimiter Limiter { get; } = new();

    public BankService Bank() =>
        new(Factory, new PokemonInfo(), NullLogger<BankService>.Instance, StoredSaves());

    /// <summary>
    /// Stocke ce fichier (sauvegarde de jeu ou zip d'un monde) dans « Mes sauvegardes » de <paramref name="owner"/>, puis
    /// l'ouvre comme dans « Transfert ».
    /// </summary>
    public async Task<SaveSession> OpenStoredAsync(string owner, string fileName, byte[] data)
    {
        var stored = await StoredSaves().AddAsync(owner, fileName, data);
        Assert.True(stored.Ok, stored.Message);
        var session = new SaveSession();
        Assert.Null(await Bank().OpenAsync(owner, StoredSaveId(owner, fileName), session));
        return session;
    }

    /// <summary>Identifiant de la sauvegarde stockée de ce nom.</summary>
    public int StoredSaveId(string owner, string fileName)
    {
        using var db = NewContext();
        return db.StoredSaves.Single(s => s.OwnerId == owner && s.FileName == fileName).Id;
    }

    /// <summary>Fichier actuel d'une sauvegarde stockée (pour un monde : tous ses fichiers gardés).</summary>
    public byte[] StoredData(int saveId)
    {
        using var db = NewContext();
        return db.StoredSaves.Single(s => s.Id == saveId).Data;
    }

    public StorageGroupService Groups() => new(Factory, NullLogger<StorageGroupService>.Instance);

    public StoredSaveService StoredSaves(ILogger<StoredSaveService>? logger = null, IDbContextFactory<ApplicationDbContext>? factory = null) =>
        new(factory ?? Factory, new PokemonInfo(), Config, new FakeEnvironment(), Limiter, logger ?? NullLogger<StoredSaveService>.Instance);

    /// <summary>
    /// Service de l'inventaire ; avec des <paramref name="interceptors"/> d'EF, pour provoquer ce que ferait un autre onglet au
    /// milieu d'une opération (voir <c>InventoryServiceTests</c>).
    /// </summary>
    public InventoryService Inventory(params IInterceptor[] interceptors) =>
        new(FactoryWith(interceptors), StoredSaves(), new PokemonInfo(), new SaveSummaryCache(), NullLogger<InventoryService>.Instance);

    /// <summary>La même base, avec ces intercepteurs d'EF (sans : <see cref="Factory"/>).</summary>
    public IDbContextFactory<ApplicationDbContext> FactoryWith(params IInterceptor[] interceptors) =>
        interceptors.Length == 0 ? Factory : new DbFactory(new DbContextOptionsBuilder<ApplicationDbContext>(Options).AddInterceptors(interceptors).Options);

    public ParkService Parks() => new(Factory, Inventory(), Cries, NullLogger<ParkService>.Instance);

    /// <summary>
    /// Cris « présents » pendant les tests (<see cref="PokemonCries"/>) : une liste fixe, la CI n'ayant les vrais qu'après
    /// le déploiement qui suit leur ajout. Toutes les espèces jusqu'à 1025 sauf Pikachu (un Pokémon muet), et deux formes
    /// (Méga-Dracaufeu X, Raichu d'Alola).
    /// </summary>
    public static readonly PokemonCries Cries =
        new([.. Enumerable.Range(1, 1025).Where(n => n != 25).Select(n => $"{n}.ogg"), "6-mega-x.ogg", "26-alola.ogg"]);

    /// <summary>Nom du dresseur de la sauvegarde « porte-monnaie » de <see cref="SetMoneyAsync"/>.</summary>
    public const string PurseTrainer = "Bourse";

    /// <summary>
    /// Donne au compte une sauvegarde stockée de Noir 2 (sans Pokémon, dresseur « Bourse ») qui contient
    /// <paramref name="money"/> Pokédollars, pour payer ses achats ; la même à chaque appel (son argent est remplacé, fichier
    /// et colonne). Rend son identifiant.
    /// </summary>
    public async Task<int> SetMoneyAsync(string owner, long money)
    {
        await using var db = NewContext();
        if (await db.StoredSaves.FirstOrDefaultAsync(s => s.OwnerId == owner && s.TrainerName == PurseTrainer) is not { } save)
        {
            var sav = new PKHeX.Core.SAV5B2W2 { OT = PurseTrainer, TID16 = (ushort)owner.Sum(c => c), SID16 = 4321, PlayedHours = 1, Money = (uint)money };
            var added = await StoredSaves().AddAsync(owner, $"bourse-{owner}.sav", sav.Write().ToArray());
            if (!added.Ok)
                throw new InvalidOperationException(added.Message);
            return await db.StoredSaves.Where(s => s.OwnerId == owner && s.TrainerName == PurseTrainer).Select(s => s.Id).SingleAsync();
        }
        if (!StoredSaveService.TryRead(save.Data, save.FileName, out var stored))
            throw new InvalidOperationException("Bourse illisible.");
        stored.Money = (uint)money;
        save.Data = stored.Write().ToArray();
        save.Money = money;
        await db.SaveChangesAsync();
        return save.Id;
    }

    /// <summary>Paie <paramref name="amount"/> avec cette sauvegarde (un achat sans effet), comme un vrai achat du site.</summary>
    public Task<Payment> PayAsync(string owner, int saveId, long amount) =>
        Inventory().PayAsync(owner, saveId, amount, WalletOperationKind.BuyPark, _ => Task.FromResult(new Purchase(null, "Test")));

    public SyncService Sync(ILogger<SyncService>? logger = null, IDbContextFactory<ApplicationDbContext>? factory = null) =>
        new(factory ?? Factory, StoredSaves(), new SaveSummaryCache(), logger ?? NullLogger<SyncService>.Instance);

    public AdminService Admin() => new(Factory, NullLogger<AdminService>.Instance);

    /// <summary>Envois refusés par le contrôle des hackroms (administration → « Envois refusés »).</summary>
    public RefusedUploadService RefusedUploads() =>
        new(Factory, StoredSaves(), Config, new FakeEnvironment(), NullLogger<RefusedUploadService>.Instance);

    /// <summary>Donne le rôle administrateur au compte.</summary>
    public void MakeAdmin(string userId)
    {
        using var db = NewContext();
        db.UserRoles.Add(new() { UserId = userId, RoleId = SiteRoles.AdminId });
        db.SaveChanges();
    }

    public PlayerService Players() => new(Factory);

    /// <summary>Service des échanges ; avec des <paramref name="interceptors"/> d'EF, comme <see cref="Inventory"/>.</summary>
    public TradeService Trades(params IInterceptor[] interceptors) =>
        new(FactoryWith(interceptors), StoredSaves(), new PokemonInfo(), new SaveSummaryCache(), NullLogger<TradeService>.Instance);

    public GtsService Gts(GtsEvents? events = null, IDbContextFactory<ApplicationDbContext>? factory = null) =>
        new(factory ?? Factory, StoredSaves(), new PokemonInfo(), new SaveSummaryCache(), events ?? new GtsEvents(), NullLogger<GtsService>.Instance);

    public void Dispose()
    {
        _connection.Dispose();
        Limiter.Dispose();
        if (Directory.Exists(BackupRoot))
            Directory.Delete(BackupRoot, recursive: true);
    }

    private sealed class DbFactory(DbContextOptions<ApplicationDbContext> options) : IDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext() => new(options);
    }

    /// <summary>Seul ContentRootPath sert (chemin des copies de sécurité, absolu ici de toute façon).</summary>
    internal sealed class FakeEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "MonsutaPotaru.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Test";
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}

/// <summary>
/// Journal qui garde ses lignes (texte final, comme dans la console), pour vérifier ce qui y est écrit ; avec leur niveau
/// et leur exception dans <see cref="Entries"/>.
/// </summary>
public sealed class RecordingLogger<T> : ILogger<T>
{
    public sealed record Entry(LogLevel Level, string Message, Exception? Exception);

    public List<string> Lines { get; } = [];

    public List<Entry> Entries { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        lock (Lines)
        {
            Lines.Add(formatter(state, exception));
            Entries.Add(new(logLevel, Lines[^1], exception));
        }
    }
}

/// <summary>Déplacements d'un groupe à l'autre, pour les tests qui ont besoin de Pokémon déjà rangés.</summary>
internal static class StorageGroupServiceExtensions
{
    /// <summary>Déplace ces Pokémon dans un groupe (null : « Stockage interne ») par la validation de « Transfert ».</summary>
    public static Task<StorageGroupResult> MoveAsync(this StorageGroupService groups, string ownerId, IReadOnlyCollection<int> pokemonIds, int? groupId) =>
        groups.MoveAsync(ownerId, [.. pokemonIds.Select(id => new PendingMove(new BankPokemon { Id = id }, groupId))]);
}
