using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MonsutaPotaru.Services;

/// <summary>
/// Les fichiers d'un monde Minecraft solo avec Cobblemon (modpack All the Mons) que le site lit : l'équipe
/// (<c>pokemon/playerpartystore/xx/&lt;uuid&gt;.dat</c>) et le PC (<c>pokemon/pcstore/xx/&lt;uuid&gt;.dat</c>) du joueur, en
/// NBT compressé (réglage <c>storageFormat: nbt</c> de Cobblemon, celui par défaut), <c>level.dat</c> (nom et graine du
/// monde : son identité) et <c>stats/&lt;uuid&gt;.json</c> (temps de jeu). Ils arrivent dans un zip, ou choisis dans le
/// dossier du monde par le navigateur (<see cref="ZipFromFolder"/>, qui n'envoie que ceux-là). Pour la complétion
/// All the Mons, aussi les succès du joueur (<c>advancements/&lt;uuid&gt;.json</c>) et sa progression dans le livre de
/// quêtes (<c>ftbquests/&lt;équipe&gt;.snbt</c> : son équipe FTB, la sienne, ou le groupe dont il est membre, décrit dans
/// <c>ftbteams/party/&lt;équipe&gt;.snbt</c>), et son Pokédex (<c>pokedex/xx/&lt;uuid&gt;.nbt</c>).
/// <para>
/// Seuls ces fichiers sont gardés (<see cref="Bundle"/>, ce que stocke « Mes sauvegardes ») ; le joueur ne reçoit que le
/// dossier <c>pokemon</c> (<see cref="Write"/>) : <c>level.dat</c> et <c>stats</c> ne sont jamais réécrits.
/// </para>
/// <para>« Pages » (comme les boîtes d'une sauvegarde de jeu) : 0 pour l'équipe, puis une par boîte du PC.</para>
/// </summary>
public sealed partial class CobblemonSave
{
    /// <summary>Nom affiché du jeu (badge de « Transfert », « Mes sauvegardes », jeu d'origine dans « Ma collection »).</summary>
    public const string GameName = "All the Mons";

    /// <summary>Début de l'identité d'un monde stocké (<see cref="Data.StoredSave.IdentityKey"/>) : le distingue des jeux.</summary>
    public const string IdentityPrefix = "cobblemon:";

    /// <summary>Cases d'une boîte du PC de Cobblemon (fixe dans le mod).</summary>
    public const int BoxSize = 30;

    /// <summary>Limites d'un zip envoyé (zip piégé qui se décompresse en gigaoctets) et des fichiers gardés.</summary>
    private const int MaxEntries = 20_000;
    private const long MaxUncompressed = 64L * 1024 * 1024;
    private const int MaxKeptFileBytes = 4 * 1024 * 1024;

    /// <summary>
    /// Plafonds de l'équipe et du PC, qui restent en mémoire tant que « Transfert » est ouvert, et du Pokédex. Un Pokémon a
    /// environ 70 valeurs (1,4 Ko) : le PC d'All the Mons plein (100 boîtes) en a 213 000 (4 Mo).
    /// </summary>
    private static readonly NbtLimits PartyLimits = new(4 * 1024 * 1024, 100_000), PcLimits = new(16 * 1024 * 1024, 500_000);
    internal static readonly NbtLimits PokedexLimits = new(4 * 1024 * 1024, 200_000);

    /// <summary>
    /// Ce qui est lu de level.dat (<see cref="TryReadLevel"/>) : le reste, dont les registres des mods (plus de 200 000 valeurs
    /// dans un vrai monde), est passé.
    /// </summary>
    private static readonly HashSet<string> LevelNames = new(["Data", "LevelName", "WorldGenSettings", "seed", "RandomSeed"], StringComparer.Ordinal);

    /// <summary>Fichiers venus du dossier choisi dans le navigateur : au plus ce nombre (un monde solo en a 6 ou 7).</summary>
    public const int MaxFolderFiles = 32;

    public const string NoLevelMessage =
        "Il manque le fichier level.dat du monde : choisis le dossier de ton monde (dans « saves »), ou mets dans le zip les dossiers « pokemon » et « stats » avec le fichier level.dat.";

    public const string NoStatsMessage =
        "Il manque le temps de jeu du monde (dossier « stats ») : choisis le dossier de ton monde, ou ajoute le dossier « stats » au zip.";

    private readonly Dictionary<string, byte[]> _files; // fichiers gardés, chemins depuis le dossier du monde
    private readonly string _partyPath, _pcPath;
    private readonly NbtCompound _party, _pc;
    private readonly CobblemonPokemon?[] _partySlots;
    private readonly CobblemonPokemon?[][] _boxes;

    /// <summary>UUID du joueur Minecraft (nom des fichiers de l'équipe, du PC et des statistiques).</summary>
    public string PlayerId { get; }

    /// <summary>Le zip avait le fichier level.dat du monde (exigé partout, sauf pour lire un vieux zip dans les tests).</summary>
    public bool HasLevel => WorldName is not null;

    /// <summary>Nom du monde dans Minecraft (« Kantalia »), lu dans level.dat ; null sans level.dat.</summary>
    public string? WorldName { get; }

    /// <summary>Graine du monde, lue dans level.dat.</summary>
    public long Seed { get; }

    /// <summary>Temps de jeu du joueur dans ce monde (stats), en secondes ; null sans le fichier.</summary>
    public int? PlayTimeSeconds { get; }

    /// <summary>
    /// Identité du monde : « cobblemon:&lt;UUID du joueur&gt;:&lt;graine&gt; ». Deux mondes du même joueur restent distincts ; un
    /// même monde est reconnu d'un envoi à l'autre. Null sans level.dat.
    /// </summary>
    public string? IdentityKey => HasLevel ? $"{IdentityPrefix}{PlayerId}:{Seed}" : null;

    /// <summary>Le zip avait les succès du joueur, sa progression dans le livre de quêtes et son Pokédex (complétion All the Mons).</summary>
    public bool HasProgress => Advancements is not null && Quests is not null && Pokedex is not null;

    /// <summary>Pokédex du joueur (<c>pokedex/xx/&lt;uuid&gt;.nbt</c>, NBT sans compression), ou null.</summary>
    public byte[]? Pokedex => File($"pokedex/{PlayerId[..2]}/{PlayerId}.nbt");

    /// <summary>Succès du joueur (<c>advancements/&lt;uuid&gt;.json</c>), ou null.</summary>
    public byte[]? Advancements => File($"advancements/{PlayerId}.json");

    /// <summary>
    /// Progression de l'équipe FTB du joueur dans le livre de quêtes (<c>ftbquests/&lt;équipe&gt;.snbt</c>) : celle du
    /// groupe dont il est membre s'il en a rejoint un, sinon la sienne (même UUID que lui) ; null sans le fichier.
    /// </summary>
    public byte[]? Quests => (PartyId is { } party ? File($"ftbquests/{party}.snbt") : null) ?? File($"ftbquests/{PlayerId}.snbt");

    /// <summary>Groupe FTB (« party ») dont le joueur est membre, d'après <c>ftbteams/party</c> ; null s'il n'en a pas.</summary>
    public string? PartyId { get; }

    private byte[]? File(string path) =>
        _files.FirstOrDefault(f => f.Key.Equals(path, StringComparison.OrdinalIgnoreCase)).Value;

    public int BoxCount => _boxes.Length;
    public int PageCount => 1 + _boxes.Length;
    public int SlotCount(int page) => page == 0 ? _partySlots.Length : BoxSize;

    /// <summary>
    /// Longueur affichée du nom d'une boîte : il est recopié dans la place de chacun de ses Pokémon, en base. Le fichier du
    /// joueur garde le nom entier.
    /// </summary>
    private const int MaxPageName = 50;

    /// <summary>« Équipe », le nom donné à la boîte dans le jeu (raccourci s'il est démesuré), ou « Boîte 3 ».</summary>
    public string PageName(int page)
    {
        if (page == 0)
            return "Équipe";
        return _pc.Compound($"Box{page - 1}")?.String("BoxName") is { Length: > 0 } name ? Shorten(name) : $"Boîte {page}";
    }

    private static string Shorten(string name)
    {
        if (name.Length <= MaxPageName)
            return name;
        var end = char.IsHighSurrogate(name[MaxPageName - 1]) ? MaxPageName - 1 : MaxPageName; // pas d'émoji coupé en deux
        return name[..end] + "…";
    }

    public CobblemonPokemon? Get(int page, int slot) =>
        page == 0 ? _partySlots[slot] : _boxes[page - 1][slot];

    public void Set(int page, int slot, CobblemonPokemon? pokemon)
    {
        if (page == 0) _partySlots[slot] = pokemon;
        else _boxes[page - 1][slot] = pokemon;
    }

    /// <summary>Tous les Pokémon de l'équipe et du PC (contrôle des doublons au chargement).</summary>
    public IEnumerable<CobblemonPokemon> All =>
        _partySlots.Concat(_boxes.SelectMany(b => b)).OfType<CobblemonPokemon>();

    /// <summary>Les Pokémon avec leur place (« Équipe 1 », « Boîte 3, case 12 »), dans l'ordre : équipe, puis boîtes.</summary>
    public IEnumerable<(CobblemonPokemon Pokemon, string Location)> AllWithLocation()
    {
        for (int i = 0; i < _partySlots.Length; i++)
            if (_partySlots[i] is { } mon)
                yield return (mon, $"Équipe {i + 1}");
        for (int b = 0; b < _boxes.Length; b++)
            for (int s = 0; s < BoxSize; s++)
                if (_boxes[b][s] is { } mon)
                    yield return (mon, $"{PageName(b + 1)}, case {s + 1}");
    }

    private CobblemonSave(Dictionary<string, byte[]> files, string playerId, (string Path, NbtCompound Data) partyFile,
        (string Path, NbtCompound Data) pcFile, string? worldName, long seed, int? playTime)
    {
        var (partyPath, party) = partyFile;
        var (pcPath, pc) = pcFile;
        _files = files;
        PlayerId = playerId;
        _partyPath = partyPath;
        _pcPath = pcPath;
        _party = party;
        _pc = pc;
        WorldName = worldName;
        Seed = seed;
        PlayTimeSeconds = playTime;
        PartyId = PartyOf(files, playerId);

        var slotCount = (int)Math.Clamp(party.Integer("SlotCount") ?? 6, 1, 64);
        _partySlots = Enumerable.Range(0, slotCount).Select(i => Read(party, $"Slot{i}")).ToArray();

        var boxCount = (int)Math.Clamp(pc.Integer("BoxCount") ?? 0, 0, 10_000);
        _boxes = Enumerable.Range(0, boxCount).Select(b => ReadBox(pc.Compound($"Box{b}"))).ToArray();
    }

    /// <summary>Les cases d'une boîte du PC (toutes vides si la boîte manque).</summary>
    private static CobblemonPokemon?[] ReadBox(NbtCompound? box) =>
        Enumerable.Range(0, BoxSize).Select(s => box is null ? null : Read(box, $"Slot{s}")).ToArray();

    private static CobblemonPokemon? Read(NbtCompound parent, string key) =>
        parent.Compound(key) is { } nbt && nbt.String("Species") is { Length: > 0 } ? new CobblemonPokemon(nbt) : null;

    /// <summary>Le fichier ressemble-t-il à un zip (« PK\3\4 ») ? Les pages l'aiguillent alors ici, PKHeX ne le lit jamais.</summary>
    public static bool IsZip(ReadOnlySpan<byte> data) =>
        data.Length >= 4 && data[0] == 'P' && data[1] == 'K' && data[2] == 3 && data[3] == 4;

    private const string Uuid = "[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}";

    /// <summary>Fichier de l'équipe ou du PC, sous le dossier du monde (<c>root</c>, éventuellement vide).</summary>
    [GeneratedRegex($@"^(?<root>(?:[^/]+/)*?)pokemon/(?<kind>pcstore|playerpartystore)/[0-9a-f]{{2}}/(?<player>{Uuid})\.(?<ext>dat|json)(?<old>\.old)?$",
        RegexOptions.IgnoreCase)]
    private static partial Regex StoreFile();

    /// <summary>Chemins acceptés depuis le dossier du monde (dossier choisi dans le navigateur) : rien d'autre ne passe.</summary>
    [GeneratedRegex($@"^(level\.dat|pokemon/(pcstore|playerpartystore)/[0-9a-f]{{2}}/{Uuid}\.dat(\.old)?|stats/{Uuid}\.json|advancements/{Uuid}\.json|pokedex/[0-9a-f]{{2}}/{Uuid}\.nbt|ftbquests/{Uuid}\.snbt|ftbteams/party/{Uuid}\.snbt)$",
        RegexOptions.IgnoreCase)]
    private static partial Regex FolderFile();

    /// <summary>Fichiers des équipes FTB : progression dans le livre de quêtes, groupes (« party »).</summary>
    [GeneratedRegex($@"^(?<kind>ftbquests|ftbteams/party)/(?<team>{Uuid})\.snbt$", RegexOptions.IgnoreCase)]
    private static partial Regex TeamFile();

    /// <summary>Lit le zip ; null avec un message prêt à afficher s'il ne convient pas.</summary>
    public static CobblemonSave? TryRead(byte[] zip, out string error)
    {
        List<(string Name, byte[]? Data)> entries;
        try
        {
            entries = Unzip(zip);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            error = $"Zip illisible : {e.Message}";
            return null;
        }
        return TryRead(entries, out error);
    }

    /// <summary>Ce qui empêche de lire ces fichiers comme un monde Cobblemon solo en NBT ; null s'il n'y a rien.</summary>
    private static string? StoresProblem(List<(string Name, string Root, string Kind, string Player, bool Json, bool Old)> stores)
    {
        if (stores.Count == 0)
            return "Ce zip ne contient pas le dossier « pokemon » d'un monde Cobblemon (avec ses dossiers « pcstore » et « playerpartystore »).";
        if (stores.Select(s => s.Root).Distinct().Count() > 1)
            return "Ce zip contient plusieurs mondes : envoie-les un par un.";
        if (stores.All(s => s.Json))
            return "Ce monde enregistre ses Pokémon en JSON : seul le format NBT (le réglage par défaut de Cobblemon, celui d'All the Mons) est pris en charge.";
        if (stores.Where(s => !s.Json).Select(s => s.Player).Distinct().Count() > 1)
            return "Ce monde a plusieurs joueurs : seuls les mondes solo sont pris en charge.";
        // Un seul serait contrôlé (doublons, taille de la collection), et l'autre pourrait être lu à sa place une fois le monde stocké.
        if (stores.Where(s => !s.Json && !s.Old).GroupBy(s => s.Kind).Any(kind => kind.Count() > 1))
            return "Ce monde a plusieurs fichiers pour l'équipe ou le PC du joueur : renvoie le dossier du monde tel que le jeu l'a enregistré.";
        return null;
    }

    private static CobblemonSave? TryRead(List<(string Name, byte[]? Data)> entries, out string error)
    {
        error = "";
        var stores = entries
            .Where(e => e.Data is not null)
            .Select(e => (e.Name, Match: StoreFile().Match(e.Name)))
            .Where(e => e.Match.Success)
            .Select(e => (e.Name, Root: e.Match.Groups["root"].Value, Kind: e.Match.Groups["kind"].Value.ToLowerInvariant(),
                Player: e.Match.Groups["player"].Value.ToLowerInvariant(),
                Json: e.Match.Groups["ext"].Value.Equals("json", StringComparison.OrdinalIgnoreCase), Old: e.Match.Groups["old"].Success))
            .ToList();
        if (StoresProblem(stores) is { } problem)
        {
            error = problem;
            return null;
        }
        var players = stores.Where(s => !s.Json).Select(s => s.Player).Distinct().ToList();

        var root = stores[0].Root;
        var player = players[0];
        var party = stores.FirstOrDefault(s => !s.Json && !s.Old && s.Kind == "playerpartystore" && s.Player == player).Name;
        var pc = stores.FirstOrDefault(s => !s.Json && !s.Old && s.Kind == "pcstore" && s.Player == player).Name;
        if (party is null || pc is null)
        {
            error = $"Il manque {(party is null ? "l'équipe (dossier « playerpartystore »)" : "le PC (dossier « pcstore »)")} du joueur : "
                + "envoie tout le dossier « pokemon » de ton monde.";
            return null;
        }

        // Seuls les fichiers utiles sont gardés, avec leur chemin depuis le dossier du monde : des stockages, les deux qui sont
        // lus et contrôlés ici, et leurs copies « .old » (réécrites avec eux).
        HashSet<string> storeNames = new([party, party + ".old", pc, pc + ".old"], StringComparer.Ordinal);
        var files = KeptFiles(entries, root, player, storeNames, out error);
        if (files is null)
            return null;
        KeepPlayerTeam(files, player);

        try
        {
            var partyNbt = Nbt.Read(files[party[root.Length..]], PartyLimits);
            var pcNbt = Nbt.Read(files[pc[root.Length..]], PcLimits);
            if (!pcNbt.Contains("BoxCount"))
            {
                error = "Le PC de ce monde est illisible (nombre de boîtes absent).";
                return null;
            }
            if (!TryReadLevel(files, out var worldName, out var seed))
            {
                error = "Le fichier level.dat est illisible (nom ou graine du monde absents).";
                return null;
            }
            if (!TryReadPlayTime(files, out var playTime))
            {
                error = "Le fichier des statistiques du joueur est illisible (temps de jeu absent).";
                return null;
            }
            return new CobblemonSave(files, player, (party[root.Length..], partyNbt), (pc[root.Length..], pcNbt), worldName, seed, playTime);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            error = $"Fichier de Cobblemon illisible : {e.Message}";
            return null;
        }
    }

    /// <summary>
    /// Fichiers utiles du monde, par chemin depuis son dossier : stockages du joueur, level.dat, ses statistiques, ses
    /// succès et son Pokédex, fichiers des équipes FTB. Null (avec un message) si l'un d'eux est trop gros, ou présent deux fois
    /// (à la casse près : celui qui est lu ici ne serait pas forcément celui relu une fois le monde stocké).
    /// </summary>
    private static Dictionary<string, byte[]>? KeptFiles(List<(string Name, byte[]? Data)> entries, string root, string player,
        HashSet<string> storeNames, out string error)
    {
        error = "";
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, data) in entries.Where(e => e.Data is not null && e.Name.StartsWith(root, StringComparison.Ordinal)))
        {
            var relative = name[root.Length..];
            var keep = storeNames.Contains(name)
                || relative == "level.dat"
                || relative.Equals($"stats/{player}.json", StringComparison.OrdinalIgnoreCase)
                || relative.Equals($"advancements/{player}.json", StringComparison.OrdinalIgnoreCase)
                || relative.Equals($"pokedex/{player[..2]}/{player}.nbt", StringComparison.OrdinalIgnoreCase)
                || TeamFile().IsMatch(relative); // triés plus tard : seulement l'équipe du joueur
            if (!keep)
                continue;
            if (data!.Length > MaxKeptFileBytes)
            {
                error = $"Fichier trop gros dans le monde ({relative}).";
                return null;
            }
            if (!files.TryAdd(relative, data))
            {
                error = $"Ce fichier est deux fois dans le monde : {relative}.";
                return null;
            }
        }
        return files;
    }

    /// <summary>Nom et graine du monde, d'après level.dat (sans level.dat : rien, et c'est accepté). Faux s'il est illisible.</summary>
    private static bool TryReadLevel(Dictionary<string, byte[]> files, out string? worldName, out long seed)
    {
        (worldName, seed) = (null, 0);
        if (!files.TryGetValue("level.dat", out var level))
            return true;
        var data = Nbt.Read(level, only: LevelNames).Compound("Data");
        worldName = data?.String("LevelName");
        var worldSeed = data?.Compound("WorldGenSettings")?.Integer("seed") ?? data?.Integer("RandomSeed");
        if (worldName is null || worldSeed is null)
            return false;
        seed = worldSeed.Value;
        return true;
    }

    /// <summary>Temps de jeu d'après les statistiques du joueur (sans statistiques : null, et c'est accepté). Faux si elles sont illisibles.</summary>
    private static bool TryReadPlayTime(Dictionary<string, byte[]> files, out int? playTime)
    {
        playTime = null;
        var statsKey = files.Keys.FirstOrDefault(k => k.StartsWith("stats/", StringComparison.Ordinal));
        if (statsKey is null)
            return true;
        playTime = PlayTimeOf(files[statsKey]);
        return playTime is not null;
    }

    /// <summary>
    /// Ne garde, des fichiers des équipes FTB, que ceux du joueur : sa propre progression, et le groupe dont il est
    /// membre avec la progression de ce groupe (un monde solo n'en a souvent qu'un : celle du joueur).
    /// </summary>
    private static void KeepPlayerTeam(Dictionary<string, byte[]> files, string player)
    {
        var party = PartyOf(files, player);
        foreach (var key in files.Keys.ToList())
        {
            var match = TeamFile().Match(key);
            if (!match.Success)
                continue;
            var team = match.Groups["team"].Value;
            var isQuests = match.Groups["kind"].Value.Equals("ftbquests", StringComparison.OrdinalIgnoreCase);
            var mine = team.Equals(party, StringComparison.OrdinalIgnoreCase)
                || isQuests && team.Equals(player, StringComparison.OrdinalIgnoreCase);
            if (!mine)
                files.Remove(key);
        }
    }

    /// <summary>Rangs des membres d'un groupe FTB (un allié ou un invité n'en fait pas partie).</summary>
    private static readonly string[] MemberRanks = ["owner", "officer", "member"];

    /// <summary>Groupe FTB (fichiers <c>ftbteams/party</c>) dont le joueur est membre ; null s'il n'en a pas.</summary>
    private static string? PartyOf(Dictionary<string, byte[]> files, string player)
    {
        foreach (var (key, data) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
        {
            var match = TeamFile().Match(key);
            if (!match.Success || !match.Groups["kind"].Value.Equals("ftbteams/party", StringComparison.OrdinalIgnoreCase))
                continue;
            if (Snbt.TryParseCompound(data)?.GetValueOrDefault("ranks") is Dictionary<string, object?> ranks
                && ranks.Any(r => r.Key.Equals(player, StringComparison.OrdinalIgnoreCase) && r.Value is string rank && MemberRanks.Contains(rank)))
                return match.Groups["team"].Value.ToLowerInvariant();
        }
        return null;
    }

    /// <summary>Temps de jeu (secondes) lu dans les statistiques du joueur : <c>minecraft:play_time</c>, en ticks (20 par seconde).</summary>
    private static int? PlayTimeOf(byte[] json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 16 });
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("stats", out var stats) && stats.ValueKind == JsonValueKind.Object
                && stats.TryGetProperty("minecraft:custom", out var custom) && custom.ValueKind == JsonValueKind.Object
                && custom.TryGetProperty("minecraft:play_time", out var ticks) && ticks.TryGetInt64(out var value) && value >= 0)
                return (int)Math.Min(value / 20, int.MaxValue);
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Remet l'équipe et le PC dans leurs ensembles NBT, puis les compresse.</summary>
    private (byte[] Party, byte[] Pc) WriteStores()
    {
        for (int i = 0; i < _partySlots.Length; i++)
            _party[$"Slot{i}"] = _partySlots[i]?.Nbt;
        for (int b = 0; b < _boxes.Length; b++)
        {
            if (_pc.Compound($"Box{b}") is not { } box)
            {
                if (_boxes[b].All(p => p is null))
                    continue;
                _pc[$"Box{b}"] = box = new NbtCompound();
            }
            for (int s = 0; s < BoxSize; s++)
                box[$"Slot{s}"] = _boxes[b][s]?.Nbt;
        }
        return (Nbt.Write(_party, gzip: true), Nbt.Write(_pc, gzip: true));
    }

    /// <summary>
    /// Le zip rendu au joueur, à décompresser dans le dossier de son monde : seulement le dossier <c>pokemon</c>, l'équipe
    /// et le PC réécrits avec leurs copies <c>.dat.old</c> (sinon Cobblemon pourrait relire une ancienne version, où un
    /// Pokémon déposé serait encore là). Jamais level.dat ni stats : ils restent ceux du jeu.
    /// </summary>
    public byte[] Write()
    {
        var (party, pc) = WriteStores();
        return ToZip(_files.Where(f => f.Key.StartsWith("pokemon/", StringComparison.Ordinal)), party, pc);
    }

    /// <summary>Tous les fichiers gardés (pokemon, level.dat, stats, succès, Pokédex, quêtes), équipe et PC à jour : ce que stocke « Mes sauvegardes ».</summary>
    public byte[] Bundle()
    {
        var (party, pc) = WriteStores();
        return ToZip(_files, party, pc);
    }

    private byte[] ToZip(IEnumerable<KeyValuePair<string, byte[]>> files, byte[] party, byte[] pc)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in files.OrderBy(f => f.Key, StringComparer.Ordinal))
            {
                var content = data;
                if (name == _partyPath || name == _partyPath + ".old")
                    content = party;
                else if (name == _pcPath || name == _pcPath + ".old")
                    content = pc;
                using var stream = archive.CreateEntry(name, CompressionLevel.Optimal).Open();
                stream.Write(content);
            }
        }
        return output.ToArray();
    }

    // ---------- Dossier choisi dans le navigateur ----------

    /// <summary>Lecture de l'en-tête JSON d'un dossier envoyé : peu profond, une liste d'objets.</summary>
    private static readonly JsonSerializerOptions FolderHeaderJson = new() { MaxDepth = 4 };

    /// <summary>
    /// Les fichiers envoyés par le navigateur depuis le dossier du monde (<c>wwwroot/js/app.js</c>, <c>worldFolder</c>),
    /// remis en zip. Format : « MPW1 », longueur de l'en-tête (4 octets, petit-boutiste), en-tête JSON
    /// <c>[{"n": chemin, "s": taille}]</c>, puis les contenus à la suite. Le navigateur ne doit envoyer que level.dat, le
    /// dossier pokemon, les statistiques, les succès, le Pokédex et les fichiers des équipes FTB ; tout est revérifié ici (une page trafiquée peut envoyer n'importe quoi) :
    /// chemins exacts, nombre et tailles, longueur totale. Null avec un message sinon.
    /// </summary>
    public static byte[]? ZipFromFolder(byte[] payload, out string error)
    {
        error = "Envoi du dossier illisible : recommence.";
        if (payload.Length < 8 || !payload.AsSpan(0, 4).SequenceEqual("MPW1"u8))
            return null;
        var headerLength = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(4, 4));
        if (headerLength <= 0 || headerLength > 64 * 1024 || 8 + headerLength > payload.Length)
            return null;

        List<FolderEntry>? header;
        try
        {
            header = JsonSerializer.Deserialize<List<FolderEntry>>(payload.AsSpan(8, headerLength), FolderHeaderJson);
        }
        catch (JsonException)
        {
            return null;
        }
        if (header is null || header.Count == 0 || header.Count > MaxFolderFiles)
            return null;

        var files = new List<(string Name, byte[] Data)>();
        var offset = 8 + headerLength;
        foreach (var entry in header)
        {
            if (entry.N is null || !FolderFile().IsMatch(entry.N) || entry.S < 0 || entry.S > MaxKeptFileBytes
                || entry.S > payload.Length - offset || files.Exists(f => f.Name == entry.N))
                return null;
            files.Add((entry.N, payload.AsSpan(offset, entry.S).ToArray()));
            offset += entry.S;
        }
        if (offset != payload.Length)
            return null;

        error = "";
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, data) in files)
            {
                using var stream = archive.CreateEntry(name, CompressionLevel.Fastest).Open();
                stream.Write(data);
            }
        return output.ToArray();
    }

    private sealed record FolderEntry(
        [property: System.Text.Json.Serialization.JsonPropertyName("n")] string? N,
        [property: System.Text.Json.Serialization.JsonPropertyName("s")] int S);

    /// <summary>
    /// Nom de fichier d'un monde envoyé par dossier (« Kantalia.zip ») : le nom du dossier, venu du navigateur, réduit
    /// aux lettres, chiffres, espaces, tirets et points.
    /// </summary>
    public static string FolderFileName(string? folder)
    {
        var name = new StringBuilder();
        foreach (var c in (folder ?? "").Normalize(NormalizationForm.FormC).Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.'))
            name.Append(c);
        var clean = name.ToString().Trim(' ', '.');
        if (clean.Length > 60)
            clean = clean[..60].Trim(' ', '.');
        return (clean.Length == 0 ? "monde" : clean) + ".zip";
    }

    /// <summary>Entrées du zip dans leur ordre (null pour un dossier), avec les limites contre les zips piégés.</summary>
    private static List<(string, byte[]?)> Unzip(byte[] zip)
    {
        using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
        if (archive.Entries.Count > MaxEntries)
            throw new InvalidDataException("trop de fichiers.");
        var entries = new List<(string, byte[]?)>();
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            if (name.EndsWith('/'))
            {
                entries.Add((name, null));
                continue;
            }
            total += entry.Length;
            if (total > MaxUncompressed)
                throw new InvalidDataException("contenu trop volumineux (choisis plutôt le dossier du monde).");
            using var stream = entry.Open();
            using var copy = new MemoryStream((int)Math.Min(entry.Length, MaxUncompressed));
            CopyAtMost(stream, copy, entry.Length);
            entries.Add((name, copy.ToArray()));
        }
        return entries;
    }

    /// <summary>Copie au plus la taille annoncée par le zip : un zip qui ment sur sa taille ne fait pas déborder la mémoire.</summary>
    private static void CopyAtMost(Stream source, Stream target, long limit)
    {
        var buffer = new byte[81920];
        long copied = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) > 0)
        {
            copied += read;
            if (copied > limit)
                throw new InvalidDataException("fichier plus gros qu'annoncé.");
            target.Write(buffer, 0, read);
        }
    }
}
