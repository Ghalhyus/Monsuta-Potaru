using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>Vue d'un Pokémon prête à afficher (noms en français).</summary>
public sealed record PokemonView(
    ushort Species,
    byte Form,
    string SpeciesName,
    string Nickname,
    int Level,
    bool IsShiny,
    bool IsEgg,
    string Gender,
    string Nature,
    string Ability,
    string HeldItem,
    IReadOnlyList<string> Moves,
    string OriginalTrainer,
    string TrainerId,
    string OriginGame,
    bool IsLegal,
    string Format,
    string SpriteUrl)
{
    /// <summary>Légalité vérifiée par PKHeX : faux pour un Pokémon de Minecraft (ni « Légal » ni « Illégal » sur sa fiche).</summary>
    public bool HasLegality { get; init; } = true;

    /// <summary>Pourquoi PKHeX le juge illégal, au survol de la pastille (<see cref="Services.IllegalityReason"/>) ; null s'il est légal.</summary>
    public string? IllegalityReason { get; init; }

    /// <summary>Onglet « Statistiques » de la fiche ; null pour un œuf, qui ne dit rien de son contenu.</summary>
    public PokemonStats? Stats { get; init; }

    /// <summary>Onglet « Rubans » : tous les rubans portés (aucun en 1re et 2e génération ni dans Minecraft).</summary>
    public IReadOnlyList<WornRibbon> Ribbons { get; init; } = [];

    /// <summary>Marques (8e et 9e génération), sous les rubans.</summary>
    public IReadOnlyList<WornRibbon> Marks { get; init; } = [];

    /// <summary>Types de l'espèce (jeux récents), en pastilles sous son nom ; aucun pour un œuf ou une espèce inconnue.</summary>
    public IReadOnlyList<TypeTag> Types { get; init; } = [];

    /// <summary>Attaques avec leur type, en cases de couleur dans l'onglet « Générale » (les mêmes que <see cref="Moves"/>).</summary>
    public IReadOnlyList<MoveTag> MoveTags { get; init; } = [];

    /// <summary>Image de l'objet tenu ; null sans objet, ou pour un objet sans numéro récent (2e génération, Minecraft).</summary>
    public string? HeldItemImage { get; init; }

    /// <summary>
    /// Empreinte du Pokémon (<see cref="PokemonFingerprint"/>) : la fiche y cherche le vrai jeu d'origine retenu par le site
    /// (<see cref="PokemonOrigins"/>) ; null pour un Pokémon de Minecraft.
    /// </summary>
    public string? Fingerprint { get; init; }

    /// <summary>Pourquoi il est caché aux autres joueurs (<see cref="NameFilter.PokemonProblem"/>) ; null s'il ne l'est pas.</summary>
    public string? NameProblem { get; init; }
}

/// <summary>Un type, pour une pastille de couleur : clé anglaise en minuscules (classe CSS « type-fire ») et nom français.</summary>
public sealed record TypeTag(string Key, string Name);

/// <summary>Une attaque sur la fiche, avec son type (null : capacité inconnue de PKHeX, ajoutée par un mod).</summary>
public sealed record MoveTag(string Name, TypeTag? Type);

/// <summary>Nom d'un Pokémon dans la bulle d'une case.</summary>
public static class PokemonLabel
{
    /// <summary>« surnom (espèce) N.niveau » ; « Œuf » pour un œuf, qui ne dit rien de son contenu.</summary>
    public static string Of(bool isEgg, string nickname, string speciesName, int level) =>
        isEgg ? EggName : $"{nickname} ({speciesName}) N.{level}";

    /// <summary>Nom d'un œuf, partout sur le site.</summary>
    public const string EggName = "Œuf";
}

/// <summary>Traduit un PKM de PKHeX en informations lisibles.</summary>
public sealed partial class PokemonInfo(NameFilter? names = null)
{
    /// <summary>Noms insultants ; sans l'instance du site (tests), la seule liste écrite dans le code.</summary>
    public NameFilter Names { get; } = names ?? new NameFilter();

    /// <summary>Pourquoi ce Pokémon est caché aux autres joueurs (nom ou dresseur insultant), ou null. Le nom d'un œuf ne se voit pas.</summary>
    public string? NameProblem(PKM pk) => Names.PokemonProblem(pk.IsEgg ? "" : pk.Nickname, pk.OriginalTrainerName);

    private const int French = (int)LanguageID.French;
    private readonly GameStrings _strings = GameInfo.GetStrings("fr");

    /// <summary>
    /// Noms français des objets, sans le suffixe de génération que PKHeX ajoute quand un nom existe dans plusieurs jeux
    /// (« Nouilles (G8) » → « Nouilles »).
    /// </summary>
    private readonly string[] _items = GameInfo.GetStrings("fr").itemlist.Select(n => GenerationSuffix().Replace(n, "")).ToArray();

    [System.Text.RegularExpressions.GeneratedRegex(@" \(G\d\)$")]
    private static partial System.Text.RegularExpressions.Regex GenerationSuffix();

    public string GameName(GameVersion version) =>
        GroupNames.TryGetValue(version, out var name) ? name : Get(_strings.gamelist, (int)version, version.ToString());

    /// <summary>
    /// Nom du jeu d'une sauvegarde, exact quand le site le devine (<see cref="SaveVersion.Exact"/> : ses Pokémon, le nom de
    /// son fichier <paramref name="fileName"/>), sinon celui du groupe (« Rubis / Saphir ») ; certaines ne précisent pas
    /// la version (« Any » pour PKHeX). Bleu occidental et Vert japonais : <see cref="PokemonOrigins.GameName"/>.
    /// </summary>
    public string GameName(SaveFile sav, string fileName)
    {
        if (sav.Version == GameVersion.Any)
            return $"Jeu de génération {sav.Generation}";
        var version = SaveVersion.Exact(sav, fileName);
        var japanese = sav is SAV1 { Japanese: true } or SAV2 { Japanese: true };
        return sav is SAV1 or SAV2 ? PokemonOrigins.GameName(version, japanese) : GameName(version);
    }

    /// <summary>
    /// Noms des groupes de jeux, absents des listes de PKHeX : une sauvegarde de Rouge/Bleu, d'Or/Argent, de Rubis/Saphir,
    /// de Diamant/Perle ou de HeartGold/SoulSilver ne dit pas lequel des deux, et un Pokémon de 1re ou 2e génération pas de
    /// quel jeu il vient. Noms des jeux tels que PKHeX les donne en français (« Or HeartGold »). À garder en accord avec les
    /// migrations GameNames et GameGroupNames.
    /// </summary>
    public static readonly IReadOnlyDictionary<GameVersion, string> GroupNames = new Dictionary<GameVersion, string>
    {
        [GameVersion.RB] = "Rouge / Bleu",
        [GameVersion.RBY] = "Rouge / Bleu / Jaune",
        [GameVersion.GS] = "Or / Argent",
        [GameVersion.GSC] = "Or / Argent / Cristal",
        [GameVersion.RS] = "Rubis / Saphir",
        [GameVersion.RSE] = "Rubis / Saphir / Émeraude",
        [GameVersion.FRLG] = "Rouge Feu / Vert Feuille",
        [GameVersion.COLO] = "Colosseum",
        [GameVersion.XD] = "XD : Le Souffle des Ténèbres",
        [GameVersion.RSBOX] = "Pokémon Box",
        [GameVersion.DP] = "Diamant / Perle",
        [GameVersion.DPPt] = "Diamant / Perle / Platine",
        [GameVersion.HGSS] = "Or HeartGold / Argent SoulSilver",
    };

    /// <summary>Nom français d'un objet par sa clé (voir <see cref="SaveBag"/>) : « Super Ball », « CT/DT Séisme ».</summary>
    public string ItemName(int key) =>
        SaveBag.MoveOf(key) is { } move ? $"CT/DT {MoveName(move)}" : Get(_items, key, $"Objet n°{key}");

    /// <summary>Nom court d'un objet, sous le titre de sa catégorie : celui de la capacité pour une CT ou une DT (« Séisme »).</summary>
    public string ShortItemName(int key) => SaveBag.MoveOf(key) is { } move ? MoveName(move) : ItemName(key);

    public string MoveName(ushort move) => Get(_strings.movelist, move, $"Capacité n°{move}");

    /// <summary>Noms français des types, natures et talents (filtres de « Ma collection »), par index PKHeX.</summary>
    public string TypeName(byte type) => Get(_strings.types, type);
    public string NatureName(byte nature) => Get(_strings.natures, nature);
    public string BallName(byte ball) => Get(_strings.balllist, ball, $"Ball n°{ball}");
    public string AbilityName(int ability) => Get(_strings.abilitylist, ability, $"Talent n°{ability}");

    /// <summary>
    /// Image d'un objet, servie par le site (wwwroot/images/objets, rassemblées par outils/images.py) : par numéro
    /// d'objet (1.png) ; pour une CT ou une DT, la CT du type de la capacité (ct-ground.png). Un objet sans image affiche
    /// inconnu.png (composant ItemSprite).
    /// </summary>
    public static string ItemSpriteUrl(int key) =>
        SaveBag.MoveOf(key) is { } move ? $"images/objets/ct-{Get(EnglishTypes, MoveType(move), "normal").ToLowerInvariant()}.png"
        : $"images/objets/{key}.png";

    /// <summary>Type d'une capacité dans les jeux récents (Charme est de type Fée depuis la 6e génération).</summary>
    private static byte MoveType(ushort move)
    {
        if (move < MoveInfo.GetTypeTable(EntityContext.Gen9).Length)
            return MoveInfo.GetType(move, EntityContext.Gen9);
        return move < MoveInfo.GetTypeTable(EntityContext.Gen9a).Length ? MoveInfo.GetType(move, EntityContext.Gen9a) : (byte)0;
    }

    private static readonly IReadOnlyList<string> EnglishTypes = GameInfo.GetStrings("en").types;

    /// <summary>« Œuf », le surnom, sinon le nom de l'espèce.</summary>
    private static string DisplayName(PKM pk, string speciesName)
    {
        if (pk.IsEgg)
            return PokemonLabel.EggName;
        return pk.IsNicknamed ? pk.Nickname : speciesName;
    }

    public static bool IsLegal(PKM pk) => new LegalityAnalysis(pk, StorageSlotType.Box).Valid;

    /// <summary>
    /// Nom de l'objet tenu (« — » : aucun), le même que dans l'inventaire : par son numéro de 4e génération et suivantes
    /// (<see cref="SaveBag.HeldItem"/>), pas par le numéro du jeu du Pokémon (2e et 3e génération). Un objet d'Or, Argent ou
    /// Cristal sans équivalent ensuite garde le nom qu'il a dans son jeu.
    /// </summary>
    private string HeldItemName(PKM pk)
    {
        if (pk.HeldItem == 0)
            return "—";
        if (SaveBag.HeldItem(pk) is > 0 and var item)
            return Get(_items, item);
        var own = _strings.GetItemStrings(pk.Context, pk.Version);
        return (uint)pk.HeldItem < (uint)own.Length && !string.IsNullOrWhiteSpace(own[pk.HeldItem]) ? own[pk.HeldItem] : "?";
    }

    public PokemonView Describe(PKM pk, bool? isLegal = null)
    {
        var speciesName = SpeciesName.GetSpeciesName(pk.Species, French);
        var legal = isLegal ?? IsLegal(pk);
        var (ribbons, marks) = PokemonSheet.Worn(pk); // un œuf n'en a pas, et sa fiche n'a pas d'onglet « Rubans »
        var moves = new[] { pk.Move1, pk.Move2, pk.Move3, pk.Move4 }.Where(m => m != 0)
            .Select(m => new MoveTag(Get(_strings.movelist, m), TypeTag(MoveType(m)))).ToList();
        return new PokemonView(
            pk.Species,
            pk.Form,
            speciesName,
            DisplayName(pk, speciesName),
            pk.CurrentLevel,
            pk.IsShiny,
            pk.IsEgg,
            pk.Gender switch { 0 => "♂", 1 => "♀", _ => "" },
            Get(_strings.natures, PokemonTraits.Nature(pk)), // 1re et 2e génération : celle de leur transfert
            Get(_strings.abilitylist, pk.Ability),
            HeldItemName(pk),
            moves.Select(m => m.Name).ToList(),
            pk.OriginalTrainerName,
            pk.DisplayTID.ToString("00000"),
            GameName(pk.Version),
            legal,
            pk.Extension.ToUpperInvariant(),
            PokemonSprites.Url(pk))
        {
            IllegalityReason = legal ? null : IllegalityReason.Of(pk),
            Stats = pk.IsEgg ? null : PokemonSheet.Stats(pk),
            Ribbons = ribbons,
            Marks = marks,
            Types = pk.IsEgg ? [] : TypeTags(pk.Species, pk.Form),
            MoveTags = moves,
            HeldItemImage = SaveBag.HeldItem(pk) is > 0 and var item ? ItemSpriteUrl(item) : null,
            Fingerprint = PokemonFingerprint.Of(pk),
            NameProblem = NameProblem(pk),
        };
    }

    /// <summary>
    /// Fiche d'un Pokémon de Minecraft (Cobblemon) : noms français de PKHeX quand il les connaît, sinon l'identifiant du
    /// mod (objet de Minecraft, espèce ou capacité ajoutée par un autre mod). <paramref name="trainerName"/> : le dresseur
    /// affiché (voir <see cref="BankService.TrainerName"/>).
    /// </summary>
    public PokemonView Describe(CobblemonPokemon mon, string trainerName)
    {
        var speciesName = mon.Species == 0 ? CobblemonPokemon.ShortId(mon.SpeciesId) : SpeciesName.GetSpeciesName(mon.Species, French);
        var heldItem = "—";
        if (mon.HeldItemId is { } itemId)
            heldItem = mon.HeldItem > 0 ? Get(_items, mon.HeldItem) : CobblemonPokemon.ShortId(itemId);
        var moves = mon.ReadMoves()
            .Select(m => m.Move > 0 ? new MoveTag(Get(_strings.movelist, m.Move), TypeTag(MoveType(m.Move))) : new MoveTag(CobblemonPokemon.ShortId(m.Id), null))
            .ToList();
        return new PokemonView(
            mon.Species,
            mon.Form,
            speciesName,
            mon.Nickname ?? speciesName,
            mon.Level,
            mon.IsShiny,
            false,
            mon.Gender switch { 0 => "♂", 1 => "♀", _ => "" },
            mon.Nature is { } nature ? Get(_strings.natures, nature) : "?",
            mon.Ability > 0 ? Get(_strings.abilitylist, mon.Ability) : CobblemonPokemon.ShortId(mon.Nbt.Compound("Ability")?.String("AbilityName") ?? "?"),
            heldItem,
            moves.Select(m => m.Name).ToList(),
            trainerName,
            "",
            CobblemonSave.GameName,
            true,
            "Cobblemon",
            PokemonSprites.Url(mon))
        {
            HasLegality = false,
            Stats = PokemonSheet.Stats(mon),
            Types = mon.Species == 0 ? [] : TypeTags(mon.Species, mon.Form),
            MoveTags = moves,
            HeldItemImage = mon.HeldItem > 0 ? ItemSpriteUrl(mon.HeldItem) : null,
            NameProblem = Names.PokemonProblem(mon.Nickname ?? "", trainerName),
        };
    }

    /// <summary>Pastille d'un type (index PKHeX) : classe CSS d'après son nom anglais, nom français.</summary>
    private TypeTag TypeTag(byte type) => new(Get(EnglishTypes, type, "normal").ToLowerInvariant(), Get(_strings.types, type));

    /// <summary>Types de l'espèce et de sa forme dans les jeux récents (un seul s'ils sont deux fois le même).</summary>
    private List<TypeTag> TypeTags(ushort species, byte form)
    {
        var (type1, type2) = PokemonTraits.Types(species, form);
        return type1 == type2 ? [TypeTag(type1)] : [TypeTag(type1), TypeTag(type2)];
    }

    private static string Get(IReadOnlyList<string> list, int index, string fallback = "?") =>
        (uint)index < (uint)list.Count && !string.IsNullOrWhiteSpace(list[index]) ? list[index] : fallback;
}
