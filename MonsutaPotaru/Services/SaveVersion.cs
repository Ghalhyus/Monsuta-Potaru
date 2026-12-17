using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Précise le jeu d'une sauvegarde quand PKHeX ne peut pas le lire dans le fichier (choix de l'utilisateur, 2026-12-17 :
/// partout sur le site, en secours de PKHeX). Deux jeux d'une même paire écrivent parfois la même sauvegarde : PKHeX
/// répond alors par le groupe (Rouge / Bleu, Or / Argent, Rubis / Saphir, Diamant / Perle) ou par le premier des deux
/// (Rouge Feu pour Vert Feuille). Indices, dans l'ordre :
/// <list type="bullet">
/// <item>de la 3e génération à Diamant / Perle, les Pokémon attrapés par le dresseur, qui gardent leur jeu d'origine
/// (majorité), puis le nom du fichier ;</item>
/// <item>en 1re et 2e génération, dont les Pokémon ne le gardent pas, le nom du fichier, puis les espèces exclusives à
/// l'un des deux jeux (<see cref="GameBoyGame"/>).</item>
/// </list>
/// Sans indice, ou à égalité, la réponse de PKHeX reste. Rien n'est écrit dans le fichier (le jeu n'y est pas), et la
/// version de PKHeX ne change pas (il s'en sert pour lire la sauvegarde ; l'empreinte <see cref="SaveIdentity"/> aussi),
/// sauf pour Vert Feuille (<see cref="Refine"/>).
/// </summary>
public static class SaveVersion
{
    /// <summary>
    /// Vert Feuille, que PKHeX prend pour Rouge Feu (même format) : la sauvegarde change de jeu, pour ses statistiques
    /// (Deoxys en forme Défense dans Vert Feuille, en combat).
    /// </summary>
    public static void Refine(SaveFile sav, string fileName = "")
    {
        if (sav is SAV3FRLG { HasBox: true } frlg
            && (ByOrigin(sav, GameVersion.FR, GameVersion.LG) ?? NamedGame(fileName, FireRedLeafGreen)) == GameVersion.LG)
            Use(frlg, GameVersion.LG);
    }

    /// <summary>
    /// Le jeu exact de cette sauvegarde (voir la classe), ou la réponse de PKHeX sans indice. Vert Feuille est déjà dans
    /// sa version (<see cref="Refine"/>, appelé à chaque lecture).
    /// </summary>
    public static GameVersion Exact(SaveFile sav, string fileName) => sav switch
    {
        SAV1 or SAV2 => GameBoyGame(sav, fileName),
        SAV3RS when sav.Version == GameVersion.RS =>
            ByOrigin(sav, GameVersion.R, GameVersion.S) ?? NamedGame(fileName, RubySapphire) ?? sav.Version,
        SAV4DP => ByOrigin(sav, GameVersion.D, GameVersion.P) ?? NamedGame(fileName, DiamondPearl) ?? sav.Version,
        _ => sav.Version,
    };

    /// <summary>
    /// <paramref name="first"/> ou <paramref name="second"/>, d'où vient la majorité des Pokémon du dresseur (œufs
    /// exclus) ; null sans Pokémon de ces jeux, ou à égalité.
    /// </summary>
    private static GameVersion? ByOrigin(SaveFile sav, GameVersion first, GameVersion second)
    {
        var own = OwnPokemon(sav);
        var (forFirst, forSecond) = (own.Count(pk => pk.Version == first), own.Count(pk => pk.Version == second));
        if (forFirst == forSecond)
            return null;
        return forFirst > forSecond ? first : second;
    }

    /// <summary>Pokémon du dresseur de la sauvegarde, dans les boîtes et l'équipe (œufs exclus).</summary>
    private static List<PKM> OwnPokemon(SaveFile sav) => !sav.HasBox
        ? [.. sav.PartyData.Where(pk => pk.Species != 0 && !pk.IsEgg && IsTrainers(sav, pk))]
        : [.. sav.BoxData.Concat(sav.PartyData).Where(pk => pk.Species != 0 && !pk.IsEgg && IsTrainers(sav, pk))];

    /// <summary>
    /// Le jeu exact d'une sauvegarde de la 1re ou de la 2e génération, que PKHeX ne lit pas dans le fichier (Rouge et Bleu,
    /// comme Or et Argent, écrivent la même sauvegarde ; Jaune et Cristal sont toujours reconnus). D'abord le nom du
    /// fichier (<paramref name="fileName"/>), dans les langues des jeux (« Pokémon - Version Bleue (France).sav »,
    /// « Silberne Edition », « 銀 » ; choix de l'utilisateur, 2026-12-11), s'il ne nomme qu'un des jeux possibles ; sinon
    /// les Pokémon du dresseur d'une espèce exclusive à l'un des deux jeux, à la majorité (choix de l'utilisateur,
    /// 2026-12-11). Sans indice, ou à égalité, la version de groupe reste (Rouge / Bleu, Or / Argent). Une cartouche
    /// japonaise de la 1re génération ne compte pas les exclusivités : le Bleu japonais n'a pas celles du Bleu occidental.
    /// La sauvegarde n'est pas modifiée ; sert au jeu d'origine des Pokémon (<see cref="PokemonOrigins"/>).
    /// </summary>
    public static GameVersion GameBoyGame(SaveFile sav, string fileName = "") => sav switch
    {
        SAV1 { Version: GameVersion.RB, Japanese: true } => NamedGame(fileName, JapaneseGen1) ?? sav.Version,
        SAV1 { Version: GameVersion.RB } => NamedGame(fileName, WesternGen1) ?? ByExclusives(sav, RedOnly, BlueOnly, GameVersion.RD, GameVersion.GN),
        SAV2 { Version: GameVersion.GS } => NamedGame(fileName, Gen2) ?? ByExclusives(sav, GoldOnly, SilverOnly, GameVersion.GD, GameVersion.SI),
        _ => sav.Version,
    };

    /// <summary>
    /// Les noms de chaque jeu, en minuscules sans accents : anglais, français, allemand, espagnol, italien, japonais (en
    /// rōmaji et en kanji) et coréen (Or et Argent), tels que les titres officiels les écrivent (« Version Bleue »,
    /// « Rote Edition », « Edición Roja », « Versione Rossa »).
    /// </summary>
    private static readonly string[] RedNames = ["red", "rouge", "rot", "rote", "rojo", "roja", "rosso", "rossa", "aka", "赤"];
    private static readonly string[] GreenNames = ["green", "vert", "verte", "grun", "grune", "verde", "midori", "緑"];
    private static readonly string[] BlueNames = ["blue", "bleu", "bleue", "blau", "blaue", "azul", "blu", "ao", "青"];
    private static readonly string[] GoldNames = ["gold", "or", "goldene", "oro", "kin", "金", "금"];
    private static readonly string[] SilverNames = ["silver", "argent", "silber", "silberne", "plata", "argento", "gin", "銀", "은"];

    /// <summary>Jeux possibles d'une sauvegarde Rouge / Bleu occidentale : son Bleu est « GN » pour PKHeX (même valeur que le Vert japonais).</summary>
    private static readonly (GameVersion Game, string[] Names)[] WesternGen1 = [(GameVersion.RD, RedNames), (GameVersion.GN, BlueNames)];

    /// <summary>Jeux possibles d'une sauvegarde japonaise de la 1re génération : Rouge, Vert et Bleu.</summary>
    private static readonly (GameVersion Game, string[] Names)[] JapaneseGen1 =
        [(GameVersion.RD, RedNames), (GameVersion.GN, GreenNames), (GameVersion.BU, BlueNames)];

    private static readonly (GameVersion Game, string[] Names)[] Gen2 = [(GameVersion.GD, GoldNames), (GameVersion.SI, SilverNames)];

    /// <summary>
    /// Noms de Rubis, Saphir, Rouge Feu, Vert Feuille, Diamant et Perle, dans les mêmes langues (« Rubin-Edition »,
    /// « Edición Zafiro », « Versione Rosso Fuoco » ; japonais en katakana, coréen pour Diamant et Perle). Un nom de deux
    /// mots se cherche comme deux mots qui se suivent.
    /// </summary>
    private static readonly (GameVersion Game, string[] Names)[] RubySapphire =
    [
        (GameVersion.R, ["ruby", "rubis", "rubin", "rubi", "rubino", "ルビー"]),
        (GameVersion.S, ["sapphire", "saphir", "zafiro", "zaffiro", "サファイア"]),
    ];

    private static readonly (GameVersion Game, string[] Names)[] FireRedLeafGreen =
    [
        (GameVersion.FR, ["firered", "fire red", "rouge feu", "feuerrote", "feuerrot", "rojo fuego", "rosso fuoco", "ファイアレッド"]),
        (GameVersion.LG, ["leafgreen", "leaf green", "vert feuille", "blattgrune", "blattgrun", "verde hoja", "verde foglia", "リーフグリーン"]),
    ];

    private static readonly (GameVersion Game, string[] Names)[] DiamondPearl =
    [
        (GameVersion.D, ["diamond", "diamant", "diamante", "ダイヤモンド", "다이아몬드"]),
        (GameVersion.P, ["pearl", "perle", "perla", "パール", "펄"]),
    ];

    /// <summary>
    /// Le seul des <paramref name="games"/> que nomme le fichier, ou null (aucun, ou plusieurs : « rouge-bleu.sav »). Un nom
    /// compte comme un mot entier (« or » de « Version Or », pas celui de « original »), un nom de deux mots comme deux mots
    /// qui se suivent (« Rouge Feu ») ; un nom japonais, partout dans le nom du fichier (« ポケットモンスター赤.sav » n'a pas
    /// d'espace ; un nom coréen reste un mot : « 은 » est aussi une syllabe d'autres mots).
    /// </summary>
    private static GameVersion? NamedGame(string fileName, (GameVersion Game, string[] Names)[] games)
    {
        var name = WithoutAccents(Path.GetFileNameWithoutExtension(fileName)).ToLowerInvariant();
        var words = $" {string.Join(' ', name.Split(name.Where(c => !char.IsLetterOrDigit(c)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries))} ";
        var named = games.Where(g => g.Names.Any(n => IsJapanese(n) ? name.Contains(n, StringComparison.Ordinal) : words.Contains($" {n} ", StringComparison.Ordinal))).ToList();
        return named.Count == 1 ? named[0].Game : null;
    }

    /// <summary>Nom japonais (kanji, kana) : cherché partout, sans découpe en mots.</summary>
    private static bool IsJapanese(string word) => word[0] is >= '\u3000' and <= '\u9FFF';

    /// <summary>
    /// « Pokémon Grüne » → « Pokemon Grune » : seuls les accents latins partent (les signes du japonais, comme celui de
    /// « パ », restent ; les syllabes coréennes et japonaises, décomposées le temps de retirer les accents, sont recomposées).
    /// </summary>
    private static string WithoutAccents(string text) =>
        new string([.. text.Normalize(System.Text.NormalizationForm.FormD).Where(c => c is < '\u0300' or > '\u036F')])
            .Normalize(System.Text.NormalizationForm.FormC);

    /// <summary>Familles exclusives à Rouge (Abo, Mystherbe, Férosinge, Caninos, Insécateur, Élektek), versions occidentales.</summary>
    private static readonly HashSet<ushort> RedOnly = [23, 24, 43, 44, 45, 56, 57, 58, 59, 123, 125];

    /// <summary>Familles exclusives à Bleu (Sabelette, Goupix, Miaouss, Chétiflor, Magmar, Scarabrute), versions occidentales.</summary>
    private static readonly HashSet<ushort> BlueOnly = [27, 28, 37, 38, 52, 53, 69, 70, 71, 126, 127];

    /// <summary>
    /// Familles exclusives à Or (Sabelette, Férosinge, Caninos, Mimigal, Scorplane, Teddiursa, Démanta), d'après les tables
    /// de rencontres de PKHeX (<c>Encounters2.SlotsGD</c> et <c>SlotsSI</c>, comme celles de Rouge et Bleu).
    /// </summary>
    private static readonly HashSet<ushort> GoldOnly = [27, 28, 56, 57, 58, 59, 167, 168, 207, 216, 217, 226];

    /// <summary>Familles exclusives à Argent (Abo, Goupix, Miaouss, Coxy, Cadoizo, Airmure, Phanpy).</summary>
    private static readonly HashSet<ushort> SilverOnly = [23, 24, 37, 38, 52, 53, 165, 166, 225, 227, 231, 232];

    /// <summary>
    /// <paramref name="first"/> si le dresseur a plus de Pokémon des exclusivités du premier jeu que du second,
    /// <paramref name="second"/> dans le cas inverse, sinon la version de la sauvegarde (son groupe).
    /// </summary>
    private static GameVersion ByExclusives(SaveFile sav, HashSet<ushort> firstOnly, HashSet<ushort> secondOnly, GameVersion first, GameVersion second)
    {
        var own = OwnPokemon(sav);
        var (forFirst, forSecond) = (own.Count(pk => firstOnly.Contains(pk.Species)), own.Count(pk => secondOnly.Contains(pk.Species)));
        if (forFirst == forSecond)
            return sav.Version;
        return forFirst > forSecond ? first : second;
    }

    /// <summary>Pokémon du dresseur de la sauvegarde (même nom, mêmes numéros), pas un Pokémon reçu par échange.</summary>
    private static bool IsTrainers(SaveFile sav, PKM pk) =>
        pk.TID16 == sav.TID16 && pk.SID16 == sav.SID16 && pk.OriginalTrainerName == sav.OT;

    /// <summary>Change le jeu et ses statistiques (Deoxys : forme Défense dans Vert Feuille).</summary>
    private static void Use(SAV3FRLG sav, GameVersion version)
    {
        sav.ResetPersonal(version);
        sav.Version = version;
    }
}
