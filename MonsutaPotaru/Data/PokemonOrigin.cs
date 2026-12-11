namespace MonsutaPotaru.Data;

/// <summary>
/// Vrai jeu d'origine d'un Pokémon de la 1re ou de la 2e génération (Rouge, Bleu, Jaune, Or, Argent, Cristal…), retenu par
/// le site parce que le Pokémon ne le dit pas : la 2e génération n'a aucune case pour lui, et un Pokémon transféré vers la
/// 3e à la 6e prend le jeu d'arrivée. Une ligne par empreinte (<see cref="Services.PokemonFingerprint"/>), pour tout le
/// serveur : le souvenir suit le Pokémon d'un joueur à l'autre (échanges, GTS). Voir <see cref="Services.PokemonOrigins"/>.
/// </summary>
public class PokemonOrigin
{
    /// <summary>Empreinte du Pokémon : celle de la 1re / 2e génération, puis celle de chaque format où il est arrivé.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Le jeu (<c>GameVersion</c> de PKHeX) ; Rouge / Bleu ou Or / Argent quand la sauvegarde ne dit pas lequel.</summary>
    public int Version { get; set; }

    /// <summary>Nom affiché sur la fiche (« Rouge », « Bleu », « Vert » pour une cartouche japonaise, « Rouge / Bleu »).</summary>
    public string GameName { get; set; } = "";

    public DateTime RecordedAt { get; set; }
}
