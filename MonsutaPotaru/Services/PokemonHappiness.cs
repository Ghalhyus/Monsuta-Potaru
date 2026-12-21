using MonsutaPotaru.Data;
using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// Bonheur d'un Pokémon qui passe entre les jeux de son joueur (« Transfert », retrait du stockage interne, Échange interne) : un
/// seul le suit partout, dans les deux sens, tel qu'il est au moment du départ (choix de l'utilisateur, 2026-12-21). Les vrais jeux, et
/// PKHeX quand il range le Pokémon, lui donnent la valeur de base de l'espèce chez un nouveau dresseur (50 ou 70) : le site remet la
/// sienne juste après. Pas entre deux joueurs (échanges, GTS), où cette règle reste.
/// </summary>
public static class PokemonHappiness
{
    /// <summary>
    /// Le bonheur que ce Pokémon emporte ; null s'il n'en a pas : un œuf (le même octet compte les pas avant l'éclosion), ou un Pokémon
    /// de la 1G dont le site ne connaît pas de passé (<paramref name="past"/> : son souvenir de la 2G, plus récent, sinon celui de la 3G).
    /// </summary>
    public static byte? Of(PKM source, PokemonPast past = default) => source switch
    {
        { IsEgg: true } => null,
        PK1 when past.Gen2 is { } gen2 => (byte)gen2.Friendship,
        PK1 when past.Gen3 is { } gen3 => new PK3(gen3.Data.ToArray()).CurrentFriendship,
        PK1 => null,
        _ => source.CurrentFriendship,
    };

    /// <summary>Remet ce bonheur au Pokémon qui vient d'être rangé dans cette case (null : rien ne change).</summary>
    public static void Restore(SaveFile save, int box, int slot, byte? friendship)
    {
        if (friendship is { } value && Give(save.GetBoxSlotAtIndex(box, slot), value) is { } pk)
            save.SetBoxSlotAtIndex(pk, box, slot, EntityImportSettings.None);
    }

    /// <summary>De même dans l'équipe ou les boîtes (Échange interne).</summary>
    public static void Restore(SaveFile save, TradeSlot place, byte? friendship)
    {
        if (!place.InParty)
            Restore(save, place.Box, place.Slot, friendship);
        else if (friendship is { } value && Give(save.GetPartySlotAtIndex(place.Slot), value) is { } pk)
            save.SetPartySlotAtIndex(pk, place.Slot, EntityImportSettings.None);
    }

    /// <summary>Le Pokémon avec ce bonheur envers son dresseur actuel ; null s'il l'a déjà, ou si son jeu n'en a pas (1G).</summary>
    private static PKM? Give(PKM pk, byte friendship)
    {
        if (pk is PK1 || pk.CurrentFriendship == friendship)
            return null;
        pk.CurrentFriendship = friendship;
        if (pk is PB7 letsGo)
            letsGo.ResetCalculatedValues(); // ses stats et ses PC en dépendent
        pk.RefreshChecksum();
        return pk;
    }
}
