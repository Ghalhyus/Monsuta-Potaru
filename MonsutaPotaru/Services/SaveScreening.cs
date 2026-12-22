using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>Indice qui fait refuser l'envoi d'une sauvegarde (<see cref="SaveScreening"/>).</summary>
public enum ScreeningReason
{
    /// <summary>Espèce, capacité, objet ou talent au-delà de ce que le jeu connaît (Pokémon et sacs).</summary>
    OutOfRange = 0,

    /// <summary>Rencontre impossible, comptée seulement au-delà d'un seuil (signature des hackroms).</summary>
    ImpossibleEncounter = 1,

    ImpossibleMoves = 2,
    ImpossibleAbility = 3,
}

/// <summary>Un indice trouvé : où (« Boîte 2, case 5 », « Sac ») et quoi (« Lucario, Ultralaser »).</summary>
public sealed record ScreeningIssue(ScreeningReason Reason, string Location, string What)
{
    public string Text => $"{Location} : {What}";
}

/// <summary>Résultat de l'analyse : les indices (aucun : l'envoi passe).</summary>
/// <param name="Caught">Pokémon capturés par le joueur lui-même et contrôlés (dénominateur des rencontres impossibles).</param>
public sealed record ScreeningReport(IReadOnlyList<ScreeningIssue> Issues, int Caught)
{
    public bool Refused => Issues.Count > 0;

    public static readonly ScreeningReport Clean = new([], 0);
}

/// <summary>
/// Repère une sauvegarde de hackrom ou des Pokémon modifiés (PKHeX…) à l'envoi (« Mes sauvegardes », 3DS) ; chaque indice
/// suffit à refuser. Lit les résultats de <see cref="LegalityAnalysis"/> par catégorie, jamais <c>Valid</c> d'un bloc :
/// géographie, région de la console, langue, mémoires, rubans et le reste ne comptent pas (une console française avec un
/// jeu américain passe toujours). Les Pokémon <paramref name="known"/> (déjà connus du site : version précédente de la
/// sauvegarde, Pokémon écrits par le site) ne sont contrôlés que sur les numéros hors limites : le site fabrique des
/// Pokémon que PKHeX juge illégaux (2G → 3G, Time Capsule…).
/// </summary>
public static class SaveScreening
{
    /// <summary>Part des Pokémon capturés par le joueur dont la rencontre est impossible, à partir de laquelle l'envoi est refusé.</summary>
    public const double ImpossibleEncounterShare = 0.20;

    /// <summary>Nombre de rencontres impossibles en dessous duquel l'envoi passe toujours (Mew du glitch, quelques cas rares).</summary>
    public const int ImpossibleEncounterMinimum = 5;

    /// <summary>Pokémon cités par motif dans le message du joueur (« … et 3 autres »).</summary>
    public const int ListedPerReason = 5;

    private const int French = (int)LanguageID.French;

    /// <summary>Analyse les Pokémon de la sauvegarde (avec leur emplacement) et ses sacs.</summary>
    public static ScreeningReport Analyze(SaveFile sav, IReadOnlyList<(PKM Pokemon, string Location)> pokemon,
        IReadOnlySet<string> known, PokemonInfo info)
    {
        var issues = new List<ScreeningIssue>();
        var encounters = new List<ScreeningIssue>();
        int caught = 0;
        foreach (var (pk, location) in pokemon)
        {
            if (OutOfRange(sav, pk) is { } outOfRange)
                issues.Add(new(ScreeningReason.OutOfRange, location, $"{SpeciesLabel(pk)}, {outOfRange}")); // PKHeX n'en dirait rien de plus
            else if (!known.Contains(PokemonFingerprint.Of(pk)))
            {
                var mine = CaughtByPlayer(sav, pk);
                caught += mine ? 1 : 0;
                var found = Judge(pk, location, mine, info);
                issues.AddRange(found.Where(i => i.Reason != ScreeningReason.ImpossibleEncounter));
                encounters.AddRange(found.Where(i => i.Reason == ScreeningReason.ImpossibleEncounter));
            }
        }
        if (TooManyImpossibleEncounters(encounters.Count, caught))
            issues.AddRange(encounters);
        issues.AddRange(BagOutOfRange(sav));
        return new([.. issues.OrderBy(i => i.Reason)], caught);
    }

    /// <summary>
    /// Ce que PKHeX reproche au Pokémon, parmi les indices comptés : rencontre (seulement s'il a été capturé par le joueur,
    /// <paramref name="mine"/> ; jugée ensuite sur l'ensemble de la sauvegarde), capacités, talent.
    /// </summary>
    private static List<ScreeningIssue> Judge(PKM pk, string location, bool mine, PokemonInfo info)
    {
        var analysis = new LegalityAnalysis(pk);
        var name = SpeciesLabel(pk);
        var found = new List<ScreeningIssue>(3);
        if (mine && Fails(analysis, CheckIdentifier.Encounter))
            found.Add(new(ScreeningReason.ImpossibleEncounter, location, name));
        if (ImpossibleMoves(pk, analysis, info) is { } moves)
            found.Add(new(ScreeningReason.ImpossibleMoves, location, $"{name}, {moves}"));
        if (Fails(analysis, CheckIdentifier.Ability))
            found.Add(new(ScreeningReason.ImpossibleAbility, location, $"{name}, {info.AbilityName(pk.Ability)}"));
        return found;
    }

    private static bool Fails(LegalityAnalysis analysis, CheckIdentifier category) =>
        analysis.Results.Any(r => !r.Valid && r.Identifier == category);

    /// <summary>Au moins <see cref="ImpossibleEncounterMinimum"/> rencontres impossibles, et au moins <see cref="ImpossibleEncounterShare"/> des captures.</summary>
    public static bool TooManyImpossibleEncounters(int impossible, int caught) =>
        impossible >= ImpossibleEncounterMinimum && impossible >= caught * ImpossibleEncounterShare;

    /// <summary>Capturé par le joueur lui-même : même nom de dresseur et même ID (ID secret dès la 3e génération), hors œufs.</summary>
    private static bool CaughtByPlayer(SaveFile sav, PKM pk) =>
        !pk.IsEgg && pk.OriginalTrainerName == sav.OT && pk.TID16 == sav.TID16 && (sav.Generation <= 2 || pk.SID16 == sav.SID16);

    /// <summary>Premier numéro hors des limites du jeu (« capacité n°900 ») ; null si tout est dans les limites.</summary>
    private static string? OutOfRange(SaveFile sav, PKM pk)
    {
        if (pk.Species > sav.MaxSpeciesID)
            return $"espèce n°{pk.Species}";
        if (pk.Moves.FirstOrDefault(m => m > sav.MaxMoveID) is var move and > 0)
            return $"capacité n°{move}";
        if (pk.HeldItem > sav.MaxItemID)
            return $"objet tenu n°{pk.HeldItem}";
        if (sav.Generation >= 3 && pk.Ability > sav.MaxAbilityID)
            return $"talent n°{pk.Ability}";
        return null;
    }

    /// <summary>Objets des sacs au-delà des objets du jeu.</summary>
    private static IEnumerable<ScreeningIssue> BagOutOfRange(SaveFile sav) =>
        sav.Inventory.Pouches.SelectMany(p => p.Items)
            .Where(i => i.Index > sav.MaxItemID && i.Count > 0)
            .Select(i => new ScreeningIssue(ScreeningReason.OutOfRange, "Sac", $"objet n°{i.Index}"));

    /// <summary>« Ultralaser et Séisme » : les capacités que PKHeX juge impossibles ; null s'il n'y en a pas.</summary>
    private static string? ImpossibleMoves(PKM pk, LegalityAnalysis analysis, PokemonInfo info)
    {
        var moves = pk.Moves;
        var names = analysis.Info.Moves.Select((m, i) => (m.Valid, Move: i < moves.Length ? moves[i] : (ushort)0))
            .Where(m => !m.Valid && m.Move != 0)
            .Select(m => info.MoveName(m.Move))
            .ToList();
        return names.Count == 0 ? null : JoinWithAnd(names);
    }

    private static string SpeciesLabel(PKM pk)
    {
        var name = pk.Species < (ushort)Species.MAX_COUNT ? SpeciesName.GetSpeciesName(pk.Species, French) : "";
        return string.IsNullOrEmpty(name) ? $"espèce n°{pk.Species}" : name;
    }

    private static string JoinWithAnd(IReadOnlyList<string> parts) => parts.Count switch
    {
        0 => "",
        1 => parts[0],
        _ => $"{string.Join(", ", parts.SkipLast(1))} et {parts[^1]}",
    };

    /// <summary>
    /// Message montré au joueur : « Ta sauvegarde a été refusée : 3 Pokémon ont des capacités impossibles (Boîte 2, case 5 :
    /// Lucario, Ultralaser ; …). L'administration va l'examiner. »
    /// </summary>
    public static string PlayerMessage(IReadOnlyList<ScreeningIssue> issues, int caught) =>
        $"{RefusalOf(issues, caught)} L'administration va l'examiner : si c'est une erreur, elle l'acceptera et ta sauvegarde entrera dans ton compte.";

    /// <summary>Le même refus quand trop d'envois du joueur attendent déjà (<see cref="RefusedUploadService.MaxPendingPerAccount"/>).</summary>
    public static string NotKeptMessage(IReadOnlyList<ScreeningIssue> issues, int caught) =>
        $"{RefusalOf(issues, caught)} Tu as déjà {RefusedUploadService.MaxPendingPerAccount} envois refusés à examiner : celui-ci n'est pas gardé. " +
        "Attends la décision de l'administration, puis renvoie-le.";

    private static string RefusalOf(IReadOnlyList<ScreeningIssue> issues, int caught) =>
        $"Ta sauvegarde a été refusée : {Describe(issues, caught, ListedPerReason)}.";

    /// <summary>Les motifs, un par catégorie, séparés par « ; » ; au plus <paramref name="listed"/> Pokémon cités chacun.</summary>
    public static string Describe(IReadOnlyList<ScreeningIssue> issues, int caught, int listed) =>
        string.Join(" ; ", issues.GroupBy(i => i.Reason).OrderBy(g => g.Key)
            .Select(g => $"{Heading(g.Key, g.Count(), caught)} ({Examples([.. g], listed)})"));

    /// <summary>« 3 Pokémon ont des capacités impossibles », « 12 des 40 Pokémon que tu as capturés ont une rencontre impossible »…</summary>
    public static string Heading(ScreeningReason reason, int count, int caught)
    {
        var plural = count > 1;
        return reason switch
        {
            ScreeningReason.OutOfRange => plural ? $"{count} numéros sont inconnus du jeu" : "1 numéro est inconnu du jeu",
            ScreeningReason.ImpossibleEncounter =>
                $"{count} des {caught} Pokémon que tu as capturés {(plural ? "ont" : "a")} une rencontre impossible dans ce jeu",
            ScreeningReason.ImpossibleMoves => plural ? $"{count} Pokémon ont des capacités impossibles" : "1 Pokémon a des capacités impossibles",
            _ => plural ? $"{count} Pokémon ont un talent impossible" : "1 Pokémon a un talent impossible",
        };
    }

    private static string Examples(IReadOnlyList<ScreeningIssue> issues, int listed)
    {
        var text = string.Join(" ; ", issues.Take(listed).Select(i => i.Text));
        var more = issues.Count - listed;
        return more > 0 ? $"{text} ; et {more} autre{(more > 1 ? "s" : "")}" : text;
    }
}
