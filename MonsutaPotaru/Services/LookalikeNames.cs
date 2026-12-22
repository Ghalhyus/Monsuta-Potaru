using System.Globalization;
using System.Text;

namespace MonsutaPotaru.Services;

/// <summary>
/// Pseudos qui se lisent presque pareil : « Red1 » et « Redl », « Marion » et « rnarion », « Сосо » en cyrillique et « Coco ».
/// Chaque caractère est remplacé par celui qu'il imite (table « confusables » d'Unicode, UTS #39, réduite :
/// <c>Services/caracteres-ressemblants.txt</c>, embarquée dans l'appli), puis les majuscules par des minuscules : deux noms
/// au même résultat se ressemblent. Les accents comptent : « Éloïse » n'est pas « Eloise ».
/// </summary>
public static class LookalikeNames
{
    private const string ResourceName = "MonsutaPotaru.Services.caracteres-ressemblants.txt";

    private static readonly Lazy<Dictionary<Rune, string>> Table = new(ReadTable);

    /// <summary>Nombre de caractères de la table (pour les tests : une ressource vide ne refuserait plus rien sans bruit).</summary>
    internal static int Count => Table.Value.Count;

    public static bool AreAlike(string? a, string? b) => a is not null && b is not null && Skeleton(a) == Skeleton(b);

    /// <summary>Le nom réduit à ce qu'on en lit. Deux passes : un caractère peut imiter une majuscule dont la minuscule en imite un autre.</summary>
    internal static string Skeleton(string name) => Replace(Replace(name).ToLowerInvariant()).ToLowerInvariant();

    private static string Replace(string text)
    {
        var result = new StringBuilder();
        foreach (var rune in text.Normalize(NormalizationForm.FormKD).EnumerateRunes())
            result.Append(Table.Value.GetValueOrDefault(rune) ?? rune.ToString());
        return result.ToString().Normalize(NormalizationForm.FormKD);
    }

    private static Dictionary<Rune, string> ReadTable()
    {
        using var stream = typeof(LookalikeNames).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException($"Ressource absente de l'appli : {ResourceName}.");
        using var reader = new StreamReader(stream);
        var table = new Dictionary<Rune, string>();
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0 || line[0] == '#')
                continue;
            var codes = line.Split(' ').Select(code => new Rune(int.Parse(code, NumberStyles.HexNumber, CultureInfo.InvariantCulture))).ToList();
            table[codes[0]] = string.Concat(codes.Skip(1));
        }
        return table;
    }
}
