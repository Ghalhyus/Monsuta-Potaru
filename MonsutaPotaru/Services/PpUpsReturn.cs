using PKHeX.Core;

namespace MonsutaPotaru.Services;

/// <summary>
/// PP Plus que rend un Pokémon qui change de jeu et y oublie des attaques améliorées (choix de l'utilisateur, 2026-12-20) :
/// <see cref="Count"/> exemplaires (un PP Max en vaut trois : le Pokémon ne garde pas l'objet utilisé), rangés dans
/// <see cref="Place"/> (null : perdus, ce jeu n'a pas de PP Plus). « Transfert » et échanges : au jeu d'où part le Pokémon ;
/// retrait du stockage interne et GTS, où ce jeu n'est pas là : au jeu où il arrive.
/// </summary>
public sealed record PpUpsReturn(int Count, BagPlace? Place)
{
    /// <summary>PP Plus qu'une attaque peut recevoir ; une valeur trafiquée au-delà n'en rend pas plus.</summary>
    private const int MaxPerMove = 3;

    /// <summary>PP Plus des attaques que <paramref name="original"/> connaissait et que <paramref name="arrived"/> n'a plus.</summary>
    public static int Lost(PKM original, PKM arrived)
    {
        (ushort Move, int PpUps)[] moves =
        [
            (original.Move1, original.Move1_PPUps), (original.Move2, original.Move2_PPUps),
            (original.Move3, original.Move3_PPUps), (original.Move4, original.Move4_PPUps),
        ];
        return moves.Where(m => m.Move != 0 && !arrived.HasMove(m.Move)).Sum(m => Math.Clamp(m.PpUps, 0, MaxPerMove));
    }

    /// <summary>
    /// Pourquoi le Pokémon ne peut pas partir : ses PP Plus n'ont de place nulle part dans <paramref name="sav"/>
    /// (<paramref name="name"/> : son nom affiché) ; null s'ils en ont, s'il n'en rend pas, ou si ce jeu n'en a pas.
    /// </summary>
    public static string? Problem(SaveFile sav, string name, PKM original, PKM arrived)
    {
        var count = Lost(original, arrived);
        if (count == 0 || !SaveBag.HasPpUps(sav) || SaveBag.PlaceForPpUps(sav, count) is not null)
            return null;
        var subject = count == 1 ? "Son PP Plus (attaque oubliée) n'a" : $"Ses {count} PP Plus (attaque oubliée) n'ont";
        var places = SaveBag.HasPc(sav) ? "dans le sac ni dans le PC" : "dans le sac";
        return $"{subject} plus de place {places} de « {name} ».";
    }

    /// <summary>
    /// Range dans <paramref name="sav"/> les PP Plus des attaques oubliées (<see cref="Problem"/> déjà vérifié) ; null s'il n'y
    /// en a pas.
    /// </summary>
    public static PpUpsReturn? Give(SaveFile sav, PKM original, PKM arrived)
    {
        var count = Lost(original, arrived);
        if (count == 0)
            return null;
        if (!SaveBag.HasPpUps(sav))
            return new(count, null);
        return new(count, SaveBag.GivePpUps(sav, count) ?? throw new InvalidOperationException("Plus de place pour les PP Plus."));
    }

    /// <summary>Les reprend, quand le déplacement en attente est annulé.</summary>
    public void TakeBack(SaveFile sav)
    {
        if (Place is { } place)
            SaveBag.TakePpUps(sav, Count, place);
    }

    /// <summary>« 3 PP Plus (attaque oubliée) vont dans le sac de « Argent — Ludo ». » (ou sont perdus).</summary>
    public string Describe(string save)
    {
        var subject = $"{Count} PP Plus (attaque oubliée)";
        if (Place is { } place)
            return $"{subject} {(Count == 1 ? "va" : "vont")} dans {SaveBag.PlaceName(place)} de « {save} ».";
        return $"{subject} {(Count == 1 ? "est perdu" : "sont perdus")} : « {save} » n'a pas cet objet.";
    }
}
