using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;

namespace MonsutaPotaru.Tests;

/// <summary>
/// Le site entier, démarré comme en vrai (Program.cs) par WebApplicationFactory, avec sa propre base SQLite, ses copies et
/// ses clés dans un dossier temporaire : inscription, connexion, pages du compte (formulaires envoyés par le serveur), toutes
/// les pages rendues côté serveur, et l'API de la 3DS.
/// </summary>
public sealed class SiteFactory : WebApplicationFactory<Program>
{
    public const string InviteCode = "code-des-tests";
    public const string Password = "Mot-de-passe-1";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "monsuta-potaru-site", Guid.NewGuid().ToString("N"));

    /// <summary>Base du site de test (jamais Data/app.db, la base de l'appli lancée en développement).</summary>
    public string DatabasePath => Path.Combine(_folder, "site.db");

    /// <summary>Environnement du site : Development (par défaut) ou Production (page d'erreur, HSTS, CSP stricte).</summary>
    public string EnvironmentName { get; init; } = "Development";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_folder);
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={DatabasePath};Pooling=False");
        builder.UseSetting("Bank:BackupPath", Path.Combine(_folder, "backups"));
        builder.UseSetting("Bank:KeysPath", Path.Combine(_folder, "keys"));
        builder.UseSetting("Bank:InviteCode", InviteCode);
        builder.UseSetting("Bank:AdminPseudo", "Sacha");
    }

    /// <summary>Navigateur qui garde ses cookies (connexion, jetons antiforgery).</summary>
    public HttpClient Browser() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = true, HandleCookies = true });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_folder, recursive: true); }
        catch (IOException) { /* fichier encore ouvert : le dossier temporaire sera nettoyé plus tard */ }
    }
}

public sealed class SiteTests(SiteFactory site) : IClassFixture<SiteFactory>
{
    private static readonly HtmlParser Parser = new();

    /// <summary>
    /// Envoie un formulaire de la page comme le navigateur : ses champs (cachés compris : jeton antiforgery, nom du formulaire)
    /// avec leurs valeurs, remplacées ou complétées par <paramref name="values"/>.
    /// </summary>
    private static async Task<(HttpResponseMessage Response, string Html)> Submit(HttpClient browser, string url, string formName,
        IDictionary<string, string> values)
    {
        var page = await browser.GetStringAsync(url);
        var document = Parser.ParseDocument(page);
        var form = document.QuerySelectorAll("form").FirstOrDefault(f =>
                       f.QuerySelector($"input[name=_handler][value='{formName}']") is not null)
                   ?? throw new InvalidOperationException($"Formulaire « {formName} » absent de {url} :\n{page}");
        var fields = form.QuerySelectorAll("input[name]")
            .Where(i => i.GetAttribute("type") is not ("checkbox" or "radio") || i.HasAttribute("checked"))
            .GroupBy(i => i.GetAttribute("name")!)
            .ToDictionary(g => g.Key, g => g.First().GetAttribute("value") ?? "");
        foreach (var (name, value) in values)
            fields[name] = value;
        var action = form.GetAttribute("action") is { Length: > 0 } a ? a : url;
        var response = await browser.PostAsync(action, new FormUrlEncodedContent(fields));
        return (response, await response.Content.ReadAsStringAsync());
    }

    private static Task<(HttpResponseMessage Response, string Html)> Register(HttpClient browser, string pseudo, string email,
        string invite = SiteFactory.InviteCode) =>
        Submit(browser, "/Account/Register", "register", new Dictionary<string, string>
        {
            ["Input.Pseudo"] = pseudo,
            ["Input.Email"] = email,
            ["Input.Password"] = SiteFactory.Password,
            ["Input.ConfirmPassword"] = SiteFactory.Password,
            ["Input.InviteCode"] = invite,
        });

    private static Task<(HttpResponseMessage Response, string Html)> Login(HttpClient browser, string email, string password = SiteFactory.Password) =>
        Submit(browser, "/Account/Login", "login", new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.RememberMe"] = "true",
        });

    [Fact]
    public async Task Anonymous_SeesTheHome_AndIsSentToTheLogin()
    {
        var browser = site.Browser();
        var home = await browser.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        // Plus de bouton des échecs sur l'accueil (retiré le 2026-11-23) : le lien reste sur la page de connexion
        Assert.DoesNotContain("Rejoindre une partie d'échecs avec un code", WebUtility.HtmlDecode(await home.Content.ReadAsStringAsync()));
        Assert.True(File.Exists(site.DatabasePath)); // la base temporaire, pas celle du poste
        Assert.True(home.Headers.Contains("Content-Security-Policy"));
        var page = await browser.GetAsync("/inventaire");
        Assert.Contains("/Account/Login", page.RequestMessage!.RequestUri!.ToString());
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Account/Register")).StatusCode);
        Assert.Contains("href=\"mini-jeux/echecs\"", await browser.GetStringAsync("/Account/Login"));
        // Échecs : ouverts sans compte, pour rejoindre une partie publique (rien d'autre), le code du lien déjà rempli
        var chess = await browser.GetAsync("/mini-jeux/echecs?code=abcd-2345");
        Assert.Equal(HttpStatusCode.OK, chess.StatusCode);
        Assert.DoesNotContain("/Account/Login", chess.RequestMessage!.RequestUri!.AbsolutePath);
        var chessHtml = WebUtility.HtmlDecode(await chess.Content.ReadAsStringAsync());
        Assert.Contains("Rejoindre une partie", chessHtml);
        Assert.Contains("value=\"ABCD 2345\"", chessHtml);
        Assert.DoesNotContain("Nouvelle partie", chessHtml);
        // Cache-cache : de même (lien sur la connexion, code du lien rempli, pas de « Nouvelle partie » sans compte)
        Assert.Contains("href=\"mini-jeux/cache-cache\"", await browser.GetStringAsync("/Account/Login"));
        var hideSeek = await browser.GetAsync("/mini-jeux/cache-cache?code=abcd-2345");
        Assert.Equal(HttpStatusCode.OK, hideSeek.StatusCode);
        Assert.DoesNotContain("/Account/Login", hideSeek.RequestMessage!.RequestUri!.AbsolutePath);
        var hideSeekHtml = WebUtility.HtmlDecode(await hideSeek.Content.ReadAsStringAsync());
        Assert.Contains("Rejoindre une partie", hideSeekHtml);
        Assert.Contains("value=\"ABCD 2345\"", hideSeekHtml);
        Assert.DoesNotContain("Nouvelle partie", hideSeekHtml);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Account/AccessDenied")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Account/InvalidUser")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Error")).StatusCode);
        var json = await browser.GetAsync("/images/introuvable.json"); // en-tête « no-cache » des descriptions d'images
        Assert.Equal(HttpStatusCode.NotFound, json.StatusCode);
    }

    /// <summary>
    /// En développement, les images (hors de la compilation) sont servies par UseStaticFiles comme en production, et non par
    /// la route de MapStaticAssets qui sert tout wwwroot : elle écrivait un avertissement par fichier, des centaines au
    /// chargement du parc, qui le rendaient très lent sous le débogueur de Visual Studio.
    /// </summary>
    [Fact]
    public async Task Images_AreServedWithoutAWarningPerFile_InDevelopment()
    {
        var logs = new CapturedLogs();
        using var host = site.WithWebHostBuilder(b => b.ConfigureLogging(l => l.AddProvider(logs)));
        var webRoot = host.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var folder = Path.Combine(webRoot, "images", "essai-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(folder, "AnimData.xml"), "<AnimData/>");
            await File.WriteAllBytesAsync(Path.Combine(folder, "Idle-Anim.png"), [0x89, 0x50, 0x4E, 0x47]);
            var browser = host.CreateClient();
            var xml = await browser.GetAsync($"/images/{Path.GetFileName(folder)}/AnimData.xml");
            Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
            Assert.Equal("<AnimData/>", await xml.Content.ReadAsStringAsync());
            Assert.True(xml.Headers.CacheControl?.NoCache); // les descriptions : revérifiées à chaque fois
            var png = await browser.GetAsync($"/images/{Path.GetFileName(folder)}/Idle-Anim.png");
            Assert.Equal(HttpStatusCode.OK, png.StatusCode);
            Assert.NotEqual(true, png.Headers.CacheControl?.NoCache);
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/images/{Path.GetFileName(folder)}/Walk-Anim.png")).StatusCode);
            Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("StaticAsset"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Journal du site gardé en mémoire (catégorie, niveau).</summary>
    private sealed class CapturedLogs : ILoggerProvider
    {
        public System.Collections.Concurrent.ConcurrentQueue<(string Category, LogLevel Level)> Entries { get; } = new();
        public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);
        public void Dispose() { }

        private sealed class Logger(CapturedLogs owner, string category) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel logLevel) => true;
            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) => owner.Entries.Enqueue((category, logLevel));
        }
    }

    [Fact]
    public async Task Register_Refused_WithAWrongCode_OrInvalidFields()
    {
        var browser = site.Browser();
        var (_, wrongCode) = await Register(browser, "Refusé", "refuse@exemple.fr", invite: "mauvais");
        Assert.Contains("alert-danger", wrongCode);
        var (_, invalid) = await Submit(browser, "/Account/Register", "register", new Dictionary<string, string>
        {
            ["Input.Email"] = "pas une adresse",
            ["Input.Password"] = "court",
            ["Input.ConfirmPassword"] = "autre",
        });
        Assert.Contains("text-danger", invalid);
        var (_, login) = await Login(browser, "personne@exemple.fr", "Faux-mot-de-passe-1");
        Assert.Contains("alert-danger", login);
    }

    [Fact]
    public async Task Account_EveryPageRenders_ThenTheAccountPagesWork()
    {
        var browser = site.Browser();
        var (registered, _) = await Register(browser, "Sacha", "sacha@exemple.fr");
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);

        // Toutes les pages, rendues par le serveur (menu replié : cookie lu par App.razor)
        browser.DefaultRequestHeaders.Add("Cookie", "menu=replie");
        string[] pages =
        [
            "/", "/transfert", "/collection", "/inventaire", "/inventaire/transfert", "/parc", "/livingdex", "/livingdex/9999", "/rubans", "/rubans/9999", "/completion", "/completion/9999", "/sauvegardes",
            "/sauvegardes/3ds", "/amis", "/joueurs", "/joueurs/Sacha", "/joueurs/Sacha/collection", "/joueurs/Sacha/parc",
            "/joueurs/Sacha/inventaire", "/joueurs/Sacha/livingdex", "/joueurs/Sacha/completion", "/joueurs/Inconnu", "/echanges", "/combats",
            "/statistiques", "/administration", "/Account/Manage", "/Account/Manage/Email", "/Account/Manage/ChangePassword",
            "/Account/Manage/Themes", "/Account/Manage/Preferences", "/Account/Manage/Visibility", "/Account/Manage/PersonalData",
            "/Account/Manage/DeletePersonalData", "/Account/Pseudo",
        ];
        foreach (var url in pages)
            Assert.True((await browser.GetAsync(url)).IsSuccessStatusCode, url);

        // Thème Pokédex : le menu latéral classique sur chaque page ; puis retour à Ardoise (par défaut)
        var (themed, _) = await Submit(browser, "/Account/Manage/Themes", "theme", new Dictionary<string, string> { ["Key"] = SiteThemes.Pokedex });
        Assert.True(themed.IsSuccessStatusCode);
        foreach (var url in new[] { "/", "/inventaire", "/administration", "/amis", "/Account/Manage" })
            Assert.Contains("nav-scrollable", await browser.GetStringAsync(url));
        await Submit(browser, "/Account/Manage/Themes", "theme", new Dictionary<string, string> { ["Key"] = "inconnu" });

        // Visibilité
        var (_, visibility) = await Submit(browser, "/Account/Manage/Visibility", "visibility", new Dictionary<string, string>
        {
            ["Input.Audience"] = "Friends",
            ["Input.Collection"] = "true",
        });
        Assert.Contains("alert-success", visibility);

        // Préférences : tris par défaut enregistrés (une valeur trafiquée donne le tri d'origine), affichés, puis rétablis
        var (_, sorts) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string>
        {
            ["Action"] = "save",
            ["tri-ct"] = "nom",
            ["ordre-ct"] = "desc",
            ["tri-baies"] = "pirate",
            ["tri-collection"] = "pokedex",
            ["ordre-collection"] = "asc",
            ["tri-livingdex"] = "completion",
            ["ordre-livingdex"] = "desc",
            ["tri-completion"] = "completion",
            ["ordre-completion"] = "desc",
            ["tri-completion-lieux"] = "completion",
            ["ordre-completion-lieux"] = "desc",
            ["tri-rubans"] = "completion",
        });
        var saved = Parser.ParseDocument(sorts);
        Assert.Contains("Tris par défaut enregistrés.", saved.QuerySelector(".alert")?.TextContent ?? sorts);
        Assert.Equal("nom", saved.QuerySelector("select[name=tri-ct] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", saved.QuerySelector("select[name=ordre-ct] option[selected]")?.GetAttribute("value"));
        Assert.Equal("defaut", saved.QuerySelector("select[name=tri-baies] option[selected]")?.GetAttribute("value"));
        Assert.Equal("pokedex", saved.QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("completion", saved.QuerySelector("select[name=tri-livingdex] option[selected]")?.GetAttribute("value"));
        Assert.Equal("completion", saved.QuerySelector("select[name=tri-completion] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", saved.QuerySelector("select[name=ordre-completion] option[selected]")?.GetAttribute("value"));
        Assert.Equal("completion", saved.QuerySelector("select[name=tri-completion-lieux] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", saved.QuerySelector("select[name=ordre-completion-lieux] option[selected]")?.GetAttribute("value"));
        Assert.Equal("completion", saved.QuerySelector("select[name=tri-rubans] option[selected]")?.GetAttribute("value"));
        var (_, reset) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "reset" });
        var original = Parser.ParseDocument(reset);
        Assert.Contains("Tris d'origine rétablis.", original.QuerySelector(".alert")?.TextContent ?? reset);
        Assert.Equal("arrivee", original.QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", original.QuerySelector("select[name=ordre-collection] option[selected]")?.GetAttribute("value")); // les plus récents d'abord
        Assert.Equal("defaut", original.QuerySelector("select[name=tri-completion-lieux] option[selected]")?.GetAttribute("value"));
        Assert.Equal("asc", original.QuerySelector("select[name=ordre-completion-lieux] option[selected]")?.GetAttribute("value"));

        // Préférences : disposition et mode agrandi des écrans d'un combat, dans leur propre formulaire (les tris n'y
        // touchent pas ; une disposition trafiquée donne celle d'origine, l'hybride ; case décochée : taille normale)
        Assert.Equal("hybride", original.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.False(original.QuerySelector("input[name=agrandi]")?.HasAttribute("checked") ?? true);
        var (_, battle) = await Submit(browser, "/Account/Manage/Preferences", "battle",
            new Dictionary<string, string> { ["combat"] = "cote", ["agrandi"] = "oui" });
        var sideBySide = Parser.ParseDocument(battle);
        Assert.Contains("Écrans de combat enregistrés.", sideBySide.QuerySelector(".alert")?.TextContent ?? battle);
        Assert.Equal("cote", sideBySide.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.True(sideBySide.QuerySelector("input[name=agrandi]")?.HasAttribute("checked"));
        var (_, sortsAgain) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "reset" });
        var kept = Parser.ParseDocument(sortsAgain);
        Assert.Equal("cote", kept.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.True(kept.QuerySelector("input[name=agrandi]")?.HasAttribute("checked"));
        var (_, stacked) = await Submit(browser, "/Account/Manage/Preferences", "battle", new Dictionary<string, string> { ["combat"] = "empile", ["agrandi"] = "" }); // case décochée
        var normal = Parser.ParseDocument(stacked);
        Assert.Equal("empile", normal.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.False(normal.QuerySelector("input[name=agrandi]")?.HasAttribute("checked") ?? true);
        var (_, tampered) = await Submit(browser, "/Account/Manage/Preferences", "battle", new Dictionary<string, string> { ["combat"] = "pirate" });
        Assert.Equal("hybride", Parser.ParseDocument(tampered).QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));

        // Préférences : étapes d'une complétion en liste ou en grille, leur propre formulaire (« Revenir aux tris d'origine »
        // n'y touche pas ; une valeur trafiquée donne la liste)
        Assert.Equal("liste", Parser.ParseDocument(tampered).QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        var (_, grid) = await Submit(browser, "/Account/Manage/Preferences", "completion-view", new Dictionary<string, string> { ["completionVue"] = "grille" });
        var gridPage = Parser.ParseDocument(grid);
        Assert.Contains("Affichage des étapes de complétion enregistré.", gridPage.QuerySelector(".alert")?.TextContent ?? grid);
        Assert.Equal("grille", gridPage.QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        var (_, gridKept) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "reset" });
        Assert.Equal("grille", Parser.ParseDocument(gridKept).QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        var (_, gridTampered) = await Submit(browser, "/Account/Manage/Preferences", "completion-view", new Dictionary<string, string> { ["completionVue"] = "pirate" });
        Assert.Equal("liste", Parser.ParseDocument(gridTampered).QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));

        // Préférences : « Désactiver les animations » des échecs, décochée par défaut (Pokémon animés au repos) ; leur
        // propre formulaire (case décochée : rien d'envoyé ; « Revenir aux tris d'origine » n'y touche pas)
        Assert.False(Parser.ParseDocument(gridTampered).QuerySelector("input[name=figes]")?.HasAttribute("checked") ?? true);
        Assert.Equal("Désactiver les animations", Parser.ParseDocument(gridTampered).QuerySelector("label[for=echecs-repos]")?.TextContent);
        // « Contraste élevé » dans le même formulaire, décochée par défaut
        Assert.False(Parser.ParseDocument(gridTampered).QuerySelector("input[name=contraste]")?.HasAttribute("checked") ?? true);
        Assert.Equal("Contraste élevé", Parser.ParseDocument(gridTampered).QuerySelector("label[for=echecs-contraste]")?.TextContent);
        var (_, still) = await Submit(browser, "/Account/Manage/Preferences", "chess", new Dictionary<string, string> { ["figes"] = "oui", ["contraste"] = "oui" });
        var stillPage = Parser.ParseDocument(still);
        Assert.Contains("Réglages des échecs enregistrés.", stillPage.QuerySelector(".alert")?.TextContent ?? still);
        Assert.True(stillPage.QuerySelector("input[name=figes]")?.HasAttribute("checked"));
        Assert.True(stillPage.QuerySelector("input[name=contraste]")?.HasAttribute("checked"));
        var (_, stillKept) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "reset" });
        Assert.True(Parser.ParseDocument(stillKept).QuerySelector("input[name=figes]")?.HasAttribute("checked"));
        Assert.True(Parser.ParseDocument(stillKept).QuerySelector("input[name=contraste]")?.HasAttribute("checked"));
        var (_, animated) = await Submit(browser, "/Account/Manage/Preferences", "chess", new Dictionary<string, string> { ["figes"] = "", ["contraste"] = "" }); // cases décochées
        Assert.Contains("Réglages des échecs enregistrés.", Parser.ParseDocument(animated).QuerySelector(".alert")?.TextContent ?? animated);
        Assert.False(Parser.ParseDocument(animated).QuerySelector("input[name=figes]")?.HasAttribute("checked") ?? true);
        Assert.False(Parser.ParseDocument(animated).QuerySelector("input[name=contraste]")?.HasAttribute("checked") ?? true);

        // Préférences : mode compact des living dex et des complétions, décochés par défaut ; leur propre formulaire (case
        // décochée : rien d'envoyé ; ni « Enregistrer » ni « Revenir aux tris d'origine » des tris n'y touchent)
        Assert.False(Parser.ParseDocument(animated).QuerySelector("input[name=compact-livingdex]")?.HasAttribute("checked") ?? true);
        Assert.False(Parser.ParseDocument(animated).QuerySelector("input[name=compact-completion]")?.HasAttribute("checked") ?? true);
        var (_, compact) = await Submit(browser, "/Account/Manage/Preferences", "compact",
            new Dictionary<string, string> { ["compact-livingdex"] = "oui", ["compact-completion"] = "oui" });
        var compactPage = Parser.ParseDocument(compact);
        Assert.Contains("Mode compact enregistré.", compactPage.QuerySelector(".alert")?.TextContent ?? compact);
        Assert.True(compactPage.QuerySelector("input[name=compact-livingdex]")?.HasAttribute("checked"));
        Assert.True(compactPage.QuerySelector("input[name=compact-completion]")?.HasAttribute("checked"));
        var (_, compactSorted) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "save", ["tri-collection"] = "nom" });
        Assert.True(Parser.ParseDocument(compactSorted).QuerySelector("input[name=compact-livingdex]")?.HasAttribute("checked"));
        Assert.Equal("nom", Parser.ParseDocument(compactSorted).QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        var (_, compactKept) = await Submit(browser, "/Account/Manage/Preferences", "sorts", new Dictionary<string, string> { ["Action"] = "reset" });
        Assert.True(Parser.ParseDocument(compactKept).QuerySelector("input[name=compact-completion]")?.HasAttribute("checked"));
        Assert.True(Parser.ParseDocument(compactKept).QuerySelector("input[name=figes]") is { } figes && !figes.HasAttribute("checked")); // échecs intacts
        var (_, onlyDex) = await Submit(browser, "/Account/Manage/Preferences", "compact", new Dictionary<string, string> { ["compact-livingdex"] = "oui", ["compact-completion"] = "" });
        Assert.True(Parser.ParseDocument(onlyDex).QuerySelector("input[name=compact-livingdex]")?.HasAttribute("checked"));
        Assert.False(Parser.ParseDocument(onlyDex).QuerySelector("input[name=compact-completion]")?.HasAttribute("checked") ?? true);

        // Adresse mail : mauvais mot de passe, puis la bonne
        var (_, wrongEmail) = await Submit(browser, "/Account/Manage/Email", "change-email", new Dictionary<string, string>
        {
            ["Input.NewEmail"] = "sacha2@exemple.fr",
            ["Input.Password"] = "Faux-mot-de-passe-1",
        });
        Assert.Contains("alert-danger", wrongEmail);
        var (_, email) = await Submit(browser, "/Account/Manage/Email", "change-email", new Dictionary<string, string>
        {
            ["Input.NewEmail"] = "sacha2@exemple.fr",
            ["Input.Password"] = SiteFactory.Password,
        });
        Assert.Contains("alert-success", email);

        // Mot de passe : l'ancien faux, puis changé (et remis)
        var (_, wrongPassword) = await Submit(browser, "/Account/Manage/ChangePassword", "change-password", new Dictionary<string, string>
        {
            ["Input.OldPassword"] = "Faux-mot-de-passe-1",
            ["Input.NewPassword"] = "Nouveau-mot-2",
            ["Input.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.Contains("alert-danger", wrongPassword);
        var (_, changed) = await Submit(browser, "/Account/Manage/ChangePassword", "change-password", new Dictionary<string, string>
        {
            ["Input.OldPassword"] = SiteFactory.Password,
            ["Input.NewPassword"] = "Nouveau-mot-2",
            ["Input.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.Contains("alert-success", changed);

        // Données personnelles, puis déconnexion et reconnexion
        var tokenPage = Parser.ParseDocument(await browser.GetStringAsync("/Account/Manage/PersonalData"));
        var download = await browser.PostAsync("/Account/Manage/DownloadPersonalData", new FormUrlEncodedContent(
            tokenPage.QuerySelectorAll("form").First(f => f.GetAttribute("action")?.Contains("DownloadPersonalData") == true)
                .QuerySelectorAll("input[name]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "")));
        Assert.Contains("sacha2@exemple.fr", await download.Content.ReadAsStringAsync());
        var home = Parser.ParseDocument(await browser.GetStringAsync("/"));
        var logoutForm = home.QuerySelectorAll("form").First(f => f.GetAttribute("action")?.Contains("Logout") == true);
        var fields = logoutForm.QuerySelectorAll("input[name]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "");
        fields["returnUrl"] = "";
        await browser.PostAsync("/Account/Logout", new FormUrlEncodedContent(fields));
        Assert.Contains("/Account/Login", (await browser.GetAsync("/collection")).RequestMessage!.RequestUri!.ToString());
        var (_, loggedIn) = await Login(browser, "sacha2@exemple.fr", "Nouveau-mot-2");
        Assert.DoesNotContain("alert-danger", loggedIn);

        // Suppression du compte : mauvais mot de passe, puis le bon, refusé tant que Sacha est le seul administrateur
        var (_, refused) = await Submit(browser, "/Account/Manage/DeletePersonalData", "delete-user",
            new Dictionary<string, string> { ["Input.Password"] = "Faux-mot-de-passe-1" });
        Assert.Contains("alert-danger", refused);
        var (_, lastAdmin) = await Submit(browser, "/Account/Manage/DeletePersonalData", "delete-user",
            new Dictionary<string, string> { ["Input.Password"] = "Nouveau-mot-2" });
        Assert.Contains("seul administrateur du site", WebUtility.HtmlDecode(lastAdmin));
        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var other = new ApplicationUser { UserName = "Relève", Email = "releve@exemple.fr" };
            Assert.True((await users.CreateAsync(other, SiteFactory.Password)).Succeeded);
            Assert.True((await users.AddToRoleAsync(other, SiteRoles.Admin)).Succeeded);
        }
        var (deleted, _) = await Submit(browser, "/Account/Manage/DeletePersonalData", "delete-user",
            new Dictionary<string, string> { ["Input.Password"] = "Nouveau-mot-2" });
        Assert.True(deleted.IsSuccessStatusCode);
        var (_, gone) = await Login(browser, "sacha2@exemple.fr", "Nouveau-mot-2");
        Assert.Contains("alert-danger", gone);
    }

    [Theory]
    [InlineData("//pirate.example/connexion")]
    [InlineData(@"/\pirate.example/connexion")]
    [InlineData("https://pirate.example/connexion")]
    public async Task Login_NeverRedirectsToAnotherSite(string returnUrl)
    {
        var email = $"redirige-{Guid.NewGuid():N}@exemple.fr";
        using (var scope = site.Services.CreateScope()) // sans le formulaire d'inscription : limité par adresse IP
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = email[..20], Email = email }, SiteFactory.Password)).Succeeded);
        }
        var browser = site.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var (response, _) = await Submit(browser, "/Account/Login?ReturnUrl=" + Uri.EscapeDataString(returnUrl), "login",
            new Dictionary<string, string> { ["Input.Email"] = email, ["Input.Password"] = SiteFactory.Password });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var target = new Uri(new Uri("http://localhost/"), response.Headers.Location!);
        Assert.Equal("localhost", target.Host); // connecté, et resté sur le site
    }

    [Fact]
    public async Task OpeningALiveGamePage_ByALink_DoesNotLeaveTheGame()
    {
        string me, other;
        var email = $"lien-{Guid.NewGuid():N}@exemple.fr";
        using (var scope = site.Services.CreateScope()) // sans le formulaire d'inscription : limité par adresse IP
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var player = new ApplicationUser { UserName = "Lien", Email = email };
            var opponent = new ApplicationUser { UserName = "Adversaire", Email = $"adversaire-{Guid.NewGuid():N}@exemple.fr" };
            Assert.True((await users.CreateAsync(player, SiteFactory.Password)).Succeeded);
            Assert.True((await users.CreateAsync(opponent, SiteFactory.Password)).Succeeded);
            (me, other) = (player.Id, opponent.Id);
        }
        // Une demande en cours dans chaque jeu en direct
        var battles = site.Services.GetRequiredService<BattleHub>();
        var chess = site.Services.GetRequiredService<ChessHub>();
        var hideSeek = site.Services.GetRequiredService<HideSeekHub>();
        var trades = site.Services.GetRequiredService<TradeHub>();
        Assert.NotNull(battles.Request(new BattleParty(me, "Lien", 1, "Noire"), new BattleParty(other, "Adversaire", 2, "Blanche"), "gen5ou").Session);
        Assert.NotNull(chess.Request(new ChessParty(me, "Lien"), new ChessParty(other, "Adversaire"), ChessTiming.MoveSeconds[0]).Session);
        Assert.NotNull(hideSeek.Create(new HideSeekParty(me, "Lien"), new HideSeekSettings()).Session);
        Assert.NotNull(trades.Request(new TradeParty(me, "Lien", 1, "Noire"), new TradeParty(other, "Adversaire", 2, "Blanche")).Session);

        // Un lien vers chaque page, ouvert dans un nouvel onglet (envoyé par l'adversaire) : la page est pré-rendue sur le
        // serveur, reprend la partie en cours, puis est jetée à la fin de la requête. Elle ne doit pas la quitter.
        var browser = site.Browser();
        await Login(browser, email);
        foreach (var url in new[] { "/combats", "/mini-jeux/echecs", "/mini-jeux/cache-cache", "/echanges" })
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(url)).StatusCode);

        Assert.NotNull(battles.Active(me));
        Assert.NotNull(chess.Active(me));
        Assert.NotNull(hideSeek.Active(me));
        Assert.NotNull(trades.Active(me));
    }

    [Fact]
    public async Task OldAccountWithoutPseudo_ChoosesOne()
    {
        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = "ancien@exemple.fr", Email = "ancien@exemple.fr" };
            Assert.True((await users.CreateAsync(user, SiteFactory.Password)).Succeeded);
        }
        var browser = site.Browser();
        await Login(browser, "ancien@exemple.fr");
        Assert.Contains("/Account/Pseudo", (await browser.GetAsync("/collection")).RequestMessage!.RequestUri!.ToString());
        var (_, invalid) = await Submit(browser, "/Account/Pseudo", "choose-pseudo", new Dictionary<string, string> { ["Input.Pseudo"] = "@" });
        Assert.Contains("danger", invalid);
        var (chosen, _) = await Submit(browser, "/Account/Pseudo", "choose-pseudo", new Dictionary<string, string> { ["Input.Pseudo"] = "Ancien" });
        Assert.True(chosen.IsSuccessStatusCode);
        Assert.True((await browser.GetAsync("/collection")).IsSuccessStatusCode);
    }

    [Fact]
    public async Task SyncApi_LinksAConsole_ThenSendsListsComparesAndDownloads()
    {
        var code = await PairingCodeAsync("Ondine", "ondine@exemple.fr");
        var console = site.CreateClient();

        // Liaison : un mauvais code, puis le bon
        Assert.Equal(HttpStatusCode.BadRequest, (await console.PostAsJsonAsync("/api/sync/liaison", new { code = "000000", nom = "3DS" })).StatusCode);
        var link = await console.PostAsJsonAsync("/api/sync/liaison", new { code, nom = "3DS du salon" });
        Assert.Equal(HttpStatusCode.OK, link.StatusCode);
        var token = (await link.Content.ReadFromJsonAsync<SyncEndpointsLink>())!.jeton;

        Assert.Equal(HttpStatusCode.Unauthorized, (await console.GetAsync("/api/sync/compte")).StatusCode);
        foreach (var (method, url) in new[] { (HttpMethod.Post, "/api/sync/sauvegardes"), (HttpMethod.Get, "/api/sync/sauvegardes"),
                     (HttpMethod.Post, "/api/sync/sauvegardes/1/comparer"), (HttpMethod.Get, "/api/sync/sauvegardes/1") })
            Assert.Equal(HttpStatusCode.Unauthorized, (await console.SendAsync(new HttpRequestMessage(method, url))).StatusCode);
        console.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        Assert.Contains("3DS du salon", await console.GetStringAsync("/api/sync/compte"));

        // Envoi : vide, trop gros, puis une vraie sauvegarde
        Assert.Equal(HttpStatusCode.BadRequest, (await console.PostAsync("/api/sync/sauvegardes?fichier=vide.sav", new ByteArrayContent([]))).StatusCode);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await console.PostAsync("/api/sync/sauvegardes?fichier=gros.sav", new ByteArrayContent(new byte[SyncEndpointsMax + 1]))).StatusCode);
        var save = SaveSessionTests.CreateBw2Save();
        var upload = await console.PostAsync("/api/sync/sauvegardes?fichier=noir2.sav&cle=sdmc:/noir2.sav", new ByteArrayContent(save));
        Assert.Contains("ajoutee", await upload.Content.ReadAsStringAsync());
        Assert.Contains("inchangee", await (await console.PostAsync("/api/sync/sauvegardes?fichier=noir2.sav", new ByteArrayContent(save))).Content.ReadAsStringAsync());

        // Liste, comparaison, récupération
        var list = await console.GetStringAsync("/api/sync/sauvegardes");
        var id = System.Text.Json.JsonDocument.Parse(list).RootElement.GetProperty("sauvegardes")[0].GetProperty("id").GetInt32();
        Assert.Contains("a-jour", await (await console.PostAsync($"/api/sync/sauvegardes/{id}/comparer", new ByteArrayContent(save))).Content.ReadAsStringAsync());
        Assert.Contains("refusee", await (await console.PostAsync("/api/sync/sauvegardes/9999/comparer", new ByteArrayContent(save))).Content.ReadAsStringAsync());
        Assert.Contains("refusee", await (await console.PostAsync($"/api/sync/sauvegardes/{id}/comparer", new ByteArrayContent([1, 2, 3]))).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await console.PostAsync($"/api/sync/sauvegardes/{id}/comparer", new ByteArrayContent(new byte[SyncEndpointsMax + 1]))).StatusCode);
        Assert.Equal(save.Length, (await console.GetByteArrayAsync($"/api/sync/sauvegardes/{id}?cle=sdmc:/noir2.sav")).Length);
        Assert.Equal(HttpStatusCode.NotFound, (await console.GetAsync("/api/sync/sauvegardes/9999")).StatusCode);
    }

    /// <summary>Inscrit un joueur et lui donne un code de liaison 3DS.</summary>
    private async Task<string> PairingCodeAsync(string pseudo, string email)
    {
        await Register(site.Browser(), pseudo, email);
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var user = db.Users.Single(u => u.UserName == pseudo).Id;
        return (await scope.ServiceProvider.GetRequiredService<SyncService>().CreatePairingCodeAsync(user)).Code;
    }

    [Fact]
    public async Task SyncApi_LimitsCallsPerConsole()
    {
        var console = site.CreateClient();
        var link = await console.PostAsJsonAsync("/api/sync/liaison", new { code = await PairingCodeAsync("Pierre", "pierre@exemple.fr"), nom = "3DS" });
        console.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await link.Content.ReadFromJsonAsync<SyncEndpointsLink>())!.jeton);

        for (int i = 0; i < MonsutaPotaru.Api.SyncEndpoints.ApiCallsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, (await console.GetAsync("/api/sync/compte")).StatusCode);
        var refused = await console.GetAsync("/api/sync/sauvegardes");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Trop de demandes de cette console", await refused.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ClosedMenus_CloseTheirPages_AndThe3dsApi()
    {
        var code = await PairingCodeAsync("Flora", "flora@exemple.fr");
        var console = site.CreateClient();
        var link = await console.PostAsJsonAsync("/api/sync/liaison", new { code, nom = "3DS" });
        console.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await link.Content.ReadFromJsonAsync<SyncEndpointsLink>())!.jeton);
        string flora;
        string admin;
        using (var scope = site.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var created = new ApplicationUser { UserName = "Droits", Email = "droits@exemple.fr" };
            Assert.True((await users.CreateAsync(created, SiteFactory.Password)).Succeeded);
            admin = created.Id;
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UserRoles.Add(new() { UserId = admin, RoleId = SiteRoles.AdminId });
            await db.SaveChangesAsync();
            flora = db.Users.Single(u => u.UserName == "Flora").Id;
        }
        var rights = site.Services.GetRequiredService<MenuRightsService>();
        try
        {
            Assert.True((await rights.SaveAsync(admin, new MenuRights(
                new HashSet<string> { SiteMenus.SyncKey, "parc" }, new HashSet<string> { "echecs" }))).Ok);

            // Console d'un joueur : refusée, avec un message que la console affiche
            var refused = await console.GetAsync("/api/sync/compte");
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal(MonsutaPotaru.Api.SyncEndpoints.ClosedMessage,
                System.Text.Json.JsonDocument.Parse(await refused.Content.ReadAsStringAsync()).RootElement.GetProperty("message").GetString());
            Assert.Equal(HttpStatusCode.Forbidden, (await console.GetAsync("/api/sync/sauvegardes")).StatusCode);

            // Pages : le parc fermé même par son adresse, la collection ouverte
            var browser = site.Browser();
            await Login(browser, "flora@exemple.fr");
            var park = WebUtility.HtmlDecode(await browser.GetStringAsync("/parc"));
            Assert.Contains(MonsutaPotaru.Components.Layout.MenuGate.ClosedMessage, park);
            Assert.DoesNotContain("href=\"parc\"", park); // ni dans le menu
            Assert.DoesNotContain(MonsutaPotaru.Components.Layout.MenuGate.ClosedMessage, WebUtility.HtmlDecode(await browser.GetStringAsync("/collection")));

            // Visiteur : les échecs cachés le renvoient à la connexion, qui ne propose plus de les rejoindre
            var visitor = site.Browser();
            Assert.Contains("/Account/Login", (await visitor.GetAsync("/mini-jeux/echecs")).RequestMessage!.RequestUri!.ToString());
            var login = await visitor.GetStringAsync("/Account/Login");
            Assert.DoesNotContain("href=\"mini-jeux/echecs\"", login);
            Assert.Contains("href=\"mini-jeux/cache-cache\"", login);

            // La console d'un administrateur passe
            using (var scope = site.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.UserRoles.Add(new() { UserId = flora, RoleId = SiteRoles.AdminId });
                await db.SaveChangesAsync();
            }
            Assert.Equal(HttpStatusCode.OK, (await console.GetAsync("/api/sync/compte")).StatusCode);
        }
        finally
        {
            // Les autres tests partagent le site : tout rouvert, plus d'administrateurs ajoutés (« seul administrateur »)
            Assert.True((await rights.SaveAsync(admin, MenuRights.AllOpen)).Ok);
            using var scope = site.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.UserRoles.RemoveRange(db.UserRoles.Where(r => r.RoleId == SiteRoles.AdminId && (r.UserId == admin || r.UserId == flora)));
            await db.SaveChangesAsync();
        }
    }

    private const int SyncEndpointsMax = MonsutaPotaru.Api.SyncEndpoints.MaxSaveBytes;

    private sealed record SyncEndpointsLink(string jeton, string compte, string message);
}

/// <summary>Le site en production : page d'erreur, HSTS, CSP sans les exceptions de développement.</summary>
public sealed class ProductionSiteTests : IDisposable
{
    private readonly SiteFactory _site = new() { EnvironmentName = "Production" };

    public void Dispose() => _site.Dispose();

    [Fact]
    public async Task Home_UsesTheStrictPolicy()
    {
        var home = await _site.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.DoesNotContain("localhost", string.Join(" ", home.Headers.GetValues("Content-Security-Policy")));
        Assert.Equal(HttpStatusCode.OK, (await _site.CreateClient().GetAsync("/Error")).StatusCode);
    }
}
