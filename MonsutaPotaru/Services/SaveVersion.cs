using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Précise le jeu d'une sauvegarde quand PKHeX ne peut pas le lire dans le fichier. Rouge Feu et Vert Feuille ont le même
/// format : PKHeX répond toujours « Rouge Feu ». Mais les Pokémon attrapés par le dresseur gardent leur jeu d'origine :
/// s'ils viennent en majorité de Vert Feuille, la sauvegarde est celle de Vert Feuille. Sans Pokémon du dresseur (début de
/// partie), la réponse de PKHeX reste. Rien n'est écrit dans le fichier (le jeu n'y est pas).
/// </summary>
public static class SaveVersion
{
    public static void Refine(SaveFile sav)
    {
        if (sav is not SAV3FRLG frlg || !sav.HasBox)
            return;
        int fireRed = 0, leafGreen = 0;
        foreach (var pk in sav.BoxData.Concat(sav.PartyData))
        {
            if (pk.Species == 0 || !IsTrainers(sav, pk))
                continue;
            if (pk.Version == GameVersion.FR)
                fireRed++;
            else if (pk.Version == GameVersion.LG)
                leafGreen++;
        }
        if (leafGreen > fireRed)
            Use(frlg, GameVersion.LG);
    }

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
    /// Le seul des <paramref name="games"/> que nomme le fichier, ou null (aucun, ou plusieurs : « rouge-bleu.sav »). Un nom
    /// compte comme un mot entier (« or » de « Version Or », pas celui de « original ») ; un kanji, partout dans le nom
    /// (« ポケットモンスター赤.sav » n'a pas d'espace).
    /// </summary>
    private static GameVersion? NamedGame(string fileName, (GameVersion Game, string[] Names)[] games)
    {
        var name = WithoutAccents(Path.GetFileNameWithoutExtension(fileName)).ToLowerInvariant();
        var words = name.Split(name.Where(c => !char.IsLetterOrDigit(c)).Distinct().ToArray(), StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var named = games.Where(g => g.Names.Any(n => IsKanji(n) ? name.Contains(n, StringComparison.Ordinal) : words.Contains(n))).ToList();
        return named.Count == 1 ? named[0].Game : null;
    }

    private static bool IsKanji(string word) => word.Length == 1 && word[0] is >= '\u4E00' and <= '\u9FFF';

    /// <summary>« Pokémon Grüne » → « Pokemon Grune » (les syllabes coréennes, décomposées le temps de retirer les accents, sont recomposées).</summary>
    private static string WithoutAccents(string text) =>
        new string([.. text.Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)])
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
        var own = sav.BoxData.Concat(sav.PartyData).Where(pk => pk.Species != 0 && !pk.IsEgg && IsTrainers(sav, pk)).ToList();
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
