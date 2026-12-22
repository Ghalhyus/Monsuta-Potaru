using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using AngleSharp.Html.Parser;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MonsutaPotaru.Data;
using MonsutaPotaru.Services;
using MonsutaPotaru.Services.Mail;

namespace MonsutaPotaru.Tests;

/// <summary>Expéditeur du site de test : retient les mails (envoyés en tâche de fond par MailDispatcher).</summary>
public sealed class RecordingMailSender : IMailSender
{
    private readonly List<SiteMail> sent = [];

    public Task SendAsync(SiteMail mail, CancellationToken cancellationToken)
    {
        lock (sent)
            sent.Add(mail);
        return Task.CompletedTask;
    }

    /// <summary>Mails envoyés à cette adresse, au moins <paramref name="count"/> (attendus 5 secondes au plus).</summary>
    public async Task<List<SiteMail>> ToAsync(string to, int count = 1)
    {
        for (var waited = 0; ; waited += 20)
        {
            List<SiteMail> mails;
            lock (sent)
                mails = sent.Where(m => m.To == to).ToList();
            if (mails.Count >= count || waited >= 5000)
                return mails;
            await Task.Delay(20);
        }
    }

    /// <summary>Lien du dernier mail envoyé à cette adresse (le <paramref name="count"/>e attendu), relatif au site.</summary>
    public async Task<string> LinkToAsync(string to, int count = 1)
    {
        var mails = await ToAsync(to, count);
        Assert.Equal(count, mails.Count);
        var link = System.Text.RegularExpressions.Regex.Match(mails[^1].Text, @"https?://\S+").Value;
        return new Uri(link).PathAndQuery;
    }
}

/// <summary>
/// Le site entier, démarré comme en vrai (Program.cs) par WebApplicationFactory, avec sa propre base SQLite, ses copies et
/// ses clés dans un dossier temporaire : inscription, connexion, pages du compte (formulaires envoyés par le serveur), toutes
/// les pages rendues côté serveur, et l'API de la 3DS.
/// </summary>
public sealed class SiteFactory : WebApplicationFactory<Program>
{
    /// <summary>Premier code d'invitation du serveur neuf (INVITE_CODE du .env) : un seul usage, réservé au premier compte.</summary>
    public const string InviteCode = "code-des-tests";
    public const string Password = "Mot-de-passe-1";
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "monsuta-potaru-site", Guid.NewGuid().ToString("N"));

    /// <summary>Base du site de test (jamais Data/app.db, la base de l'appli lancée en développement).</summary>
    public string DatabasePath => Path.Combine(_folder, "site.db");

    /// <summary>Environnement du site : Development (par défaut) ou Production (page d'erreur, HSTS, CSP stricte).</summary>
    public string EnvironmentName { get; init; } = "Development";

    /// <summary>Contrôle des hackroms et des Pokémon modifiés (<see cref="SaveScreening"/>) : coupé par défaut, comme dans TestDatabase.</summary>
    public bool ScreenUploads { get; init; }

    /// <summary>Site en bêta (<see cref="SiteInfo.IsBeta"/>), ou ouvert à tous.</summary>
    public bool Beta { get; init; } = true;

    /// <summary>Adresse à qui écrire (<see cref="SiteInfo.Contact"/>) ; vide : « l'administrateur du site ».</summary>
    public string Contact { get; init; } = "";

    /// <summary>Mails envoyés par le site (au lieu de Gmail).</summary>
    public RecordingMailSender Mails { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_folder);
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"DataSource={DatabasePath};Pooling=False");
        builder.UseSetting("Bank:BackupPath", Path.Combine(_folder, "backups"));
        builder.UseSetting("Bank:KeysPath", Path.Combine(_folder, "keys"));
        builder.UseSetting("Bank:InviteCode", InviteCode);
        builder.UseSetting("Bank:AdminPseudo", "Sacha");
        builder.UseSetting("Bank:Domain", "localhost"); // adresse des liens des mails (LinkToAsync n'en garde que le chemin)
        builder.UseSetting("Bank:Beta", Beta ? "true" : "false");
        builder.UseSetting("Mail:Address", Contact);
        builder.UseSetting(StoredSaveService.ScreenUploadsSetting, ScreenUploads ? "true" : "false"); // voir TestDatabase.Config
        builder.ConfigureTestServices(services => services.AddSingleton<IMailSender>(Mails));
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
    internal static async Task<(HttpResponseMessage Response, string Html)> Submit(HttpClient browser, string url, string formName,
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

    [Fact]
    public void SaveSummaries_AreSharedByTheWholeSite()
    {
        using var page = site.Services.CreateScope();
        using var other = site.Services.CreateScope();

        // Un cache par page ne servirait à rien : chaque affichage relirait tous les fichiers du compte.
        Assert.Same(page.ServiceProvider.GetRequiredService<SaveSummaryCache>(), other.ServiceProvider.GetRequiredService<SaveSummaryCache>());
    }

    /// <summary>Nouveau code d'invitation libre (un par inscription : il ne sert qu'une fois), tel qu'un administrateur le crée.</summary>
    private async Task<string> NewInviteCodeAsync()
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var code = InviteService.NewCode();
        db.InviteCodes.Add(new InviteCode { Code = SyncService.NormalizeCode(code), CreatedAt = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) });
        await db.SaveChangesAsync();
        return code; // « ABCD-EFGH », comme l'administration l'affiche
    }

    /// <summary>Inscription par le formulaire, avec un nouveau code si <paramref name="invite"/> n'est pas donné.</summary>
    private async Task<(HttpResponseMessage Response, string Html)> Register(HttpClient browser, string pseudo, string email,
        string? invite = null) =>
        await Submit(browser, "/Account/Register", "register", new Dictionary<string, string>
        {
            ["Input.Pseudo"] = pseudo,
            ["Input.Email"] = email,
            ["Input.Password"] = SiteFactory.Password,
            ["Input.ConfirmPassword"] = SiteFactory.Password,
            ["Input.InviteCode"] = invite ?? await NewInviteCodeAsync(),
            ["Input.AcceptsRules"] = "True",
            ["Input.IsAdult"] = "True",
        });

    internal static Task<(HttpResponseMessage Response, string Html)> Login(HttpClient browser, string email, string password = SiteFactory.Password) =>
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
        Assert.Equal("noindex, nofollow", Assert.Single(home.Headers.GetValues("X-Robots-Tag"))); // en bêta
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
        // Crédits : ouverts sans compte, lien dans le menu (même sur les pages du compte, en rendu statique)
        var credits = await browser.GetAsync("/credits");
        Assert.Equal(HttpStatusCode.OK, credits.StatusCode);
        Assert.Equal("/credits", credits.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Cute Fantasy RPG", WebUtility.HtmlDecode(await credits.Content.ReadAsStringAsync()));
        Assert.Contains("href=\"credits\"", await browser.GetStringAsync("/"));
        // Règlement : de même
        var rules = await browser.GetAsync("/reglement");
        Assert.Equal("/reglement", rules.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains(SiteRules.VersionText, WebUtility.HtmlDecode(await rules.Content.ReadAsStringAsync()));
        Assert.Contains("href=\"reglement\"", await browser.GetStringAsync("/"));
        // Confidentialité : de même, et annoncée là où les données sont demandées
        Assert.Equal("/confidentialite", (await browser.GetAsync("/confidentialite")).RequestMessage!.RequestUri!.AbsolutePath);
        Assert.NotNull(Parser.ParseDocument(await browser.GetStringAsync("/Account/Register")).QuerySelector(".register-privacy a[href=confidentialite]"));
        // Mentions légales : de même
        Assert.Equal("/mentions-legales", (await browser.GetAsync("/mentions-legales")).RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("href=\"mentions-legales\"", await browser.GetStringAsync("/"));
        Assert.Contains("href=\"credits\"", await browser.GetStringAsync("/Account/Login"));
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
            await File.WriteAllBytesAsync(Path.Combine(folder, "25.ogg"), [0x4F, 0x67, 0x67, 0x53]);
            var browser = host.CreateClient();
            var xml = await browser.GetAsync($"/images/{Path.GetFileName(folder)}/AnimData.xml");
            Assert.Equal(HttpStatusCode.OK, xml.StatusCode);
            Assert.Equal("<AnimData/>", await xml.Content.ReadAsStringAsync());
            Assert.True(xml.Headers.CacheControl?.NoCache); // les descriptions : revérifiées à chaque fois
            var png = await browser.GetAsync($"/images/{Path.GetFileName(folder)}/Idle-Anim.png");
            Assert.Equal(HttpStatusCode.OK, png.StatusCode);
            Assert.NotEqual(true, png.Headers.CacheControl?.NoCache);
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync($"/images/{Path.GetFileName(folder)}/Walk-Anim.png")).StatusCode);
            var cry = await browser.GetAsync($"/images/{Path.GetFileName(folder)}/25.ogg"); // un cri : du son, pas une vidéo
            Assert.Equal("audio/ogg", cry.Content.Headers.ContentType?.MediaType);
            Assert.DoesNotContain(logs.Entries, e => e.Level >= LogLevel.Warning && e.Category.Contains("StaticAsset"));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>
    /// Planches du pack Cute Fantasy (images/parc/tuiles/) : sa licence interdit de les redistribuer, même modifiées. Elles
    /// ne sont servies qu'avec le jeton du jour (ou de la veille) que le serveur met dans la page d'un parc ; sans lui, ou
    /// avec un jeton trop vieux ou inventé : 404, comme un fichier absent.
    /// </summary>
    [Fact]
    public async Task ParkTiles_AreServedOnlyWithTheTokenOfTheDay()
    {
        var webRoot = site.Services.GetRequiredService<IWebHostEnvironment>().WebRootPath;
        var park = Path.Combine(webRoot, "images", "parc");
        var created = !Directory.Exists(park); // en CI, pas d'images : dossier créé pour le test, puis retiré
        var folder = Path.Combine(park, "tuiles");
        Directory.CreateDirectory(folder);
        var name = "essai-" + Guid.NewGuid().ToString("N") + ".png";
        await File.WriteAllBytesAsync(Path.Combine(folder, name), [0x89, 0x50, 0x4E, 0x47]);
        try
        {
            var browser = site.Browser();
            var url = "/images/parc/tuiles/" + name;
            var tokens = site.Services.GetRequiredService<ParkTileTokens>();
            var token = tokens.Current;
            Assert.Equal(token, tokens.Current); // le même toute la journée : le navigateur garde les planches en cache
            var served = await browser.GetAsync(url + "?jeton=" + Uri.EscapeDataString(token));
            Assert.Equal(HttpStatusCode.OK, served.StatusCode);
            Assert.Equal([0x89, 0x50, 0x4E, 0x47], await served.Content.ReadAsByteArrayAsync());
            // Sans jeton, même par un autre chemin vers le même fichier
            foreach (var other in new[] { url, url.ToUpperInvariant(), "/images//parc/tuiles/" + name, "/images/parc//tuiles/" + name,
                         "/images/parc/autre/../tuiles/" + name })
                Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(other)).StatusCode);
            // Jeton inventé, ou d'un autre usage de Data Protection
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(url + "?jeton=abc")).StatusCode);
            var protection = site.Services.GetRequiredService<IDataProtectionProvider>();
            var forged = protection.CreateProtector("autre").Protect(DateTime.UtcNow.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(url + "?jeton=" + Uri.EscapeDataString(forged))).StatusCode);
            // Jeton d'hier : encore bon (parc ouvert avant minuit) ; d'avant-hier : refusé
            var environment = site.Services.GetRequiredService<IWebHostEnvironment>();
            var now = DateTimeOffset.UtcNow;
            var yesterday = new ParkTileTokens(protection, new ManualTime(now.AddDays(-1)), environment).Current;
            Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync(url + "?jeton=" + Uri.EscapeDataString(yesterday))).StatusCode);
            var older = new ParkTileTokens(protection, new ManualTime(now.AddDays(-2)), environment).Current;
            Assert.Equal(HttpStatusCode.NotFound, (await browser.GetAsync(url + "?jeton=" + Uri.EscapeDataString(older))).StatusCode);
            // Les autres images n'en demandent pas
            Assert.False(tokens.IsTile("/images/parc/tuiles-autres/x.png"));
            Assert.False(tokens.IsTile("/images/pokemon/25.png"));
            Assert.False(tokens.IsTile("/parc/parc-1-1.json"));
        }
        finally
        {
            File.Delete(Path.Combine(folder, name));
            if (created)
                Directory.Delete(park, recursive: true);
        }
    }

    /// <summary>Horloge arrêtée à un instant donné (jeton d'un autre jour).</summary>
    private sealed class ManualTime(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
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
        Assert.Equal(AccountService.AsError(InviteService.InvalidCodeMessage), Parser.ParseDocument(wrongCode).QuerySelector(".alert-danger")?.TextContent.Trim());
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

    /// <summary>Case décochée ou formulaire trafiqué : le serveur refuse, aucun compte n'est créé et le code reste libre.</summary>
    [Theory]
    [InlineData("Input.IsAdult", "Accepte le règlement pour continuer.")]
    [InlineData("Input.AcceptsRules", "Le site est réservé aux adultes pour l'instant.")]
    public async Task Register_Refused_WithoutBothBoxes(string onlyBox, string expected)
    {
        var browser = site.Browser();
        var email = $"case-{Guid.NewGuid():N}@exemple.fr";
        var code = await NewInviteCodeAsync();
        var (_, html) = await Submit(browser, "/Account/Register", "register", new Dictionary<string, string>
        {
            ["Input.Pseudo"] = "Sans case",
            ["Input.Email"] = email,
            ["Input.Password"] = SiteFactory.Password,
            ["Input.ConfirmPassword"] = SiteFactory.Password,
            ["Input.InviteCode"] = code,
            [onlyBox] = "True",
        });
        var messages = Parser.ParseDocument(html).QuerySelectorAll(".validation-message").Select(m => m.TextContent.Trim()).Distinct();
        Assert.Equal([expected], messages);
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.Users.AnyAsync(u => u.Email == email));
        var normalized = SyncService.NormalizeCode(code);
        Assert.Null((await db.InviteCodes.SingleAsync(c => c.Code == normalized)).UsedById);
    }

    [Fact]
    public async Task Register_ThroughTheInviteLink_TheCodeServesOnce()
    {
        var code = await NewInviteCodeAsync();
        var page = Parser.ParseDocument(await site.Browser().GetStringAsync($"/Account/Register?code={code}"));
        Assert.Equal(code, page.QuerySelector("input[name='Input.InviteCode']")!.GetAttribute("value"));

        var (registered, _) = await Register(site.Browser(), "Léo", "leo@exemple.fr", code);
        Assert.Equal(HttpStatusCode.OK, registered.StatusCode);
        var (_, again) = await Register(site.Browser(), "Léa", "lea@exemple.fr", code);
        Assert.Equal(AccountService.AsError(InviteService.InvalidCodeMessage), Parser.ParseDocument(again).QuerySelector(".alert-danger")?.TextContent.Trim());

        // Serveur neuf : INVITE_CODE est devenu le premier code, pour le premier administrateur.
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Contains(db.InviteCodes, c => c.Code == "CODEDESTESTS" && c.ExpiresAt == null);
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
            "/statistiques", "/administration", "/Account/Manage",
            "/Account/Manage/Themes", "/Account/Manage/Preferences", "/Account/Manage/Visibility", "/Account/Manage/PersonalData",
            "/Account/Manage/DeletePersonalData", "/Account/Pseudo", "/Account/ForgotPassword", "/Account/ResetPassword",
            "/Account/ConfirmEmail",
        ];
        foreach (var url in pages)
            Assert.True((await browser.GetAsync(url)).IsSuccessStatusCode, url);

        // Thème Pokédex : le menu latéral classique sur chaque page ; puis retour à Ardoise (par défaut)
        var (themed, _) = await Submit(browser, "/Account/Manage/Themes", "theme", new Dictionary<string, string> { ["Key"] = SiteThemes.Pokedex });
        Assert.True(themed.IsSuccessStatusCode);
        foreach (var url in new[] { "/", "/inventaire", "/administration", "/amis", "/Account/Manage" })
            Assert.Contains("nav-scrollable", await browser.GetStringAsync(url));
        await Submit(browser, "/Account/Manage/Themes", "theme", new Dictionary<string, string> { ["Key"] = "inconnu" });

        // Thèmes réservés aux administrateurs : le rôle retiré, Ardoise revient aussitôt ; ni onglet, ni page (« Profil » à la place)
        using (var scope = site.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var sacha = db.Users.Single(u => u.UserName == "Sacha").Id;
            var role = db.UserRoles.Single(r => r.UserId == sacha && r.RoleId == SiteRoles.AdminId);
            db.UserRoles.Remove(role);
            await db.SaveChangesAsync();
            Assert.DoesNotContain("nav-scrollable", await browser.GetStringAsync("/"));
            var closed = await browser.GetAsync("/Account/Manage/Themes");
            Assert.EndsWith("/Account/Manage", closed.RequestMessage!.RequestUri!.AbsolutePath);
            Assert.DoesNotContain("Account/Manage/Themes", await closed.Content.ReadAsStringAsync());
            db.UserRoles.Add(new() { UserId = sacha, RoleId = SiteRoles.AdminId });
            await db.SaveChangesAsync();
            Assert.Contains("Account/Manage/Themes", await browser.GetStringAsync("/Account/Manage"));
        }

        // Visibilité
        var (_, visibility) = await Submit(browser, "/Account/Manage/Visibility", "visibility", new Dictionary<string, string>
        {
            ["Input.Audience"] = "Friends",
            ["Input.Collection"] = "true",
        });
        Assert.Contains("alert-success", visibility);

        // Préférences : un seul formulaire, regroupé par page du site. Réglages d'origine d'abord : collection par
        // arrivée décroissante, combat hybride en taille normale, étapes en liste, cases décochées
        var (_, before) = await Submit(browser, "/Account/Manage/Preferences", "preferences", new Dictionary<string, string> { ["Action"] = "reset" });
        var start = Parser.ParseDocument(before);
        Assert.Equal(["Préférences", "Ma collection", "Inventaire", "Living dex", "Rubans", "Complétion", "Échanges", "Combat", "Échecs", "Son"],
            start.QuerySelectorAll("h2.block-title").Select(h => h.TextContent.Trim()));
        Assert.Equal(["Tri par défaut", "Tri par défaut", "Tri par défaut", "Affichage", "Tri par défaut", "Tris par défaut", "Affichage", "Affichage", "Écrans", "Affichage", "Volume"],
            start.QuerySelectorAll("legend").Select(l => l.FirstChild!.TextContent.Trim())); // le titre, sans son « ? »
        // Chaque réglage a son aide dans un « ? » (plus de texte sous les champs) ; l'inventaire, sur sa partie
        Assert.Empty(start.QuerySelectorAll(".form-text"));
        Assert.Contains("Un tri pour chaque onglet.", start.QuerySelectorAll("legend")[1].QuerySelector(".help-tip-bubble")!.TextContent);
        Assert.Contains("Les œufs restent toujours à la fin.",
            start.QuerySelector("label[for=tri-collection]")!.ParentElement!.QuerySelector(".help-tip-bubble")!.TextContent);
        Assert.Equal(7, start.QuerySelectorAll(".form-check details.help-tip").Length); // les sept cases à cocher
        Assert.Single(start.QuerySelectorAll("form[method=post] button[value=save]"));
        Assert.Equal("arrivee", start.QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", start.QuerySelector("select[name=ordre-collection] option[selected]")?.GetAttribute("value")); // les plus récents d'abord
        Assert.Equal("hybride", start.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.Equal("liste", start.QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        Assert.Equal("Désactiver les animations", start.QuerySelector("label[for=echecs-repos]")?.TextContent);
        Assert.Equal("Contraste élevé", start.QuerySelector("label[for=echecs-contraste]")?.TextContent);
        Assert.Equal("Affichage condensé", start.QuerySelector("label[for=echanges-condenses]")?.TextContent);
        // Son : curseur à 50 % (le pourcentage à côté), son en marche
        Assert.Equal("50", start.QuerySelector("input[type=range][name=volume]")?.GetAttribute("value"));
        Assert.Equal("50 %", start.QuerySelector("output#son-volume-valeur")?.TextContent);
        Assert.Contains("bouton du son", start.QuerySelector("label[for=son-volume]")!.ParentElement!.QuerySelector(".help-tip-bubble")!.TextContent);
        foreach (var box in new[] { "agrandi", "compact-livingdex", "compact-completion", "echanges-condenses", "figes", "contraste", "son-coupe" })
            Assert.False(start.QuerySelector($"input[name={box}]")?.HasAttribute("checked") ?? true, box);

        // Tout enregistré d'un coup (une valeur trafiquée donne le réglage d'origine), puis affiché
        var (_, all) = await Submit(browser, "/Account/Manage/Preferences", "preferences", new Dictionary<string, string>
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
            ["combat"] = "cote",
            ["agrandi"] = "oui",
            ["completionVue"] = "grille",
            ["compact-livingdex"] = "oui",
            ["compact-completion"] = "oui",
            ["echanges-condenses"] = "oui",
            ["figes"] = "oui",
            ["contraste"] = "oui",
            ["volume"] = "35",
            ["son-coupe"] = "oui",
        });
        var saved = Parser.ParseDocument(all);
        // .alert-success : le rappel de l'adresse à confirmer (.email-reminder, une autre .alert) le précède
        Assert.Contains("Préférences enregistrées.", saved.QuerySelector(".alert-success")?.TextContent ?? all);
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
        Assert.Equal("cote", saved.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.Equal("grille", saved.QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        foreach (var box in new[] { "agrandi", "compact-livingdex", "compact-completion", "echanges-condenses", "figes", "contraste", "son-coupe" })
            Assert.True(saved.QuerySelector($"input[name={box}]")?.HasAttribute("checked"), box);
        Assert.Equal("35", saved.QuerySelector("input[name=volume]")?.GetAttribute("value"));
        Assert.Equal("35 %", saved.QuerySelector("output#son-volume-valeur")?.TextContent);

        // Cases décochées (valeur vide, comme rien d'envoyé) et listes trafiquées : réglages d'origine ; les autres gardent
        // leur valeur envoyée
        var (_, cleared) = await Submit(browser, "/Account/Manage/Preferences", "preferences", new Dictionary<string, string>
        {
            ["Action"] = "save",
            ["tri-collection"] = "nom",
            ["combat"] = "pirate",
            ["completionVue"] = "pirate",
            ["compact-livingdex"] = "oui",
            ["agrandi"] = "",
            ["compact-completion"] = "",
            ["echanges-condenses"] = "",
            ["figes"] = "",
            ["contraste"] = "",
            ["volume"] = "250",
            ["son-coupe"] = "",
        });
        var partly = Parser.ParseDocument(cleared);
        Assert.Equal("50", partly.QuerySelector("input[name=volume]")?.GetAttribute("value")); // volume trafiqué : celui d'origine
        Assert.Equal("nom", partly.QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("hybride", partly.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.Equal("liste", partly.QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        Assert.True(partly.QuerySelector("input[name=compact-livingdex]")?.HasAttribute("checked"));
        foreach (var box in new[] { "agrandi", "compact-completion", "echanges-condenses", "figes", "contraste", "son-coupe" })
            Assert.False(partly.QuerySelector($"input[name={box}]")?.HasAttribute("checked") ?? true, box);

        // « Revenir aux réglages d'origine » remet tout, cases comprises
        await Submit(browser, "/Account/Manage/Preferences", "preferences", new Dictionary<string, string>
        {
            ["Action"] = "save", ["combat"] = "empile", ["completionVue"] = "grille", ["echanges-condenses"] = "oui", ["figes"] = "oui", ["contraste"] = "oui",
            ["volume"] = "80", ["son-coupe"] = "oui",
        });
        var (_, reset) = await Submit(browser, "/Account/Manage/Preferences", "preferences", new Dictionary<string, string> { ["Action"] = "reset" });
        var original = Parser.ParseDocument(reset);
        Assert.Contains("Réglages d'origine rétablis.", original.QuerySelector(".alert-success")?.TextContent ?? reset);
        Assert.Equal("arrivee", original.QuerySelector("select[name=tri-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("desc", original.QuerySelector("select[name=ordre-collection] option[selected]")?.GetAttribute("value"));
        Assert.Equal("defaut", original.QuerySelector("select[name=tri-completion-lieux] option[selected]")?.GetAttribute("value"));
        Assert.Equal("asc", original.QuerySelector("select[name=ordre-completion-lieux] option[selected]")?.GetAttribute("value"));
        Assert.Equal("hybride", original.QuerySelector("select[name=combat] option[selected]")?.GetAttribute("value"));
        Assert.Equal("liste", original.QuerySelector("select[name=completionVue] option[selected]")?.GetAttribute("value"));
        foreach (var box in new[] { "agrandi", "compact-livingdex", "compact-completion", "echanges-condenses", "figes", "contraste", "son-coupe" })
            Assert.False(original.QuerySelector($"input[name={box}]")?.HasAttribute("checked") ?? true, box);
        Assert.Equal("50", original.QuerySelector("input[name=volume]")?.GetAttribute("value"));

        // Profil : pseudo, adresse mail et mot de passe sur une seule page (les anciennes pages n'existent plus)
        var profile = Parser.ParseDocument(await browser.GetStringAsync("/Account/Manage"));
        Assert.Equal(["Profil", "Adresse mail", "Mot de passe"], profile.QuerySelectorAll("h2.block-title").Select(h => h.TextContent.Trim()));
        Assert.Equal(["Profil", "Thèmes", "Préférences", "Visibilité", "Données personnelles"],
            profile.QuerySelectorAll(".manage-nav .nav-link").Select(a => a.TextContent.Trim()));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await browser.GetAsync("/Account/Manage/Email")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.NotFound, (await browser.GetAsync("/Account/Manage/ChangePassword")).StatusCode);
        // Noms des champs tels que la page les écrit (un navigateur n'envoie qu'eux) : ceux que lit le serveur
        Assert.Equal(["EmailInput.NewEmail", "EmailInput.Password", "PasswordInput.OldPassword", "PasswordInput.NewPassword", "PasswordInput.ConfirmPassword"],
            profile.QuerySelectorAll("form input[name*='Input.']").Select(i => i.GetAttribute("name")));

        // Adresse pas confirmée (lien envoyé à l'inscription) : rappel sur les pages, sauf « Profil » ; lien renvoyé
        // depuis « Profil », puis ouvert : plus de rappel.
        Assert.Single(await site.Mails.ToAsync("sacha@exemple.fr"));
        Assert.NotNull(Parser.ParseDocument(await browser.GetStringAsync("/collection")).QuerySelector(".email-reminder"));
        Assert.Null(profile.QuerySelector(".email-reminder"));
        var (_, resent) = await Submit(browser, "/Account/Manage", "send-confirmation", new Dictionary<string, string>());
        Assert.Contains("Un lien de confirmation vient de partir à sacha@exemple.fr", WebUtility.HtmlDecode(resent));
        var confirmed = await browser.GetStringAsync(await site.Mails.LinkToAsync("sacha@exemple.fr", 2));
        Assert.Contains("Ton adresse mail est confirmée", WebUtility.HtmlDecode(confirmed));
        Assert.Null(Parser.ParseDocument(await browser.GetStringAsync("/collection")).QuerySelector(".email-reminder"));
        Assert.Contains("Adresse confirmée.", await browser.GetStringAsync("/Account/Manage"));

        // Adresse mail : mauvais mot de passe (erreur en tête, l'adresse ne change pas), puis la bonne : le lien part à la
        // nouvelle adresse, qui remplace l'ancienne à son ouverture (la connexion de ce navigateur continue).
        var (_, wrongEmail) = await Submit(browser, "/Account/Manage", "change-email", new Dictionary<string, string>
        {
            ["EmailInput.NewEmail"] = "sacha2@exemple.fr",
            ["EmailInput.Password"] = "Faux-mot-de-passe-1",
        });
        Assert.Contains("alert-danger", wrongEmail);
        Assert.NotEqual("sacha2@exemple.fr", Parser.ParseDocument(wrongEmail).QuerySelector("#email")?.GetAttribute("value"));
        var (_, email) = await Submit(browser, "/Account/Manage", "change-email", new Dictionary<string, string>
        {
            ["EmailInput.NewEmail"] = "sacha2@exemple.fr",
            ["EmailInput.Password"] = SiteFactory.Password,
        });
        Assert.Contains("alert-success", email);
        Assert.Equal("sacha@exemple.fr", Parser.ParseDocument(email).QuerySelector("#email")?.GetAttribute("value"));
        var newAddress = await browser.GetStringAsync(await site.Mails.LinkToAsync("sacha2@exemple.fr"));
        Assert.Contains("Ton adresse mail a été changée", WebUtility.HtmlDecode(newAddress));
        Assert.Equal("sacha2@exemple.fr", Parser.ParseDocument(await browser.GetStringAsync("/Account/Manage")).QuerySelector("#email")?.GetAttribute("value"));

        // Mot de passe : l'ancien faux, puis changé (et remis)
        var (_, wrongPassword) = await Submit(browser, "/Account/Manage", "change-password", new Dictionary<string, string>
        {
            ["PasswordInput.OldPassword"] = "Faux-mot-de-passe-1",
            ["PasswordInput.NewPassword"] = "Nouveau-mot-2",
            ["PasswordInput.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.Contains("alert-danger", wrongPassword);
        var (_, changed) = await Submit(browser, "/Account/Manage", "change-password", new Dictionary<string, string>
        {
            ["PasswordInput.OldPassword"] = SiteFactory.Password,
            ["PasswordInput.NewPassword"] = "Nouveau-mot-2",
            ["PasswordInput.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.Contains("alert-success", changed);

        // Données personnelles, puis déconnexion et reconnexion
        var tokenPage = Parser.ParseDocument(await browser.GetStringAsync("/Account/Manage/PersonalData"));
        var download = await browser.PostAsync("/Account/Manage/DownloadPersonalData", new FormUrlEncodedContent(
            tokenPage.QuerySelectorAll("form").First(f => f.GetAttribute("action")?.Contains("DownloadPersonalData") == true)
                .QuerySelectorAll("input[name]").ToDictionary(i => i.GetAttribute("name")!, i => i.GetAttribute("value") ?? "")));
        Assert.Equal("application/zip", download.Content.Headers.ContentType?.MediaType);
        Assert.StartsWith("donnees-sacha-", download.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        using (var zip = new System.IO.Compression.ZipArchive(await download.Content.ReadAsStreamAsync()))
        using (var reader = new StreamReader(zip.GetEntry(PersonalDataService.AccountFile)!.Open()))
            Assert.Contains("sacha2@exemple.fr", await reader.ReadToEndAsync());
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

    [Fact]
    public async Task ForgotPassword_ThroughTheForms_TheLinkSetsANewPassword_Once()
    {
        var email = $"oubli-{Guid.NewGuid():N}@exemple.fr";
        using (var scope = site.Services.CreateScope()) // sans le formulaire d'inscription : limité par adresse IP
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = $"Oubli{Random.Shared.Next(100000)}", Email = email, EmailConfirmed = true };
            Assert.True((await users.CreateAsync(user, SiteFactory.Password)).Succeeded);
        }
        var browser = site.Browser();
        var login = Parser.ParseDocument(await browser.GetStringAsync("/Account/Login"));
        Assert.Equal("Account/ForgotPassword", login.QuerySelector("a.login-forgot-password")?.GetAttribute("href"));

        var (_, asked) = await Submit(browser, "/Account/ForgotPassword", "forgot-password", new Dictionary<string, string> { ["Input.Email"] = email });
        Assert.Contains(AccountMailService.ForgotPasswordMessage, WebUtility.HtmlDecode(asked));
        var link = await site.Mails.LinkToAsync(email);
        Assert.StartsWith("/Account/ResetPassword?userId=", link);

        // Mots de passe différents : refusé par le formulaire ; puis le nouveau, et la page de connexion le dit.
        var (_, mismatch) = await Submit(browser, link, "reset-password", new Dictionary<string, string>
        {
            ["Input.Password"] = "Nouveau-mot-2",
            ["Input.ConfirmPassword"] = "Autre-mot-3",
        });
        Assert.Contains("Les deux mots de passe ne correspondent pas.", WebUtility.HtmlDecode(mismatch));
        var (reset, done) = await Submit(browser, link, "reset-password", new Dictionary<string, string>
        {
            ["Input.Password"] = "Nouveau-mot-2",
            ["Input.ConfirmPassword"] = "Nouveau-mot-2",
        });
        Assert.EndsWith("/Account/Login", reset.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Ton mot de passe a été changé : connecte-toi avec lui.", WebUtility.HtmlDecode(done));
        var (_, loggedIn) = await Login(browser, email, "Nouveau-mot-2");
        Assert.DoesNotContain("alert-danger", loggedIn);

        // Le lien a servi.
        var (_, again) = await Submit(browser, link, "reset-password", new Dictionary<string, string>
        {
            ["Input.Password"] = "Encore-autre-3",
            ["Input.ConfirmPassword"] = "Encore-autre-3",
        });
        Assert.Contains(AccountService.AsError(AccountMailService.InvalidResetLinkMessage), WebUtility.HtmlDecode(again));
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

    /// <summary>Identifiant d'un compte inscrit sous ce pseudo.</summary>
    private string UserId(string pseudo)
    {
        using var scope = site.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.Single(u => u.UserName == pseudo).Id;
    }

    /// <summary>
    /// Administrateur créé dans la base, sans inscription (10 par heure et par adresse : la classe en fait déjà
    /// beaucoup) ; à retirer en fin de test (<see cref="RemoveAdminAsync"/>) pour que « Sacha » reste le premier.
    /// </summary>
    private async Task<string> AdminAsync(string pseudo)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = Guid.NewGuid().ToString();
        db.Users.Add(new ApplicationUser { Id = id, UserName = pseudo, NormalizedUserName = pseudo.ToUpperInvariant(), SecurityStamp = "TAMPON" });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = SiteRoles.AdminId });
        await db.SaveChangesAsync();
        return id;
    }

    private async Task RemoveAdminAsync(string id)
    {
        using var scope = site.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        db.Users.Remove(await db.Users.SingleAsync(u => u.Id == id));
        await db.SaveChangesAsync();
    }

    private async Task<AdminResult> ModerateAsync(Func<ModerationService, Task<AdminResult>> action)
    {
        using var scope = site.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<ModerationService>());
    }

    [Fact]
    public async Task Moderation_SuspendsThePlayerAndItsConsole_ThenLiftsAndDeletes()
    {
        var admin = await AdminAsync("Arbitre");
        try
        {
            var browser = site.Browser();
            await Register(browser, "Tricheur", "tricheur@exemple.fr");
            var console = site.CreateClient();
            string code;
            using (var scope = site.Services.CreateScope())
                code = (await scope.ServiceProvider.GetRequiredService<SyncService>().CreatePairingCodeAsync(UserId("Tricheur"))).Code;
            var link = await console.PostAsJsonAsync("/api/sync/liaison", new { code, nom = "3DS" });
            console.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await link.Content.ReadFromJsonAsync<SyncEndpointsLink>())!.jeton);
            Assert.Equal(HttpStatusCode.OK, (await console.GetAsync("/api/sync/compte")).StatusCode);

            Assert.True((await ModerateAsync(m => m.SuspendAsync(admin, UserId("Tricheur"), null, "Triche à la GTS."))).Ok);

            var refused = await console.GetAsync("/api/sync/sauvegardes");
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Contains("Ton compte est suspendu", await refused.Content.ReadAsStringAsync());
            // Toute page mène à la suspension (son motif affiché) ; ses données restent téléchargeables.
            var page = await browser.GetAsync("/collection");
            Assert.EndsWith("/Account/Suspendu", page.RequestMessage!.RequestUri!.AbsolutePath);
            var html = WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
            Assert.Contains("Ton compte est suspendu définitivement.", html);
            Assert.Contains("Triche à la GTS.", html);
            Assert.EndsWith("/Account/Manage/PersonalData", (await browser.GetAsync("/Account/Manage/PersonalData")).RequestMessage!.RequestUri!.AbsolutePath);

            // Levée : le site revient.
            Assert.True((await ModerateAsync(m => m.LiftAsync(admin, UserId("Tricheur")))).Ok);
            Assert.EndsWith("/collection", (await browser.GetAsync("/collection")).RequestMessage!.RequestUri!.AbsolutePath);
            Assert.Equal(HttpStatusCode.OK, (await console.GetAsync("/api/sync/compte")).StatusCode);

            // Suppression : déconnecté à la requête suivante.
            Assert.True((await ModerateAsync(m => m.DeleteAsync(admin, UserId("Tricheur"), "tricheur", "Triche."))).Ok);
            Assert.StartsWith("/Account/Login", (await browser.GetAsync("/collection")).RequestMessage!.RequestUri!.AbsolutePath);
        }
        finally
        {
            await RemoveAdminAsync(admin);
        }
    }

    [Fact]
    public async Task SyncApi_LimitsCallsPerAccount_WhateverTheTokenLooksLike()
    {
        var console = site.CreateClient();
        var link = await console.PostAsJsonAsync("/api/sync/liaison", new { code = await PairingCodeAsync("Pierre", "pierre@exemple.fr"), nom = "3DS" });
        console.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", (await link.Content.ReadFromJsonAsync<SyncEndpointsLink>())!.jeton);

        for (int i = 0; i < AccountLimiter.ConsoleCallsPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, (await console.GetAsync("/api/sync/compte")).StatusCode);
        var refused = await console.GetAsync("/api/sync/sauvegardes");
        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.Contains("Trop de demandes de tes consoles", await refused.Content.ReadAsStringAsync());

        // Le même jeton écrit autrement, ou une autre console du compte : le même budget.
        var token = console.DefaultRequestHeaders.Authorization!.Parameter;
        string second;
        using (var scope = site.Services.CreateScope())
        {
            var sync = scope.ServiceProvider.GetRequiredService<SyncService>();
            second = (await sync.LinkAsync((await sync.CreatePairingCodeAsync(UserId("Pierre"))).Code, "2DS")).Token!;
        }
        foreach (var header in new[] { $"Bearer  {token}", $"Bearer \t{token}", $"bearer {token}", $"Bearer {second}" })
        {
            var client = site.CreateClient();
            Assert.True(client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", header));
            Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/api/sync/compte")).StatusCode);
        }
    }

    [Fact]
    public async Task SyncApi_LimitsUnknownTokens_PerAddress()
    {
        await using var own = new SiteFactory(); // un site à part : les autres tests partagent la même adresse
        var statuses = new List<HttpStatusCode>();
        for (int i = 0; i < 21; i++)
        {
            var client = own.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", $"au-hasard-{i}"); // un jeton différent à chaque fois
            statuses.Add((await client.GetAsync("/api/sync/compte")).StatusCode);
        }

        Assert.All(statuses.Take(20), s => Assert.Equal(HttpStatusCode.Unauthorized, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[20]);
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
            Assert.Equal("/credits", (await visitor.GetAsync("/credits")).RequestMessage!.RequestUri!.AbsolutePath); // jamais fermés
            Assert.Equal("/reglement", (await visitor.GetAsync("/reglement")).RequestMessage!.RequestUri!.AbsolutePath);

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

/// <summary>Accord demandé aux comptes qui n'ont pas accepté le règlement en vigueur (son propre site : les connexions de SiteTests sont limitées par adresse IP).</summary>
public sealed class RulesSiteTests(SiteFactory site) : IClassFixture<SiteFactory>
{
    /// <summary>Compte d'avant le règlement : rien d'autre avant l'accord, donné par les deux cases ; ses données restent accessibles.</summary>
    [Fact]
    public async Task OldAccount_MustAcceptTheRules_BeforeGoingOn()
    {
        var email = $"regle-{Guid.NewGuid():N}@exemple.fr";
        using (var scope = site.Services.CreateScope()) // sans le formulaire d'inscription : limité par adresse IP
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            Assert.True((await users.CreateAsync(new ApplicationUser { UserName = "Régulier", Email = email }, SiteFactory.Password)).Succeeded);
            await site.Services.GetRequiredService<AccountRestrictions>().LoadAsync(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); // comme au démarrage
        }
        var browser = site.Browser();
        await SiteTests.Login(browser, email);
        async Task<string> PathOf(string url) => (await browser.GetAsync(url)).RequestMessage!.RequestUri!.AbsolutePath;
        Assert.Equal("/Account/Reglement", await PathOf("/collection"));
        Assert.Equal("/reglement", await PathOf("/reglement"));
        Assert.Equal("/Account/Manage/PersonalData", await PathOf("/Account/Manage/PersonalData"));
        Assert.Contains("Le site a maintenant un règlement.", WebUtility.HtmlDecode(await browser.GetStringAsync("/Account/Reglement")));

        var (_, refused) = await SiteTests.Submit(browser, "/Account/Reglement", "accept-rules", new Dictionary<string, string> { ["Input.AcceptsRules"] = "True" });
        Assert.Contains("Le site est réservé aux adultes pour l'instant.", WebUtility.HtmlDecode(refused));
        Assert.Equal("/Account/Reglement", await PathOf("/collection"));

        var (accepted, _) = await SiteTests.Submit(browser, "/Account/Reglement", "accept-rules",
            new Dictionary<string, string> { ["Input.AcceptsRules"] = "True", ["Input.IsAdult"] = "True" });
        Assert.Equal("/", accepted.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Equal("/collection", await PathOf("/collection"));
        Assert.Equal("/", await PathOf("/Account/Reglement")); // plus rien à accepter
    }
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

    /// <summary>Site ouvert à tous (BETA=false) : les moteurs de recherche peuvent le référencer, l'accueil ne parle plus de bêta.</summary>
    [Fact]
    public async Task OpenedSite_CanBeIndexed()
    {
        using var opened = new SiteFactory { EnvironmentName = "Production", Beta = false };
        var home = await opened.CreateClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
        Assert.False(home.Headers.Contains("X-Robots-Tag"));
        Assert.DoesNotContain("home-beta", await home.Content.ReadAsStringAsync());
    }
}
