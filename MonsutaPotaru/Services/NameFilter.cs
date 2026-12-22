using System.Text;
using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Noms insultants : pseudos (invités compris), surnoms et dresseurs des Pokémon, dresseurs des sauvegardes, groupes. La
/// liste du site (français et anglais) et celle des jeux, toutes langues (<see cref="GameWordList"/>), complétées par les règles de l'administration (<see cref="NameRule"/>), gardées en
/// mémoire (singleton, chargées par <see cref="NameModerationService"/>). Un nom d'espèce, dans toutes les langues des
/// jeux, n'est jamais bloqué.
/// </summary>
/// <remarks>
/// Comparé sans accents ni majuscules, chiffres et signes lus comme des lettres (« c0nn@rd »), lettres triplées ramenées à
/// une ou deux. Un mot est trouvé seul, ou réparti entre des séparateurs (« f.d.p », « conn-ard ») ; ceux de
/// <see cref="BuiltInAnywhere"/> aussi au milieu d'un autre mot. Jamais à cheval sur deux mots entiers : « Chien Culotte »
/// est permis.
/// </remarks>
public sealed class NameFilter
{
    /// <summary>Refus d'un pseudo (invité compris) ; sans dire quel mot (il suffirait de le contourner).</summary>
    public const string RefusedMessage = "Ce nom n'est pas permis sur le site : choisis-en un autre.";

    /// <summary>Mots trouvés seulement seuls (au pluriel aussi) : au milieu d'un autre, ils bloqueraient des noms innocents.</summary>
    internal static readonly string[] BuiltInWords =
    [
        "conne", "connerie", "pute", "pd", "pede", "fdp", "ntm", "nique", "niquer", "salope", "salop", "salopard", "salaud",
        "batard", "abruti", "debile", "mongolien", "triso", "trisomique", "negre", "negresse", "bicot", "bamboula", "youpin",
        "youpine", "tapette", "bite", "teub", "zob", "chibre", "foutre", "viol", "nazi", "kkk", "salejuif", "salearabe", "salenoir",
        "abrutie", "chier", "chieur", "chieuse", "chiasse", "chiennasse", "clit", "crevard", "crouille", "fiotte", "gaytard", "gouine", "lopette",
        "moukere", "mouquere", "niqueur", "pedo", "pouilleux", "pouilleuse", "putasse", "ratonneur", "roupette", "sodomie", "suceur", "suceuse",
        "grossepute", "salepute", "grossesalope", "salesalope", "grossebite", "mabite", "tabite",
        "fag", "shit", "cunt", "slut", "whore", "twat", "spic", "chink", "coon", "tranny", "kys", "penis", "vagina", "dildo",
        "pussy", "porn", "fuk", "fck", "phuck", "niga", "bastard", "rapist",
    ];

    /// <summary>Mots trouvés aussi au milieu d'un autre (« GrosConnard69 »).</summary>
    internal static readonly string[] BuiltInAnywhere =
    [
        "connard", "conard", "connass", "conass", "encul", "enfoir", "putain", "filsdepute", "fildepute", "niquetamere", "niktamere",
        "niquetarace", "bougnoul", "chinetoque", "tarlouz", "tantouz", "petasse", "pouffiass", "poufiass", "merde", "emmerd",
        "couille", "couillon", "gouinasse", "grognasse", "radasse", "tafiole", "partouze", "bistouquette", "branleur", "branleuse", "branlette", "sucemabite", "trouduc", "tagueule", "violeur", "pedophil", "zoophil", "hitler",
        "siegheil", "mortauxjuif", "mortauxarabe",
        "fuck", "bitch", "nigger", "nigga", "faggot", "asshole", "arsehole", "bullshit", "shithead", "dickhead", "cocksuck", "wanker",
        "blowjob", "gangbang", "porno", "pornhub", "killyourself",
    ];

    /// <summary>Longueurs minimales d'un mot interdit par l'administration : trop court, il bloquerait presque tout.</summary>
    public const int MinWordLength = 2, MinAnywhereLength = 4;

    /// <summary>Un mot à chercher : sa forme comparée, et le texte montré à l'administration.</summary>
    private sealed record Word(string Folded, string Text);

    private sealed record Rules(IReadOnlyDictionary<string, string> Words, IReadOnlyList<Word> Anywhere, IReadOnlySet<string> Allowed);

    private volatile Rules rules = Build([]);

    /// <summary>Remplace les règles de l'administration (la liste du site reste).</summary>
    public void Load(IEnumerable<NameRule> added) => rules = Build([.. added]);

    private static Rules Build(IReadOnlyList<NameRule> added)
    {
        var anywhere = BuiltInAnywhere.Select(w => new Word(w, w))
            .Concat(added.Where(r => r.Kind == NameRuleKind.Anywhere).Select(r => new Word(FoldWord(r.Text), r.Text)))
            .Where(w => w.Folded.Length > 0).ToList();
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var word in BuiltInWords.Select(w => new Word(w, w))
                     .Concat(added.Where(r => r.Kind == NameRuleKind.Word).Select(r => new Word(FoldWord(r.Text), r.Text)))
                     .Concat(anywhere).Where(w => w.Folded.Length > 0))
        {
            words.TryAdd(word.Folded, word.Text);
            words.TryAdd(word.Folded + "s", word.Text);
        }
        return new(words, anywhere, added.Where(r => r.Kind == NameRuleKind.Allowed).Select(r => r.Key).ToHashSet(StringComparer.Ordinal));
    }

    public bool IsBlocked(string? name) => Match(name) is not null;

    /// <summary>Le mot interdit trouvé dans ce nom, ou null s'il est permis.</summary>
    public string? Match(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var current = rules;
        var key = KeyOf(name);
        if (key is "pique-nique" or "pique nique" || current.Allowed.Contains(key) || SpeciesKeys.Value.Contains(key))
            return null;
        return Find(name, current);
    }

    /// <summary>Clé d'un nom entier (noms permis, noms d'espèces) : sans accents, majuscules ni espaces autour.</summary>
    public static string KeyOf(string name) => BankPokemon.SortKey(name.Trim());

    /// <summary>
    /// Pourquoi un Pokémon est caché aux autres joueurs et exclu du multijoueurs, pour son propriétaire ; null s'il ne
    /// l'est pas.
    /// </summary>
    public string? PokemonProblem(string nickname, string trainer)
    {
        if (IsBlocked(nickname))
            return HiddenNicknameMessage;
        return IsBlocked(trainer) ? HiddenTrainerMessage : null;
    }

    public const string HiddenNicknameMessage =
        "Son nom n'est pas permis : les autres joueurs ne le voient pas, et il ne peut pas aller en multijoueurs. Renomme-le dans ton jeu, puis mets à jour ta sauvegarde.";
    public const string HiddenTrainerMessage =
        "Le nom de son dresseur n'est pas permis : les autres joueurs ne le voient pas, et il ne peut pas aller en multijoueurs.";

    private static string? Find(string name, Rules current)
    {
        var folded = Fold(name);
        var tokens = Tokens(folded);
        foreach (var token in tokens.SelectMany(Readings))
        {
            if (current.Anywhere.FirstOrDefault(w => token.Contains(w.Folded, StringComparison.Ordinal)) is { } inside)
                return inside.Text;
            if (current.Words.TryGetValue(token, out var alone))
                return alone;
        }
        return FindSplit(tokens, current) ?? GameWordList.Default.Find(folded, tokens);
    }

    /// <summary>
    /// Mot réparti sur plusieurs morceaux qui se suivent (« f.d.p », « conn-ard », « sale juif ») : il doit commencer au
    /// début d'un morceau et finir à la fin d'un autre. Trois lettres au moins : « P. D. » est permis.
    /// </summary>
    private static string? FindSplit(List<string> tokens, Rules current)
    {
        const int minLength = 3;
        for (var start = 0; start < tokens.Count - 1; start++)
        {
            var joined = new StringBuilder(tokens[start]);
            for (var end = start + 1; end < tokens.Count; end++)
            {
                joined.Append(tokens[end]);
                foreach (var reading in Readings(joined.ToString()).Where(r => r.Length >= minLength))
                {
                    if (current.Words.TryGetValue(reading, out var found))
                        return found;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Façons de lire un morceau : tel quel et sans ses chiffres ou signes aux deux bouts (« pute69 », « pute! »), le « 1 »
    /// comme un i ou comme un l, et les lettres répétées trois fois ou plus ramenées à une ou à deux.
    /// </summary>
    internal static HashSet<string> Readings(string token)
    {
        var first = 0;
        var last = token.Length - 1;
        while (first <= last && !char.IsLetter(token[first]))
            first++;
        while (last >= first && !char.IsLetter(token[last]))
            last--;
        var readings = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in new[] { token, token[first..(last + 1)] }.Where(p => p.Length > 0))
        {
            foreach (var one in "il")
            {
                var letters = string.Concat(part.Select(c => AsLetter(c, one)));
                readings.Add(letters);
                readings.Add(Squash(letters, 1));
                readings.Add(Squash(letters, 2));
            }
        }
        return readings;
    }

    private static char AsLetter(char c, char one) => c switch
    {
        '0' => 'o',
        '1' or '!' or '|' => one,
        '3' or '€' => 'e',
        '4' or '@' => 'a',
        '5' or '$' => 's',
        '7' => 't',
        '8' => 'b',
        _ => c,
    };

    /// <summary>Les suites d'au moins trois fois le même caractère réduites à <paramref name="keep"/>.</summary>
    private static string Squash(string text, int keep)
    {
        var result = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length;)
        {
            var run = 1;
            while (i + run < text.Length && text[i + run] == text[i])
                run++;
            result.Append(text[i], run >= 3 ? keep : run);
            i += run;
        }
        return result.ToString();
    }

    /// <summary>Morceaux d'un nom : lettres, chiffres et signes lus comme des lettres ; tout le reste sépare.</summary>
    internal static List<string> Tokens(string folded)
    {
        var tokens = new List<string>();
        var current = new StringBuilder();
        foreach (var c in folded)
        {
            if (char.IsLetterOrDigit(c) || c is '@' or '$' or '€' or '!' or '|')
                current.Append(c);
            else if (current.Length > 0)
            {
                tokens.Add(current.ToString());
                current.Clear();
            }
        }
        if (current.Length > 0)
            tokens.Add(current.ToString());
        return tokens;
    }

    /// <summary>
    /// Sans accents ni majuscules, caractères pleine chasse des jeux japonais ramenés aux nôtres, kana en grands katakana
    /// (comme la liste des jeux), et lettres cyrilliques ou grecques qui imitent les latines remplacées par elles.
    /// </summary>
    internal static string Fold(string name)
    {
        var result = new StringBuilder(name.Length);
        foreach (var c in BankPokemon.ValidUnicode(name).Normalize(NormalizationForm.FormKD).ToLowerInvariant())
        {
            if (c is >= '\u0300' and <= '\u036F') // accents ; pas les dakuten du japonais : « が » n'est pas « か »
                continue;
            var index = LookAlikes.IndexOf(c);
            result.Append(index < 0 ? c switch { 'œ' => "oe", 'æ' => "ae", 'ß' => "ss", _ => Kana(c).ToString() } : Latin[index].ToString());
        }
        return result.ToString().Normalize(NormalizationForm.FormC); // recompose les kana et le coréen
    }

    /// <summary>Hiragana en katakana, petits kana en grands.</summary>
    private static char Kana(char c)
    {
        if (c is >= '\u3041' and <= '\u3096')
            c = (char)(c + 0x60);
        var small = SmallKana.IndexOf(c);
        return small < 0 ? c : LargeKana[small];
    }

    private const string SmallKana = "ァィゥェォッャュョヮヵヶ";
    private const string LargeKana = "アイウエオツヤユヨワカケ";

    private const string LookAlikes = "асеорхуіѕкмтнвαερουικντ";
    private const string Latin = "aceopxyiskmthbaepouiknt";

    /// <summary>Un mot interdit par l'administration, dans sa forme comparée : « Gros nul » → « grosnul ».</summary>
    internal static string FoldWord(string text) => string.Concat(Tokens(Fold(text)).SelectMany(t => t).Select(c => AsLetter(c, 'i')));

    /// <summary>Noms des espèces dans toutes les langues des jeux : jamais bloqués (« Cofagrigus », « Banshitrouye »).</summary>
    private static readonly Lazy<HashSet<string>> SpeciesKeys = new(() =>
        [.. from language in GameLanguages
            from species in Enumerable.Range(1, (int)Species.MAX_COUNT - 1)
            let name = SpeciesName.GetSpeciesName((ushort)species, (int)language)
            where name.Length > 0
            select KeyOf(name)]);

    internal static readonly LanguageID[] GameLanguages =
    [
        LanguageID.Japanese, LanguageID.English, LanguageID.French, LanguageID.Italian, LanguageID.German, LanguageID.Spanish,
        LanguageID.Korean, LanguageID.ChineseS, LanguageID.ChineseT,
    ];
}
