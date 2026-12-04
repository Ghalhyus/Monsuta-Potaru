using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Cri d'un Pokémon parmi ceux du site (wwwroot/images/cris, cris « actuels » du dépôt PokéAPI cries, rassemblés par
/// outils/images.py, hors Git comme les images) : joué au clic sur un Pokémon du parc (parc.js) et en combat quand un
/// Pokémon est envoyé ou mis K.O. (Battles.razor), par wwwroot/js/cris.js. Fichiers nommés comme les images
/// (« 25.ogg », « 6-mega-x.ogg ») : la forme montrée (Méga-Évolution s'il tient sa gemme, comme son image), sinon
/// l'espèce. Un fichier absent ne joue rien (aucune requête vers un fichier manquant), un œuf ne crie pas.
/// Service (singleton) plutôt qu'état statique : les tests de pages lui donnent une liste fixe pendant que ceux du site
/// entier lisent le vrai dossier, en même temps.
/// </summary>
/// <param name="files">Cris présents (« 25.ogg », « 6-mega-x.ogg ») : ceux du dossier (<see cref="FromWebRoot"/>), ou une
/// liste fixe pour les tests.</param>
public sealed class PokemonCries(IEnumerable<string> files)
{
    /// <summary>Dossier des cris, dans wwwroot.</summary>
    private const string Folder = "images/cris/";

    private readonly HashSet<string> _files = files.ToHashSet();

    /// <summary>Cris du dossier du site (wwwroot), lus au démarrage ; sans eux, aucun Pokémon ne crie.</summary>
    public static PokemonCries FromWebRoot(string webRoot)
    {
        var folder = Path.Combine(webRoot, "images", "cris");
        return new(Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.ogg").Select(Path.GetFileName).OfType<string>() : []);
    }

    /// <summary>
    /// Cri d'un Pokémon : celui de la forme montrée par son image (<see cref="PokemonSprites.Url(ushort, byte, EntityContext, bool, int, bool, bool)"/>),
    /// sinon celui de l'espèce ; null pour un œuf ou sans fichier.
    /// </summary>
    public string? Url(ushort species, byte form, EntityContext context, int heldItem, bool egg = false)
    {
        if (egg)
            return null;
        var (shown, names) = PokemonSprites.MegaForm(species, form, heldItem) is { } mega ? (mega, PokemonSprites.MegaContext) : (form, context);
        if (PokemonSprites.FormName(species, shown, names) is { } name
            && PokemonSprites.Candidates(name).Select(slug => $"{species}-{slug}.ogg").FirstOrDefault(_files.Contains) is { } file)
            return Folder + file;
        return _files.Contains($"{species}.ogg") ? $"{Folder}{species}.ogg" : null;
    }
}
