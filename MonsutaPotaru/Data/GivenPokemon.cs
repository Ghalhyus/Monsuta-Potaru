namespace MonsutaPotaru.Data;

/// <summary>
/// Pokémon qu'un compte a donné à un autre joueur (échange, GTS) : tant que l'autre l'a, une sauvegarde du donneur qui le contient
/// encore est refusée (<see cref="Services.PokemonGifts"/>). Une ligne par empreinte que le Pokémon a eue chez le donneur.
/// </summary>
public class GivenPokemon
{
    /// <summary>Compte qui l'a donné.</summary>
    public string OwnerId { get; set; } = "";
    public ApplicationUser? Owner { get; set; }

    /// <summary>Empreinte du Pokémon chez le donneur (<see cref="Services.PokemonFingerprint"/>), ou celle qu'il y a eue avant un transfert.</summary>
    public string Fingerprint { get; set; } = "";

    /// <summary>Compte qui l'a maintenant : celui à qui il l'a donné, ou le suivant s'il a encore été échangé.</summary>
    public string HolderId { get; set; } = "";
    public ApplicationUser? Holder { get; set; }

    /// <summary>Son empreinte d'aujourd'hui : un transfert entre générations a pu la changer.</summary>
    public string CurrentFingerprint { get; set; } = "";

    public DateTime GivenAt { get; set; }
}
