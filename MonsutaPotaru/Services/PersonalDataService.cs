using System.Globalization;
using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Export des données personnelles (« Mon compte » → « Données personnelles », droit d'accès et de portabilité du RGPD) :
/// un zip avec <see cref="AccountFile"/> (tout ce que le compte garde, lisible, clés en français), les Pokémon du stockage
/// interne, de la GTS et des rubans suivis en fichiers PKHeX, et les sauvegardes stockées telles que « Télécharger » les
/// donne. Jamais de secret : mot de passe, tampon de sécurité, jeton de console, code de liaison. Les copies de sécurité
/// sont signalées (nombre), pas jointes. L'auteur d'une action d'administration n'y figure pas (donnée d'un autre).
/// Un export ne compte pas comme un téléchargement pour la règle anti-copie (« Mes sauvegardes » seul la lève).
/// </summary>
public sealed class PersonalDataService(IDbContextFactory<ApplicationDbContext> dbFactory, IConfiguration config,
    IWebHostEnvironment env, TimeProvider time, ILogger<PersonalDataService> logger)
{
    /// <summary>Fichier du zip qui décrit tout le compte.</summary>
    public const string AccountFile = "compte.json";

    /// <summary>Dossiers du zip.</summary>
    public const string PokemonFolder = "pokemon";
    public const string SavesFolder = "sauvegardes";
    public const string RibbonsFolder = "rubans-suivis";
    public const string GtsFolder = "GTS";
    public const string MemoriesFolder = "souvenirs";
    public const string InternalStorage = "Stockage interne";

    private const string DateFormat = "dd/MM/yyyy HH:mm";
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly string[] SpeciesNames = GameInfo.GetStrings("fr").specieslist;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Nom du fichier téléchargé : « donnees-sacha-2026-12-15.zip ».</summary>
    public string FileName(string? pseudo) =>
        $"donnees-{SafeName(pseudo ?? "compte").ToLowerInvariant()}-{ModerationService.ParisTime(time.GetUtcNow().UtcDateTime):yyyy-MM-dd}.zip";

    /// <summary>
    /// Écrit le zip de ce compte dans <paramref name="output"/> (laissé ouvert). Faux si le compte n'existe plus. Les
    /// sauvegardes sont lues une à une (un monde Minecraft peut peser plusieurs Mo).
    /// </summary>
    public async Task<bool> WriteAsync(string userId, Stream output, CancellationToken cancel = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancel);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, cancel);
        if (user is null)
            return false;

        // Les mondes Minecraft ne sont cités que dans l'export d'un compte qui en a (All the Mons caché aux autres).
        var hasWorld = await db.StoredSaves.AnyAsync(s => s.OwnerId == userId && s.IdentityKey.StartsWith(CobblemonSave.IdentityPrefix), cancel);
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var account = new JsonObject
            {
                ["Export"] = About(hasWorld),
                ["Compte"] = Node(await AccountAsync(db, user, cancel)),
                ["Actions des administrateurs sur ce compte"] = Node(await ModerationAsync(db, userId, cancel)),
                ["Stockage interne"] = await StorageAsync(db, zip, userId, cancel),
                ["Sauvegardes stockées"] = Node(await SavesAsync(db, zip, userId, cancel)),
                ["Envois refusés"] = Node(await RefusedUploadsAsync(db, userId, cancel)),
                ["Parties refusées, déjà stockées par un autre compte"] = Node(await ConflictsAsync(db, userId, cancel)),
                ["Souvenirs des transferts"] = Node(await MemoriesAsync(db, zip, userId, cancel)),
                ["Pokémon donnés"] = Node(await GivenAsync(db, userId, cancel)),
                ["Porte-monnaie"] = Node(await WalletAsync(db, userId, cancel)),
                ["Parcs"] = Node(await ParksAsync(db, userId, cancel)),
                ["Living dex"] = Node(await LivingDexesAsync(db, userId, cancel)),
                ["Complétions"] = Node(await CompletionsAsync(db, userId, cancel)),
                ["Rubans suivis"] = Node(await RibbonsAsync(db, zip, userId, cancel)),
                ["GTS"] = Node(await GtsAsync(db, zip, userId, cancel)),
                ["Amis"] = await FriendsAsync(db, userId, cancel),
                ["Échanges"] = Node(await TradesAsync(db, userId, cancel)),
                ["Combats"] = Node(await BattlesAsync(db, userId, cancel)),
                ["Échecs"] = Node(await ChessAsync(db, userId, cancel)),
                ["Cache-cache"] = Node(await HideSeekAsync(db, userId, cancel)),
                ["Consoles 3DS"] = Node(await ConsolesAsync(db, userId, cancel)),
            };
            await AddAsync(zip, AccountFile, JsonSerializer.SerializeToUtf8Bytes(account, Json), cancel);
        }
        if (logger.IsEnabled(LogLevel.Information))
            logger.LogInformation("Compte {User} : données personnelles exportées.", userId);
        return true;
    }

    // ---------- Compte ----------

    private JsonObject About(bool hasWorld) => new()
    {
        ["Site"] = "Monsuta Potaru",
        ["Date"] = Date(time.GetUtcNow().UtcDateTime),
        ["Contenu"] = "Tout ce que ton compte garde. Les Pokémon du stockage interne, de la GTS et des rubans suivis sont dans « "
                      + PokemonFolder + " » et « " + RibbonsFolder + " », ce que tes Pokémon étaient avant un transfert dans « " + MemoriesFolder + " » (fichiers à ouvrir avec PKHeX) ; tes sauvegardes stockées sont dans « "
                      + SavesFolder + " », telles que « Télécharger » les donne"
                      + (hasWorld ? " (pour un monde Minecraft : le dossier pokemon)" : "") + ". "
                      + "Les dates sont à l'heure de Paris.",
        ["Copies de sécurité"] = "Le serveur garde aussi jusqu'à " + BankService.KeptBackups + " anciennes versions de chaque sauvegarde "
                                 + "(avant et après chaque changement fait par le site). Elles ne sont pas dans cet export ; leur nombre est indiqué "
                                 + "pour chaque sauvegarde. Celles d'une sauvegarde supprimée sont effacées au bout de "
                                 + StoredSaveService.DeletedBackupsKeptDays + " jours, et toutes avec ton compte.",
    };

    private sealed record AccountData(
        [property: JsonPropertyName("Identifiant")] string Id,
        [property: JsonPropertyName("Pseudo")] string? Pseudo,
        [property: JsonPropertyName("Adresse mail")] string? Email,
        [property: JsonPropertyName("Dernière visite")] string? LastSeen,
        [property: JsonPropertyName("Thème")] string Theme,
        [property: JsonPropertyName("Profil visible de")] string Audience,
        [property: JsonPropertyName("Pages publiques")] string[] PublicPages,
        [property: JsonPropertyName("Code ami")] string? FriendCode,
        [property: JsonPropertyName("Places dans la collection")] int CollectionLimit,
        [property: JsonPropertyName("Préférences")] JsonNode? Preferences,
        [property: JsonPropertyName("Rôles")] string[] Roles,
        [property: JsonPropertyName("Règlement accepté")] RulesData? Rules,
        [property: JsonPropertyName("Suspension en cours")] SuspensionData? Suspension);

    private sealed record RulesData(
        [property: JsonPropertyName("Version")] int Version,
        [property: JsonPropertyName("Date")] string? At);

    private sealed record SuspensionData(
        [property: JsonPropertyName("Durée")] string Until,
        [property: JsonPropertyName("Motif")] string? Reason);

    private async Task<AccountData> AccountAsync(ApplicationDbContext db, ApplicationUser user, CancellationToken cancel)
    {
        var roles = await db.UserRoles.Where(r => r.UserId == user.Id)
            .Join(db.Roles, r => r.RoleId, role => role.Id, (_, role) => role.Name!).ToArrayAsync(cancel);
        return new(user.Id, AccountService.HasPseudo(user.UserName) ? user.UserName : null, user.Email, Date(user.LastSeenAt),
            ThemeName(user.Theme), AudienceText(user.Audience), PagesText(user.PublicPages), user.FriendCode,
            user.CollectionLimit, ParseJson(user.SortPreferences), roles,
            user.RulesVersion is { } rules ? new(rules, Date(user.RulesAcceptedAt)) : null, SuspensionOf(user));
    }

    private SuspensionData? SuspensionOf(ApplicationUser user)
    {
        if (user.SuspendedUntil is not { } until || until <= time.GetUtcNow().UtcDateTime)
            return null;
        var text = ModerationService.Describe(new Suspension(until, user.SuspensionReason ?? ""));
        return new(text, user.SuspensionReason);
    }

    private static string ThemeName(string? key)
    {
        var normalized = SiteThemes.Normalize(key);
        return SiteThemes.All.First(t => t.Key == normalized).Name;
    }

    private static string AudienceText(ProfileAudience audience) => audience switch
    {
        ProfileAudience.Friends => "Amis seulement",
        ProfileAudience.Nobody => "Personne",
        _ => "Tout le monde",
    };

    private static readonly (PublicPages Page, string Name)[] PageNames =
    [
        (Data.PublicPages.Collection, "Collection"), (Data.PublicPages.Park, "Parc"), (Data.PublicPages.Inventory, "Inventaire"),
        (Data.PublicPages.LivingDex, "Living dex"), (Data.PublicPages.Statistics, "Statistiques"), (Data.PublicPages.Completion, "Complétion"),
    ];

    private static string[] PagesText(PublicPages pages) => [.. PageNames.Where(p => pages.HasFlag(p.Page)).Select(p => p.Name)];

    /// <summary>Préférences enregistrées en JSON, recopiées telles quelles (texte brut si elles ne se lisent pas).</summary>
    private static JsonNode? ParseJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return JsonValue.Create(json);
        }
    }

    private sealed record ModerationData(
        [property: JsonPropertyName("Date")] string? At,
        [property: JsonPropertyName("Action")] string Action,
        [property: JsonPropertyName("Motif")] string? Reason);

    private static async Task<List<ModerationData>> ModerationAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.AdminActions.AsNoTracking().Where(a => a.TargetId == userId).OrderBy(a => a.At).ToListAsync(cancel);
        return [.. rows.Select(a => new ModerationData(Date(a.At), ModerationService.ActionText(a.Kind, a.Detail), a.Reason))];
    }

    // ---------- Pokémon ----------

    private sealed record PokemonData(
        [property: JsonPropertyName("Fichier")] string File,
        [property: JsonPropertyName("Espèce")] string Species,
        [property: JsonPropertyName("Surnom")] string? Nickname,
        [property: JsonPropertyName("Niveau")] int Level,
        [property: JsonPropertyName("Chromatique")] bool Shiny,
        [property: JsonPropertyName("Œuf")] bool Egg,
        [property: JsonPropertyName("Dresseur d'origine")] string? Trainer,
        [property: JsonPropertyName("Jeu d'origine")] string? Game,
        [property: JsonPropertyName("Déposé le")] string? At);

    private static async Task<JsonObject> StorageAsync(ApplicationDbContext db, ZipArchive zip, string userId, CancellationToken cancel)
    {
        var groups = await db.StorageGroups.AsNoTracking().Where(g => g.OwnerId == userId).OrderBy(g => g.Name).ToListAsync(cancel);
        var pokemon = await db.BankPokemon.AsNoTracking().Where(p => p.OwnerId == userId && p.StoredSaveId == null)
            .OrderBy(p => p.StorageGroupId).ThenBy(p => p.Id).ToListAsync(cancel);
        var folders = groups.ToDictionary(g => g.Id, g => SafeName(g.Name));
        var names = new FileNames();
        var listed = new JsonObject();
        foreach (var group in pokemon.GroupBy(p => p.StorageGroupId))
        {
            var folder = $"{PokemonFolder}/{(group.Key is { } id ? folders.GetValueOrDefault(id, InternalStorage) : InternalStorage)}";
            var list = new List<PokemonData>();
            foreach (var p in group)
            {
                var file = names.Next(folder, p.Species, p.SpeciesName, p.Nickname, p.Extension);
                await AddAsync(zip, file, p.Data, cancel);
                list.Add(new(file, p.SpeciesName, NicknameOf(p.Nickname, p.SpeciesName), p.Level, p.IsShiny, p.IsEgg,
                    Blank(p.OriginalTrainer), Blank(p.OriginGame), Date(p.DepositedAt)));
            }
            listed[GroupName(group.Key, groups)] = Node(list);
        }
        return new JsonObject
        {
            ["Groupes"] = Node(groups.Select(g => new NamedDate(g.Name, Date(g.CreatedAt))).ToList()),
            ["Pokémon"] = listed,
        };
    }

    private sealed record NamedDate(
        [property: JsonPropertyName("Nom")] string Name,
        [property: JsonPropertyName("Créé le")] string? At);

    private static string GroupName(int? groupId, List<StorageGroup> groups) =>
        groups.FirstOrDefault(g => g.Id == groupId)?.Name ?? InternalStorage;

    private static string? NicknameOf(string nickname, string speciesName) =>
        string.IsNullOrWhiteSpace(nickname) || nickname == speciesName ? null : nickname;

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text;

    // ---------- Sauvegardes ----------

    private sealed record SaveData(
        [property: JsonPropertyName("Fichier")] string File,
        [property: JsonPropertyName("Nom")] string Name,
        [property: JsonPropertyName("Jeu")] string Game,
        [property: JsonPropertyName("Génération")] int Generation,
        [property: JsonPropertyName("Dresseur")] string? Trainer,
        [property: JsonPropertyName("ID du dresseur")] string? TrainerId,
        [property: JsonPropertyName("Temps de jeu")] string PlayTime,
        [property: JsonPropertyName("Pokémon")] int Pokemon,
        [property: JsonPropertyName("Argent")] long? Money,
        [property: JsonPropertyName("Envoyée le")] string? Uploaded,
        [property: JsonPropertyName("Modifiée le")] string? Updated,
        [property: JsonPropertyName("Copies de sécurité")] int Backups);

    private async Task<List<SaveData>> SavesAsync(ApplicationDbContext db, ZipArchive zip, string userId, CancellationToken cancel)
    {
        var ids = await db.StoredSaves.Where(s => s.OwnerId == userId).OrderBy(s => s.Id).Select(s => s.Id).ToListAsync(cancel);
        var backups = BackupCounts(userId);
        var list = new List<SaveData>();
        foreach (var id in ids)
        {
            var save = await db.StoredSaves.AsNoTracking().SingleAsync(s => s.Id == id, cancel); // une à la fois en mémoire
            var file = $"{SavesFolder}/{save.Id} - {SafeName(save.FileName)}";
            await AddAsync(zip, file, StoredSaveService.ForPlayer(save), cancel);
            list.Add(new(file, save.FileName, save.GameName, save.Generation, Blank(save.TrainerName), Blank(save.TrainerId),
                SaveIdentity.FormatPlayTime(save.PlayTimeSeconds), save.PokemonCount, save.Money, Date(save.UploadedAt),
                Date(save.UpdatedAt), backups.GetValueOrDefault(save.Id)));
        }
        return list;
    }

    /// <summary>Copies de sécurité par sauvegarde (fichiers « s&lt;id&gt;_… » du dossier du compte, voir BankService.WriteBackupAsync).</summary>
    private Dictionary<int, int> BackupCounts(string userId)
    {
        var dir = Path.Combine(BankService.BackupRoot(config, env), userId);
        if (!Directory.Exists(dir))
            return [];
        return Directory.EnumerateFiles(dir, "s*_*")
            .Select(f => StoredSaveService.BackupOwner(Path.GetFileName(f)) ?? 0)
            .GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
    }

    // ---------- Porte-monnaie, parcs, défis ----------

    private sealed record WalletData(
        [property: JsonPropertyName("Date")] string? At,
        [property: JsonPropertyName("Opération")] string Kind,
        [property: JsonPropertyName("Montant")] long Amount,
        [property: JsonPropertyName("Argent après")] long BalanceAfter,
        [property: JsonPropertyName("Sauvegarde")] string? Save,
        [property: JsonPropertyName("Détails")] string? Details);

    private static async Task<List<WalletData>> WalletAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.WalletOperations.AsNoTracking().Where(w => w.OwnerId == userId).OrderBy(w => w.At).ToListAsync(cancel);
        return [.. rows.Select(w => new WalletData(Date(w.At), WalletText(w.Kind), w.Amount, w.BalanceAfter, Blank(w.SaveLabel), Blank(w.Details)))];
    }

    /// <summary>Même libellé que l'historique de la « Banque d'objets ».</summary>
    public static string WalletText(WalletOperationKind kind) => kind switch
    {
        WalletOperationKind.WithdrawFromSave => "Retrait d'une sauvegarde (ancien porte-monnaie)",
        WalletOperationKind.BuyCollectionSlots => "Achat d'emplacements",
        WalletOperationKind.WithdrawItemsFromSave => "Objets retirés d'une sauvegarde",
        WalletOperationKind.DepositItemsToSave => "Objets déposés dans une sauvegarde",
        WalletOperationKind.TransferItemsBetweenSaves => "Objets transférés entre sauvegardes",
        WalletOperationKind.ExpandPark => "Agrandissement du parc",
        WalletOperationKind.BuyPark => "Achat d'un parc",
        WalletOperationKind.DebugCredit => "Argent ajouté (mode debug)",
        _ => kind.ToString(),
    };

    private sealed record ParkData(
        [property: JsonPropertyName("Paysage")] string Landscape,
        [property: JsonPropertyName("Agrandissements")] int Expansions,
        [property: JsonPropertyName("Pokémon")] List<ParkMemberData> Members);

    private sealed record ParkMemberData(
        [property: JsonPropertyName("Espèce")] string Species,
        [property: JsonPropertyName("Surnom")] string? Nickname,
        [property: JsonPropertyName("Arrivé le")] string? At);

    private static async Task<List<ParkData>> ParksAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var parks = await db.Parks.AsNoTracking().Where(p => p.OwnerId == userId).OrderBy(p => p.Id).ToListAsync(cancel);
        var members = await db.ParkMembers.AsNoTracking().Where(m => m.OwnerId == userId)
            .Select(m => new { m.ParkId, m.AddedAt, m.BankPokemon!.SpeciesName, m.BankPokemon.Nickname }).ToListAsync(cancel);
        return [.. parks.Select(p => new ParkData(ParkLandscapes.Name(p.Landscape), p.Expansions,
            [.. members.Where(m => m.ParkId == p.Id).OrderBy(m => m.AddedAt)
                .Select(m => new ParkMemberData(m.SpeciesName, NicknameOf(m.Nickname, m.SpeciesName), Date(m.AddedAt)))]))];
    }

    private sealed record ChallengeData(
        [property: JsonPropertyName("Jeu")] string Game,
        [property: JsonPropertyName("Chromatique")] bool? Shiny,
        [property: JsonPropertyName("Sauvegarde")] string? Save,
        [property: JsonPropertyName("Groupe")] string? Group,
        [property: JsonPropertyName("Créé le")] string? At);

    private static async Task<List<ChallengeData>> LivingDexesAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.LivingDexes.AsNoTracking().Where(l => l.OwnerId == userId).OrderBy(l => l.Id)
            .Select(l => new { l.Game, l.Shiny, Save = l.StoredSave!.FileName, Group = l.StorageGroup!.Name, l.CreatedAt }).ToListAsync(cancel);
        return [.. rows.Select(l => new ChallengeData(LivingDexGames.Get(l.Game).Name, l.Shiny, l.Save, l.Group, Date(l.CreatedAt)))];
    }

    private static async Task<List<ChallengeData>> CompletionsAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.Completions.AsNoTracking().Where(c => c.OwnerId == userId).OrderBy(c => c.Id)
            .Select(c => new { c.Game, Save = c.StoredSave!.FileName, c.CreatedAt }).ToListAsync(cancel);
        return [.. rows.Select(c => new ChallengeData(LivingDexGames.Get(c.Game).Name, null, c.Save, null, Date(c.CreatedAt)))];
    }

    // ---------- Envois refusés ----------

    private sealed record RefusedUploadData(
        [property: JsonPropertyName("Date")] string? At,
        [property: JsonPropertyName("Fichier")] string File,
        [property: JsonPropertyName("Partie")] string Game,
        [property: JsonPropertyName("État")] string Status,
        [property: JsonPropertyName("Motifs")] string Reasons);

    /// <summary>
    /// Envois refusés par le contrôle des hackroms (<see cref="RefusedUploadService"/>) : sans le fichier (gardé sur le serveur
    /// jusqu'à la décision, comme les copies de sécurité) ni l'administrateur qui a décidé.
    /// </summary>
    private static async Task<List<RefusedUploadData>> RefusedUploadsAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.RefusedUploads.AsNoTracking().Where(u => u.OwnerId == userId).OrderBy(u => u.CreatedAt).ToListAsync(cancel);
        return [.. rows.Select(u => new RefusedUploadData(Date(u.CreatedAt), u.FileName, $"{u.GameName} — {u.TrainerName}", u.Status switch
        {
            RefusedUploadStatus.Pending => "En attente de l'administration (le fichier est gardé sur le serveur)",
            RefusedUploadStatus.Accepted => "Accepté par l'administration",
            _ => "Rejeté par l'administration (fichier supprimé)",
        }, SaveScreening.Describe(RefusedUploadService.IssuesOf(u), u.Caught, int.MaxValue)))];
    }

    private static async Task<List<PokemonData>> RibbonsAsync(ApplicationDbContext db, ZipArchive zip, string userId, CancellationToken cancel)
    {
        var rows = await db.RibbonTrackers.AsNoTracking().Where(r => r.OwnerId == userId).OrderBy(r => r.Id).ToListAsync(cancel);
        var names = new FileNames();
        var list = new List<PokemonData>();
        foreach (var r in rows)
        {
            var file = names.Next(RibbonsFolder, r.Species, r.SpeciesName, r.Nickname, ExtensionOf(r.Data, r.Context));
            await AddAsync(zip, file, r.Data, cancel);
            list.Add(new(file, r.SpeciesName, NicknameOf(r.Nickname, r.SpeciesName), r.Level, r.IsShiny, false, null, null, Date(r.CreatedAt)));
        }
        return list;
    }

    private sealed record MemoryData(
        [property: JsonPropertyName("Fichier")] string? File,
        [property: JsonPropertyName("Génération")] int Generation,
        [property: JsonPropertyName("Empreinte du Pokémon")] string Fingerprint,
        [property: JsonPropertyName("Bonheur")] int? Friendship,
        [property: JsonPropertyName("Pokérus")] int? Pokerus,
        [property: JsonPropertyName("Données de capture")] int? CaughtData,
        [property: JsonPropertyName("Date")] string? At);

    /// <summary>
    /// Ce que les Pokémon étaient avant un transfert entre générations (<see cref="Gen2Memories"/>, <see cref="Gen3Memories"/>,
    /// <see cref="TransferMemories"/>) : un fichier par Pokémon retenu, ou les trois valeurs de la 2G.
    /// </summary>
    private static async Task<List<MemoryData>> MemoriesAsync(ApplicationDbContext db, ZipArchive zip, string userId, CancellationToken cancel)
    {
        var list = (await db.Gen2Memories.AsNoTracking().Where(m => m.OwnerId == userId).OrderBy(m => m.RecordedAt).ToListAsync(cancel))
            .ConvertAll(m => new MemoryData(null, 2, m.Fingerprint, m.Friendship, m.Pokerus, m.CaughtData, Date(m.RecordedAt)));
        var gen3 = await db.Gen3Memories.AsNoTracking().Where(m => m.OwnerId == userId).OrderBy(m => m.RecordedAt).ToListAsync(cancel);
        var later = await db.TransferMemories.AsNoTracking().Where(m => m.OwnerId == userId).OrderBy(m => m.RecordedAt).ToListAsync(cancel);
        var kept = gen3.Select(m => (Pokemon: (PKM)new PK3(m.Data.ToArray()), m.Data, m.Fingerprint, m.RecordedAt))
            .Concat(later.Select(m => (Pokemon: TransferMemories.Read(m), m.Data, m.Fingerprint, m.RecordedAt)));
        var names = new FileNames();
        foreach (var m in kept)
        {
            var file = names.Next(MemoriesFolder, m.Pokemon.Species, SpeciesName(m.Pokemon.Species), m.Pokemon.Nickname, m.Pokemon.Extension);
            await AddAsync(zip, file, m.Data, cancel);
            list.Add(new(file, m.Pokemon.Format, m.Fingerprint, null, null, null, Date(m.RecordedAt)));
        }
        return list;
    }

    private sealed record GivenData(
        [property: JsonPropertyName("Empreinte du Pokémon")] string Fingerprint,
        [property: JsonPropertyName("Donné le")] string? At);

    /// <summary>Pokémon donnés à d'autres joueurs (<see cref="PokemonGifts"/>), sans dire qui les a maintenant.</summary>
    private static async Task<List<GivenData>> GivenAsync(ApplicationDbContext db, string userId, CancellationToken cancel) =>
        (await db.GivenPokemon.AsNoTracking().Where(g => g.OwnerId == userId).OrderBy(g => g.GivenAt).ToListAsync(cancel))
            .ConvertAll(g => new GivenData(g.Fingerprint, Date(g.GivenAt)));

    private sealed record ConflictData(
        [property: JsonPropertyName("Fichier")] string FileName,
        [property: JsonPropertyName("Temps de jeu")] string PlayTime,
        [property: JsonPropertyName("Date")] string? At);

    /// <summary>Parties signalées à l'administration (<see cref="SaveConflicts"/>), sans dire quel compte les stocke.</summary>
    private static async Task<List<ConflictData>> ConflictsAsync(ApplicationDbContext db, string userId, CancellationToken cancel) =>
        (await db.SaveConflicts.AsNoTracking().Where(c => c.ClaimantId == userId).OrderBy(c => c.At).ToListAsync(cancel))
            .ConvertAll(c => new ConflictData(c.FileName, SaveIdentity.FormatPlayTime(c.PlayTimeSeconds), Date(c.At)));

    /// <summary>Extension du fichier PKHeX (« pk7 ») ; « pk » s'il ne se lit pas.</summary>
    private static string ExtensionOf(byte[] data, byte context) =>
        EntityFormat.GetFromBytes(data.ToArray(), (EntityContext)context)?.Extension ?? "pk";

    // ---------- Multijoueurs ----------

    private sealed record GtsData(
        [property: JsonPropertyName("Fichier")] string File,
        [property: JsonPropertyName("État")] string Status,
        [property: JsonPropertyName("Espèce")] string Species,
        [property: JsonPropertyName("Surnom")] string? Nickname,
        [property: JsonPropertyName("Niveau")] int Level,
        [property: JsonPropertyName("Déposé le")] string? At,
        [property: JsonPropertyName("Arrivé le")] string? Arrived,
        [property: JsonPropertyName("Note")] string? Note);

    private static async Task<List<GtsData>> GtsAsync(ApplicationDbContext db, ZipArchive zip, string userId, CancellationToken cancel)
    {
        var rows = await db.GtsPokemon.AsNoTracking().Where(g => g.OwnerId == userId).OrderBy(g => g.Id).ToListAsync(cancel);
        var names = new FileNames();
        var list = new List<GtsData>();
        foreach (var g in rows)
        {
            var file = names.Next($"{PokemonFolder}/{GtsFolder}", g.Species, g.SpeciesName, g.Nickname, g.Extension);
            await AddAsync(zip, file, g.Data, cancel);
            list.Add(new(file, GtsText(g.Status), g.SpeciesName, NicknameOf(g.Nickname, g.SpeciesName), g.Level, Date(g.CreatedAt),
                Date(g.ArrivedAt), Blank(g.Note)));
        }
        return list;
    }

    private static string GtsText(GtsStatus status) => status switch
    {
        GtsStatus.Offered => "Offre en cours",
        GtsStatus.Received => "Reçu en échange (boîte de réception)",
        GtsStatus.Expired => "Offre expirée, rendu (boîte de réception)",
        GtsStatus.Cancelled => "Offre retirée, rendu (boîte de réception)",
        _ => "Sauvegarde supprimée, rendu (boîte de réception)",
    };

    private static async Task<JsonObject> FriendsAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var friends = await db.Friendships.AsNoTracking().Where(f => f.UserId == userId).OrderBy(f => f.Since)
            .Select(f => new { f.Friend!.UserName, f.Since }).ToListAsync(cancel);
        var sent = await db.FriendRequests.AsNoTracking().Where(r => r.FromId == userId)
            .Select(r => new { r.To!.UserName, r.CreatedAt }).ToListAsync(cancel);
        var received = await db.FriendRequests.AsNoTracking().Where(r => r.ToId == userId)
            .Select(r => new { r.From!.UserName, r.CreatedAt }).ToListAsync(cancel);
        var blocked = await db.PlayerBlocks.AsNoTracking().Where(b => b.BlockerId == userId).OrderBy(b => b.CreatedAt)
            .Select(b => new { b.Blocked!.UserName, b.CreatedAt }).ToListAsync(cancel); // pas ceux qui l'ont bloqué
        return new JsonObject
        {
            ["Amis"] = Node(friends.Select(f => new FriendData(PseudoOf(f.UserName), Date(f.Since))).ToList()),
            ["Demandes envoyées"] = Node(sent.Select(r => new FriendData(PseudoOf(r.UserName), Date(r.CreatedAt))).ToList()),
            ["Demandes reçues"] = Node(received.Select(r => new FriendData(PseudoOf(r.UserName), Date(r.CreatedAt))).ToList()),
            ["Joueurs bloqués"] = Node(blocked.Select(b => new FriendData(PseudoOf(b.UserName), Date(b.CreatedAt))).ToList()),
        };
    }

    private sealed record FriendData(
        [property: JsonPropertyName("Pseudo")] string Pseudo,
        [property: JsonPropertyName("Depuis le")] string? Since);

    /// <summary>Pseudo d'un autre joueur, ou « compte sans pseudo » (pseudo pas encore choisi, ou imposé par un administrateur).</summary>
    private static string PseudoOf(string? userName) => AccountService.HasPseudo(userName) ? userName! : "compte sans pseudo";

    private sealed record TradeData(
        [property: JsonPropertyName("Date")] string? At,
        [property: JsonPropertyName("Avec")] string With,
        [property: JsonPropertyName("Donné")] string Gave,
        [property: JsonPropertyName("Reçu")] string Received);

    private static async Task<List<TradeData>> TradesAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.TradeRecords.AsNoTracking().Where(t => t.FirstId == userId || t.SecondId == userId).OrderBy(t => t.At).ToListAsync(cancel);
        var others = await PseudosAsync(db, rows.Select(t => t.FirstId == userId ? t.SecondId : t.FirstId), cancel, hidden: true);
        return [.. rows.Select(t => t.FirstId == userId
            ? new TradeData(Date(t.At), others(t.SecondId), TradedSpecies(t.FirstGave, t.FirstGaveEvolvedTo), TradedSpecies(t.SecondGave, t.SecondGaveEvolvedTo))
            : new TradeData(Date(t.At), others(t.FirstId), TradedSpecies(t.SecondGave, t.SecondGaveEvolvedTo), TradedSpecies(t.FirstGave, t.FirstGaveEvolvedTo)))];
    }

    /// <summary>« Machopeur », ou « Machopeur (devenu Mackogneur) » s'il a évolué à l'échange.</summary>
    private static string TradedSpecies(ushort species, ushort? evolvedTo) =>
        evolvedTo is { } evolved && evolved != species ? $"{SpeciesName(species)} (devenu {SpeciesName(evolved)})" : SpeciesName(species);

    private static string SpeciesName(ushort species) =>
        species < SpeciesNames.Length ? SpeciesNames[species] : $"Espèce n° {species}";

    private sealed record GameData(
        [property: JsonPropertyName("Date")] string? At,
        [property: JsonPropertyName("Contre")] string Against,
        [property: JsonPropertyName("Détail")] string? Detail,
        [property: JsonPropertyName("Résultat")] string Result);

    private static async Task<List<GameData>> BattlesAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.BattleRecords.AsNoTracking().Where(b => b.FirstId == userId || b.SecondId == userId).OrderBy(b => b.At).ToListAsync(cancel);
        var others = await PseudosAsync(db, rows.Select(b => b.FirstId == userId ? b.SecondId : b.FirstId), cancel);
        return [.. rows.Select(b => new GameData(Date(b.At), others(b.FirstId == userId ? b.SecondId : b.FirstId), b.Format,
            ResultText(b.WinnerId, userId)))];
    }

    private static async Task<List<GameData>> ChessAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.ChessRecords.AsNoTracking().Where(c => c.WhiteId == userId || c.BlackId == userId).OrderBy(c => c.At).ToListAsync(cancel);
        var others = await PseudosAsync(db, rows.Select(c => c.WhiteId == userId ? c.BlackId : c.WhiteId), cancel);
        return [.. rows.Select(c => new GameData(Date(c.At), others(c.WhiteId == userId ? c.BlackId : c.WhiteId),
            $"{(c.WhiteId == userId ? c.WhiteTeam : c.BlackTeam)}, {c.Moves} coups, fin : {c.End}", ResultText(c.WinnerId, userId)))];
    }

    private static async Task<List<GameData>> HideSeekAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var rows = await db.HideSeekRecords.AsNoTracking().Where(h => h.UserId == userId).OrderBy(h => h.At).ToListAsync(cancel);
        return [.. rows.Select(h => new GameData(Date(h.At), "partie à plusieurs", $"{h.Found} trouvés en {h.Rounds} tours", OutcomeText(h.Outcome)))];
    }

    private static string ResultText(string? winnerId, string userId) => winnerId switch
    {
        null => "Égalité ou sans vainqueur",
        _ when winnerId == userId => "Gagné",
        _ => "Perdu",
    };

    private static string OutcomeText(string outcome) => outcome switch
    {
        nameof(MiniGameOutcome.Won) => "Gagné",
        nameof(MiniGameOutcome.Lost) => "Perdu",
        _ => "Égalité",
    };

    /// <summary>
    /// Pseudos des autres joueurs, lus en une fois ; « compte supprimé » pour ceux qui n'existent plus. Avec
    /// <paramref name="hidden"/> (échanges : la GTS en fait entre inconnus), « un dresseur » pour un profil « Personne »,
    /// comme sur la GTS.
    /// </summary>
    private static async Task<Func<string, string>> PseudosAsync(ApplicationDbContext db, IEnumerable<string> ids, CancellationToken cancel,
        bool hidden = false)
    {
        var wanted = ids.Distinct().ToList();
        var names = (await db.Users.AsNoTracking().Where(u => wanted.Contains(u.Id)).Select(u => new { u.Id, u.UserName, u.Audience }).ToListAsync(cancel))
            .ToDictionary(u => u.Id, u => hidden && u.Audience == ProfileAudience.Nobody ? "un dresseur" : PseudoOf(u.UserName));
        return id => names.GetValueOrDefault(id, "compte supprimé");
    }

    // ---------- Consoles ----------

    private sealed record ConsoleData(
        [property: JsonPropertyName("Nom")] string Name,
        [property: JsonPropertyName("Reliée le")] string? Linked,
        [property: JsonPropertyName("Dernière synchronisation")] string? LastUsed,
        [property: JsonPropertyName("Emplacements des sauvegardes")] string[] Locations);

    private static async Task<List<ConsoleData>> ConsolesAsync(ApplicationDbContext db, string userId, CancellationToken cancel)
    {
        var devices = await db.SyncDevices.AsNoTracking().Where(d => d.OwnerId == userId).OrderBy(d => d.Id).ToListAsync(cancel);
        var ids = devices.Select(d => d.Id).ToList();
        var locations = await db.SyncSaveLocations.AsNoTracking().Where(l => ids.Contains(l.DeviceId))
            .Select(l => new { l.DeviceId, l.Key }).ToListAsync(cancel);
        return [.. devices.Select(d => new ConsoleData(d.Name, Date(d.LinkedAt), Date(d.LastUsedAt),
            [.. locations.Where(l => l.DeviceId == d.Id).Select(l => l.Key)]))]; // jamais le jeton
    }

    // ---------- Outils ----------

    private static JsonNode? Node<T>(T value) => JsonSerializer.SerializeToNode(value, Json);

    private static string? Date(DateTime? utc) =>
        utc is { } d ? ModerationService.ParisTime(DateTime.SpecifyKind(d, DateTimeKind.Utc)).ToString(DateFormat, French) : null;

    private static async Task AddAsync(ZipArchive zip, string path, byte[] data, CancellationToken cancel)
    {
        await using var stream = await zip.CreateEntry(path, CompressionLevel.Optimal).OpenAsync(cancel);
        await stream.WriteAsync(data, cancel);
    }

    /// <summary>Nom sûr pour un fichier ou un dossier du zip (ni séparateur, ni caractère interdit sous Windows), 60 caractères au plus.</summary>
    public static string SafeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars().Concat(['/', '\\', ':', '*', '?', '"', '<', '>', '|']).ToHashSet();
        var clean = new string([.. name.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c)]).Trim().Trim('.');
        if (clean.Length > 60)
            clean = clean[..60].TrimEnd();
        return clean.Length == 0 ? "_" : clean;
    }

    /// <summary>Noms des fichiers Pokémon : « 0001 Pikachu (Pika).pk7 », numérotés dans chaque dossier.</summary>
    private sealed class FileNames
    {
        private readonly Dictionary<string, int> counts = [];

        public string Next(string folder, ushort species, string speciesName, string nickname, string extension)
        {
            var n = counts[folder] = counts.GetValueOrDefault(folder) + 1;
            var name = NicknameOf(nickname, speciesName) is { } nick ? $"{speciesName} ({nick})" : speciesName;
            if (string.IsNullOrWhiteSpace(speciesName))
                name = SpeciesName(species);
            var ext = SafeName(extension.TrimStart('.'));
            return $"{folder}/{n:0000} {SafeName(name)}.{ext}";
        }
    }
}
