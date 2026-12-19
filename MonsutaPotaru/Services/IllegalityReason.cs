using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Pourquoi PKHeX juge un Pokémon illégal, en français : au survol de la pastille « Illégal »
/// (<see cref="Components.Shared.IllegalBadge"/>).
/// </summary>
public static class IllegalityReason
{
    /// <summary>Un œuf ne dit rien de son contenu, pas même à son propriétaire : les raisons citeraient ses attaques.</summary>
    public const string EggText = "La raison n'est pas donnée : elle dirait ce que contient l'œuf.";

    /// <summary>
    /// Une raison par ligne : les capacités (« Capacité 1 (Ultralaser) : Capacité non valide. »), puis le reste (« Type de Ball
    /// impossible pour le type de rencontre actuel. »). Null si PKHeX ne lui reproche (plus) rien.
    /// </summary>
    public static string? Of(PKM pk)
    {
        var analysis = new LegalityAnalysis(pk, StorageSlotType.Box); // comme PokemonInfo.IsLegal
        if (analysis.Valid)
            return null;
        if (pk.IsEgg)
            return EggText;
        var context = LegalityLocalizationContext.Create(analysis, "fr");
        var lines = new List<string>();
        AddMoves(lines, context, analysis.Info.Moves, pk.Moves, "Capacité");
        AddMoves(lines, context, analysis.Info.Relearn, pk.RelearnMoves, "Capacité à réapprendre");
        var prefix = string.Format(context.Settings.Lines.F0_1, context.Settings.Description(Severity.Invalid), ""); // « Invalide : »
        foreach (var check in analysis.Results.Where(r => !r.Valid))
        {
            var text = context.Humanize(check, false).Trim();
            lines.Add(text.StartsWith(prefix, StringComparison.Ordinal) ? text[prefix.Length..] : text);
        }
        return lines.Count == 0 ? null : string.Join('\n', lines.Distinct());
    }

    private static void AddMoves(List<string> lines, LegalityLocalizationContext context, MoveResult[] results, ushort[] moves, string label)
    {
        for (var i = 0; i < results.Length; i++)
        {
            if (results[i].Valid)
                continue;
            var name = i < moves.Length && moves[i] != 0 ? $" ({context.GetMoveName(moves[i])})" : "";
            lines.Add($"{label} {i + 1}{name} : {results[i].Summary(context)}");
        }
    }
}
