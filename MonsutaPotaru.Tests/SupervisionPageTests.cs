using System.Globalization;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using MonsutaPotaru.Components.Pages;
using MonsutaPotaru.Components.Shared;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Page Administration → Supervision : onglets Activité, Fréquentation (en direct) et Erreurs ; courbes en SVG
/// (<see cref="SupervisionChart"/>) ; suivi des circuits (<see cref="PresenceCircuitHandler"/>).
/// </summary>
public sealed class SupervisionPageTests : PageTestContext
{
    private NavigationManager Navigation => Services.GetRequiredService<NavigationManager>();
    private PresenceTracker Presence => Services.GetRequiredService<PresenceTracker>();

    private static readonly DateTime Now = DateTime.UtcNow;

    /// <summary>« sacha » administrateur (en base et dans son cookie) : avant tout service lu (bUnit).</summary>
    private void SignInAdmin()
    {
        MakeAdmin("sacha");
        SignIn("sacha", SiteRoles.Admin);
    }

    private IRenderedComponent<Supervision> Open(string query = "")
    {
        Navigation.NavigateTo("administration/supervision" + query);
        return Render<Supervision>();
    }

    private void Add(Action<ApplicationDbContext> change)
    {
        using var db = Db.NewContext();
        change(db);
        db.SaveChanges();
    }

    private static string Text(AngleSharp.Dom.IElement element) => element.TextContent.Trim();

    /// <summary>Valeur de la tuile de ce libellé.</summary>
    private static string Tile(IRenderedComponent<Supervision> cut, string label) =>
        Text(cut.FindAll(".stat-tiles .card").Single(c => Text(c.QuerySelector(".stat-label")!) == label).QuerySelector(".stat-value")!);

    [Theory]
    [InlineData(null, Supervision.SupervisionTab.Activity)]
    [InlineData("frequentation", Supervision.SupervisionTab.Attendance)]
    [InlineData("ERREURS", Supervision.SupervisionTab.Errors)]
    [InlineData("n-importe-quoi", Supervision.SupervisionTab.Activity)]
    public void Tab_InTheAddress(string? slug, Supervision.SupervisionTab tab)
    {
        Assert.Equal(tab, Supervision.TabFromSlug(slug));
        if (slug is not null && tab != Supervision.SupervisionTab.Activity)
            Assert.Equal(slug.ToLowerInvariant(), Supervision.TabSlug(tab));
        Assert.Null(Supervision.TabSlug(Supervision.SupervisionTab.Activity)); // l'onglet par défaut n'est pas écrit
    }

    [Fact]
    public void NoLongerAdministratorInTheDatabase_SeesNothing()
    {
        SignIn("sacha", SiteRoles.Admin); // rôle encore dans le cookie, plus en base

        var cut = Open();

        Assert.Equal(AdminService.NotAdminMessage, Text(cut.Find("p.text-danger")));
        Assert.Empty(cut.FindAll(".stats-tabs"));
    }

    // --- Activité ---

    [Fact]
    public async Task Activity_TilesByGroup_AndSavesByGame()
    {
        SignInAdmin();
        await StoreBw2("sacha");
        await StoreBw2("ondine", ot: "Ondine");
        Add(db => db.TradeRecords.Add(new TradeRecord { At = Now, FirstId = "sacha", SecondId = "ondine" }));

        var cut = Open();

        Assert.Equal(["Activité", "Fréquentation", "Erreurs"], cut.FindAll(".stats-tabs a").Select(Text));
        Assert.Equal("active", cut.FindAll(".stats-tabs a")[0].ClassList.First(c => c == "active"));
        Assert.Equal(["Joueurs", "Pokémon et sauvegardes", "Défis", "Multijoueurs", "Mini-jeux"], cut.FindAll(".stat-group-title").Select(Text));
        Assert.Equal("3", Tile(cut, "Comptes"));
        Assert.Equal("2", Tile(cut, "Sauvegardes stockées"));
        Assert.Equal("1", Tile(cut, "Échanges"));
        Assert.DoesNotContain(cut.FindAll(".stat-label"), l => Text(l) == "Actifs sur 7 jours"); // dans « Fréquentation »
        var game = cut.Find("table.supervision-games tbody tr");
        Assert.Equal(["Jeu de génération 5", "2"], game.QuerySelectorAll("td").Select(Text)); // nom des sauvegardes de test
    }

    [Fact]
    public void Activity_WaitsForTwoSnapshots_BeforeDrawing()
    {
        SignInAdmin();
        var cut = Open();
        Assert.Equal("Aucun relevé pour l'instant : le premier est pris au démarrage du site.", Text(cut.Find(".supervision-empty")));

        Add(db => db.SupervisionSnapshots.Add(new SupervisionSnapshot { Day = new(2026, 12, 3), Values = """{"comptes":2}""" }));
        cut = Open();
        Assert.Equal("Premier relevé le 3 décembre 2026 : la courbe se dessine dès le deuxième.", Text(cut.Find(".supervision-empty")));
        Assert.Single(cut.FindAll(".supervision-chart")); // seulement « Par semaine »
    }

    [Fact]
    public void Activity_HistoryOfTheChosenMetric()
    {
        SignInAdmin();
        Add(db => db.SupervisionSnapshots.AddRange(
            new SupervisionSnapshot { Day = new(2026, 12, 3), Values = """{"comptes":2,"sauvegardes":5}""" },
            new SupervisionSnapshot { Day = new(2026, 12, 4), Values = """{"comptes":3,"sauvegardes":8}""" }));
        var cut = Open();

        var chart = cut.Find(".supervision-chart.chart-line");
        Assert.Equal("Comptes", chart.QuerySelector("svg")!.GetAttribute("aria-label"));
        Assert.Equal(["jeudi 3 décembre 2026 : 2", "vendredi 4 décembre 2026 : 3"], chart.QuerySelectorAll("title").Select(Text));

        cut.Find("#supervision-courbe").Change("sauvegardes");

        chart = cut.Find(".supervision-chart.chart-line");
        Assert.Equal("Sauvegardes stockées", chart.QuerySelector("svg")!.GetAttribute("aria-label"));
        Assert.Equal(["5", "8"], chart.QuerySelectorAll(".chart-values tbody td.text-end").Select(Text));
    }

    [Fact]
    public void Activity_Weekly_BarsOfTheChosenEvent()
    {
        SignInAdmin();
        Add(db =>
        {
            db.TradeRecords.Add(new TradeRecord { At = Now });
            db.BattleRecords.AddRange(new BattleRecord { At = Now }, new BattleRecord { At = Now }, new BattleRecord { At = Now.AddDays(-7) });
        });
        var cut = Open();

        var chart = cut.Find(".supervision-chart.chart-bars");
        Assert.Equal(SupervisionService.Weeks, chart.QuerySelectorAll(".chart-point").Length);
        Assert.Single(chart.QuerySelectorAll(".chart-bar")); // une barre par semaine non vide
        var monday = SupervisionService.MondayOf(DateOnly.FromDateTime(Now));
        Assert.Equal($"Semaine du {monday.ToString("d MMMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))} : 1",
            Text(chart.QuerySelectorAll("title")[^1]));

        cut.Find("#supervision-semaines").Change("combats");

        chart = cut.Find(".supervision-chart.chart-bars");
        Assert.Equal(2, chart.QuerySelectorAll(".chart-bar").Length);
        Assert.Equal("Combats", chart.QuerySelector("svg")!.GetAttribute("aria-label"));
    }

    // --- Fréquentation ---

    [Fact]
    public void Attendance_LastVisits_AndLiveCounts()
    {
        SignInAdmin();
        var seen = new DateTime(2026, 12, 2, 9, 30, 0, DateTimeKind.Utc);
        UpdateUser("ondine", u => u.LastSeenAt = seen);
        Presence.Open("circuit-sacha", "sacha", () => "/administration/supervision");

        var cut = Open("?onglet=frequentation");

        Assert.Equal("1", Tile(cut, "Joueurs connectés"));
        Assert.Equal("0", Tile(cut, "Visiteurs sans compte"));
        var rows = cut.FindAll("table.supervision-visits tbody tr").Select(r => r.QuerySelectorAll("td").Select(Text).ToArray()).ToList();
        Assert.Equal(["sacha", "En ligne"], rows[0]);
        Assert.Equal(["ondine", seen.ToLocalTime().ToString("dd/MM/yyyy HH:mm")], rows[1]);
        Assert.Equal(["pierre", "Jamais vu"], rows[2]);

        // Un visiteur et Pierre arrivent : la page se met à jour d'elle-même
        Presence.Open("circuit-visiteur", null, () => "/");
        Presence.Open("circuit-pierre", "pierre", () => "/collection");

        cut.WaitForAssertion(() => Assert.Equal("2", Tile(cut, "Joueurs connectés")));
        Assert.Equal("1", Tile(cut, "Visiteurs sans compte"));
        Assert.Equal("En ligne", Text(cut.FindAll("table.supervision-visits tbody tr").Single(r => r.TextContent.Contains("pierre")).QuerySelectorAll("td")[1]));
    }

    [Fact]
    public void Attendance_StopsListening_WhenThePageCloses()
    {
        SignInAdmin();
        var cut = Open("?onglet=frequentation");

        cut.Instance.Dispose();

        Presence.Open("circuit-pierre", "pierre", () => "/collection");
        Assert.Equal("0", Tile(cut, "Joueurs connectés")); // plus relue
    }

    [Fact]
    public async Task CircuitHandler_OpensTheCircuit_AndWritesTheLastVisit()
    {
        SignInAdmin();
        Navigation.NavigateTo("collection?tri=nom");
        var handler = new PresenceCircuitHandler(Presence, Services.GetRequiredService<AuthenticationStateProvider>(), Navigation, Db.Factory);

        await handler.OpenAsync("circuit-1");
        await handler.TouchAsync();

        Assert.Equal(["sacha"], Presence.ConnectedUsers());
        Assert.Equal("/collection", Presence.PageOf("circuit-1")); // sans la chaîne de requête
        var seen = Rows<ApplicationUser>().Single(u => u.Id == "sacha").LastSeenAt;
        Assert.NotNull(seen);
        Assert.InRange(seen.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);

        // Deuxième onglet dans l'heure : rien de réécrit
        UpdateUser("sacha", u => u.LastSeenAt = seen.Value.AddMinutes(-30));
        await handler.TouchAsync();
        Assert.Equal(seen.Value.AddMinutes(-30), Rows<ApplicationUser>().Single(u => u.Id == "sacha").LastSeenAt);
    }

    // --- Erreurs ---

    [Fact]
    public async Task Errors_ListedMostRecentFirst_AndCleared()
    {
        SignInAdmin();
        await SiteErrorRecorder.SaveAsync(Db.Factory, [
            new SiteError { At = Now.AddMinutes(-5), Category = "MonsutaPotaru.Services.GtsService", Page = "/gts", Message = "Offre introuvable",
                Exception = "System.InvalidOperationException: Offre introuvable" },
            new SiteError { At = Now, Critical = true, Category = "Microsoft.Hosting", Message = "Arrêt" },
        ]);
        var cut = Open("?onglet=erreurs");

        Assert.Equal("2", Text(cut.Find(".block-count")));
        var items = cut.FindAll(".supervision-errors .list-group-item");
        Assert.Equal(["Arrêt", "Offre introuvable"], items.Select(i => Text(i.QuerySelector(".supervision-error-message")!)));
        Assert.Equal(["Page inconnue", "/gts"], items.Select(i => Text(i.QuerySelector(".supervision-error-page")!)));
        Assert.NotNull(items[0].QuerySelector(".badge.text-bg-danger"));
        Assert.Null(items[1].QuerySelector(".badge.text-bg-danger"));
        Assert.Equal("System.InvalidOperationException: Offre introuvable", Text(items[1].QuerySelector(".supervision-error-exception")!));

        // « Tout effacer » demande confirmation ; « Annuler » ne touche à rien
        cut.FindAll("button").Single(b => Text(b) == "Tout effacer").Click();
        cut.FindAll("button").Single(b => Text(b) == "Annuler").Click();
        Assert.Equal(2, Rows<SiteError>().Count);
        cut.FindAll("button").Single(b => Text(b) == "Tout effacer").Click();
        cut.FindAll("button").Single(b => Text(b) == "Effacer les erreurs").Click();

        Assert.Empty(Rows<SiteError>());
        Assert.Equal("Aucune erreur.", Text(cut.Find(".block p.text-muted")));
        Assert.DoesNotContain(cut.FindAll("button"), b => Text(b) == "Tout effacer");
    }

    [Fact]
    public async Task Errors_Refresh_ShowsTheNewOnes()
    {
        SignInAdmin();
        var cut = Open("?onglet=erreurs");
        Assert.Equal("Aucune erreur.", Text(cut.Find(".block p.text-muted")));

        await SiteErrorRecorder.SaveAsync(Db.Factory, [new SiteError { At = Now, Category = "Test", Message = "Nouvelle" }]);
        cut.FindAll("button").Single(b => Text(b) == "Actualiser").Click();

        Assert.Equal("Nouvelle", Text(cut.Find(".supervision-error-message")));
    }

    // --- Courbes ---

    [Theory]
    [InlineData(0, 4)]
    [InlineData(4, 4)]
    [InlineData(5, 5)]
    [InlineData(9, 10)] // pas de 2
    [InlineData(37, 40)] // pas de 10
    [InlineData(90, 100)] // pas de 20
    [InlineData(120, 150)] // pas de 50
    [InlineData(1000, 1000)] // pas de 200
    [InlineData(1001, 1500)] // pas de 500
    public void Chart_AxisTop_RoundSteps(int max, int top) => Assert.Equal(top, SupervisionChart.YMax(max));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(9, 2)]
    [InlineData(37, 10)]
    [InlineData(120, 50)]
    public void Chart_AxisStep_FiveStepsAtMost(int max, int step) => Assert.Equal(step, SupervisionChart.YStep(max));

    [Fact]
    public void Chart_Line_PointsAndAxis()
    {
        var points = new SupervisionPoint[] { new(new(2026, 12, 1), 0), new(new(2026, 12, 2), 2), new(new(2026, 12, 3), 4) };

        var cut = Render<SupervisionChart>(p => p.Add(x => x.Points, points).Add(x => x.Label, "Comptes"));

        // Axe de 0 à 4 : cinq graduations ; trois dates dessous (premier, milieu, dernier)
        Assert.Equal(["0", "1", "2", "3", "4", "1 déc.", "2 déc.", "3 déc."], cut.FindAll("text.chart-axis").Select(Text));
        // Le premier point en bas à gauche, le dernier en haut à droite (coordonnées avec un point décimal)
        Assert.Equal("48,210 377,111 706,12", cut.Find("polyline").GetAttribute("points"));
        Assert.DoesNotContain("chart-dense", cut.Find("figure").ClassList);
    }

    [Fact]
    public void Chart_ManyDays_DotsOnHoverOnly()
    {
        var points = Enumerable.Range(0, SupervisionChart.DotsLimit + 1).Select(i => new SupervisionPoint(new DateOnly(2026, 1, 1).AddDays(i), i)).ToArray();

        var cut = Render<SupervisionChart>(p => p.Add(x => x.Points, points).Add(x => x.Label, "Comptes"));

        Assert.Contains("chart-dense", cut.Find("figure").ClassList);
        Assert.Equal(points.Length, cut.FindAll(".chart-dot").Count);
    }

    [Fact]
    public void Chart_Bars_RoundedOnTopOnly_AndNoneForAnEmptyWeek()
    {
        var points = new SupervisionPoint[] { new(new(2026, 11, 23), 0), new(new(2026, 11, 30), 4) };

        var cut = Render<SupervisionChart>(p => p.Add(x => x.Points, points).Add(x => x.Weekly, true).Add(x => x.Label, "Échanges"));

        var bar = cut.Find(".chart-bar").GetAttribute("d")!;
        Assert.StartsWith("M", bar);
        Assert.EndsWith("V210 Z", bar); // posée sur l'axe
        Assert.Equal(2, cut.FindAll(".chart-point").Count); // la semaine vide garde sa bulle
        Assert.Equal(["Semaine du", "Échanges"], cut.FindAll(".chart-values th").Select(Text));
    }
}
