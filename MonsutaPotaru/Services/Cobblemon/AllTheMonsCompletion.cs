using System.Text.Json;

namespace MonsutaPotaru.Services;

/// <summary>Chapitre du livre de quêtes d'All the Mons : groupe (vide pour les premiers chapitres) et titre.</summary>
public sealed record AllTheMonsChapter(string Group, string Title)
{
    /// <summary>Titre d'un groupe d'étapes : « Cobblemon — Evolution », ou le chapitre seul s'il n'a pas de groupe.</summary>
    public string Zone => Group.Length == 0 ? Title : $"{Group} — {Title}";
}

/// <summary>Quête de FTB Quests : identifiant (16 chiffres hexadécimaux), chapitre, titre ; cachée tant qu'elle n'est pas faite.</summary>
public sealed record AllTheMonsQuest(string Id, int Chapter, string Title, bool Hidden = false);

/// <summary>Succès (advancement) : identifiant (« minecraft:story/mine_stone »), onglet, titre ; caché tant qu'il n'est pas obtenu.</summary>
public sealed record AllTheMonsAdvancement(string Id, int Tab, string Title, bool Hidden = false);

/// <summary>
/// Complétion All the Mons : toutes les quêtes du livre de quêtes (FTB Quests, optionnelles comprises) et tous les succès
/// affichés dans l'écran des progrès (cachés compris), relevés dans le modpack par <c>outils/completion_allthemons.py</c>
/// (<see cref="AllTheMonsCompletionData"/>), puis le Pokédex (les espèces du National du living dex All the Mons : les
/// 1 025, Piglich et Creepyon). Trois sections, chacune pour un tiers du total (choix de l'utilisateur), dans l'ordre de
/// <see cref="CompletionSections.For"/>. Lu dans le monde stocké : la progression de l'équipe FTB du joueur
/// (<c>completed</c> : identifiants des quêtes faites), ses succès (<c>done</c>) et son Pokédex (une espèce compte une fois
/// capturée, quelle que soit sa forme). Une quête ou un succès inconnu du monde (ajouté par une mise à jour du modpack) est
/// ignoré ; un monde envoyé sans ces fichiers n'a rien de fait.
/// </summary>
public static class AllTheMonsCompletion
{
    /// <summary>Texte d'une quête ou d'un succès caché pas encore fait (le jeu ne le montre pas non plus).</summary>
    public const string HiddenQuest = "Quête cachée", HiddenAdvancement = "Succès caché";

    /// <summary>Précision d'une espèce vue mais pas encore capturée (bulle de sa case dans le Pokédex).</summary>
    public const string Seen = "vu";

    public static List<CompletionStep> Steps(CobblemonSave world)
    {
        var steps = new List<CompletionStep>(AllTheMonsCompletionData.Quests.Length + AllTheMonsCompletionData.Advancements.Length);
        steps.AddRange(QuestSteps(DoneQuests(world.Quests)));
        steps.AddRange(AdvancementSteps(DoneAdvancements(world.Advancements)));
        steps.AddRange(DexSteps(DexRecords(world.Pokedex)));
        return steps;
    }

    private static CompletionState StateOf(bool done) => done ? CompletionState.Done : CompletionState.Missing;

    private static IEnumerable<CompletionStep> QuestSteps(HashSet<string> done) =>
        AllTheMonsCompletionData.Quests.Select(q => new CompletionStep(CompletionSection.ModpackQuests,
            AllTheMonsCompletionData.Chapters[q.Chapter].Zone, null,
            q.Hidden && !done.Contains(q.Id) ? HiddenQuest : q.Title, StateOf(done.Contains(q.Id))));

    private static IEnumerable<CompletionStep> AdvancementSteps(HashSet<string> done) =>
        AllTheMonsCompletionData.Advancements.Select(a => new CompletionStep(CompletionSection.Advancements,
            AllTheMonsCompletionData.Tabs[a.Tab], null,
            a.Hidden && !done.Contains(a.Id) ? HiddenAdvancement : a.Title, StateOf(done.Contains(a.Id))));

    private static IEnumerable<CompletionStep> DexSteps(Dictionary<ushort, bool> dex) =>
        AllTheMonsLivingDex.Slots(LivingDexMode.National).Select(slot =>
        {
            var seen = dex.TryGetValue(slot.Species, out var caught);
            return new CompletionStep(CompletionSection.Pokedex, "Pokédex", seen && !caught ? Seen : null,
                $"#{slot.Species:000} {slot.Name}", StateOf(caught), slot.Species);
        });

    /// <summary>
    /// Espèces du Pokédex de Cobblemon (<c>speciesRecords</c>) vues ou capturées, par numéro (celui du living dex : national,
    /// 9901 et 9902 pour les espèces du modpack), vrai si l'une de ses formes est capturée (<c>knowledge</c> « OWNED » ;
    /// « SEEN » : vue). Aucune sans le fichier ou s'il est illisible ; une espèce inconnue est ignorée.
    /// </summary>
    public static Dictionary<ushort, bool> DexRecords(byte[]? data)
    {
        var records = new Dictionary<ushort, bool>();
        if (data is null)
            return records;
        NbtCompound root;
        try
        {
            root = Nbt.Read(data, CobblemonSave.PokedexLimits);
        }
        catch (Exception e) when (e is InvalidDataException or IOException)
        {
            return records;
        }
        foreach (var (id, tag) in root.Compound("speciesRecords")?.Entries ?? [])
        {
            var knowledge = ((tag as NbtCompound)?.Compound("formRecords")?.Entries ?? [])
                .Select(f => (f.Value as NbtCompound)?.String("knowledge")).ToList();
            var caught = knowledge.Exists(k => string.Equals(k, "OWNED", StringComparison.OrdinalIgnoreCase));
            var seen = caught || knowledge.Exists(k => string.Equals(k, "SEEN", StringComparison.OrdinalIgnoreCase));
            if (seen && CobblemonPokemon.DexNumberOf(id) is var number and > 0)
                records[number] = caught;
        }
        return records;
    }

    /// <summary>
    /// Identifiants faits dans la progression FTB de l'équipe (<c>completed</c> : quêtes, tâches et chapitres terminés,
    /// avec la date) ; aucun sans le fichier ou s'il est illisible.
    /// </summary>
    public static HashSet<string> DoneQuests(byte[]? data)
    {
        if (data is null || Snbt.TryParseCompound(data)?.GetValueOrDefault("completed") is not Dictionary<string, object?> completed)
            return [];
        return new(completed.Keys.Select(k => k.ToUpperInvariant()), StringComparer.Ordinal);
    }

    /// <summary>Succès obtenus (<c>"done": true</c>) dans le fichier des succès du joueur ; aucun sans le fichier ou s'il est illisible.</summary>
    public static HashSet<string> DoneAdvancements(byte[]? data)
    {
        var done = new HashSet<string>(StringComparer.Ordinal);
        if (data is null)
            return done;
        try
        {
            using var doc = JsonDocument.Parse(data, new JsonDocumentOptions { MaxDepth = 16 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
                return done;
            foreach (var p in doc.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Object && p.Value.TryGetProperty("done", out var d) && d.ValueKind == JsonValueKind.True)
                    done.Add(p.Name);
        }
        catch (JsonException)
        {
            done.Clear();
        }
        return done;
    }
}
