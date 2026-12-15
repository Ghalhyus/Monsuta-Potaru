using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Administration → Supervision, côté services : chiffres du site, relevé quotidien, comptes par semaine, fréquentation,
/// présence des joueurs (<see cref="PresenceTracker"/>) et journal des erreurs (<see cref="SiteErrorLoggerProvider"/>,
/// <see cref="SiteErrorRecorder"/>).
/// </summary>
public sealed class SupervisionServiceTests : IDisposable
{
    private sealed class ManualTime : TimeProvider
    {
        // Vendredi 4 décembre 2026, 15 h (UTC) : sa semaine commence le lundi 30 novembre
        public DateTimeOffset Now { get; set; } = new(2026, 12, 4, 15, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly TestDatabase _db = new("sacha", "ondine", "pierre");
    private readonly ManualTime _time = new();
    private readonly PresenceTracker _presence;
    private readonly SupervisionService _supervision;

    public SupervisionServiceTests()
    {
        _presence = new PresenceTracker(_time);
        _supervision = new SupervisionService(_db.Factory, _presence, _time);
        using var db = _db.NewContext();
        db.UserRoles.Add(new() { UserId = "sacha", RoleId = SiteRoles.AdminId });
        db.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    private DateTime Now => _time.Now.UtcDateTime;

    private void Add(Action<ApplicationDbContext> change)
    {
        using var db = _db.NewContext();
        change(db);
        db.SaveChanges();
    }

    private static StoredSave Save(string owner, string game, int n) => new()
    {
        OwnerId = owner, IdentityKey = $"{owner}-{game}-{n}", FileName = $"{n}.sav", GameName = game, Data = [1],
    };

    /// <summary>Un peu de tout : deux sauvegardes de Noire 2 et une de Platine, une amitié (deux lignes), deux échanges, une partie de cache-cache à deux joueurs, une offre GTS en cours et une finie.</summary>
    private void FillSite()
    {
        Add(db =>
        {
            db.StoredSaves.AddRange(Save("sacha", "Noire 2", 1), Save("ondine", "Noire 2", 2), Save("pierre", "Platine", 3));
            db.Friendships.AddRange(new Friendship { UserId = "sacha", FriendId = "ondine", Since = Now },
                new Friendship { UserId = "ondine", FriendId = "sacha", Since = Now });
            db.TradeRecords.AddRange(new TradeRecord { At = Now, FirstId = "sacha", SecondId = "ondine" },
                new TradeRecord { At = Now, FirstId = "ondine", SecondId = "sacha" });
            var game = Guid.NewGuid();
            db.HideSeekRecords.AddRange(new HideSeekRecord { GameId = game, At = Now, UserId = "sacha", Outcome = "Won" },
                new HideSeekRecord { GameId = game, At = Now, UserId = "ondine", Outcome = "Lost" });
            db.GtsPokemon.AddRange(new GtsPokemon { OwnerId = "sacha", Status = GtsStatus.Offered, Data = [1] },
                new GtsPokemon { OwnerId = "sacha", Status = GtsStatus.Received, Data = [1] });
        });
    }

    private static int ValueOf(SupervisionActivity activity, string key) => activity.Values.Single(v => v.Metric.Key == key).Value;

    // --- Chiffres du site ---

    [Fact]
    public async Task Activity_CountsTheSite()
    {
        FillSite();

        var activity = await _supervision.ActivityAsync("sacha");

        Assert.NotNull(activity);
        Assert.Equal(3, ValueOf(activity, "comptes"));
        Assert.Equal(3, ValueOf(activity, "sauvegardes"));
        Assert.Equal(1, ValueOf(activity, "amities")); // une amitié, deux lignes
        Assert.Equal(2, ValueOf(activity, "echanges"));
        Assert.Equal(1, ValueOf(activity, "cache-cache")); // une partie, une ligne par joueur
        Assert.Equal(1, ValueOf(activity, "offres-gts")); // l'offre finie ne compte pas
        Assert.Equal(0, ValueOf(activity, "combats"));
        // Par jeu : le plus stocké d'abord
        Assert.Equal([("Noire 2", 2), ("Platine", 1)], activity.SavesByGame);
        Assert.Null(activity.FirstSnapshot);
        // Tous les chiffres du catalogue, dans son ordre
        Assert.Equal(SupervisionMetrics.All.Select(m => m.Key), activity.Values.Select(v => v.Metric.Key));
    }

    [Fact]
    public async Task InternalStorage_LeavesOutThePokemonOfStoredSaves()
    {
        // BankPokemon garde aussi une copie des Pokémon de chaque sauvegarde stockée (StoredSaveId) : pas le stockage interne
        var save = Save("sacha", "Platine", 1);
        var group = new StorageGroup { OwnerId = "sacha", Name = "Living Dex Global", CreatedAt = Now };
        Add(db =>
        {
            db.StoredSaves.Add(save);
            db.StorageGroups.Add(group);
        });
        Add(db => db.BankPokemon.AddRange(
            new BankPokemon { OwnerId = "sacha", Data = [1] }, // groupe par défaut
            new BankPokemon { OwnerId = "sacha", Data = [1], StorageGroupId = group.Id }, // autre groupe : toujours le stockage interne
            new BankPokemon { OwnerId = "sacha", Data = [1], StoredSaveId = save.Id },
            new BankPokemon { OwnerId = "sacha", Data = [1], StoredSaveId = save.Id }));

        var activity = await _supervision.ActivityAsync("sacha");

        Assert.Equal(2, ValueOf(activity!, "pokemon"));
    }

    [Fact]
    public async Task TotalPokemon_IsEveryCollectionSlot()
    {
        // Comme les « Emplacements » de « Ma collection » (CollectionCapacity), tous comptes : stockage interne, Pokémon
        // des sauvegardes stockées, GTS (offres et boîte de réception)
        var save = Save("ondine", "Platine", 1);
        Add(db => db.StoredSaves.Add(save));
        Add(db =>
        {
            db.BankPokemon.AddRange(new BankPokemon { OwnerId = "sacha", Data = [1] },
                new BankPokemon { OwnerId = "ondine", Data = [1], StoredSaveId = save.Id },
                new BankPokemon { OwnerId = "ondine", Data = [1], StoredSaveId = save.Id });
            db.GtsPokemon.AddRange(new GtsPokemon { OwnerId = "sacha", Status = GtsStatus.Offered, Data = [1] },
                new GtsPokemon { OwnerId = "pierre", Status = GtsStatus.Received, Data = [1] });
        });

        var activity = await _supervision.ActivityAsync("sacha");

        Assert.Equal(5, ValueOf(activity!, "pokemon-total"));
        await using var db = _db.NewContext();
        var slots = 0;
        foreach (var owner in new[] { "sacha", "ondine", "pierre" })
            slots += (await CollectionCapacity.GetUsageAsync(db, owner)).Used;
        Assert.Equal(slots, ValueOf(activity!, "pokemon-total")); // la somme des emplacements des joueurs
    }

    [Fact]
    public async Task EveryReading_IsForAdministratorsOnly()
    {
        FillSite();
        Add(db => db.SiteErrors.Add(new SiteError { At = Now, Category = "Test", Message = "Panne" }));

        Assert.Null(await _supervision.ActivityAsync("ondine"));
        Assert.Null(await _supervision.HistoryAsync("ondine", "comptes"));
        Assert.Null(await _supervision.WeeklyAsync("ondine", "echanges"));
        Assert.Null(await _supervision.AttendanceAsync("ondine"));
        Assert.Null(await _supervision.ErrorsAsync("ondine"));
        Assert.False(await _supervision.ClearErrorsAsync("ondine"));
        Assert.Single(await _supervision.ErrorsAsync("sacha") ?? []); // rien d'effacé
    }

    // --- Relevé quotidien ---

    [Fact]
    public async Task RecordSnapshot_TakesOnePerDay()
    {
        FillSite();

        Assert.True(await _supervision.RecordSnapshotAsync());
        Add(db => db.StoredSaves.Add(Save("sacha", "Platine", 4)));
        Assert.False(await _supervision.RecordSnapshotAsync()); // déjà pris aujourd'hui : rien ne change
        _time.Now = _time.Now.AddDays(1);
        Assert.True(await _supervision.RecordSnapshotAsync());

        await using var db = _db.NewContext();
        var snapshots = await db.SupervisionSnapshots.OrderBy(s => s.Day).ToListAsync();
        Assert.Equal([new DateOnly(2026, 12, 4), new DateOnly(2026, 12, 5)], snapshots.Select(s => s.Day));
        var first = JsonSerializer.Deserialize<Dictionary<string, int>>(snapshots[0].Values)!;
        Assert.Equal(SupervisionMetrics.All.Select(m => m.Key).Order(), first.Keys.Order());
        Assert.Equal(3, first["sauvegardes"]);
        Assert.Equal(2, first["echanges"]);
        var history = await _supervision.HistoryAsync("sacha", "sauvegardes");
        Assert.Equal([3, 4], history!.Select(p => p.Value)); // la sauvegarde ajoutée compte au relevé du lendemain
        Assert.Equal(new DateOnly(2026, 12, 4), (await _supervision.ActivityAsync("sacha"))!.FirstSnapshot);
    }

    [Fact]
    public async Task History_FollowsTheSnapshots_AndSkipsThoseWithoutTheMetric()
    {
        Add(db => db.SupervisionSnapshots.AddRange(
            // Relevé d'avant l'arrivée du chiffre « rubans » : sauté pour sa courbe
            new SupervisionSnapshot { Day = new(2026, 12, 1), Values = """{"comptes":1}""" },
            new SupervisionSnapshot { Day = new(2026, 12, 3), Values = """{"comptes":3,"rubans":7}""" },
            new SupervisionSnapshot { Day = new(2026, 12, 2), Values = """{"comptes":2,"rubans":5}""" }));

        Assert.Equal([new SupervisionPoint(new(2026, 12, 1), 1), new(new(2026, 12, 2), 2), new(new(2026, 12, 3), 3)],
            await _supervision.HistoryAsync("sacha", "comptes"));
        Assert.Equal([new SupervisionPoint(new(2026, 12, 2), 5), new(new(2026, 12, 3), 7)],
            await _supervision.HistoryAsync("sacha", "rubans"));
        Assert.Null(await _supervision.HistoryAsync("sacha", "inconnu"));
    }

    // --- Par semaine ---

    [Fact]
    public async Task Weekly_CountsEachWeekFromMonday()
    {
        Add(db => db.TradeRecords.AddRange(
            new TradeRecord { At = new(2026, 11, 30, 0, 0, 0, DateTimeKind.Utc) },  // lundi de cette semaine
            new TradeRecord { At = new(2026, 12, 4, 14, 0, 0, DateTimeKind.Utc) },  // aujourd'hui
            new TradeRecord { At = new(2026, 11, 29, 23, 59, 0, DateTimeKind.Utc) }, // dimanche : semaine d'avant
            new TradeRecord { At = new(2026, 9, 14, 12, 0, 0, DateTimeKind.Utc) },  // lundi de la plus ancienne semaine montrée
            new TradeRecord { At = new(2026, 9, 13, 12, 0, 0, DateTimeKind.Utc) })); // trop ancien

        var weeks = await _supervision.WeeklyAsync("sacha", "echanges");

        Assert.NotNull(weeks);
        Assert.Equal(SupervisionService.Weeks, weeks.Count);
        Assert.Equal(new SupervisionPoint(new(2026, 9, 14), 1), weeks[0]);
        Assert.Equal(new SupervisionPoint(new(2026, 11, 23), 1), weeks[^2]);
        Assert.Equal(new SupervisionPoint(new(2026, 11, 30), 2), weeks[^1]);
        Assert.Equal(4, weeks.Sum(w => w.Value));
        Assert.All(weeks, w => Assert.Equal(DayOfWeek.Monday, w.Day.DayOfWeek));
        Assert.Null(await _supervision.WeeklyAsync("sacha", "inconnu"));
    }

    [Fact]
    public async Task Weekly_HideAndSeek_CountsGamesNotPlayers()
    {
        var game = Guid.NewGuid();
        Add(db => db.HideSeekRecords.AddRange(
            new HideSeekRecord { GameId = game, At = Now, UserId = "sacha" },
            new HideSeekRecord { GameId = game, At = Now, UserId = "ondine" },
            new HideSeekRecord { GameId = game, At = Now, UserId = "pierre" }));

        var weeks = await _supervision.WeeklyAsync("sacha", "cache-cache");

        Assert.Equal(1, weeks![^1].Value);
    }

    [Theory]
    [InlineData(2026, 11, 30, 2026, 11, 30)] // lundi
    [InlineData(2026, 12, 4, 2026, 11, 30)] // vendredi
    [InlineData(2026, 12, 6, 2026, 11, 30)] // dimanche
    [InlineData(2027, 1, 2, 2026, 12, 28)] // samedi, semaine à cheval sur deux années
    public void MondayOf_StartsTheWeek(int y, int m, int d, int my, int mm, int md) =>
        Assert.Equal(new DateOnly(my, mm, md), SupervisionService.MondayOf(new DateOnly(y, m, d)));

    // --- Fréquentation ---

    [Fact]
    public async Task Attendance_ActiveAccounts_AndLastVisits()
    {
        Add(db =>
        {
            db.Users.Single(u => u.Id == "ondine").LastSeenAt = Now.AddDays(-2);
            db.Users.Single(u => u.Id == "pierre").LastSeenAt = Now.AddDays(-20);
            db.Users.Add(new ApplicationUser { Id = "ancien", UserName = "ancien@kanto.fr" }); // pas de pseudo, jamais vu
        });
        _presence.Open("c1", "sacha", () => "/collection");
        _presence.Open("c2", "sacha", () => "/parc"); // deux onglets : un joueur
        _presence.Open("c3", null, () => "/"); // visiteur

        var attendance = await _supervision.AttendanceAsync("sacha");

        Assert.NotNull(attendance);
        Assert.Equal(1, attendance.Online);
        Assert.Equal(1, attendance.Visitors);
        Assert.Equal(1, attendance.Active7);
        Assert.Equal(2, attendance.Active30);
        // En ligne d'abord, puis du plus récent au plus ancien, les jamais vus à la fin
        Assert.Equal(["sacha", "ondine", "pierre", null], attendance.Visits.Select(v => v.Pseudo));
        Assert.Equal([true, false, false, false], attendance.Visits.Select(v => v.Online));
        Assert.Null(attendance.Visits[^1].LastSeenAt);
    }

    [Fact]
    public async Task ActiveMetrics_CountTheLastVisits()
    {
        Add(db =>
        {
            db.Users.Single(u => u.Id == "sacha").LastSeenAt = Now.AddDays(-6);
            db.Users.Single(u => u.Id == "ondine").LastSeenAt = Now.AddDays(-8);
        });

        var activity = await _supervision.ActivityAsync("sacha");

        Assert.Equal(1, ValueOf(activity!, "actifs-7-jours"));
        Assert.Equal(2, ValueOf(activity!, "actifs-30-jours"));
    }

    [Fact]
    public void Presence_FollowsTheCircuits()
    {
        var changes = 0;
        _presence.Changed += () => changes++;

        _presence.Open("c1", "sacha", () => "/collection");
        _presence.Open("c2", null, () => "/");

        Assert.Equal(["sacha"], _presence.ConnectedUsers());
        Assert.Equal(1, _presence.Visitors());
        Assert.Equal("/collection", _presence.PageOf("c1"));
        Assert.Null(_presence.PageOf("inconnu"));

        _presence.Close("c1");
        _presence.Close("c1"); // déjà fermé : pas de nouvel avis
        Assert.Empty(_presence.ConnectedUsers());
        Assert.Equal(3, changes);
    }

    [Fact]
    public void Presence_WritesTheLastVisitAtMostOncePerHour()
    {
        Assert.True(_presence.ShouldWrite("sacha", out var first));
        Assert.Equal(Now, first);
        _time.Now = _time.Now.AddMinutes(59);
        Assert.False(_presence.ShouldWrite("sacha", out _));
        Assert.True(_presence.ShouldWrite("ondine", out _)); // chaque compte a son heure
        _time.Now = _time.Now.AddMinutes(1);
        Assert.True(_presence.ShouldWrite("sacha", out _));
    }

    // --- Journal des erreurs ---

    /// <summary>Un journal qui n'écrit que dans <see cref="SiteErrorLoggerProvider"/>, avec les portées des requêtes HTTP.</summary>
    private (ILogger Logger, SiteErrorQueue Queue) ErrorLog(string category = "MonsutaPotaru.Test")
    {
        var queue = new SiteErrorQueue();
        var provider = new SiteErrorLoggerProvider(queue, _presence, _time);
        var factory = LoggerFactory.Create(b => b.SetMinimumLevel(LogLevel.Trace).AddProvider(provider)
            .Configure(o => o.ActivityTrackingOptions = ActivityTrackingOptions.None));
        return (factory.CreateLogger(category), queue);
    }

    private static List<SiteError> Drain(SiteErrorQueue queue)
    {
        var errors = new List<SiteError>();
        while (queue.Reader.TryRead(out var error))
            errors.Add(error);
        return errors;
    }

    [Fact]
    public void ErrorLog_KeepsErrorsAndCriticals_Only()
    {
        var (logger, queue) = ErrorLog();

        logger.LogWarning("Attention");
        logger.LogInformation("Info");
        logger.LogError(new InvalidOperationException("Boum"), "Échec pour {Pseudo}", "sacha");
        logger.LogCritical("Arrêt");

        var errors = Drain(queue);
        Assert.Equal(["Échec pour sacha", "Arrêt"], errors.Select(e => e.Message));
        Assert.Equal([false, true], errors.Select(e => e.Critical));
        Assert.Contains("System.InvalidOperationException: Boum", errors[0].Exception);
        Assert.Null(errors[1].Exception);
        Assert.All(errors, e => Assert.Equal("MonsutaPotaru.Test", e.Category));
        Assert.All(errors, e => Assert.Equal(Now, e.At));
    }

    [Fact]
    public void ErrorLog_FindsThePage()
    {
        var (logger, queue) = ErrorLog();
        _presence.Open("circuit-1", "sacha", () => "/collection");

        // Requête HTTP (rendu statique, pages du compte) : son chemin
        using (logger.BeginScope(new Dictionary<string, object?> { ["RequestPath"] = "/Account/Login" }))
            logger.LogError("Requête");
        // Message d'un circuit (« /_blazor ») : pas une page…
        using (logger.BeginScope(new Dictionary<string, object?> { ["RequestPath"] = "/_blazor" }))
        {
            logger.LogError("Circuit");
            // … sauf si l'erreur nomme son circuit (erreur non gérée d'une page)
            logger.LogError("Erreur non gérée du circuit {CircuitId}", "circuit-1");
        }

        Assert.Equal(["/Account/Login", null, "/collection"], Drain(queue).Select(e => e.Page));
    }

    [Fact]
    public async Task ErrorLog_ActionOfACircuit_GivesItsPage()
    {
        var (logger, queue) = ErrorLog();

        await Task.Run(() =>
        {
            SiteErrorLoggerProvider.CurrentPage.Value = () => "/administration/supervision";
            logger.LogError("Pendant un clic");
        });
        logger.LogError("Ailleurs"); // la page ne vaut que pour le traitement qui l'a posée

        Assert.Equal(["/administration/supervision", null], Drain(queue).Select(e => e.Page));
    }

    [Fact]
    public void ErrorLog_CutsLongTexts_AndIgnoresItsOwnWriting()
    {
        var (logger, queue) = ErrorLog();

        logger.LogError("{Text}", new string('a', 5000));
        using (SiteErrorLoggerProvider.Suppress())
            logger.LogError("Pendant l'écriture des erreurs");
        logger.LogError("Après");

        var errors = Drain(queue);
        Assert.Equal(SiteErrorLoggerProvider.MessageLength, errors[0].Message.Length);
        Assert.EndsWith("…", errors[0].Message);
        Assert.Equal("Après", errors[1].Message);
        Assert.Equal(2, errors.Count);
    }

    [Fact]
    public async Task ErrorRecorder_KeepsTheLatest200()
    {
        var first = Enumerable.Range(1, 150).Select(i => new SiteError { At = Now, Category = "Test", Message = $"Erreur {i}" }).ToList();
        var then = Enumerable.Range(151, 100).Select(i => new SiteError { At = Now, Category = "Test", Message = $"Erreur {i}" }).ToList();

        await SiteErrorRecorder.SaveAsync(_db.Factory, first);
        await SiteErrorRecorder.SaveAsync(_db.Factory, then);

        var errors = await _supervision.ErrorsAsync("sacha");
        Assert.Equal(SiteErrorRecorder.Kept, errors!.Count);
        Assert.Equal("Erreur 250", errors[0].Message); // la plus récente d'abord
        Assert.Equal("Erreur 51", errors[^1].Message);

        Assert.True(await _supervision.ClearErrorsAsync("sacha"));
        Assert.Empty((await _supervision.ErrorsAsync("sacha"))!);
    }

    [Fact]
    public async Task ErrorRecorder_WritesWhatTheLogQueues()
    {
        var (logger, queue) = ErrorLog();
        using var recorder = new SiteErrorRecorder(queue, _db.Factory, Microsoft.Extensions.Logging.Abstractions.NullLogger<SiteErrorRecorder>.Instance);
        await recorder.StartAsync(CancellationToken.None);

        logger.LogError("Panne de la GTS");

        var saved = await WaitForErrorsAsync(1);
        Assert.Equal("Panne de la GTS", saved.Single().Message);
        await recorder.StopAsync(CancellationToken.None);
    }

    private async Task<List<SiteError>> WaitForErrorsAsync(int count)
    {
        for (var i = 0; i < 100; i++)
        {
            await using var db = _db.NewContext();
            var errors = await db.SiteErrors.ToListAsync();
            if (errors.Count >= count)
                return errors;
            await Task.Delay(50);
        }
        throw new TimeoutException("Erreurs jamais écrites.");
    }
}
