namespace MonsutaPotaru.Services;

/// <summary>
/// Mots interdits des jeux, dans toutes les langues (<c>Services/mots-interdits-jeux.txt</c>, embarqué dans l'appli) : un par
/// ligne, « * » au début ou à la fin pour un mot interdit aussi dans un autre ; « # » : commentaire. Sans « * », le nom
/// entier seulement, comme dans les jeux : <see cref="NameFilter.BuiltInWords"/> est plus large pour le français et l'anglais.
/// </summary>
internal sealed class GameWordList
{
    private const string ResourceName = "MonsutaPotaru.Services.mots-interdits-jeux.txt";

    private static readonly Lazy<GameWordList> Instance = new(() => new(ReadLines()));

    /// <summary>La liste embarquée, lue une fois.</summary>
    public static GameWordList Default => Instance.Value;

    private readonly Dictionary<string, string> names = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> starts = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> ends = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> inside = new(StringComparer.Ordinal);
    /// <summary>Mots avec des chiffres ou des signes (« ウ○コ ») : cherchés dans le nom tel quel, pas dans ses lectures en lettres.</summary>
    private readonly Dictionary<string, string> insideRaw = new(StringComparer.Ordinal);

    internal GameWordList(IEnumerable<string> lines)
    {
        foreach (var line in lines.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != '#'))
            Add(line);
    }

    /// <summary>Nombre de mots (pour les tests : une ressource vide ou mal lue ne bloquerait plus rien sans bruit).</summary>
    public int Count => names.Count + starts.Count + ends.Count + inside.Count + insideRaw.Count;

    private static List<string> ReadLines()
    {
        using var stream = typeof(GameWordList).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ressource absente de l'appli : {ResourceName}.");
        using var reader = new StreamReader(stream);
        return [.. reader.ReadToEnd().Split('\n')];
    }

    private void Add(string line)
    {
        var text = line.Trim('*');
        var word = Compact(NameFilter.Fold(text));
        if (word.Length == 0)
            return;
        var target = (line[0] == '*', line[^1] == '*') switch
        {
            (true, true) => word.All(char.IsLetter) ? inside : insideRaw,
            (true, false) => ends,
            (false, true) => starts,
            _ => names,
        };
        target.TryAdd(word, text);
        if (ReferenceEquals(target, names))
            names.TryAdd(string.Concat(NameFilter.Tokens(NameFilter.Fold(text))), text); // « trou-du-cul » : aussi sans ses tirets
    }

    /// <summary>Sans espaces : « dio cane » et « diocane » sont le même mot.</summary>
    private static string Compact(string text) => string.Concat(text.Where(c => !char.IsWhiteSpace(c)));

    /// <summary>Le mot des jeux trouvé dans un nom, ou null. <paramref name="folded"/> et <paramref name="tokens"/> : voir <see cref="NameFilter"/>.</summary>
    public string? Find(string folded, IReadOnlyList<string> tokens)
    {
        var raw = Compact(folded);
        if (names.TryGetValue(raw, out var exact) || FindInside(raw, insideRaw, out exact))
            return exact;
        if (tokens.Count == 0)
            return null;
        foreach (var name in NameFilter.Readings(string.Concat(tokens)))
        {
            if (names.TryGetValue(name, out var whole))
                return whole;
        }
        return FindAt(starts, NameFilter.Readings(tokens[0]), atStart: true)
            ?? FindAt(ends, NameFilter.Readings(tokens[^1]), atStart: false)
            ?? tokens.SelectMany(NameFilter.Readings).Select(t => FindInside(t, inside, out var found) ? found : null).FirstOrDefault(f => f is not null);
    }

    private static string? FindAt(Dictionary<string, string> words, IEnumerable<string> readings, bool atStart)
    {
        var lookup = words.GetAlternateLookup<ReadOnlySpan<char>>();
        foreach (var reading in readings)
        {
            for (var length = 1; length <= reading.Length; length++)
            {
                var part = atStart ? reading.AsSpan(0, length) : reading.AsSpan(reading.Length - length);
                if (lookup.TryGetValue(part, out var found))
                    return found;
            }
        }
        return null;
    }

    /// <summary>Tous les morceaux du texte, cherchés dans la liste : bien plus court que de chercher chaque mot dans le texte.</summary>
    private static bool FindInside(string text, Dictionary<string, string> words, out string? found)
    {
        var lookup = words.GetAlternateLookup<ReadOnlySpan<char>>();
        for (var start = 0; start < text.Length; start++)
        {
            for (var length = 1; length <= text.Length - start; length++)
            {
                if (lookup.TryGetValue(text.AsSpan(start, length), out found))
                    return true;
            }
        }
        found = null;
        return false;
    }
}
